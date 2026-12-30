using System.IO;
using System.IO.Compression;
using System.Text;
namespace Dvadtsatka;

// The optional .pets files are small, ordinary ZIPs. Never extract paths from
// them. Read only the requested member into memory, with the same size limits
// as Pack.Load. The installer uses a separate, uncompressed format.
internal sealed class ZipArchiveEntry
{
    private readonly Stream input;
    private readonly uint offset, compressed, check;
    private readonly int method;
    public string FullName { get; }
    public string Name => FullName.Substring(FullName.LastIndexOf('/') + 1);
    public long Length { get; }

    internal ZipArchiveEntry(Stream input, string name, uint offset, uint compressed, uint length, int method, uint check)
    {
        this.input = input; FullName = name; this.offset = offset; this.compressed = compressed;
        this.method = method; Length = length; this.check = check;
    }
    public Stream Open()
    {
        if (Length > 300L << 20 || compressed > 600L << 20) throw new InvalidDataException();
        input.Position = offset;
        var reader = new BinaryReader(input);
        if (reader.ReadUInt32() != 0x04034b50) throw new InvalidDataException();
        input.Position += 22;
        int skip = reader.ReadUInt16() + reader.ReadUInt16();
        input.Position += skip;
        if (input.Position > input.Length - compressed) throw new InvalidDataException();
        using var buffer = new MemoryStream(reader.ReadBytes((int)compressed), false);
        using Stream data = method switch
        {
            0 => buffer,
            8 => new DeflateStream(buffer, CompressionMode.Decompress),
            _ => throw new InvalidDataException("Сжатие файла не поддерживается.")
        };
        var body = new byte[(int)Length];
        for (int p = 0; p < body.Length;)
        {
            int read = data.Read(body, p, body.Length - p);
            if (read == 0) throw new EndOfStreamException();
            p += read;
        }
        if (data.ReadByte() != -1 || ZipFile.Check(body) != check) throw new InvalidDataException("Файл серии повреждён.");
        return new MemoryStream(body, false);
    }
}

internal sealed class ZipFile : IDisposable
{
    private readonly FileStream file;
    public List<ZipArchiveEntry> Entries { get; } = new();
    private ZipFile(string path) { file = File.OpenRead(path); }
    public static ZipFile OpenRead(string path)
    {
        var z = new ZipFile(path);
        try { z.Read(); return z; }
        catch { z.Dispose(); throw; }
    }
    private void Read()
    {
        int n = (int)Math.Min(file.Length, 65535 + 22);
        file.Position = file.Length - n;
        var r = new BinaryReader(file);
        byte[] end = r.ReadBytes(n);
        int p = n - 22;
        while (p >= 0 && (BitConverter.ToUInt32(end, p) != 0x06054b50 || p + 22 + BitConverter.ToUInt16(end, p + 20) != n)) p--;
        if (p < 0 || BitConverter.ToUInt32(end, p + 4) != 0) throw new InvalidDataException();
        int count = BitConverter.ToUInt16(end, p + 10);
        if (count > 500) throw new InvalidDataException("Слишком много частей в файле серии.");
        file.Position = BitConverter.ToUInt32(end, p + 16);
        while (count-- > 0)
        {
            if (r.ReadUInt32() != 0x02014b50) throw new InvalidDataException();
            file.Position += 4;
            int flags = r.ReadUInt16(), method = r.ReadUInt16();
            if ((flags & 1) != 0) throw new InvalidDataException("Серия защищена паролем.");
            file.Position += 4;
            uint crc = r.ReadUInt32(), compressed = r.ReadUInt32(), length = r.ReadUInt32();
            int name = r.ReadUInt16(), extra = r.ReadUInt16(), note = r.ReadUInt16();
            file.Position += 8;
            uint offset = r.ReadUInt32();
            if (file.Position + name + extra + note > file.Length) throw new InvalidDataException();
            var encoding = (flags & 0x800) != 0 ? Encoding.UTF8 : Encoding.GetEncoding(437);
            string label = encoding.GetString(r.ReadBytes(name));
            file.Position += extra + note;
            Entries.Add(new ZipArchiveEntry(file, label, offset, compressed, length, method, crc));
        }
    }
    public void Dispose() => file.Dispose();

    private static readonly uint[] crcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint x = (uint)i;
        for (int bit = 0; bit < 8; bit++) x = (x >> 1) ^ ((x & 1) == 1 ? 0xedb88320u : 0u);
        return x;
    }).ToArray();
    internal static uint Check(byte[] bytes)
    {
        uint sum = uint.MaxValue;
        foreach (byte value in bytes) sum = crcTable[(sum ^ value) & 255] ^ (sum >> 8);
        return ~sum;
    }

    // Only the built-in series self-test needs to construct a ZIP.
    internal static byte[] TestArchive(string? json, (string, byte[])[] parts)
    {
        using var body = new MemoryStream();
        using var names = new MemoryStream();
        using var f = new BinaryWriter(body);
        using var c = new BinaryWriter(names);
        var all = parts.ToList();
        if (json != null) all.Insert(0, ("series.json", Encoding.UTF8.GetBytes(json)));
        foreach (var (name, data) in all)
        {
            var bytes = Encoding.UTF8.GetBytes(name);
            uint crc = Check(data);
            f.Write(0x04034b50); c.Write(0x02014b50); c.Write((ushort)20);
            foreach (var w in new[] { f, c })
            {
                w.Write((ushort)20); w.Write((ushort)0x800); w.Write((ushort)0); w.Write(0);
                w.Write(crc); w.Write(data.Length); w.Write(data.Length); w.Write((ushort)bytes.Length); w.Write((ushort)0);
            }
            c.Write((ushort)0); c.Write(0); c.Write(0); c.Write((uint)body.Position - 30);
            c.Write(bytes); f.Write(bytes); f.Write(data);
        }
        int start = (int)body.Length;
        f.Write(names.ToArray()); f.Write(0x06054b50); f.Write(0);
        f.Write((ushort)all.Count); f.Write((ushort)all.Count); f.Write((int)names.Length); f.Write(start); f.Write((ushort)0);
        return body.ToArray();
    }
}

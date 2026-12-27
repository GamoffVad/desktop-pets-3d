using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace Ustanovshchik;

/// <summary>One file of the program as the list in the box names it.</summary>
internal sealed class Piece { public string Path = "", Hash = ""; public long Size; }

/// <summary>
/// The pets travel at the end of this very exe: [the installer][a zip][32 bytes: where the zip begins, how long it is, a mark].
/// Without the zip the same exe is the uninstaller.
/// </summary>
internal sealed class Box : IDisposable
{
    private const string Mark = "DVADTSATKA-BOX-1", List = "files.txt"; private readonly Stream file; private readonly ZipArchive zip; public readonly string Version; public readonly List<Piece> Pieces = new(); public long Size => Pieces.Sum(p => p.Size);
    public static string Self => Process.GetCurrentProcess().MainModule!.FileName;

    private static bool Find(Stream f, out long start, out long length)
    {
        start = f.Length; length = 0; if (f.Length < 64) return false; f.Position = f.Length - 32; var r = new BinaryReader(f, Encoding.ASCII); long s = r.ReadInt64(), n = r.ReadInt64(); if (Encoding.ASCII.GetString(r.ReadBytes(16)) != Mark || s <= 0 || n <= 0 || s + n + 32 != f.Length) return false; start = s; length = n; return true;
    }
    public static Box? Open()
    {
        var f = new FileStream(Self, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 16); if (!Find(f, out long s, out long n)) { f.Dispose(); return null; } return new Box(f, s, n);
    }
    private Box(Stream f, long start, long length)
    {
        file = f; zip = new ZipArchive(new Part(f, start, length), ZipArchiveMode.Read); using var r = new StreamReader((zip.GetEntry(List) ?? throw new InvalidDataException("В установщике нет списка файлов.")).Open(), Encoding.UTF8); Version = r.ReadLine() ?? "";
        while (r.ReadLine() is { } line) { var w = line.Split(new[] { ' ' }, 3); Pieces.Add(new() { Hash = w[0], Size = long.Parse(w[1], CultureInfo.InvariantCulture), Path = w[2] }); }
    }
    /// <summary>Unpacks one file and makes sure that it is what was packed.</summary>
    public void Unpack(Piece p, string to, Action<int> read)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to)!); using var hash = new SHA256Cng(); using (var from = zip.GetEntry(p.Path)!.Open()) using (var f = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 17)) { f.SetLength(p.Size); var b = new byte[1 << 17]; int n; while ((n = from.Read(b, 0, b.Length)) > 0) { hash.TransformBlock(b, 0, n, null, 0); f.Write(b, 0, n); read(n); } hash.TransformFinalBlock(b, 0, 0); }
        if (Hex(hash.Hash) != p.Hash) throw new InvalidDataException("Файл установщика повреждён. Скачайте или скопируйте его заново.");
    }
    public void Dispose() { zip.Dispose(); file.Dispose(); }
    private static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();

    /// <summary>The exe without the pets, for removing them later.</summary>
    public static void CopySelf(string to) { using var f = new FileStream(Self, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); Find(f, out long n, out _); f.Position = 0; using var o = File.Create(to); Copy(f, o, n); }
    private static void Copy(Stream a, Stream b, long n) { var t = new byte[1 << 16]; int k; while (n > 0 && (k = a.Read(t, 0, (int)Math.Min(t.Length, n))) > 0) { b.Write(t, 0, k); n -= k; } }

    /// <summary>For the author, "--pack folder out.exe": puts a published program into a copy of this exe.</summary>
    public static void Pack(string folder, string result)
    {
        folder = System.IO.Path.GetFullPath(folder).TrimEnd('\\') + "\\"; CopySelf(result); using var o = new FileStream(result, FileMode.Open, FileAccess.ReadWrite); long start = o.Length; o.Position = start; var list = new StringBuilder(FileVersionInfo.GetVersionInfo(folder + Job.Exe).ProductVersion + "\n");
        using (var z = new ZipArchive(new Part(o, start, long.MaxValue / 2), ZipArchiveMode.Create, true))
        {
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                string name = f.Substring(folder.Length).Replace('\\', '/'); var body = File.ReadAllBytes(f); using (var hash = new SHA256Cng()) list.Append(Hex(hash.ComputeHash(body))).Append(' ').Append(body.Length).Append(' ').Append(name).Append('\n'); using var e = z.CreateEntry(name, CompressionLevel.Optimal).Open(); e.Write(body, 0, body.Length);
            }
            using var l = z.CreateEntry(List, CompressionLevel.Optimal).Open(); var t = Encoding.UTF8.GetBytes(list.ToString()); l.Write(t, 0, t.Length);
        }
        long length = o.Length - start; o.Position = o.Length; var w = new BinaryWriter(o, Encoding.ASCII); w.Write(start); w.Write(length); w.Write(Encoding.ASCII.GetBytes(Mark)); w.Flush();
    }

    /// <summary>A stretch of a file that looks like a file of its own.</summary>
    private sealed class Part : Stream
    {
        private readonly Stream f; private readonly long start, max; private long at; public Part(Stream f, long start, long max) { this.f = f; this.start = start; this.max = max; }
        public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => f.CanWrite; public override long Length => Math.Min(max, f.Length - start); public override long Position { get => at; set => at = value; } public override void Flush() => f.Flush(); public override void SetLength(long v) => f.SetLength(start + v);
        public override long Seek(long o, SeekOrigin from) => at = from switch { SeekOrigin.Begin => o, SeekOrigin.Current => at + o, _ => Length + o };
        public override int Read(byte[] b, int o, int n) { n = (int)Math.Min(n, Length - at); if (n <= 0) return 0; f.Position = start + at; n = f.Read(b, o, n); at += n; return n; }
        public override void Write(byte[] b, int o, int n) { f.Position = start + at; f.Write(b, o, n); at += n; }
    }
}

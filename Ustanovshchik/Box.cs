using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace Ustanovshchik;

internal sealed class Piece
{
    public string Path = "", Hash = "";
    public long Offset, Size;
}

/// <summary>Installer stub, raw files, UTF-8 catalogue, its SHA-256, two offsets and a 16-byte mark.
/// No DeflateStream is involved, including when reading the catalogue on older Windows.</summary>
internal sealed class Box : IDisposable
{
    private const string Mark = "DVADTSATKA-BOX-2";
    private const int Footer = 32, Digest = 32, BufferSize = 128 * 1024;
    private readonly Stream file;
    private readonly byte[] buffer = new byte[BufferSize];
    public readonly string Version;
    public readonly List<Piece> Pieces = new();
    public long Size => Pieces.Sum(p => p.Size);
    public static string Self => Process.GetCurrentProcess().MainModule!.FileName;
    private static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
    private static Trouble Damaged(string name) => new Trouble($"Не удалось проверить файл «{name}». Скопируйте установщик заново на локальный диск и проверьте его контрольную сумму.");

    private static bool Find(Stream f, out long start, out long catalogue)
    {
        start = f.Length;
        catalogue = 0;
        if (f.Length < Footer) return false;
        f.Position = f.Length - Footer;
        using var r = new BinaryReader(f, Encoding.ASCII, true);
        long s = r.ReadInt64(), c = r.ReadInt64();
        if (Encoding.ASCII.GetString(r.ReadBytes(16)) != Mark) return false;
        if (s <= 0 || c < s || c >= f.Length - Footer - Digest) throw Damaged("каталог");
        start = s;
        catalogue = c;
        return true;
    }

    public static Box? Open(bool testLegacy = false, string? package = null)
    {
        var f = new FileStream(package ?? Self, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, BufferSize);
        try
        {
            if (!Find(f, out long start, out long catalogue))
            {
                if (package != null) throw Damaged("каталог");
                f.Dispose(); return null;
            }
            return new Box(f, start, catalogue, testLegacy || Environment.OSVersion.Version < new Version(10, 0, 17134));
        }
        catch { f.Dispose(); throw; }
    }

    private Box(Stream f, long start, long catalogue, bool legacy)
    {
        file = f;
        f.Position = catalogue;
        long length = f.Length - Footer - Digest - catalogue;
        if (length > 16 * 1024 * 1024) throw Damaged("каталог");
        using var r = new BinaryReader(f, Encoding.UTF8, true);
        byte[] data = r.ReadBytes((int)length);
        using var hash = new SHA256Cng();
        if (!hash.ComputeHash(data).SequenceEqual(r.ReadBytes(Digest))) throw Damaged("каталог");

        using var list = new StringReader(Encoding.UTF8.GetString(data));
        Version = list.ReadLine() ?? throw Damaged("версия");
#if NET35
        string target = "win7";
#else
        string target = legacy ? "win8" : "modern";
#endif
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (list.ReadLine() is { } line)
        {
            string[] w = line.Split(new[] { ' ' }, 5);
            if (w.Length != 5) throw Damaged("каталог");
            if (w[0] != target && w[0] != "all") continue;
            string name = w[4];
            if (name.IndexOfAny(new[] { ':', '\\' }) >= 0 || name.Split('/').Any(s => s == "" || s == "." || s == "..") ||
                !names.Add(name) || !long.TryParse(w[2], NumberStyles.None, CultureInfo.InvariantCulture, out long offset) ||
                !long.TryParse(w[3], NumberStyles.None, CultureInfo.InvariantCulture, out long size) ||
                offset < start || offset > catalogue || size > catalogue - offset) throw Damaged("каталог");
            Pieces.Add(new Piece { Path = name, Hash = w[1], Offset = offset, Size = size });
        }
        if (!names.Contains(Job.Exe) || !names.Contains("Dvadtsatka.dll")) throw Damaged("каталог");
    }

    /// <summary>Check each file while staging it. A bad copy cannot replace the installed version.</summary>
    public void Unpack(Piece p, string to, Action<int> read)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        using var hash = new SHA256Cng();
        using var output = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize);
        file.Position = p.Offset;
        long left = p.Size;
        while (left > 0)
        {
            int n = file.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
            if (n == 0) throw Damaged(p.Path);
            hash.TransformBlock(buffer, 0, n, buffer, 0);
            output.Write(buffer, 0, n);
            read(n);
            left -= n;
        }
        hash.TransformFinalBlock(buffer, 0, 0);
        if (Hex(hash.Hash) != p.Hash) throw Damaged(p.Path);
    }

    public void Dispose() => file.Dispose();

    /// <summary>Copy only the installer stub for the uninstaller.</summary>
    public static void CopySelf(string to)
    {
        using var f = new FileStream(Self, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        Find(f, out long left, out _);
        f.Position = 0;
        using var output = File.Create(to);
        var buffer = new byte[BufferSize];
        while (left > 0)
        {
            int n = f.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
            if (n == 0) throw Damaged("установщик");
            output.Write(buffer, 0, n);
            left -= n;
        }
    }

    public static void Pack(string folder, string result, string? legacy, string? win7 = null, string? bootstrap = null)
    {
        if ((win7 == null) != (bootstrap == null) || (win7 != null && legacy == null))
            throw new InvalidDataException("Для общей сборки нужны все три варианта и программа запуска.");
        if (bootstrap == null) CopySelf(result);
        else File.Copy(bootstrap, result);
        using var output = new FileStream(result, FileMode.Append, FileAccess.Write, FileShare.None, BufferSize);
        long start = output.Position;
        string version = FileVersionInfo.GetVersionInfo(Path.Combine(folder, Job.Exe)).ProductVersion;
        var list = new StringBuilder(version + "\n");
        var offsets = new Dictionary<string, long>();
        using var hash = new SHA256Cng();
        void Add(string root, string target)
        {
            root = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            if (FileVersionInfo.GetVersionInfo(root + Job.Exe).ProductVersion != version)
                throw new InvalidDataException("Версии сборок питомцев не совпадают.");
            foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                string name = f.Substring(root.Length).Replace('\\', '/');
                byte[] body = File.ReadAllBytes(f);
                string digest = Hex(hash.ComputeHash(body));
                // The two runtimes share assets. Write identical bytes only once.
                if (!offsets.TryGetValue(digest, out long offset))
                {
                    offsets.Add(digest, offset = output.Position);
                    output.Write(body, 0, body.Length);
                }
                list.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4}\n", target, digest, offset, body.Length, name);
            }
        }
        Add(folder, legacy == null ? "all" : "modern");
        if (legacy != null) Add(legacy, "win8");
        if (win7 != null) Add(win7, "win7");
        long catalogue = output.Position;
        var bytes = Encoding.UTF8.GetBytes(list.ToString());
        using var writer = new BinaryWriter(output, Encoding.ASCII, true);
        writer.Write(bytes);
        writer.Write(hash.ComputeHash(bytes));
        writer.Write(start);
        writer.Write(catalogue);
        writer.Write(Encoding.ASCII.GetBytes(Mark));
    }
}

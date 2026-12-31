using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
namespace Dvadtsatka;

/// <summary>
/// What was let go over a pet or over the box of favourites: a link from a browser, icons from the desktop or a folder, words. Read at once, while the program it comes from
/// still holds it; what can become a favourite is found out later, on the quiet thread of the shell. Nothing is moved: a shortcut leaves a copy of itself, so its icon may go from the desktop.
/// </summary>
internal sealed class Haul
{
    public string? Text; public string[] Files = []; public string? Url, Title; public (string Name, string Way)[] Things = [];
    private const string Moz = "text/x-moz-url", UrlW = "UniformResourceLocatorW", UrlA = "UniformResourceLocator", Named = "FileGroupDescriptorW", Shell = "Shell IDList Array";
    internal static readonly string[] Kinds = [DataFormats.FileDrop, Moz, UrlW, UrlA, Shell, DataFormats.UnicodeText, DataFormats.Text];

    public static bool Fits(IDataObject d) => Kinds.Any(k => d.GetDataPresent(k));
    public bool Empty => Files.Length == 0 && Things.Length == 0 && string.IsNullOrEmpty(Url) && string.IsNullOrEmpty(Text);
    public static Haul Read(IDataObject d)
    {
        var h = new Haul(); string? moz = Words(Bytes(d, Moz), true); if (moz is { Length: > 0 }) { var l = moz.Split('\n'); h.Url = l[0].Trim(); h.Title = l.Length > 1 ? l[1].Trim() : null; }
        // a browser may add a file to a picture; a folder adds the address to a shortcut: there the name of the file is the better one
        if (h.Url is null or "") { if (d.GetDataPresent(DataFormats.FileDrop) && Get(d, DataFormats.FileDrop) is string[] { Length: > 0 } f) h.Files = f; else h.Url = (Words(Bytes(d, UrlW), true) ?? Words(Bytes(d, UrlA), false))?.Trim(); }
        if (!string.IsNullOrEmpty(h.Url) && (string.IsNullOrEmpty(h.Title) || h.Title == h.Url) && Bytes(d, Named) is { Length: >= 4 + 592 } g) { string n = Until(Encoding.Unicode.GetString(g, 4 + 72, 520)); if (n.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) h.Title = n.Substring(0, n.Length - 4); }
        if (h.Files.Length == 0 && string.IsNullOrEmpty(h.Url) && Bytes(d, Shell) is { } s) { var all = Apps.Things(s); h.Files = [.. all.Where(t => t.File).Select(t => t.Way)]; h.Things = [.. all.Where(t => !t.File).Select(t => (t.Name, t.Way))]; }
        if (h.Files.Length == 0 && h.Things.Length == 0) h.Text = Get(d, DataFormats.UnicodeText) as string ?? Get(d, DataFormats.Text) as string; return h;
    }
    private static object? Get(IDataObject d, string kind) { try { return d.GetData(kind, kind == DataFormats.UnicodeText || kind == DataFormats.Text); } catch (Exception e) when (e is COMException or InvalidOperationException or OutOfMemoryException or ArgumentException) { return null; } }
    private static byte[]? Bytes(IDataObject d, string kind) { if (!d.GetDataPresent(kind)) return null; return Get(d, kind) switch { MemoryStream { Length: < 4_000_000 } m => m.ToArray(), byte[] b => b, string s => Encoding.Unicode.GetBytes(s), _ => null }; }
    private static string Until(string s) { int i = s.IndexOf('\0'); return i < 0 ? s : s.Substring(0, i); } private static string? Words(byte[]? b, bool wide) => b is null ? null : Until(wide ? Encoding.Unicode.GetString(b, 0, b.Length & ~1) : Encoding.UTF8.GetString(b, 0, b.Length));

    // ---- what becomes of it; runs on the thread of the shell, for it looks at files
    /// <summary>The favourites in it. all: papers and folders too; otherwise they stay in "rest" for a note. why: what to say when there is none.</summary>
    public List<Fav> Favs(bool all, List<Fav> programs, out string[] rest, out string why)
    {
        var o = new List<Fav>(); var left = new List<string>(); why = "";
        if (!string.IsNullOrEmpty(Url)) { if (FavSettings.Address(Url!, out why) is { } f) { f.Name = Nice(Title) ?? f.Name; o.Add(f); } }
        foreach (var (n, w) in Things) if (n.Length > 0) o.Add(new() { Name = Short(n), Target = w });
        foreach (var p in Files) { string no = ""; Fav? f = null; try { f = File_(p, all, programs, out no); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or COMException or System.Security.SecurityException) { no = "Не удалось прочитать: " + Path.GetFileName(p); } if (f is not null) o.Add(f); else if (no.Length > 0) why = no; else left.Add(p); }
        if (o.Count == 0 && !string.IsNullOrEmpty(Text) && Text!.Length < 20000)
        {
            if (FavSettings.Address(Text, out string no) is { } one) o.Add(one); else if (all) { o.AddRange(Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Contains("://")).Select(FavSettings.Address).OfType<Fav>().Take(12)); if (o.Count == 0 && why.Length == 0) why = Text.Contains("://") ? no : "Это не ссылка и не программа"; }
        }
        if (o.Count == 0 && why.Length == 0) why = "Здесь нечего добавить"; rest = [.. left]; return [.. o.GroupBy(f => f.Target.ToLowerInvariant()).Select(g => g.First())];
    }
    private static Fav? File_(string p, bool all, List<Fav> programs, out string no)
    {
        no = ""; bool folder = Directory.Exists(p); string n = Path.GetFileName(p.TrimEnd('\\', '/')); if (!folder && !File.Exists(p)) { no = "Файл не найден: " + n; return null; } string ext = folder ? "" : Path.GetExtension(p).ToLowerInvariant(), stem = folder || ext.Length == 0 ? n.Length > 0 ? n : p : Path.GetFileNameWithoutExtension(p);
        switch (ext)
        {
            case Pack.Ending: no = "Это серия питомцев, она добавляется отдельно"; return null;
            case ".url": if (Address(p) is { } u && u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { var f = FavSettings.Address(u, out no); if (f is not null) f.Name = Nice(stem) ?? f.Name; return f; } return Keep(p, ext, stem, out no); // a game of a shop, for example
            case ".lnk": return Apps.Same(p, stem, programs) ?? Keep(p, ext, stem, out no);
            case ".appref-ms": return Keep(p, ext, stem, out no);
            case ".exe": { string own = System.Diagnostics.FileVersionInfo.GetVersionInfo(p).FileDescription?.Trim() ?? ""; return Apps.Same(p, stem, programs, own) ?? new() { Name = Short(own.Length > 0 ? own : stem), Target = "open:" + p }; }
            default: return all || ext is ".bat" or ".cmd" ? new() { Name = Short(stem), Target = "open:" + p } : null;
        }
    }
    /// <summary>The address in a shortcut of the internet.</summary>
    private static string? Address(string file)
    {
        if (new FileInfo(file).Length > 65536) return null; using var r = new StreamReader(file, Encoding.UTF8, true); bool here = false; while (r.ReadLine() is { } l) { l = l.Trim(); if (l.StartsWith("[")) here = l.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase); else if (here && l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) return l.Substring(4).Trim().Trim('"'); } return null;
    }

    // ---- copies of shortcuts: the icon on the desktop may be thrown away, the favourite stays
    internal static string Folder => Path.Combine(Path.GetDirectoryName(Sites.Folder)!, "links");
    private static Fav? Keep(string p, string ext, string stem, out string no)
    {
        no = ""; if (new FileInfo(p).Length > 1_000_000) { no = "Слишком большой ярлык: " + stem; return null; } var data = File.ReadAllBytes(p); string n = Convert.ToHexString(SHA256.HashData(data)).Substring(0, 24) + ext, to = Path.Combine(Folder, n); Directory.CreateDirectory(Folder); if (!File.Exists(to)) File.WriteAllBytes(to, data); return new() { Name = Short(stem), Target = "link:" + n };
    }
    /// <summary>Throws the copy away when no favourite needs it any more.</summary>
    internal static void Tidy(FavSettings set, Fav f) { if (!f.Target.StartsWith("link:") || set.Find(f.Target) is not null || f.Way is not { } w) return; try { File.Delete(w); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    // ---- names
    private static readonly string[] Poor = ["здесь", "тут", "ссылка", "подробнее", "читать далее", "далее", "перейти", "открыть", "here", "link", "more", "read more", "click here", "open"];
    /// <summary>The words of a link as a name; null when they say nothing.</summary>
    internal static string? Nice(string? s) { if (s is null) return null; s = Short(s); return s.Length < 2 || s.Contains("://") || s.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || Poor.Contains(s.ToLowerInvariant().TrimEnd('.', '…', '>', '»', ' ')) ? null : s; }
    internal static string Short(string s) { s = string.Join(" ", new string([.. s.Select(c => char.IsControl(c) ? ' ' : c)]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)); if (s.Length <= 40) return s; int cut = s.LastIndexOf(' ', 39); return s.Substring(0, cut > 20 ? cut : 39).TrimEnd(' ', ',', ':', '-', '–', '—', '|') + "…"; }
}

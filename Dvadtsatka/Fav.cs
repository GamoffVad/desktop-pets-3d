using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>A favourite: a site (its address begins with http) or a program (its id in the list of programs of Windows).</summary>
internal sealed class Fav
{
    public string Name { get; set; } = ""; public string Target { get; set; } = ""; public string Theme { get; set; } = ""; /// <summary>How often it was opened: what is used most stands in the middle of the fan.</summary>
    public int Used { get; set; }
    /// <summary>Neither a site nor a program of the list: a file, a folder or a thing of Windows ("open:"), or the kept copy of a shortcut ("link:"). What Windows is to open.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string? Way => Target.StartsWith("open:", StringComparison.Ordinal) ? Target.Substring(5) : Target.StartsWith("link:", StringComparison.Ordinal) ? Path.Combine(Haul.Folder, Path.GetFileName(Target.Substring(5))) : null;
    [System.Text.Json.Serialization.JsonIgnore] public bool Site => Target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || Target.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
}

internal sealed class FavSettings
{
    /// <summary>A click on a pet opens the fan.</summary>
    [System.Text.Json.Serialization.JsonPropertyName("ByClick")] /* 1.4.0 kept it as "Click"; there it was easily turned off by mistake */ public bool Click { get; set; } = true; /// <summary>The empty fan was shown once.</summary>
    public bool Offered { get; set; } /// <summary>Balls of light instead of cards.</summary>
    public bool Spheres { get; set; } public List<Fav> All { get; set; } = [];
    public static readonly string[] Themes = ["Работа", "Учёба", "Игры", "Музыка", "Кино", "Общение"]; public const int Most = 60;

    public Fav? Find(string target) => All.Find(f => string.Equals(f.Target, target, StringComparison.OrdinalIgnoreCase));
    /// <summary>Takes several at once, each only once. came: what is new; had: what was there already. True: there was no room for all.</summary>
    public bool Put(IEnumerable<Fav> l, out List<Fav> came, out List<Fav> had)
    {
        came = []; had = []; bool full = false; foreach (var f in l) { var was = Find(f.Target) ?? (f.Target.StartsWith("link:") ? All.Find(x => !x.Site && !x.Target.StartsWith("open:") && string.Equals(x.Name, f.Name, StringComparison.CurrentCultureIgnoreCase)) : null); if (was is not null) { had.Add(was); Haul.Tidy(this, f); } else if (All.Count >= Most) { full = true; Haul.Tidy(this, f); } else { All.Add(f); came.Add(f); } } return full;
    }
    /// <summary>The order in the fan: the ones used most in the middle, the others to the right and left of them.</summary>
    public List<Fav> Deck(string theme = "", string words = "")
    {
        var l = All.Where(f => (theme.Length == 0 || f.Theme == theme) && Fits(f.Name, words)).Select((f, i) => (f, i)).OrderByDescending(x => x.f.Used).ThenBy(x => x.i).Select(x => x.f).ToList(); var o = new LinkedList<Fav>(); bool right = true; foreach (var f in l) { if (o.Count == 0 || right) o.AddLast(f); else o.AddFirst(f); if (o.Count > 1) right = !right; } return [.. o];
    }
    /// <summary>Every word typed is the beginning of a word of the name.</summary>
    public static bool Fits(string name, string words)
    {
        var parts = name.Split([' ', '-', '.', '_', '(', ')', ':'], StringSplitOptions.RemoveEmptyEntries); return words.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => name.StartsWith(w, StringComparison.CurrentCultureIgnoreCase) || parts.Any(p => p.StartsWith(w, StringComparison.CurrentCultureIgnoreCase)));
    }
    /// <summary>A server without a dot is an address only with a port or a path: a single word is a search.</summary>
    private static readonly System.Text.RegularExpressions.Regex Near = new(@"^[A-Za-z][A-Za-z0-9_-]+(:\d{2,5}(/.*)?|/.*)$");
    /// <summary>What was typed as an address of a site: "youtube.com" becomes "https://youtube.com/". Null: this is no address.</summary>
    public static Fav? Address(string s) => Address(s, out _);
    /// <summary>The same, and why it is no address. In a company network the name of a server has no dot: "http://portal/", "server:8080", "wiki/page".</summary>
    public static Fav? Address(string s, out string why)
    {
        s = s.Trim().Trim('"', '<', '>', '«', '»').TrimEnd(',', ';'); why = ""; if (s.Length == 0) { why = "Вставьте сюда ссылку на сайт"; return null; } if (s.Length > 2000) { why = "Ссылка слишком длинная"; return null; }
        if (s.StartsWith("\\\\") || s.Length > 2 && s[1] == ':' && s[2] is '\\' or '/' || s.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) { why = "Это файл или папка, а нужен адрес сайта"; return null; } if (s.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))) { why = "Это не адрес: в нём есть пробелы"; return null; }
        int at = s.IndexOf("://", StringComparison.Ordinal); if (at >= 0 && s[..at].ToLowerInvariant() is not ("http" or "https")) { why = "Адрес должен начинаться с http:// или https://"; return null; } bool near = at < 0 && Near.IsMatch(s);
        if (!Uri.TryCreate(at >= 0 ? s : (near ? "http://" : "https://") + s, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || u.Host.Length == 0) { why = "Не похоже на адрес сайта"; return null; } if (u.UserInfo.Length > 0) { why = "Уберите из ссылки имя и пароль"; return null; }
        int dot = u.Host.LastIndexOf('.'); if (at < 0 && !near && (dot <= 0 || dot > u.Host.Length - 3 && u.HostNameType == UriHostNameType.Dns)) { why = "Не похоже на адрес. Внутренний пишите так: http://portal"; return null; }
        string host = u.Host; try { host = new System.Globalization.IdnMapping().GetUnicode(host); } catch (ArgumentException) { } if (host.StartsWith("www.")) host = host[4..]; var end = u.AbsolutePath.Trim('/'); return new() { Name = end.Length is > 0 and < 18 && !end.Contains('/') && !end.Contains('%') ? host + (u.IsDefaultPort ? "" : ":" + u.Port) + "/" + end : host + (u.IsDefaultPort ? "" : ":" + u.Port), Target = u.AbsoluteUri };
    }
    /// <summary>Opens it. False: Windows did not find it.</summary>
    public bool Open(Fav f)
    {
        string? way = f.Way; string what = f.Site ? f.Target : way is null ? "shell:AppsFolder\\" + f.Target : way.StartsWith("::") ? "shell:" + way : way; if (f.Site && Address(f.Target) is null || way is not null && !way.StartsWith("::") && !File.Exists(way) && !Directory.Exists(way)) return false; string home = way is not null && !way.StartsWith("::") && File.Exists(way) && !f.Target.StartsWith("link:") ? Path.GetDirectoryName(way) ?? "" : ""; /* many a program looks for its files beside itself */
        try { if (Opener is { } o) { if (!o(what)) return false; } else if (Apart) throw new NotSupportedException("a self-test must not open " + what); else Process.Start(new ProcessStartInfo(what) { UseShellExecute = true, WorkingDirectory = home })?.Dispose(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException) { return false; } f.Used++; return true;
    }
    [System.Text.Json.Serialization.JsonIgnore] internal Func<string, bool>? Opener { get; set; } /// <summary>In the self-tests nothing is really opened, even when a check forgets its Opener.</summary>
    internal static bool Apart;
}

/// <summary>The programs that Windows shows in its own start menu, and their pictures. Everything slow runs on a thread of its own.</summary>
internal static class Apps
{
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IShellItem { [PreserveSig] int BindToHandler(nint bc, in Guid bhid, in Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object? o); [PreserveSig] int GetParent(out IShellItem? p); [PreserveSig] int GetDisplayName(uint kind, out nint name); [PreserveSig] int GetAttributes(uint mask, out uint a); [PreserveSig] int Compare(IShellItem o, uint hint, out int order); }
    [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IEnumShellItems { [PreserveSig] int Next(uint n, [MarshalAs(UnmanagedType.Interface)] out IShellItem? item, out uint got); }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out nint bitmap); }
    [ComImport, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IShellItem2
    {
        [PreserveSig] int A0(); [PreserveSig] int A1(); [PreserveSig] int A2(); [PreserveSig] int A3(); [PreserveSig] int A4(); /* the five of IShellItem; none of these is called */ [PreserveSig] int B0(); [PreserveSig] int B1(); [PreserveSig] int B2(); [PreserveSig] int B3(); [PreserveSig] int B4(); [PreserveSig] int B5(); [PreserveSig] int B6(); [PreserveSig] int B7(); [PreserveSig] int B8(); [PreserveSig] int GetString(in KEY key, out nint s);
    }
    [StructLayout(LayoutKind.Sequential)] internal struct KEY { public Guid Set; public uint Id; } internal static readonly KEY LinkTo = new() { Set = new("b9b4b3fc-2b51-4a42-b5d8-324146afcf25"), Id = 2 }, LinkHow = new() { Set = new("436f2667-14e2-4feb-b30a-146c53b5b674"), Id = 100 }, AppId = new() { Set = new("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = 5 };
    [DllImport("shell32.dll")] private static extern int SHCreateItemFromIDList(nint list, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, Px, Py, Used, Important; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAP { public int Type, Width, Height, Stride; public short Planes, Bits; public nint Data; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHCreateItemFromParsingName(string name, nint bc, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] private static extern int GetObject(nint o, int size, out BITMAP b); [DllImport("gdi32.dll")] private static extern int GetDIBits(nint dc, nint bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER i, uint use); [DllImport("user32.dll")] private static extern nint GetDC(nint w); [DllImport("user32.dll")] private static extern int ReleaseDC(nint w, nint dc);
    private static readonly Guid Item = new("43826d1e-e718-42ee-bc55-a1e261c37bfe"), Many = new("70629033-e363-4a28-a567-0db78006e6d7"), Items = new("94f60519-2850-4924-aa5a-d15e84868039");

    private static string Name(IShellItem i, uint kind) { if (i.GetDisplayName(kind, out nint p) != 0 || p == 0) return ""; try { return Marshal.PtrToStringUni(p) ?? ""; } finally { Marshal.FreeCoTaskMem(p); } }
    /// <summary>Not programs: what the makers of programs put beside them.</summary>
    private static readonly string[] Not = ["uninstall", "удалить", "удаление", "деинсталл", "readme", "release notes", "documentation", "website", "веб-сайт", "license", "лицензи", "user guide", "руководство"];
    internal static bool Real(string name, string id) => name.Length > 0 && id.Length > 0 && !id.Contains("://") && !Not.Any(n => name.Contains(n, StringComparison.CurrentCultureIgnoreCase)) && !(Path.GetExtension(id).ToLowerInvariant() is ".url" or ".txt" or ".chm" or ".html" or ".htm" or ".pdf" or ".rtf" or ".hlp");
    /// <summary>All programs by name. Runs for some tenths of a second.</summary>
    private static List<Fav> Read()
    {
        var l = new List<Fav>(); if (SHCreateItemFromParsingName("shell:AppsFolder", 0, Item, out var o) != 0 || o is not IShellItem folder || folder.BindToHandler(0, Items, Many, out var e) != 0 || e is not IEnumShellItems all) return l;
        while (all.Next(1, out var i, out uint got) == 0 && got == 1 && i is not null) { string n = Name(i, 0).Trim(), id = Name(i, 0x80018001); if (Real(n, id)) l.Add(new() { Name = n, Target = id }); Marshal.ReleaseComObject(i); }
        return [.. l.DistinctBy(f => f.Target).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
    /// <summary>What a shortcut or a program of the list says about itself; empty when it says nothing.</summary>
    internal static string Said(string item, KEY key) { if (SHCreateItemFromParsingName(item, 0, typeof(IShellItem2).GUID, out var o) != 0 || o is not IShellItem2 i) return ""; try { if (i.GetString(key, out nint p) != 0 || p == 0) return ""; try { return (Marshal.PtrToStringUni(p) ?? "").Trim(); } finally { Marshal.FreeCoTaskMem(p); } } finally { Marshal.ReleaseComObject(o); } }
    /// <summary>The program of the list that this shortcut or file starts, in the same way; null: it is none of them.</summary>
    internal static Fav? Same(string file, string stem, List<Fav> programs, string own = "")
    {
        static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase); bool link = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase); string to = link ? Said(file, LinkTo) : file, how = link ? Said(file, LinkHow) : "", id = link ? Said(file, AppId) : "";
        foreach (var f in programs)
        {
            bool known = id.Length > 0 && Eq(f.Target, id); if (!known && !Eq(f.Name, stem) && (own.Length == 0 || !Eq(f.Name, own))) continue; string n = "shell:AppsFolder\\" + f.Target, t = Said(n, LinkTo); if (Said(n, LinkHow) != how) continue; if (t.Length > 0 && to.Length > 0 ? Eq(t, to) : known) return new() { Name = link ? Haul.Short(stem) : f.Name, Target = f.Target };
        }
        return null;
    }
    /// <summary>The icons in a list of the shell: files with their places, programs of the start menu with their ids, things like "This computer".</summary>
    internal static List<(string Name, string Way, bool File)> Things(byte[] b)
    {
        var l = new List<(string, string, bool)>(); byte[]? Part(long at) { long p = at; while (true) { if (p < 0 || p + 2 > b.Length) return null; int n = BitConverter.ToUInt16(b, (int)p); if (n == 0) return [.. b.Skip((int)at).Take((int)(p - at))]; if (n < 2) return null; p += n; } }
        if (b.Length < 8) return l; long many = BitConverter.ToUInt32(b, 0); if (many is < 1 or > 200 || 4 + 4 * (many + 1) > b.Length || Part(BitConverter.ToUInt32(b, 4)) is not { } folder) return l; const string apps = "::{4234D49B-0245-4DF3-B780-3893943456E1}";
        for (int k = 1; k <= many; k++)
        {
            if (Part(BitConverter.ToUInt32(b, 4 + 4 * k)) is not { } one) continue; byte[] whole = [.. folder, .. one, 0, 0]; nint m = Marshal.AllocHGlobal(whole.Length); try
            {
                Marshal.Copy(whole, 0, m, whole.Length); if (SHCreateItemFromIDList(m, Item, out var o) != 0 || o is not IShellItem i) continue; string n = Name(i, 0).Trim(), way = Name(i, 0x80058000), full = Name(i, 0x80028000), from = ""; if (i.GetParent(out var up) == 0 && up is not null) { from = Name(up, 0x80028000); Marshal.ReleaseComObject(up); } Marshal.ReleaseComObject(o);
                if (way.Length > 0) l.Add((n, way, true)); else if (from.Equals(apps, StringComparison.OrdinalIgnoreCase)) l.Add((n, full.StartsWith(apps, StringComparison.OrdinalIgnoreCase) ? full.Substring(apps.Length).TrimStart('\\') : full, false)); else if (full.StartsWith("::")) l.Add((n, "open:" + full, false));
            }
            finally { Marshal.FreeHGlobal(m); }
        }
        return l;
    }
    private static BitmapSource? Shell(string id, int size)
    {
        if (SHCreateItemFromParsingName(id, 0, typeof(IShellItemImageFactory).GUID, out var o) != 0 || o is not IShellItemImageFactory f) return null; if (f.GetImage(new() { X = size, Y = size }, 0x4 /* the sign, no preview */, out nint b) != 0 || b == 0) return null; nint dc = GetDC(0);
        try
        {
            if (GetObject(b, Marshal.SizeOf<BITMAP>(), out var m) == 0 || m.Width is < 1 or > 1024 || m.Height is < 1 or > 1024) return null; var h = new BITMAPINFOHEADER { Size = 40, Width = m.Width, Height = -m.Height, Planes = 1, Bits = 32 }; var px = new byte[m.Width * m.Height * 4]; if (GetDIBits(dc, b, 0, (uint)m.Height, px, ref h, 0) == 0) return null;
            bool alpha = false; for (int i = 3; i < px.Length && !alpha; i += 4) alpha = px[i] != 0; for (int i = 0; i < px.Length; i += 4) if (!alpha) px[i + 3] = 255; else for (int k = 0; k < 3; k++) px[i + k] = Math.Min(px[i + k], px[i + 3]); var s = BitmapSource.Create(m.Width, m.Height, 96, 96, PixelFormats.Pbgra32, null, px, m.Width * 4); s.Freeze(); return s;
        }
        finally { ReleaseDC(0, dc); DeleteObject(b); }
    }

    // ---- one quiet thread for the shell: it wants a thread of the old kind
    private static readonly BlockingCollection<Action> work = []; private static Thread? hand; private static readonly ConcurrentDictionary<string, BitmapSource?> known = new(); private static readonly ConcurrentDictionary<string, bool> asked = new(); private static Task<List<Fav>>? list;
    private static void Run(Action a) { lock (work) if (hand is null) { hand = new Thread(() => { foreach (var w in work.GetConsumingEnumerable()) try { w(); } catch (Exception e) when (e is COMException or InvalidCastException or IOException or NotSupportedException or ExternalException or ArgumentException) { Trace.WriteLine(e.Message); } }) { IsBackground = true, Name = "programs", Priority = ThreadPriority.BelowNormal }; hand.SetApartmentState(ApartmentState.STA); hand.Start(); } work.Add(a); }
    public static Task<List<Fav>> All(bool again = false) { if (list is not null && !again) return list; var t = new TaskCompletionSource<List<Fav>>(TaskCreationOptions.RunContinuationsAsynchronously); list = t.Task; Run(() => { try { t.SetResult(Read()); } catch (Exception e) when (e is COMException or InvalidCastException) { Trace.WriteLine(e.Message); t.TrySetResult([]); } }); return t.Task; }
    /// <summary>Finds something out on the thread of the shell, with the list of programs at hand; "done" comes back to the thread of the caller.</summary>
    public static void Ask<T>(Func<List<Fav>, T> find, Action<T> done) { var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; All().ContinueWith(t => Run(() => { var r = find(t.Result); ui.BeginInvoke(() => done(r)); })); }
    /// <summary>The picture, if it is here already; otherwise it is fetched and "came" is called on the thread of the caller.</summary>
    public static BitmapSource? Icon(Fav f, Action came)
    {
        if (known.TryGetValue(f.Target, out var b)) return b; if (!asked.TryAdd(f.Target, true)) return null; var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; Run(() => { BitmapSource? s = null; try { s = f.Site ? Sites.Kept(f.Target) : Shell(f.Way ?? "shell:AppsFolder\\" + f.Target, 96); } finally { known[f.Target] = s; ui.BeginInvoke(came); } }); return null;
    }
    public static void Forget(string target) { known.TryRemove(target, out _); asked.TryRemove(target, out _); } internal static void Give(string target, BitmapSource? s) => known[target] = s;
}

/// <summary>The small pictures of sites. A site is asked for its own one, once, when it is added; nobody else learns what was added.</summary>
internal static class Sites
{
    private const int Most = 400_000; private static readonly Lazy<HttpClient> web = new(() => { var c = new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = true, MaxAutomaticRedirections = 4, ConnectTimeout = TimeSpan.FromSeconds(5) }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = Most }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0"); return c; });
    internal static string Folder => Path.Combine(Environment.GetEnvironmentVariable("PET_SETTINGS") is { Length: > 0 } s ? Path.GetDirectoryName(Path.GetFullPath(s))! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dvadtsatka"), "sites");
    private static string File_(string target) => Path.Combine(Folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(new Uri(target) is { IsDefaultPort: false } u ? u.Authority : new Uri(target).Host)))[..24] + ".png");
    public static BitmapSource? Kept(string target) { var f = File_(target); if (!File.Exists(f)) return null; try { return Decode(File.ReadAllBytes(f)); } catch (IOException) { return null; } }
    /// <summary>The largest picture in the file, at most 128 pixels wide. Null: this is no picture.</summary>
    internal static BitmapSource? Decode(byte[] data)
    {
        try
        {
            using var m = new MemoryStream(data); var d = BitmapDecoder.Create(m, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); var b = d.Frames.Where(x => x.PixelWidth is > 0 and <= 1024 && x.PixelHeight is > 0 and <= 1024).OrderByDescending(x => x.PixelWidth).ThenByDescending(x => x.Format.BitsPerPixel).FirstOrDefault(); if (b is null) return null;
            BitmapSource s = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0); double k = 128.0 / Math.Max(s.PixelWidth, s.PixelHeight); if (k < 1) s = new TransformedBitmap(s, new ScaleTransform(k, k)); var flat = new WriteableBitmap(s); flat.Freeze(); return flat;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or COMException or ArgumentException or OverflowException or InvalidOperationException or IOException) { return null; }
    }
    public static async Task Fetch(string target, Action came)
    {
        if (FavSettings.Apart) return; try
        {
            if (!Uri.TryCreate(target, UriKind.Absolute, out var u)) return; var data = await web.Value.GetByteArrayAsync(new Uri(u, "/favicon.ico")); if (Decode(data) is not { } b) return; var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); Directory.CreateDirectory(Folder); using (var f = File.Create(File_(target))) e.Save(f); Apps.Give(target, b); came();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { Trace.WriteLine(e.Message); } // without a picture the first letter stands there
    }
}

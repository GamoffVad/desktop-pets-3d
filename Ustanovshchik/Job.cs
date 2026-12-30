using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;
namespace Ustanovshchik;

/// <summary>A trouble that is told to the user in these very words.</summary>
internal sealed class Trouble : Exception { public Trouble(string what, Exception? why = null) : base(what, why) { } }

/// <summary>Where things go. A test sends all of them into one folder ("--test folder").</summary>
internal sealed class Places
{
    public readonly string Desktop, Menu, Settings, Home, Uninstall, Run; public readonly string? Test;
    public Places(string? test)
    {
        Test = test; static string F(Environment.SpecialFolder f) => Environment.GetFolderPath(f); Desktop = test is null ? F(Environment.SpecialFolder.DesktopDirectory) : Path.Combine(test, "desktop"); Menu = test is null ? F(Environment.SpecialFolder.Programs) : Path.Combine(test, "menu"); Settings = Path.Combine(test ?? F(Environment.SpecialFolder.ApplicationData), "Dvadtsatka"); Home = Path.Combine(test ?? Path.Combine(F(Environment.SpecialFolder.LocalApplicationData), "Programs"), test is null ? "Dvadtsatka" : "home");
        string root = test is null ? @"Software\Microsoft\Windows\CurrentVersion\" : @"Software\DvadtsatkaSetupTest\" + Path.GetFileName(test) + "\\"; Uninstall = root + @"Uninstall\Dvadtsatka"; Run = root + "Run";
    }
    public string DesktopLink => Path.Combine(Desktop, Job.Title + ".lnk"); public string MenuLink => Path.Combine(Menu, Job.Title + ".lnk"); public string FormerDesktop => Path.Combine(Desktop, Job.Former + ".lnk"); public string FormerMenu => Path.Combine(Menu, Job.Former + ".lnk");
}
internal sealed class Wishes { public string Folder = ""; public bool Desktop = true, Menu = true, Autostart; }

/// <summary>Installing, updating and removing. Everything belongs to the present user, so Windows does not ask for administrator rights.</summary>
internal static class Job
{
    public const string Exe = "Dvadtsatka.exe", Title = "Двадцатка, Навигатор и Ровер", /* the name of version 1.1 */ Former = "Двадцатка и Навигатор", Remover = "Uninstall.exe", List = "files.txt", RunName = "Dvadtsatka"; /// <summary>From here on the old files make room for the new ones, and it is too late to give up.</summary>
    public const double NoWayBack = .9; private const string New = ".new", Was = ".old";

    // ---- what is here already
    /// <summary>The folder of an earlier installation.</summary>
    public static string? Installed(Places p) { using var k = Registry.CurrentUser.OpenSubKey(p.Uninstall); return k?.GetValue("InstallLocation") is string s && File.Exists(Path.Combine(s, Exe)) ? s : null; }
    public static Wishes Now(Places p)
    {
        string? home = Installed(p); using var r = Registry.CurrentUser.OpenSubKey(p.Run); return new() { Folder = home ?? p.Home, Desktop = home is null || File.Exists(p.DesktopLink) || File.Exists(p.FormerDesktop), Menu = home is null || File.Exists(p.MenuLink) || File.Exists(p.FormerMenu), Autostart = r?.GetValue(RunName) is string };
    }
    private static bool Ours(string dir) => File.Exists(Path.Combine(dir, List)) || File.Exists(Path.Combine(dir, Exe));
    /// <summary>The folder really used: somebody else's folder gets a subfolder of our own.</summary>
    public static string Tidy(string dir)
    {
        string d; try { d = Path.GetFullPath(Environment.ExpandEnvironmentVariables(dir.Trim().Trim('"'))); } catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { throw new Trouble("Такого пути не бывает. Выберите другую папку.", e); }
        if (d.StartsWith(@"\\", StringComparison.Ordinal) || Path.GetPathRoot(d) is not { Length: > 0 }) throw new Trouble("Нужна папка на диске этого компьютера."); if (!Directory.Exists(Path.GetPathRoot(d))) throw new Trouble($"Диска {Path.GetPathRoot(d)} сейчас нет. Выберите другую папку."); d = d.Length > 3 ? d.TrimEnd('\\') : d; if (File.Exists(d)) throw new Trouble("По этому пути уже лежит файл. Выберите другую папку.");
        if (d.Length <= 3 || Directory.Exists(d) && !Ours(d) && Directory.EnumerateFileSystemEntries(d).Any(x => Path.GetFileName(x) is not (New or Was))) d = Path.Combine(d, "Dvadtsatka"); string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); if (Shell.Inside(d + "\\x", win)) throw new Trouble("В папку Windows программы не ставят. Выберите другую."); if (d.Length > 170) throw new Trouble("Слишком длинный путь. Выберите папку поближе."); return d;
    }
    public static long Free(string dir) { try { return new DriveInfo(Path.GetPathRoot(dir)!).AvailableFreeSpace; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return -1; } }

    // ---- installing
    public static string Install(Box box, Places p, Wishes w, Action<double, string> tell, CancellationToken stop)
    {
        string? before = Installed(p); string home = Tidy(w.Folder), fresh = Path.Combine(home, New), old = Path.Combine(home, Was); bool existed = Directory.Exists(home);
        try
        {
            tell(0, "Проверяю место на диске"); Sweep(); long free = Free(home); if (free >= 0 && free < box.Size + (30L << 20)) throw new Trouble($"На диске не хватает места: нужно {Mb(box.Size + (30L << 20))}, свободно {Mb(free)}."); Directory.CreateDirectory(home); Wipe(fresh); Heal(home, old); var hide = Directory.CreateDirectory(fresh); hide.Attributes |= FileAttributes.Hidden;
            long done = 0, all = Math.Max(1, box.Size); int slow = p.Test is not null && int.TryParse(Environment.GetEnvironmentVariable("SETUP_SLOW"), out int ms) ? ms : 0; foreach (var x in box.Pieces) { if (slow > 0) Thread.Sleep(slow); stop.ThrowIfCancellationRequested(); box.Unpack(x, Path.Combine(fresh, x.Path.Replace('/', '\\')), n => { done += n; tell(.88 * done / all, "Распаковываю файлы"); stop.ThrowIfCancellationRequested(); }); }
            Box.CopySelf(Path.Combine(fresh, Remover)); File.WriteAllLines(Path.Combine(fresh, List), box.Pieces.Select(x => x.Path).Concat(new[] { Remover, List }), new UTF8Encoding(false)); stop.ThrowIfCancellationRequested();
            tell(NoWayBack, "Прошу питомцев выйти на минутку"); Shell.SendPetsAway(home, p.Test ?? ""); /* pets started from any folder: two copies cannot live together; a test asks only its own */ tell(.92, "Расставляю всё по местам"); Swap(home, fresh, old); tell(.97, "Создаю ярлыки");
        }
        catch (Exception e) { Wipe(fresh); if (!existed) Drop(home); if (e is Trouble or OperationCanceledException) throw; if (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) throw new Trouble(e is UnauthorizedAccessException ? "Windows не даёт писать в эту папку. Выберите другую." : e.Message, e); throw; }
        string exe = Path.Combine(home, Exe); Put(w.Desktop, p.DesktopLink, exe); Put(w.Menu, p.MenuLink, exe); foreach (var l in new[] { p.FormerDesktop, p.FormerMenu }) if (Shell.TargetOf(l) is { } t && (Shell.Inside(t, home) || before is not null && Shell.Inside(t, before))) File.Delete(l);
        using (var k = Registry.CurrentUser.CreateSubKey(p.Run)) { if (w.Autostart) k.SetValue(RunName, $"\"{exe}\""); else if (k.GetValue(RunName) is not null) k.DeleteValue(RunName, false); }
        using (var k = Registry.CurrentUser.CreateSubKey(p.Uninstall)) { string r = Path.Combine(home, Remover); k.SetValue("DisplayName", Title); k.SetValue("DisplayIcon", exe); k.SetValue("DisplayVersion", box.Version); k.SetValue("InstallLocation", home); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)); k.SetValue("UninstallString", $"\"{r}\""); k.SetValue("QuietUninstallString", $"\"{r}\" --silent"); k.SetValue("EstimatedSize", (int)(box.Size >> 10), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord); }
        if (before is not null && !string.Equals(before.TrimEnd('\\'), home, StringComparison.OrdinalIgnoreCase)) Clear(before, (_, _) => { }); // they moved: the old home is emptied
        tell(1, "Готово"); return home;
    }
    private static void Put(bool want, string link, string exe) { if (want) Shell.Link(link, exe, "Три робота на рабочем столе"); else if (Shell.TargetOf(link) is { } t && string.Equals(t, exe, StringComparison.OrdinalIgnoreCase)) File.Delete(link); }

    /// <summary>The new files take the place of the old ones; if one of them cannot, everything goes back.</summary>
    private static void Swap(string home, string fresh, string old)
    {
        var back = new List<Tuple<string, string>>(); var hide = Directory.CreateDirectory(old); hide.Attributes |= FileAttributes.Hidden;
        void Move(string a, string b) { Directory.CreateDirectory(Path.GetDirectoryName(b)!); for (int i = 0; ; i++) try { File.Move(a, b); break; } catch (Exception e) when (i < 25 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(120); } back.Add(Tuple.Create(b, a)); }
        try
        {
            foreach (var f in Listed(home)) if (File.Exists(Path.Combine(home, f))) Move(Path.Combine(home, f), Path.Combine(old, f)); // also what the new version no longer has
            foreach (var f in Directory.GetFiles(fresh, "*", SearchOption.AllDirectories)) { string name = f.Substring(fresh.Length + 1), to = Path.Combine(home, name); if (File.Exists(to)) Move(to, Path.Combine(old, name)); Move(f, to); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { for (int i = back.Count - 1; i >= 0; i--) try { Directory.CreateDirectory(Path.GetDirectoryName(back[i].Item2)!); File.Move(back[i].Item1, back[i].Item2); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } if (!Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories).Any()) Wipe(old); throw new Trouble("Какой-то файл питомцев занят другой программой. Закройте питомцев и попробуйте ещё раз.", e); }
        Wipe(fresh); Wipe(old); foreach (var d in Directory.GetDirectories(home, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) Drop(d);
    }
    /// <summary>An update that was cut off in the middle (the power went out) left old files aside: whatever is missing comes back first.</summary>
    private static void Heal(string home, string old) { if (!Directory.Exists(old)) return; foreach (var f in Directory.GetFiles(old, "*", SearchOption.AllDirectories)) { string to = Path.Combine(home, f.Substring(old.Length + 1)); if (File.Exists(to)) continue; Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Move(f, to); } Wipe(old); }
    private static IEnumerable<string> Listed(string home)
    {
        string list = Path.Combine(home, List); if (!File.Exists(list)) return new string[0]; string root = home.TrimEnd('\\') + "\\"; return File.ReadAllLines(list, Encoding.UTF8).Where(x => x.Length > 0).Select(x => x.Replace('/', '\\')).Where(x => { try { return Path.GetFullPath(root + x).StartsWith(root, StringComparison.OrdinalIgnoreCase) && !Path.IsPathRooted(x); } catch (Exception e) when (e is ArgumentException or NotSupportedException) { return false; } }).ToArray();
    }
    /// <summary>Windows may hold a folder for a moment (an antivirus, the search index), so one try is not enough.</summary>
    private static void Wipe(string dir) { for (int i = 0; i < 12 && Directory.Exists(dir); i++) { if (i > 0) Thread.Sleep(80); try { Directory.Delete(dir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } } }
    private static void Drop(string dir) { try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    public static string Mb(long n) => n >= 10L << 30 ? $"{n >> 30} ГБ" : n >= 1L << 30 ? $"{n / (double)(1L << 30):0.0} ГБ" : $"{(n + (1 << 20) - 1) >> 20} МБ";

    // ---- removing
    /// <summary>Deletes the files of the list and the folders that become empty. Returns how many would not go.</summary>
    private static int Clear(string home, Action<double, string> tell)
    {
        var all = Listed(home).Where(x => !string.Equals(x, List, StringComparison.OrdinalIgnoreCase)).ToArray(); int left = 0, i = 0;
        foreach (var f in all) { string x = Path.Combine(home, f); for (int k = 0; File.Exists(x); k++) try { File.SetAttributes(x, FileAttributes.Normal); File.Delete(x); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (k >= (left > 0 ? 3 : 40)) { left++; break; } Thread.Sleep(120); } tell(.1 + .8 * ++i / all.Length, "Убираю файлы"); }
        if (left == 0) File.Delete(Path.Combine(home, List)); Wipe(Path.Combine(home, New)); Wipe(Path.Combine(home, Was)); foreach (var d in Directory.GetDirectories(home, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) Drop(d); Drop(home); return left;
    }
    /// <summary>Takes away only what the installer brought: files of the list, its shortcuts and its lines in the registry. Returns how many files would not go.</summary>
    public static int Remove(string home, Places p, bool settings, bool notes, Action<double, string> tell)
    {
        home = Path.GetFullPath(home).TrimEnd('\\'); if (!File.Exists(Path.Combine(home, List))) throw new Trouble("Здесь нет установленных питомцев."); tell(0, "Прощаюсь с питомцами"); Shell.SendPetsAway(home, null); int left = Clear(home, tell);
        foreach (var l in new[] { p.DesktopLink, p.MenuLink, p.FormerDesktop, p.FormerMenu }) if (Shell.TargetOf(l) is { } t && Shell.Inside(t, home)) File.Delete(l);
        using (var k = Registry.CurrentUser.OpenSubKey(p.Run, true)) if (k?.GetValue(RunName) is string v && Shell.Inside(v.Trim('"'), home)) k.DeleteValue(RunName, false);
        if (left == 0) { using var k = Registry.CurrentUser.OpenSubKey(p.Uninstall); if (k?.GetValue("InstallLocation") is string at && string.Equals(at.TrimEnd('\\'), home, StringComparison.OrdinalIgnoreCase)) Registry.CurrentUser.DeleteSubKeyTree(p.Uninstall, false); }
        if (settings) { Away(Path.Combine(p.Settings, "settings.json")); foreach (var f in Made(p)) Away(f); foreach (var d in new[] { "sites", "series" }.Select(x => Path.Combine(p.Settings, x)).Where(Directory.Exists)) { foreach (var i in Directory.GetDirectories(d, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) Drop(i); Drop(d); } } if (notes) { foreach (var f in Notes(p)) Away(f); Drop(Path.Combine(p.Settings, "notes_copies")); } if (settings || notes) Drop(p.Settings); tell(1, "Готово"); return left;
        void Away(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { left++; } }
    }
    /// <summary>What the pets made for themselves: small pictures of favourite sites, copies of added series and their pictures for the menu. Nothing else in these folders is touched.</summary>
    internal static List<string> Made(Places p)
    {
        var all = new List<string>(); string sites = Path.Combine(p.Settings, "sites"), series = Path.Combine(p.Settings, "series"); if (Directory.Exists(sites)) all.AddRange(Directory.GetFiles(sites, "*.png").Where(f => Path.GetFileNameWithoutExtension(f) is { Length: 24 } n && n.All(Uri.IsHexDigit)));
        if (Directory.Exists(series)) foreach (var f in Directory.GetFiles(series, "*.pets")) { all.Add(f); string id = Path.GetFileNameWithoutExtension(f), at = Path.Combine(series, id); if (Directory.Exists(at)) foreach (var d in Directory.GetDirectories(at, id + ".*")) all.AddRange(Directory.GetFiles(d, "*.png")); } return all;
    }
    /// <summary>The files in which the pets keep notes and their copies: these names and no others. Notes are the person's own words, they go only when asked for by name.</summary>
    public static List<string> Notes(Places p)
    {
        var all = new List<string>(); void Look(string dir, params string[] names) { if (Directory.Exists(dir)) foreach (var n in names) all.AddRange(Directory.GetFiles(dir, n)); } Look(p.Settings, "notes.json", "notes.json.new", "notes.old.json", "notes.damaged-*.json"); Look(Path.Combine(p.Settings, "notes_copies"), "notes-*.json"); return all;
    }
    /// <summary>The uninstaller cannot delete itself while it runs, so a copy in the temporary folder does the work. The copy (3 MB) stays there until the next installation or removal, or until Windows cleans the folder.</summary>
    public static void MoveOut(string home, string rest)
    {
        Sweep(); string t = Path.Combine(Path.GetTempPath(), Copy + ".exe"); if (File.Exists(t)) t = Path.Combine(Path.GetTempPath(), Copy + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
        File.Copy(Box.Self, t); Process.Start(new ProcessStartInfo(t, $"--from \"{home}\" {rest}") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
    private const string Copy = "Dvadtsatka-uninstall";
    /// <summary>Throws away the copies left by earlier removals; one that still runs stays.</summary>
    private static void Sweep() { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Copy + "*.exe")) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    public static void Launch(string home, Places p)
    {
        var i = new ProcessStartInfo(Path.Combine(home, Exe)) { WorkingDirectory = home, UseShellExecute = p.Test is null }; if (p.Test is { } t) { i.Arguments = $"--stats \"{Path.Combine(t, "stats.txt")}\""; i.EnvironmentVariables["PET_SETTINGS"] = Path.Combine(p.Settings, "settings.json"); } Process.Start(i);
    }
}

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
namespace Ustanovshchik;

internal static class Program
{
    /// <summary>
    /// Without words: a window. --silent [--dir folder] [--no-desktop] [--no-menu] [--autostart] installs without questions; the uninstaller also takes --settings and --notes (without them settings and notes stay).
    /// Codes: 0 done, 1 it did not work, 2 given up by the user. For tests: --test folder, --pages folder. For the author: --pack folder out.exe.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        string? After(string k) { int i = Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; } bool Has(string k) => args.Contains(k);
        try
        {
            if (Has("--pack")) { int i = Array.IndexOf(args, "--pack"); Box.Pack(args[i + 1], args[i + 2], After("--win8"), After("--win7"), After("--bootstrap")); return 0; }
            var places = new Places(After("--test")); if (places.Test is not null && Environment.GetEnvironmentVariable("SETUP_SOFT") is not null) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; string? from = After("--from"); using var box = from is null ? Box.Open(places.Test != null && Has("--win8"), After("--package")) : null; if (After("--pages") is { } pages) return new SetupWindow(places, box, box is null ? AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') : null).Pages(pages);
            if (box is null && from is null)
            {   // the exe that lives beside the pets
                string home = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); if (!File.Exists(Path.Combine(home, Job.List))) throw new Trouble(string.Equals(Path.GetFileName(Box.Self), Job.Remover, StringComparison.OrdinalIgnoreCase) ? "Рядом с этой программой нет установленных питомцев." : "Установщик скачан не полностью. Скачайте его ещё раз."); Job.MoveOut(home, string.Join(" ", args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a))); return 0;
            }
            if (Has("--silent"))
            {
                if (box is null) { int left = Job.Remove(from!, places, Has("--settings"), Has("--notes"), (_, _) => { }); return left == 0 ? 0 : 1; }
                var w = Job.Now(places); if (After("--dir") is { } dir) w.Folder = dir; if (Has("--no-desktop")) w.Desktop = false; if (Has("--no-menu")) w.Menu = false; if (Has("--autostart")) w.Autostart = true; Job.Install(box, places, w, (_, _) => { }, CancellationToken.None); return 0;
            }
            var win = new SetupWindow(places, box, from); new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(win); return win.Code;
        }
        catch (Exception e) { if (After("--log") is { } log) File.WriteAllText(log, e.ToString()); else if (!Has("--silent") && !Has("--pack")) MessageBox.Show(e is Trouble ? e.Message : "Установщик не смог начать работу.\n\n" + e.Message, Job.Title, MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
    }
}

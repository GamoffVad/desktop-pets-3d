using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Threading;
namespace Dvadtsatka;

/// <summary>Development tool, "--toss file kind [throws]": the real windows; one pet is taken, thrown hard and lands, again and again, and the time of every picture that reaches the screen is measured. Only on a desktop nobody sees.</summary>
internal static class Toss
{
    public static int Run(string file, string kind, int throws)
    {
        Chime.Mute = Sounds.Mute = true; Board.Apart = true; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var zoo = new Zoo(null); int bad = 0, run = -1; zoo.Ended += _ => app.Shutdown(bad); var trace = new List<(double T, int X, int Y)>(); var w = System.Diagnostics.Stopwatch.StartNew(); Vector2 to = default; double from = 0, last = 0; bool held = false; var log = new List<string>();
        var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(4) }; t.Tick += (_, _) =>
        {
            double now = w.Elapsed.TotalSeconds; float dt = (float)(now - last); last = now; if (now < 3 || zoo.Find(kind) is not { } p) return;
            if (run < 0 || now - from > 2.7) { if (run >= 0) Report(); if (++run == throws) { t.Stop(); File.WriteAllLines(file, log); zoo.Quit(); return; } from = now; lock (trace) trace.Clear(); p.Trace = trace; p.Do(m => { m.Position = m.Clamp(new(700, 900)); m.DragTo = to = m.Position; m.Dragged = held = true; }); }
            if (!held) return; double q = now - from; bool drop = q > .95; to += (q < .7 ? new Vector2(40, -160) : run % 3 == 2 ? new Vector2(1500, -1500) : new Vector2(4200, -2400)) * dt; held = !drop; p.Do(m => { m.DragTo = to; if (drop) m.Dragged = false; });
        }; t.Start(); app.Run(); return bad;
        void Report()
        {
            (double T, int X, int Y)[] a; lock (trace) a = [.. trace]; if (a.Length < 60) { bad++; log.Add($"FAIL throw {run}: only {a.Length} pictures"); return; } var gap = a.Zip(a.Skip(1), (x, y) => (y.T - x.T) * 1000).ToArray(); var s = gap.Order().ToArray(); double mid = s[s.Length / 2], most = s[^1]; int i = Array.IndexOf(gap, most); bool ok = most < 40; if (!ok) bad++;
            log.Add($"{(ok ? "ok  " : "FAIL")} {kind}, throw {run}: {a.Length} pictures, {mid:0.0} ms apart, 95 % under {s[(int)(s.Length * .95)]:0.0}, the longest gap {most:0.0} ms at {a[i].T - a[0].T:0.00} s");
        }
    }
}

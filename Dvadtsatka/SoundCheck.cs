using System.IO;
using System.Numerics;
namespace Dvadtsatka;

/// <summary>Development tool, "--sounds folder": plays every scene of every pet without a loudspeaker and looks at what would have been heard. No scene may be silent, no name may be missing, nothing may rattle.</summary>
internal static class SoundCheck
{
    public static int Run(string dir)
    {
        Directory.CreateDirectory(dir); Chime.Mute = Sounds.Mute = true; using var log = new StreamWriter(Path.Combine(dir, "sounds.txt")); int bad = 0; var names = Sounds.Names; var used = new HashSet<string>();
        void Say(bool ok, string s) { if (!ok) bad++; log.WriteLine((ok ? "ok   " : "FAIL ") + s); }
        // one play: what was heard and when
        void Hear(string what, float sec, Action<float> step, int least = 1)
        {
            var all = new List<(float T, string Name, float Loud)>(); Sounds.Heard = []; Sounds.Hummed.Clear(); for (int i = 0; i < sec * 60; i++) { step(i / 60f); foreach (var (n, _, l) in Sounds.Heard) all.Add((i / 60f, n, l)); Sounds.Heard.Clear(); }
            Sounds.Heard = null; foreach (var a in all) used.Add(a.Name); foreach (string h in Sounds.Hummed) used.Add(h); int most = 0; for (int i = 0; i < all.Count; i++) { int k = i; while (k < all.Count && all[k].T < all[i].T + 1) k++; most = Math.Max(most, k - i); }
            var miss = all.Select(a => a.Name).Concat(Sounds.Hummed).Where(n => !names.Contains(n)).Distinct().ToArray(); Say(all.Count >= least && miss.Length == 0 && most <= 13, $"{what}: {all.Count} sounds, at most {most} in a second{(miss.Length > 0 ? ", MISSING " + string.Join(" ", miss) : "")}  [{string.Join(" ", all.Take(14).Select(a => $"{a.Name}@{a.T:0.0}"))}]{(Sounds.Hummed.Count > 0 ? " ~ " + string.Join(" ", Sounds.Hummed) : "")}");
        }
        static T Calm<T>(T m, float x = 960) where T : Mind { m.Size = 400; m.Wander = false; m.Area = (0, 0, 1920, 1040); m.SetMood(Mood.Calm); m.Position = m.Clamp(new(x, 9999)); for (int i = 0; i < 60; i++) m.Step(1 / 60f, new(960, 60)); return m; }
        Mind New(int kind, int seed) => kind switch { 0 => Calm(new Brain(seed) { HasThings = true }), 1 => Calm(new NavBrain(seed)), _ => Calm(new RoverBrain(seed)) };
        string[] who = ["robot", "navigator", "rover"]; var mouse = new Vector2(960, 60);

        foreach (var (s, _, len, _) in Brain.Book) { if (s is Scene.Together) continue; var m = (Brain)New(0, 3); m.Demo(s); Hear("robot " + s, Math.Min(len, 14), _ => m.Step(1 / 60f, mouse)); }
        foreach (var (s, _, len, _, _) in NavBrain.Book) { if (s is NavScene.Together or NavScene.Point) continue; var m = (NavBrain)New(1, 5); if (s == NavScene.Poked) m.Poke(0); else m.Demo(s); Hear("navigator " + s, Math.Min(len, 14), _ => m.Step(1 / 60f, mouse)); }
        foreach (var (s, _, len, _, _) in RoverBrain.Book) { if (s is RoverScene.Together) continue; var m = (RoverBrain)New(2, 7); if (s == RoverScene.Poked) m.Poke(2); else m.Demo(s); Hear("rover " + s, Math.Min(len, 14), _ => m.Step(1 / 60f, mouse)); }
        for (int k = 0; k < 3; k++)
        {
            var m = New(k, 11); for (int i = 0; i < 7; i++) { int n = i; Hear($"{who[k]} click {i}", 1.5f, t => { if (t == 0) { if (m is NavBrain b) b.Poke(n); else if (m is RoverBrain c) c.Poke(n); else m.Poke(); } m.Step(1 / 60f, mouse); }); }
            m = New(k, 12); Hear(who[k] + " carried and thrown", 6, t => { m.Dragged = t is > .1f and < 2; m.DragTo = new(960 + 300 * MathF.Sin(t * 5), 420); m.Step(1 / 60f, mouse); }, 2);
            m = New(k, 13); Hear(who[k] + " is hit", 1, t => { if (t == 0) m.Hit(new(160, new(1, 0))); m.Step(1 / 60f, mouse); });
            m = New(k, 14); Hear(who[k] + " falls asleep and wakes", 190, t => { m.Step(1 / 60f, mouse); if (t > 185 && t < 185.01f) m.Wake(); }, 2);
            m = New(k, 15); Hear(who[k] + " goes over the screen", 6, t => { if (t == 0) m.Come(new(1800, 900)); m.Step(1 / 60f, mouse); }, 0); Say(Sounds.Hummed.Count > 0, who[k] + " is heard while it moves");
            m = New(k, 16); int count = 0; Sounds.Heard = []; for (int i = 0; i < 60 * 240; i++) m.Step(1 / 60f, mouse + new Vector2(200 * MathF.Sin(i * .01f), 0)); count = Sounds.Heard.Count; Sounds.Heard = null; Say(count < 420, $"{who[k]}: four minutes by itself, {count} sounds");
        }
        { var m = (Brain)New(0, 21); Hear("robot rolls the die", 4.5f, t => { if (t == 0) m.Roll(); m.Step(1 / 60f, mouse); }, 2); }
        foreach (var (kind, _, len, _, cast) in Company.Book) { if (kind is Duo.Snow or Duo.Feast or Duo.Party) continue; var s = new Scene2(3, who: cast); if (!s.Ask(kind, mouse)) { Say(false, kind + " does not begin"); continue; } double t0 = s.Crew.Now!.T0!.Value; Hear("together " + kind, len + .3f, _ => s.Step(mouse)); }
        log.WriteLine("never used here: " + string.Join(" ", names.Where(n => !used.Contains(n)))); return bad;
    }
}

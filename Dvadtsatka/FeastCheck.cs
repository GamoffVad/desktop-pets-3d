using System.IO;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--feast folder ...": pictures of the story without a window.</summary>
internal static partial class FeastCheck
{
    internal static int Run(string dir, string[] args) { Directory.CreateDirectory(dir); try { if (args.Length == 0) Parts(dir); else if (args[0] == "start") Start(dir); else if (args[0] == "graphics") Graphics(dir); else Film(dir, args); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(dir, "error.txt"), e.ToString()); return 1; } }
    private static void Start(string dir)
    {
        using var log = new StreamWriter(Path.Combine(dir, "start.txt")) { AutoFlush = true };
        int failures = 0;
        foreach (var (w, h, dpi, robot, nav, rover) in new[]
        {
            (1920, 1040, 1f, 300, 330, 330), (1366, 708, 1.25f, 300, 330, 330),
            (1280, 680, 1f, 300, 330, 420), (1920, 1008, 1.5f, 600, 200, 300),
            (1024, 728, 1f, 300, 330, 330), (2560, 1504, 2f, 300, 330, 330),
            (1024, 720, 1.5f, 640, 640, 640), (1920, 1040, 1f, 160, 640, 160)
        })
        foreach (var kind in new[] { Duo.Feast, Duo.Party }) foreach (int side in new[] { 1, -1 })
        {
            var s = new Scene2(3, (float)Math.Round(robot * Renderer.Air * dpi), (float)Math.Round(nav * NavRenderer.Air * dpi),
                area: (0, 0, w, h), who: "ABC", c: (float)Math.Round(rover * RoverRenderer.Air * dpi));
            Vector2 cursor = new(w / 2, h / 4);
            for (int i = 0; i < 3; i++)
            {
                var m = s.All[i];
                float x = m.Size * (1 + .9f * i);
                m.Position = m.Clamp(new(side > 0 ? w - x : x, h));
            }
            s.Go(.5f, _ => cursor);
            var original = s.All.Select(m => m.Size).ToArray();
            bool ok = s.Ask(kind, cursor) && s.Crew.Now?.Kind == kind; double long_ = kind == Duo.Party ? Story.PartyLong : Story.Long;
            log.WriteLine($"{w}x{h} x{dpi} {robot}/{nav}/{rover} side {side}: {s.Crew.Now?.Kind} {s.Time:0.00} {(ok ? "OK" : "FAIL " + s.Stood)}");
            if (!ok) { failures++; continue; }
            // Advance in increments below the stale-pet timeout. Check the end and the next request.
            var play = s.Crew.Now!;
            while (s.Time < play.T0 + long_ - 1)
            {
                s.Time += .95;
                s.Step(cursor);
                if (s.Crew.Now != play) throw new InvalidOperationException($"Interrupted at {s.Time - play.T0}");
            }
            s.Time = play.T0!.Value + long_;
            s.Step(cursor);
            s.Step(cursor);
            if (s.Crew.Now != null || !original.SequenceEqual(s.All.Select(m => m.Size)))
                throw new InvalidOperationException("The original sizes did not return");
        }
        var cold = new Scene2(7, who: "ABC");
        cold.Crew.WinterReady = false;
        cold.Crew.Ask(Duo.Feast);
        cold.Go(15, _ => new(960, 200));
        if (cold.Crew.Now is not { Kind: Duo.Feast, T0: null }) throw new InvalidOperationException("Cold start");
        cold.Crew.WinterReady = true;
        cold.Step(new(960, 200));
        if (cold.Crew.Now?.T0 == null) throw new InvalidOperationException("Still waiting");
        log.WriteLine("Cold start OK");
        if (failures != 0) throw new InvalidOperationException($"{failures} failed starts");
    }
    /// <summary>Lays pictures (BGRA, premultiplied) over a background and saves them.</summary>
    internal static void Save(string file, int w, int h, uint[] back, params (byte[] Px, int W, int H, int X, int Y)[] all)
    {
        var o = new byte[w * h * 4]; for (int i = 0; i < w * h; i++) { uint c = back[i % back.Length]; o[i * 4] = (byte)c; o[i * 4 + 1] = (byte)(c >> 8); o[i * 4 + 2] = (byte)(c >> 16); o[i * 4 + 3] = 255; }
        foreach (var (p, pw, ph, x0, y0) in all) for (int y = 0; y < ph; y++) for (int x = 0; x < pw; x++) { int X = x + x0, Y = y + y0; if (X < 0 || Y < 0 || X >= w || Y >= h) continue; int s = (y * pw + x) * 4, d = (Y * w + X) * 4; int a = 255 - p[s + 3]; for (int k = 0; k < 3; k++) o[d + k] = (byte)Math.Min(255, p[s + k] + o[d + k] * a / 255); }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, o, w * 4); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(file); e.Save(f);
    }
    internal static uint[] Wall(int w, int h, int kind) { var o = new uint[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float u = y / (float)h, v = x / (float)w; o[y * w + x] = kind == 1 ? 0xFFF4F4F6 : 0xFF000000 | (uint)(30 + 26 * u + 12 * v) << 16 | (uint)(58 + 34 * u) << 8 | (uint)(88 + 40 * u - 14 * v); } return o; }

    /// <summary>Single things: the tree folded, open, lit; bursts; powder; paper; a spark.</summary>
    internal static void Parts(string dir)
    {
        Directory.CreateDirectory(dir); using var r = new FeastRenderer(); int w = 1000, h = 900; r.Resize(w, h); var clock = System.Diagnostics.Stopwatch.StartNew(); Air Base(float t) => new() { Time = t, X = 500, Y = 880, Q = 2.4f, Scale = 1.2f, Half = 200, Fall = 1, Drift = 9 };
        void Draw(string n, Air a, int wall = 0) { var b = r.Shoot(a, false); var f = r.Shoot(a, true); Save(Path.Combine(dir, n + ".png"), w, h, Wall(w, h, wall), (b, w, h, 0, 0), (f, w, h, 0, 0)); }
        { var a = Base(30); a.Tree = true; a.TreeAt = new(-90, 10, 4); a.TreeSnow = 1; a.Hung = 1; a.Lit = 1; a.Burn = 1; a.Star = 1; for (int i = 0; i < r.Balls.Length; i++) { var q = r.Balls[i]; a.Things.Add(new(new[] { "ball_red", "ball_gold", "ball_blue", "ball_green" }[i % 4], Matrix4x4.CreateTranslation(a.TreeAt + new Vector3(q.X, q.Y, q.Z)), false)); } a.Things.Add(new("star", Matrix4x4.CreateTranslation(a.TreeAt + new Vector3(0, 0, 113)), false, 1)); a.Spots.Add(new(a.Px(a.TreeAt + new Vector3(0, 0, 126)), 90, new(1.5f, .95f, .35f), .8f, false)); a.Feet.Add(new(90, 0, 40, 1)); a.Feet.Add(new(-90, 10, 14, .5f)); Draw("tree_lit", a); Draw("tree_lit_white", a, 1); a.Burn = 0; a.Lit = 0; Draw("tree_dark", a); a.Folded = 1; a.Hung = 0; a.TreeSnow = 0; a.Things.Clear(); a.Spots.Clear(); Draw("tree_folded", a); }
        int k = 0; foreach (float t in new[] { .15f, .5f, 1.0f, 1.8f }) { var a = Base(70 + t); a.Veil = .8f; a.Fall = .4f; Vector3 red = new(2.6f, .25f, .18f), gold = new(2.4f, 1.35f, .35f), blue = new(.3f, .75f, 2.8f), green = new(.35f, 2.2f, .55f), pink = new(2.4f, .45f, 1.4f); a.Shots.Add(new("peony", 'f', new(260, 230), 11, t, false, red, gold, 1, 4, .03f, 2.1f, 1.3f)); a.Shots.Add(new("chrys", 'f', new(690, 250), 11, t, false, gold, blue, 1, 10, .05f, 1.9f, 1.2f)); a.Shots.Add(new("willow", 'f', new(500, 480), 9, t * 1.6f, false, gold, gold, 1, 12, .06f, 1.7f, 1.1f)); a.Shots.Add(new("heart", 'f', new(150, 560), 8, t, false, pink, pink, 1, 3, .03f, 2, 1.2f)); a.Shots.Add(new("crack2", 'f', new(840, 560), 8, t + .5f, false, gold, gold, 1, 1, .03f, 1.7f, 1.6f)); a.Shots.Add(new("crackle", 'f', new(840, 560), 8, t + .5f, false, green, green, 0, 4, .03f, 1.8f, 1)); for (int i = 0; i < 6; i++) a.Puffs.Add(new(new Vector2(260 + 60 * MathF.Cos(i), 230 + 50 * MathF.Sin(i * 1.7f)), 90 + 40 * t, 1 + t * 6, i, .30f * MathF.Min(1, t * 2), red * .25f * MathF.Exp(-t * 3), false)); a.Sky = gold * MathF.Exp(-t * 4); Draw("fire_" + k, a); if (k == 1) Draw("fire_white", a, 1); k++; }
        k = 0; foreach (float t in new[] { .08f, .3f, .8f, 1.6f }) { var a = Base(20 + t); a.Shots.Add(new("splash", 'w', new(260, 420), 160, t, true, new(1.5f), default, Size: 2.6f, Bright: 1)); a.Shots.Add(new("puff", 'w', new(560, 420), 200, t, true, new(1.5f), default, Size: 5, Bright: .5f)); a.Shots.Add(new("confetti", 'p', new(760, 560), 130, t, true, default, default, Size: 5)); a.Arcs.Add(new(new(200, 700), new(520, 640), 1, 1, 1.5f, 1, new(.3f, 1.3f, 2.2f))); a.Arcs.Add(new(new(200, 700), new(520, 640), 2, .7f, 1, 1.4f, new(.3f, 1.3f, 2.2f))); a.Things.Add(new("popper_red", Matrix4x4.CreateScale(1.4f) * Matrix4x4.CreateRotationY(.4f) * Matrix4x4.CreateTranslation(a.From(new(760, 590), 0)), true)); a.Things.Add(new("rocket_gold", Matrix4x4.CreateScale(1.2f) * Matrix4x4.CreateTranslation(a.From(new(120, 300), 0)), true)); a.Things.Add(new("snowball", Matrix4x4.CreateTranslation(a.From(new(400, 250), 0)), true)); a.Things.Add(new("cover_robot", Matrix4x4.CreateTranslation(a.From(new(850, 200), 0)), true)); a.Things.Add(new("cover_rover", Matrix4x4.CreateTranslation(a.From(new(600, 200), 0)), true)); Draw("small_" + k++, a); }
        File.WriteAllText(Path.Combine(dir, "feast.txt"), $"{r.Adapter}, {clock.ElapsedMilliseconds} ms\nclimb {string.Join(" ", r.Climb.Select(x => x.ToString("0")))}\n");
    }

    /// <summary>"--feast folder Feast|Snow from step count [seed width]": the pets and both layers as they lie on the screen.</summary>
    internal static void Film(string dir, string[] args)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture; var kind = Enum.Parse<Duo>(args[0]); float from = float.Parse(args[1], inv), step = float.Parse(args[2], inv); int count = int.Parse(args[3]), seed = args.Length > 4 ? int.Parse(args[4]) : 3, h = 1040, w = args.Length > 5 ? int.Parse(args[5]) : 1100;
        var s = new Scene2(seed, who: "ABC"); if (seed % 2 == 0) { s.A.Position = new(500, 700); s.B.Position.X = 1500; s.Go(.5f, _ => new(960, 200)); } /* whose birthday: name, age */ if (args.Length > 8) s.Crew.Guest = (args[7], int.Parse(args[8])); var cur = new Vector2(960, 200); using var r = new FeastRenderer(); r.Resize(w, h); s.Zoom(1); var story = new Story(r); var a = new Air(); var under = new Air(); var heap = new SnowHeap(); var none = new SnowPlay(1); for (int i = 0; i < 1000; i++) heap.Step([s.C.Show(s.Time)], (0, 0, 1920, h), i / 60.0); var log = new StringBuilder_(); story.Noise = (n, x, l) => log.Add($"{s.Time - s.Crew.Now!.T0:0.00} {n} {x:0.0} {l:0.0}"); if (!s.Ask(kind, cur) || s.Crew.Now?.Kind != kind) throw new InvalidOperationException($"plays {s.Crew.Now?.Kind}: " + s.Stood); double next = from; int k = 0; var clock = new System.Diagnostics.Stopwatch();
        while (s.Crew.Now is { T0: { } t0 } d && k < count)
        {
            s.Step(cur); if (s.Crew.Now is null) break; float t = (float)(s.Time - t0); var (x, y, z) = (s.A.Show(s.Time), s.B.Show(s.Time), s.C.Show(s.Time)); int left = (int)Math.Clamp((x.At.X + y.At.X) / 2 - w / 2f, 0, 1920 - w); story.Fill(a, d, t, x, y, z, s.Time, new(left, 0), w, h, 1); if (w >= 1920) { var desk = heap.Step([z], (0, 0, 1920, h), s.Time, true); a.Spread(w, desk.High); a.Fade *= Math.Clamp(t / 1.2f, 0, 1); if (a.Fade < .999f) { under.DesktopSnow(desk, [x, y, z], none, 1, t, false); under.Active = null; a.Under = under; } } if (t < next) continue; next += step; s.Draw(); clock.Restart(); var b = r.Shoot(a, false); var f = r.Shoot(a, true); double ms = clock.Elapsed.TotalMilliseconds;
            var p = s.Look(new(left + w / 2f, h / 2f), 1, w, h); var px = new byte[w * h * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)Math.Clamp(p[i], 0, 255); Save(Path.Combine(dir, $"{kind}_{k++:00}.png"), w, h, Wall(w, h, args.Length > 6 && args[6] == "1" ? 1 : 0), (b, w, h, 0, 0), (px, w, h, 0, 0), (f, w, h, 0, 0)); log.Add($"-- {t:0.00} picture {ms:0} ms");
        }
        File.WriteAllLines(Path.Combine(dir, "film.txt"), log);
    }
    private sealed class StringBuilder_ : List<string>;
}

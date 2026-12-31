using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] is not ("--stats" or "--parade")) Chime.Mute = Sounds.Mute = true; // a check is never heard
        if (args.Length > 1 && args[0] == "--check") return Check(args[1]); if (args.Length > 2 && args[0] == "--navigator") return NavCheck.Run(args[1], args[2], args[3..]); if (args.Length > 2 && args[0] == "--rover") return RoverCheck.Run(args[1], args[2], args[3..]); if (args.Length > 2 && args[0] == "--duo") return DuoCheck.Run(args[1], args[2], args[3..]); if (args.Length > 1 && args[0] == "--thumbs") return Thumbs.Make(args[1], args.Length > 2 ? args[2] : null); if (args.Length > 1 && args[0] == "--menu") return MenuTest.Run(args[1]); if (args.Length > 2 && args[0] == "--chores") return ChoreCheck.Run(args[1], args[2]); if (args.Length > 2 && args[0] == "--notes") return NoteCheck.Run(args[1], args[2]);
        if (args.Length > 1 && args[0] == "--sounds") return SoundCheck.Run(args[1]); if (args.Length > 1 && args[0] == "--snowball") return SnowCheck.Run(args[1], args.Length > 2 ? args[2] : "all"); if (args.Length > 1 && args[0] == "--feast") return FeastCheck.Run(args[1], args[2..]); if (args.Length > 1 && args[0] == "--fan") return FavCheck.Run(args[1]); if (args.Length > 2 && args[0] == "--gift") return GiftCheck.Run(args[1], args[2]); if (args.Length > 1 && args[0] == "--hands") return HandCheck.Run(args[1]); if (args.Length > 2 && args[0] == "--series") return PackCheck.Run(args[1], args[2]);
        if (args.Length > 2 && args[0] == "--toss") return Toss.Run(args[1], args[2], args.Length > 3 ? int.Parse(args[3]) : 8); if (args.Length > 0 && args[0] is not ("--stats" or "--parade")) return 2; /* an unknown word must not bring the pets onto the screen */ using var one = new Mutex(true, "Dvadtsatka.DesktopPet", out bool first); if (!first && args.Length == 0) return 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; int code = 0; void Fail(Exception e) { code = 1; if (args.Length == 0) MessageBox.Show("Двадцатка не смогла работать дальше.\n" + e.Message, "Двадцатка"); else File.AppendAllText(args[1], "FAIL " + e + "\n"); }
        try { NavBrain.Parade = args.Length > 1 && args[0] == "--parade"; var zoo = new Zoo(args.Length > 1 ? args[1] : null); zoo.Ended += e => { if (e is not null) Fail(e); app.Shutdown(code); }; } catch (Exception e) { Fail(e); return 1; }
        app.Run(); return code;
    }

    /// <summary>Self-test without a window: runs the behaviour with a scripted mouse, plays every scene, looks whether anything is cut off, saves pictures, measures the time of a picture.</summary>
    private static int Check(string dir)
    {
        Directory.CreateDirectory(dir); using var log = new StreamWriter(Path.Combine(dir, "check.txt")); int bad = 0; void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; }
        try
        {
            var model = RobotModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "robot.bin")); foreach (var c in model.Clips) Say(MathF.Abs(c.Value.Length - Brain.Lengths[c.Key]) < .05f, $"clip {c.Key} {c.Value.Length:0.00}s");
            using var r = new Renderer(model, new RobotRig(model)); log.WriteLine("adapter " + r.Adapter); int W = 0, H = 0; byte[] px = []; void Size(int h) { H = h; W = (int)(h * Renderer.Aspect); px = new byte[W * H * 4]; r.Resize(W, H); }
            bool lost = false; bool Draw(RobotPose p, bool gold = false) { var h = GCHandle.Alloc(px, GCHandleType.Pinned); bool ok = r.Draw(p, gold ? new(1.5f, .85f, .22f) : new(.12f, .85f, 1.4f), h.AddrOfPinnedObject(), W * 4); h.Free(); if (!ok && !lost) { lost = true; Say(false, $"a picture of {W}x{H} is lost: something reaches its border"); } return ok; }
            void Shot(string n, RobotPose p, bool gold = false, Brain? b = null) { for (int i = 0; i < 12 && b is not null; i++) { b.Step(1 / 60f, b.Head + new Vector2(180, -20)); Draw(p, gold); } Draw(p, gold); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, px, W * 4))); using var f = File.Create(Path.Combine(dir, n + ".png")); e.Save(f); }
            // the picture fades in the outer 5 %: whatever is bright just inside that frame would look cut off
            int Border() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; for (int x = bx; x < W - bx; x++) m = Math.Max(m, Math.Max(px[(by * W + x) * 4 + 3], px[((H - 1 - by) * W + x) * 4 + 3])); for (int y = by; y < H - by; y++) m = Math.Max(m, Math.Max(px[(y * W + bx) * 4 + 3], px[(y * W + W - 1 - bx) * 4 + 3])); return m; }
            void Raw(string n) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, px, W * 4))); using var f = File.Create(Path.Combine(dir, n + ".png")); e.Save(f); }
            Brain New(int s) { var b = new Brain(s) { Size = 480, Wander = false, HasThings = r.HasThings }; b.Position = new(960, 540); return b; } void Run(Brain b, float sec, Func<float, Vector2> at, Action? each = null) { for (float t = 0; t < sec; t += 1 / 60f) { b.Step(1 / 60f, at(t)); each?.Invoke(); } }

            Size(640);
            if (Environment.GetEnvironmentVariable("ONLY") == "fling")
            {   // carried and thrown hard to every side, at every angle and in every size: nothing reaches the border and no picture is lost
                var cells = new List<byte[]>(); int gone = 0, all = 0; string at = ""; foreach (int size in new[] { 180, 240, 330, 480 })
                {
                    Size((int)(size * Renderer.Air)); int worst = 0; for (int run = 0; run < 24; run++)
                    {
                        var b = New(60 + run); b.Size = H; const float hz = 1 / 60f; b.Area = (0, 0, 1920, 1040); b.Position = b.Clamp(new(960, 600)); b.DragTo = b.Position; b.Dragged = true; int lead = (int)(run * .32f / hz); float turn = run * 2.4f; var v = new Vector2(MathF.Cos(turn), MathF.Sin(turn) * .7f) * 4800; int back = 0;
                        for (int i = 0; i < lead + 110; i++) { if (i >= lead && i < lead + 34) { if (++back % 12 == 0) v = -v; b.DragTo += v * hz; } if (i == lead + 34) b.Dragged = false; b.Step(hz, new(10, 10)); if (i < lead) continue; all++; bool ok = Draw(b.Pose); int e = Border(); if (!ok) gone++; if (e > worst || !ok && cells.Count < 12) { if (e > worst) { worst = e; at = $"{size} px, throw {run}, {(i - lead) * hz:0.00} s"; } if (size == 330 && cells.Count < 12) cells.Add([.. px]); } }
                    }
                    log.WriteLine($"{size} px: the most at the border {worst} at {at}, lost so far {gone} of {all}"); Say(worst < 24 && gone == 0, $"thrown hard at {size} px: nothing is cut off, no picture is lost");
                }
                if (cells.Count > 0) { Size((int)(330 * Renderer.Air)); for (int i = 0; i < Math.Min(3, cells.Count); i++) { px = cells[i]; Raw("fling_" + i); } } return bad;
            }
            if (Environment.GetEnvironmentVariable("ONLY") == "type") { var q = New(10); int n = 0; Size(900); void Go(float sec, bool keys) => Run(q, sec, _ => new(960, 300), () => { q.Typed(keys && n++ % 9 == 0 ? 1 : 0); Draw(q.Pose); }); Go(1.6f, true); for (int f = 0; f < 15; f++) { Go(.05f, true); Shot("mime_" + f, q.Pose); } return bad; }
            if (Environment.GetEnvironmentVariable("ONLY") == "props")
            {
                Size(1100); Vector2 At(float t) => new(1150, 420); foreach (var (s, t) in new[] { (Scene.Read, 3.4f), (Scene.Balloon, 4), (Scene.Umbrella, 4), (Scene.Lens, 3.4f), (Scene.Butterfly, 5) }) { var q = New(40 + (int)s); q.Wander = true; q.Position = new(900, 520); Run(q, .3f, At); q.Demo(s); Run(q, t, At); Shot("prop_" + s, q.Pose); }
                return bad;
            }
            if (Environment.GetEnvironmentVariable("ONLY") == "colour")
            {
                // every frame of every scene: colour where nothing should be, and how much of the picture is green
                Size(int.Parse(Environment.GetEnvironmentVariable("SIDE") ?? "321")); int part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"); foreach (var (s, _, len, _) in Brain.Book)
                {
                    if ((int)s % 3 != part || Environment.GetEnvironmentVariable("SCENES") is { } only && !only.Split(',').Contains(s.ToString())) continue; var b = New(40 + (int)s); b.Wander = true; b.Position = new(900, 520); b.Window = () => (500, 640, 1500, 1000); Vector2 At(float t) => new(1150 + 160 * MathF.Sin(t * 2), 420 + 90 * MathF.Cos(t * 1.3f)); Run(b, .3f, At); b.Demo(s); int edge = 0, n = 0, green = 0, over = 0; float tg = 0, te = 0;
                    Run(b, (s == Scene.Type ? 7 : len) + .6f, At, () =>
                    {
                        n++; Draw(b.Pose); int e = 0, g = 0, o = 0; for (int y = 0; y < H; y += H > 500 ? 3 : 1) for (int x = 0; x < W; x += H > 500 ? 3 : 1) { int i = (y * W + x) * 4, B = px[i], G = px[i + 1], R = px[i + 2], A = px[i + 3]; if (G > R + 24 && G > B + 24) g++; if (Math.Max(R, Math.Max(G, B)) > A + 1) o++; if (x < W * .07f || x > W * .93f || y < H * .06f || y > H * .94f) e = Math.Max(e, Math.Max(R, Math.Max(G, B))); }
                        if (e > 60 && edge <= 60) Raw($"bad_{s}"); if (e > edge) { edge = e; te = n / 60f; } if (g > green) { green = g; tg = n / 60f; if (g > W * H / (H > 500 ? 540 : 60)) Shot($"green{part}_{s}", b.Pose); } over = Math.Max(over, o);
                    }); Say(edge < 14 && green < W * H / (H > 500 ? 540 : 60) && over == 0, $"{s}: {n} frames, colour at the border {edge} at {te:0.00} s, green pixels {green * 100f / W / H:0.00} % at {tg:0.00} s, brighter than alpha {over}");
                }
                return bad;
            }
            if (Environment.GetEnvironmentVariable("ONLY") == "arms") { var rig = new RobotRig(model); foreach (var (n, t, u) in new[] { (0f, 0f, 0f), (-60, 0, 0), (60, 0, 0), (0, 40, 0), (0, -40, 0), (0, 0, 40), (-60, 0, 30), (60, 0, 30) }) { var z = new RobotPose(); z.Add("arm_R", n, t, u); z.Add("arm_L", n, t, u); Draw(z); var a = Vector3.Transform(new(-37, -4, 27), z.ArmRNow); var b = Vector3.Transform(new(37, -4, 27), z.ArmLNow); log.WriteLine($"nod {n} tilt {t} turn {u}: right hand {a:0} left hand {b:0}"); } return bad; }
            var right = New(1); Run(right, 1.5f, t => new(1700 + t, 540)); Shot("look_right", right.Pose); Say(right.Pose.Look.X > 40, $"mouse on the right: head {right.Pose.Look.X:0}");
            var left = New(1); Run(left, 1.5f, t => new(500 - t, 900)); Shot("look_left_down", left.Pose); Say(left.Pose.Look.X < -30 && left.Pose.Look.Y > 15, $"mouse at the lower left: head {left.Pose.Look.X:0},{left.Pose.Look.Y:0}");
            var front = New(2); Run(front, 1.2f, t => front.Head + new Vector2(t, 0)); Shot("front", front.Pose);
            var pet = New(3); Run(pet, 2, t => pet.Head + new Vector2(45 * MathF.Sin(t * 14), 0)); Say(pet.Mood == Mood.Happy, "stroking makes happy"); Shot("happy", pet.Pose);
            var nap = New(4); Run(nap, 160, _ => new(300, 300)); Say(nap.Asleep, "falls asleep when nothing moves"); for (int i = 0; i < 12; i++) { nap.Step(1 / 60f, new(300, 300)); Draw(nap.Pose); } Shot("asleep", nap.Pose); Run(nap, .3f, t => nap.Head + new Vector2(100 + 400 * t, 0)); Say(!nap.Asleep, "wakes up from the mouse"); Shot("wake", nap.Pose);
            var die = New(5); int got = 0; die.Rolled += v => got = v; die.Roll(); Run(die, 2.2f, _ => new(960, 300)); Say(got is >= 1 and <= 20, $"die shows {got}"); Shot("die", die.Pose);
            var fly = New(6); fly.FlyTo(new(1700, 900)); Run(fly, .9f, t => new(200, 200)); Shot("fly", fly.Pose); fly.Demo(Scene.Look); fly.FlyTo(new(1700, 800)); Run(fly, 5, t => new(200, 200)); Say((fly.Position - fly.Clamp(new(1700, 800))).Length() < 30, $"arrives {fly.Position}");
            var poke = New(9); Run(poke, 1, _ => new(100, 100)); float y0 = poke.Position.Y, top = y0; poke.Poke(); Run(poke, .6f, _ => new(100, 100), () => top = Math.Min(top, poke.Position.Y)); Say(y0 - top > 20, $"a click makes the pet jump {y0 - top:0} px");
            var type = New(10); Run(type, 1, _ => new(960, 300)); int k = 0; Run(type, 3, _ => new(960, 300), () => { if (k++ % 9 == 0) type.Typed(1); else type.Typed(0); }); Say(type.Now == Scene.Type, "typing: the pet types along"); Shot("typing", type.Pose); for (int f = 0; f < 10; f++) { Run(type, .1f, _ => new(960, 300), () => type.Typed(k++ % 8 == 0 ? 1 : 0)); Shot("mime_" + f, type.Pose); } Run(type, 5, _ => new(960, 300), () => type.Typed(0)); Say(type.Now != Scene.Type, "typing stopped: the pet stops too");
            var rh = new KeyRhythm(); int st = 0; for (int i = 0; i < 20; i++) { if (rh.Stroke(1000 + i * 160)) st++; if (rh.Stroke(1000 + i * 160 + 85)) st++; } Say(st == 20, $"20 keys pressed: {st} strokes"); st = 0; for (int i = 0; i < 90; i++) if (rh.Stroke(9000 + i * 33)) st++; Say(st <= 3, $"a key held for three seconds: {st} strokes");
            var bold = New(7); bold.Wander = true; bool inside = true; var seen = new HashSet<Scene>(); Run(bold, 1500, t => new(960 + 900 * MathF.Sin(t * .7f), 540 + 480 * MathF.Sin(t * .9f)), () => { if (bold.Now is { } s) seen.Add(s); if (bold.Now != Scene.Peek) inside &= bold.Position.X is > 0 and < 1920 && bold.Position.Y is > 0 and < 1040; }); Say(inside, "25 minutes alone never leave the screen"); Say(seen.Count > 12, $"different scenes in that time: {seen.Count}"); Say(float.IsFinite(bold.Pose.Look.X + bold.Pose.Sway.X + bold.Position.X), "numbers stay finite");

            // every scene, picture by picture; first make sure the measure itself notices something at the border
            Size(320); front.Pose.Sprites.Add(new() { P = new(-172, -20, 100), Cell = Sprite.Heart, Size = 40, Age = .5f, Life = 9, Colour = new(2, 1, 1) }); Draw(front.Pose); Say(Border() > 60, $"the measure sees a sign at the border: {Border()}"); front.Pose.Sprites.Clear();
            foreach (var (s, name, len, _) in Brain.Book)
            {
                var b = New(20 + (int)s); b.Wander = true; b.Position = new(900, 520); b.Window = () => (500, 640, 1500, 1000); Vector2 At(float t) => new(1150 + 120 * MathF.Sin(t), 420 + 60 * MathF.Cos(t * 1.3f)); Run(b, .5f, At); b.Demo(s); int worst = 0, n = 0; float when = 0, total = s == Scene.Type ? 7 : len; bool hot = true;
                Run(b, total + .5f, At, () => { if (n++ % 4 != 0) return; Draw(b.Pose); int e = Border(); if (e > worst) { worst = e; when = n / 60f; } foreach (var q in b.Pose.Extra.Values) hot &= float.IsFinite(q.Turn.X + q.Turn.Y + q.Turn.Z); }); Say(worst < 14 && hot, $"scene {s}: light at the frame {worst} of 255 at {when:0.0} s"); 
            }
            Size(480); foreach (var (s, name, len, _) in Brain.Book) { var b = New(20 + (int)s); b.Wander = true; b.Position = new(900, 520); b.Window = () => (500, 640, 1500, 1000); b.Demo(s); float m = s switch { Scene.Flip or Scene.Barrel => .72f, Scene.Butterfly => 3.1f, Scene.Sneeze => 1.8f, Scene.Lens => 3.2f, Scene.Peek => 3.6f, _ => len * .5f }; Run(b, m, t => new(1150 + 20 * MathF.Sin(t), 420)); Shot("scene_" + s, b.Pose, false, b); }
            Size((int)(300 * Renderer.Air)); Draw(front.Pose); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 120; i++) { front.Step(1 / 60f, new(960 + i, 400)); Draw(front.Pose); } double ms = sw.Elapsed.TotalMilliseconds / 120; Say(ms < 8, $"one picture at {W}x{H} takes {ms:0.0} ms"); Say(px[3] == 0 && px[^1] == 0, "corners are transparent");
        }
        catch (Exception e) { log.WriteLine("FAIL " + e); bad++; }
        return bad;
    }
}

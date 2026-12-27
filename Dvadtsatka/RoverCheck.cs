using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--rover folder part [what]": looks at the rover without a window. Parts can run at the same time: poses, turn, face, film, play, edges, react, life, speed.</summary>
internal static class RoverCheck
{
    /// <summary>How deep (cm) does a thing stick in the lid or in the walls of the box? Its surface is tried point by point in the resting space of the lid and of the hull.</summary>
    internal static (float Deep, string What) Inside(RoverBody b, string name, Matrix4x4 m)
    {
        float worst = 0; string what = ""; Matrix4x4.Invert(b.Palette[b.M.Bone("lid")], out var lid); Matrix4x4.Invert(b.Palette[0], out var hull); static float Box(Vector3 p, Vector3 lo, Vector3 hi) => MathF.Min(MathF.Min(MathF.Min(p.X - lo.X, hi.X - p.X), MathF.Min(p.Y - lo.Y, hi.Y - p.Y)), MathF.Min(p.Z - lo.Z, hi.Z - p.Z));
        void Try(Vector3 local)
        {
            var w = Vector3.Transform(local, m); float d = Box(Vector3.Transform(w, lid), new(-21.4f, -12.2f, 51.8f), new(21.4f, 44.2f, 60.3f)); if (d > worst) { worst = d; what = "lid"; } var p = Vector3.Transform(w, hull);
            foreach (var (lo, hi, n) in new[] { (new Vector3(-21.5f, -41, 12), new Vector3(21.5f, -8.5f, 51), "front"), (new(-21.5f, 41, 12), new(21.5f, 45, 51), "back wall"), (new(-21.5f, -9, 12), new(-19, 42, 51), "right wall"), (new(19, -9, 12), new(21.5f, 42, 51), "left wall"), (new(-21.5f, -9, 12), new(21.5f, 42, 24.6f), "floor") }) { d = Box(p, lo, hi); if (d > worst) { worst = d; what = n; } }
        }
        if (name == "box") { for (int i = 0; i <= 8; i++) for (int j = 0; j <= 8; j++) for (int k = 0; k <= 8; k++) if (i % 8 == 0 || j % 8 == 0 || k % 8 == 0) Try(new((i / 4f - 1) * 11.5f, (j / 4f - 1) * 9, (k / 4f - 1) * 8.5f)); }
        else for (int i = 0; i < 90; i++) { float z = 1 - 2 * (i + .5f) / 90, r = MathF.Sqrt(1 - z * z), a = i * 2.399f; Try(new(r * MathF.Cos(a), r * MathF.Sin(a), z)); }
        return (worst, what);
    }

    public static int Run(string dir, string part, string[] what)
    {
        Directory.CreateDirectory(dir); using var log = new StreamWriter(Path.Combine(dir, $"rover_{part}{(what.Length > 0 ? what[0] : "")}.txt")); int bad = 0; void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; }
        try
        {
            RoverRenderer? r = null; int W = 0, H = 0; byte[] px = []; void Size(int h) { r ??= new(RoverBrain.Model); H = h; W = (int)(h * RoverRenderer.Aspect); px = new byte[W * H * 4]; r.Resize(W, H); }
            bool lost = false; bool Draw(RoverPose p) { var g = GCHandle.Alloc(px, GCHandleType.Pinned); bool ok = r!.Draw(p, g.AddrOfPinnedObject(), W * 4); g.Free(); if (!ok && !lost) { lost = true; Say(false, $"a picture of {W}x{H} is lost: something reaches its border"); } return ok; }
            void Sheet(string name, IReadOnlyList<byte[]> cells, int cols, int w, int h) { int rows = (cells.Count + cols - 1) / cols; var o = new byte[w * cols * h * rows * 4]; for (int i = 0; i < cells.Count; i++) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int a = (y * w + x) * 4, b = ((i / cols * h + y) * w * cols + i % cols * w + x) * 4, al = cells[i][a + 3]; bool edge = x == 0 || y == 0; for (int c = 0; c < 3; c++) o[b + c] = (byte)Math.Min(255, cells[i][a + c] + (edge ? 60 : c switch { 0 => 128, 1 => 116, _ => 104 }) * (255 - al) / 255); o[b + 3] = 255; } var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w * cols, h * rows, 96, 96, PixelFormats.Pbgra32, null, o, w * cols * 4))); using var f = File.Create(Path.Combine(dir, name + ".png")); e.Save(f); }
            RoverBrain New(int s, float size = 360) { var b = new RoverBrain(s) { Size = size, Wander = false, Area = (0, 0, 1920, 1040) }; b.SetMood(Mood.Calm); b.Position = b.Clamp(new(960, 9999)); for (int i = 0; i < 60; i++) b.Step(1 / 60f, new(860, 300)); return b; }
            void Go(RoverBrain b, float sec, Func<float, Vector2> at, Action<float>? each = null) { for (int i = 0; i < sec * 60; i++) { b.Step(1 / 60f, at(i / 60f)); each?.Invoke(i / 60f); } }
            Vector2 On(RoverBrain b, float x, float z) => new(b.Position.X + x * b.Size / RoverRenderer.Span, b.Position.Y - (z - RoverRenderer.FocusZ) * b.Size / RoverRenderer.Span); // centimetres to the screen
            int Foot() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; for (int x = bx; x < W - bx; x++) m = Math.Max(m, Light((H - 1 - by) * W + x)); return m; } int Border() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; for (int x = bx; x < W - bx; x++) m = Math.Max(m, Light(by * W + x)); for (int y = by; y < H - by; y++) m = Math.Max(m, Math.Max(Light(y * W + bx), Light(y * W + W - 1 - bx))); return m; } int Light(int i) => Math.Max(px[i * 4], Math.Max(px[i * 4 + 1], px[i * 4 + 2]));

            if (part == "poses")
            {
                Size(what.Length > 0 ? int.Parse(what[0]) : 700); var cells = new List<byte[]>(); void Shot(RoverBrain b) { Draw(b.Pose); cells.Add([.. px]); } foreach (var m in new[] { Mood.Calm, Mood.Bored, Mood.Happy, Mood.Surprised }) { var b = New(3); b.SetMood(m); Go(b, 1.6f, _ => On(b, -40, 130)); Shot(b); } Sheet("moods", cells, 2, W, H); cells.Clear();
                var n = New(4); Go(n, 146, _ => new(300, 300)); Say(n.Asleep, "asleep"); Shot(n); var d = New(5); d.DragTo = new(960, 500); d.Dragged = true; Go(d, .8f, t => new(960 + 300 * t, 500), t => d.DragTo = new(960 + 300 * t, 500)); Shot(d); Sheet("nap_drag", cells, 2, W, H); return bad;
            }
            if (part == "turn") { Size(520); var cells = new List<byte[]>(); foreach (var (f, lid, hatch) in new[] { (0f, 0f, 0f), (45, 0, 0), (74, 1, 0), (-74, 1, 0), (128, .6f, 1), (180, 0, 0) }) { var b = New(3); b.Try = h => { h.Face = f; h.LookShare = -0; h.Lid = lid; h.Hatch = hatch; }; Go(b, 2.8f, _ => On(b, 0, 58)); Draw(b.Pose); cells.Add([.. px]); } Sheet("turn", cells, 3, W, H); return bad; }
            if (part == "face")
            {   // every sign of the face, big
                Size(1300); int cw = W * 30 / 100, ch = H * 24 / 100, x0 = (W - cw) / 2, y0 = H * 60 / 100; byte[] Cut() { var o = new byte[cw * ch * 4]; for (int y = 0; y < ch; y++) Array.Copy(px, ((y0 + y) * W + x0) * 4, o, y * cw * 4, cw * 4); return o; } var cells = new List<byte[]>();
                foreach (var (m, open, smile, gape, text) in Enum.GetValues<Mouth>().Where(q => q > Mouth.Line).Select(q => (q, 1f, 0f, 0f, "")).Prepend((Mouth.None, 1, 0, 0, "НЕ КАНТОВАТЬ")).Prepend((Mouth.None, 1, 0, 0, "УГУ")).Prepend((Mouth.Line, .05f, .1f, 0, "")).Prepend((Mouth.Line, 1, 0, 1, "")).Prepend((Mouth.Line, .5f, -.5f, 0, "")).Prepend((Mouth.Line, 1, 1, 0, "")).Prepend((Mouth.Line, 1, .1f, 0, ""))) { var b = New(3); b.Try = h => { h.Face = 0; h.Shape = m; h.Open = open; h.Smile = smile; h.Gape = gape; h.Aim = .6f; h.LookShare = 0; h.Blinks = false; if (text != "") h.Words = 1; }; Go(b, 1.2f, _ => new(300, 300)); if (text != "") { b.Pose.Text = text; b.Pose.TextWeight = 1; } else b.Pose.TextWeight = 0; Draw(b.Pose); cells.Add(Cut()); } Sheet("face", cells, 6, cw, ch); return bad;
            }
            if (part == "film")
            {   // "film Scene [from step [size]]": the scene as a sheet of pictures
                var s = Enum.Parse<RoverScene>(what[0]); float from = what.Length > 1 ? F(what[1]) : 0, step = what.Length > 2 ? F(what[2]) : .4f; Size(what.Length > 3 ? int.Parse(what[3]) : 270); var b = New(11); b.Demo(s); float len = s == RoverScene.Delivery ? 13 : RoverBrain.Book.First(x => x.Scene == s).Length + (s == RoverScene.Type ? 2 : .3f); var cells = new List<byte[]>(); float next = from; int cols = H > 400 ? 3 : 6, max = H > 400 ? 9 : 36;
                Go(b, len, t => On(b, -60 + 20 * MathF.Sin(t), 120), t => { if (t >= next && cells.Count < max) { Draw(b.Pose); cells.Add([.. px]); next += step; } }); Sheet("film_" + s, cells, cols, W, H); return bad;
            }
            if (part == "play")
            {   // what the user does with it: lid, nose, above, stroke, drag, type, poke0 .. poke6, roll, main
                string w = what[0]; Size(270); var b = New(21); var cells = new List<byte[]>(); float next = 0, len = w == "main" ? 13 : w == "drag" ? 6 : w.StartsWith("poke") ? 2.9f : 5.6f; Func<float, Vector2> at = w switch { "lid" => t => On(b, 10 + 90 * MathF.Max(0, 1 - t), 78), "nose" => t => On(b, b.Self.FaceNow.X - 70 * MathF.Max(0, 1 - t), b.Self.FaceNow.Z), "above" => t => On(b, 30 * MathF.Sin(t * .5f), 142), "stroke" => t => On(b, 14 * MathF.Sin(t * 9), 62), "roll" or "main" => t => new(1500, 700), _ => t => On(b, 12, 50) };
                if (w.StartsWith("poke")) { Go(b, .3f, t => at(t)); b.Poke(int.Parse(w[4..5])); } int n = 0; if (w == "drag") { b.DragTo = b.Position; b.Dragged = true; } if (w == "roll") b.Come(new(1500, 700)); if (w == "main") b.Main();
                Go(b, len, t => at(t), t => { if (w == "type") b.Typed(n++ % 8 == 0 && t < 3 ? 1 : 0); if (w == "drag") { b.DragTo = new(960 + 240 * MathF.Sin(t * 2.6f), 760); if (t > 2.4f) b.Dragged = false; } if (t >= next && cells.Count < 24) { Draw(b.Pose); cells.Add([.. px]); next += len / 24; } }); Sheet("play_" + w, cells, 6, W, H); return bad;
            }
            if (part == "edges")
            {   // every picture of every scene: nothing cut at the border, finite numbers, no wheel under the ground
                Size(240); int k = int.Parse(what[0]), of = int.Parse(what[1]); if (k == 0) { var q = New(1); q.Pose.Sprites.Add(new() { P = new(-104, -20, 100), Cell = Sprite.Heart, Size = 30, Age = .5f, Life = 9, Colour = new(2, 1, 1) }); Draw(q.Pose); Say(Border() > 60, $"the measure sees a sign at the border: {Border()}"); }
                foreach (var (s, name, len, _, _) in RoverBrain.Book.Where(x => x.Scene != RoverScene.Together && x.Scene < RoverScene.Take)) for (int seed = 0; seed < (s == RoverScene.Poked ? 7 : 3); seed++)
                {
                    if (((int)s * 3 + seed) % of != k) continue; var b = New(60 + seed * 31 + (int)s); if (seed == 1) b.Position.X = 400; if (seed == 2) b.Position.X = 1700; if (s == RoverScene.Poked) b.Poke(seed); else if (s == RoverScene.Delivery) b.Main(); else b.Demo(s); int worst = 0, n = 0; float when = 0; bool fine = true; float low = 9, x0 = b.Position.X, far = 0;
                    Go(b, (s == RoverScene.Type ? 9 : len) + .8f, t => On(b, -60 + 60 * (seed % 3) + 40 * MathF.Sin(t), 90 + 40 * MathF.Cos(t * 1.3f)), t => { foreach (var m in b.Self.Palette) fine &= float.IsFinite(m.M11 + m.M41 + m.M42 + m.M43); foreach (var q in b.Self.WheelNow) low = Math.Min(low, q.Z - 10.77f); far = Math.Max(far, MathF.Abs(b.Position.X - x0)); if (n++ % 3 != 0) return; Draw(b.Pose); int e = Border(); if (e > worst) { worst = e; when = t; if (e > 30) Sheet($"cut_{s}{seed}", [[.. px]], 1, W, H); } }); Say(worst < 16 && fine && low > -1.6f, $"{s} {seed}: light at the frame {worst} of 255 at {when:0.0} s, wheels at least {low:0.0} cm over the ground, went {far:0} px");
                }
                return bad;
            }
            if (part == "react") { React(); return bad; }
            if (part == "angles") { Angles(); return bad; }
            if (part == "life")
            {
                foreach (var (m, seed) in new[] { (Mood.Bored, 1), (Mood.Happy, 2), (Mood.Calm, 3), (Mood.Sleepy, 4) })
                {
                    var b = New(seed); b.SetMood(m); b.Wander = true; b.Window = () => (500, 500, 1500, 1000); bool inside = true, fine = true; var seen = new List<RoverScene>(); var words = new HashSet<string>(); RoverScene? was = null; float slept = 0, jump = 0, slide = 0; string where = ""; Vector3? before = null;
                    Go(b, 1500, t => t % 300 > 240 ? new(400, 200) : new(960 + 900 * MathF.Sin(t * .37f), 540 + 480 * MathF.Sin(t * .53f)), t =>
                    {
                        var h = b.Self; if (b.Playing != was && b.Playing is { } p) seen.Add(p); was = b.Playing; words.Add(b.Shown); if (b.Asleep) slept += 1 / 60f; var o = b.Body; inside &= o.L >= -.5f && o.R <= 1920.5f && o.B <= 1040.5f && o.T >= -.5f; fine &= float.IsFinite(h.X + h.Y + h.Z + h.HeadNow.X + h.FlagNow.X + h.Yaw) && MathF.Abs(h.X) < 40 && h.Z is > -3 and < 200;
                        if (MathF.Abs(b.Velocity.X) > 20 && b.Standing) slide = Math.Max(slide, MathF.Abs(MathF.Cos(h.Yaw * .01745f)) * MathF.Abs(b.Velocity.X) * RoverRenderer.Span / b.Size); if (before is { } q) { float d = Vector3.Distance(h.HeadNow, q); if (d > jump) { jump = d; where = $"{b.Playing?.ToString() ?? "idle"} at {t:0.00}"; } } before = h.HeadNow;
                    });
                    int twice = 0; for (int i = 1; i < seen.Count; i++) if (seen[i] == seen[i - 1] && RoverBrain.Book.First(x => x.Scene == seen[i]).Weight > 0) twice++; Say(inside, $"{m}: 25 minutes alone never leave the screen"); Say(fine, $"{m}: numbers stay sane"); Say(seen.Distinct().Count() > (m == Mood.Sleepy ? 4 : 11), $"{m}: {seen.Count} scenes, {seen.Distinct().Count()} different, slept {slept:0} s, {words.Count} different words"); Say(twice == 0, $"{m}: the same scene twice in a row {twice}"); Say(jump < 9, $"{m}: the head moves at most {jump:0.0} cm in one picture ({where})"); Say(slide < 42, $"{m}: drives sideways at most {slide:0} cm/s");
                }
                return bad;
            }
            if (part == "speed") { Size((int)(330 * RoverRenderer.Air)); var b = New(1); b.Demo(RoverScene.Sky); Draw(b.Pose); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 240; i++) { b.Step(1 / 60f, new(960 + i, 400)); Draw(b.Pose); } double ms = sw.Elapsed.TotalMilliseconds / 240; sw.Restart(); for (int i = 0; i < 2400; i++) b.Step(1 / 60f, new(960 + i % 300, 400)); Say(ms < 8, $"{r!.Adapter}: one picture at {W}x{H} takes {ms:0.0} ms, thinking {sw.Elapsed.TotalMilliseconds / 2400:0.000} ms"); Say(px[3] == 0 && px[^1] == 0, "corners are transparent"); return bad; }
            if (part == "parcel")
            {   // the parcel and the ball go in and out through the open lid, never through the lid or a wall
                foreach (var s in Enum.GetValues<RoverScene>())
                {
                    float most = 0; string at = ""; int shown = 0; for (int seed = 0; seed < 4; seed++) foreach (float hz in new[] { 1 / 120f, 1 / 60f })
                    {
                        var b = New(70 + seed); if (s == RoverScene.Delivery) b.Main(); else b.Demo(s); for (float t = 0; t < 14; t += hz) { b.Step(hz, seed % 2 == 0 ? On(b, 60 - 120 * (seed / 2), 110) : new(1500, 700)); foreach (var (n, m) in b.Pose.Things) if (n is "box" or "ball") { shown++; var (deep, what_) = Inside(b.Self, n, m); if (deep > most) { most = deep; at = $"{n} in the {what_} at {t:0.00} s (seed {seed}, {b.State}), lid {b.Self.LidNow:0.00}"; } } }
                    }
                    if (shown > 0) Say(most < .8f, $"{s}: {(most < .8f ? "the thing passes freely" : $"{most:0.0} cm deep, {at}")}");
                }
                for (int i = 0; i < 6; i++) { var b = New(90 + i); b.Position = b.Clamp(new(960, 300)); b.DragTo = b.Position; b.Dragged = true; float most = 0; string at = ""; int shown = 0; Go(b, .4f + i * .3f, t => new(10, 10)); b.Dragged = false; for (float t = 0; t < 4; t += 1 / 120f) { b.Step(1 / 120f, new(10, 10)); foreach (var (n, m) in b.Pose.Things) { shown++; var (deep, what_) = Inside(b.Self, n, m); if (deep > most) { most = deep; at = $"in the {what_} at {t:0.00} s, lid {b.Self.LidNow:0.00}"; } } } Say(shown > 20 && most < .8f, $"let go from high up: parcel in {shown} pictures, {(most < .8f ? "it passes freely" : $"{most:0.0} cm deep {at}")}"); }
                return bad;
            }
            if (part == "fling")
            {   // carried and thrown hard to every side, at every angle and in every size: nothing reaches the border and no picture is lost
                var cells = new List<byte[]>(); int gone = 0, all = 0; string at = ""; foreach (int size in new[] { 180, 240, 330, 480 })
                {
                    Size((int)(size * RoverRenderer.Air)); int worst = 0; for (int run = 0; run < 24; run++)
                    {
                        var b = New(60 + run); b.Size = H; const float hz = 1 / 60f; b.Position = b.Clamp(new(960, 600)); b.DragTo = b.Position; b.Dragged = true; int lead = (int)(run * .32f / hz); float turn = run * 2.4f; var v = new Vector2(MathF.Cos(turn), MathF.Sin(turn) * .7f) * 4800; int back = 0;
                        for (int i = 0; i < lead + 110; i++) { if (i >= lead && i < lead + 34) { if (++back % 12 == 0) v = -v; b.DragTo += v * hz; } if (i == lead + 34) b.Dragged = false; b.Step(hz, new(10, 10)); if (i < lead) continue; all++; bool ok = Draw(b.Pose); int e = Math.Max(Border(), Foot()); /* a shadow has no colour of its own and may lie there */ if (!ok) gone++; if (e > worst || size == 330 && run % 2 == 0 && i == lead + 8) { if (e > 24 && size == 330 && cells.Count > 0) cells.RemoveAt(0); if (e > worst) { worst = e; at = $"side and top {Border()}, foot {Foot()}, {b.State} {b.Standing} z {b.Self.Z:0.0}, {size} px, throw {run}, {(i - lead) * hz:0.00} s, yaw {b.Self.Yaw:0}, roll {b.Self.Roll:0}, lid {b.Self.LidNow:0.00}"; } if (size == 330 && cells.Count < 12) cells.Add([.. px]); } }
                    }
                    log.WriteLine($"{size} px: the most at the border {worst} at {at}, lost so far {gone} of {all}"); Say(worst < 24 && gone == 0, $"thrown hard at {size} px: nothing is cut off, no picture is lost");
                }
                if (cells.Count > 0) { Size((int)(330 * RoverRenderer.Air)); Sheet("fling", cells, 4, W, H); } return bad;
            }
            throw new ArgumentException("Нет такой части: " + part);

            void Angles()
            {   // from which sides is it seen? Between the scenes with a mouse in use, and in every scene
                static float Off(float yaw) { yaw = MathF.Abs(yaw) % 360; return yaw > 180 ? 360 - yaw : yaw; } // 0: the face, 90: the side, 180: the back
                foreach (bool wander in new[] { false, true })
                {
                    var b = New(31); b.Wander = wander; int all = 0, side = 0, front = 0, back = 0, left = 0, turns = 0; float held = 999, longest = 0, since = 0, last = 0, calm = 0; Go(b, 900, t => new(960 + 800 * MathF.Sin(t * .11f) + 60 * MathF.Sin(t * 1.3f), 560 + 380 * MathF.Sin(t * .17f)), t =>
                    {
                        if (b.Playing is not null || !b.Standing) { since = t; held = 999; return; } float y = b.Self.Yaw, o = Off(y); all++; if (o < 32) front++; else if (o > 104) back++; else if (o >= 52) side++; if (MathF.Sin(y * .01745f) < 0) left++; calm = MathF.Abs(y - last) < .15f ? calm + 1 / 60f : 0; last = y; if (MathF.Abs(y - held) > 9 && calm > .3f) { if (held < 900) turns++; held = y; since = t; } longest = Math.Max(longest, t - since);
                    });
                    Say(side > .4 * all && front < .3 * all, $"between the scenes{(wander ? ", walking about" : "")}: side {100 * side / all} %, half {100 * (all - side - front - back) / all} %, face {100 * front / all} %, back {100 * back / all} %, to the left {100 * left / all} %"); Say(longest < 22, $"the same place of the body for at most {longest:0} s, {turns} new stances in 15 minutes");
                }
                int still = 0; var line = new List<string>(); foreach (var (s, name, len, _, _) in RoverBrain.Book.Where(x => x.Name.Length > 0 || x.Scene == RoverScene.Delivery)) { float hi = 0, side = 0, n = 0; var stands = new List<float>(); for (int seed = 0; seed < 3; seed++) { var b = New(70 + seed); b.Demo(s); float last = 0, calm = 0; Go(b, s == RoverScene.Type ? 9 : len, t => On(b, 100, 90), t => { if (b.Playing != s) return; float y = b.Self.Yaw, o = Off(y); if (t > 1) hi = Math.Max(hi, o); calm = MathF.Abs(y - last) < .3f ? calm + 1 / 60f : 0; last = y; y = MathF.IEEERemainder(y, 360); if (calm > .25f && stands.All(q => MathF.Abs(q - y) > 15)) stands.Add(y); n++; if (o is >= 52 and <= 104) side++; }); } if (stands.Count < 3 && hi < 170) still++; line.Add($"{(name == "" ? s.ToString() : name)} {string.Join(" ", stands.Select(q => $"{q:0}"))}{(hi > 170 ? " circle" : "")} side {100 * side / n:0} %"); }
                Say(still == 0, $"scenes in which it hardly turns: {still}; " + string.Join("; ", line));
            }
            void React()
            {
                HashSet<string> Words(RoverBrain q, float sec, Func<float, Vector2> at, Action<float>? each = null) { var o = new HashSet<string>(); Go(q, sec, at, t => { if (q.Shown.Length > 0) o.Add(q.Shown); each?.Invoke(t); }); return o; }
                // ---- it watches the mouse, the body follows slowly
                var b = New(1); var h = b.Self; Go(b, 3, t => On(b, 300, 60)); float right = h.Yaw; Go(b, 3, t => On(b, -300, 60)); Say(right > 10 && h.Yaw < -10, $"mouse on the right and on the left: turns {right:0} and {h.Yaw:0} degrees"); b = New(1); h = b.Self; b.Follow = false; Go(b, 1, t => On(b, 300, 60)); float y0 = h.Yaw; Go(b, 4, t => On(b, 300, 60)); Say(MathF.Abs(h.Yaw - y0) < 40, "with following turned off the mouse does not turn it");
                // ---- the pointer over the lid, at the glass, above, stroking, plucking the flag, circles, rushing past
                b = New(3); float lid = 0; var said = Words(b, 7, t => On(b, 12 + 60 * MathF.Max(0, 1 - t), 80), t => lid = Math.Max(lid, b.Self.LidNow)); Say(lid > .4f && said.Contains("КЛАДИТЕ"), $"mouse over the lid: opens {lid:0.00}, " + string.Join(", ", said)); b = New(4); int hearts = 0; Go(b, 9, t => On(b, b.Self.FaceNow.X - 60 * MathF.Max(0, 1 - t), b.Self.FaceNow.Z), t => { if (b.Self.Shape == Mouth.Heart) hearts++; }); Say(hearts > 30, $"mouse at the glass: a heart for {hearts / 60f:0.0} s");
                b = New(5); said = Words(b, 4, t => On(b, 40 * MathF.Max(0, 1 - t), 140)); Say(said.Any(x => x.StartsWith("ВЫСОТА")), "mouse above: the lidar measures, " + string.Join(", ", said)); b = New(6); hearts = 0; said = Words(b, 3, t => On(b, 12 * MathF.Sin(t * 12), 62), t => hearts = Math.Max(hearts, b.Pose.Sprites.Count(s => s.Cell == Sprite.Heart))); Say(hearts > 0 && b.Mood == Mood.Happy, $"stroking: {hearts} hearts, " + string.Join(", ", said));
                b = New(6); var tip = b.Self.FlagNow; float bend = 0; Go(b, .3f, t => On(b, tip.X - 60, tip.Z)); Go(b, .35f, t => On(b, tip.X - 60 + 340 * t, tip.Z)); Go(b, .5f, t => On(b, tip.X + 60, tip.Z), t => bend = Math.Max(bend, Vector3.Distance(b.Self.FlagNow, tip))); Say(bend > 4, $"the pointer plucks the flag: {bend:0.0} cm"); b = New(7); bool giddy = false; Go(b, 9, t => On(b, 90 * MathF.Cos(t * 5), 70 + 70 * MathF.Sin(t * 5)), t => giddy |= b.Playing == RoverScene.Dizzy); Say(giddy, "circles around it: giddy"); b = New(7); Go(b, .4f, t => On(b, -500, 45)); Go(b, .5f, t => On(b, -500 + 4000 * t, 45)); Say(b.Playing == RoverScene.Startle, $"mouse rushes past: {b.Playing}");
                // ---- clicks: the place decides
                foreach (var (kind, name) in new[] { (RoverBrain.Flag, "flag"), (RoverBrain.Lidar, "lidar"), (RoverBrain.Glass, "glass"), (RoverBrain.Wheels, "wheels") }) { b = New(8); h = b.Self; Vector3 P() => kind switch { RoverBrain.Flag => h.FlagNow, RoverBrain.Lidar => h.HeadNow, RoverBrain.Glass => h.FaceNow, _ => h.WheelNow[2] }; Go(b, 1.4f, t => On(b, P().X - 60 * MathF.Max(0, 1 - t / 1.2f), P().Z)); b.Poke(); Say(b.Playing == RoverScene.Poked && b.PokeKind == kind, $"click on the {name}: answer {b.PokeKind}"); } var kinds = new List<int>(); b = New(8); for (int i = 0; i < 9; i++) { Go(b, .3f, t => On(b, b.Self.Yaw > 0 ? -8 : 8, 40)); b.Poke(); kinds.Add(b.PokeKind); Go(b, 3, t => On(b, 200, 170)); } Say(kinds.Distinct().Count() >= 3, "clicks on the wall: " + string.Join(" ", kinds));
                // ---- the main button: brings a parcel to the mouse
                b = New(8); b.Main(); float x0 = b.Position.X, far = 0; int box = 0; said = Words(b, 25, t => new(1500, 700), t => { far = Math.Max(far, MathF.Abs(b.Position.X - x0)); if (b.Pose.Things.Any(q => q.Item1 == "box")) box++; }); Say(far > 300 && box > 60 && said.Contains("ДОСТАВКА") && b.Playing != RoverScene.Delivery, $"delivery: {far:0} px, box for {box / 60f:0.0} s, " + string.Join(", ", said));
                // ---- carried, thrown, landed, shaken, put on a window
                float Floor(float at) => at - 81.6f * b.Size / RoverRenderer.Span; b = New(9); b.DragTo = b.Position; b.Dragged = true; Go(b, 1, t => new(960 + 200 * t, 700 - 300 * t), t => b.DragTo = new(960 + 200 * t, 900 - 400 * t)); Say(b.Position.Y < 620, $"carried up to {b.Position.Y:0}"); b.Dragged = false; Go(b, 3, t => new(900, 200)); Say(b.Standing && MathF.Abs(b.Position.Y - Floor(1040)) < .6f, $"let go: falls and stands, {b.Position.Y - Floor(1040):0.0} px from the ground");
                b = New(10); b.DragTo = b.Position; b.Dragged = true; Go(b, 2, t => new(960, 600), t => b.DragTo = new(960 + 260 * MathF.Sin(t * 15), 600)); b.Dragged = false; bool dizzy = false; Go(b, 3, t => new(900, 200), _ => dizzy |= b.Playing == RoverScene.Dizzy); Say(dizzy, "shaken: dizzy after landing");
                b = New(11); (float, float, float, float)? win = (500, 600, 1500, 1000); b.Window = () => win; b.DragTo = b.Position; b.Dragged = true; Go(b, 1, t => new(960, 300), t => b.DragTo = new(960, 380)); b.Dragged = false; Go(b, 2, t => new(960, 300)); Say(b.Standing && MathF.Abs(b.Position.Y - Floor(600)) < 1, $"put on a window: stands on its edge, {b.Position.Y - Floor(600):0.0} px"); win = null; Go(b, 3, t => new(960, 300)); Say(b.Standing && MathF.Abs(b.Position.Y - Floor(1040)) < 1, "the window is gone: falls to the taskbar");
                b = New(12); b.DragTo = b.Position; b.Dragged = true; Go(b, .5f, t => new(960, 600), t => b.DragTo = new(960, 600)); Go(b, .2f, t => new(960 + 3000 * t, 600), t => b.DragTo = new(960 + 3000 * t, 600)); b.Dragged = false; Go(b, 4, t => new(900, 100)); Say(b.Body.R <= 1920.5f && b.Body.L >= 0 && b.Standing, $"thrown to the side: stays on the screen, {b.Body.R:0}");
                // ---- called: turns, then drives there; the wheels do not slide
                b = New(13); b.Come(new(1500, 700)); float t0 = 0, slip = 0; Go(b, 14, t => new(1500, 700), t => { if (t0 == 0 && MathF.Abs(b.Position.X - 1500) < 12) t0 = t; slip = Math.Max(slip, MathF.Abs(MathF.Cos(b.Self.Yaw * .01745f)) * MathF.Abs(b.Velocity.X) * RoverRenderer.Span / b.Size); }); Say(t0 is > 0 and < 11 && slip < 36, $"called: arrives in {t0:0.0} s, sideways at most {slip:0} cm/s");
                // ---- typing, menu, sleep
                b = New(14); int n = 0; Go(b, 3, t => new(960, 300), _ => b.Typed(n++ % 9 == 0 ? 1 : 0)); Say(b.Playing == RoverScene.Type, "typing: it types along"); float move = 0; Go(b, 2, t => new(960, 300), _ => { b.Typed(n++ % 9 == 0 ? 1 : 0); move = Math.Max(move, b.Self.WheelNow.Max(q => q.Z) - 10.77f); }); Say(move > .8f, $"wheels tap {move:0.0} cm high"); Go(b, 6, t => new(960, 300), _ => b.Typed(0)); Say(b.Playing != RoverScene.Type, "typing stopped: it stops too");
                b = New(15); b.Demo(RoverScene.Dance); b.Listen(true); Go(b, 1.4f, t => On(b, -300, 80)); Say(b.Playing is null, "the menu is open: it stops"); b.Listen(false); b = New(16); Go(b, 152, _ => new(300, 300)); Say(b.Asleep, "asleep when nothing moves for two and a half minutes"); Go(b, .3f, t => On(b, 100 - 300 * t, 60)); Say(!b.Asleep, "wakes up from the mouse");
                foreach (var (id, name) in RoverBrain.Book.Where(x => x.Name.Length > 0).Select(x => (x.Scene, x.Name))) { b = New(17); b.Demo(id.ToString()); Say(b.Playing == id, $"scene {name} starts from the menu"); }
            }
        }
        catch (Exception e) { log.WriteLine("FAIL " + e); bad++; }
        return bad; static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}

using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--navigator folder part [what]": looks at Navigator without a window. Parts can run at the same time: poses, eyes, film, play, edges, react, life, speed.</summary>
internal static class NavCheck
{
    public static int Run(string dir, string part, string[] what)
    {
        Directory.CreateDirectory(dir); using var log = new StreamWriter(Path.Combine(dir, $"nav_{part}{(what.Length > 0 ? what[0] : "")}.txt")); int bad = 0; void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; }
        try
        {
            NavRenderer? r = null; int W = 0, H = 0; byte[] px = []; void Size(int h) { r ??= new(NavBrain.Model); H = h; W = (int)(h * NavRenderer.Aspect); px = new byte[W * H * 4]; r.Resize(W, H); }
            bool lost = false; bool Draw(NavPose p) { var g = GCHandle.Alloc(px, GCHandleType.Pinned); bool ok = r!.Draw(p, g.AddrOfPinnedObject(), W * 4); g.Free(); if (!ok && !lost) { lost = true; Say(false, $"a picture of {W}x{H} is lost: something reaches its border"); } return ok; }
            void Sheet(string name, IReadOnlyList<byte[]> cells, int cols, int w, int h) { int rows = (cells.Count + cols - 1) / cols; var o = new byte[w * cols * h * rows * 4]; for (int i = 0; i < cells.Count; i++) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int a = (y * w + x) * 4, b = ((i / cols * h + y) * w * cols + i % cols * w + x) * 4, al = cells[i][a + 3]; bool edge = x == 0 || y == 0; for (int c = 0; c < 3; c++) o[b + c] = (byte)Math.Min(255, cells[i][a + c] + (edge ? 60 : c switch { 0 => 128, 1 => 116, _ => 104 }) * (255 - al) / 255); o[b + 3] = 255; } var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w * cols, h * rows, 96, 96, PixelFormats.Pbgra32, null, o, w * cols * 4))); using var f = File.Create(Path.Combine(dir, name + ".png")); e.Save(f); }
            NavBrain New(int s, float size = 360) { var b = new NavBrain(s) { Size = size, Wander = false, Area = (0, 0, 1920, 1040) }; b.SetMood(Mood.Calm); b.Position = b.Clamp(new(960, 9999)); for (int i = 0; i < 40; i++) b.Step(1 / 60f, new(960, 300)); return b; }
            void Go(NavBrain b, float sec, Func<float, Vector2> at, Action<float>? each = null) { for (int i = 0; i < sec * 60; i++) { b.Step(1 / 60f, at(i / 60f)); each?.Invoke(i / 60f); } }
            Vector2 On(NavBrain b, float x, float z) => new(b.Position.X + x * b.Size / NavRenderer.Span, b.Position.Y - (z - NavRenderer.FocusZ) * b.Size / NavRenderer.Span); // centimetres to the screen
            void Bring(NavBrain b, Func<Vector2> to) { var from = On(b, -200, 150); Go(b, .1f, _ => from); Go(b, .6f, t => Vector2.Lerp(from, to(), t / .6f)); }
            // colour in the outer 5 % is faded away: whatever is bright just inside would look cut off
            int Foot() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; for (int x = bx; x < W - bx; x++) m = Math.Max(m, Light((H - 1 - by) * W + x)); return m; } int Border() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; for (int x = bx; x < W - bx; x++) m = Math.Max(m, Light(by * W + x)); for (int y = by; y < H - by; y++) m = Math.Max(m, Math.Max(Light(y * W + bx), Light(y * W + W - 1 - bx))); return m; } int Light(int i) => Math.Max(px[i * 4], Math.Max(px[i * 4 + 1], px[i * 4 + 2]));

            if (part == "cross") return NavCross.Run(log, dir, what);
            if (part == "poses")
            {
                Size(what.Length > 0 ? int.Parse(what[0]) : 700); log.WriteLine("adapter " + r!.Adapter); var cells = new List<byte[]>(); void Shot(NavBrain b) { Draw(b.Pose); cells.Add([.. px]); }
                var a = New(1); Go(a, 1, _ => On(a, 10, 78)); Shot(a); Go(a, 1, t => On(a, 260, 150)); Shot(a); Go(a, 1, t => On(a, -260, 0)); Shot(a); Sheet("look", cells, 3, W, H); cells.Clear();
                foreach (var m in new[] { Mood.Bored, Mood.Calm, Mood.Happy, Mood.Sleepy }) { var b = New(3); b.SetMood(m); Go(b, 1.5f, _ => On(b, 0, 130)); Shot(b); } Sheet("moods", cells, 2, W, H); cells.Clear();
                var n = New(4); Go(n, 156, _ => new(300, 300)); Say(n.Asleep, "asleep"); Shot(n); var d = New(5); d.DragTo = new(960, 500); d.Dragged = true; Go(d, .8f, t => new(960 + 300 * t, 500), t => d.DragTo = new(960 + 300 * t, 500)); Shot(d); Sheet("nap_drag", cells, 2, W, H); return bad;
            }
            if (part == "human")
            {   // "human name name ...": the human motions as sheets, eight moments of each in a row
                Size(330); var cells = new List<byte[]>(); foreach (string n in what) { var c = NavBrain.Model.Clips[n]; for (int i = 0; i < 8; i++) { var b = New(3); float t0 = c.Length * i / (c.Loop ? 8f : 7f); b.Try = h => { h.Clear(); h.LookAt = new(60, -400, 74); h.Act = n; h.ActTime = t0; h.ActLegs = 1; h.LookShare = .3f; h.Rooted = true; h.Face = 24; }; Go(b, 1.6f, _ => new(960, 300)); Draw(b.Pose); cells.Add([.. px]); } } Sheet("human_" + what[0], cells, 8, W, H); return bad;
            }
            if (part == "reel")
            {   // "reel seconds name name ...": every motion as it runs, 25 pictures a second in one strip per motion
                bool near = what[0][0] == 'z'; Size(near ? 1150 : 400); float len = F(what[0].TrimStart('z')); int cw = near ? 480 : 300, ch = near ? 270 : 330, cx = (W - cw) / 2 + (near ? 40 : 0), cy = near ? (int)(H * .655f) : H - ch - 8; foreach (string n in what[1..])
                {
                    var b = New(3); var c = NavBrain.Model.Clips[n]; float t = 0; b.Try = h => { h.Clear(); h.LookAt = new(60 + 90 * MathF.Sin(t * 1.3f), -400, 74); h.Tint = NavBody.Ice; h.Rooted = true; h.Face = 24; h.ActLegs = 1; float k = t % (c.Length + .7f); h.Act = c.Loop || k < c.Length ? n : null; if (!c.Loop && h.Act is not null) h.ActTime = k; }; Go(b, 1, _ => new(960, 300)); int f = (int)(len * 25); var o = new byte[cw * ch * f * 4];
                    for (int i = 0; i < f; i++) { for (int j = 0; j < 4; j++) { t += .01f; b.Step(.01f, new(960, 300)); } Draw(b.Pose); for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) { int q = ((cy + y) * W + cx + x) * 4, d = ((i * ch + y) * cw + x) * 4, al = px[q + 3]; for (int z = 0; z < 3; z++) o[d + z] = (byte)Math.Min(255, px[q + z] + (z switch { 0 => 58, 1 => 46, _ => 40 }) * (255 - al) / 255); o[d + 3] = 255; } } File.WriteAllBytes(Path.Combine(dir, $"reel_{n}.raw"), o);
                }
                return bad;
            }
            if (part == "turn") { Size(520); var cells = new List<byte[]>(); foreach (float f in new[] { 0f, 45, 90, 135, 180, -45 }) { var b = New(3); b.Try = h => { h.Face = f; h.LookShare = -1; }; Go(b, 2.5f, _ => On(b, 0, 78)); Draw(b.Pose); cells.Add([.. px]); } Sheet("turn", cells, 3, W, H); return bad; }
            if (part == "hands")
            {   // arms and fingers in steps
                Size(1500); int cw = W * 44 / 100, ch = H * 34 / 100, x0 = (W - cw) / 2, y0 = H * 54 / 100; byte[] Cut() { var o = new byte[cw * ch * 4]; for (int y = 0; y < ch; y++) Array.Copy(px, ((y0 + y) * W + x0) * 4, o, y * cw * 4, cw * 4); return o; } var cells = new List<byte[]>(); foreach (int k in Enumerable.Range(0, 9)) { var b = New(3); b.Try = h => { h.LookAt = new(0, -400, 76); for (int s = 0; s < 2; s++) { float g = s == 0 ? 1 : -1; void Z(float z) => h.Wrist[s] = new(0, 0, z); switch (k) { case 1: h.Fist(s, 1); break; case 2: h.Hand[s] = NavBrain.Up(s); Z(-90); break; case 3: h.Hand[s] = NavBrain.Up(s); break; case 4: h.Hand[s] = NavBrain.Up(s); Z(90); break; case 5: h.Hand[s] = NavBrain.Up(s); h.Fist(s, 1); break; case 6: h.Hand[s] = new(g * 23 - 1.7f, -24, 46); h.Thumb(s); break; case 7: h.Hand[s] = new(g * 23 - 1.7f, -24, 46); h.Thumb(s); Z(-60); break; case 8: h.Hand[s] = new(g * 23 - 1.7f, -24, 46); h.Thumb(s); Z(60); break; } } }; Go(b, 1.6f, _ => On(b, 0, 78)); Draw(b.Pose); cells.Add(Cut()); } Sheet("hands", cells, 3, cw, ch); return bad;
            }
            if (part == "eyes")
            {   // every sign of the eyes, big
                Size(1500); int cw = W * 42 / 100, ch = H * 27 / 100, x0 = (W - cw) / 2, y0 = H * 41 / 100; byte[] Cut() { var o = new byte[cw * ch * 4]; for (int y = 0; y < ch; y++) Array.Copy(px, ((y0 + y) * W + x0) * 4, o, y * cw * 4, cw * 4); return o; } var cells = new List<byte[]>();
                foreach (var (e, lid, smile, tilt, aim) in new[] { (Eyes.Round, 1f, 0f, 0f, 0f), (Eyes.Round, .5f, 0, 0, 0), (Eyes.Round, 0, 0, 0, 0), (Eyes.Round, 1, 1, 0, 0), (Eyes.Round, .75f, 0, 16, 0), (Eyes.Heart, 1, 0, 0, 0), (Eyes.Star, 1, 0, 0, 0), (Eyes.Cross, 1, 0, 0, 0), (Eyes.Spiral, 1, 0, 0, 0), (Eyes.Arrow, 1, 0, 0, 1), (Eyes.Bar, 1, 0, 0, .6f), (Eyes.Lens, 1, 0, 0, .5f), (Eyes.Music, 1, 0, 0, 0), (Eyes.Ask, 1, 0, 0, 0) }) { var b = New(3); b.Try = h => { h.Shape = e; h.Lid = lid; h.Smile = smile; h.LidTilt = tilt; h.Aim = aim; h.LookAt = new(0, -500, 72); }; Go(b, 1.2f, _ => On(b, 0, 78)); for (int i = 0; i < 60 && b.Self.Blinking; i++) Go(b, .02f, _ => On(b, 0, 78)); Draw(b.Pose); cells.Add(Cut()); } Sheet("eyes", cells, 4, cw, ch); return bad;
            }
            if (part == "film")
            {   // "film Scene [from step [size]]": the scene as a sheet of pictures
                var s = Enum.Parse<NavScene>(what[0]); float from = what.Length > 1 ? F(what[1]) : 0, step = what.Length > 2 ? F(what[2]) : .4f; Size(what.Length > 3 ? int.Parse(what[3]) : 300); var b = New(11); b.Demo(s); float len = NavBrain.Book.First(x => x.Scene == s).Length + (s == NavScene.Type ? 1.5f : .3f); var cells = new List<byte[]>(); float next = from; int cols = H > 400 ? 3 : 6, max = H > 400 ? 9 : 30;
                Go(b, len, t => On(b, 30 + 20 * MathF.Sin(t), 110), t => { if (t >= next && cells.Count < max) { Draw(b.Pose); cells.Add([.. px]); next += step; } }); Sheet("film_" + s, cells, cols, W, H); return bad;
            }
            if (part == "play")
            {   // what the user does with him: shake, nose, above, stroke, drag, type, poke0 .. poke6, roll
                string w = what[0]; Size(300); var b = New(21); var cells = new List<byte[]>(); float next = 0; Func<float, Vector2> at = w switch { "shake" => t => On(b, -34 + 60 * MathF.Max(0, 1 - t), 24), "nose" => t => On(b, -4 - 70 * MathF.Max(0, 1 - t), 72), "above" => t => On(b, 30 * MathF.Sin(t * .5f), 142), "stroke" => t => On(b, 14 * MathF.Sin(t * 13), 92), "roll" => t => new(1500, 700), _ => t => On(b, 12, 70) };
                if (w.StartsWith("poke")) { Go(b, .3f, t => at(t)); b.Poke(int.Parse(w[4..5])); } int n = 0; if (w == "drag") { b.DragTo = b.Position; b.Dragged = true; } if (w == "roll") b.Come(new(1500, 700));
                Go(b, w == "drag" ? 5 : w.StartsWith("poke") ? 2.9f : 4.7f, t => at(t), t => { if (w == "type") b.Typed(n++ % 8 == 0 && t < 3 ? 1 : 0); if (w == "drag") { b.DragTo = new(960 + 240 * MathF.Sin(t * 2.6f), 760); if (t > 2.4f) b.Dragged = false; } if (t >= next && cells.Count < 24) { Draw(b.Pose); cells.Add([.. px]); next += w.StartsWith("poke") ? .24f : w == "roll" ? .12f : .4f; } }); Sheet("play_" + w, cells, 6, W, H); return bad;
            }
            if (part == "edges")
            {   // every picture of every scene: nothing cut at the border, finite numbers
                Size(232); int k = int.Parse(what[0]), of = int.Parse(what[1]); if (k == 0) { var q = New(1); q.Pose.Sprites.Add(new() { P = new(-86, -20, 100), Cell = Sprite.Heart, Size = 30, Age = .5f, Life = 9, Colour = new(2, 1, 1) }); Draw(q.Pose); Say(Border() > 60, $"the measure sees a sign at the border: {Border()}"); }
                foreach (var (s, name, len, _, _) in NavBrain.Book.Where(x => x.Scene < NavScene.Hold)) for (int seed = 0; seed < (s == NavScene.Poked ? 7 : 3); seed++)
                {
                    if (((int)s * 3 + seed) % of != k) continue; var b = New(60 + seed * 31 + (int)s); if (s == NavScene.Poked) b.Poke(seed); else b.Demo(s); int worst = 0, n = 0; float when = 0, wide = 0; bool fine = true;
                    Go(b, (s == NavScene.Type ? 9 : s == NavScene.Course ? 9 : len) + .8f, t => On(b, -60 + 60 * (seed % 3) + 40 * MathF.Sin(t), 90 + 40 * MathF.Cos(t * 1.3f)), t => { foreach (var h in b.Self.HandNow) wide = Math.Max(wide, MathF.Abs(h.X)); foreach (var m in b.Self.Palette) fine &= float.IsFinite(m.M11 + m.M41 + m.M42 + m.M43); if (n++ % 3 != 0) return; Draw(b.Pose); int e = Border(); if (e > worst) { worst = e; when = t; if (e > 40) Sheet($"cut_{s}{seed}", [px], 1, W, H); } }); Say(worst < 16 && fine, $"{s} {seed}: light at the frame {worst} of 255 at {when:0.0} s, hands reach {wide:0} cm");
                }
                return bad;
            }
            if (part == "react") { React(); return bad; }
            if (part == "life")
            {
                foreach (var (m, seed) in new[] { (Mood.Bored, 1), (Mood.Happy, 2), (Mood.Calm, 3), (Mood.Sleepy, 4) })
                {
                    var b = New(seed); b.SetMood(m); b.Wander = true; b.Window = () => (500, 500, 1500, 1000); bool inside = true, fine = true; var seen = new List<NavScene>(); var words = new HashSet<string>(); NavScene? was = null; float slept = 0, jump = 0, under = 0; string where = ""; Vector3? before = null;
                    Go(b, 1500, t => t % 300 > 240 ? new(400, 200) : new(960 + 900 * MathF.Sin(t * .37f), 540 + 480 * MathF.Sin(t * .53f)), t =>
                    {
                        var h = b.Self; if (b.Playing != was && b.Playing is { } p) seen.Add(p); was = b.Playing; words.Add(b.Shown); if (b.Asleep) slept += 1 / 60f; var o = b.Body; inside &= o.L >= -.5f && o.R <= 1920.5f && o.B <= 1040.5f && o.T >= -.5f; fine &= float.IsFinite(h.X + h.Y + h.Z + h.EyeNow.X + h.HandNow[0].X + h.TipNow.X) && MathF.Abs(h.X) < 40 && h.Z is > -3 and < 200; under = Math.Min(under, Math.Min(h.BootNow[0].Z, h.BootNow[1].Z));
                        if (before is { } q) { float d = Vector3.Distance(h.EyeNow, q); if (d > jump) { jump = d; where = $"{b.Playing?.ToString() ?? "idle"} at {t:0.00}, {q:0} to {h.EyeNow:0}, {h.Now}"; } } before = h.EyeNow;
                    });
                    int twice = 0; for (int i = 1; i < seen.Count; i++) if (seen[i] == seen[i - 1] && NavBrain.Book.First(x => x.Scene == seen[i]).Weight > 0) twice++; Say(inside, $"{m}: 25 minutes alone never leave the screen"); Say(fine && under > -2.5f, $"{m}: numbers stay sane, deepest sole {under:0.0} cm"); Say(seen.Distinct().Count() > (m == Mood.Sleepy ? 4 : 11), $"{m}: {seen.Count} scenes, {seen.Distinct().Count()} different, slept {slept:0} s, {words.Count} different words"); Say(twice == 0, $"{m}: the same scene twice in a row {twice}"); Say(jump < 16, $"{m}: the face moves at most {jump:0.0} cm in one picture ({where})");
                }
                return bad;
            }
            if (part == "speed") { Size((int)(300 * NavRenderer.Air)); var b = New(1); b.Demo(NavScene.Stars); Draw(b.Pose); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 240; i++) { b.Step(1 / 60f, new(960 + i, 400)); Draw(b.Pose); } double ms = sw.Elapsed.TotalMilliseconds / 240; sw.Restart(); for (int i = 0; i < 2400; i++) b.Step(1 / 60f, new(960 + i % 300, 400)); Say(ms < 8, $"{r!.Adapter}: one picture at {W}x{H} takes {ms:0.0} ms, thinking {sw.Elapsed.TotalMilliseconds / 2400:0.000} ms"); Say(px[3] == 0 && px[^1] == 0, "corners are transparent"); return bad; }
            if (part == "fling")
            {   // carried and thrown hard to every side, at every angle and in every size: nothing reaches the border and no picture is lost
                var cells = new List<byte[]>(); int gone = 0, all = 0; string at = ""; foreach (int size in new[] { 180, 240, 330, 480 })
                {
                    Size((int)(size * NavRenderer.Air)); int worst = 0; for (int run = 0; run < 24; run++)
                    {
                        var b = New(60 + run); b.Size = H; const float hz = 1 / 60f; b.Position = b.Clamp(new(960, 600)); b.DragTo = b.Position; b.Dragged = true; int lead = (int)(run * .32f / hz); float turn = run * 2.4f; var v = new Vector2(MathF.Cos(turn), MathF.Sin(turn) * .7f) * 4800; int back = 0;
                        for (int i = 0; i < lead + 110; i++) { if (i >= lead && i < lead + 34) { if (++back % 12 == 0) v = -v; b.DragTo += v * hz; } if (i == lead + 34) b.Dragged = false; b.Step(hz, new(10, 10)); if (i < lead) continue; all++; bool ok = Draw(b.Pose); int e = Math.Max(Border(), Foot()); /* a shadow has no colour of its own and may lie there */ if (!ok) gone++; if (e > worst || !ok && cells.Count < 12) { if (e > worst) { worst = e; at = $"{size} px, throw {run}, {(i - lead) * hz:0.00} s"; } if (size == 330 && cells.Count < 12) cells.Add([.. px]); } }
                    }
                    log.WriteLine($"{size} px: the most at the border {worst} at {at}, lost so far {gone} of {all}"); Say(worst < 24 && gone == 0, $"thrown hard at {size} px: nothing is cut off, no picture is lost");
                }
                if (cells.Count > 0) { Size((int)(330 * NavRenderer.Air)); Sheet("fling", cells, 4, W, H); } return bad;
            }
            throw new ArgumentException("Нет такой части: " + part);

            void React()
            {
                // ---- he watches the mouse
                var b = New(1); var h = b.Self; Go(b, 1.2f, t => On(b, 300, 90)); Say(h.Gaze.X > 25, $"mouse on the right: looks {h.Gaze.X:0}"); Go(b, 1.2f, t => On(b, -300, 190)); Say(h.Gaze.X < -25 && h.Gaze.Y < -8, $"mouse at the upper left: {h.Gaze.X:0},{h.Gaze.Y:0}"); b.Follow = false; float left = 0; Go(b, 3, t => On(b, -300, 190), t => { if (t > 1.5f) left += h.Gaze.X / 90; }); Say(left > -14, $"with following turned off he stops: {left:0}");
                b = New(1); var said = new HashSet<string>(); Go(b, 3, t => On(b, 200 * MathF.Cos(t), 90 + 90 * MathF.Sin(t)), t => said.Add(b.Shown)); Say(said.Any(x => x.StartsWith("КУРС")), "the glass shows the course: " + string.Join(", ", said.Where(x => x.Length > 0).Take(4)));
                // ---- handshake, nose, jump, stroke, antenna, circles, startle
                b = New(3); h = b.Self; float near = 999; bool shook = false; var hand = h.HandNow[1]; Bring(b, () => On(b, hand.X, hand.Z + 6)); Go(b, 3, t => On(b, hand.X, hand.Z + 6), t => { near = Math.Min(near, new Vector2(h.HandNow[1].X - hand.X, h.HandNow[1].Z - hand.Z - 6).Length()); shook |= b.Shown == "РАД ВСТРЕЧЕ"; }); Say(near < 6 && shook, $"mouse beside the hand: comes within {near:0.0} cm and shakes it");
                b = New(4); h = b.Self; int hearts = 0; Bring(b, () => On(b, -2, 72)); Go(b, 3, t => On(b, -2, 72), t => hearts = Math.Max(hearts, b.Pose.EyeC.Y == (float)Eyes.Heart ? 1 : 0)); Say(hearts > 0, "mouse at the nose: hearts in the eyes"); b = New(5); h = b.Self; float top = 0, arm = 0; Bring(b, () => On(b, 10, 142)); Go(b, 5, t => On(b, 10, 142), t => { top = Math.Max(top, b.Self.Z); arm = Math.Max(arm, b.Self.HandNow.Max(p => p.Z)); }); Say(top > 20 && arm > 75, $"mouse over the head: jumps {top:0} cm, hand up to {arm:0} cm");
                b = New(6); hearts = 0; Go(b, 2.5f, t => On(b, 16 * MathF.Sin(t * 14), 90), t => hearts = Math.Max(hearts, b.Pose.Sprites.Count(s => s.Cell == Sprite.Heart))); Say(hearts > 0 && b.Mood == Mood.Happy, $"stroking the helmet: {hearts} hearts"); b = New(6); h = b.Self; var tip = h.TipNow; float bend = 0; Go(b, .3f, t => On(b, tip.X - 60, tip.Z)); Go(b, .35f, t => On(b, tip.X - 60 + 340 * t, tip.Z)); Go(b, .5f, t => On(b, tip.X + 60, tip.Z), t => bend = Math.Max(bend, Vector3.Distance(b.Self.TipNow, tip))); Say(bend > 2.5f, $"the pointer plucks the antenna: {bend:0.0} cm");
                b = New(7); bool giddy = false; Go(b, 8, t => On(b, 90 * MathF.Cos(t * 5), 70 + 70 * MathF.Sin(t * 5)), t => giddy |= b.Playing == NavScene.Dizzy); Say(giddy, "circles around him: giddy"); b = New(7); Go(b, .4f, t => On(b, -500, 80)); Go(b, .5f, t => On(b, -500 + 4000 * t, 80)); Say(b.Playing == NavScene.Startle || b.Mood == Mood.Surprised, $"mouse rushes past: {b.Playing}");
                // ---- clicks: the place decides, else never twice the same
                foreach (var (kind, name) in new[] { (NavBrain.Antenna, "antenna"), (NavBrain.Lamp, "lamp"), (NavBrain.Boots, "boots"), (NavBrain.Five, "hand") }) { b = New(8); h = b.Self; var p = kind switch { NavBrain.Antenna => h.TipNow, NavBrain.Lamp => h.LampNow, NavBrain.Boots => h.BootNow[0] + new Vector3(0, 0, 8), _ => h.HandNow[1] }; Go(b, 1.6f, t => On(b, p.X - 90 * MathF.Max(0, 1 - t / 1.4f), p.Z)); b.Poke(); Say(b.Playing == NavScene.Poked && b.PokeKind == kind, $"click on the {name}: answer {b.PokeKind}"); } var kinds = new List<int>(); b = New(8); for (int i = 0; i < 9; i++) { Go(b, .3f, t => On(b, 6, 45)); b.Poke(); kinds.Add(b.PokeKind); Go(b, 3, t => On(b, 200, 170)); } Say(kinds.Distinct().Count() >= 4, "clicks on the chest: " + string.Join(" ", kinds)); b.Main(); Say(b.Playing == NavScene.Course, "the main button: lays a course");
                b = New(8); b.Demo(NavScene.Course); float x0 = b.Position.X, far = 0; bool holo = false; said.Clear(); Go(b, 10, t => On(b, 100, 90), t => { far = Math.Max(far, MathF.Abs(b.Position.X - x0)); holo |= b.Pose.Rays.Any(q => q.Kind == Ray.Compass); said.Add(b.Shown); }); Say(far > 300 && holo && said.Contains("НА МЕСТЕ") && b.Playing is null, $"course: compass, {far:0} px, " + string.Join(", ", said.Where(q => q.Length > 0)));
                // ---- carried, thrown, landed, shaken, put on a window
                b = New(9); b.DragTo = b.Position; b.Dragged = true; Go(b, 1, t => new(960 + 200 * t, 700 - 300 * t), t => b.DragTo = new(960 + 200 * t, 900 - 400 * t)); Say(b.Position.Y < 620 && b.Self.Dangle > .7f, $"carried up to {b.Position.Y:0}, legs hang"); b.Dragged = false; Go(b, 2, t => new(900, 200)); float floor = 1040 - NavRenderer.FocusZ * b.Size / NavRenderer.Span; Say(b.Standing && MathF.Abs(b.Position.Y - floor) < .6f, $"let go: falls and stands, {b.Position.Y - floor:0.0} px from the ground"); Go(b, 3, t => new(900, 200)); Say(b.Self.Dangle < .02f && b.Self.Z < 40, "legs on the ground again");
                b = New(10); b.DragTo = b.Position; b.Dragged = true; Go(b, 2, t => new(960, 600), t => b.DragTo = new(960 + 260 * MathF.Sin(t * 15), 600)); b.Dragged = false; bool dizzy = false; Go(b, 3, t => new(900, 200), _ => dizzy |= b.Playing == NavScene.Dizzy); Say(dizzy, "shaken: dizzy after landing");
                b = New(11); (float, float, float, float)? win = (500, 600, 1500, 1000); b.Window = () => win; b.DragTo = b.Position; b.Dragged = true; Go(b, 1, t => new(960, 300), t => b.DragTo = new(960, 380)); b.Dragged = false; Go(b, 2, t => new(960, 300)); float sill = 600 - NavRenderer.FocusZ * b.Size / NavRenderer.Span; Say(b.Standing && MathF.Abs(b.Position.Y - sill) < 1, $"put on a window: stands on its edge, {b.Position.Y - sill:0.0} px"); win = null; Go(b, 3, t => new(960, 300)); Say(b.Standing && MathF.Abs(b.Position.Y - floor) < 1, "the window is gone: falls to the taskbar");
                b = New(12); b.DragTo = b.Position; b.Dragged = true; Go(b, .5f, t => new(960, 600), t => b.DragTo = new(960, 600)); Go(b, .2f, t => new(960 + 3000 * t, 600), t => b.DragTo = new(960 + 3000 * t, 600)); b.Dragged = false; Go(b, 4, t => new(900, 100)); Say(b.Body.R <= 1920.5f && b.Body.L >= 0 && b.Standing, $"thrown to the side: stays on the screen, {b.Body.R:0}");
                // ---- called: skates there; the wheels turn as fast as the road runs
                b = New(13); b.Come(new(1500, 700)); float t0 = 0, turnMost = 0; Go(b, 12, t => new(1500, 700), t => { if (MathF.Abs(b.Position.X - 1500) > 12) t0 = t; turnMost = Math.Max(turnMost, b.Self.Yaw); }); Say(MathF.Abs(b.Position.X - 1500) < 12 && turnMost > 40, $"called: arrives in {t0:0.0} s, turned {turnMost:0} degrees along the road");
                // ---- typing
                b = New(14); int n = 0; Go(b, 3, t => new(960, 300), _ => b.Typed(n++ % 9 == 0 ? 1 : 0)); Say(b.Playing == NavScene.Type, "typing: he types along"); float low = 999, high = -999; Go(b, 2, t => new(960, 300), _ => { b.Typed(n++ % 9 == 0 ? 1 : 0); float z = b.Self.HandNow.Min(p => p.Z); low = Math.Min(low, z); high = Math.Max(high, z); }); Say(high - low > 1.2f, $"hands go up and down {high - low:0.0} cm"); Go(b, 6, t => new(960, 300), _ => b.Typed(0)); Say(b.Playing != NavScene.Type, "typing stopped: he stops too");
                // ---- menu, sleep, waking
                b = New(15); b.Demo(NavScene.Dance); b.Listen(true); Go(b, 1.4f, t => On(b, -300, 80)); Say(b.Playing is null && b.Self.Gaze.X < -20, "the menu is open: he stops and looks at it"); b.Listen(false); b = New(16); Go(b, 152, _ => new(300, 300)); Say(b.Asleep, "asleep when nothing moves for two and a half minutes"); Go(b, .3f, t => On(b, 100 - 300 * t, 60)); Say(!b.Asleep, "wakes up from the mouse");
                foreach (var (id, name) in NavBrain.Book.Where(x => x.Name.Length > 0).Select(x => (x.Scene, x.Name))) { b = New(17); b.Demo(id.ToString()); Say(b.Playing == id, $"scene {name} starts from the menu"); }
            }
        }
        catch (Exception e) { log.WriteLine("FAIL " + e); bad++; }
        return bad; static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}

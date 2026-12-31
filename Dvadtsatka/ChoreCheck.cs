using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--chores folder rover|navigator|robot": what a pet does with notes. Pictures of every such scene, and whether the card comes at the right moment.</summary>
internal static class ChoreCheck
{
    public static int Run(string dir, string who)
    {
        Directory.CreateDirectory(dir); using var log = new StreamWriter(Path.Combine(dir, $"chores_{who}.txt")); int bad = 0; void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; }
        try
        {
            RoverRenderer? a = who == "rover" ? new(RoverBrain.Model) : null; NavRenderer? n = who == "navigator" ? new(NavBrain.Model) : null; Renderer? r = null; if (who == "robot") { var m = RobotModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "robot.bin")); r = new(m, new RobotRig(m)); }
            int H = 300, W = (int)(H * (a is not null ? RoverRenderer.Aspect : n is not null ? NavRenderer.Aspect : Renderer.Aspect)); var px = new byte[W * H * 4]; a?.Resize(W, H); n?.Resize(W, H); r?.Resize(W, H);
            void Draw(Mind b) { var g = GCHandle.Alloc(px, GCHandleType.Pinned); nint p = g.AddrOfPinnedObject(); if (b is RoverBrain x) a!.Draw(x.Pose, p, W * 4); else if (b is NavBrain y) n!.Draw(y.Pose, p, W * 4); else if (b is Brain z) r!.Draw(z.Pose, new(.12f, .85f, 1.4f), p, W * 4); g.Free(); }
            string Text(Mind b) => b switch { RoverBrain x => x.Pose.TextWeight > .5f ? x.Pose.Text : "", NavBrain y => y.Pose.TextWeight > .5f ? y.Pose.Text : "", _ => "" } ?? "";
            int Border() { int m = 0, bx = (int)(W * .052f) + 1, by = (int)(H * .052f) + 1; int L(int i) => Math.Max(px[i * 4], Math.Max(px[i * 4 + 1], px[i * 4 + 2])); for (int x = bx; x < W - bx; x++) m = Math.Max(m, L(by * W + x)); for (int y = by; y < H - by; y++) m = Math.Max(m, Math.Max(L(y * W + bx), L(y * W + W - 1 - bx))); return m; }
            Mind New(int s, bool wander = false, float x = 960) { Mind b = who switch { "rover" => new RoverBrain(s), "navigator" => new NavBrain(s), _ => new Brain(s) { HasThings = r!.HasThings } }; b.Size = 360; b.Wander = wander; b.Area = (0, 0, 1920, 1040); b.SetMood(Mood.Calm); b.Position = b.Clamp(new(x, who == "robot" ? 540 : 9999)); for (int i = 0; i < 40; i++) b.Step(1 / 60f, new(960, 300)); return b; }
            void Sheet(string name, List<byte[]> cells, int cols) { int rows = (cells.Count + cols - 1) / cols; var o = new byte[W * cols * H * rows * 4]; for (int i = 0; i < cells.Count; i++) for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int f = (y * W + x) * 4, t = ((i / cols * H + y) * W * cols + i % cols * W + x) * 4, al = cells[i][f + 3]; for (int c = 0; c < 3; c++) o[t + c] = (byte)Math.Min(255, cells[i][f + c] + (x == 0 || y == 0 ? 60 : c switch { 0 => 128, 1 => 116, _ => 104 }) * (255 - al) / 255); o[t + 3] = 255; } var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(W * cols, H * rows, 96, 96, PixelFormats.Pbgra32, null, o, W * cols * 4))); using var s = File.Create(Path.Combine(dir, name + ".png")); e.Save(s); }

            // ---- the whole of one: pictures, the moment of the card, the words, the light at the border
            (float Ready, int Times, HashSet<string> Words, float End, float X) Play(Mind b, Chore c, Vector2? at, float free, float sec, string? film = null, bool type = false)
            {
                float ready = -1, end = -1, now = 0; int times = 0, worst = 0, i = 0; var words = new HashSet<string>(); var cells = new List<byte[]>(); bool attend = c is Chore.Fan or Chore.Offer; if (attend) b.Listen(true); /* as the program does it */ b.Work(c, at, () => { times++; if (ready < 0) ready = now; });
                for (; now < sec; i++, now = i / 60f) { if (free > 0 && now >= free && now - 1 / 60f < free) { if (attend) b.Listen(false); b.Work(Chore.Release, null, null); } if (type && i % 9 == 0) b.Typed(1); b.Step(1 / 60f, new(960 + 40 * MathF.Sin(now), 420)); words.Add(Text(b)); if (b.State is "calm" or "" || !IsWork(b.State)) { if (end < 0 && now > .3f) end = now; } if (film is not null && i % 4 == 0) { Draw(b); worst = Math.Max(worst, Border()); if (i % (int)(sec * 60 / 18 / 4 * 4) < 4 && cells.Count < 18) cells.Add([.. px]); } }
                if (film is not null) { Sheet($"chore_{who}_{film}", cells, 6); Say(worst < 16, $"{film}: light at the frame {worst} of 255"); } return (ready, times, words, end, b.Position.X);
            }
            bool IsWork(string s) => s is "Take" or "Bring" or "Soon" or "Found" or "Chest" or "Offer" or "Cheer" or "Hold" or "Point" or "Wave" or "Clap";

            // the fan of favourites: a hand goes up to the side where the fan is, the light comes from it, and it goes down when the fan is closed
            foreach (var (name, dx, dy) in new[] { ("up", 0, -200), ("left", -200, -40), ("right", 200, -40), ("down", 90, 190), ("down_left", -120, 160) })
            {
                var b = New(31); var rest = b.Source - b.Position; var p = Play(b, Chore.Fan, b.Position + new Vector2(dx, dy), 0, 3, $"fan_{name}"); var up = b.Source - b.Position; bool box = who == "rover"; Say(box ? up.Y > -120 : up.Y < rest.Y + (who == "robot" ? 40 : -20) && MathF.Abs(up.X) > 25 && (dx >= -60 || up.X < 0) && (dx <= 60 || up.X > 0), $"fan {name}: the light goes {rest:0} -> {up:0}"); var body = b.Body; Say(b.Source.X > body.L - 40 && b.Source.X < body.R + 40 && b.Source.Y > body.T - 40, $"fan {name}: the light {b.Source:0} is at the body {body.L:0} {body.T:0} {body.R:0} {body.B:0}");
                float far = 0; var was = b.Source; for (int i = 0; i < 60 * 160; i++) { b.Step(1 / 60f, new(960, 420)); if (who == "robot" && i < 900) Draw(b); if (i > 60) far = Math.Max(far, (b.Source - was).Length()); was = b.Source; } Say(far < 6 && (who == "rover" || IsWork(b.State)), $"fan {name}: held for 160 s, {b.State}, the light never jumps: {far:0.0}"); b.Listen(false); b.Work(Chore.Release, null, null); for (int i = 0; i < 90; i++) b.Step(1 / 60f, new(960, 420)); Say(!IsWork(b.State), $"fan {name}: let go: {b.State}");
            }
            // a link or an icon is dragged over it, dropped, known already, no good
            {
                var over = Play(New(41), Chore.Offer, new(1060, 480), 2, 4, "offer"); Say(over.End is > 1.9f and < 3.3f && (who == "robot" || over.Words.Contains(who == "rover" ? "КЛАДИТЕ" : "ДАВАЙТЕ!")), $"something hangs over it for 2 s; it waits till {over.End:0.0} s: {string.Join(" ", over.Words)}");
                var q = New(42); q.Work(Chore.Offer, new(1060, 480), null); for (int i = 0; i < 60; i++) q.Step(1 / 60f, new(1060, 480)); q.Work(Chore.Release, null, null); q.Step(1 / 60f, new(1060, 480)); var got = Play(q, Chore.Got, null, 0, 4.5f, "got"); Say(got.End is > 1.5f and < 4.4f && (who == "robot" || got.Words.Any(w => w.Contains("В ЛЮБИМОЕ"))), $"a new favourite: {got.End:0.0} s {string.Join(" ", got.Words)}");
                var had = Play(New(43), Chore.Had, null, 0, 3, "had"); var miss = Play(New(44), Chore.Miss, null, 0, 3, "miss"); Say(who == "robot" || had.Words.Any(w => w.StartsWith("УЖЕ ЕСТЬ")) && miss.Words.Contains("НЕ ПОНЯЛ"), $"known already: {string.Join(" ", had.Words)}; no good: {string.Join(" ", miss.Words)}");
            }
            if (who == "rover")
            {
                var b = New(1); var p = Play(b, Chore.Take, null, 0, 4, "take"); Say(p.Words.Contains("ПРИНЯТО") && p.End is > 2.5f and < 3.8f, $"a note goes into the box, {p.End:0.0} s");
                p = Play(New(2), Chore.Bring, new(960, 500), 6, 9, "bring"); Say(p.Times == 1 && p.Ready is > .2f and < 2 && p.Words.Contains("ПОРА!") && p.End is > 6.2f and < 7.6f, $"it brings a note: the card comes at {p.Ready:0.0} s, once; let go at 6 s it ends at {p.End:0.0} s");
                p = Play(New(3, true, 300), Chore.Bring, new(1500, 500), 7, 10, "bring_far"); Say(p.Times == 1 && p.Ready is > 1 and < 4.5f && p.X > 700, $"from far away it drives nearer: 300 -> {p.X:0}, the card at {p.Ready:0.0} s");
                p = Play(New(4), Chore.Bring, new(960, 500), 0, 22); Say(p.End is > 10 and < 19, $"nobody answers: it closes the lid by itself at {p.End:0.0} s"); 
                p = Play(New(5), Chore.Soon, null, 0, 5, "soon"); Say(p.Words.Contains("СКОРО"), "ten minutes before: the flag"); p = Play(New(6), Chore.Found, null, 0, 6, "found"); Say(p.Times == 1 && p.Words.Contains("ЕЩЁ НУЖНО?"), $"a forgotten note is found, the question at {p.Ready:0.0} s");
                var o = (RoverBrain)New(7); p = Play(o, Chore.Open, null, 3, 5, "open"); Say(p.End is > 3.3f and < 4.6f && o.Self.LidNow < .05f, $"the box is open as long as one looks, then shuts: {p.End:0.0} s"); p = Play(New(8), Chore.Offer, null, 2, 3.5f, "offer"); Say(p.Words.Contains("КЛАДИТЕ") && p.End < 3.2f, "something is held over it: the lid is up");
                p = Play(New(9), Chore.Cheer, null, 0, 4, "cheer"); Say(p.Words.Contains("ВСЁ ГОТОВО"), "a list is done");
                // whatever comes between, the card is never lost
                foreach (var (name, act) in new (string, Action<Mind>)[] { ("a scene goes on", m => { m.Demo("Dance"); for (int i = 0; i < 60; i++) m.Step(1 / 60f, new(500, 300)); }), ("asleep", m => { for (int i = 0; i < 60 * 160; i++) m.Step(1 / 60f, new(500, 300)); }), ("it is being carried", m => { m.DragTo = new(900, 500); m.Dragged = true; m.Step(1 / 60f, new(900, 500)); }), ("the box is open", m => { m.Work(Chore.Open, null, null); for (int i = 0; i < 60; i++) m.Step(1 / 60f, new(500, 300)); }) }) { var q = New(20); act(q); p = Play(q, Chore.Bring, new(960, 400), 5, 7); Say(p.Times == 1 && p.Ready < 3, $"{name}: the card comes at {p.Ready:0.0} s"); }
                { var q = New(21); int got = 0; q.Work(Chore.Bring, new(960, 400), () => got++); q.Step(1 / 60f, new(500, 300)); q.Work(Chore.Take, null, null); Say(got == 1, "another chore at once: the first card still comes"); got = 0; var w = New(22); w.Work(Chore.Found, null, () => got++); for (int i = 0; i < 20; i++) w.Step(1 / 60f, new(500, 300)); w.Poke(); for (int i = 0; i < 300; i++) w.Step(1 / 60f, new(500, 300)); Say(got == 1, $"a click in the middle of it: the card comes {got} time"); }
                { var q = (RoverBrain)New(23); var lid = new Vector2(q.Position.X, q.Position.Y - (74 - RoverRenderer.FocusZ) * q.Size / RoverRenderer.Span); for (int i = 0; i < 10; i++) q.Step(1 / 60f, lid); bool on = q.OnLid; for (int i = 0; i < 10; i++) q.Step(1 / 60f, lid + new Vector2(0, 110)); Say(on && !q.OnLid, "a double click on the lid is told from one on the front"); var s = q.Source; float Z(float z) => q.Position.Y - (z - RoverRenderer.FocusZ) * q.Size / RoverRenderer.Span; Say(MathF.Abs(s.X - q.Position.X) < 80 && s.Y < Z(34) && s.Y > Z(80), $"the light comes from the box: {s - q.Position:0}"); }
            }
            else if (who == "navigator")
            {
                var p = Play(New(1), Chore.Hold, new(960, 500), 8, 10, "hold", true); Say(p.Words.Contains("ПИШИТЕ") && p.End is > 8.2f and < 9, $"holds the card while one writes; let go at 8 s he ends at {p.End:0.0} s"); p = Play(New(2), Chore.Hold, null, 0, 12); Say(p.End < 0, "and does not get tired");
                p = Play(New(3, true, 400), Chore.Point, new(1300, 600), 0, 9, "point"); Say(p.Words.Contains("ЗАМЕТКА!") && p.X is > 700 and < 1300, $"goes to a card that waits and points at it: 400 -> {p.X:0}"); p = Play(New(4), Chore.Point, new(960, 640), 0, 6, "point_near"); Say(p.Words.Contains("ЗАМЕТКА!") && p.End is > 3 and < 6, $"beside it: {p.End:0.0} s");
                p = Play(New(5), Chore.Cheer, null, 0, 4, "cheer"); Say(p.Words.Contains("ВСЁ ГОТОВО!"), "a list is done"); var q = (NavBrain)New(6); Say(MathF.Abs(q.Source.X - q.Position.X) < 40, $"the light comes from his lamp: {q.Source - q.Position:0}");
            }
            else
            {
                var p = Play(New(1, true), Chore.Wave, new(400, 500), 0, 7, "wave"); Say(p.X is > 420 and < 760, $"flies to a card that waits: 960 -> {p.X:0}"); p = Play(New(2), Chore.Choose, null, 0, 5, "choose"); Say(p.Times == 1 && p.Ready is > 1 and < 1.5f, $"throws the die, then the card comes: {p.Ready:0.0} s"); p = Play(New(3), Chore.Cheer, null, 0, 4, "cheer"); Say(p.End > 1, "claps when a list is done");
                var q = New(4); int got = 0; q.Work(Chore.Choose, null, () => got++); q.Step(1 / 60f, new(500, 300)); q.Work(Chore.Choose, null, () => got++); for (int i = 0; i < 300; i++) q.Step(1 / 60f, new(500, 300)); Say(got >= 1, $"twice at once: {got}");
            }
        }
        catch (Exception e) { Say(false, e.ToString()); } return bad > 0 ? 1 : 0;
    }
}

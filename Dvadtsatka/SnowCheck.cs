using System.IO;
using System.Numerics;
namespace Dvadtsatka;

/// <summary>Development tool, "--snowball folder [part]": rolls and throws snowballs at the real pets without a window; "film" makes pictures of it.</summary>
internal static class SnowCheck
{
    private sealed class Game
    {
        public readonly Scene2 S; public readonly SnowPlay Play; public readonly SnowHeap Heap = new(); public SnowBed Bed; public Vector2 Mouse = new(960, 300); public readonly List<string> Heard = []; public readonly List<(double T, string Id, string What)> Told = [];
        public Game(int seed) { S = new(seed, who: "ABC"); Play = new(seed + 5) { Noise = (n, x, l) => { if (!(x is >= -1 and <= 1 && l is > 0 and <= 1)) throw new InvalidOperationException($"{n} {x} {l}"); Heard.Add(n); }, Tell = (id, what, at, v) => { Told.Add((S.Time, id, what)); S.Crew.Snow(id, what, at, v); } }; }
        public Seen[] Pets => [.. S.All.Select(m => m.Show(S.Time))];
        public void Step() { S.Step(Mouse); var p = Pets; Bed = Heap.Step(p, p[0].Area, S.Time, Play.Held is not null); Play.Step(Bed, Mouse, p, S.Time, S.Time, false); }
        public void Go(float sec, Func<float, Vector2>? way = null, Action? each = null) { for (int i = 0; i < sec * 60; i++) { if (way is not null) Mouse = way(i / 60f); Step(); each?.Invoke(); } }
        /// <summary>Takes snow and rolls it to and fro.</summary>
        public float Roll(float sec, Action? each = null) { Mouse = new(Bed.X, Bed.Y - 4 * Bed.Q); Play.Take(Bed, Mouse, S.Time); Go(sec, t => new(Bed.X + 42 * Bed.Q * MathF.Sin(t * 5), Bed.Y - 5 * Bed.Q), each); return Play.Held!.R; }
        /// <summary>Lifts the ball beside the pet and throws it at its middle.</summary>
        public void Throw(Mind m, float speed, Action? each = null, int far = 0)
        {
            var a = Mouse; var o = m.Show(S.Time); float side = o.At.X > 960 ? -1 : 1; var from = new Vector2(o.At.X + side * (180 + 90 * far) * Bed.Q, Bed.Y - 150 * Bed.Q); Go(.5f, t => Vector2.Lerp(a, from, Math.Min(1, t / .4f)), each); o = m.Show(S.Time); var goal = o.At + o.Core; var d = goal - from; float way = d.Length() / speed; var v = d / way - new Vector2(0, 900 * Bed.Q * way / 2) * .8f; v *= 1 + Play.Held!.R / 45; Go(.12f, t => from + v * (t + 1 / 60f), each); Play.Let(Bed, Pets, S.Time);
        }
    }
    /// <summary>Rolls a ball of this size and carries it to a place; on: onto the ball that lies there.</summary>
    private static void Build(Game g, float size, float x, SnowPlay.Ball? on, Action? each = null)
    {
        float q = g.Bed.Q; g.Mouse = new(g.Bed.X - 20 * q, g.Bed.Y - 4 * q); g.Play.Take(g.Bed, g.Mouse, g.S.Time); for (int i = 0; i < 1800 && g.Play.Held!.R < size; i++) { g.Mouse = new(g.Bed.X + 42 * q * MathF.Sin(i / 12f), g.Bed.Y - 5 * q); g.Step(); each?.Invoke(); }
        var a = g.Mouse; var b = on is null ? new Vector2(x, g.Bed.Y - 5 * q) : on.P - new Vector2(0, (on.R + g.Play.Held!.R) * .8f * q + 12 * q); g.Go(1.2f, t => { float k = Math.Min(1, t); return new(a.X + (b.X - a.X) * MathF.Max(0, k * 2 - 1), a.Y + (b.Y - a.Y) * MathF.Min(1, k * 2)); }, each); g.Go(.4f, _ => b, each); g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(.8f, null, each);
    }
    private static void Man(string dir, Action<bool, string> Say)
    {
        const int w = 1500, h = 700; using var r = new FeastRenderer(); r.Resize(w, h); var a = new Air(); var g = new Game(21); g.S.Zoom(1); g.Go(9); float left = Math.Clamp(g.Bed.X - w / 2f, 0, 1920 - w), up = g.Bed.Y - h; int k = 0;
        void Shot() { var p = g.Pets; a.Clear(); a.Time = (float)g.S.Time; a.X = g.Bed.X - left; a.Y = g.Bed.Y - up; a.Q = g.Bed.Q; a.Half = g.Bed.Half; a.Drift = g.Bed.High; a.Fall = .55f; a.FallFrom = 0; a.FallTo = 1e6f; a.Round = true; foreach (var s in p) a.Feet.Add(new(s.At.X - left, s.At.Y - up, Math.Max(s.Wide, 40) * s.Px * 3.1f, 0)); foreach (var s in p) a.Tread(s, s.At.X - left); g.Play.Fill(a, new(left, up), p, g.S.Time, g.S.Time); g.S.Draw(); var b = r.Shoot(a, false); var f = r.Shoot(a, true); var l = g.S.Look(new(left + w / 2f, up + h / 2f), 1, w, h); var px = new byte[w * h * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)Math.Clamp(l[i], 0, 255); FeastCheck.Save(Path.Combine(dir, $"man_{k++:00}.png"), w, h, FeastCheck.Wall(w, h, 0), (b, w, h, 0, 0), (px, w, h, 0, 0), (f, w, h, 0, 0)); }
        double t0 = g.S.Time; Build(g, 27, g.Bed.X + 20 * g.Bed.Q, null); Say(g.S.Time - t0 < 20, $"a ball of 27 cm is rolled in {g.S.Time - t0:0} s"); Shot(); var foot = g.Play.Balls.Single(); Build(g, 19, 0, foot); Shot(); var body = g.Play.Balls.Single(b => b != foot); Say(body.On == foot && body.Lies, "the second ball stays on the first"); Build(g, 13, 0, body); var head = g.Play.Balls.Single(b => b != foot && b != body); Say(head.On == body && foot.Man >= 0 && g.Play.Men == 1, "three balls are a snowman"); g.Go(.5f); Shot(); Say(g.Told.Count(x => x.What == "snow:man") == 3, "the pets were told"); Say(g.S.All.Any(m => m.State is "Cheer" or "Clap"), $"and are glad: {string.Join(", ", g.S.All.Select(m => m.State))}"); g.Go(3); Shot();
        g.Go(120); Say(foot.Man >= 0 && g.Play.Balls.Count == 3 && MathF.Abs(head.P.X - foot.P.X) < 3, "two minutes later he is still there"); g.Play.Rest(); g.Go(1); Say(foot.Man >= 0, "a pause of the snow does him no harm"); Shot();
        // a throw takes the head off
        float q = g.Bed.Q; int n = g.Play.Balls.Count; float at = g.Bed.X - 40 * q; g.Mouse = new(at, g.Bed.Y - 4 * q); bool got = g.Play.Take(g.Bed, g.Mouse, g.S.Time) && g.Play.Held!.On is null && g.Play.Held != foot; for (int i = 0; i < 900 && g.Play.Held!.R < 7; i++) { g.Mouse = new(at + 18 * q * MathF.Sin(i / 10f), g.Bed.Y - 4 * q); g.Step(); } var from = head.P + new Vector2(-150 * q, -10 * q); var m0 = g.Mouse; g.Go(.6f, t => Vector2.Lerp(m0, from, Math.Min(1, t / .5f))); g.Go(.12f, t => from + new Vector2(1250 * q * t, -60 * q * t)); g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(.14f); Shot(); g.Go(2.5f); Say(got && head.On is null && foot.Man < 0 && body.On == foot, "a good throw takes the head off"); Shot();
        // the foot is pulled out
        Say(g.Play.Take(g.Bed, foot.P + new Vector2(0, foot.R * .5f * q), g.S.Time) && g.Play.Held == foot, "the foot can be taken"); g.Go(.8f, t => foot.P + new Vector2(-2, 0)); g.Go(1.5f); Say(body.On is null && body.Lies && !g.Play.Balls.Any(b => !float.IsFinite(b.P.X + b.P.Y)), "without the foot the rest falls down and lies"); g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(.5f);
        for (int i = 0; i < 16; i++) { g.Mouse = new(g.Bed.X - 30 * q + 4 * i * q, g.Bed.Y - 4 * q); if (g.Play.Take(g.Bed, g.Mouse, g.S.Time)) g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(.1f); } Say(g.Play.Balls.Count is >= 3 and <= 14, $"{g.Play.Balls.Count} balls lie there, no more than 14");
    }
    public static int Run(string dir, string part)
    {
        Directory.CreateDirectory(dir); using var log = new StreamWriter(Path.Combine(dir, $"snowball_{part}.txt")); int bad = 0; void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; } try { if (part == "film") Film(dir, log); else if (part == "man") Man(dir, Say); else All(Say); } catch (Exception e) { Say(false, e.ToString()); } return bad;
    }
    private static void All(Action<bool, string> Say)
    {
        { var g = new Game(3); g.Go(9); Say(g.Bed.High > 5.5f, $"the heap has grown to {g.Bed.High:0.0} cm"); Say(!g.Play.Take(g.Bed, new(g.Bed.X, g.Bed.Y - 60 * g.Bed.Q), 0) && !g.Play.Take(g.Bed, new(g.Bed.X + 200 * g.Bed.Q, g.Bed.Y - 3), 0), "beside the snow the mouse takes nothing"); float was = 0; bool grows = true, on = true; float r1 = g.Roll(1.5f, () => { var b = g.Play.Held!; grows &= b.R >= was; was = b.R; on &= b.P.Y + b.R * g.Bed.Q <= g.Bed.Y + 3 * g.Bed.Q; }); g.Go(6, t => new(g.Bed.X + 42 * g.Bed.Q * MathF.Sin(t * 5), g.Bed.Y - 5 * g.Bed.Q)); float r2 = g.Play.Held!.R; Say(grows && on && r1 > 5.5f && r2 > r1 + 4 && r2 <= SnowPlay.Most, $"it grows while it is rolled: 4, {r1:0.0}, {r2:0.0} cm"); g.Go(.5f, _ => new(g.Bed.X, g.Bed.Y - 5)); g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(1); Say(g.Play.Balls.Count == 1 && g.Play.Balls[0].Lies, "let go on the snow it stays there"); Say(g.Play.Take(g.Bed, g.Play.Balls[0].P, g.S.Time) && g.Play.Balls.Count == 1, "and can be taken again"); g.Play.Let(g.Bed, g.Pets, g.S.Time); g.Go(60); Say(g.Play.Balls.Count == 1, "a big one stays"); g.Play.Balls[0].Seen -= 900; g.Go(18); Say(g.Play.Balls.Count == 0 && !g.Play.Busy, "forgotten for long it melts"); Say(new[] { "snow_scoop", "snow_step" }.All(g.Heard.Contains), "scooping and rolling are heard"); }
        int hits = 0, dodges = 0, back = 0, missed = 0, answered = 0, flown = 0; var by = new Dictionary<string, int>(); var states = new HashSet<string>(); var lost = new List<string>(); bool wild = false;
        Parallel.For(0, 36, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var g = new Game(40 + i); g.Go(6); g.Roll(.6f + i % 4); var m = g.S.All[i % 3]; bool fine = true; void Each() { foreach (var b in g.Play.Balls) fine &= float.IsFinite(b.P.X + b.P.Y) && b.P.X > -400 && b.P.X < 2400; lock (states) foreach (var p in g.S.All) states.Add(p.State); } g.Throw(m, 1300, Each, i % 2); double t0 = g.S.Time; string id = m.Show(0).Id; g.Go(1.3f, null, Each); var hit = g.Told.FirstOrDefault(x => x.What.StartsWith("snow:hit")); bool dodge = g.Told.Any(x => x.What == "snow:dodge"); int n = g.Play.Returns; g.Go(6, null, Each);
            lock (by) { wild |= !fine; if (hit.Id is not null) { hits++; by[hit.Id] = by.GetValueOrDefault(hit.Id) + 1; } else if (dodge) dodges++; else { missed++; lost.Add($"{40 + i} {id}"); } if (g.Told.Any(x => x.What == "snow:throw")) { answered++; if (g.Play.Returns > n) back++; } if (g.Play.Balls.Any(b => !b.Lies)) flown++; }
        });
        Say(!wild && flown == 0, "all balls stay in sight and come to rest"); Say(hits >= 20 && by.Count == 3, $"36 throws: {hits} hits ({string.Join(", ", by.Select(x => x.Key + " " + x.Value))}), {dodges} stepped aside, {missed} missed ({string.Join(", ", lost)})"); Say(missed <= 6, "an aimed throw rarely misses"); Say(dodges > 0, "now and then one steps aside"); Say(answered > 5 && back >= answered - 2, $"{answered} times a snowball was promised back, {back} came"); Say(states.Contains("Snowed") && states.Contains("Throw"), "the scenes were played");
        {   // a common scene is not disturbed; a sleeping pet wakes
            var g = new Game(9); g.Go(8); g.S.Ask(Duo.Five, g.Mouse); g.Go(.5f); g.Play.Tell!("robot", "snow:hit:9", new(900, 500), new(900, 0)); g.Play.Tell!("navigator", "snow:hit:9", new(900, 500), new(900, 0)); g.Go(.3f); Say(g.S.Crew.Now is not null && g.S.A.State == "Together", "a common scene goes on"); g.Go(6); g.S.A.SetMood(Mood.Sleepy);
            g.S.B.Listen(true); g.Play.Tell!("navigator", "snow:throw", new(300, 300), default); g.Go(.3f); Say(g.S.B.State != "Throw", "beside an open menu he does not throw"); g.S.B.Listen(false);
        }
        {   // the heap moves away with the pets
            var g = new Game(12); g.Go(8); float x = g.Bed.X; foreach (var m in g.S.All) m.Position.X = m.Position.X * .3f + (x > 960 ? 100 : 1250); g.Go(24); var near = g.Pets.Min(p => MathF.Abs(p.At.X - g.Bed.X) / g.Bed.Q); Say(g.Bed.High > 4.5f && near < 300 && MathF.Abs(x - g.Bed.X) > 100, $"the heap follows: {x:0} -> {g.Bed.X:0}, the nearest pet {near:0} cm away");
        }
    }
    private static void Film(string dir, StreamWriter log)
    {
        const int w = 1500, h = 1040; using var r = new FeastRenderer(); r.Resize(w, h); var g = new Game(21); g.S.Zoom(1); g.Go(8); var a = new Air(); int k = 0; double next = 0; float left = 210; double first = g.S.Time; bool any = false;
        void Shot() { if (g.S.Time < next) return; next = g.S.Time + .16; var p = g.Pets; a.Clear(); a.Time = (float)g.S.Time; a.X = g.Bed.X - left; a.Y = g.Bed.Y; a.Q = g.Bed.Q; a.Half = g.Bed.Half; a.Drift = g.Bed.High; a.Fall = .55f; a.FallFrom = 0; a.FallTo = 1e6f; a.Round = true; foreach (var s in p) a.Feet.Add(new(s.At.X - left, s.At.Y, Math.Max(s.Wide, 40) * s.Px * 3.1f, 0)); foreach (var s in p) a.Tread(s, s.At.X - left); g.Play.Fill(a, new(left, 0), p, g.S.Time, g.S.Time); g.S.Draw(); var b = r.Shoot(a, false); var f = r.Shoot(a, true); var l = g.S.Look(new(left + w / 2f, h / 2f), 1, w, h); var px = new byte[w * h * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)Math.Clamp(l[i], 0, 255); FeastCheck.Save(Path.Combine(dir, $"ball_{k:00}.png"), w, h, FeastCheck.Wall(w, h, 0), (b, w, h, 0, 0), (px, w, h, 0, 0), (f, w, h, 0, 0)); log.WriteLine($"{k++:00} {g.S.Time - first:0.00} {string.Join(' ', p.Select(x => x.State))} {string.Join(' ', g.Heard)}"); g.Heard.Clear(); }
        next = g.S.Time + .3; g.Roll(2.6f, () => { if (k < 5) { next = Math.Max(next, first + .3 + k * .55); Shot(); } }); next = 0; g.Throw(g.S.B, 1300, Shot); g.Go(3, null, Shot); for (int i = 0; i < 400 && !any; i++) { g.Step(); any = g.S.All.Any(m => m.State == "Throw"); } if (any) g.Go(2.2f, null, Shot);
    }
}

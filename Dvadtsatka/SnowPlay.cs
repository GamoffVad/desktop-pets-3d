using System.Numerics;
namespace Dvadtsatka;

/// <summary>The snow a person can take with the mouse: a place on the screen, pixels. X: its middle, Y: the lower edge of it, Q: pixels in a centimetre, Half and High: centimetres.</summary>
internal readonly record struct SnowBed(float X, float Y, float Q, float Half, float High, (float L, float T, float R, float B) Area)
{
    private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    /// <summary>How much of the snow is left at this distance to the side, 0..1.</summary>
    public float Share(float x) => High < .5f ? 0 : Smooth(0, 1, (Half - MathF.Abs(x - X) / Q) / 46);
    /// <summary>Where a ball touches the snow, and how far up the snow is seen.</summary>
    public float Floor(float x) { float s = Share(x); return Y - (.8f + .5f * High) * s * Q; } public float Top(float x) { float s = Share(x); return Y - (3.4f + 1.05f * High) * s * Q; }
    public bool Has(Vector2 p) => Share(p.X) > .3f && p.Y >= Top(p.X) - 3 * Q && p.Y <= Y + 2;
    internal bool Touches(Seen pet) => pet.Stands && !pet.Dragged &&
        Math.Abs(pet.At.Y + pet.Feet - Y) <= Math.Max(2, 1.5f * pet.Px);
}

/// <summary>
/// Snowballs of the person: take the snow with the mouse and roll it, the ball grows; lift it and throw it. A ball that meets a pet bursts, the pet is told so and answers in its own way; now and then a snowball comes back.
/// Everything is counted in pixels of the screen, without windows, so it can be tested by itself. One thread: that of the snow.
/// </summary>
internal sealed class SnowPlay(int seed = 0)
{
    internal const float Least = 4, Most = 34; private const float Gravity = 900, Mesh = 5.1f, Deep = -9; /* seconds between the word "throw" and the moment the ball leaves the hand */ internal const float Swing = 1.15f, Shaken = 1.02f;
    internal sealed class Ball { public Vector2 P, V; public float R = Least, Turn, Lean; public string By = ""; public bool Held, Lies, Up; public double Born, Seen; public Vector2? Aim; public float Left, Way; public bool Dodged; /* the ball it stands on; when it became the foot of a snowman */ public Ball? On; public double Man = -1; }
    private sealed record Burst(Vector2 At, double T, float R, int Side, bool Big); private sealed class Bit { public Vector2 P, V; public float R, Turn, Spin; public double T; }
    public readonly List<Ball> Balls = []; private readonly List<Burst> bursts = []; private readonly List<Bit> bits = []; private readonly Dictionary<string, (double T, float K, bool Off)> caps = []; private readonly Dictionary<string, (double T, bool Told, Vector2 At)> back = []; private readonly Random rnd = seed == 0 ? new() : new(seed); private Vector2 cursor, hand; private double last = -1; private float crunch;
    /// <summary>name, from the left (-1) to the right (1), how loud.</summary>
    public Action<string, float, float>? Noise; /// <summary>A word to a pet: which one, what, where it happened and how fast.</summary>
    public Action<string, string, Vector2, Vector2>? Tell; internal int Hits, Dodges, Returns, Men; public Ball? Held { get; private set; }
    /// <summary>Something flies, rolls or falls: the picture needs room and every refresh of the screen.</summary>
    public bool Busy => Held is not null || bursts.Count > 0 || bits.Count > 0 || caps.Count > 0 || back.Count > 0 || Balls.Any(b => !b.Lies); private float R(float a, float b) => a + rnd.NextSingle() * (b - a); private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    private void Sound(string n, SnowBed g, Vector2 at, float loud) => Noise?.Invoke(n, Math.Clamp((at.X - (g.Area.L + g.Area.R) / 2) / ((g.Area.R - g.Area.L) * .5f), -1, 1), loud);
    public void Clear() { Balls.Clear(); bursts.Clear(); bits.Clear(); caps.Clear(); back.Clear(); Held = null; }

    /// <summary>What does not lie is gone; the balls that lie there and the snowmen stay.</summary>
    public void Rest() { Held = null; Balls.RemoveAll(b => !b.Lies); foreach (var b in Balls) if (b.On is { } o && !Balls.Contains(o)) { b.On = null; } bursts.Clear(); bits.Clear(); caps.Clear(); back.Clear(); }

    // ---- balls on balls: three of them are a snowman
    /// <summary>The middle of a lying ball is so high above the snow: a heavy one sinks in.</summary>
    private static float Low(float r) => r * (.90f - .14f * Math.Clamp(r / 24, 0, 1)); private const float Sit = .80f; private Ball? Above(Ball b) => Balls.FirstOrDefault(x => x.On == b && !x.Held); private static int Level(Ball b) { int n = 1; while (b.On is { } o && n < 9) { b = o; n++; } return n; }
    private static Vector2 Seat(Ball s, Ball b, float q) => s.P - new Vector2(0, (s.R + b.R) * Sit * q);
    /// <summary>The ball this one would stay on here. slack: centimetres above the seat.</summary>
    private Ball? Base(Ball b, float q, float slack) => Balls.Where(s => s != b && s.Lies && s.R >= 6 && b.R <= s.R * 1.2f && b.R >= 4.5f && Level(s) < 3 && Above(s) is null && MathF.Abs(b.P.X - s.P.X) < s.R * .85f * q && b.P.Y > Seat(s, b, q).Y - slack * q && b.P.Y < s.P.Y).MinBy(s => MathF.Abs(b.P.X - s.P.X));
    private void Settle(Ball b, Ball on, SnowBed g, IReadOnlyList<Seen> pets, double t)
    {
        b.On = on; b.Lies = true; b.Held = b.Up = false; b.V = default; b.Lean = 0; b.Seen = t; Sound("snow_step", g, b.P, .8f); for (Ball? x = on; x is not null; x = x.On) x.Seen = t; if (Level(b) < 3) return;
        var foot = on; while (foot.On is { } o) foot = o; foot.Man = t; Men++; Sound("bells", g, b.P, .55f); foreach (var p in pets) if (p.Area == g.Area) Tell?.Invoke(p.Id, "snow:man", b.P, default);
    }
    private void Stand(Ball b, SnowBed g, float dt)
    {   // a ball that lies: on the snow or on another one
        if (b.On is { } o) { if (!o.Lies || !Balls.Contains(o)) { b.On = null; b.Lies = false; b.V = new(R(-25, 25) * g.Q, 0); return; } b.P = Vector2.Lerp(b.P, Seat(o, b, g.Q), 1 - MathF.Exp(-dt * 16)); } else b.P.Y += (g.Floor(b.P.X) - Low(b.R) * g.Q - b.P.Y) * (1 - MathF.Exp(-dt * 20));
        if (b.Man >= 0 && (Above(b) is not { } m || Above(m) is null)) b.Man = -1;
    }

    // The snow lies from one edge of the screen to the other, over the lower edge of the windows there. The mouse takes it only close to the pets, or nobody could press a button beside it.
    internal readonly List<(int L, int R)> Reach = [];
    private void Reached(SnowBed g, IReadOnlyList<Seen> pets)
    {
        Reach.Clear(); foreach (var p in pets) { if (p.Area != g.Area || g.Y - p.At.Y - p.Feet > 150 * g.Q) continue; float half = p.Wide * p.Px + 45 * g.Q; Reach.Add(((int)MathF.Floor((p.At.X - half) / 16) * 16, (int)MathF.Ceiling((p.At.X + half) / 16) * 16)); }
    }
    internal bool Near(float x) { foreach (var s in Reach) if (x >= s.L && x <= s.R) return true; return false; }
    /// <summary>The button goes down: takes the ball that lies there or a handful of snow.</summary>
    public bool Take(SnowBed g, Vector2 p, double t)
    {
        if (Held is not null) return true; var b = Balls.Where(b => b.Lies).OrderBy(b => Vector2.Distance(b.P, p)).FirstOrDefault(b => Vector2.Distance(b.P, p) < b.R * g.Q + 4);
        if (b is null) { if (!g.Has(p) || !Near(p.X)) return false; if (Balls.Count >= 14) Balls.Remove(Balls.Where(x => x.Lies && x.On is null && Above(x) is null).MinBy(x => x.Seen) ?? Balls[0]); b = new() { P = new(p.X, g.Floor(p.X) - Low(Least) * g.Q), Born = t }; Balls.Add(b); Sound("snow_scoop", g, p, .8f); }
        b.Held = true; b.On = null; b.Man = -1; b.Lies = b.Up = false; b.V = default; b.Seen = t; hand = default; cursor = p; Held = b; return true;
    }
    /// <summary>The button goes up: the ball flies as fast as the hand was.</summary>
    public void Let(SnowBed g, IReadOnlyList<Seen> pets, double t)
    {
        if (Held is not { } b) return; Held = null; b.Held = false; b.Seen = t; b.By = ""; if (b.Up && hand.Length() < 420 * g.Q && Base(b, g.Q, 26) is { } under) { Settle(b, under, g, pets, t); return; } float top = 1500 * g.Q; var v = hand / (1 + b.R / 45); if (v.Length() > top) v *= top / v.Length(); b.V = b.Up ? v : new(v.X, Math.Min(0, v.Y)); if (b.V.Length() < 25 * g.Q) { b.V = default; if (!b.Up) { b.Lies = true; return; } }
        if (b.V.Length() > 260 * g.Q) Sound("whoosh", g, b.P, Math.Clamp(b.V.Length() / (1100 * g.Q), .3f, 1)); if (b.V.Length() < 200 * g.Q) return;
        // whom will it meet? That one sees it coming, and sometimes steps aside
        Vector2 p = b.P, w = b.V; for (float s = 0; s < 1.5f; s += 1 / 120f) { w.Y += Gravity * g.Q / 120; p += w / 120; if (p.Y > g.Y) break; foreach (var x in pets) if (Touches(x, x.At, p, b.R * g.Q * .8f)) { if (s < .20f || x.Asleep || x.Dragged || x.Attend || rnd.NextSingle() > .34f) Tell?.Invoke(x.Id, "snow:look", b.P, b.V); else { b.Dodged = true; Dodges++; Tell?.Invoke(x.Id, "snow:dodge", p, b.V); } return; } }
    }
    private static bool Touches(Seen s, Vector2 at, Vector2 p, float r) { foreach (var x in s.Shape) if (Vector2.DistanceSquared(at + new Vector2(x.X, x.Y), p) < (x.R + r) * (x.R + r)) return true; return false; }

    /// <summary>now: the clock of the company, to know where the pets are at this moment.</summary>
    public void Step(SnowBed g, Vector2 mouse, IReadOnlyList<Seen> pets, double t, double now, bool calm)
    {
        float dt = last < 0 ? 1 / 60f : (float)Math.Clamp(t - last, .0005, .05); last = t; float q = g.Q; var v = (mouse - cursor) / dt; cursor = mouse; hand = Vector2.Lerp(hand, v, 1 - MathF.Exp(-dt / .035f));
        Reached(g, pets); if (Held is { } h) Carry(h, g, mouse, dt, t);
        for (int i = Balls.Count - 1; i >= 0; i--) { var b = Balls[i]; if (!b.Held && !b.Lies && !Fly(b, g, pets, dt, t, now)) Balls.RemoveAt(i); else if (b.Lies) { Stand(b, g, dt); if (t - b.Seen > (b.On is not null || Above(b) is not null ? 3600 : b.R < 9 ? 60 : 900) && (b.R -= dt * 2.2f) < 2) Balls.RemoveAt(i); } } // one that is forgotten melts
        for (int i = bits.Count - 1; i >= 0; i--) { var b = bits[i]; b.V.Y += Gravity * q * dt; b.P += b.V * dt; b.Turn += b.Spin * dt; float y = g.Floor(b.P.X) - b.R * .6f * q; if (b.P.Y > y) { b.P.Y = y; b.V = new(b.V.X * .3f, -b.V.Y * .12f); b.Spin *= .3f; } if (t - b.T > 2.4) bits.RemoveAt(i); } bursts.RemoveAll(b => t - b.T > 1.6);
        foreach (var (id, c) in caps.ToArray()) { var o = pets.FirstOrDefault(x => x.Id == id); if (o is null || t - c.T > Shaken + 1.7) { caps.Remove(id); continue; } if (!c.Off && t - c.T > Shaken) { caps[id] = c with { Off = true }; var p = o.Where(now) + o.Crown; bursts.Add(new(p, t, 9 + 7 * c.K, rnd.Next(2) * 2 - 1, false)); Sound("snow_slide", g, p, .55f); } }
        foreach (var (id, c) in back.ToArray())
        {   // it makes a snowball of its own and throws it at the mouse
            var o = pets.FirstOrDefault(x => x.Id == id); float s = (float)(t - c.T); if (o is null || calm) { back.Remove(id); continue; } if (s < 0) continue; if (!c.Told) { back[id] = c with { Told = true, At = mouse }; Tell?.Invoke(id, "snow:throw", mouse, default); continue; }
            if (s > .25f && o.State != "Throw") { back.Remove(id); continue; } if (s >= .2f && s - dt < .2f && id != "rover") Sound("snow_scoop", g, o.At, .6f); if (s < Swing) continue; back.Remove(id); var from = Fist(o, now, c.At); var goal = new Vector2(Math.Clamp(mouse.X, g.Area.L, g.Area.R), Math.Clamp(mouse.Y, g.Area.T, g.Area.B)); float way = Math.Clamp(Vector2.Distance(goal, from) / (1150 * q), .42f, .95f);
            Balls.Add(new() { P = from, V = (goal - from) / way - new Vector2(0, Gravity * q * way / 2), R = 6.3f, By = id, Born = t, Seen = t, Aim = goal, Left = way }); Sound(id == "rover" ? "popper" : "whoosh", g, from, .7f); Returns++;
        }
    }
    /// <summary>The place a thrown ball comes from: the hand on the side of the mouse, or the open box.</summary>
    private static Vector2 Fist(Seen o, double now, Vector2 to) => o.Where(now) + (o.Id == "rover" ? (o.RimA + o.RimB) / 2 : (to.X < o.At.X == (o.Id != "navigator") ? o.HandL : o.HandR) - new Vector2(0, 3 * o.Px));

    private void Carry(Ball b, SnowBed g, Vector2 mouse, float dt, double t)
    {
        float q = g.Q; b.Seen = t; float rest = g.Floor(mouse.X) - Low(b.R) * q; bool up = mouse.Y < rest - (b.R * .55f + (b.Up ? 3 : 7)) * q; if (up && !b.Up) Sound("snow_step", g, b.P, .4f); b.Up = up;
        if (b.Up) { float w = 34 / (1 + b.R / 16); var a = (mouse - b.P) * w * w - b.V * 2 * w; b.V += a * dt; if (!float.IsFinite(b.V.X + b.V.Y)) b.V = default; b.P += b.V * dt; b.Turn += b.V.X / q * dt * .012f; float low = g.Floor(b.P.X) - Low(b.R) * q; if (b.P.Y > low) b.P.Y = low; if (hand.Length() < 420 * q && Base(b, q, 20) is { } s) b.P = Vector2.Lerp(b.P, Seat(s, b, q), 1 - MathF.Exp(-dt * 13)); /* it is drawn to its place */ return; }
        float x = b.P.X, k = 1 - MathF.Exp(-dt * 24 / (1 + b.R / 14)), go = (mouse.X - x) * k, most = 1000 * q * dt; go = Math.Clamp(go, -most, most); x = Math.Clamp(x + go, g.Area.L + b.R * q, g.Area.R - b.R * q); float way = (x - b.P.X) / q; b.V = new(way * q / dt, 0); b.Turn += way / b.R; b.Lean = MathF.Sin(b.Turn * .31f) * .5f; float share = g.Share(x); if (share > .12f) { b.R = Math.Min(Most, b.R + MathF.Abs(way) * .075f * MathF.Pow(Least / b.R, .45f) * Math.Min(1, share * 1.6f)); }
        crunch += MathF.Abs(way); if (crunch > 24 + b.R) { crunch = 0; Sound("snow_step", g, b.P, Math.Clamp(.25f + MathF.Abs(way) / dt / 500, .25f, .8f)); } float y = g.Floor(x) - Low(b.R) * q; b.P = new(x, b.P.Y + (y - b.P.Y) * (1 - MathF.Exp(-dt * 26)));
    }

    /// <summary>One step in the air or rolling by itself. False: the ball is gone.</summary>
    private bool Fly(Ball b, SnowBed g, IReadOnlyList<Seen> pets, float dt, double t, double now)
    {
        float q = g.Q, r = b.R * q; int n = Math.Clamp((int)(b.V.Length() * dt / Math.Max(3, r * .5f)) + 1, 1, 14); float h = dt / n;
        for (int i = 0; i < n; i++)
        {
            b.V.Y += Gravity * q * h; b.P += b.V * h; b.Turn += b.V.X / q * h * .035f; b.Lean += h * 2;
            if (b.Aim is { } aim) { if ((b.Left -= h) > 0) continue; Break(g, aim, 15, default, t, true); Sound("snow_hit", g, aim, .9f); return false; }
            foreach (var o in pets) if (o.Area == g.Area && Touches(o, o.Where(now), b.P, r * .8f))
                {
                    float fast = (b.V - o.V).Length() / q; if (fast < 130 || o.Dragged && fast < 260) { var away = b.P - o.Where(now); b.V.X = MathF.Sign(away.X == 0 ? 1 : away.X) * 60 * q; b.P.X += b.V.X * h; continue; }
                    Hits++; Break(g, b.P, b.R, b.V * .16f + o.V * .3f, t, false); Sound(o.Id == "rover" ? "snow_metal" : "snow_hit", g, b.P, Math.Clamp(.45f + b.R / 26, .5f, 1)); Tell?.Invoke(o.Id, FormattableString.Invariant($"snow:hit:{b.R:0}"), b.P, b.V); if (b.R > 5.5f) caps[o.Id] = (t, Math.Clamp(b.R / 14, .35f, 1), false);
                    if (!back.ContainsKey(o.Id) && !o.Asleep && !o.Attend && !o.Dragged && rnd.NextSingle() < (o.Id == "rover" ? .4f : .62f)) back[o.Id] = (t + R(3.1f, 3.9f), false, default); return false;
                }
            if (b.V.Y > 0 && b.V.Length() < 470 * q && Base(b, q, 3) is { } under) { Settle(b, under, g, pets, t); return true; }
            if (t - b.Seen > .02 && b.V.Length() > 260 * q && Balls.FirstOrDefault(s => s != b && s.Lies && Vector2.Distance(s.P, b.P) < (s.R + b.R) * .82f * q) is { } hit)
            {   // it meets a ball that lies there: a good throw takes the head off a snowman
                Break(g, (b.P + hit.P) / 2, b.R, b.V * .12f, t, false); Sound("snow_hit", g, b.P, Math.Clamp(.4f + b.R / 26, .5f, 1)); if (hit.On is not null && Above(hit) is null && b.R > 5.5f && b.V.Length() > 520 * q) { hit.On = null; hit.Lies = false; hit.Seen = t; hit.V = new(b.V.X * Math.Min(.4f, .35f * b.R / hit.R), -90 * q); } return false;
            }
            float y = g.Floor(b.P.X) - Low(b.R) * q; if (b.P.Y >= y) { float down = b.V.Y / q; b.P.Y = y; if (down > 470 && b.R < 15 || down > 760) { Break(g, b.P + new Vector2(0, r * .4f), b.R * .8f, new(b.V.X * .1f, 0), t, false); Sound("snow_hit", g, b.P, .5f); return false; } if (down > 120) Sound("snow_step", g, b.P, .5f); b.V.Y = 0; b.Turn += b.V.X * h / r; b.V.X *= MathF.Exp(-h * (1.6f + 2.6f * g.Share(b.P.X))); if (MathF.Abs(b.V.X) < 7 * q) { b.V = default; b.Lies = true; b.Seen = t; return true; } }
            if (b.P.X < g.Area.L + r * .5f || b.P.X > g.Area.R - r * .5f) { Break(g, b.P, b.R * .8f, default, t, false); Sound("snow_hit", g, b.P, .5f); return false; }
        }
        return float.IsFinite(b.P.X + b.P.Y);
    }
    private void Break(SnowBed g, Vector2 at, float r, Vector2 v, double t, bool big)
    {
        bursts.Add(new(at, t, r, v.X < 0 ? -1 : 1, big)); int n = big ? 0 : Math.Clamp((int)(r * .75f), 2, 13); for (int i = 0; i < n; i++) { float a = R(0, 6.28f); var d = new Vector2(MathF.Cos(a), MathF.Sin(a)); bits.Add(new() { P = at + d * r * .5f * g.Q, V = v + d * R(40, 170) * g.Q - new Vector2(0, R(20, 120) * g.Q), R = r * R(.10f, .26f), Turn = R(0, 6), Spin = R(-9, 9), T = t }); }
    }

    /// <summary>Adds the balls, the pieces and the powder to the picture.</summary>
    public void Fill(Air a, Vector2 corner, IReadOnlyList<Seen> pets, double t, double now)
    {
        float q = a.Q; Matrix4x4 Put(Vector2 p, float r, float turn, float lean, float y = Deep) => Matrix4x4.CreateScale(r / Mesh) * Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(a.From(p - corner, y));
        foreach (var b in Balls) { a.Things.Add(new("snowball", Put(b.P, b.R, b.Turn, b.Lean), true, Smooth(5, 17, b.R))); if (!b.Up && b.On is null && b.Aim is null && b.R > 6 && a.Drift > 1 && a.Steps.Count < 16) a.Steps.Add(new((b.P.X - corner.X - a.X) / q, Deep, b.R * .62f, b.Lies ? 1 : .7f)); if (a.Feet.Count < 8 && a.Drift > 1 && !b.Up && b.Aim is null) { var at = a.From(b.P - corner, Deep); a.Feet.Add(new(at.X, Deep + 2, b.R * 1.15f, .30f, at.Z + b.R * .8f)); } }
        foreach (var foot in Balls) if (foot.Man >= 0 && Above(foot) is { } body && Above(body) is { } head)
        {   // coal, a carrot and two dry branches
            float age = (float)(t - foot.Man); float Pop(float at) { float s = Math.Clamp((age - at) / .35f, 0, 1); return s <= 0 ? 0 : 1 + 2.2f * MathF.Pow(s - 1, 3) + 1.2f * MathF.Pow(s - 1, 2); } Vector3 At(Ball b) => a.From(b.P - corner, Deep); Vector3 h = At(head), m = At(body); float R = head.R, B = body.R;
            void Lay(string mesh, Vector3 mid, float r, Vector3 way, float size, float at, float turn, Matrix4x4? own = null) { float s = Pop(at) * size; if (s > .01f) a.Things.Add(new(mesh, Matrix4x4.CreateScale(s) * (own ?? Matrix4x4.CreateFromYawPitchRoll(turn, turn * 1.7f, turn * .6f)) * Matrix4x4.CreateTranslation(mid + Vector3.Normalize(way) * r), true)); }
            for (int e = -1; e <= 1; e += 2) Lay("coal", h, R * .97f, new(e * .34f, -1, .34f), R * .115f, .35f + .06f * e, e * 1.3f); Lay("carrot", h, R * .84f, new(.05f, -1, .06f), R * .95f, .75f, 0, Matrix4x4.CreateRotationZ(.62f)); for (int e = -2; e <= 2; e++) Lay("coal", h, R * .99f, new(e * .17f, -1, -.44f + .05f * e * e), R * .075f, 1.1f + .07f * e, e * 2.1f + .4f); for (int e = 0; e < 3; e++) Lay("coal", m, B * .98f, new(.02f, -1, .42f - .38f * e), B * .085f, 1.45f + .12f * e, e * 1.7f + .9f);
            Lay("stick", m, B * .80f, new(1, -.25f, .30f), B * 1.55f, 1.9f, 0, Matrix4x4.CreateRotationY(-.12f)); Lay("stick", m, B * .80f, new(-1, -.25f, .36f), B * 1.50f, 2.05f, 0, Matrix4x4.CreateRotationX(.5f) * Matrix4x4.CreateRotationZ(MathF.PI) * Matrix4x4.CreateRotationY(.28f));
        }
        foreach (var (id, c) in back) if (c.Told && id != "rover" && pets.FirstOrDefault(x => x.Id == id) is { State: "Throw" } o) { float s = (float)(t - c.T), k = Smooth(.12f, .85f, s); if (k > .02f) a.Things.Add(new("snowball", Put(Fist(o, now, c.At), 1.5f + 4.8f * k, s * 2, 0, -40), true)); }
        foreach (var b in bits) { float k = 1 - Smooth(1.5f, 2.4f, (float)(t - b.T)); a.Things.Add(new("chunk", Put(b.P, b.R * k * 1.1f, b.Turn, b.Turn * .6f, -26), true)); }
        foreach (var b in bursts) { float s = (float)(t - b.T), k = b.R / 9 * (b.Big ? 1.25f : 1); k = MathF.Pow(k, .75f); a.Shots.Add(new("splash", 'w', b.At - corner, 112 * k * q / 2, s, true, new(1.5f), default, Size: 2.2f * q / 2 * MathF.Sqrt(k), Mirror: b.Side)); a.Shots.Add(new("puff", 'w', b.At - corner, 145 * k * q / 2, s, true, new(1.5f), default, Size: 5 * q / 2 * MathF.Sqrt(k), Bright: .5f)); }
        foreach (var (id, c) in caps) if (!c.Off && pets.FirstOrDefault(x => x.Id == id) is { } o && id is "robot" or "navigator" or "rover" && pets.First(x => x.Id == id) is { } p) { float k = c.K * Smooth(0, .12f, (float)(t - c.T)), z = p.Px / q; a.Things.Add(new(id == "robot" ? "cover_robot" : id == "navigator" ? "cover_nav" : "cover_rover", Matrix4x4.CreateScale(z * (.80f + .2f * k), z * (.80f + .2f * k), z * (.30f + .7f * k)) * Matrix4x4.CreateRotationZ(p.Turn * .01745f) * Matrix4x4.CreateRotationY(p.Tilt * .01745f) * Matrix4x4.CreateTranslation(a.From(p.Where(now) + p.Crown - corner, -8)), true, 0, Smooth(0, .12f, k))); }
    }
}

/// <summary>The window the mouse feels: as good as invisible, it lies under the pets and covers just the snow and the balls that lie there. Everything beside them is left to the other programs.</summary>
internal sealed unsafe class SnowGrip : IDisposable
{
    private readonly LayeredWindow win; private bool shown; private int hash; public nint Handle => win.Handle; public Action<Vector2>? Down; public Action? Up;
    public SnowGrip() { win = new("Снежный ком") { On = Message }; }
    private bool Message(uint m, nint a, nint b)
    {
        switch (m)
        {
            case 0x0021: return false; case 0x0201 or 0x0203: { LayeredWindow.SetCapture(win.Handle); var c = Native.Cursor; Down?.Invoke(new(c.X, c.Y)); return true; }
            case 0x0202: LayeredWindow.ReleaseCapture(); Up?.Invoke(); return true; case 0x0215: Up?.Invoke(); return true; case 0x0010: return true;
        }
        return false;
    }
    /// <summary>Lays the window over the snow. Cheap when nothing has changed.</summary>
    public void Cover(SnowPlay play, SnowBed g, bool on)
    {
        bool snow = g.High >= 3 && play.Reach.Count > 0; if (!on || !snow && !play.Balls.Any(b => b.Lies)) { if (shown && play.Held is null) { shown = false; hash = 0; win.Show(false); } return; } if (play.Held is not null) return; // the button is down: all moves come here anyway
        float l = float.MaxValue, r = float.MinValue, t = g.Y - (10 + g.High) * g.Q; if (snow) foreach (var s in play.Reach) { l = Math.Min(l, s.L); r = Math.Max(r, s.R); } foreach (var b in play.Balls) if (b.Lies) { float k = b.R * g.Q + 3; l = Math.Min(l, b.P.X - k); r = Math.Max(r, b.P.X + k); t = Math.Min(t, b.P.Y - k); }
        int x = (int)Math.Max(l, g.Area.L), y = (int)Math.Max(t, g.Area.T), w = (int)(Math.Min(r, g.Area.R) - x), h = (int)(g.Y - y); if (w < 4 || h < 4) return; var c = new HashCode(); c.Add(x); c.Add(y); c.Add(w); c.Add(h); c.Add((int)g.High); if (snow) foreach (var s in play.Reach) { c.Add(s.L); c.Add(s.R); } foreach (var b in play.Balls) if (b.Lies) { c.Add((int)b.P.X); c.Add((int)(b.R * 2)); } int now = c.ToHashCode(); if (now == hash && shown) return; hash = now;
        win.Resize(w, h); var bits = (uint*)win.Bits; for (int i = 0; i < w * h; i++) bits[i] = 0;
        if (snow) for (int i = 0; i < w; i++) { if (!play.Near(x + i)) continue; for (int j = Math.Max(0, (int)(g.Top(x + i) - 3 * g.Q) - y); j < h; j++) bits[j * w + i] = 0x01000000u; }
        foreach (var b in play.Balls) if (b.Lies) { float k = b.R * g.Q + 3; for (int j = Math.Max(0, (int)(b.P.Y - k) - y); j < Math.Min(h, b.P.Y + k - y); j++) for (int i = Math.Max(0, (int)(b.P.X - k) - x); i < Math.Min(w, b.P.X + k - x); i++) if (Vector2.Distance(b.P, new(x + i, y + j)) < k) bits[j * w + i] = 0x01000000u; }
        win.Present(x, y); if (!shown) { shown = true; win.Show(true); }
    }
    public void Dispose() { win.Free(); win.Destroy(); }
}

/// <summary>The low snow along the lower edge of the screen, from one side to the other. It grows slowly and stays; on another screen it grows anew.</summary>
internal sealed class SnowHeap
{
    private float high, q, other; private double last = -1; private (float L, float T, float R, float B) place; internal const float High = 7, Beyond = 130; /* centimetres outside the screen, so that no end of it is seen */
    public SnowBed Step(IReadOnlyList<Seen> pets, (float L, float T, float R, float B) area, double t, bool story = false)
    {   // story: the pets have other sizes for a while
        float dt = last < 0 ? 0 : (float)Math.Clamp(t - last, 0, .1); last = t; if (area != place) { place = area; high = 0; }
        var one = pets.OrderBy(p => p.Id == "rover" ? 0 : p.Id == "navigator" ? 1 : 2).ThenBy(p => p.Id, StringComparer.Ordinal).First();
        other = story || q > 0 && MathF.Abs(one.Px / q - 1) < .12f ? 0 : other + dt; if (q <= 0 || other > 1) { q = one.Px; other = 0; } // a little change of the size does not stir all the snow
        high = Math.Clamp(high + 1.9f * (1.1f - high / High) * dt, 0, High); return new((area.L + area.R) / 2, area.B, q, Half(area.R - area.L, q), high, area);
    }
    internal static float Half(float width, float q) => width / 2 / q + Beyond;
}

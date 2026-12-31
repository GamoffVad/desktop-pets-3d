using System.Numerics;
namespace Dvadtsatka;

/// <summary>
/// The New Year story: what is in the air and on the ground at every moment of it. Lengths are centimetres of the rover, counted from the place where it stands: x to the side of the robot (Side), z up.
/// The moments are shared with the acting in FeastParts.cs, so the hands and the things meet. Snowballs only: the same clock, cut after the fight.
/// </summary>
internal sealed partial class Story
{
    internal const float Long = 99, Fight = 34, TreeX = -102, TreeY = 12, NavX = 178, HomeX = 98, Ground = 4; private const float High = 112;
    /// <summary>When a ball leaves a hand, how long it flies, from whom to whom (0 robot, 1 Navigator, 2 rover), does it hit.</summary>
    internal static readonly (float At, float Long, int From, int To, bool Hit)[] Throws = [(15.6f, .80f, 1, 0, true), (18, .80f, 0, 1, true), (20.4f, .85f, 1, 0, false), (22.6f, .62f, 0, 2, true), (24.4f, .62f, 1, 2, true), (27, .85f, 2, 0, true), (27.05f, .95f, 2, 1, true)];
    /// <summary>The balls: they leap out of the box one after another; even ones go to Navigator who hangs the lower half, odd ones to the robot.</summary>
    internal static float ToyAt(int n) => 47.6f + .5f * n; internal const float ToyFly = .72f, ToyHold = .34f, ToyHang = .5f, StarAt = 54.2f, StarHang = 56, Burning = 65.4f, Show = 69.4f; internal static int BallOf(int n) => n % 2 == 0 ? n / 2 : 6 + n / 2;
    /// <summary>Poppers: who holds one, and when it goes off.</summary>
    internal static readonly (float At, int Who, string Mesh)[] Pops = [(72.9f, 1, "popper_red"), (79.6f, 0, "popper_blue"), (87.4f, 1, "popper_blue"), (87.55f, 0, "popper_red")];
    private static readonly Vector3 Gold = new(2.5f, 1.35f, .32f), Red = new(2.7f, .22f, .16f), Blue = new(.28f, .70f, 2.9f), Green = new(.30f, 2.3f, .50f), Pink = new(2.6f, .42f, 1.35f), White = new(2.2f, 2.1f, 2.0f), Violet = new(1.35f, .40f, 2.7f), Cyan = new(.25f, 1.9f, 2.4f);
    /// <summary>The rockets: when they leave the box, where they burst (from the middle to the side, part of the height), what they are.</summary>
    internal static readonly (float At, float X, float Y, string Kind, Vector3 A, Vector3 B, float Size)[] Shells =
    [
        (Show, .05f, .80f, "peony", Gold, Red, 1.25f), (71.2f, -.52f, .72f, "chrys", Red, Gold, 1.05f), (73.9f, .50f, .76f, "willow", Gold, Gold, 1.2f), (74.7f, -.64f, .82f, "cross", Violet, White, 1.1f), (75.2f, -.20f, .84f, "ring", Cyan, Blue, 1.1f), (75.5f, -.20f, .84f, "peony", Pink, Violet, .8f), (76.6f, .30f, .66f, "heart", Pink, Red, 1.15f),
        (77.8f, -.66f, .80f, "chrys", Blue, White, 1.05f), (78.3f, .66f, .82f, "palm", Gold, Green, 1.15f), (78.9f, 0, .70f, "crackle", Gold, White, 1.1f), (79.7f, .24f, .76f, "cross", Cyan, Gold, 1.1f), (80.6f, -.40f, .74f, "willow", White, Gold, 1.05f), (81, .42f, .86f, "chrys", Violet, Pink, 1.1f), (81.5f, .02f, .80f, "ring", Red, Gold, 1.2f),
        (82.9f, 0, .84f, "words1", Gold, White, 1), (83.1f, 0, .62f, "words2", Red, Gold, 1), (86, -.70f, .74f, "peony", Red, Gold, 1.1f), (86.2f, .70f, .74f, "peony", Blue, Cyan, 1.1f), (86.6f, -.36f, .86f, "chrys", Green, Gold, 1.1f), (86.8f, .36f, .86f, "chrys", Pink, White, 1.1f), (87.2f, 0, .72f, "willow", Gold, Gold, 1.4f), (87.6f, -.58f, .60f, "crackle", White, Gold, 1.05f), (87.7f, .58f, .60f, "crackle", Gold, White, 1.05f), (87.9f, .02f, .66f, "cross", Pink, White, 1.25f), (88.1f, 0, .88f, "palm", Gold, Red, 1.45f), (88.3f, -.24f, .68f, "peony", Violet, Pink, 1), (88.4f, .26f, .68f, "peony", Cyan, Green, 1),
    ];
    internal const float Climb = 1.62f;

    private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); } private static float In(float t, float a, float b, float soft = .3f) => Smooth(a, a + soft, t) * (1 - Smooth(b - soft, b, t)); private static float Hash(float n) { float s = MathF.Sin(n * 127.1f + 3.7f) * 43758.5453f; return s - MathF.Floor(s); }
    /// <summary>A place of the story on the screen.</summary>
    internal static Vector2 Screen(Duet d, Seen c, Vector3 p) => new(d.Meet + p.X * d.Side * c.Px, c.At.Y + c.Feet - (p.Z * Air.Cos + (p.Y + Air.Edge) * Air.Sin) * c.Px);
    /// <summary>How far the tree is folded, how large it is and how far its garland hangs and burns.</summary>
    internal static float Folded(float t) { float k = Math.Clamp((t - 38.5f) / 1.5f, 0, 1); return 1 - (k >= 1 ? 1 : 1 - MathF.Exp(-4.2f * k) * MathF.Cos(k * 9)) ; } internal static float Lit(float t) => .10f * Smooth(57.6f, 58.6f, t) + .22f * Smooth(58.6f, 60.4f, t) + .30f * Smooth(60.8f, 62.6f, t) + .38f * Smooth(63, 65.2f, t); internal static float Hung(float t) => Math.Clamp((t - 42.4f) / 4.2f, 0, 1);
    /// <summary>The charge of the three makes the tree grow in four leaps: each one swings a little over its goal. The shaken snow (track "shed") falls at the same moments.</summary>
    internal static readonly float[] Leaps = [58.6f, 60.8f, 63f, 65.2f]; internal const float Charge = 58.5f; private static float Leap(float t, float late) { float k = 0; foreach (float at in Leaps) { float x = t - at - late; if (x > 0) k += .25f * (1 - MathF.Exp(-4.2f * x) * MathF.Cos(x * 8.5f)); } return k; }
    /// <summary>How much wider and higher the tree is than the one that came out of the box.</summary>
    internal static (float W, float H) Grow(float t) => (1 + Wider * Leap(t, .10f), 1 + .62f * Leap(t, 0)); private const float Wider = .34f;
    /// <summary>What falls on a pet at this moment; z: how high above the snow the zero of its own centimetres is.</summary>
    internal static SceneLight Light(Duet d, Seen o, Seen c, float t, float z = 0)
    {
        if (d.Kind == Duo.Party) return PartyLight(d, o, c, t, z); if (d.Kind != Duo.Feast) return default; float s = d.Side, k = c.Px / o.Px, x = (o.At.X - d.Meet) / c.Px, lit = Lit(t) * (t < Burning ? .5f + .5f * Hash(MathF.Floor(t * 13)) : 1) * (1 - Smooth(Long - 2.2f, Long - .3f, t)), veil = Smooth(66.6f, 69.2f, t) * (1 - Smooth(90.5f, 93.5f, t)); Vector3 sky = default, from = new(0, -.4f, 1); float most = 0;
        foreach (var q in Shells) { float b = t - q.At - Climb; if (b is < 0 or > 1.8f || q.Kind.StartsWith("words")) continue; var add = (q.A + q.B) * .5f * MathF.Exp(-b * 2.6f) * MathF.Min(1, .25f + b * 9); sky += add; if (add.Length() > most) { most = add.Length(); from = Vector3.Normalize(new(q.X * 260 - x, -90, q.Y * 330)); } } foreach (var (at, _, _) in Pops) if (t >= at && t < at + .5f) sky += new Vector3(1.2f, .85f, .4f) * MathF.Exp(-(t - at) * 11);
        float tw = MathF.Sin(t * 1.9f), star = t < Burning ? 0 : 1 + .8f * MathF.Exp(-(t - Burning) * 1.8f); return new(.26f * veil + .16f * lit, sky * .55f, from, (new Vector3(1.50f + .12f * tw, 1.0f, .60f - .10f * tw) * lit + new Vector3(.5f, .3f, .09f) * star * lit) * .62f, new Vector3((TreeX * s - x) * k, 10 * k, (Ground + 52 * Grow(t).H) * k - z * k));
    }
    /// <summary>The way of the robot: when, how far to his side, and how high his hands are (NaN: he is at home).</summary>
    private static readonly (float T, float X, float H)[] Way = [(30.9f, HomeX, float.NaN), (32.6f, -17, 92), (33.2f, -17, 74), (35.7f, -17, 174), (37.1f, TreeX, 174), (38, TreeX, High + Ground - 6.5f), (38.45f, TreeX, High + Ground - 6.5f), (39.3f, TreeX, 163), (42, TreeX + 12, 133), (43.4f, TreeX - 14, 127), (44.8f, TreeX + 14, 121), (46.4f, TreeX, 132), (47.5f, -30, 118), (54.9f, -30, 118), (55.9f, -58, 128), (56.5f, -58, 128), (57.4f, -34, 116), (60, -40, 100), (67.4f, -40, 100), (69, HomeX, float.NaN)];
    /// <summary>The middle of the robot's picture.</summary>
    internal static Vector2 Fly(Duet d, Seen c, float t, float u, float top)
    {
        bool party = d.Kind == Duo.Party; var Way = party ? Carry : Story.Way;
        float q = c.Px, home = 112 * u / q; float Z(float h) => float.IsNaN(h) ? home : h + 71 * u / q; Vector2 At(float x, float z) => new(d.Meet + x * d.Side * q, Math.Max(top, c.At.Y + c.Feet - z * q)); if (t <= Way[0].T || t >= Way[^1].T) { float up = party ? PartyHop(t) * u / q : 46 * u / q * In(t, 20.7f, 22, .35f); return At(HomeX - (t is > 14 and < 30 ? 0 : 0), home + up); }
        int i = 0; while (t > Way[i + 1].T) i++; var (a, b) = (Way[i], Way[i + 1]); float k = Smooth(a.T, b.T, t), za = Z(a.H), zb = Z(b.H), arc = MathF.Abs(a.X - b.X) > 60 && (float.IsNaN(a.H) || float.IsNaN(b.H)) ? 60 : 0; return At(a.X + (b.X - a.X) * k, za + (zb - za) * k + arc * 4 * k * (1 - k));
    }

    // ---------------------------------------------------------------- the picture of one moment
    /// <summary>A sound of the story: its name, from the left (-1) to the right (1), how loud.</summary>
    public Action<string, float, float>? Noise; private float was = -1; private readonly Vector2[] from = new Vector2[16], hung = new Vector2[16]; private Vector3 grabbed; private readonly Vector4[] balls, glass, lamps; private readonly float[] climb; private static readonly string[] Shapes = ["mirror", "drop", "facet", "icicle"];
    private readonly FeastRenderer paint; public Story(FeastRenderer r) { paint = r; balls = r.Balls; climb = r.Climb; glass = r.Glass; lamps = r.LampsAt; } public void Again() { was = -1; Array.Clear(from); spelt = null; }
    private static Matrix4x4 Put(Vector3 p, float size = 1, float tilt = 0, float turn = 0) => Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(turn) * Matrix4x4.CreateRotationY(tilt) * Matrix4x4.CreateTranslation(p);

    /// <param name="corner">Upper left corner of the picture on the screen.</param>
    public void Fill(Air a, Duet d, float t, Seen r, Seen v, Seen c, double now, Vector2 corner, int w, int h, float scale)
    {
        if (d.Kind == Duo.Party) { PartyFill(a, d, t, r, v, c, now, corner, w, h, scale); return; }
        bool full = d.Kind == Duo.Feast; float end = full ? Long : Fight; int s = d.Side; float q = c.Px, u = r.Px; a.Clear(); a.Time = t; a.Q = q; a.Scale = scale; a.X = d.Meet - corner.X; a.Y = c.At.Y + c.Feet - corner.Y; a.FallFrom = 0; a.FallTo = end - 3; a.Middle = s * (HomeX - NavX) / 2; a.Half = (NavX + HomeX) / 2 + 82; bool Now(float x) => was < x && t >= x; void Sound(string n, float x = 0, float loud = 1) => Noise?.Invoke(n, x, loud);
        Vector2 L(Seen o, Vector2 p) => o.Where(now) + p - corner; Vector3 W(Vector2 p, float y = -34) => a.From(p, y); float Pan(Vector2 p) => Math.Clamp((p.X - a.X) / (w * .5f), -1, 1); Vector2 Hand(Seen o, int side) => L(o, side < 0 ? o.HandL : o.HandR); int near(Seen o) => o == r ? -s : s; // the hand that is turned to the middle
        a.Fall = (full ? 1.6f * Smooth(0, 5, t) - .6f * Smooth(14, 17, t) - .55f * Smooth(66, 69, t) + .45f * Smooth(89, 92, t) : 1.5f * Smooth(0, 4, t)); a.Drift = 1.6f * Smooth(2.5f, 9, t) + 4.6f * Smooth(6, 19, t) + (full ? 1.3f * Smooth(28, 60, t) : 0); a.Fade = 1 - Smooth(end - 1.6f, end - .1f, t); a.Drift *= 1 - .5f * Smooth(end - 3, end, t); a.Veil = full ? .85f * Smooth(66.6f, 69.2f, t) * (1 - Smooth(90.5f, 93.5f, t)) : 0;
        float V(Seen o) => (o.At.X - d.Meet) / q; a.Feet.Add(new(V(c), 0, 40, 0, 62)); a.Feet.Add(new(V(v), -3, 21 * v.Px / q, 0, 96 * v.Px / q)); a.Tread(c, c.At.X - corner.X); a.Tread(v, v.At.X - corner.X); { float up = (c.At.Y + c.Feet - r.At.Y) / q; a.Feet.Add(new(V(r), -4, 30 * u / q, 0, up + 46 * u / q, MathF.Max(0, up - 46 * u / q), .55f)); } if (Now(.1f)) Sound("wind", 0, .5f); if (Now(4)) Sound("bells", 0, .35f);

        // ---- snow on the heads: it grows, and is shaken off
        float Cap(Seen o) => o == r ? t < 11.9f ? Smooth(4.5f, 11, t) : t < 13 ? 0 : t < 16.4f ? .5f * Smooth(12.6f, 16, t) : full ? .7f * Smooth(40, 56, t) * (t < 90.6f ? 1 : 0) : 0 : o == v ? t < 10.6f ? Smooth(4.5f, 10.4f, t) : t < 18.8f ? .55f * Smooth(12, 18, t) : full && t > 30 ? .7f * Smooth(40, 56, t) : 0 : t < 26.9f ? Smooth(4.5f, 14, t) : 0;
        foreach (var o in new[] { r, v, c }) { float k = Cap(o); if (k < .02f) continue; var at = W(L(o, o.Crown), -8); float z = o.Px / q; a.Things.Add(new(o == r ? "cover_robot" : o == v ? "cover_nav" : "cover_rover", Matrix4x4.CreateScale(z * (.80f + .2f * k), z * (.80f + .2f * k), z * (.30f + .7f * k)) * Matrix4x4.CreateRotationZ(o.Turn * .01745f) * Matrix4x4.CreateRotationY(o.Tilt * .01745f) * Matrix4x4.CreateTranslation(at), true, 0, Smooth(0, .12f, k))); }
        void Splash(float at, int id, Func<Vector2> where, float size = 1, bool soft = false) { if (Now(at)) hung[id] = where(); if (t >= at && t < at + 1.6f) { a.Shots.Add(new("splash", 'w', hung[id], 118 * size * q / 2, t - at, true, new(1.5f), default, Size: 2.1f * q / 2, Bright: soft ? .6f : 1, Mirror: s)); a.Shots.Add(new("puff", 'w', hung[id], 150 * size * q / 2, t - at, true, new(1.5f), default, Size: 5 * q / 2, Bright: .5f)); } }
        Splash(10.6f, 12, () => L(v, v.Crown)); if (Now(10.6f)) Sound("snow_slide", Pan(L(v, v.Head)), .7f); Splash(11.9f, 13, () => L(r, r.Crown), 1.35f); if (Now(11.9f)) Sound("snow_slide", Pan(L(r, r.Head)), .9f); Splash(27, 14, () => L(c, c.Crown), .9f); if (Now(27)) Sound("snow_slide", 0, .8f);

        // ---- the snowball fight
        for (int i = 0; i < Throws.Length; i++)
        {
            var (at, len, x, y, hit) = Throws[i]; if (t < at - 1.1f || t > at + len + 1.7f) continue; var from_ = x == 0 ? r : x == 1 ? v : c; var to = y == 0 ? r : y == 1 ? v : c; Vector2 Start() => x == 2 ? L(c, (c.RimA + c.RimB) / 2) : Hand(from_, x == 1 ? -near(from_) : near(from_)) + new Vector2(0, -3 * from_.Px); if (t < at) { if (x == 2) continue; float g = Smooth(at - 1.05f, at - .45f, t); if (Now(at - 1)) Sound("snow_scoop", Pan(Start()), .8f); a.Things.Add(new("snowball", Put(W(Start(), -40), .35f + .9f * g, t * .5f, i), true)); continue; }
            if (was < at) { from[i] = Start(); Sound(x == 2 ? "popper" : "whoosh", Pan(from[i]), x == 2 ? .5f : .8f); } var goal = hit ? L(to, y == 2 ? to.Core + (to.Head - to.Core) * .5f : to.Core + (to.Head - to.Core) * .62f) : new Vector2(a.X + s * (HomeX + 150) * q, a.Y - 6 * q); if (!hit) len *= 1.5f; float k = (t - at) / len;
            if (t < at + len) { float high = x == 2 ? 120 * q : hit ? 34 * q : 40 * q; var p = Vector2.Lerp(from[i], goal, k) - new Vector2(0, 4 * high * k * (1 - k)); a.Things.Add(new("snowball", Put(W(p, -40), 1.25f, k * 9 * s, k * 5), true)); continue; } Splash(at + len, i, () => goal, y == 2 ? .85f : 1); if (Now(at + len)) Sound(y == 2 ? "snow_metal" : "snow_hit", Pan(goal), 1);
        }
        if (full) Rest(a, d, t, r, v, c, L, W, Pan, Hand, Now, Sound, w, h, s, q, scale); was = t;
    }

    private void Rest(Air a, Duet d, float t, Seen r, Seen v, Seen c, Func<Seen, Vector2, Vector2> L, Func<Vector2, float, Vector3> W, Func<Vector2, float> Pan, Func<Seen, int, Vector2> Hand, Func<float, bool> Now, Action<string, float, float> Sound, int w, int h, int s, float q, float scale)
    {
        var rim = (L(c, c.RimA) + L(c, c.RimB)) / 2; a.Rim = (L(c, c.RimA), L(c, c.RimB)); var stand = new Vector3(TreeX * s, TreeY, Ground); if (Now(31.7f) || Now(47.1f) || Now(68.4f)) Sound("lid_open", 0, .7f); if (Now(38.6f) || Now(56.6f) || Now(92)) Sound("lid_close", 0, .7f);
        // ---- the tree
        if (t > 32.3f)
        {
            float held = Smooth(33.1f, 33.4f, t), size = .52f + .48f * Smooth(33.4f, 36.4f, t); var hands = (Hand(r, -1) + Hand(r, 1)) / 2; var top = W(hands, -30); var up = new Vector3(top.X, -30, top.Z - High * size * .97f); if (t < 33.3f) { up = W(rim, -10); up.Z += 8 - High * size + 10 * Smooth(32.3f, 33.1f, t); grabbed = up; } else if (t < 33.7f) up = Vector3.Lerp(grabbed, up, Smooth(33.3f, 33.7f, t));
            float down = Smooth(37.7f, 38.15f, t); var at = Vector3.Lerp(up, stand, down); a.Tree = true; a.TreeAt = at; a.TreeSize = size; a.Folded = Math.Clamp(Folded(t), -.12f, 1); a.TreeIn = t < 36 && at.Z < 70; a.TreeFront = t < 38.4f; a.TreeLean = t is > 33.4f and < 38 ? Math.Clamp(-r.V.X / q * .0012f, -.3f, .3f) + .05f * MathF.Sin(t * 5) * held * (1 - down) : t < 41 && t > 38.4f ? .05f * MathF.Exp(-(t - 38.4f) * 2.4f) * MathF.Sin(t * 14) : 0; a.TreeSnow = Smooth(44, 62, t); a.Hung = Hung(t); a.Star = 1; (a.GrowW, a.GrowH) = Grow(t); a.Grown = Math.Clamp((a.GrowW - 1) / Wider, 0, 1);
            if (t > 38) a.Feet.Add(new(TreeX * s, TreeY - 4, 15, .35f)); if (Now(33.3f)) Sound("tree_lift", 0, .9f); if (Now(38)) Sound("tree_plant", Pan(a.Px(stand)), 1); if (Now(38.5f)) Sound("tree_open", Pan(a.Px(stand)), 1); if (t is > 38 and < 39.7f) { var p = a.Px(stand + new Vector3(0, -20, 0)); a.Shots.Add(new("splash", 'w', p, 170 * q / 2, t - 38, true, new(1.5f), default, Size: 2.4f * q / 2)); a.Shots.Add(new("puff", 'w', p, 300 * q / 2, t - 38, true, new(1.5f), default, Size: 9 * q / 2, Bright: .5f)); } if (Now(42.4f)) Sound("bells", Pan(a.Px(stand)), .8f);
        }
        var grow = new Vector3(a.GrowW, a.GrowW, a.GrowH); Vector2 OnTree(Vector3 p) => a.Px(stand + p * grow); float Shake(float n) { float x = 0; foreach (float at in Leaps) if (t > at) x += MathF.Exp(-(t - at) * 1.5f) * MathF.Sin((t - at) * 9 + n); return x; }
        // ---- toys: out of the box, into a hand, onto a branch
        int hanging = 0; for (int n = 0; n < balls.Length; n++)
        {
            float t0 = ToyAt(n), t1 = t0 + ToyFly, t2 = t1 + ToyHold, t3 = t2 + ToyHang; if (t < t0) break; int i = BallOf(n); var o = n % 2 == 0 ? v : r; string mesh = (i % 4) switch { 0 => "ball_red", 1 => "ball_gold", 2 => "ball_blue", _ => "ball_green" }; if (n == 5 || n == 10) mesh = "cane"; var hook = stand + new Vector3(balls[i].X, balls[i].Y, balls[i].Z) * grow; int side = o == v ? s : -s; Vector2 hand = Hand(o, side) - new Vector2(0, 2 * q);
            if (Now(t0)) Sound("popper", 0, .28f); if (Now(t1)) Sound("glass", Pan(hand), .5f); if (Now(t3)) Sound("ball", Pan(a.Px(hook)), .8f); if (t < t1) { float k = (t - t0) / ToyFly, far = o == v ? 118 * q : 44 * q; var p = Vector2.Lerp(rim, hand, k) - new Vector2(0, 4 * far * k * (1 - k)); a.Things.Add(new(mesh, Put(W(p, -30), 1.1f, k * 11 * s, k * 6), true, 0, 1, k < .25f)); }
            else if (t < t2) a.Things.Add(new(mesh, Put(W(hand, -36), 1.1f, .2f * MathF.Sin(t * 12)), true)); else if (t < t3) { if (was < t2) from[n] = hand; float k = Smooth(t2, t3, t); var p = Vector3.Lerp(W(from[n], -36), hook, k); p.Z += 4 * 10 * k * (1 - k); a.Things.Add(new(mesh, Put(p, 1.1f), true)); } else { float swing = .5f * MathF.Exp(-(t - t3) * 1.6f) * MathF.Sin((t - t3) * 8) + .02f * MathF.Sin(t * 1.4f + n) + .16f * Shake(n); a.Things.Add(new(mesh, Put(hook, 1.1f + .15f * a.Grown, swing, n), false)); hanging++; }
        }
        {   // the star
            var place = stand + new Vector3(0, -1, High * a.GrowH + .5f); float wide = 1 + .28f * a.Grown; var hand = Hand(r, -s) - new Vector2(0, 6 * q); float glow = t < Burning ? 0 : 1 + .8f * MathF.Exp(-(t - Burning) * 1.8f) + .12f * MathF.Sin(t * 3); if (Now(StarAt)) Sound("popper", 0, .4f); if (Now(StarHang + .4f)) Sound("star", Pan(a.Px(place)), .8f); if (t >= StarAt) { float k = Math.Clamp((t - StarAt) / .7f, 0, 1), g = Smooth(StarHang, StarHang + .4f, t); var p = k < 1 ? W(Vector2.Lerp(rim, hand, k) - new Vector2(0, 4 * 50 * q * k * (1 - k)), -36) : Vector3.Lerp(W(hand, -36), place, g); a.Things.Add(new("star", Put(p, wide, k < 1 ? 0 : a.TreeLean, k < 1 ? k * 6.28f : 0), g < .95f, glow * .85f, 1, k < .25f)); }
            a.StarGlow = glow; if (t > Burning) { float k = 1 + 2.2f * MathF.Exp(-(t - Burning) * 1.5f); a.Spots.Add(new(a.Px(place + new Vector3(0, 0, 14)), 38 * q * MathF.Sqrt(k), new Vector3(.95f, .55f, .18f) * k * (.94f + .06f * MathF.Sin(t * 5)), .9f, false)); if (t < Burning + 2) a.Shots.Add(new("crackle", 'f', a.Px(place + new Vector3(0, 0, 10)), 5.5f * q, t - Burning, true, Gold, White, 1, .16f, 1.2f * q / 2, 1)); }
        }
        // ---- the charge of the three goes into the tree
        a.Lit = Lit(t); a.Burn = Smooth(57.4f, 58, t) * (t < Burning ? .62f + .38f * (Hash(MathF.Floor(t * 13)) > .22f ? 1 : .2f) : 1); for (int i = 0; i < 5; i++) a.Lamps[i] = t < Burning + 1 ? 1 : .55f + .75f * MathF.Pow(.5f + .5f * MathF.Sin(t * 1.9f + i * 1.2566f), 2);
        void Flow(Seen o, float t0, float t1, Vector3 colour, Vector2 hand, float zLow, float zHigh, int side, int id)
        {
            float k = In(t, t0, t1, .35f); if (k < .02f) return; for (int i = 0; i < 3; i++) { float tick = MathF.Floor(t * (5 + i) + id * 1.7f + i * .4f), z = zLow + (zHigh - zLow) * Hash(tick * 1.3f + id + i * 7), rad = 44 * (1 - z / 124); var to = OnTree(new(side * rad * (.35f + .5f * Hash(tick + i)), -14, z)); a.Arcs.Add(new(hand, to, id * 3 + i + 1, k * (i == 0 ? 1.15f : .65f), (i == 0 ? 1.5f : .8f), 1 + .3f * i, colour)); if (i == 0) { a.Spots.Add(new(to, 13 * q, colour * .9f * k, .4f, true)); if (Hash(tick) > .55f) a.Shots.Add(new("crackle", 'f', to, 1.6f * q, .15f + (t * (5 + i) + id * 1.7f - tick) * .25f, true, colour, White, 0, .05f, 1.0f * q / 2, 1.2f * k)); } }
            a.Spots.Add(new(hand, 15 * q * (1 + .12f * MathF.Sin(t * 37 + id)), colour * .85f * k, .5f, true)); a.Sky += colour * .10f * k; a.SkyAt = stand + new Vector3(0, -60, 60);
        }
        Vector3 amber = new(2.2f, 1.05f, .25f), ice = new(.28f, 1.35f, 2.5f), mint = new(.45f, 2.1f, 1.25f); Flow(v, 58.5f, 65.9f, amber, Hand(v, s), 14, 46, -s, 1); Flow(v, 58.8f, 65.9f, amber, Hand(v, -s), 22, 60, -s, 2); Flow(r, 60.8f, 65.9f, ice, Hand(r, -s), 62, 100, s, 3); Flow(r, 61, 65.9f, ice, L(r, r.Core), 50, 84, s, 4); Flow(c, 63, 65.9f, mint, L(c, c.Flag), 34, 72, s, 5); if (Now(58.5f) || Now(60.8f) || Now(63)) Sound("spark", 0, .8f); if (Now(58.6f)) Sound("sizzle", 0, .6f); if (Now(61)) Sound("power_up", 0, .7f); if (Now(Burning)) { Sound("star", 0, 1); Sound("lamps", 0, .8f); }
        Magic(a, t, stand, grow, Shake, Now, Sound, Pan, s, q, scale);
        // ---- fire in the sky
        float sky = a.Y - 20 * q; Vector2 Peak(float x, float y) => new(w / 2f + x * w * .40f, a.Y - y * sky); float k0 = Math.Clamp(sky / 96, 6.5f, 14); int sh = 0; foreach (var x in Shells)
        {
            float g = t - x.At; sh++; if (g < -.6f || g > 9) continue; bool words = x.Kind.StartsWith("words"); var peak = Peak(x.X, x.Y); string mesh = (sh % 3) switch { 0 => "rocket_red", 1 => "rocket_blue", _ => "rocket_gold" }; if (g < 0) { var p = W(rim, -8); p.Z += -34 + 24 * Smooth(-.6f, -.1f, g); a.Things.Add(new(mesh, Put(p, .9f), true, 0, 1, true)); continue; } if (was < x.At) { from[sh % 16] = rim; Sound("rocket", Pan(rim), .55f); }
            var o = from[sh % 16]; float far = (o.Y - peak.Y) / 60, slant = (peak.X - o.X) / MathF.Max(1, o.Y - peak.Y); if (g < Climb) { float m = climb[Math.Clamp((int)(g * 20), 0, climb.Length - 1)], m2 = climb[Math.Clamp((int)(g * 20) + 1, 0, climb.Length - 1)]; m += (m2 - m) * (g * 20 % 1); var p = o + new Vector2(m * far * slant, -m * far); if (g < 1.3f) a.Things.Add(new(mesh, Put(W(p, -20), .9f * (1 - .5f * g), slant), g > .05f && m * far > 20 * q || true, 0, 1, m * far < 34 * q)); { var jet = p + new Vector2(-slant, 1) * 21 * q * (1 - .5f * g); bool near = m * far < 60 * q; float f = .85f + .3f * Hash(MathF.Floor(t * 30) + sh); a.Spots.Add(new(jet, 30 * q * (1 - .45f * g), new Vector3(.42f, .20f, .07f) * f, 0, near)); a.Spots.Add(new(jet, 9 * q * (1 - .4f * g), new Vector3(3.2f, 2.0f, .9f) * f, .5f, near)); } if (g < .5f) { a.Sky += Gold * .25f * (1 - g * 2); a.SkyAt = W(o, -30) + new Vector3(0, 0, 40); } }
            if (g < 2.6f) a.Shots.Add(new("ascent", 'f', o, far, g, false, new(2.6f, 1.6f, .6f), new(1.6f, .7f, .2f), 1, .07f, 1.4f * scale, 1.5f, Slant: slant)); if (g is > .02f and < 3.2f) for (int i = 0; i < 4; i++) { float at = i * .11f, age = g - at; if (age < 0) continue; float m = climb[Math.Clamp((int)(at * 20), 0, climb.Length - 1)] * far; a.Puffs.Add(new(o + new Vector2(m * slant + 9 * age * q * (Hash(i + sh) - .3f), -m + 5 * q - 5 * age * q), (9 + 16 * MathF.Sqrt(age)) * q, 1 + age * 4, i + sh, .30f * MathF.Exp(-age * 1.1f) * Smooth(0, .1f, age), Gold * .25f * MathF.Exp(-age * 4), false)); }
            float b = g - Climb; if (b < 0) continue; if (Now(x.At + Climb)) Sound(x.Size > 1.15f ? "burst_c" : sh % 2 == 0 ? "burst_a" : "burst_b", Pan(peak), .9f); float size = words ? w * .40f / 23.1f : k0 * x.Size; float pt = 1.55f * scale * (words ? 1.15f : 1); if (b < 5)
            {
                if (x.Kind == "cross") { a.Shots.Add(new("cross", 'f', peak, size, b, false, White, x.A, 0, .30f, 2.6f * scale, 3f, Embers: 8, Gold: .3f)); a.Shots.Add(new("cross2", 'f', peak, size, b, false, x.A, x.B, 1, .42f, 2.2f * scale, 3f, Embers: 3, Gold: .3f)); if (Now(x.At + Climb + .85f)) Sound("crackle", Pan(peak), .7f); }
                else if (x.Kind == "crackle") { a.Shots.Add(new("crackle", 'f', peak, size, b, false, x.A, x.B, 0, .34f, 2.0f * scale, 2.2f, Embers: 5)); a.Shots.Add(new("crack2", 'f', peak, size, b, false, White, Gold, 1, .05f, 1.7f * scale, 2.6f)); if (Now(x.At + Climb + 1)) Sound("crackle", Pan(peak), .8f); }
                else a.Shots.Add(new(x.Kind, 'f', peak, size, x.Kind == "willow" ? b * 1.05f : b, false, x.A, x.B, words ? .6f : 1, x.Kind switch { "chrys" => 1.15f, "willow" => 1.7f, "palm" => 1.35f, "words1" or "words2" => .10f, "heart" => .11f, "ring" => .20f, _ => .62f }, x.Kind == "palm" ? 3.4f * scale : words ? 2.2f * scale : 2.1f * scale, words ? 2.3f : 3.4f, Embers: x.Kind switch { "chrys" => 14, "willow" => 26, "palm" => 40, "peony" => 4, _ => 0 }, Gold: x.Kind switch { "willow" or "palm" => .9f, "chrys" => .8f, "peony" => .45f, _ => .15f }));
            }
            float flash = MathF.Exp(-b * 5.5f); if (!words) { a.Spots.Add(new(peak, k0 * 15 * x.Size, (x.A + White) * .32f * flash, .8f, false)); if (b < 1.4f) { var add = (x.A + x.B) * .5f * MathF.Exp(-b * 3.4f) * .75f; if (add.Length() > a.Sky.Length()) a.SkyAt = W(peak, -60) with { Z = Math.Min(300, W(peak, -60).Z) }; a.Sky += add; } }
            else if (b < 4) { a.Sky += x.A * .12f * MathF.Exp(-b * .8f); a.SkyAt = new(0, -80, 260); } if (b < 4.5f && !words) for (int i = 0; i < 4; i++) { float ang = i * 1.7f + sh; a.Puffs.Add(new(peak + new Vector2(MathF.Cos(ang), .8f * MathF.Sin(ang)) * k0 * (3 + 3.4f * MathF.Sqrt(b)) + new Vector2(5 * b * q, 3 * b * q), k0 * (5 + 4.5f * MathF.Sqrt(b)) * x.Size, 1 + b * 3.2f, ang, .20f * Smooth(0, .25f, b) * MathF.Exp(-b * .75f), (x.A * .55f + White * .25f) * (2.2f * MathF.Exp(-b * 4) + .30f * MathF.Exp(-b * 1.1f)), false)); }
        }
        Camera(a, t, stand, Peak, w, q, scale);
        a.Litter = .30f * Smooth(75.5f, 79, t) + .22f * Smooth(82, 86, t) + .48f * Smooth(89.5f, 94, t);
        // ---- poppers: paper and a comet that goes up and bursts into paper high above
        foreach (var (at, who, mesh) in Pops)
        {
            float g = t - at; if (g < -2.2f) continue; var o = who == 0 ? r : v; int side = o == v ? s : -s; if (at > 87) side = -side; var hand = Hand(o, side); float tilt = (hand.X > a.X ? -1 : 1) * .30f * (o == r ? -1 : 1); if (o == v) tilt = (hand.X > a.X ? -1 : 1) * .32f; float kick = g < 0 ? 0 : MathF.Exp(-g * 9); var dir = new Vector2(MathF.Sin(tilt), -MathF.Cos(tilt)); var mouth = hand + dir * (15 - 5 * kick) * q; if (g < 2.6f) a.Things.Add(new(mesh, Put(W(hand + dir * (5 - 5 * kick) * q, -40), 1.35f * Smooth(-2.2f, -1.8f, g) * (1 - Smooth(2.2f, 2.6f, g)) + .001f, tilt), true)); if (g < 0) continue;
            if (Now(at)) { hung[8 + who + (at > 87 ? 2 : 0)] = mouth; Sound("popper", Pan(mouth), 1); Sound("confetti", Pan(mouth), .8f); } var from_ = hung[8 + who + (at > 87 ? 2 : 0)]; if (g < 6) a.Shots.Add(new("confetti", 'p', from_, 92 * q, g, true, default, default, Size: 1.35f * q)); if (g < 1) a.Spots.Add(new(from_, 40 * q, new Vector3(2.4f, 1.7f, .8f) * MathF.Exp(-g * 11), .9f, true)); if (g < 1.8f) a.Shots.Add(new("crackle", 'f', from_, 5 * q, g * 1.3f, true, Gold, White, 1, .10f, 1.4f * scale, 1.8f)); if (g < 2) for (int i = 0; i < 3; i++) a.Puffs.Add(new(from_ + dir * (8 + 26 * MathF.Sqrt(g)) * (.6f + .3f * i) * q, (10 + 22 * MathF.Sqrt(g)) * q, 1 + g * 5, i * 2 + at, .32f * MathF.Exp(-g * 2.2f), Gold * .4f * MathF.Exp(-g * 8), true));
            {   // serpentine: two bunches go over to the tree, the last ones come down round the rover
                var m = W(from_, -34); bool last = at > 87; string name = last ? "ribC" : who == 1 ? "ribA" : "ribB"; var start = last ? new Vector3(0, -34, 100) : who == 1 ? new Vector3(-155 * s, -34, 98) : new Vector3(80 * s, -34, 102); float near = MathF.Pow(1 - Math.Clamp(g / 1.1f, 0, 1), 2); var shift = (m - start) * near; if (last) shift = new(m.X * (.45f + .55f * near), -6, (m.Z - 100) * near); a.Ribbons.Add(new(name, false, g, shift, (1 + who + (last ? 2 : 0)) * s, true));
            }
            float up = Math.Min(.50f * sky, from_.Y - 80 * scale); var high = from_ + new Vector2(MathF.Tan(tilt) * up * .8f, -up); if (g < 1.9f) a.Shots.Add(new("ascent", 'f', from_, up / 60, g * 2, true, new(2.4f, 1.9f, 1.0f), Gold, 1, .07f, 1.2f * scale, 1.5f, Slant: (high.X - from_.X) / up)); float b = g - .78f; if (b is > 0 and < 7) { if (Now(at + .78f)) Sound("burst_b", Pan(high), .5f); a.Shots.Add(new("confetti", 'p', high + new Vector2(0, 90 * q), 100 * q, b, true, default, default, Size: 1.3f * q)); a.Shots.Add(new("peony", 'f', high, 5.2f * q, b, true, who == 0 ? Cyan : Gold, White, 1, .20f, 1.6f * scale, 2.2f)); a.Spots.Add(new(high, 46 * q, White * .8f * MathF.Exp(-b * 8), .8f, true)); }
        }
    }

    /// <summary>What the charge does to the tree besides the light: mirrored toys open on its branches, snow slides off, golden dust runs round it, the star sends a wave over the snow and strews sparks; two fountains burn during the fireworks.</summary>
    private void Magic(Air a, float t, Vector3 stand, Vector3 grow, Func<float, float> Shake, Func<float, bool> Now, Action<string, float, float> Sound, Func<Vector2, float> Pan, int s, float q, float scale)
    {
        var foot = a.Px(stand); float pan = Pan(foot), metre = 108 * q;
        void Round(string track, char look, float g, Vector3 c1, Vector3 c2, float tail, float size, float bright, float end = 1) { for (int i = 0; i < 2; i++) a.Shots.Add(new(track, look, foot, metre, g, i == 1, c1, c2, end, tail, size, bright, Gold: .2f, Split: true)); }
        if (t < Charge) return;
        for (int i = 0; i < Leaps.Length; i++) { if (Now(Leaps[i])) { Sound("tree_open", pan, .55f + .1f * i); Sound("glass", pan, .4f); } if (Now(Leaps[i] + .35f)) Sound("snow_slide", pan, .8f); }
        if (Now(Charge + .3f)) Sound("bells", pan, .6f);
        Round("shed", 'w', t - Charge, new(1.5f), default, 0, 1.05f * q, .85f); Round("swirl", 'f', t - Charge, new(2.8f, 1.9f, .8f), new(2.4f, 1.1f, .25f), .085f, .60f * q, 2.0f);
        for (int i = 0; i + 1 < glass.Length; i += 2)
        {
            var p = glass[i]; var kind = glass[i + 1]; float at = Charge + .9f + p.Z / 102 * 5.4f + .3f * kind.W, g = t - at; if (g < 0) continue; if (Now(at) && i % 4 == 0) Sound("ball", pan, .35f); int shape = (int)kind.X; float open = 1 - MathF.Exp(-6 * g) * MathF.Cos(g * 11), r = p.W * 1.12f * open;
            var hook = stand + new Vector3(p.X, p.Y, p.Z) * grow; float swing = .13f * Shake(i) + .5f * MathF.Exp(-g * 1.6f) * MathF.Sin(g * 8) + .018f * MathF.Sin(t * 1.2f + i), turn = kind.W * 6.28f + (shape == 2 ? t * .35f : .12f * MathF.Sin(t * .7f + i));
            a.Things.Add(new(Shapes[shape], Matrix4x4.CreateTranslation(0, 0, -1.3f) * Matrix4x4.CreateScale(shape == 3 ? r * .92f : r) * Matrix4x4.CreateRotationZ(turn) * Matrix4x4.CreateRotationY(swing) * Matrix4x4.CreateTranslation(hook), false, kind.Y + 16 * kind.Z));
            if (g < .7f) a.Spots.Add(new(a.Px(hook - new Vector3(0, 6, p.W * 1.3f)), (8 + p.W * 2) * q, new Vector3(1.5f, 1.1f, .55f) * MathF.Exp(-g * 5), .9f, false));
        }
        float after = t - Burning; if (after < 0) return; if (Now(Burning)) { Sound("snow_hit", pan, .8f); Sound("whoosh", pan, .7f); }
        if (after < 2.5f) { Round("shock", 'w', after, new(1.55f), default, 0, 1.05f * q, .75f); for (int i = 0; i < 14; i++) { float side = i % 2 == 0 ? 1 : -1, far = 34 + (90 + 150 * Hash(i * 2.3f)) * (1 - MathF.Exp(-after * 2.2f)); a.Puffs.Add(new(a.Px(stand + new Vector3(side * far, -8, 6 + 16 * Hash(i * 5.1f) * MathF.Sqrt(after))), (15 + 26 * MathF.Sqrt(after)) * q, 1 + after * 4.5f, i * 1.9f, .34f * Smooth(0, .12f, after) * MathF.Exp(-after * 1.7f), new Vector3(.95f, .85f, .70f) * (.35f + .5f * MathF.Exp(-after * 3)), i % 3 != 0)); } }
        { float g = after % 12; int turn_ = (int)(after / 12); for (int i = 0; i < 2; i++) { float x = g + 12 * i; if (i > turn_ || x > 16.7f) continue; a.Shots.Add(new("stardust", 'f', foot, metre, x, true, new(2.6f, 2.0f, 1.0f), new(2.2f, 1.1f, .3f), 1, .07f, .55f * q, 1.5f, Gold: .2f)); } }
        for (int i = 0; i < 4; i++)
        {   // the fountains stand on both sides of the robot, one pair with the first rockets, one before the finale
            float at = i < 2 ? 71.6f : 83.8f, g = t - at; if (g < -1.4f || g > 8.6f) continue; float x = i % 2 == 0 ? 50 : 150; var place = new Vector3(x * s, -5, Ground + 3 - 14 * (1 - Smooth(-1.4f, -.5f, g)) - 14 * Smooth(7.4f, 8.5f, g)); a.Things.Add(new(i % 2 == 0 ? "popper_red" : "popper_blue", Put(place, .8f), true)); if (g is < 0 or > 7.2f) continue; if (Now(at)) { Sound("rocket", Pan(a.Px(place)), .35f); Sound("sizzle", Pan(a.Px(place)), .5f); } if (Now(at + 3)) Sound("sizzle", Pan(a.Px(place)), .45f);
            var mouth = a.Px(place + new Vector3(0, 0, 9)); float burn = Smooth(0, .7f, g) * (1 - Smooth(5.2f, 6, g)) * (.85f + .15f * Hash(MathF.Floor(t * 30) + i)); a.Shots.Add(new("fountain", 'f', mouth, 58 * q, g, true, i % 2 == 0 ? new(2.8f, 2.0f, .9f) : new(2.2f, 2.3f, 2.6f), i % 2 == 0 ? new(2.4f, .9f, .2f) : new(.5f, 1.1f, 2.6f), 1, .13f, .75f * q, 2.1f, Gold: .35f)); a.Spots.Add(new(mouth, 26 * q, new Vector3(1.6f, 1.05f, .45f) * burn, .7f, true)); a.Puffs.Add(new(mouth - new Vector2(-6 * s, 30) * q, 26 * q, 2 + g * 1.8f, i, .13f * burn, Gold * .25f, false)); a.Sky += Gold * .05f * burn;
        }
        if (t is > 86.4f and < 93.4f) { if (Now(86.5f)) Sound("crackle", 0, .7f); a.Shots.Add(new("curtain", 'f', new(a.X + a.Middle * q, a.Y - Math.Min(a.Y * .93f, 560 * q)), Math.Min(40 * q, a.Y * .060f), t - 86.4f, false, new(2.8f, 1.9f, .8f), Gold, 1, .55f, 1.7f * scale, 2.2f, Embers: 4, Gold: .8f)); }
    }

    private static readonly Vector3[] tone = [new(1.9f, 1.25f, .50f), new(1.9f, .16f, .10f), new(.18f, 1.5f, .34f), new(.16f, .55f, 2.1f), new(1.9f, .62f, .08f)]; private static readonly (float K, float R, float P)[] row = [(.35f, 5, .16f), (.62f, 11, .10f), (.85f, 4, .20f), (1.25f, 17, .07f), (1.55f, 7, .14f), (1.9f, 26, .05f)]; /* colours of the garland; reflexes: how far beyond the middle, radius, power */
    /// <summary>The camera: lamps out of focus close to the lens, the focus that finds the tree, reflexes between the glasses, the iris. All this lies on the scene only, the desktop stays as it is.</summary>
    private void Camera(Air a, float t, Vector3 stand, Func<float, float, Vector2> Peak, int w, float q, float scale)
    {
        a.Soft = 3.2f * scale * Smooth(1, 4, t); if (t < 42.4f) return; float shine = a.Lit * a.Burn, after = t - Burning, flash = after < 0 ? 0 : MathF.Exp(-after * 1.7f); a.Iris = 1 + .45f * flash * Smooth(0, .08f, after); var grow = new Vector3(a.GrowW, a.GrowW, a.GrowH); 
        // the garland wakes up out of focus: large soft discs shrink to points
        float pull = after < 0 ? 0 : Smooth(0, .10f, after) * MathF.Exp(-after * 1.7f); if (pull > .02f) for (int i = 2, n = 0; i < lamps.Length && n < 40; i += 3) { var l = lamps[i]; if (l.Y > 4) continue; n++; a.Lens.Add(new(a.Px(stand + new Vector3(l.X, l.Y, l.Z) * grow), (2.5f + 13 * pull) * q, tone[(int)l.W] * .30f * Smooth(.02f, .25f, pull), 0, true, 1)); }
        // lights very near the lens: they swim slowly, no two alike
        float near = Smooth(.3f, 1, shine) * (1 - Smooth(Long - 5, Long - 2, t)); if (near > .01f) for (int i = 0; i < 13; i++) { float h1 = Hash(i * 3.1f + 2), h2 = Hash(i * 5.7f + 1), h3 = Hash(i * 1.9f + 7), life = .5f + .5f * MathF.Sin(t * (.25f + .3f * h3) + h1 * 6.3f); var p = stand + new Vector3((h1 - .5f) * 250 + 9 * MathF.Sin(t * .21f + i), -60, 14 + 185 * h2 + 7 * MathF.Sin(t * .17f + i * 2)); a.Lens.Add(new(a.Px(p), (7 + 17 * h3 * h3) * q, tone[i % 5] * a.Lamps[i % 5] * (.075f + .11f * (1 - h3)) * life * near, 0, true, 1, .2f)); }
        void Flare(Vector2 at, Vector3 c, float power)
        {   // reflexes lie on the line through the middle of the picture
            if (power < .02f) return; var mid = new Vector2(a.X + a.Middle * q, a.Y - Math.Min(a.Y * .5f, 150 * q)); var d = mid - at; a.Lens.Add(new(at, 150 * q, c * .55f * power, 0, true, 3, 0, .05f)); a.Lens.Add(new(at, 60 * q, c * .30f * power, 0, true, 3, 0, .08f)); 
            for (int i = 0; i < row.Length; i++) { var tint = i % 3 == 0 ? new Vector3(1.1f, .8f, .5f) : i % 3 == 1 ? new Vector3(.6f, 1.05f, .8f) : new Vector3(.65f, .7f, 1.3f); a.Lens.Add(new(at + d * row[i].K, row[i].R * q, c * tint * row[i].P * power, 0, true, i % 2 == 0 ? 1 : 2)); }
        }
        if (after > 0) Flare(a.Px(stand + new Vector3(0, -2, High * a.GrowH + 15)), new(1.9f, 1.15f, .45f), (.20f + .05f * MathF.Sin(t * 1.3f) + 1.5f * flash) * (1 - Smooth(Long - 4, Long - 1.6f, t)) * (1 - .6f * a.Veil));
        foreach (var x in Shells) { float b = t - x.At - Climb; if (b is < 0 or > .7f || x.Size < 1.15f) continue; Flare(Peak(x.X, x.Y), (x.A + White) * .5f, .9f * MathF.Exp(-b * 6)); }
    }
}

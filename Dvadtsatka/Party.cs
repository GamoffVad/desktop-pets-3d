using System.Numerics;
namespace Dvadtsatka;

// A birthday: the robot lifts a cake out of the box of the rover, the candles are lit, balloons rise, the name stands in lights above, the rover plays the tune, all three blow the candles out.
// The things are here in Story, the acting of the three below; all read the same clock. It needs no snow; when there is some, the cake stands in it.

internal sealed partial class Story
{
    internal const float PartyLong = 35, CandlesAt = 8.9f, NameAt = 11.6f, TuneAt = 13.6f, BlowAt = 22.4f; private const float CakeTall = 58, CakeTop = 39.6f;
    /// <summary>The way of the robot with the cake: it hangs under his hands in a beam.</summary>
    private static readonly (float T, float X, float H)[] Carry = [(2.2f, HomeX, float.NaN), (3.7f, -17, 100), (4.2f, -17, 100), (5.8f, -17, 166), (6.8f, TreeX, 166), (7.8f, TreeX, 97), (8.2f, TreeX, 97), (9.5f, HomeX, float.NaN)];
    private static float PartyHop(float t) => 30 * In(t, 24.8f, 26.2f, .5f) + 20 * In(t, 30, 33, .8f);
    internal static readonly (float At, int Who, string Mesh)[] PartyPops = [(12, 0, "popper_blue"), (12.15f, 1, "popper_red"), (25.2f, 1, "popper_blue"), (25.35f, 0, "popper_red")];
    internal static readonly (float At, float X, float Y, string Kind, Vector3 A, Vector3 B, float Size)[] PartyShells =
    [
        (22.9f, -.62f, .74f, "peony", Pink, Gold, 1), (23.2f, .62f, .76f, "chrys", Violet, White, 1), (24.3f, -.80f, .60f, "ring", Cyan, Blue, .9f), (24.6f, .80f, .60f, "heart", Pink, Red, 1), (25.5f, -.66f, .82f, "palm", Gold, Green, 1), (25.8f, .66f, .82f, "peony", Blue, Cyan, 1),
        (27, -.78f, .66f, "heart", Red, Pink, 1), (27.2f, .78f, .68f, "chrys", Gold, White, 1.05f), (28.2f, -.60f, .76f, "crackle", White, Gold, 1), (28.4f, .60f, .78f, "crackle", Gold, White, 1),
    ];
    /// <summary>When a balloon leaves the box; the first three go to Navigator, the next three stay with the rover, the rest hang in the air: x to the side of the robot, height.</summary>
    internal static float BalloonAt(int i) => 9.8f + .24f * i; private const int Balloons = 14; internal const float BalloonsGo = 30.4f;
    private static readonly (float X, float Z, float R)[] Hang = [(-12, 62, 11), (10, 70, 12), (-1, 86, 10.5f), (-13, 52, 10.5f), (11, 60, 11.5f), (-2, 78, 11), (-128, 132, 12), (-66, 150, 11), (56, 146, 12), (152, 122, 11.5f), (-224, 118, 11.5f), (142, 176, 10.5f), (-206, 172, 12.5f), (34, 178, 10.5f)];
    private Duet? spelt; private float hailWide, nameWide, ageWide;

    /// <summary>The candles on the cake: digits for an age that is known, otherwise a ring of seven. Where it stands, its wick.</summary>
    internal static (string Mesh, Vector3 At, float Size, Vector2 Wick)[] Candles(int age)
    {
        if (age is <= 0 or > 999) { var ring = new (string, Vector3, float, Vector2)[7]; for (int i = 0; i < 7; i++) { float a = i * 6.2832f / 7 + .45f; ring[i] = ("candle", new(8.4f * MathF.Cos(a), 8.4f * MathF.Sin(a), CakeTop), 1, new(.2f, 9.9f)); } return ring; }
        string s = age.ToString(); int n = s.Length; float size = n == 1 ? 1.15f : n == 2 ? 1 : .78f, step = 10.2f * size; var o = new (string, Vector3, float, Vector2)[n]; for (int i = 0; i < n; i++) { int k = s[i] - '0'; o[i] = ("num" + k, new((i - (n - 1) / 2f) * step, -2, CakeTop), size, new(k switch { 1 or 5 => .8f, 4 => 1.4f, 6 => 2, _ => .2f }, 13.6f)); } return o;
    }
    /// <summary>How strongly a candle burns.</summary>
    private static float Burns(int i, float t) { float g = t - CandlesAt - .32f * i; return g < 0 ? 0 : (Smooth(0, .25f, g) + .8f * MathF.Exp(-g * 5)) * (1 - Smooth(0, .16f, t - BlowAt - .55f - .09f * i)); }
    private static float Glimmer(float t, int i) => .88f + .09f * MathF.Sin(t * 11 + i * 2.1f) + .06f * MathF.Sin(t * 23 + i * 4.7f); private static float Dusk(float t) => Smooth(9.8f, 12, t) * (1 - Smooth(31, 33, t));

    private static SceneLight PartyLight(Duet d, Seen o, Seen c, float t, float z)
    {
        float s = d.Side, k = c.Px / o.Px, x = (o.At.X - d.Meet) / c.Px, lit = Burns(0, t) * Glimmer(t, 0); Vector3 sky = default, from = new(0, -.4f, 1); float most = 0;
        void Flash(float b, Vector3 add, float fx, float fy, float fade) { if (b is < 0 or > 1.8f) return; add *= MathF.Exp(-b * fade) * MathF.Min(1, .25f + b * 9); sky += add; if (add.Length() > most) { most = add.Length(); from = Vector3.Normalize(new(fx * 260 - x, -90, fy * 330)); } }
        foreach (var q in PartyShells) Flash(t - q.At - Climb, (q.A + q.B) * .5f, q.X, q.Y, 2.6f); Flash(t - NameAt - .5f, Gold * .9f, 0, .8f, 1.6f); Flash(t - 26.4f, Pink * .7f, 0, .8f, 1.8f); foreach (var (at, _, _) in PartyPops) if (t >= at && t < at + .5f) sky += new Vector3(1.2f, .85f, .4f) * MathF.Exp(-(t - at) * 11);
        return new(.20f * Dusk(t), sky * .5f, from, new Vector3(1.55f, .92f, .42f) * lit * .60f, new Vector3((TreeX * s - x) * k, 6 * k, (CakeTall - z) * k));
    }

    private void PartyFill(Air a, Duet d, float t, Seen r, Seen v, Seen c, double now, Vector2 corner, int w, int h, float scale)
    {
        int s = d.Side; float q = c.Px, u = r.Px; a.Clear(); a.Time = t; a.Q = q; a.Scale = scale; a.X = d.Meet - corner.X; a.Y = c.At.Y + c.Feet - corner.Y; a.FallFrom = -9; a.Middle = s * (HomeX - NavX) / 2; a.Half = (NavX + HomeX) / 2 + 82; a.Fade = 1 - Smooth(PartyLong - 1.5f, PartyLong - .1f, t); a.Veil = .60f * Dusk(t); a.Soft = 0;
        bool Now(float x) => was < x && t >= x; void Sound(string n, float x = 0, float loud = 1) => Noise?.Invoke(n, x, loud); Vector2 L(Seen o, Vector2 p) => o.Where(now) + p - corner; Vector3 W(Vector2 p, float y = -34) => a.From(p, y); float Pan(Vector2 p) => Math.Clamp((p.X - a.X) / (w * .5f), -1, 1); Vector2 Hand(Seen o, int side) => L(o, side < 0 ? o.HandL : o.HandR);
        if (spelt != d) { spelt = d; string name = d.Guest.Name.ToUpperInvariant(); hailWide = paint.Spell("hail", "С ДНЁМ РОЖДЕНИЯ!", 1000, 9.6f); nameWide = name.Length > 0 ? paint.Spell("name", name, 900, 10.4f) : 0; ageWide = d.Guest.Age > 0 ? paint.Spell("age", Birthdays.Say(d.Guest.Age).ToUpperInvariant(), 420, 8.4f) : 0; }
        float V(Seen o) => (o.At.X - d.Meet) / q; a.Feet.Add(new(V(c), 0, 40, 0, 62)); a.Feet.Add(new(V(v), -3, 21 * v.Px / q, 0, 96 * v.Px / q)); a.Tread(c, c.At.X - corner.X); a.Tread(v, v.At.X - corner.X); { float up_ = (c.At.Y + c.Feet - r.At.Y) / q; a.Feet.Add(new(V(r), -4, 30 * u / q, 0, up_ + 46 * u / q, MathF.Max(0, up_ - 46 * u / q), .55f)); }
        var rim = (L(c, c.RimA) + L(c, c.RimB)) / 2; a.Rim = (L(c, c.RimA), L(c, c.RimB)); if (Now(1.9f) || Now(9.5f) || Now(22.5f)) Sound("lid_open", 0, .6f); if (Now(8.3f) || Now(13.4f) || Now(29.6f)) Sound("lid_close", 0, .6f); float air = Smooth(BlowAt, BlowAt + .3f, t) * (1 - Smooth(BlowAt + 1, BlowAt + 1.5f, t));

        // ---- the cake
        var stand = new Vector3(TreeX * s, 6, 0); if (t > 3.3f)
        {
            float size = .60f + .40f * Smooth(4.6f, 6.4f, t), lift = Smooth(4.1f, 4.4f, t), down = Smooth(7.55f, 7.95f, t); var hands = (Hand(r, -1) + Hand(r, 1)) / 2; var up = W(hands, -26); up.Z -= CakeTall * size + 20; if (t < 4.3f) { var low = W(rim, -6); low.Z += -52 * size + 12 * Smooth(3.3f, 4.1f, t); if (t < 4.1f) { up = low; grabbed = low; } else up = Vector3.Lerp(grabbed, up, Smooth(4.1f, 4.3f, t)); } else if (t < 4.7f) up = Vector3.Lerp(grabbed, up, Smooth(4.1f, 4.7f, t));
            float drop = t - 7.95f, squash = drop > 0 ? .05f * MathF.Exp(-drop * 5) * MathF.Cos(drop * 20) : 0, sway = t < 7.9f ? .05f * MathF.Sin(t * 4.2f) * lift * (1 - down) + Math.Clamp(-r.V.X / q * .0010f, -.16f, .16f) : 0; var at = Vector3.Lerp(up, stand, down); bool front = t < 8, inside = t < 5.4f && at.Z < 60;
            var M = Matrix4x4.CreateScale(size * (1 + squash * .5f), size * (1 + squash * .5f), size * (1 - squash)) * Matrix4x4.CreateRotationZ(.35f * MathF.Sin(t * .22f)) * Matrix4x4.CreateRotationY(sway) * Matrix4x4.CreateTranslation(at); var all = Candles(d.Guest.Age); float heat = 0; for (int i = 0; i < all.Length; i++) heat += Burns(i, t) * Glimmer(t, i) / all.Length; a.Things.Add(new("cake", M, front, heat, 1, inside)); var sit = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(sway) * Matrix4x4.CreateTranslation(at);
            for (int i = 0; i < all.Length; i++)
            {
                var (mesh, p, z, wick) = all[i]; float fire = Burns(i, t), g = Glimmer(t, i); a.Things.Add(new(mesh, Matrix4x4.CreateScale(z) * Matrix4x4.CreateTranslation(p) * sit, front, fire * g, 1, inside)); var tip = a.Px(Vector3.Transform(p + new Vector3(wick.X, 0, wick.Y) * z, sit)); float lit = CandlesAt + .32f * i, out_ = BlowAt + .55f + .09f * i;
                if (Now(lit)) { Sound("spark", Pan(tip), .5f); if (i == 0) Sound("sizzle", Pan(tip), .25f); } if (t >= lit && t < lit + .8f) a.Shots.Add(new("crackle", 'f', tip, 1.5f * q, (t - lit) * 1.6f, true, Gold, White, 1, .08f, .8f * q / 2, 1.3f));
                if (fire > .01f) { float lean = (.05f * MathF.Sin(t * 5 + i) + s * .9f * air) * q, tall = g * MathF.Sqrt(fire) * (1 - .35f * air); var f = tip + new Vector2(lean * 2.2f, -2.6f * q * tall); a.Spots.Add(new(f + new Vector2(lean, -.9f * q * tall), 4.3f * q * tall, new Vector3(2.6f, 1.05f, .20f) * fire, 0, front, 0, 0, 1.9f)); a.Spots.Add(new(f, 2.5f * q * tall, new Vector3(3.6f, 2.7f, 1.3f) * fire, 0, front, 0, 0, 2)); a.Spots.Add(new(f, 20 * q, new Vector3(.42f, .22f, .07f) * fire * g / MathF.Sqrt(all.Length) * 1.5f, 0, front)); }
                float smoke = t - out_; if (smoke is > 0 and < 2.6f) for (int j = 0; j < 3; j++) { float age = smoke - j * .16f; if (age < 0) continue; a.Puffs.Add(new(tip + new Vector2(s * 3 * MathF.Sqrt(age) + 1.6f * MathF.Sin(age * 5 + i), -11 * age - 1) * q, (1.4f + 4.2f * MathF.Sqrt(age)) * q, 1 + age * 4, i + j * 2, .34f * Smooth(0, .1f, age) * MathF.Exp(-age * 1.5f), new Vector3(.10f), front)); }
            }
            if (heat > .01f) a.Spots.Add(new(a.Px(at + new Vector3(0, -10, CakeTall * size)), 95 * q, new Vector3(.20f, .10f, .03f) * heat, 0, front)); if (t > 7.6f) a.Feet.Add(new(stand.X, stand.Y - 4, 15, .2f, 40));
            float beam = In(t, 3.9f, 8.1f, .25f); if (beam > .02f) { Vector3 ice = new(.28f, 1.35f, 2.5f); for (int side = -1; side <= 1; side += 2) { var hand = Hand(r, side); var to = a.Px(at + new Vector3(side * 26 * size, -8, 14 * size)); a.Arcs.Add(new(hand, to, side + 5, .75f * beam, 1.1f, .5f, ice)); a.Arcs.Add(new(hand, a.Px(at + new Vector3(side * 13 * size, -8, 30 * size)), side + 9, .5f * beam, .7f, .5f, ice)); a.Spots.Add(new(hand, 13 * q, ice * .7f * beam, .4f, true)); a.Spots.Add(new(to, 11 * q, ice * .55f * beam, .3f, true)); } a.Spots.Add(new(a.Px(at + new Vector3(0, 0, 1)), 40 * q, ice * .22f * beam, 0, false, 0, 0, .35f)); if (Now(4)) { Sound("power_up", 0, .6f); Sound("holo", 0, .5f); } }
            if (Now(7.9f)) { Sound("tree_plant", Pan(a.Px(stand)), .7f); Sound("glass", Pan(a.Px(stand)), .5f); if (a.Drift > 1) Sound("snow_step", Pan(a.Px(stand)), .6f); } if (Now(4.4f)) Sound("whoosh", 0, .4f);
        }

        // ---- balloons
        for (int i = 0; i < Balloons; i++)
        {
            float t0 = BalloonAt(i), g = t - t0; if (g < 0) break; if (Now(t0)) Sound("balloon", (i % 5 - 2) * .2f, .35f); var (hx, hz, rad) = Hang[i]; int kind = i < 3 ? 0 : i < 6 ? 1 : 2; float grown = .22f + .78f * Smooth(0, .9f, g), wind = MathF.Sin(t * .9f + i * 1.7f), wind2 = MathF.Sin(t * 1.35f + i * 2.9f); float gone = Math.Max(0, t - BalloonsGo - .12f * (i % 5));
            Vector3 anchor = kind == 0 ? W(Hand(v, -s), 4) : kind == 1 ? W(L(c, c.Flag), 6) : default; var goal = kind == 2 ? new Vector3(hx * s, 34, hz) : anchor + new Vector3(hx * s, 8, hz); goal += new Vector3(4.5f * wind, 0, 3.2f * wind2) * (kind == 2 ? 1 : .6f); var start = W(rim, -4) + new Vector3(0, 0, -4); float way = Smooth(0, kind == 2 ? 2.6f : 2, g); var knot = Vector3.Lerp(start, goal, way); knot.X += 9 * MathF.Sin(g * 2.2f + i) * way * (1 - way) * 2; knot.Z += 26 * way * (1 - way) * 4 * (kind == 2 ? .4f : 1); knot.Z += 46 * gone * gone + 26 * gone; knot.X += gone * 14 * wind;
            float tilt = .07f * wind + (kind == 2 ? 0 : Math.Clamp((knot.X - anchor.X) * .010f, -.22f, .22f)) + (1 - way) * .12f * MathF.Sin(g * 5); a.Things.Add(new("balloon", Matrix4x4.CreateScale(rad * grown) * Matrix4x4.CreateRotationZ(i) * Matrix4x4.CreateRotationY(tilt) * Matrix4x4.CreateTranslation(knot), false, i % 6, Smooth(0, .08f, g), g < .3f));
            // the cord: to the one who holds it, or free below
            bool held = kind != 2 && g > 1.3f && gone <= 0; var end = held ? Vector3.Lerp(knot - new Vector3(0, 0, 40), anchor, Smooth(1.3f, 1.8f, g)) : knot + new Vector3(-4 * wind - 6 * MathF.Sin(tilt), 0, -44 * grown); var line = end - knot; float long_ = line.Length(); if (long_ < .5f) continue; var way_ = line / long_; float turn = MathF.Atan2(way_.X, way_.Z); if (g > .3f) a.Things.Add(new("cord", Matrix4x4.CreateScale(1.5f, 1.5f, long_) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(knot), false, 0, Smooth(.3f, .7f, g)));
        }

        // ---- the name in lights
        float sky = a.Y - 20 * q; Vector2 Peak(float x, float y) => new(w / 2f + x * w * .40f, a.Y - y * sky); float mid = Math.Clamp(a.X + a.Middle * q, w * .3f, w * .7f); void Words(string track, float wide, float high, float most, float at, float y, Vector3 c1, Vector3 c2)
        {
            float g = t - at; if (wide <= 0 || g < 0) return; float metre = Math.Min(high * sky, Math.Min(most * w, (wide > 9 && track == "name" ? 860 : 620) * q) / wide); var place = new Vector2(mid, a.Y - y * sky); a.Shots.Add(new(track, 'f', place, metre, g, false, c1, c2, 1, .10f, Math.Max(1.8f * scale, metre * .052f), 3.6f * (1 + .10f * MathF.Sin(g * 5))));
            float stay = Smooth(.4f, 1.2f, g) * (1 - Smooth(7, 9, g)); for (int i = -2; i <= 2; i++) a.Spots.Add(new(place + new Vector2(i * wide * metre * .21f, 0), wide * metre * .19f, c1 * .032f * stay, 0, false, 0, 0, Math.Min(1, 6 / wide))); float flash = MathF.Exp(-g * 4); if (g < 1.4f) { a.Spots.Add(new(place, metre * 2.4f, (c1 + White) * .16f * flash, .7f, false)); a.Sky += c1 * .28f * MathF.Exp(-g * 2.6f); a.SkyAt = new(0, -80, 260); } if (Now(at)) { Sound("burst_b", 0, .5f); Sound("star", 0, .6f); }
        }
        if (nameWide > 0) { Words("hail", hailWide, .070f, .56f, NameAt, .885f, White, Gold); Words("name", nameWide, .130f, nameWide > 9 ? .80f : .50f, NameAt + .8f, .735f, Pink, Gold); Words("age", ageWide, .080f, .40f, NameAt + 2, .600f, Cyan, White); Words("name", nameWide, .150f, nameWide > 9 ? .84f : .56f, 26.2f, .735f, Gold, Pink); }
        else { Words("hail", hailWide, .115f, .66f, NameAt, .780f, White, Pink); Words("age", ageWide, .090f, .40f, NameAt + 1.4f, .620f, Cyan, White); Words("hail", hailWide, .115f, .66f, 26.2f, .780f, Gold, Pink); }

        // ---- fountains on both sides of the cake, rockets after the wish
        for (int i = 0; i < 4; i++)
        {
            float at = i < 2 ? 12.4f : 26, g = t - at; if (g < -1.2f || g > 8.4f) continue; float x = i % 2 == 0 ? TreeX - 40 : TreeX + 41; var place = new Vector3(x * s, -4, 3 - 16 * (1 - Smooth(-1.2f, -.4f, g)) - 16 * Smooth(7.3f, 8.3f, g)); a.Things.Add(new(i % 2 == 0 ? "popper_red" : "popper_blue", Put(place, .62f), true)); if (g is < 0 or > 7.2f) continue; var mouth = a.Px(place + new Vector3(0, 0, 7)); if (Now(at)) Sound("sizzle", Pan(mouth), .45f); float burn = Smooth(0, .7f, g) * (1 - Smooth(5.2f, 6, g)) * (.85f + .15f * Hash(MathF.Floor(t * 30) + i));
            a.Shots.Add(new("fountain", 'f', mouth, 40 * q, g, true, i % 2 == 0 ? new(2.8f, 2.0f, .9f) : new(2.6f, 1.2f, 1.9f), i % 2 == 0 ? new(2.4f, .9f, .2f) : new(2.4f, .5f, 1.2f), 1, .12f, .60f * q, 2, Gold: .35f)); a.Spots.Add(new(mouth, 20 * q, new Vector3(1.6f, 1.05f, .45f) * burn, .6f, true)); a.Sky += Gold * .04f * burn;
        }
        float k0 = Math.Clamp(sky / 104, 5.5f, 12); int sh = 0; foreach (var x in PartyShells)
        {
            float g = t - x.At; sh++; if (g < 0 || g > 8) continue; var peak = Peak(x.X, x.Y); if (was < x.At) { from[sh] = rim; Sound("rocket", Pan(rim), .35f); } var o = from[sh]; float far = (o.Y - peak.Y) / 60, slant = (peak.X - o.X) / MathF.Max(1, o.Y - peak.Y); if (g < 2.6f) a.Shots.Add(new("ascent", 'f', o, far, g, false, new(2.6f, 1.6f, .6f), new(1.6f, .7f, .2f), 1, .07f, 1.4f * scale, 1.5f, Slant: slant)); if (g < .5f) a.Spots.Add(new(o, 30 * q, Gold * .6f * (1 - 2 * g), .5f, true));
            float b = g - Climb; if (b is < 0 or > 5) continue; if (Now(x.At + Climb)) Sound(sh % 2 == 0 ? "burst_a" : "burst_b", Pan(peak), .6f); float size = k0 * x.Size;
            if (x.Kind == "crackle") { a.Shots.Add(new("crackle", 'f', peak, size, b, false, x.A, x.B, 0, .34f, 2.0f * scale, 2.2f, Embers: 5)); a.Shots.Add(new("crack2", 'f', peak, size, b, false, White, Gold, 1, .05f, 1.7f * scale, 2.6f)); if (Now(x.At + Climb + 1)) Sound("crackle", Pan(peak), .5f); }
            else a.Shots.Add(new(x.Kind, 'f', peak, size, b, false, x.A, x.B, 1, x.Kind switch { "chrys" => 1.1f, "palm" => 1.3f, "heart" => .11f, "ring" => .20f, _ => .6f }, x.Kind == "palm" ? 3.2f * scale : 2 * scale, 3.1f, Embers: x.Kind switch { "chrys" => 12, "palm" => 30, "peony" => 4, _ => 0 }, Gold: x.Kind switch { "palm" => .9f, "chrys" => .8f, "peony" => .45f, _ => .15f }));
            a.Spots.Add(new(peak, k0 * 14 * x.Size, (x.A + White) * .30f * MathF.Exp(-b * 5.5f), .8f, false)); a.Sky += (x.A + x.B) * .30f * MathF.Exp(-b * 3.4f); a.SkyAt = new(x.X * 260, -60, 260); for (int i = 0; i < 3; i++) { float ang = i * 2.1f + sh; a.Puffs.Add(new(peak + new Vector2(MathF.Cos(ang), .8f * MathF.Sin(ang)) * k0 * (3 + 3.2f * MathF.Sqrt(b)), k0 * (5 + 4 * MathF.Sqrt(b)), 1 + b * 3.2f, ang, .16f * Smooth(0, .25f, b) * MathF.Exp(-b * .8f), x.A * MathF.Exp(-b * 4) + White * .05f, false)); }
        }
        a.Litter = .30f * Smooth(14, 17, t) + .5f * Smooth(27, 31, t);

        // ---- poppers
        for (int n = 0; n < PartyPops.Length; n++)
        {
            var (at, who, mesh) = PartyPops[n]; float g = t - at; if (g is < -1.9f or > 7) continue; var o = who == 0 ? r : v; var hand = Hand(o, o == v ? s : at < 20 ? -s : s); float tilt = (hand.X > a.X ? -1 : 1) * .30f * (o == r && at < 20 ? .4f : 1), kick = g < 0 ? 0 : MathF.Exp(-g * 9); var dir = new Vector2(MathF.Sin(tilt), -MathF.Cos(tilt)); var mouth = hand + dir * (15 - 5 * kick) * q; if (g < 2.2f) a.Things.Add(new(mesh, Put(W(hand + dir * (5 - 5 * kick) * q, -40), 1.35f * Smooth(-1.9f, -1.5f, g) * (1 - Smooth(1.8f, 2.2f, g)) + .001f, tilt), true)); if (g < 0) continue;
            if (Now(at)) { hung[n] = mouth; Sound("popper", Pan(mouth), 1); Sound("confetti", Pan(mouth), .7f); } var p = hung[n]; if (g < 6) a.Shots.Add(new("confetti", 'p', p, 92 * q, g, true, default, default, Size: 1.35f * q)); if (g < 1) a.Spots.Add(new(p, 40 * q, new Vector3(2.4f, 1.7f, .8f) * MathF.Exp(-g * 11), .9f, true)); if (g < 1.8f) a.Shots.Add(new("crackle", 'f', p, 5 * q, g * 1.3f, true, Gold, White, 1, .10f, 1.4f * scale, 1.8f)); if (g < 2) for (int i = 0; i < 3; i++) a.Puffs.Add(new(p + dir * (8 + 26 * MathF.Sqrt(g)) * (.6f + .3f * i) * q, (10 + 22 * MathF.Sqrt(g)) * q, 1 + g * 5, i * 2 + at, .30f * MathF.Exp(-g * 2.2f), Gold * .4f * MathF.Exp(-g * 8), true));
            if (n == 2) { var m = W(p, -34); float near = MathF.Pow(1 - Math.Clamp(g / 1.1f, 0, 1), 2); a.Ribbons.Add(new("ribC", false, g, new(m.X * (.10f + .90f * near), -6, (m.Z - 100) * near), 3 * s, true)); }
        }
        // ---- the tune, the breath
        if (Now(TuneAt)) Sound("birthday", 0, 1); if (Now(BlowAt)) Sound("blow", Pan(a.Px(stand)), .9f); if (Now(BlowAt + 1)) Sound("bells", 0, .5f); if (air > .02f) for (int side = -1; side <= 1; side += 2) { var mouth = side == s ? L(r, r.Head) : L(v, v.Head); var to = a.Px(stand + new Vector3(0, -10, CakeTall)); for (int i = 0; i < 5; i++) { float k = (t * 2.2f + i * .2f) % 1; a.Puffs.Add(new(Vector2.Lerp(mouth, to, .12f + .8f * k) + new Vector2(0, 3 * MathF.Sin(i * 2 + t * 6)) * q, (4 + 9 * k) * q, 1 + k * 4, i + side, .20f * air * (1 - k) * Smooth(0, .15f, k), new Vector3(.35f), true)); } }
        was = t;
    }
}

internal sealed partial class Brain
{
    private void PartyAct(float t, float w, float dt, bool live)
    {
        var p = Pose; int s = duoSide; bool near = s > 0; float Sin(float hz, float phase = 0) => MathF.Sin((t * hz + phase) * 6.2832f); float In(float a, float z, float soft = .25f) => Smooth(a, a + soft, t) * (1 - Smooth(z - soft, z, t)); float Hit(float a, float fade = 7) => t < a ? 0 : MathF.Exp(-(t - a) * fade); bool Now(float a) => live && t >= a && t - dt < a;
        void Arm(bool right, float up, float fore = 0) => p.Add(right ? "arm_R" : "arm_L", -fore * w, (right ? up : -up) * w, 0); void Head(float nod, float tilt = 0, float turn = 0) => p.Add("head", nod * w, tilt * w, turn * w); void Body(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0) => p.Add("body", nod * w, tilt * w, turn * w, x * w, 0, z * w); void Face(float b, float o, float h) { if (live) face = (b, o, h); } void Look(float x, float y = 2) { if (live) lookAt = new(x, y); }
        if (Crowd[2] is not { } c || Crowd[1] is not { } v || Crew?.Of(this) is not { } d) return; double now = Crew.Clock(); if (Show(now) is { } me) p.Light = Story.Light(d, me, c, t, (c.At.Y + c.Feet - me.At.Y) / c.Px - 100 * me.Px / c.Px); Vector2 Cake(float x, float z) => Story.Screen(d, c, new(Story.TreeX + x, 0, z)); void See(Vector2 to) { if (live) lookAt = Kind_(LookTo(ToRobot(to))); } void Point(bool right, Vector2 to, float k) { var (up, fore) = Aim(right, to); Arm(right, up * k, fore * k); }
        Vector3 gold = new(1.7f, 1.15f, .35f), amber = new(1.6f, 1.3f, .5f); var box = c.Where(now) + (c.RimA + c.RimB) / 2;
        // ---- the cake out of the box
        if (t < 3.6f) { See(t < 1.4f ? c.Where(now) + c.Head : box); Face(0, .5f, .7f); if (Now(1)) Sign(Sprite.Ask, 26, new(.4f, 1.3f, 1.8f)); if (Now(2)) { Sign(Sprite.Bang, 28, amber); Feel(Mood.Happy, 6); } float eager = In(1.9f, 3, .3f); Arm(true, (50 + 14 * Sin(3)) * eager, 60 * eager); Arm(false, (50 - 14 * Sin(3)) * eager, 60 * eager); }
        float hold = In(3.4f, 8.6f, .5f); if (hold > .02f) { Arm(true, 20 * hold, 52 * hold); Arm(false, 20 * hold, 52 * hold); float pull = In(4.2f, 5.8f); Body(4 * hold, 2.5f * Sin(1.9f) * pull, 0, 0, 1.2f * Sin(3.7f) * pull); Look(0, 18); Face(pull > .3f ? .5f : 0, 0, pull > .3f ? .2f : .9f); p.Tint = new(.4f, 1.5f, 2.2f, .5f * hold); } if (Now(8.1f)) { Hearts(2); Sparkles(new(0, -30, 60), 7, 70, gold); }
        // ---- the candles, the first popper
        if (t is > 8.7f and < 11.6f) { See(Cake(0, 60)); Face(0, .8f, .6f); Point(near, Cake(6, 70), In(8.9f, 10.6f)); if (Now(10.4f)) Sign(Sprite.Star, 26, gold); }
        foreach (var (at_, who, _) in Story.PartyPops) if (who == 0) { bool hand = at_ > 20 ? near : !near; float k = In(at_ - 1.8f, at_ + 1.9f, .35f), pull = Smooth(at_ - .5f, at_ - .1f, t) * (1 - Smooth(at_ + .1f, at_ + .4f, t)); Arm(hand, 120 * k + 12 * Hit(at_, 6), 16 * k); Arm(!hand, 52 * pull, 70 * pull); if (t < at_ && k > .3f) Face(.4f, 0, .5f); if (Now(at_)) { whip = new(s * 40, 26); Velocity += new Vector2(0, 90) * K; } }
        if (t is > 12.4f and < 13.6f) { Look(-s * 6, -17); Face(0, 1, .7f); Head(-8); }
        // ---- the tune: he sways and claps on the first beat of every bar
        if (t is > 13.6f and < 21.6f) { float bar = (t - Story.TuneAt) / .9f, k = In(13.6f, 21.6f, .4f), sway = MathF.Sin(bar * MathF.PI), clap = MathF.Pow(MathF.Abs(MathF.Cos(bar * MathF.PI)), 3); Body(0, 9 * sway * k, 6 * sway * k, 1.6f * sway * k, 1.4f * MathF.Abs(sway) * k); Head(-3 * k, -7 * sway * k); Arm(true, (58 - 22 * clap) * k, (62 + 10 * clap) * k); Arm(false, (58 - 22 * clap) * k, (62 + 10 * clap) * k); if (((int)(bar / 2) & 1) == 0) See(v.Where(now) + v.Head); else Look(0, 2); Face(0, .15f, 1); if (Now(15.4f) || Now(19)) Hearts(3); if (Now(17.2f)) Sign(Sprite.Notes, 26, new(1.5f, .6f, 1.4f)); if (Now(20.2f)) spin = 360; }
        // ---- the wish and the breath
        float wish = In(21.4f, 22.5f), blow = In(Story.BlowAt, Story.BlowAt + 1.3f, .15f); if (wish > .02f) { See(Cake(0, 64)); Arm(true, 34 * wish, 74 * wish); Arm(false, 34 * wish, 74 * wish); Face(0, 0, 1); Head(3 * wish); } if (blow > .02f) { See(Cake(0, 66)); Body(6 * blow, -s * 11 * blow, 0, -s * 3 * blow); Head(2 * blow, -s * 5 * blow); Arm(true, 26 * blow, -14 * blow); Arm(false, 26 * blow, -14 * blow); Face(0, .1f, .2f); }
        if (Now(23.8f)) { Feel(Mood.Happy, 8); Hearts(4); } float joy = In(23.7f, 25, .2f) + In(27, 30, .3f); if (joy > .02f) { Arm(true, (124 + 16 * Sin(2.2f)) * joy); Arm(false, (124 - 16 * Sin(2.2f)) * joy); Look(-s * 8, -15); Face(0, .5f, 1); } if (Now(27.4f)) spin = -360;
        float bye = In(30, 34.6f, .4f); if (bye > .02f) { Arm(!near, (128 + 20 * Sin(1.7f)) * bye); Arm(near, 30 * bye, 20 * bye); Look(0, 2); Head(0, 6 * Sin(.4f) * bye); Face(0, 0, 1); if (Now(31)) Hearts(3); }
    }
}

internal sealed partial class NavBrain
{
    private void Party(Duet d, int s, int near, int far, Seen r, Seen c, Vector3 him)
    {
        // s: he stands on this side of the rover; the cake is between them
        Pose.Light = Story.Light(d, Show(0), c, at); var robot = See(r, r.Head); Vector3 Cake(float x, float z, float y = -26) => OnMe(Story.Screen(d, c, new(Story.TreeX + x, 0, z)), y); Vector3 Sky(float x = 0) => new(b.X + x, -90, 210); string name = d.Guest.Name.ToUpperInvariant(); b.Smile = .7f; b.Face = -s * 20;
        if (at < 3.6f) { b.LookAt = him; if (At(.7f)) Say("ЧТО ТАМ?", 1.2f); if (at > 1.9f) { b.Big = 1.25f; b.Smile = 1; } if (At(2.4f)) { Say("ТОРТ!", 1.4f); b.Hop(180); } if (at > 2.2f) Hands(.8f); }
        else if (at < 8.6f) { b.LookAt = Cake(0, Math.Clamp(60 + (robot.Z - 90) * .6f, 40, 150)); b.Big = 1.2f; b.Smile = 1; for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 9, 26, 52 + 2 * MathF.Sin(at * 9 + i * 2)); b.Fist(i, .1f); } if (At(5)) Say("ОСТОРОЖНО...", 1.5f); if (at is > 6.8f and < 7.9f) { b.Hand[near] = Up(near, .8f) + new Vector3(0, -12, 5 * MathF.Sin(at * 10)); b.Fist(near, 0); } if (At(7)) Say("НИЖЕ!", .9f); if (At(7.95f)) b.Bump(-1.6f); }
        else if (at < 11.8f) { b.LookAt = at < 10.4f ? Cake(0, 60) : robot + new Vector3(0, 0, 10); b.Big = 1.2f; b.Smile = 1; if (At(9.2f)) Say("СВЕЧИ!", 1.3f); b.Hand[near] = Fore(near, 12, 25, 50); b.Fist(near, 0); }
        // ---- he holds three balloons in the far hand
        if (at is > 10.6f and < Story.BalloonsGo) { b.Hand[far] = Up(far, .62f) + new Vector3(0, -8, 2 * MathF.Sin(at * 1.8f)); b.HandHard[far] = 14; b.Fist(far, .95f); }
        if (at is > 12.5f and < 14) { b.LookAt = Sky(-s * 60); b.Big = 1.25f; b.Smile = 1; if (At(12.7f)) Say(name.Length is > 0 and <= 10 ? name + "!" : "С ДНЁМ РОЖДЕНИЯ!", 1.8f); }
        // ---- the tune
        if (at is >= 14 and < 21.4f) { float bar = (at - Story.TuneAt) / .9f, sway = MathF.Sin(bar * MathF.PI); b.Roll = 5 * sway; b.Face = -s * 12 + 10 * sway; b.Smile = 1; b.LookAt = ((int)(bar / 2) & 1) == 0 ? You : robot; b.Hand[near] = Up(near, .55f + .2f * sway) + new Vector3(0, -10, 0); b.Fist(near, 0); if (Each(1.8f, 14.5f, 20.6f)) b.Hop(120, .04f); if (At(14.2f)) Say("С ДНЁМ", 1.3f); if (At(15.9f)) Say("РОЖДЕНИЯ!", 1.5f); if (At(18.2f)) Say("ЛЯ-ЛЯ-ЛЯ", 1.6f); }
        // ---- the wish and the breath
        if (at is >= 21.4f and < 24) { b.LookAt = Cake(0, 62); if (At(21.2f)) Say("ЖЕЛАНИЕ!", 1.1f); if (at < Story.BlowAt) { b.Lid = .05f; b.Smile = .8f; b.Hand[near] = Fore(near, 6, 24, 46); } else { float k = Smooth(Story.BlowAt, Story.BlowAt + .2f, at) * (1 - Smooth(Story.BlowAt + 1, Story.BlowAt + 1.4f, at)); b.Rooted = true; b.Pitch = 13 * k; b.Roll = -s * 7 * k; b.Sink = 2.5f * k; b.Lid = 1 - .55f * k; b.Smile = .1f; b.Big = 1 - .12f * k; b.Hand[near] = Fore(near, 16, 18, 30); } }
        foreach (var (t0, who, _) in Story.PartyPops) if (who == 1) { float k = In(t0 - 1.8f, t0 + 1.9f, .35f); if (k < .05f) continue; b.Hand[near] = Vector3.Lerp(Fore(near, 14, 22, 34), Up(near, 1) + new Vector3(0, -8, 4 + 6 * Hit(t0, 6)), k); b.HandHard[near] = 24; b.Fist(near, .85f); if (at < t0) b.LookAt = b.Common(Up(near, 1)); if (At(t0)) { b.Bump(-2.2f); b.Whip(s * 160, 120); } }
        if (at is >= 24 and < 30) { b.LookAt = Sky(-s * 40 + 60 * MathF.Sin(at * .9f)); b.Big = 1.2f; b.Smile = 1; if (At(23.9f)) { Say("УРА!!!", 1.6f); b.Hop(220); } if (At(27.3f)) Say("САЛЮТ!", 1.4f); if (at > 27) { b.Hand[near] = Up(near, 1); Wave(near); } if (Each(.9f, 27.4f, 29.6f)) b.Hop(170, .05f); foreach (var x in Story.PartyShells) if (At(x.At + Story.Climb)) b.Bump(-.5f); }
        else if (at >= 30) { b.Face = 0; b.Smile = 1; if (at < 31.6f) { b.Hand[far] = Up(far, 1); b.Fist(far, 0); b.LookAt = b.Common(Up(far, 1)) + new Vector3(0, -30, 90 * Math.Max(0, at - Story.BalloonsGo)); } else { b.LookAt = You; b.Hand[near] = Up(near, 1); Wave(near); b.Hand[far] = Fore(far, 14, 24, 40); } if (At(30.5f)) Say("ЛЕТИТЕ!", 1.3f); if (At(32.2f)) Say("СЧАСТЬЯ!", 1.8f); }
    }
}

internal sealed partial class RoverBrain
{
    private void Party(Duet d, int s, Seen r, Seen v)
    {
        Pose.Light = Story.Light(d, Show(0), Show(0), at); Vector3 Cake(float z) => From(Story.Screen(d, Show(0), new(Story.TreeX, 0, z)), -30); var robot = See(r, r.Head); var nav = See(v, v.Head); b.TurnPace = 170; b.Face = at < 2 ? s * 24 : at < 8.4f ? s * 60 : at < 13 ? s * 30 : -s * 18; b.BayLight = at < 13.4f || at > 22.5f && at < 29.6f ? 1.5f : 1; b.LidSpeed = 9; b.Smile = .4f;
        b.Lid = at is > 1.9f and < 8.3f or > 9.5f and < 13.4f or > 22.5f and < 29.6f ? 1 : 0;
        if (at < 8.4f) { b.LookAt = at < 1.8f ? You : at < 6 ? robot : Cake(70); if (At(.3f)) Say("ДОСТАВКА", 1.4f); if (At(4.2f)) { b.Bump(1.2f); b.Whip(-s * 60, 60); } if (at is > 4.2f and < 5.6f) b.Heave = 1.2f * MathF.Sin(at * 13) * In(4.2f, 5.6f); if (At(6.2f)) Say("НЕ РОНЯТЬ", 1.4f); }
        else if (at < 13.4f) { b.LookAt = at < 9.8f ? Cake(60) : at < 11.6f ? nav : new Vector3(b.X, -120, 200); for (int i = 0; i < 14; i++) if (At(Story.BalloonAt(i))) { b.Bump(-.8f); b.Whip(-s * 18, 40); } if (At(10)) Say("ШАРИКИ", 1.3f); if (at > 11.6f) b.Smile = .8f; }
        // ---- the tune comes out of it
        else if (at < 21.4f) { float beat = (at - Story.TuneAt) / .30f, k = In(13.6f, 21.4f, .4f), bar = beat / 3, pulse = MathF.Exp(-3 * (bar - MathF.Floor(bar))); b.LookAt = You; b.Smile = .9f; b.Heave = 1.5f * pulse * k; b.Roll = 2.4f * MathF.Sin(bar * MathF.PI) * k; b.StripMode = Strip.Waves; b.StripPhase = at * 2; b.StripTint = RoverBody.Warm; b.StripLight = .8f + .6f * pulse; b.Open = .8f + .3f * pulse; b.FlagLight = pulse; if (at is > 19.6f and < 21) { b.Shape = Mouth.Star; b.MouthTint = RoverBody.Warm; } }
        else if (at < 24) { b.LookAt = Cake(60); b.Smile = at < Story.BlowAt ? .6f : 0; if (at is > Story.BlowAt and < Story.BlowAt + 1.2f) { b.Open = 1.1f; b.Rev = 2.4f; b.Pitch = 2 * In(Story.BlowAt, Story.BlowAt + 1.2f); } if (At(21.5f)) Say("ТИШЕ", .8f); }
        else if (at < 30) { b.LookAt = new Vector3(b.X + 50 * MathF.Sin(at * .8f), -120, 200); b.Nod = -10; b.Smile = .9f; foreach (var x in Story.PartyShells) if (At(x.At)) { b.Bump(1.1f); b.Tilt(0, R(-12, 12)); } if (At(24)) Say("СБУДЕТСЯ", 1.6f); if (At(28.6f)) Say("ПО ПЛАНУ", 1.3f); }
        else { b.Face = s * 14; b.LookAt = You; b.Smile = .9f; b.TurnPace = 90; if (At(30.6f)) Say("ТОРТ ВАМ", 1.6f); if (at > 33) b.Shape = Mouth.Star; }
    }
}

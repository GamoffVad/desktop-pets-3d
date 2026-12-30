using System.Numerics;
namespace Dvadtsatka;

// The acting in the New Year story and in the snowball fight (its first third). The things, the snow and the fire are in Story.cs; both read the same clock.

/// <summary>Plan from snapshots under the company lock. Each pet applies its size on its own thread.</summary>
internal sealed class WinterLayout((float L, float T, float R, float B) area, float[] sizes)
{
    internal static WinterLayout Fit(Seen?[] cast)
    {
        var rover = cast[2]!;
        var a = rover.Area;
        // Usual proportions, with two extra units for rounding the window sizes in Stage_.
        const float robot = .58f, nav = .97f;
        float q = Math.Min(rover.Px, Math.Min((a.B - a.T) / (250 + 74 * robot + 2),
            (a.R - a.L) / (Story.HomeX + Story.NavX + 80 * robot + 49 * nav + 2)));
        float[] sizes = [MathF.Round(q * robot * Renderer.Span), MathF.Round(q * nav * NavRenderer.Span), MathF.Floor(q * RoverRenderer.Span)];
        float[] spans = [Renderer.Span, NavRenderer.Span, RoverRenderer.Span];
        for (int i = 0; i < cast.Length; i++)
        {
            var s = cast[i]!;
            float px = sizes[i] / spans[i], margin = 54 * px;
            cast[i] = s with { Area = a, Px = px, At = new(Math.Clamp(s.At.X, a.L, a.R), a.B - s.Feet), Floor = (a.L + margin, a.R - margin) };
        }
        return new(a, sizes);
    }

    internal void Apply(Mind m)
    {
        float size = sizes[Company.Role(m)];
        if (m.SceneSize == size && m.Area == area) return;
        m.SceneSize = size;
        m.Area = area;
        m.Position = m.Clamp(m.Position);
        if (m is NavBrain nav) nav.OnDesktop();
        if (m is RoverBrain rover) rover.OnDesktop();
    }
}

internal sealed partial class NavBrain
{
    internal void OnDesktop()
    {
        leapAt = -1;
        raise = raised = 0;
        onWindow = false;
        standing = true;
        Position.Y = Ground;
        Velocity = default;
    }
}

internal sealed partial class RoverBrain
{
    internal void OnDesktop()
    {
        onWindow = false;
        standing = true;
        Position.Y = Ground;
        Velocity = default;
    }
}

internal sealed partial class Brain
{
    /// <summary>An arm that points at a place on the screen.</summary>
    private (float Up, float Fore) Aim(bool right, Vector2 to) { var p = ToRobot(to); float side = right ? -1 : 1, out_ = (p.X - side * 34) * side, z = p.Z - 58; float up = MathF.Atan2(MathF.Max(out_, 2), -z) * 57.3f; return (Math.Clamp(up, 8, 165), out_ < 6 ? Math.Clamp(40 - out_ * .7f, 40, 80) : 14); }
    private void FeastAct(float t, float w, float dt, bool live)
    {
        var p = Pose; int s = duoSide; bool near = s > 0; float Sin(float hz, float phase = 0) => MathF.Sin((t * hz + phase) * 6.2832f); float In(float a, float z, float soft = .25f) => Smooth(a, a + soft, t) * (1 - Smooth(z - soft, z, t)); float Hit(float a, float fade = 7) => t < a ? 0 : MathF.Exp(-(t - a) * fade); bool Now(float a) => live && t >= a && t - dt < a;
        void Arm(bool right, float up, float fore = 0) => p.Add(right ? "arm_R" : "arm_L", -fore * w, (right ? up : -up) * w, 0); void Head(float nod, float tilt = 0, float turn = 0) => p.Add("head", nod * w, tilt * w, turn * w); void Body(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0) => p.Add("body", nod * w, tilt * w, turn * w, x * w, 0, z * w); void Face(float b, float o, float h) { if (live) face = (b, o, h); } void Look(float x, float y = 2) { if (live) lookAt = new(x, y); }
        void Laugh(float k) { if (k < .01f) return; float j = MathF.Sin(t * 30); Body(0, 4 * j * k, 0, 0, 2 * MathF.Abs(j) * k); Head(-7 * k, -6 * j * k); Arm(true, (28 + 10 * j) * k, 30 * k); Arm(false, (28 - 10 * j) * k, 30 * k); if (k > .3f) Face(0, 0, 1); } void Point(bool right, Vector2 to, float k) { var (up, fore) = Aim(right, to); Arm(right, up * k, fore * k); }
        Vector3 gold = new(1.7f, 1.15f, .35f), blue = new(.4f, 1.3f, 1.8f), amber = new(1.6f, 1.3f, .5f); if (Crowd[2] is not { } c || Crowd[1] is not { } v || Crew?.Of(this) is not { } d) return; double now = Crew.Clock(); if (Show(now) is { } me) p.Light = Story.Light(d, me, c, t, (c.At.Y + c.Feet - me.At.Y) / c.Px - 100 * me.Px / c.Px); Vector2 Tree(float x, float z) => Story.Screen(d, c, new(Story.TreeX + x, 0, z)); void See(Vector2 to) { if (live) lookAt = Kind_(LookTo(ToRobot(to))); }
        // ---- it snows
        float wow = In(1.1f, 5.4f, .4f); if (wow > .02f) { Look(14 * Sin(.13f), -17); Face(0, .95f, 0); Head(-9 * wow, 5 * Sin(.2f) * wow); Arm(near, (74 + 5 * Sin(.5f)) * wow, 44 * wow); } if (Now(1.3f)) { Sign(Sprite.Bang, 30, amber); Feel(Mood.Surprised, 3); } if (Now(3.4f)) Sign(Sprite.Ask, 28, blue);
        float palms = In(5.2f, 10.8f, .5f); if (palms > .02f) { Arm(true, 40 * palms, 66 * palms); Arm(false, 40 * palms, 66 * palms); Look(t < 8 ? 0 : 16 * Sin(.35f), t < 8 ? 17 : -10); Face(0, .5f, .8f); Head(4 * palms, 6 * Sin(.3f) * palms); }
        if (t is > 10.9f and < 13.2f) { float k = In(10.9f, 13.2f); Look(0, -14); Face(.2f, 0, .5f); Head(-6 * k); if (Now(11.75f)) { spin = 360; whip = new(60, 24); } if (t > 12.4f) Face(0, 0, 1); }
        // ---- snowballs
        for (int i = 0; i < Story.Throws.Length; i++)
        {
            var (at_, len, from, to, hit) = Story.Throws[i]; if (from == 0) { var goal = to == 1 ? v.Where(now) + v.Head : c.Where(now) + c.Head; float make = In(at_ - 1.15f, at_ - .28f), wind = Smooth(at_ - .5f, at_ - .1f, t) * (1 - Smooth(at_ - .06f, at_ + .03f, t)), go = Smooth(at_ - .04f, at_ + .06f, t) * (1 - Smooth(at_ + .2f, at_ + .6f, t)); Arm(near, 34 * make + 140 * wind + 84 * go, 66 * make - 34 * wind + 48 * go); Arm(!near, 34 * make, 66 * make); Body(6 * go - 7 * wind, s * (9 * wind - 11 * go)); if (make > .3f) { Look(0, 16); Face(.15f, 0, .9f); } if (wind + go > .2f) { See(goal); Face(.45f, 0, .6f); } if (t > at_ + .1f && t < at_ + len + .2f) See(goal); }
            if (to == 0) { float hurt = Hit(at_ + len, 4); if (t > at_ - .4f && t < at_ + len) { See((from == 1 ? v.Where(now) + v.Head : c.Where(now) + c.Head) - new Vector2(0, 30 * Px)); Face(0, .9f, 0); } if (hit && t > at_ + len) { Body(-9 * hurt, s * 15 * hurt); Head(-12 * hurt, s * 13 * hurt); if (t < at_ + len + .7f) Face(1, 0, 0); if (Now(at_ + len)) { whip = new(s * 70, 28); Feel(Mood.Surprised, 1); } } }
        }
        if (Now(16.9f)) Sign(Sprite.Bang, 30, amber); Laugh(In(19, 20.2f)); if (t is > 20.9f and < 22.3f) { Face(0, .3f, 1); Arm(true, 90 * In(20.9f, 22.3f)); Arm(false, 90 * In(20.9f, 22.3f)); } if (t is > 23.2f and < 24.3f) { Face(0, 1, 0); Arm(true, 44, 60); Arm(false, 44, 60); if (Now(23.4f)) Sign(Sprite.Dots, 24, blue); } Laugh(In(25.1f, 26.8f)); Laugh(In(28.8f, 30.4f)); if (Now(29.2f)) Hearts(2); if (t < 30.6f || w < .001f) return;
        // ---- the tree out of the box
        var top = c.Where(now) + (c.RimA + c.RimB) / 2; float grab = In(32.4f, 38.4f, .5f); if (t is > 30.9f and < 33.2f) { See(top); Face(0, .8f, .3f); } if (grab > .02f) { float pull = In(33.3f, 35.7f, .3f); Arm(true, 12 * grab, 62 * grab); Arm(false, 12 * grab, 62 * grab); Body(4 * grab, 3 * Sin(2.2f) * pull, 0, 0, 1.5f * Sin(4.1f) * pull); Face(pull > .3f ? .75f : 0, 0, pull > .3f ? 0 : .8f); if (live) thrustWant = 1; Look(0, 17); } if (Now(35.8f)) { Feel(Mood.Happy, 5); Sparkles(new(0, -30, 60), 7, 70, gold); }
        if (t is > 38.4f and < 40.6f) { Look(0, 18); Face(0, .9f, .4f); Arm(true, 80 * In(38.5f, 40.6f)); Arm(false, 80 * In(38.5f, 40.6f)); if (Now(39.4f)) Sign(Sprite.Star, 26, gold); }
        // ---- the garland comes down from his hands, then the toys and the star
        float wrap = In(41.4f, 47, .4f); if (wrap > .02f) { Arm(true, (26 + 16 * Sin(.55f)) * wrap, 54 * wrap); Arm(false, (26 - 16 * Sin(.55f)) * wrap, 54 * wrap); Look(12 * Sin(.55f), 18); Face(0, .2f, .9f); Head(6 * wrap, 5 * Sin(.55f) * wrap); }
        if (t is > 47 and < 57) { float hold = 0; Vector2 aim = Tree(20, 80); for (int n = 1; n < 12; n += 2) { float t0 = Story.ToyAt(n); float k = Smooth(t0 + .15f, t0 + .6f, t) * (1 - Smooth(t0 + 1.35f, t0 + 1.6f, t)); if (k > hold) { hold = k; aim = t < t0 + Story.ToyFly ? top - new Vector2(0, 60 * c.Px) : Tree(18, 60 + n * 4); } } bool r = near; float star = In(Story.StarAt + .1f, Story.StarHang + .7f, .3f); if (star > hold) { hold = star; aim = t < 55.2f ? top - new Vector2(0, 60 * c.Px) : Tree(0, 124); } Point(r, aim, hold); Arm(!r, 18, 24); See(aim); Face(0, .2f, .9f); Body(0, -s * 7 * hold); if (Now(StarDone)) { Hearts(3); Sparkles(new(-s * 40, -30, 60), 8, 70, gold); } }
        // ---- his charge
        float give = In(60.3f, 66, .4f); if (t is > 57 and < 60.4f) { See(v.Where(now) + v.Head); if (t > 58) { See(Tree(0, 50)); Face(0, .9f, 0); } if (Now(59.6f)) Sign(Sprite.Bang, 28, blue); } if (give > .02f) { float j = Sin(11) * .5f + Sin(17) * .5f; Point(near, Tree(16, 88), give); Point(!near, Tree(30, 84), give * .92f); Arm(!near, 0, 34 * give); Head(2, -s * 6 * give); Body(3, -s * 6 * give, 0, .5f * j * give); See(Tree(0, 70)); Face(.5f, 0, .5f); p.Glow *= 1 - .4f * give * (.7f + .3f * Hash01(t)); p.Tint = new(.4f, 1.5f, 2.2f, .8f * give); if (live) thrustWant = .35f; }
        if (Now(Story.Burning)) { Feel(Mood.Happy, 6); Hearts(4); } float joy = In(66, 69, .3f); if (joy > .02f) { Arm(true, (128 + 14 * Sin(2.2f)) * joy); Arm(false, (128 - 14 * Sin(2.2f)) * joy); See(Tree(0, 100)); Face(0, .2f, 1); }
        // ---- fire in the sky
        if (t is > 69 and < 90.4f)
        {
            float beat = Sin(.9f); See(Position + new Vector2(-s * (60 + 90 * beat) * Px, -300 * Px)); Head(-8, 4 * beat); Face(0, .55f, .9f); foreach (var x in Story.Shells) { float g = t - x.At - Story.Climb; if (g is > 0 and < .5f) Face(0, 1, .6f); } float clap = In(74.4f, 78.2f) + In(83.6f, 86.2f); float j = Sin(3.2f); Arm(true, (52 + 16 * j) * clap, 66 * clap); Arm(false, (52 + 16 * j) * clap, 66 * clap);
            foreach (var (at_, who, _) in Story.Pops) if (who == 0) { bool hand = at_ > 87 ? !near : near; float k = In(at_ - 2.1f, at_ + 2.2f, .4f), pull = Smooth(at_ - .5f, at_ - .1f, t) * (1 - Smooth(at_ + .1f, at_ + .4f, t)); Arm(hand, 118 * k + 12 * Hit(at_, 6), 16 * k); Arm(!hand, 52 * pull, 70 * pull); if (t < at_ && k > .3f) Face(.55f, 0, .4f); if (Now(at_)) { whip = new(s * 40, 26); Velocity += new Vector2(0, 90) * K; } }
        }
        if (Now(90.6f)) { spin = 360; Feel(Mood.Happy, 6); Hearts(3); } float bye = In(91.6f, 97.8f, .4f); if (bye > .02f) { Arm(near, 34 * bye, 20 * bye); Arm(!near, (128 + 20 * Sin(1.7f)) * bye); Look(0, 2); Head(0, 6 * Sin(.4f) * bye); Face(0, 0, 1); }
    }
    private const float StarDone = Story.StarHang + .45f; private static float Hash01(float t) { float s = MathF.Sin(MathF.Floor(t * 17) * 127.1f) * 43758.5453f; return s - MathF.Floor(s); }
}

internal sealed partial class NavBrain
{
    private Vector3 OnMe(Vector2 screen, float y = -30) => new((screen.X - Position.X) / Px, y, Middle - (screen.Y - Position.Y) / Px);
    private void Feast(Duet d, int s, int near, int far, float place, Seen r, Seen c, Vector3 him, float dt)
    {
        // s: he stands on this side of the rover; the tree is between them
        Pose.Light = Story.Light(d, Show(0), c, at);
        double now = Crew!.Clock(); var robot = See(r, r.Head); Vector3 Tree(float x, float z, float y = -26) => OnMe(Story.Screen(d, c, new(Story.TreeX + x, 0, z)), y); Vector3 Sky(float x = 0) => new(b.X + x, -90, 210); int tick = 0; bool full = d.Kind == Duo.Feast; b.Smile = .5f;
        // ---- it snows
        if (at < 6) { b.LookAt = at < 1.2f ? robot : Sky(40 * MathF.Sin(at * .9f)); b.Big = at > 1.4f ? 1.25f : 1; b.Face = -s * 14; if (At(2)) { Say("СНЕГ!", 1.7f); b.Hop(170); } b.Hand[far] = Fore(far, 20, 24, 52); b.Fist(far, 0); b.Wrist[far] = new(-60, 0, 0); } if (at is > 6 and < 10.2f) { b.LookAt = See(r, r.HandL, -80); b.Smile = 1; for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 13, 25, 46 + 2 * MathF.Sin(at * 3 + i)); b.Fist(i, 0); } if (At(7.4f)) Say("ТАЕТ!", 1.3f); } 
        if (at is > 10.2f and < 11.4f) { float k = In(10.2f, 11.4f); b.Rooted = true; b.Roll = 9 * k * MathF.Sin(at * 34); b.Lid = .25f; Hands(.4f * k); } if (At(12.2f)) Say("СУГРОБ!", 1.3f); if (at is > 12 and < 14.3f) { b.LookAt = new Vector3(b.X - s * 30, -90, 4); b.Face = -s * 20; Joy(); } if (at is > 13.7f and < 14.5f) { b.Smile = 1; b.Wink = .9f; b.LookAt = You; }
        // ---- snowballs
        for (int i = 0; i < Story.Throws.Length; i++)
        {
            var (t0, len, from, to, hit) = Story.Throws[i];
            if (from == 1) { float make = In(t0 - 1.35f, t0 - .3f, .2f), go = at > t0 - .42f && at < t0 + 1 ? 1 : 0; var goal = to == 0 ? robot : him; if (make > .05f) { bool low = at < t0 - .75f; for (int h = 0; h < 2; h++) { b.Hand[h] = Vector3.Lerp(Fore(h, 14, 20, 30), low ? Fore(h, 7, 25, 17) : Fore(h, 5, 25, 42 + 2 * MathF.Sin(at * 22 + h * 3)), make); b.Fist(h, .45f); } b.Sink = low ? 6 * make : 1.5f * make; b.Pitch = low ? 9 * make : 0; b.LookAt = b.Common(new(-1.7f, -40, 34)); } if (at > t0 - .75f && at < t0 + .9f) b.Face = -s * 50; if (go > 0) { Human(far == 1 ? "swing" : "swingm", t0 - .42f); b.Rooted = true; b.Fist(far, at < t0 ? .5f : 0); b.LidTilt = at < t0 ? 5 : 0; b.LookAt = goal; } if (At(t0)) { b.Bump(-1.2f); b.Whip(-s * 90, 60); } }
            if (to == 1) { if (at > t0 && at < t0 + len) { b.LookAt = from == 0 ? robot : him + new Vector3(0, 0, 60); b.Big = 1.3f; b.Smile = 0; for (int h = 0; h < 2; h++) { b.Hand[h] = Up(h, .8f); b.HandHard[h] = 24; } } float k = Hit(t0 + len, 3.4f); if (k > .02f) { b.Rooted = true; Human("hithead", t0 + len, 1, 1, .6f); b.Roll = s * 12 * k; b.Pitch = -6 * k; b.Lid = 1 - k; for (int h = 0; h < 2; h++) b.Swing(h, 60 * k); } if (At(t0 + len)) { b.Bump(-2.6f); b.Whip(s * 220, 90); } }
        }
        if (At(16.5f)) Say("ПОПАЛ!", 1.2f); if (at is > 16.4f and < 17.8f) { Joy(); Hands(.9f); Fists(.8f); } if (At(19.1f)) Say("АХ ТАК?!", 1.1f); if (at is > 21.3f and < 22.6f) { b.Lid = .6f; b.Smile = 0; b.LookAt = robot; } if (At(21.7f)) Say("МИМО...", 1.2f); if (at is > 23.2f and < 23.9f) Laugh(); if (At(25.2f)) Say("БОЙ!", 1); if (at is > 25 and < 26.9f) { Laugh(.8f); b.LookAt = him; }
        if (At(28.8f)) Say("НИЧЬЯ!", 1.6f); if (at is > 28.8f and < 30.8f) { Joy(); b.LookAt = him; b.Hand[near] = Up(near, 1); Wave(near); } if (at < 30.8f || !full) return;
        // ---- the tree
        if (at < 38.5f) { b.Face = -s * 24; b.LookAt = at < 33.2f ? him : Tree(0, Math.Clamp(60 + (robot.Z - 90) * .6f, 40, 150)); b.Big = at > 33.4f ? 1.2f : 1; if (At(34)) Say("ОГО!", 1.3f); if (at is > 34 and < 37.2f) { for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 9, 26, 56 + 2 * MathF.Sin(at * 9 + i * 2)); b.Fist(i, .1f); } b.Smile = 1; } if (at is > 36.9f and < 38.6f) { b.Hand[near] = Up(near, .8f) + new Vector3(0, -12, 5 * MathF.Sin(at * 10)); b.Fist(near, 0); } if (At(36.7f)) Say("СЮДА! НИЖЕ!", 1.4f); if (At(38)) b.Bump(-2.4f); }
        else if (at < 42) { b.Face = -s * 22; b.LookAt = Tree(0, 80); b.Big = 1.25f; b.Smile = 1; if (At(38.7f)) { b.Hop(150); b.Whip(s * 160, 40); } if (at < 39.6f) for (int i = 0; i < 2; i++) b.Hand[i] = Up(i, .7f); if (At(40)) Say("КРАСАВИЦА!", 1.7f); if (at > 40) { float j = MathF.Abs(MathF.Sin(at * 11)); for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 5 + 8 * j, 28, 52); b.HandHard[i] = 30; b.Fist(i, 0); } } }
        else if (at < 47.2f) { b.Face = -s * 24; float z = 112 - 92 * Story.Hung(at); var goal = Tree(-24, z); b.LookAt = Tree(0, z); b.Smile = 1; b.Reach(near, goal with { Z = Math.Clamp(goal.Z, 26, 78) }, 12); b.Fist(near, .5f); b.Hand[far] = Fore(far, 14, 25, 40 + 4 * MathF.Sin(at * 4)); b.Fist(far, .4f); if (At(43)) Say("ЕЩЁ КРУГ!", 1.4f); }
        // ---- toys
        else if (at < 57)
        {
            b.Face = -s * 24; b.Smile = 1; b.LookAt = him + new Vector3(0, 0, 40); for (int n = 0; n < 12; n += 2) { float t0 = Story.ToyAt(n), k = Smooth(t0 + .1f, t0 + .55f, at) * (1 - Smooth(t0 + 1.5f, t0 + 1.75f, at)); if (k < .05f) continue; bool hang = at > t0 + Story.ToyFly + Story.ToyHold * .6f; var up = Up(near, .95f) + new Vector3(0, -10, 2); b.Hand[near] = up; b.HandHard[near] = 22; b.Fist(near, hang ? .3f : 0); if (hang) { var goal = Tree(-30, 20 + n * 3); b.Reach(near, goal, 16); b.LookAt = goal; b.Pitch = 4; } else b.LookAt = b.Common(up) + new Vector3(-s * 30, 0, 60 * (1 - Smooth(t0, t0 + Story.ToyFly, at))); if (At(t0 + Story.ToyFly)) b.Bump(-1); }
            b.Hand[far] = Fore(far, 13, 24, 44); if (At(49)) Say("ЛОВЛЮ!", 1.1f); if (At(52.2f)) Say("БЛЕСТИТ!", 1.2f); if (at > 54.4f) { b.LookAt = Tree(0, 122); if (At(54.8f)) Say("И ЗВЕЗДА!", 1.5f); if (at > 56.2f) { Joy(); Hands(.9f); } }
        }
        // ---- there is no socket anywhere: they are the current
        else if (at < 66)
        {
            b.LookAt = Tree(0, 60); b.Face = -s * 22; if (at < 58.1f) Human("talk", 57); else Human("spell", 58.1f, .8f, 1); if (At(57.2f)) Say("НУЖЕН ТОК!", 1.5f); if (at < 58.1f) { b.Smile = .1f; b.Hand[far] = Fore(far, 7, 22, 72); b.Point(far); } else { float k = Smooth(58.1f, 58.5f, at), j = MathF.Sin(at * 61) * .5f; for (int i = 0; i < 2; i++) { b.Hand[i] = Vector3.Lerp(Fore(i, 14, 24, 40), Fore(i, 10, 33, i == near ? 50 : 42), k) + new Vector3(-s * (i == near ? 10 : 6), 0, j) * k; b.HandHard[i] = 24; b.Fist(i, 0); b.Wrist[i] = new(-62, 0, 0); } b.Lid = .62f; b.LidTilt = 5; b.Smile = .3f; b.Tint = NavBody.Amber; b.Light = .62f + .3f * MathF.Abs(MathF.Sin(at * 23)); b.Lamp = .5f + 1.2f * MathF.Abs(MathF.Sin(at * 17)); b.Rooted = true; b.Pitch = 4 * k; b.Sink = 1.5f; b.Roll = .8f * j; } if (At(59.2f)) Say("БЕРИ МОЙ!", 1.4f); if (At(62.2f)) Say("ДАВАЙ ВМЕСТЕ!", 1.6f);
        }
        else if (at < 69) { Joy(); b.Shape = at is > 66.2f and < 68 ? Eyes.Star : b.Shape; if (at is > 66.2f and < 68) b.Tint = NavBody.Amber; b.LookAt = Tree(0, 100); Hands(.95f); Fists(0); if (At(65.6f) || At(66.1f)) Say("ГОРИТ!!!", 1.7f); if (Each(.5f, 66, 68)) b.Hop(200, .05f); }
        // ---- fire in the sky
        else if (at < 90)
        {
            b.Face = -s * 12; b.LookAt = Sky(-s * 40 + 70 * MathF.Sin(at * .7f)); b.Big = 1.2f; b.Smile = 1; foreach (var x in Story.Shells) if (At(x.At + Story.Climb)) { b.Bump(-.6f); tick++; } if (At(70)) Say("САЛЮТ!", 1.8f); if (At(76)) Say("УХ ТЫ!", 1.4f); if (At(81.6f)) Say("ЕЩЁ!", 1.2f); if (at is > 74.8f and < 78 or > 82.6f and < 85.4f) { float j = MathF.Abs(MathF.Sin(at * 12)); for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 5 + 9 * j, 28, 54); b.HandHard[i] = 30; b.Fist(i, 0); } } if (Each(.8f, 87.8f, 89.8f)) b.Hop(210, .05f);
            foreach (var (t0, who, _) in Story.Pops) if (who == 1) { int h = t0 > 87 ? far : near, o = 1 - h; float k = In(t0 - 2.1f, t0 + 2.3f, .35f), pull = Smooth(t0 - .5f, t0 - .1f, at) * (1 - Smooth(t0 + .05f, t0 + .4f, at)); if (k < .05f) continue; b.Hand[h] = Vector3.Lerp(Fore(h, 16, 22, 34), Up(h, 1) + new Vector3(0, -8, 4 + 6 * Hit(t0, 6)), k); b.HandHard[h] = 24; b.Fist(h, .85f); b.Hand[o] = Vector3.Lerp(Fore(o, 14, 20, 34), Fore(o, 9, 24, 50) - new Vector3(0, 0, 12 * pull), k); b.Fist(o, 1); if (at < t0) { b.Lid = .5f; b.LookAt = b.Common(Up(h, 1)); } if (At(t0)) { b.Bump(-2.4f); b.Whip(s * 160, 120); } if (At(t0 - 1.6f) && t0 < 80) Say("ХЛОПУШКА!", 1.3f); }
        }
        else { Joy(); b.Face = 0; b.LookAt = You; if (At(90.3f)) { Say("С НОВЫМ ГОДОМ!", 3.4f); b.Hop(220); } b.Hand[far] = Up(far, 1); Wave(far, 8); b.Hand[near] = Fore(near, 14, 24, 40); if (At(94.4f)) Say("УРА!", 1.6f); if (at > 97) b.Smile = .8f; }
    }
   
}

internal sealed partial class RoverBrain
{
    /// <summary>It lends its box, stays calm and wins the fight.</summary>
    private void Feast(Duet d, int s, Seen r, Seen v)
    {
        bool full = d.Kind == Duo.Feast; Pose.Light = Story.Light(d, Show(0), Show(0), at); Vector3 Tree(float z) => From(Story.Screen(d, Show(0), new(Story.TreeX, 0, z)), -30); var robot = See(r, r.Head); var nav = See(v, v.Head); float side = s * 74; b.TurnPace = 170;
        b.Face = at < 6 ? s * 24 : at < 14 ? -s * 20 : at < 22.4f ? (MathF.Sin(at * .9f) > 0 ? s : -s) * 30 : at < 24.2f ? s * 34 : at < 26 ? -s * 36 : full && at > 30.8f ? side : s * 30;
        // ---- it snows
        if (at < 6) { b.LookAt = at < 2.6f ? robot : new Vector3(b.X + 20, -120, 200); if (at > 1.6f) b.Nod = -14; if (At(3.2f)) Say("ОСАДКИ", 1.6f); } else if (at < 14) { b.LookAt = at < 9 ? You : nav; if (At(8.6f)) Say("ДО 9 СМ", 1.6f); if (at is > 8 and < 11) { b.Rev = 2.6f; } } else if (at < 30.8f)
        {
            float to = .5f; foreach (var x in Story.Throws) { if (at < x.At || at > x.At + x.Long) continue; float k = (at - x.At) / x.Long; if (x.From != 2) to = x.From == 0 ? 1 - k : k; } if (at < 22.4f) b.LookAt = Vector3.Lerp(nav, robot, at is > 15.6f and < 22 ? to : .5f + .4f * MathF.Sin(at * 1.3f)) + new Vector3(0, 0, 10); else b.LookAt = at < 24.2f ? robot : at < 26.2f ? nav : You;
            foreach (int i in new[] { 3, 4 }) { float t0 = Story.Throws[i].At + Story.Throws[i].Long; if (At(t0)) { b.Bump(1.4f); b.Tilt(-40, (i == 3 ? -s : s) * 60); b.Whip((i == 3 ? -s : s) * 160, 90); } if (at > t0 && at < t0 + .8f) { b.Open = .12f; b.Smile = 0; } } if (At(23.7f)) Say("ТАК", .8f); if (At(25.6f)) Say("ПОНЯТНО", 1.1f); b.Lid = at is > 26.6f and < 28 ? 1 : 0; b.LidSpeed = 22; if (at is > 26.2f and < 27.1f) b.Heave = -3 * In(26.2f, 27.1f, .2f); if (At(27)) { b.Bump(-3.4f); b.Whip(0, 220); } if (at > 28.6f) { b.Smile = .7f; b.LookAt = at < 29.6f ? You : nav; } if (At(28.9f)) Say(full ? "2:2" : "МИР", 1.7f); if (!full && At(31.4f)) Say("БОДРИТ", 1.5f); if (at > 28) Slow(29.8f);
        }
        if (at < 30.8f || !full) return; b.BayLight = 1.6f;
        // ---- everything comes out of its box
        if (at < 42) { b.LookAt = at < 32.4f ? You : at < 35.8f ? robot : Tree(70); b.Lid = at is > 31.7f and < 38.4f ? 1 : 0; b.LidSpeed = 9; if (At(30.9f)) Say("У МЕНЯ ЁЛКА", 1.8f); if (At(33.4f)) { b.Bump(1.2f); b.Whip(-s * 60, 60); } if (at is > 33.4f and < 35.6f) { b.Heave = 1.3f * MathF.Sin(at * 13) * In(33.4f, 35.6f); b.Pitch = 1.5f * In(33.4f, 35.6f); } if (At(36)) Say("ПОМЕСТИЛАСЬ", 1.6f); if (at > 38.4f) b.Smile = .6f; if (At(40.6f)) Say("РОВНО", 1.3f); }
        else if (at < 57) { b.LookAt = at < 47 ? Tree(110 - 80 * Story.Hung(at)) : robot; b.Lid = at is > 47 and < 56.4f ? 1 : 0; b.LidSpeed = 9; if (At(46.4f)) Say("ИГРУШКИ", 1.4f); for (int n = 0; n < 12; n++) if (At(Story.ToyAt(n))) { b.Bump(-1.1f); b.Whip(-s * 24, 50); } if (At(Story.StarAt)) { b.Bump(-1.8f); b.Whip(0, 90); } if (At(51)) Say("НЕ РОНЯТЬ", 1.4f); if (at > 56) b.Smile = .6f; }
        // ---- its share of the charge
        else if (at < 68) { b.LookAt = at < 60 ? nav : Tree(60); if (At(58.2f)) Say("РОЗЕТКИ НЕТ", 1.4f); if (At(60)) Say("ХМ", .9f); if (At(62.4f)) Say("ДЕЛЮСЬ. 10 %", 2); float give = In(62.8f, 66, .3f); if (give > .02f) { b.Bend = new(-s * 34 * give, 0); b.FlagLight = 2 * give; b.StripTint = RoverBody.Mint; b.StripMode = Strip.Fill; b.StripPhase = 1 - .1f * Smooth(63, 65.4f, at); b.StripLight = 1.1f; b.Light = 1 - .35f * give; b.Rev = 2; } if (At(65.4f)) b.Bump(1.4f); if (at > 65.6f) b.Smile = .9f; if (At(66.6f)) Say("УЮТНО", 1.4f); }
        // ---- the battery of rockets
        else if (at < 90) { b.Lid = at is > 68.2f and < 88.8f ? 1 : 0; b.LidSpeed = 9; b.LookAt = new Vector3(b.X + 50 * MathF.Sin(at * .8f), -120, 200); b.Nod = -10; if (At(68.5f)) Say("ОТОЙДИТЕ", 1.4f); foreach (var x in Story.Shells) if (At(x.At)) { b.Bump(1.5f); b.Tilt(0, R(-14, 14)); b.Whip(R(-40, 40), 60); } if (At(76.2f)) Say("ПО ПЛАНУ", 1.4f); if (At(84.8f)) Say("И ФИНАЛ", 1.4f); b.StripTint = RoverBody.Amber; if (at > 73) b.Smile = .7f; if (at is > 86 and < 90) b.Open = 1.05f; }
        else { b.Face = s * 20; b.LookAt = You; b.Smile = .9f; b.TurnPace = 90; if (At(91.4f)) Say("С НОВЫМ", 1.6f); if (at is > 93.2f and < 95) { b.Shape = Mouth.Star; b.MouthTint = RoverBody.Warm; } if (At(95.4f)) Say("ДОМОЙ", 1.2f); Slow(94); }
    }
}

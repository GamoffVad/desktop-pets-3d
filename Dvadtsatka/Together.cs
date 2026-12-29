using System.Numerics;
namespace Dvadtsatka;

// How the two behave towards each other: glances, giving way, bumps, small reactions and the common scenes. Who plays what is decided in Company.cs.

internal sealed partial class Brain
{
    private Duet? duet; private Duo duoKind; private int duoSide = 1; private Vector2? hold; private Vector2 holdV; private float watchFor, lookIn = 5, noticeCool, hitCool, duoStep; private bool clumsy; private Vector2 hitFrom; private int flavour;

    public override Seen Show(double now)
    {
        float k = Px; var c = Clamp(Position); Vector2 To(Vector3 p) => new(p.X * k, (Renderer.FocusZ - p.Z) * k); Bubble B(float x, float z, float r) => new(x * k, (Renderer.FocusZ - z) * k, r * k);
        return new() { Id = "robot", When = now, At = Position, V = Velocity, Px = k, Wide = 48, Shape = [B(-13, 100, 35), B(13, 100, 35), B(-15, 44, 28), B(15, 44, 28)], Head = To(new(0, 0, 98)), Top = To(new(0, 0, 137)), HandL = To(Hand(true)), HandR = To(Hand(false)), Core = To(new(0, 0, 60)), Crown = To(Vector3.Transform(new Vector3(0, 0, 131), Pose.HeadNow)), Tilt = MathF.Atan2(Pose.HeadNow.M31, Pose.HeadNow.M33) * 57.3f, Feet = 84 * k, State = State, Asleep = Asleep, Dragged = Dragged, Attend = Attend, Stands = true, Wander = Wander, Mood = Mood, Value = DieValue, Area = Area, Floor = (Area.L, Area.R),
            Free = scene is null && !Dragged && !Attend && !Asleep && DieClock < 0 && !hasTarget && spin <= 0 && Pose.Emote is null, Give = Dragged ? new(.02f, .02f) : Attend ? new(.006f, .006f) : scene is Scene.Perch or Scene.Peek ? new(.25f, .25f) : new(1, 1), Wall = new(Position.X <= Area.L + 80 * k ? -1 : Position.X >= Area.R - 80 * k ? 1 : 0, Position.Y >= c.Y - .5f && Position.Y >= Area.B - 110 * k ? 1 : Position.Y <= Area.T + 74 * k ? -1 : 0) };
    }
    public override void Nudge(Vector2 s) { Position += s; if (scene is not null && !hasTarget) home += s; }
    public override void Calm() { if (Asleep) Asleep = false; still = 0; Mood = UserMood; moodLeft = 0; EndScene(); hasTarget = false; DieClock = -1; Pose.Die = 0; DieValue = 0; Pose.Emote = null; Pose.EmoteWeight = 0; spin = 0; }

    public override void Hit(Knock h)
    {
        whip = new(Math.Clamp(h.From.X * h.Speed * .35f, -70, 70), 25); hitFrom = h.From; if (Dragged || h.Speed < 45) { watchFor = Math.Max(watchFor, 1.4f); return; } F.Bump(h.Speed);
        if (scene == Scene.Together) { if (duoKind == Duo.Chase) { spin = 360; Sparkles(new(-h.From.X * 46, -20, 80), 8, 80, new(1.7f, 1.15f, .35f)); } return; }
        Sparkles(new(-h.From.X * 46, -30, 78), h.Speed > 150 ? 12 : 6, 80, new(1.7f, 1.15f, .35f)); if (Asleep) { Wake(); return; } if (hitCool > 0) return; hitCool = 3; if (Attend || DieClock >= 0) return; hasTarget = false; if (h.Speed > 330) { spin = 360; dizzy = 0; Begin(Scene.Dizzy); } else { if (h.Speed > 190) spin = 360; Begin(Scene.Bumped); flavour = rnd.Next(3); }
    }

    public override void Notice(string what, Seen who)
    {
        if (what.StartsWith("snow:")) { Snowy(what[5..], who); return; }
        if (what is "pass" or "leap") { if (!Dragged && !Attend) { passFor = 2.4f; if (what == "leap") leapFor = 1.2f; watchFor = 2.5f; } return; }
        if (what.StartsWith("aside:")) { if (!Dragged && !Attend && !Asleep && DieClock < 0) { watchFor = 14; if (Company.Aside(what, Position.X, 84 * Px, Area.L + 80 * Px, Area.R - 80 * Px, out bool stuck) is { } x) { EndScene(); Crew!.Stay(this); FlyTo(new(x, Math.Min(Position.Y, Area.B - 130 * Px))); clumsy = false; } else if (stuck) { Crew!.Stay(this); EndScene(); FlyTo(new(Position.X, Math.Max(Area.T + 90 * Px, who.At.Y + who.Feet - 330 * Px))); } } return; }
        if (what == "left") { if (!Dragged && !Asleep) Sign(Sprite.Ask, 28, new(.5f, 1.2f, 1.7f)); return; } if (what is "begin:dragged" or "begin:Fell" or "begin:Dizzy" or "begin:Bumped" or "begin:Reboot") watchFor = 3; if (what is "begin:Dance" or "begin:Twirl" or "begin:Moon" or "begin:Stars" or "begin:Beacon") watchFor = Math.Max(watchFor, rnd.Next(2) == 0 ? 4 : 0);
        if (scene is not null || Attend || Asleep || Dragged || DieClock >= 0 || hasTarget || noticeCool > 0 || rnd.Next(3) == 0) return;
        switch (what)
        {
            case "end:Dance" or "end:Twirl" or "end:Ball" or "end:Race" or "end:Gym": Begin(Scene.Clap); break; case "end:Sneeze": Begin(Scene.Yes); Hearts(1); break; case "begin:dragged": Feel(Mood.Surprised, 2); Sign(Sprite.Bang, 28, new(1.6f, 1.3f, .5f)); break; case "end:dragged": Sign(Sprite.Ask, 26, new(.5f, 1.2f, 1.7f)); break; case "begin:Hello": Begin(Scene.Wave); break;
            case "end:Parking" or "end:Cone" or "end:Drift" or "end:Hump" or "begin:Bumped" or "begin:Dizzy" or "begin:Fell" or "end:Sky" when who.Id == "rover": Begin(Scene.Tickle); if (rnd.Next(2) == 0) Feel(Mood.Happy, 3); break; case "end:Wash" or "end:Flower" or "end:Music" or "end:Delivery" when who.Id == "rover": Begin(Scene.Clap); break; case "end:Together" when apart <= 0: Begin(rnd.Next(2) == 0 ? Scene.Clap : Scene.Tickle); break; default: return;
        }
        noticeCool = 9; watchFor = Math.Max(watchFor, 2);
    }

    /// <summary>Before everything else in a step: the timers, and the call to a common scene.</summary>
    private void Social(float dt)
    {
        hold = null; watchFor -= dt; noticeCool -= dt; hitCool -= dt; apart = scene == Scene.Together ? 2 : apart - dt; if ((lookIn -= dt) < 0) { lookIn = R(5, 13); if (Mate is not null && !Asleep) watchFor = Math.Max(watchFor, R(.9f, 2.4f)); }
        if (scene != Scene.Together && !Dragged && !Attend && Crew?.Of(this) is { Over: false } d && d != duet) { if (Asleep) { Asleep = false; still = 0; } Begin(Scene.Together); duet = d; duoStep = -1; duoFar = d.Dir; duoHold = lampR = lampG = 0; }
        if (scene is null && watchFor > 0 && Mate is { } m && busy <= .3f && !Asleep && !Attend) lookAt = LookTo(ToRobot(m.Where(Crew!.Clock()) + m.Head));
    }
    private readonly bool[] over = new bool[3]; private float passFor, leapFor; /* leapFor: Navigator wants to leap just below, he needs the room above the rover too */
    /// <summary>Somebody is under his way, or wants to go past below: he keeps above him. The hill he flies over is wider than the other one, so he starts to climb in time.</summary>
    private void Over(float dt)
    {
        passFor -= dt; leapFor -= dt; Bubble[]? me = null; for (int i = 1; i < 3; i++)
        {
            if (Dragged || Crowd[i] is not { } o || Crew!.Plays(this, i) || o.Area != Area) { over[i] = false; continue; } var at_ = o.Where(Crew.Clock()); float dx = Position.X - at_.X, touch = 48 * Px + Math.Max(o.Wide, 34) * o.Px, goal = (hold?.X ?? target.X) - at_.X; bool goes = hold is not null || hasTarget && !clumsy, comes = MathF.Abs(dx) < 1.5f * touch && (o.Leaps || o.Stands && o.V.X * dx > 45 * o.Px * MathF.Abs(dx) || Crew.Now is { T0: not null } g && !g.Has(this) && MathF.Abs(o.V.X) > 25 * o.Px), cross = comes || leapFor > 0 && i == 2 && MathF.Abs(dx) < touch + 230 * Px || passFor > 0 && MathF.Abs(dx) < 1.7f * touch || goes && MathF.Abs(dx) < 1.8f * touch && (goal * dx < 0 || MathF.Abs(goal) < .8f * touch);
            if (cross) over[i] = true; else if (MathF.Abs(dx) > touch * 1.04f || goes && goal * dx > 0 && MathF.Abs(goal - dx) < 24 * Px && MathF.Abs(dx) > .8f * touch) over[i] = false; if (!over[i]) continue; me ??= Show(0).Shape; float up = Company.Need(new(at_.X + dx * (leapFor > 0 && i == 2 ? 0 : cross ? .58f : .93f), Position.Y), me, at_, o.Shape, (o.Leaps ? 45 : passFor > 0 ? 20 : 5) * Px); if (leapFor > 0 && i == 2 && Crowd[1] is { } v) up = Math.Max(up, Company.Need(new(at_.X, Position.Y), me, Company.Peak(v, o), v.Shape, 24 * Px)); if (up <= 0) continue;
            Position.Y -= up * (1 - MathF.Exp(-dt * 13)); Velocity.Y = Math.Min(Velocity.Y, 0); if (up > 26 * Px) Velocity.X *= MathF.Exp(-dt * 15);
        }
    }
    /// <summary>The way round the other one: he flies over him. A clumsy flight goes straight on.</summary>
    private Vector2 Around(Vector2 want)
    {
        if (clumsy || Mate is not { } m || scene is Scene.Tag or Scene.Together) return want; var d = m.At - Position; float l = d.Length(), near = Size * .23f + m.Px * 62, w = want.Length(); if (l > near * 2.1f || w < 1 || l < 1) return want; float ahead = Vector2.Dot(want / w, d / l); if (ahead < .25f) return want; var side = new Vector2(-d.Y, d.X) / l; if (side.Y > 0 && Position.Y > Area.T + 90 * Px) side = -side; float k = Smooth(near * 2.1f, near * 1.15f, l) * Smooth(.25f, .7f, ahead); return Vector2.Lerp(want, side * w, k);
    }
    /// <summary>A place that is not taken by the other one.</summary>
    private Vector2 Clear(Vector2 p)
    {
        for (int turn = 0; turn < 3; turn++) foreach (var x in Crowd) if (x is { } m)
        {
            float gap = m.Px * Math.Max(34, m.Wide + 4) + 54 * Px; var d = p - m.At; if (MathF.Abs(d.X) > gap - .5f || MathF.Abs(d.Y) > m.Px * 62 + 84 * Px) continue; float s = d.X >= 0 ? 1 : -1; if (m.At.X + s * gap > Area.R - 80 * Px || m.At.X + s * gap < Area.L + 80 * Px) s = -s; p = new(m.At.X + s * gap, p.Y);
        } return p;
    }

    private void Together(float dt)
    {
        if (duet is { Over: false, Pranks: true } p) { Prank(p, dt); return; }
        if (duet is not { Over: false } d || Crowd[1] is not { } o) { EndScene(); return; } double now = Crew!.Clock(); duoKind = d.Kind; duoSide = d.Side; float t = d.T0 is { } z ? (float)(now - z) : -1; if (t >= d.Length) { EndScene(); return; }
        float eye = o.At.Y + o.Head.Y; var place = Clamp(new(d.Meet + d.Side * d.Gap, eye - 2 * Px)); still = Math.Min(still, 20); lookAt = LookTo(ToRobot(o.Where(now) + o.Head)); at = Math.Max(0, t);
        if (t < 0) { face = (0, .4f, 0); float far = Vector2.Distance(place, Position); if (far > 70 * Px)
            {
                float over = Clamp(new(Position.X, o.At.Y + o.Top.Y - 92 * Px)).Y, dx = (Position.X - o.At.X) * d.Side; bool high = Position.Y < over + 40 * Px; // to the other side he goes over his head: up, across, down
                hasTarget = true; target = dx < (high ? .85f * d.Gap : 20 * Px) ? Clamp(new(high ? o.At.X + d.Side * d.Gap * 1.1f : Position.X, over)) : place; flyFor = 0; flySpeed = 1.7f; } else { hold = place; holdV = default; } d.Ready[0] = far < 9 * Px && Velocity.Length() < 60 * Px; return; }
        hasTarget = false; flySpeed = 1; hold = place; holdV = default; if (duoStep < 0) { duoStep = 0; step = 0; }
        if (d.Kind == Duo.Chase)
        {
            var him = o.Where(now); hold = null; if (t < 4.2f) { float g = t < 3 ? d.Gap * 1.55f : d.Gap * .5f; var to = Clamp(new(him.X + d.Side * g, eye - 2 * Px)); hasTarget = t > .5f; target = to; flyFor = 0; flySpeed = t < 3 ? 1.9f : 2.6f; }
            else if (t < 7.7f) { var to = Clamp(new(d.Meet + d.Side * d.Gap * 1.6f, eye - (30 + 40 * MathF.Sin(t * 2.2f)) * Px)); hasTarget = true; target = to; flyFor = 0; flySpeed = t < 6.6f ? 1.6f : .5f; lookAt = t < 6.4f && MathF.Sin(t * 4) > 0 ? new(d.Side * 40, 0) : lookAt; } else { hold = Position; }
        }
        else if (d.Kind == Duo.Ride)
        {
            var top = o.Where(now) + o.Top; var seat = new Vector2(top.X, top.Y - 84 * Px); float up = Smooth(.1f, 1.05f, t), off = Smooth(9.9f, 10.7f, t); if (t < 9.9f) { hold = Vector2.Lerp(place, seat, up) - new Vector2(0, 46 * Px * MathF.Sin(up * MathF.PI)); holdV = o.V * up; } else { place = Clamp(new(o.At.X + d.Side * d.Gap, eye - 2 * Px)); hold = Vector2.Lerp(seat, place, off) - new Vector2(0, 60 * Px * MathF.Sin(off * MathF.PI)); }
        }
        DuoAct(d.Kind, t, Smooth(0, .25f, t) * Smooth(0, .3f, d.Length - t), dt, true);
    }

    private void DuoAct(Duo kind, float t, float w, float dt, bool live)
    {
        if (kind >= Duo.Stowaway) { PrankAct(kind, t, w, dt, live); return; }
        var p = Pose; int side = duoSide; bool near = side > 0; float Sin(float hz, float phase = 0) => MathF.Sin((t * hz + phase) * 6.2832f); float In(float a, float z, float soft = .25f) => Smooth(a, a + soft, t) * (1 - Smooth(z - soft, z, t));
        void Arm(bool right, float up, float forward = 0, float turn = 0) => p.Add(right ? "arm_R" : "arm_L", -forward * w, (right ? up : -up) * w, (right ? turn : -turn) * w); void Head(float nod, float tilt = 0, float turn = 0) => p.Add("head", nod * w, tilt * w, turn * w); void Body(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0) => p.Add("body", nod * w, tilt * w, turn * w, x * w, 0, z * w); void Face(float b, float o, float h) { if (live) face = (b, o, h); }
        void Laugh(float k) { float j = MathF.Sin(t * 30); Body(0, 4 * j * k, 0, 0, 2 * MathF.Abs(j) * k); Head(-7 * k, -6 * j * k); Arm(true, (28 + 10 * j) * k, 30 * k); Arm(false, (28 - 10 * j) * k, 30 * k); Face(0, 0, 1); }
        switch (kind)
        {
            case Duo.Hello: { float k = In(.25f, 2.7f); Arm(!near, (126 + 24 * Sin(2.3f)) * k, 14 * k); Arm(near, 14); Head(9 * In(2.6f, 3.3f, .3f), 6 * k * -side); Body(0, side * 5 * k); Face(0, 0, 1); if (live && Once(0, t, 1.7f)) Hearts(2); break; }
            case Duo.Five:
            {
                float wind = Smooth(.15f, .6f, t) * (1 - Smooth(.8f, .93f, t)), hit = Smooth(.8f, .95f, t) * (1 - Smooth(1.2f, 1.5f, t)), joy = In(1.45f, 3.2f, .3f); Arm(near, 146 * wind + 98 * hit + (120 + 22 * Sin(2.6f)) * joy, 12 * hit); Arm(!near, 14 + (120 - 22 * Sin(2.6f)) * joy); Body(0, side * (9 * wind - 5 * hit), 0, -side * 2 * hit + side * 4 * wind, 4 * MathF.Abs(Sin(1.3f)) * joy); Head(-4 * joy, -side * 6 * hit); Face(0, wind > .3f ? .8f : 0, wind > .3f ? 0 : 1);
                if (live && Once(0, t, .95f)) { Sparkles(Hand(near), 10, 95, new(1.7f, 1.15f, .35f)); whip = new(side * 45, 20); } break;
            }
            case Duo.Dance:
            {
                float beat = t * 1.875f, b = MathF.Sin(beat * 3.1416f), hop = MathF.Abs(MathF.Cos(beat * 3.1416f)), all = 1 - Smooth(8.1f, 8.4f, t), push = MathF.Exp(-MathF.Pow((t - 8.75f) * 6, 2)), pull = MathF.Exp(-MathF.Pow((t - 8.4f) * 6, 2)), end = Smooth(9, 9.3f, t); int bar = (int)(beat / 4) % 3; quiet = true; if (live) lookAt = t < 8.1f ? new(-side * (bar == 1 ? 34 : 10), 0) : lookAt; Face(0, 0, 1);
                Body(4 * hop * all, 11 * b * all, 16 * MathF.Sin(beat * 1.5708f) * all, 7 * b * all - side * 13 * push + side * 8 * pull, (7 * (1 - hop) - 3) * all); Head((6 * hop - 2) * all, -13 * b * all); float r = bar == 0 ? 70 + 45 * b : bar == 1 ? 120 + 18 * hop : 35, l = bar == 0 ? 70 - 45 * b : bar == 1 ? 120 + 18 * hop : 35, f = bar == 2 ? 45 : 0; Arm(true, r * all + 125 * end, f * all); Arm(false, l * all + 125 * end, f * all);
                if (live && t < 8 && (int)beat != (int)(beat - dt * 1.875f) && (int)beat % 2 == 0) Emit(rnd.Next(2) == 0 ? Sprite.Note : Sprite.Notes, new(side * R(40, 58), -20, R(110, 150)), new(R(-4, 12) * side, 0, 26), R(16, 24), 1.5f, rnd.Next(2) == 0 ? new(.4f, 1.3f, 1.8f) : new(1.7f, 1.1f, .35f), 0, R(-.6f, .6f)); if (live && Once(0, t, 4.25f)) spin = 360; if (live && Once(1, t, 8.75f)) { Sparkles(new(-side * 42, -30, 50), 9, 80, new(1.7f, 1.15f, .35f)); whip = new(side * 40, 0); } if (live && Once(2, t, 9.2f)) Velocity += new Vector2(0, -150) * K; break;
            }
            case Duo.Ball:
            {
                float hit = 0; for (int i = 1; i <= Company.Passes; i += 2) { float u = t - Company.PassAt(i); if (u > 0) hit = MathF.Exp(-u * 8); if (live && i / 2 >= step && u >= 0) { step = i / 2 + 1; whip = new(R(-25, 25), 25); Emit(Sprite.Star, new(R(-12, 12), -20, 142), new(R(-30, 30), 0, 20), 12, .6f, new(.4f, 1.3f, 1.8f)); } } float last = Smooth(Company.PassAt(Company.Passes) + 1.4f, Company.PassAt(Company.Passes) + 1.7f, t);
                if (live && Mate?.Ball is { } q) { var c = LookTo(ToRobot(q)); lookAt = new(c.X, Math.Clamp(c.Y, -24, 14)); } Head(10 * hit - 3 * (1 - last)); Body(0, 0, 0, 0, -7 * hit); Arm(true, 46 + 16 * hit + 70 * last + 14 * Sin(2.4f) * last); Arm(false, 46 + 16 * hit + 70 * last - 14 * Sin(2.4f) * last); Face(0, last > .5f ? 0 : .5f, last > .5f ? 1 : 0); break;
            }
            case Duo.Chase:
            {
                float run = 1 - Smooth(7.6f, 7.9f, t), hands = t < 4.2f ? 1 : 0; Arm(true, 40 * run, (50 + 20 * Sin(3)) * run * hands); Arm(false, 40 * run, (50 - 20 * Sin(3)) * run * hands); if (t is > 4.2f and < 7.7f) { Arm(true, 70 + 20 * Sin(4)); Arm(false, 70 - 20 * Sin(4)); } Face(0, 0, 1); if (t > 7.8f) Laugh(Smooth(7.8f, 8.1f, t)); if (live && Once(0, t, 4.25f)) Sign(Sprite.Bang, 30, new(1.6f, 1.3f, .5f)); if (live && Once(1, t, 8)) Hearts(3); break;
            }
            case Duo.Ride:
            {
                float sit = In(.95f, 10, .2f), off = Smooth(9.9f, 10.7f, t); if (live) { thrustWant = sit > .5f ? .05f : 1.1f; if (t is > 1.2f and < 9.6f) lookAt = Mate is { } m && MathF.Abs(m.V.X) > 40 * K ? new(Math.Sign(m.V.X) * 34, 2) : new(0, 6); } float fast = Mate is { } q ? Math.Clamp(q.V.X / q.Px / 150, -1, 1) : 0; Arm(true, (64 + 26 * Sin(1.7f) + 40 * MathF.Abs(fast)) * sit); Arm(false, (64 - 26 * Sin(1.7f) + 40 * MathF.Abs(fast)) * sit); Body(0, (-10 * fast + 4 * Sin(.8f)) * sit, 0, 0, -3 * sit); Head(0, 5 * Sin(.8f, .2f) * sit); if (off is > 0 and < 1) p.Flip = new(0, side * 360 * off * w, 0);
                Face(0, t < 1.6f ? .8f : 0, t < 1.6f ? 0 : 1); if (live && step < 6 && t > 2.4f + step * 1.3f) { step++; Emit(Sprite.Note, new(R(30, 50), -20, 150), new(-fast * 30, 0, 22), 18, 1.4f, new(.4f, 1.3f, 1.8f), 0, .4f); } if (live && step is >= 6 and < 9 && t > 10.75f) { step = 9; Sparkles(new(0, -20, 30), 7, 70, new(.4f, 1.3f, 1.8f)); } if (t > 10.8f) { Arm(!near, 126 + 20 * Sin(2.4f)); } break;
            }
            case Duo.Secret:
            {
                float hear = In(.3f, 2.9f, .35f), wow = In(2.85f, 3.8f, .15f), fun = In(3.8f, 6.1f, .3f); if (live && t < 2.8f) lookAt = new(side * 34, 4); Head(3 * hear, -side * 12 * hear); Body(0, -side * 8 * hear, 0, -side * 5 * hear, 9 * wow); Arm(near, 22 * hear, 40 * hear); Face(.1f * hear, wow > .1f ? 1 : .25f, fun > .1f ? 1 : 0); if (wow > .05f) { Arm(true, 70 * wow); Arm(false, 70 * wow); } if (fun > .02f) Laugh(fun); if (live && Once(0, t, 2.9f)) { Sign(Sprite.Bang, 32, new(1.6f, 1.3f, .5f)); Velocity += new Vector2(0, -150) * K; whip = new(0, 40); } if (live && Once(1, t, 4.2f)) Hearts(2); break;
            }
            case Duo.Die:
            {
                if (live && Once(0, t, .9f)) { DieClock = 0; DieValue = 0; Pose.DieAt = new(0, 0, 196); Play("Roll"); } float after = In(2.6f, 6.5f, .3f); if (live && t is > .9f and < 4.4f) lookAt = new(0, -24); if (after > .02f) { if (DieValue > 0) duoStep = DieValue; if (duoStep >= 12) { Arm(true, (118 + 22 * Sin(2.6f)) * after); Arm(false, (118 - 22 * Sin(2.6f)) * after); Body(0, 5 * Sin(1.3f) * after, 0, 0, 5 * MathF.Abs(Sin(1.3f)) * after); Face(0, 0, 1); } else if (duoStep >= 6) { Arm(true, 40 * after, 30); Arm(false, 40 * after, 30); Head(0, 8 * Sin(.6f) * after); Face(0, .3f, 0); } else { Head(12 * after, 0, 14 * Sin(1.1f) * after); Body(6 * after, 0, 0, 0, -4 * after); Face(.55f, 0, 0); } } break;
            }
        }
    }
}

internal sealed partial class NavBrain
{
    private Duet? duet; private float watchFor, noticeCool, hitCool, waitMate, waitCool, duoWas; private bool clumsy, glanceMate; private Vector2 hitFrom; private string cheer = "";

    public override Seen Show(double now)
    {
        float k = Px; Vector2 To(Vector3 p) => new(p.X * k, (Middle - p.Z) * k); float x = b.X, z = b.Z; Bubble B(float dx, float dz, float r) => new((x + dx) * k, (Middle - z - dz) * k, r * k); bool grounded = standing && !Dragged; float l = Left, r = Right;
        return new() { Id = "navigator", When = now, Steps = grounded ? [.. b.BootNow.Select(p => new Vector4(p.X, p.Y, 7.6f, Math.Max(0, p.Z - 1)))] : [], At = Position, V = Velocity, Px = k, Wide = 28, Shape = [B(-7, 77, 21), B(4, 77, 21), B(-10, 36, 19), B(7, 36, 19), B(-1.7f, 14, 14)], Head = To(b.EyeNow), Top = To(b.TopNow), HandL = To(b.HandNow[1]), HandR = To(b.HandNow[0]), Core = To(b.Heart), Feet = Middle * k, Crown = To(b.TopNow - new Vector3(0, 0, 4)), Tilt = b.Lean, State = State, Asleep = Asleep, Dragged = Dragged, Attend = Attend, Stands = standing, Leaps = leapAt >= 0, Wander = Wander, Mood = Mood, Area = Area, Floor = (l, r), Lean = b.Lean, Ball = Pose.Ball is { } q ? Position + To(new(q.M41, q.M42, q.M43)) : null,
            Free = scene is null && standing && leapAt < 0 && !Dragged && !Attend && !Asleep && !walking && shakeAt < 0 && hopFor < .7f && !petted, Give = Dragged ? new(.02f, .02f) : Attend ? new(.006f, 0) : new(.62f, grounded ? 0 : .62f), Wall = new(Position.X <= l + 1 ? -1 : Position.X >= r - 1 ? 1 : 0, 0) };
    }
    public override void Nudge(Vector2 s) { Position.X += s.X; if (!standing || Dragged) Position.Y += s.Y; else if (!onWindow) Position.X = Math.Clamp(Position.X, Left, Right); }
    public override void Calm() { if (Asleep) Asleep = false; still = 0; Mood = UserMood; moodLeft = 0; EndScene(); walking = false; fidget = null; shakeAt = -1; hopFor = nose = 0; petted = false; strokes = 0; }

    public override void Hit(Knock h)
    {
        b.Whip(Math.Clamp(h.From.X * h.Speed * 1.2f, -260, 260), 60); b.Bump(-Math.Min(h.Speed / 90, 2.5f)); hitFrom = h.From; if (Dragged || h.Speed < 26) { watchFor = Math.Max(watchFor, 1.4f); return; } F.Bump(h.Speed);
        var at_ = new Vector3(b.X - h.From.X * 24, -40, 62); if (scene == NavScene.Together) { if (duet?.Kind == Duo.Chase && at < 4.4f) { Say("ПОЙМАЛ!", 1.4f); Stars(at_, 7, 80, Gold); } return; }
        Stars(at_, h.Speed > 90 ? 10 : 5, 75, Gold); if (Asleep) { Wake(); return; } if (hitCool > 0 || Attend || !standing) return; hitCool = 3; walking = false; if (h.Speed > 190) { b.Throw(h.Speed * .45f); Begin(NavScene.Dizzy); } else Begin(NavScene.Bumped);
    }

    public override void Notice(string what, Seen who)
    {
        if (what.StartsWith("snow:")) { Snowy(what[5..], who); return; }
        if (what == "pass") { if (who.Id == "rover" && (scene != NavScene.Together || duet is { T0: null }) && standing && leapAt < 0) { int to = who.At.X >= Position.X ? 1 : -1; watchFor = 2.5f; bool over = Leap(to); if (over && scene == NavScene.Together && walking && (goalX - who.At.X) * to < 0) walking = false; /* the place he had gone back to is forgotten, or they leap over each other for ever */ if (!over && !Attend && !Asleep && !Dragged && scene is null or NavScene.Together && MathF.Abs(who.At.X - Position.X) < 47 * who.Px + 120 * Px) Walk(Position.X - to * 170 * Px, 130); } return; } // no room to land behind it: he goes back, and it follows
        if (what.StartsWith("aside:")) { if (!Dragged && !Attend && !Asleep && standing) { watchFor = 14; if (Company.Aside(what, Position.X, Side * Px, Left, Right, out bool stuck) is { } x) { EndScene(); Crew!.Stay(this); Walk(x, Math.Clamp(MathF.Abs(x - Position.X) / Px / 2.6f, 150, 280)); clumsy = false; } else if (stuck) Crew!.Stay(this); } return; }
        if (what == "left") { if (!Dragged && !Asleep && standing) { Say("ТЫ КУДА?", 1.6f); Sign(Sprite.Ask, Sky); } return; } if (what is "begin:dragged" or "begin:Dizzy" or "begin:Bumped" or "begin:Shiver") watchFor = 3; if (what is "begin:Dance" or "begin:Flip" or "begin:Barrel" or "begin:Juggle" or "begin:Balloon" or "begin:Umbrella" or "begin:Butterfly") watchFor = Math.Max(watchFor, rnd.Next(2) == 0 ? 5 : 0);
        if (scene is not null || Attend || Asleep || Dragged || !standing || walking || noticeCool > 0 || petted || rnd.Next(3) == 0) return;
        cheer = what switch { "end:Dance" or "end:Flip" or "end:Barrel" => "БРАВО!", "end:Juggle" or "end:Umbrella" => "ЛОВКО!", "end:Sneeze" => "БУДЬ ЗДОРОВ", "begin:dragged" => "ЭЙ! ПУСТИ!", "end:dragged" => "ТЫ ЦЕЛ?", "begin:asleep" => "Т-С-С-С", "begin:Wave" => "ПРИВЕТ!", "end:Together" when apart <= 0 => rnd.Next(3) switch { 0 => "ХА-ХА!", 1 => "ЕЩЁ!", _ => "БРАВО!" }, _ => "" };
        if (who.Id == "rover") cheer = what switch { "end:Parking" => rnd.Next(2) == 0 ? "КРИВО!" : "А РОВНО?", "end:Drift" => "Я ВСЁ ВИДЕЛ!", "end:Scan" => "И ЧТО ТАМ?", "end:Cone" => "НУ И НУ!", "end:Hump" => "ПРЫГ-СКОК!", "end:Music" => "ПОТИШЕ!", "end:Charge" => "НАЕЛСЯ?", "begin:Delivery" => "ЭТО МНЕ?", "end:Lights" => "ЗЕЛЁНЫЙ ЖЕ!", "begin:Bumped" or "begin:Fell" => "ХА-ХА!", "end:Sky" => "РОМАНТИК!", "end:Wash" => "ЧИСТЮЛЯ!", _ => cheer };
        if (cheer == "") return; noticeCool = 9; watchFor = 3; Begin(NavScene.Cheer);
    }

    private Vector3 See(Seen o, Vector2 part, float y = -60) { var p = o.Where(Crew!.Clock()) + part; return new((p.X - Position.X) / Px, y, Middle - (p.Y - Position.Y) / Px); }
    private void Social(float dt)
    {
        watchFor -= dt; noticeCool -= dt; hitCool -= dt; waitCool -= dt; apart = scene == NavScene.Together ? 2 : apart - dt; if (scene != NavScene.Together && !Dragged && !Attend && standing && Crew?.Of(this) is { Over: false } d && d != duet) { if (Asleep) { Asleep = false; still = 0; } petted = false; Begin(NavScene.Together); if (scene == NavScene.Together) { duet = d; duoWas = -1; Walk(PlaceOf(d), Math.Clamp(MathF.Abs(PlaceOf(d) - Position.X) / Px / 6, 110, 280)); } }
    }
    /// <summary>The robot hovers in the way: he stops and asks, and the robot goes up. Over the rover he leaps. Nobody goes through anybody; when nothing helps he gives up his way. A clumsy walk does not look.</summary>
    private bool Blocked(int dir, float dt)
    {
        bool plays = scene == NavScene.Together && duet is { T0: not null }; if (leapAt >= 0 || clumsy && scene is null || scene is not (null or NavScene.Together) || plays && duet!.Kind is not (Duo.Chase or Duo.Ride or Duo.Race)) { waitMate = 0; return false; }
        for (int i = 0; i < 3; i += 2)
        {
            if (Crowd[i] is not { } m || m.Area != Area || plays && i == 0 && Crew!.Plays(this, 0)) continue; float dx = (m.At.X - Position.X) * dir, touch = Company.Reach(m.Shape, -dir) + 30 * Px, way = (goalX - Position.X) * dir; if (Crew!.Partner(this, i)) touch -= 15 * Px; if (dx < 0 || dx > touch + (i == 2 ? 62 : 34) * Px || way < dx - touch || i == 0 && Company.Need(new(Position.X + dir * 12 * Px, m.At.Y), m.Shape, Position, Show(0).Shape, 0) <= 14 * Px) continue; /* a robot high enough is not in the way */
            if (i == 2 && way > dx * .6f && Leap(dir)) { waitMate = 0; return false; } if (waitMate == 0 && waitCool < 0) { waitCool = 8; Say("МОЖНО?", 1.8f); watchFor = 2.4f; } if ((askIn -= dt) < 0) { askIn = .5f; Crew!.Ask(this, i, "pass"); }
            if ((waitMate += dt) > 5 && scene is null) { waitMate = 0; walking = false; } return true;
        }
        waitMate = 0; return false;
    }
    internal float LeapAt => leapAt; internal string Why => FormattableString.Invariant($"walking {walking} goal {goalX:0} ground {(Crowd[2] is { } r ? r.At.Y + r.Feet - Position.Y - Middle * Px : -1):0.0} reach {(Crowd[2] is { } q ? Company.Reach(q.Shape, 1) : -1):0}/{(Crowd[2] is { } p ? Company.Reach(p.Shape, -1) : -1):0} stands {standing}/{Crowd[2]?.Stands} raised {raised:0.0} drag {Dragged} attend {Attend} sides {Left:0}..{Right:0} robot {Crowd[0]?.At.X:0},{Crowd[0]?.At.Y:0} wait {waitMate:0.0}"); private float askIn, leapAsk, leapAt = -1, leapFrom, leapTo, leapOver; private const float Crouch = .17f, LeapLong = .92f;
    /// <summary>Over the rover to its other side. False: he cannot now, or there is no room to land.</summary>
    private bool Leap(int dir)
    {
        if (leapAt >= 0) return true; if (Crowd[2] is not { Dragged: false, Stands: true } r || !standing || Dragged || Attend || Asleep || raised > 1 || MathF.Abs(r.At.Y + r.Feet - Position.Y - Middle * Px) > 8) return false;
        float touch = Company.Reach(r.Shape, -dir) + 30 * Px, dx = (r.At.X - Position.X) * dir, to = r.At.X + dir * (Company.Reach(r.Shape, dir) + 42 * Px); { float edge = Math.Clamp(to, Left, Right); if (MathF.Abs(edge - to) < 9 * Px) to = edge; } /* close to the edge of the screen he lands a little nearer to the rover */ if (dx < 0 || dx > touch + 80 * Px || to < Left || to > Right || r.At.Y + r.Feet - 88 * r.Px - 117 * Px < Area.T) return false; if (Crowd[0] is { } a && a.Area == Area) { float lo = Math.Min(Position.X, to) - 85 * Px, hi = Math.Max(Position.X, to) + 85 * Px; if (a.At.X > lo && a.At.X < hi && Company.Need(new(r.At.X, a.At.Y), a.Shape, Company.Peak(Show(0), r), Show(0).Shape, 0) > 0) { if ((leapAsk -= 1 / 60f) < 0) { leapAsk = .4f; Crew!.Ask(this, 0, "leap"); } return false; } } // the robot hovers just there: he goes up first
        if (scene is not (null or NavScene.Together)) EndScene();
        leapAt = 0; leapOver = r.At.X; leapFrom = Position.X - leapOver; leapTo = to - leapOver; Say(rnd.Next(3) switch { 0 => "ОП-ЛЯ!", 1 => "ПОБЕРЕГИСЬ!", _ => "ХОП!" }, 1.2f); return true;
    }
    /// <summary>The leap itself: where he is above the ground, whatever the rover does below him.</summary>
    private void Leaping(float dt)
    {
        leapAt += dt; float u = Math.Clamp((leapAt - Crouch) / LeapLong, 0, 1), x = Position.X; if (Crowd[2] is { Dragged: false, Stands: true } r)
        {
            leapOver = r.Where(Crew!.Clock()).X; x = leapOver + leapFrom + (leapTo - leapFrom) * u; if (u <= 0) x = Position.X; float up = u is <= 0 or >= 1 ? 0 : 90 * r.Px * (1 - MathF.Pow(MathF.Abs(2 * u - 1), 2.3f)); if (u <= 0) leapFrom = Position.X - leapOver;
            if (u is > 0 and < 1) up = Math.Max(up, Company.Need(new(x, Ground), Show(0).Shape, r.At, r.Shape, 3 * Px)); raised = up;
        } else { raised = 0; Position.Y = Ground; leapAt = -1; return; }
        raise = 0; Velocity.X = Math.Clamp((x - Position.X) / Math.Max(dt, .001f), -900 * Px, 900 * Px); Velocity.Y = 0; Position.X = x; Sides(); Position.Y = Ground - raised; if (u < 1) return;
        leapAt = -1; raised = 0; Position.Y = Ground; Velocity.X *= .3f; b.Bump(-3); b.Whip(R(-60, 60), 110); Puffs(46, 6); goFor = 0;
    }
    /// <summary>How he looks while he leaps: he bends his knees, throws up his arms and stretches before he lands.</summary>
    private void LeapPose()
    {
        float u = (leapAt - Crouch) / LeapLong; int d = MathF.Sign(leapTo - leapFrom); b.Face = d * 50; b.Big = 1.2f; b.Smile = u > .2f ? 1 : 0; b.LookAt = new Vector3(b.X + d * 170, -120, u < .5f ? 70 : 20);
        if (u <= 0) { b.Sink = 6; b.Pitch = 9; Human("leap", leapAt, 1, 1, 1, 0); for (int s = 0; s < 2; s++) b.Fist(s, 1); return; }
        b.Rooted = true; b.Pitch = 14 * (u - .35f); b.Roll = -d * 7 * MathF.Cos(u * MathF.PI); Human(u < .3f ? "leap" : "fly", leapAt, 1, 1, u < .3f ? 1.4f : 1, 0); for (int s = 0; s < 2; s++) { b.Swing(s, 40 - 20 * u, 14); b.Fist(s, .1f); } b.Dangle = Math.Max(b.Dangle, .8f * MathF.Sin(MathF.PI * Math.Clamp(u, 0, 1)));
    }

    private void Together(float dt)
    {
        if (duet is { Over: false, Pranks: true } p) { Prank(p, dt); return; }
        if (duet is not { Over: false } d || Crowd[0] is not { } o) { EndScene(); return; } double now = Crew!.Clock(); float t = d.T0 is { } z ? (float)(now - z) : -1; if (t >= d.Length) { EndScene(); return; } still = Math.Min(still, 20); idleFor = 0; at = Math.Max(0, t); was = duoWas; duoWas = t < 0 ? -1 : t; int side = d.Side, near = side > 0 ? 0 : 1, far = 1 - near; var him = See(o, o.Head);
        if (t < 0) { b.LookAt = walking ? new Vector3(b.X + Math.Sign(goalX - Position.X) * 160, -120, 74) : him; if (!walking) { b.Face = side * 26; if (MathF.Abs(Position.X - d.Meet) > 8 * Px) Walk(d.Meet, 90); } d.Ready[1] = !walking && MathF.Abs(Velocity.X) < 12 * Px && MathF.Abs(Position.X - d.Meet) < 9 * Px; return; }
        if (d.Kind is not (Duo.Chase or Duo.Ride)) { walking = false; glide = Math.Clamp((d.Meet - Position.X) / Px * 3, -40, 40); if (MathF.Abs(glide) < 1.5f) glide = 0; }
        b.LookAt = him; b.LookShare = .8f; var hand = See(o, side > 0 ? o.HandL : o.HandR, -20);
        switch (d.Kind)
        {
            case Duo.Hello:
            {
                float k = In(.15f, 2.7f); b.Face = side * 24; Joy(); if (k > .05f) { b.Hand[far] = Up(far) + new Vector3(3 * MathF.Sin(at * 11), 0, 0); b.HandHard[far] = 20; Wave(far); } b.Roll = side * 4 * k; if (At(.1f)) Say(d.Seed % 2 == 0 ? "ПРИВЕТ, 20!" : "КАК ДЕЛА?", 2.6f); if (At(.4f)) b.Hop(200); if (At(2)) Hearts(2); b.Turn("head", 10 * In(2.7f, 3.4f)); if (at > .4f) Human("talk", .4f, .7f, .2f); break;
            }
            case Duo.Five:
            {
                float hit = Smooth(.8f, .95f, at) * (1 - Smooth(1.15f, 1.4f, at)); b.Face = side * 22; Joy(); if (at < 1.4f) { var up = b.Common(Up(near, .95f, 2)); b.Reach(near, Vector3.Lerp(up, hand, hit), at < .75f ? 16 : 34); b.Fist(near, 0); b.Wrist[near] = new(0, 0, near == 1 ? -40 : 0); b.GoX = side * 2 * hit; b.Roll = side * (3 * hit - 4 * In(.2f, .85f)); } if (At(.15f)) Say("ДАЙ ПЯТЬ!", 1.5f); if (At(.95f)) { Stars(b.HandNow[near], 10, 95, Gold); b.Bump(-1.6f); }
                if (at > 1.45f) { Hands(.9f); Fists(1); b.Face = side * 8; if (Each(.5f, 1.5f, 2.7f)) b.Hop(190, .04f); } if (At(1.7f)) Say("ДА!", 1.4f); break;
            }
            case Duo.Dance:
            {
                float beat = at * 2 * MathF.PI * 1.875f; b.Rooted = true; b.Lamp = 1 + .7f * MathF.Pow(.5f + .5f * MathF.Sin(beat), 3); b.LampTint = ((int)(at * 1.875f) % 4) switch { 0 => NavBody.Amber, 1 => NavBody.Pink, 2 => NavBody.Ice, _ => NavBody.Mint }; if (At(.1f)) Say("ТАНЦУЕМ!", 2.4f); if (At(4.2f)) Say("ОП!", 1); if (Each(1.07f, .5f, 8) ) Notes();
                if (at < 8.1f) { b.Play = "dance"; b.Fade = .4f; b.LookShare = -1; b.Smile = (int)(at / 1.6f) % 3 != 1 ? 1 : 0; if (b.Smile == 0) { b.Shape = Eyes.Music; b.Tint = NavBody.Ice; } } else { float push = MathF.Exp(-MathF.Pow((at - 8.72f) * 6, 2)), pull = MathF.Exp(-MathF.Pow((at - 8.35f) * 6, 2)); b.Pace = 120; b.GoX = side * (12 * push - 8 * pull); b.Roll = side * (-7 * push + 4 * pull); b.Sink = 2 * pull; Joy(); if (at > 9) { Hands(1); Fists(0); } } if (At(8.75f)) { Stars(new(b.X + side * 26, -20, 34), 8, 80, Gold); Say("БУМ!", 1.2f); b.Whip(-side * 160); } if (At(9.2f)) b.Hop(240); break;
            }
            case Duo.Ball: Passing(dt, side, o); break;
            case Duo.Chase:
            {
                if (At(0)) { Walk(d.Away, 165); Say("НЕ ДОГОНИШЬ!", 2.4f); Puffs(60, 6); } if (at < 4.2f) { b.Smile = 1; b.Tint = NavBody.Amber; if (walking) { b.LookAt = MathF.Sin(at * 3.2f) > .2f ? him : new Vector3(b.X - side * 200, -110, 66); if (Each(.14f)) Emit(Sprite.Puff, new(b.X + side * 16, -10, 5), new(side * R(20, 50), 0, R(3, 10)), R(8, 14), .45f, Dust); b.Swing(0, 30 + 12 * MathF.Sin(at * 13)); b.Swing(1, 30 - 12 * MathF.Sin(at * 13)); } }
                else if (at < 7.7f) { if (At(4.2f)) { Say("ТЕПЕРЬ Я!", 1.6f); b.Hop(200); } if (at > 4.7f) { float gap = d.Gap * .98f, x = o.At.X - Math.Sign(o.At.X - Position.X) * gap; if (MathF.Abs(x - Position.X) > 5 * Px) Walk(x, 215); if (walking && Each(.14f)) Emit(Sprite.Puff, new(b.X, -10, 5), new(R(-30, 30), 0, R(3, 10)), R(8, 14), .45f, Dust); } b.LidTilt = 9; int s = o.At.X > Position.X ? 0 : 1; b.Hand[s] = Fore(s, 24, 24, 52 + 4 * MathF.Sin(at * 12)); b.Fist(s, .5f + .5f * MathF.Sin(at * 14)); if (At(6.3f)) Say("СТОЙ!", 1); }
                else { walking = false; b.Face = (o.At.X > Position.X ? 1 : -1) * 18; Laugh(In(7.8f, 9.4f)); int s = o.At.X > Position.X ? 0 : 1; if (at < 8.7f) { b.Reach(s, See(o, s == 0 ? o.HandL : o.HandR, -20), 18); b.Fist(s, .1f); } if (At(7.8f)) Say("ЕСТЬ!", 1.5f); if (At(8.1f)) Hearts(2); } break;
            }
            case Duo.Ride:
            {
                b.LookAt = at < 1 ? him : walking ? new Vector3(b.X + Math.Sign(goalX - Position.X) * 200, -130, 76) : at > 10 ? him : new Vector3(b.X, -260, 74); if (at is > .9f and < 9.95f) { b.Sink = 1.6f; b.Turn("head", 2); for (int s = 0; s < 2; s++) { b.Swing(s, 52 + 9 * MathF.Sin(at * 4 + s * 2)); b.Fist(s, .1f); } } b.Smile = at is > 1.8f and < 9.8f || at > 10.8f ? 1 : 0; if (at < 1.6f) b.Big = 1.15f;
                if (At(.1f)) Say("ЗАЛЕЗАЙ!", 1.3f); if (At(1.02f)) { b.Bump(-3); Puffs(40, 5); } if (At(1.7f)) { Say("ДЕРЖИСЬ!", 1.6f); Walk(d.Away, 150); Puffs(50, 4); } if (At(5.4f)) { Say("УИ-И-И!", 2.2f); Walk(d.Meet, 165); Puffs(50, 4); } if (walking && Each(.2f)) Emit(Sprite.Puff, new(b.X - Math.Sign(goalX - Position.X) * 16, -10, 5), new(R(-20, 20), 0, R(3, 9)), R(7, 13), .45f, Dust); if (At(9.6f)) { walking = false; Say("ПРИЕХАЛИ", 1.8f); } if (At(9.95f)) b.Bump(3); if (at > 10.8f) { b.Hand[far] = Up(far, .9f); Wave(far); } break;
            }
            case Duo.Secret:
            {
                float lean = In(.2f, 2.8f, .4f), fun = In(3.5f, 6.1f, .3f); b.Face = side * (at < 3 ? 46 : 16); b.Rooted = true; b.GoX = side * 7 * lean; b.Roll = side * 6 * lean; b.Lid = 1 - .35f * lean; if (lean > .05f) { b.Hand[near] = Fore(near, 17, 25, 63); b.Fist(near, .1f); b.Wrist[near] = new(0, 0, side * 30); } b.Sway = 5 * lean * MathF.Sin(at * 20); if (At(.25f)) Say("ПСС...", .9f); if (Each(.45f, 1.1f, 2.7f)) { Say(new string('•', 1 + rnd.Next(5)), .5f); Emit(Sprite.Dots, new(b.X + side * 34, -40, 84), new(side * 6, 0, 8), 14, .8f, Sky); }
                if (at is > 2.8f and < 3.5f) { b.Lid = .7f; b.Smile = 1; } if (fun > .02f) { Laugh(fun); b.Hand[far] = Fore(far, 9, 27, 34); b.Fist(far, .3f); } if (At(3.6f)) Say("ХИ-ХИ-ХИ", 2.2f); break;
            }
            case Duo.Die:
            {
                var die = See(o, new(0, (Renderer.FocusZ - 196) * o.Px)); bool roll = at is > .9f and < 4.3f; b.Face = side * 24; if (At(.1f)) Say("КИДАЙ!", 1.4f); if (at < .9f) { b.Hand[near] = Fore(near, 26, 24, 52 + 5 * MathF.Sin(at * 12)); b.Point(near); } if (at is > .9f and < 2.3f) { b.LookAt = die; b.Big = 1.15f; for (int s = 0; s < 2; s++) { b.Hand[s] = Fore(s, 6, 27, 47 + 1.2f * MathF.Sin(at * 23 + s)); b.Fist(s, .7f); } } if (o.Value > 0) flavour = o.Value; int v = at > 2.25f ? flavour : 0; if (At(.9f)) flavour = 0;
                if (At(2.35f)) { Say(v == 20 ? "20! КРИТ!" : v >= 12 ? $"{v}! УРА!" : v >= 6 ? $"{v}. НЕПЛОХО" : v == 1 ? "1... ОЙ-ОЙ" : $"{v}. БЫВАЕТ", 3.4f); if (v >= 12) { b.Hop(270); Stars(b.TopNow, v == 20 ? 14 : 8, 90, Gold); } } if (at > 2.35f) { b.LookAt = roll && at < 3 ? die : him; if (v >= 12) { Joy(); Hands(In(2.4f, 6.4f)); Fists(0); if (Each(.55f, 2.9f, 5.6f)) b.Hop(170, .04f); if (v == 20) { b.Shape = Eyes.Star; b.Smile = 0; b.Tint = NavBody.Amber; } } else if (v >= 6) { b.Smile = 1; b.Hand[0] = Fore(0, 23, 24, 46); b.Thumb(0); b.Wrist[0] = new(0, 0, -14); } else { b.Lid = .7f; b.Roll = side * 5; b.GoX = side * 6; float pat = In(2.8f, 5.6f); if (pat > .05f) { b.Reach(near, hand + new Vector3(-side * 2, 0, 5 + 3 * MathF.Sin(at * 9)), 12); b.Fist(near, .1f); } if (at > 5.3f) b.Smile = 1; } } break;
            }
        }
    }

    /// <summary>The ball goes from helmet to helmet.</summary>
    private void Passing(float dt, int side, Seen o)
    {
        Vector3 rest = b.Common(new(-1.7f, -32, 40)), mine = b.TopNow + new Vector3(0, -8, BallR * .8f), his = See(o, o.Top, -8) + new Vector3(0, 0, BallR * .8f); var (p, hit, q) = Company.Pass(at, rest, mine, his); b.Face = side * 14; b.Rooted = true; if (At(.1f)) Say("ЛОВИ!", 1.4f); float end = Company.PassAt(Company.Passes) + 1.25f;
        if (hit < 0) { float dip = In(.5f, .95f, .2f); p.Z -= 6 * dip; for (int s = 0; s < 2; s++) { b.Reach(s, p + new Vector3(G(s) * 11, 6, -3), 22); b.Fist(s, .3f); } b.Sink = 2.6f * dip; b.LookAt = See(o, o.Head); }
        else if (hit < Company.Passes) { b.LookAt = p with { Y = -40 }; b.Big = 1.1f; for (int s = 0; s < 2; s++) b.Swing(s, 24 + 12 * MathF.Sin(at * 7 + s)); b.Sink = hit % 2 == 1 && q > .72f ? 2.2f : -.8f; for (int i = 2; i < Company.Passes; i += 2) if (At(Company.PassAt(i))) { b.Bump(-1.9f); b.Whip(R(-80, 80), 60); Emit(Sprite.Star, b.TopNow + new Vector3(R(-8, 8), -40, 4), new(R(-40, 40), 0, 20), 9, .5f, Gold, -60, 3); } for (int i = 1; i <= Company.Passes; i++) if (At(Company.PassAt(i))) Say(i.ToString(), .7f); }
        else { b.LookAt = q < 1 ? p with { Y = -40 } : See(o, o.Head); if (q > .35f) for (int s = 0; s < 2; s++) { b.Reach(s, rest + new Vector3(G(s) * 11, 6, -3), 20); b.Fist(s, .3f); } if (At(end)) { b.Bump(-1.5f); Say("ЕСТЬ!", 1.4f); Stars(p, 7, 70, Gold); } if (q >= 1) { Joy(); b.Roll = 5 * MathF.Sin(at * 6); } }
        PutBall(p, dt, Smooth(0, .25f, at) * (1 - Smooth(8.05f, 8.35f, at)));
    }

    /// <summary>Somebody ran into him.</summary>
    private void Bumped()
    {
        float d = MathF.Exp(-at * 4.5f), way_ = hitFrom.X >= 0 ? 1 : -1; int s = way_ > 0 ? 1 : 0; b.LookAt = Mate is { } m ? See(m, m.Head) : You; b.Roll = way_ * 15 * d * MathF.Cos(at * 9); b.Turn("head", 0, way_ * 9 * d); b.Rooted = at < .9f; for (int i = 0; i < 2; i++) if (at < .8f) b.Swing(i, 46 * In(0, .8f, .12f) + 12 * MathF.Sin(at * 17 + i * 2)); if (at < .8f) { b.Big = 1.22f; b.Lamp = 1.6f; }
        Human(flavour % 2 == 0 ? "hitchest" : "hithead", 0, 1, 1, .62f); if (At(.02f)) { Say((flavour % 5) switch { 0 => "ОЙ!", 1 => "БДЫЩ!", 2 => "ЭЙ!", 3 => "ПАРДОН!", _ => "БАМ!" }, 1.3f); Puffs(40, 4); }
        if (at is > .8f and < 1.9f) { if (flavour % 2 == 0) { b.Hand[1] = new(-31, 0, 74 + 2 * MathF.Sin(at * 13)); b.Lid = .65f; } else { b.Hand[s] = Up(s, .85f); b.Point(s); b.Wrist[s] = new(0, 20 * MathF.Sin(at * 15), 0); b.LidTilt = 10; } } if (at > 1.7f) b.Smile = 1;
    }
    /// <summary>A word for the other one: he claps, warns or wishes good health.</summary>
    private void Cheering()
    {
        var o = Mate; b.LookAt = o is null ? You : See(o, o.Head); int near = o is null || o.At.X > Position.X ? 0 : 1; b.Face = o is null ? null : (near == 0 ? 1 : -1) * 20; float k = In(.1f, 2.3f); if (At(.05f)) Say(cheer, 2.1f);
        if (k > .05f) Human("talk", 0, .8f, .3f); switch (cheer)
        {
            case "БРАВО!" or "ЛОВКО!": Joy(); if (k > .05f) for (int s = 0; s < 2; s++) { b.Hand[s] = Fore(s, 5 + 8 * MathF.Abs(MathF.Sin(at * 13)), 28, 52); b.HandHard[s] = 30; b.Fist(s, 0); } if (At(.3f)) b.Hop(200); break;
            case "ЭЙ! ПУСТИ!": b.Big = 1.2f; b.LidTilt = 6; if (k > .05f) { Hands(k, 0, 20); Fists(.3f + .3f * MathF.Sin(at * 12)); } if (Each(.55f, .1f, 1.9f)) b.Hop(190, .04f); break;
            case "ХА-ХА!": Laugh(k); break; case "ПОТИШЕ!": b.Lid = .6f; for (int s = 0; s < 2; s++) if (k > .05f) { b.Hand[s] = new(G(s) * 21 - 1.7f, -8, 74); b.Fist(s, .1f); } break;
            case "КРИВО!" or "А РОВНО?" or "ЗЕЛЁНЫЙ ЖЕ!" or "ЭТО МНЕ?" or "И ЧТО ТАМ?" or "НАЕЛСЯ?": b.Smile = 1; b.LidTilt = -4; if (k > .05f) { b.Hand[near] = Fore(near, 23, 26, 53 + 3 * MathF.Sin(at * 10)); b.Point(near); } b.Roll = (near == 0 ? 4 : -4) * k; break;
            case "Т-С-С-С": b.Lid = .7f; if (k > .05f) { b.Hand[near] = Fore(near, 4, 31, 60); b.Point(near); } b.Sink = 1.5f * k; break;
            default: b.Smile = 1; if (k > .05f) { b.Hand[near] = Up(near, .8f); Wave(near); } break;
        }
    }
}

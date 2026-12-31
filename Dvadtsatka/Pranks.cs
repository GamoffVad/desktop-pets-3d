using System.Numerics;
namespace Dvadtsatka;

// The robot and Navigator tease the rover: their parts in the scenes of Company.Book that have a C in the cast. The part of the rover is in RoverTogether.cs; all three read the same clock.

internal sealed partial class Brain
{
    private readonly (Vector2 A, Vector2 B, Vector2 Keep)?[] edges = new (Vector2, Vector2, Vector2)?[2]; private bool gone; private float apart;
    /// <summary>After the flight of this step: the straight edges behind which he is hidden, counted for the place where he is now.</summary>
    private void Edges() { for (int i = 0; i < 2; i++) { Pose.Cuts[i] = default; if (edges[i] is not { } e) continue; var n = new Vector2(e.A.Y - e.B.Y, e.B.X - e.A.X); float l = n.Length(); if (l < .01f) continue; n /= l; if (Vector2.Dot(n, e.Keep - e.A) < 0) n = -n; Pose.Cuts[i] = new(n.X, n.Y, -Vector2.Dot(n, (e.A - Position) / Px), 1); } if (gone) Pose.Cuts[0] = new(0, 1, -9999, 1); }

    private void Prank(Duet d, float dt)
    {
        if (Crowd[2] is not { } c || d.B is not null && Crowd[1] is null) { EndScene(); return; } double now = Crew!.Clock(); float t = d.T0 is { } z ? (float)(now - z) : -1; if (t >= d.Length) { EndScene(); return; } duoKind = d.Kind; int s = duoSide = d.Side, f = d.Dir; float u = Px, q = c.Px; var him = c.Where(now); float floor = him.Y + c.Feet; still = Math.Min(still, 20); at = Math.Max(0, t);
        var home = new Vector2(d.Meet + s * d.Gap, floor - 112 * u); lookAt = Kind_(LookTo(ToRobot(him + c.Head)));
        if (t < 0)
        {
            face = (0, .3f, .3f); float far = Vector2.Distance(home, Position), dx = (Position.X - him.X) * s; if (far > 45 * u) { bool high = Position.Y < floor - 119 * q - 60 * u; hasTarget = true; target = Clamp(dx < (high ? .85f * d.Gap : 90 * u) && MathF.Abs(dx) < 3 * d.Gap ? new(high ? him.X + s * d.Gap * 1.1f : Position.X, floor - 119 * q - 100 * u) : dx < 0 ? new(him.X, floor - 119 * q - 100 * u) : home); flyFor = 0; flySpeed = 1.8f; }
            else { hold = home; holdV = default; } d.Ready[0] = far < 9 * u && Velocity.Length() < 60 * u; return;
        }
        hasTarget = false; flySpeed = 1; hold = home; holdV = default; if (duoStep < 0) { duoStep = 0; step = 0; } static Vector2 Mix(Vector2 a, Vector2 b, float k, float high = 0) => Vector2.Lerp(a, b, k) - new Vector2(0, 4 * high * k * (1 - k));
        if (d.Kind is Duo.Feast or Duo.Snow or Duo.Party) hold = Story.Fly(d, c, t, u, Area.T + 74 * u);
        switch (d.Kind)
        {
            case Duo.Stowaway:
            {
                var rim = him + (c.RimA + c.RimB) / 2; var lip = him + (c.LipA + c.LipB) / 2; var tail = him + c.RimB; var above = rim - new Vector2(0, 100 * u); var under = rim + new Vector2(0, 47 * u); if (t < 1.2f) hold = home - new Vector2(s * 10 * u, 0); if (t < 12.7f) free = true;
                if (t is > 1.9f and < 2.75f) hold = Mix(home, above, Smooth(1.9f, 2.7f, t), 10 * u); else if (t is >= 2.75f and < 7.4f) hold = Mix(above, under, Smooth(2.75f, 3.4f, t)); else if (t is >= 7.4f and < 10.55f) { float k = Math.Max(In_(7.5f, 8.6f), In_(9.3f, 10.15f)); hold = Mix(under, Vector2.Lerp((rim + lip) / 2, (tail + him + c.LipB) / 2, .06f) + new Vector2(0, 2 * u), k); } else if (t is >= 10.55f and < 11.5f) hold = Mix(under, rim - new Vector2(0, 52 * u), Smooth(10.6f, 10.8f, t)); else if (t is >= 11.5f and < 12.7f) hold = Mix(rim - new Vector2(0, 52 * u), home, Smooth(11.5f, 12.5f, t), 62 * u);
                if (t is > 2.5f and < 11.8f) edges[0] = (him + c.RimA, him + c.RimB, rim - new Vector2(0, 200)); if (t is > 3 and < 11.4f && c.Lid < .75f) edges[1] = (him + c.LipA, him + c.LipB, tail + new Vector2(0, 40)); gone = t is > 3.5f and < 10.6f && c.Lid < .03f; if (t is > 2.8f and < 11.3f) holdV = c.V; break;
            }
            case Duo.Surf:
            {
                var seat = him + c.Top - new Vector2(0, 85 * u); var end = new Vector2(d.Away + f * 1.25f * d.Gap, floor - 112 * u); float up = Smooth(.2f, 1.15f, t); if (t < 6.22f) { hold = Mix(home, seat, up, 40 * u); holdV = c.V * up; } else hold = Mix(duoSpot, end, Smooth(6.22f, 7.2f, t), 46 * u); if (t < 6.22f) duoSpot = Position; break;
            }
            case Duo.Flag:
            {
                float pull = In_(.7f, 3.02f, .5f) + In_(5.4f, 7.25f, .5f); var tip = him + c.Flag - (Rest(s < 0 ? false : true)); if (pull > .01f) { hold = Mix(home, tip, Math.Min(1, pull)); free = true; } if (t is > 7.25f and < 8.1f) hold = new(d.Meet + s * d.Gap * .86f, floor - 104 * q); break;
            }
            case Duo.Leaf:
            {
                var over = him + (c.RimA + c.RimB) / 2 + new Vector2(s * 40 * u, -62 * u); var show = home - new Vector2(-s * 14 * u, 34 * u); hold = t < 1.15f ? home : t < 2.2f ? Mix(home, over, Smooth(1.15f, 1.9f, t), 14 * u) : t < 6.8f ? Mix(over, show, Smooth(2.25f, 3, t), 10 * u) : t < 7.75f ? Mix(show, over, Smooth(6.85f, 7.6f, t), 12 * u) : Mix(over, home, Smooth(7.85f, 8.7f, t), 8 * u); if (t is > 1.2f and < 8.6f) free = true; break;
            }
            case Duo.Lights: hold = Mix(home, new(home.X, Math.Max(floor - 119 * q - 94 * u, Area.T + 74 * u)), Smooth(0, .7f, t)); break;
            case Duo.Knock:
            {
                float h = Math.Clamp(Smooth(1.55f, 2.1f, t) - Smooth(5.4f, 6, t) + Smooth(6.75f, 7.25f, t) - Smooth(10.9f, 11.7f, t), 0, 1), low = Smooth(.3f, 1, h), peek = Math.Max(In_(3.4f, 4.6f), Smooth(9.8f, 10.4f, t)); int e = t is > 3 and < 8.5f ? -s : s; float y = 112 * u + (57 * q - 41 * u - 112 * u) * low; y += (62 * q + (t > 9 ? 46 : 32) * u - y) * peek * Math.Max(low, t > 9 ? 1 : 0) * (t > 10.9f ? h : 1); hold = new(d.Meet + e * d.Gap * (t > 10.9f ? 1 : .93f) * (1 - h) + (t > 9 ? s : -s) * 13 * q * peek * h, floor - y); free = true;
                if (h > .02f) edges[0] = (new(him.X - 100, floor - 25 * q * low), new(him.X + 100, floor - 25 * q * low), new(him.X, floor - 900)); break;
            }
            case Duo.Toss: hold = home - new Vector2(s * 8 * u, 0); break;
            case Duo.Band: hold = home; break;
            case Duo.Photo: { float k = In_(.5f, 10.6f, 1); hold = Mix(home, new(him.X + s * 17 * q, floor - 60 * q - 60 * u), k, 14 * u); break; }
            case Duo.Train:
            {
                var v = Crowd[1]!; float x = v.Where(now).X + s * (26 * v.Px + 50 * u); hold = new(t < 8.4f ? x : Math.Min(1, (t - 8.4f)) * s * 14 * u + x, floor - 112 * u); if (t < 1.4f) hold = Mix(home, hold.Value, Smooth(.4f, 1.4f, t)); holdV = v.V; if (t is > 7.9f and < 8.15f) hold -= new Vector2(s * 9 * u, 0); break;
            }
        }
        PrankAct(d.Kind, t, Smooth(0, .25f, t) * Smooth(0, .3f, d.Length - t), dt, true); float In_(float a, float b, float soft = .3f) => Smooth(a, a + soft, t) * (1 - Smooth(b - soft, b, t));
    }
    /// <summary>He looks at the rover, but his face stays in the picture.</summary>
    private static Vector2 Kind_(Vector2 v) => new(Math.Clamp(v.X, -36, 36), Math.Clamp(v.Y, -18, 18)); private Vector2 duoSpot; /// <summary>Where the tip of an arm is on the picture, pixels from its middle.</summary>
    private Vector2 Rest(bool right) { var h = Hand(right); return new(h.X * Px, (Renderer.FocusZ - h.Z) * Px); }

    /// <summary>What he does with his arms, head and face.</summary>
    private void PrankAct(Duo kind, float t, float w, float dt, bool live)
    {
        if (kind is Duo.Feast or Duo.Snow or Duo.Party) { if (kind == Duo.Party) PartyAct(t, w, dt, live); else FeastAct(t, w, dt, live); return; }
        var p = Pose; int s = duoSide; bool near = s > 0; float Sin(float hz, float phase = 0) => MathF.Sin((t * hz + phase) * 6.2832f); float In(float a, float z, float soft = .25f) => Smooth(a, a + soft, t) * (1 - Smooth(z - soft, z, t)); float Hit(float a, float fade = 7) => t < a ? 0 : MathF.Exp(-(t - a) * fade); bool Now(float a) => live && t >= a && t - dt < a;
        void Arm(bool right, float up, float forward = 0, float turn = 0) => p.Add(right ? "arm_R" : "arm_L", -forward * w, (right ? up : -up) * w, (right ? turn : -turn) * w); void Head(float nod, float tilt = 0, float turn = 0) => p.Add("head", nod * w, tilt * w, turn * w); void Body(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0) => p.Add("body", nod * w, tilt * w, turn * w, x * w, 0, z * w); void Face(float b, float o, float h) { if (live) face = (b, o, h); } void Look(float x, float y = 2) { if (live) lookAt = new(x, y); }
        void Laugh(float k) { if (k < .01f) return; float j = MathF.Sin(t * 30); Body(0, 4 * j * k, 0, 0, 2 * MathF.Abs(j) * k); Head(-7 * k, -6 * j * k); Arm(true, (28 + 10 * j) * k, 30 * k); Arm(false, (28 - 10 * j) * k, 30 * k); if (k > .3f) Face(0, 0, 1); }
        Vector3 gold = new(1.7f, 1.15f, .35f), blue = new(.4f, 1.3f, 1.8f), amber = new(1.6f, 1.3f, .5f);
        switch (kind)
        {
            case Duo.Stowaway:
            {
                float shh = In(.1f, 1.7f), go = In(1.8f, 3.5f), pop = In(10.6f, 12.4f, .15f), what = In(12.85f, 13.6f); Face(.25f, 0, 0); if (shh > .1f) Look(0, 3); Arm(near, 62 * shh, 92 * shh); Head(6 * shh, -s * 7 * shh); if (Now(.35f)) Sign(Sprite.Dots, 24, blue); Arm(true, 75 * go); Arm(false, 75 * go); Body(8 * go); if (live && go > .5f) thrustWant = .2f;
                if (t is > 7.3f and < 10.6f) { Look(34 * Sin(.8f), 0); Face(0, .8f, 0); } if (t is > 3.4f and < 11.3f && live) thrustWant = .02f; if (pop > .02f) { Arm(true, (132 + 12 * Sin(4)) * pop); Arm(false, (132 - 12 * Sin(4)) * pop); Body(0, 7 * Sin(2.5f) * pop, 0, 0, 6 * pop); Look(-s * 16, 6); Face(0, 0, 1); } if (Now(10.68f)) { Sign(Sprite.Bang, 34, amber); Sparkles(new(0, -30, 120), 14, 110, gold); }
                if (what > .02f) { Face(0, 1, 0); Arm(true, 46 * what, 34 * what); Arm(false, 46 * what, 34 * what); Head(-3 * what, 10 * what); } Laugh(In(13.55f, 14.75f)); break;
            }
            case Duo.Surf:
            {
                float ride = In(1.1f, 6.25f, .2f), fly = Smooth(6.22f, 7.2f, t); Face(0, .4f, t > 1.2f && t < 8 ? 1 : .4f); if (live && ride > .4f) { thrustWant = .05f; Look((t > 1.9f ? duoFar : -s) * 30, 3); } float sway = Sin(.7f) * ride; Arm(true, (84 + 24 * sway) * ride); Arm(false, (84 - 24 * sway) * ride); Body(0, (duoFar * -9 + 7 * sway) * ride, 0, 0, (-3 + 2 * Sin(1.4f)) * ride); Head(0, -8 * sway); if (live && t is > 2.2f and < 6 && step < 5 && t > 2.4f + step * .8f) { step++; Emit(rnd.Next(2) == 0 ? Sprite.Note : Sprite.Notes, new(-duoFar * 40, -20, 146), new(-duoFar * 34, 0, 20), 19, 1.3f, step % 2 == 0 ? blue : gold, 0, .5f); }
                if (fly is > 0 and < 1) { p.Flip = new(0, duoFar * 360 * fly * w, 0); Arm(true, 120); Arm(false, 120); Face(0, 1, 0); } if (Now(6.24f)) Sign(Sprite.Bang, 32, amber); if (Now(7.25f)) { Sparkles(new(0, -20, 30), 9, 80, blue); whip = new(duoFar * 50, 30); } float ask = In(9.3f, 10.8f), sad = In(10.95f, 12, .3f); if (ask > .02f) { Arm(near == duoFar < 0 ? near : !near, 118 * ask + 16 * Sin(2.6f) * ask); Body(0, 0, 0, 0, 5 * MathF.Abs(Sin(1.6f)) * ask); Face(0, 0, 1); } if (Now(9.4f)) Sign(Sprite.Ask, 28, blue); if (sad > .02f) { Head(16 * sad, 0, 12 * Sin(.9f) * sad); Body(5 * sad, 0, 0, 0, -4 * sad); Face(.5f, 0, 0); } Laugh(In(12.05f, 12.95f)); break;
            }
            case Duo.Flag:
            {
                float pull = In(.6f, 3.02f, .4f) + In(5.3f, 7.25f, .4f); Arm(near, 96 * pull, 26 * pull); Body(0, s * 12 * In(1.6f, 3.02f, .7f) + s * 15 * In(6, 7.25f, .7f)); if (live && t < 8.5f && Crowd[2] is { } c) lookAt = Kind_(LookTo(ToRobot(c.Where(Crew!.Clock()) + c.Flag))); Face(0, .35f, pull > .3f ? .7f : 0); Laugh(In(3.2f, 5.2f)); if (Now(3.05f) || Now(7.28f)) whip = new(s * 40, 10); if (Now(7.86f)) { whip = new(s * 70, 25); spin = 360; Sparkles(new(-s * 34, -30, 112), 12, 95, gold); Sign(Sprite.Bang, 32, amber); }
                float hurt = In(7.86f, 9.9f, .2f); if (hurt > .02f) { Arm(near, 128 * hurt, 40 * hurt); Head(8 * hurt, s * 13 * hurt); Body(0, 6 * Sin(1.1f) * hurt); Face(.42f, 0, 0); } Laugh(In(10.1f, 11.5f)); break;
            }
            case Duo.Leaf:
            {
                float dip = In(1.5f, 2.35f, .3f) + In(7.2f, 7.95f, .3f), wave = In(2.9f, 5.2f, .3f), read = In(5.2f, 6.9f, .3f), give = In(8.9f, 10.4f, .3f); Arm(near, 34 * dip + (126 + 15 * Sin(2.6f)) * wave + 74 * read, 46 * dip + 10 * wave + 66 * read); Body(9 * dip, -s * 8 * dip); if (dip > .1f) Look(-s * 26, 14); Face(0, dip > .3f ? .6f : 0, wave > .3f ? 1 : 0); Laugh(In(3, 5.1f) * .7f); if (Now(2.12f)) { Sparkles(new(-s * 40, -40, 60), 6, 60, gold); whip = new(s * 30, 14); }
                if (read > .1f) { Look(-s * 20, 12); Face(.2f, .9f, 0); Head(6 * read, -s * 11 * read * (t > 5.9f ? -1 : 1)); } if (Now(5.55f)) Sign(Sprite.Ask, 30, blue); if (t is > 8.8f and < 10.4f) { Arm(true, 40 * give, 30 * give); Arm(false, 40 * give, 30 * give); Head(0, 9 * give); Face(0, .4f, 0); } if (live && t is > 2.1f and < 7.72f) Paper(Hand(near) + new Vector3(-s * 10, -26, 11), 27, s * (.16f * Sin(1.3f) * (wave + .3f) + (t > 5.8f && t < 6.4f ? 3.14f * Smooth(5.8f, 6.3f, t) : t >= 6.4f ? 3.14f : 0))); Laugh(In(10.3f, 11.2f)); break;
            }
            case Duo.Lights:
            {
                int on = Company.Lamp(t); if (live && on >= 0) p.Tint = new(on == 0 ? new(1.9f, .08f, .04f) : on == 1 ? new(1.75f, .92f, .06f) : new(.12f, 1.75f, .42f), 1); if (live) quiet = true; float red = on == 0 ? 1 : 0, wave = on == 2 ? 1 : 0, all = In(.4f, 7.3f); lampR += (red - lampR) * (1 - MathF.Exp(-dt * 16)); lampG += (wave - lampG) * (1 - MathF.Exp(-dt * 16)); Arm(true, (92 * lampR + (on == 1 ? 130 : 0) + (s > 0 ? 100 + 34 * Sin(2.4f) : 20) * lampG) * all); Arm(false, (92 * lampR + (on == 1 ? 130 : 0) + (s < 0 ? 100 + 34 * Sin(2.4f) : 20) * lampG) * all); Face(0, on == 0 ? .7f : 0, on == 2 ? 1 : 0); if (live && on >= 0 && on != duoLamp) { duoLamp = on; whip = new(R(-14, 14), 18); } if (on < 0) duoLamp = -1;
                Laugh(In(7.25f, 8.9f)); if (t is > 8.9f and < 11.4f) Face(0, .9f, 0); if (Now(10.3f)) Sign(Sprite.Ask, 28, blue); float bye = In(11.6f, 13); Arm(!near, 126 * bye, 20 * bye); break;
            }
            case Duo.Knock:
            {
                bool other = t is > 5 and < 7; bool hand = other ? !near : near; float rap = 0; foreach (float k in new[] { .9f, 1.15f, 1.4f, 6.3f, 6.55f }) rap += Hit(k, 14); float up = In(.5f, 1.65f) + In(5.9f, 6.85f), hee = In(3.4f, 4.7f), found = Smooth(9.8f, 10.2f, t) * (1 - Smooth(10.9f, 11.2f, t)); Arm(hand, (74 - 18 * rap) * up, 34 * up); Body(0, (other ? s : -s) * 6 * up); if (hee > .02f) { Look(0, 6); Face(0, 0, 1); Head(0, 9 * Sin(1.6f) * hee); } else if (up > .1f) { Look(other ? s * 30 : -s * 30, 6); Face(0, .5f, .2f); } if (t is > 1.6f and < 3.3f or > 6.8f and < 9.7f) { Arm(true, 24, 60); Arm(false, 24, 60); } if (live && t is > 1.7f and < 10.9f) thrustWant = .1f;
                foreach (float k in new[] { .9f, 1.15f, 1.4f, 6.3f, 6.55f }) if (Now(k)) Emit(Sprite.Star, new((other ? s : -s) * 46, -40, 74), new((other ? s : -s) * 14, 0, 26), 12, .5f, gold, -40, 3); if (found > .02f) { Look(0, 8); Face(.12f, .5f, .3f); Head(0, -s * 8 * found); Arm(!near, (128 + 20 * Sin(2.4f)) * found); } Laugh(In(11.3f, 12)); break;
            }
            case Duo.Toss:
            {
                var (from, to, q, _) = Company.Toss(t); float have = from == 0 && to == 0 ? 1 : 0, catch_ = to == 0 && q > 0 ? Smooth(.35f, .8f, q) : 0, throw_ = 0; foreach (var x in Company.Throws) if (x.From == 0) throw_ += Smooth(x.At - .28f, x.At - .08f, t) * (1 - Smooth(x.At, x.At + .35f, t)); duoHold += (Math.Max(have, catch_) - duoHold) * (1 - MathF.Exp(-dt * 14)); float h = duoHold, tease = (1 - h) * In(1, 7.4f); Arm(true, 34 * h + 26 * throw_ + (96 + 24 * Sin(2.1f)) * tease, 72 * h); Arm(false, 34 * h + 26 * throw_ + (96 - 24 * Sin(2.1f)) * tease, 72 * h); Body(-6 * throw_, 0, 0, 0, 6 * throw_ - 3 * Hit(2.2f) - 3 * Hit(4.65f)); Face(0, .2f, 1);
                if (live && Crowd[2] is { } c) { var a = t < 8.6f && t > 1.2f && from != to ? 0f : 1; if (a == 0) lookAt = new(-s * (from == 0 ? 10 + 24 * q : 34 - 24 * q), -14 * MathF.Sin(q * MathF.PI)); } float oops = In(8.7f, 9.9f); if (oops > .02f) { Face(0, 1, 0); Arm(true, 40 * oops, 30 * oops); Arm(false, 40 * oops, 30 * oops); } float clap = In(10, 12.5f); if (clap > .02f) { float j = Sin(3.4f); Arm(true, (52 + 16 * j) * clap, 66 * clap); Arm(false, (52 + 16 * j) * clap, 66 * clap); Head(-3 * clap, 6 * Sin(1.1f) * clap); Face(0, 0, 1); } break;
            }
            case Duo.Band:
            {
                float beat = t * 1.8f, b = MathF.Sin(beat * MathF.PI), k = In(1.1f, 8.4f, .3f), j = MathF.Abs(MathF.Cos(beat * MathF.PI)); if (live) quiet = true; Face(0, 0, k > .2f || t > 10.2f ? 1 : 0); bool left = (int)(beat * 2) % 2 == 0; Arm(true, (40 + (left ? 38 : 0)) * k, 62 * k); Arm(false, (40 + (left ? 0 : 38)) * k, 62 * k); Body(5 * j * k, 7 * b * k, 0, 0, 5 * (1 - j) * k); Head((8 * j - 2) * k, -9 * b * k); if (live && k > .5f && (int)beat != (int)(beat - dt * 1.8f) && (int)beat % 2 == 0) Emit(Sprite.Note, new(s * R(38, 56), -20, R(112, 146)), new(s * R(0, 10), 0, 26), R(15, 22), 1.4f, rnd.Next(2) == 0 ? blue : gold, 0, R(-.6f, .6f));
                if (t is > 8.4f and < 9.3f) { Face(0, .8f, 0); Arm(true, 20, 40); Arm(false, 20, 40); } if (Now(9.35f)) { Sign(Sprite.Bang, 30, amber); whip = new(0, 40); Velocity += new Vector2(0, -130) * K; } Laugh(In(9.9f, 12.4f)); if (Now(10.7f)) Sparkles(new(0, -20, 150), 10, 90, gold); break;
            }
            case Duo.Photo:
            {
                float horn = In(1.4f, 9.6f, .4f); Look(0, 4); Face(0, 0, 1); Arm(true, (138 + 9 * Sin(2.2f)) * horn); Arm(false, (138 - 9 * Sin(2.2f)) * horn); Head(0, 8 * Sin(.55f) * horn); if (t is > 8.1f and < 8.8f) { Face(.9f, 0, 0); Head(-8, 14); } if (t is > 5 and < 6.6f) Laugh(In(5.1f, 6.6f)); break;
            }
            case Duo.Train:
            {
                float hold_ = In(.8f, 8.3f, .4f), chug = MathF.Abs(MathF.Sin(t * 7.5f)) * In(1.8f, 7.6f); Arm(near, 58 * hold_, 58 * hold_); Arm(!near, 70 * In(2.4f, 7.5f) + 20 * Sin(2.4f) * In(2.4f, 7.5f)); Body(0, -s * 5 * hold_, 0, 0, 3 * chug); Face(0, 0, 1); if (t is > 1.8f and < 7.6f) Look(duoFar * 32, 2); if (Now(8.1f)) { Sparkles(new(-s * 44, -30, 70), 9, 85, gold); whip = new(-s * 60, 20); Sign(Sprite.Bang, 28, amber); } if (t is > 8.05f and < 9) Face(.3f, .6f, 0); Laugh(In(9.6f, 12.8f)); if (Now(10.2f)) Hearts(2); break;
            }
        }
    }
    private int duoFar = 1, duoLamp = -1; private float lampR, lampG, duoHold;
}

internal sealed partial class NavBrain
{
    /// <summary>He stands on something: how far his ground is lifted, pixels; and a place on the screen he is tied to.</summary>
    private float raise, raised, lifted; private float? stick; private float apart;
    private void Track(float x, float v = 0, float most = 90) { float g = v / Px + Math.Clamp((x - Position.X) / Px * 4.5f, -most, most); glide = MathF.Abs(g) < 1.2f ? 0 : g; }
    private float Hit(float a, float fade = 7) => at < a ? 0 : MathF.Exp(-(at - a) * fade);
    /// <summary>Where he stands in a scene with the rover, seen from it: 1 right, -1 left.</summary>
    private static int SideOf(Duet d) => d.A is null || d.Kind == Duo.Train ? d.Side : -d.Side; private static float PlaceOf(Duet d) => d.Pranks ? d.Meet + SideOf(d) * d.GapB : d.Meet;

    private void Prank(Duet d, float dt)
    {
        if (Crowd[2] is not { } c || d.A is not null && Crowd[0] is null) { EndScene(); return; } double now = Crew!.Clock(); float t = d.T0 is { } z ? (float)(now - z) : -1; if (t >= d.Length) { EndScene(); return; } still = Math.Min(still, 20); idleFor = 0; at = Math.Max(0, t); was = duoWas; duoWas = t < 0 ? -1 : t;
        int s = SideOf(d), f = d.Dir, near = s < 0 ? 0 : 1, far = 1 - near; float q = c.Px, place = PlaceOf(d) - (d.Kind is Duo.Hat or Duo.Sticker ? SideOf(d) * 9 * c.Px * Smooth(.1f, .9f, at) * (1 - Smooth(d.Length - 1.3f, d.Length - .4f, at)) /* a small step closer while he reaches over to the rover, and back at the end */ : 0), floor = Position.Y + raised + Middle * Px; var at_ = c.Where(now); var him = See(c, c.Head); var tail = See(c, c.Tail, -10);
        if (t < 0)
        {
            // the rover is still on its way: he stays on his own side of it and does not leap back and forth
            float room = Company.Reach(c.Shape, s) + 34 * Px, free = at_.X + s * room; if ((Position.X - at_.X) * s > 0 && (free - place) * s > 0 && free > Left && free < Right) { place = free; if (walking && (goalX - place) * s < 0) walking = false; }
            b.LookAt = walking ? new Vector3(b.X + Math.Sign(goalX - Position.X) * 160, -120, 74) : him; if (!walking) { b.Face = -s * 26; if (MathF.Abs(Position.X - place) > 42 * Px) Walk(place, 90); else Track(place); } b.Smile = .6f; d.Ready[1] = !walking && MathF.Abs(Velocity.X) < 12 * Px && MathF.Abs(Position.X - PlaceOf(d)) < 9 * Px; return;
        }
        walking = false; Track(place); b.LookAt = him; b.LookShare = .85f; if (d.Kind is Duo.Feast or Duo.Snow or Duo.Party) { if (d.Kind == Duo.Party) Party(d, s, near, far, Crowd[0]!, c, him); else Feast(d, s, near, far, place, Crowd[0]!, c, him, dt); return; }
        switch (d.Kind)
        {
            case Duo.Taxi:
            {
                var top = at_ + c.Top; float high = Math.Max(0, floor - top.Y), on = Smooth(1.7f, 2.4f, at), end = d.Away + f * d.GapB; if (At(.1f)) Say("ТАКСИ!", 1.3f); if (at < 1.6f) { b.Hand[near] = Up(near, 1); Wave(near); if (At(.2f)) b.Hop(170); b.Smile = 1; }
                if (at is > 1.7f and < 9.3f) { stick = place + (top.X - place) * on; raise = high * Smooth(0, .75f, on) + 30 * Px * 4 * on * (1 - on); glide = c.V.X / Px * on; b.Rooted = true; }
                if (at is > 1.7f and < 2.4f) for (int i = 0; i < 2; i++) { b.Swing(i, 70); b.Foot[i] = new(2, 3, 4); } if (At(2.45f)) { b.Bump(-2.2f); Puffs(30, 4); }
                if (at is > 2.4f and < 7.6f) { b.Face = f * (at < 5 ? 48 : 20); b.LookAt = at is > 5.1f and < 7 ? him : new Vector3(b.X + f * 220, -120, 76); if (at < 5) { b.Hand[f > 0 ? 0 : 1] = Fore(f > 0 ? 0 : 1, 30, 14, 62 + 2 * MathF.Sin(at * 9)); b.Point(f > 0 ? 0 : 1); b.Smile = 1; } } if (At(2.7f)) Say("ВПЕРЁД!", 1.4f); if (At(4.2f)) { Say("БЫСТРЕЕ!", 1.1f); } if (at is > 4.1f and < 5) { b.LidTilt = 8; b.Smile = 0; if (Each(.4f, 4.2f, 5)) b.Bump(-1.4f); } if (at is > 5.4f and < 6.9f) { b.Lid = .55f; b.Smile = 0; for (int i = 0; i < 2; i++) b.Hand[i] = Fore(i, 8, 23, 38); } if (At(6.4f)) Say("ПФ-Ф", 1);
                if (at is > 7.2f and < 9.3f) { float k = In(7.6f, 9.3f, .15f); b.Face = f * 34; b.Roll = -f * 17 * k; b.Big = 1.3f; b.Smile = 0; b.Lamp = 1.7f; for (int i = 0; i < 2; i++) { b.Hand[i] = Up(i, 1) + new Vector3(-f * 9 + 2 * MathF.Sin(at * 23 + i), 0, 7) * k; b.HandHard[i] = 24; b.Fist(i, 0); } b.LookAt = new Vector3(b.X + f * 260, -130, 72); if (At(7.7f)) Say("А-А-А!", 1.7f); }
                if (at is >= 9.3f and < 10.1f) { float k = (at - 9.3f) / .8f; stick = top.X + (end - top.X) * k; raise = high * (1 - k * k) + 34 * Px * 4 * k * (1 - k); b.Roll = f * 40 * MathF.Sin(k * MathF.PI); b.Rooted = true; b.Big = 1.35f; for (int i = 0; i < 2; i++) { b.Swing(i, 90 + 20 * MathF.Sin(at * 26 + i * 2)); b.Foot[i] = new(4, 5 * MathF.Sin(at * 20 + i * 3), 3); } } else if (at >= 10.1f) { Track(end); b.Face = -f * 24; } if (At(10.1f)) { b.Bump(-4); Puffs(60, 8); b.Whip(f * 200, 90); }
                if (at is > 10.1f and < 11.9f) { float k = In(10.1f, 11.9f); b.Shape = Eyes.Spiral; b.Roll = 9 * k * MathF.Sin(at * 5); b.Rooted = true; for (int i = 0; i < 2; i++) b.Swing(i, 30 + 14 * MathF.Sin(at * 6 + i * 2)); } if (At(12)) { Say("ЕЩЁ РАЗ!", 1.4f); b.Hop(230); Stars(b.TopNow, 9, 80, Gold); } if (at is > 11.9f and < 13.4f) { Joy(); b.Shape = Eyes.Star; b.Tint = NavBody.Amber; Hands(.95f); Fists(0); if (Each(.45f, 12.3f, 13.2f)) b.Hop(170, .04f); } if (at > 13.5f) { b.Lid = .7f; b.Sink = 1.6f; } if (At(13.9f)) Say("ЭХ...", 1); break;
            }
            case Duo.Hat:
            {
                float aim = In(1.05f, 2.05f, .35f), show = In(.05f, 2.05f, .3f); if (at < 2.15f) { var rest = b.Common(new(-1.7f, -29, 46)); var up = b.Common(new(-1.7f + s * 3, -21, 82)); var p = Vector3.Lerp(rest, up, aim) + new Vector3(0, 0, 9 * Smooth(1.95f, 2.1f, at)); for (int i = 0; i < 2; i++) { b.Reach(i, p + new Vector3(G(i) * 10, 0, 0), 20); b.Fist(i, .35f); } b.Smile = 1; b.Lid = .75f; } Track(place - s * 7 * Px * show); b.Roll = -s * 5 * aim; b.Face = -s * (at < 2.2f ? 22 : 16); if (At(.15f)) Say("ТЕБЕ ПОДАРОК", 1.7f);
                if (at is > 2.7f and < 6.2f) Laugh(In(2.8f, 6.1f)); if (At(2.8f)) Say("ХА-ХА-ХА!", 1.4f); if (At(4.5f)) Say("ТЕБЕ ИДЁТ!", 1.6f); if (at is > 4.4f and < 6) { b.Hand[near] = Fore(near, 24, 26, 48); b.Thumb(near); b.Wrist[near] = new(0, 0, near == 0 ? -14 : 14); } if (at is > 6.3f and < 7.25f) { b.LookAt = new Vector3(him.X * .4f, -60, 128); b.Big = 1.25f; for (int i = 0; i < 2; i++) b.Swing(i, 40); }
                if (At(7.25f)) { b.Bump(-3); b.Whip(s * 120, 90); Puffs(30, 4); Stars(b.TopNow, 6, 70, Gold); } if (at is > 7.25f and < 8.9f) { b.Lid = .5f; b.LookAt = new Vector3(b.X, -60, 130); } if (At(7.45f)) Say("ОЙ", 1.2f); if (at > 7.1f) Track(place - s * 9 * Px); if (at > 9) { float k = In(9, 11.5f); Joy(); b.Face = 6 * MathF.Sin(at * 2); b.LookAt = You; b.Hand[near] = new(G(near) * 25 * k - 1.7f, -12, 40); b.Hand[far] = Up(far, .9f); b.Wrist[far] = new(0, 14 * MathF.Sin(at * 7), 0); b.Fist(far, .2f); } if (At(9.2f)) Say("ЭТО МОДНО!", 1.8f); break;
            }
            case Duo.Spot:
            {
                float close = 15; Track(place - s * close * Px); var chest = See(c, c.Core, -34) + new Vector3(s * 14, 0, -2); b.Face = -s * 34; if (At(.15f)) Say("У ТЕБЯ ПЯТНО", 1.7f); if (at is > .3f and < 2.75f) { b.Reach(near, chest + new Vector3(s * 8 + 1.2f * MathF.Sin(at * 12), 0, 0), 16); b.Point(near); b.Lid = .85f; b.LookAt = chest; b.Roll = -s * 4; }
                if (at is >= 2.75f and < 3.2f) { b.Reach(near, him + new Vector3(s * 5, -6, 0), 38); b.Point(near); b.Smile = 1; } if (At(2.88f)) { Say("БИП!", 1.1f); Stars(him + new Vector3(s * 8, 0, 0), 7, 70, Gold); } if (at is > 3.2f and < 5.9f) Laugh(In(3.2f, 5.6f)); if (At(4.1f)) Say("ПОПАЛСЯ!", 1.4f);
                if (At(5.9f)) Say("И ТУТ ПЯТНО", 1.5f); if (at is > 5.8f and < 7.45f) { b.Reach(near, chest + new Vector3(s * 8 + 1.2f * MathF.Sin(at * 12), 0, -4), 16); b.Point(near); b.Smile = 1; } float wet = In(7.55f, 8.6f, .1f); if (wet > .02f) { b.Lid = .08f; b.Smile = 0; b.Roll = s * 9 * wet; for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 13, 25, 66); b.HandHard[i] = 24; b.Fist(i, 0); } for (int i = 0; i < 2; i++) if (sprites.Count < 44) Emit(Sprite.Puff, b.EyeNow + new Vector3(R(-10, 12), -30, R(-10, 14)), new(s * R(-10, 60), 0, R(6, 46)), R(3, 6), .5f, Oil, -170); } if (At(7.6f)) Say("БР-Р-Р!", 1.1f);
                if (at is > 8.6f and < 9.3f) { float k = In(8.6f, 9.3f, .12f); b.Turn("head", 0, 0, 24 * MathF.Sin(at * 42) * k); b.Lid = .2f; if (sprites.Count < 40) Emit(Sprite.Puff, b.TopNow + new Vector3(R(-18, 18), -30, R(-20, 2)), new(R(-90, 90), 0, R(0, 50)), R(3, 5), .4f, Oil, -160); } if (At(9.4f)) Say("ОДИН-ОДИН", 1.5f); if (at > 9.3f) { b.Smile = 1; b.Hand[far] = Fore(far, 23, 24, 47); b.Thumb(far); b.Wrist[far] = new(0, 0, far == 0 ? -14 : 14); } break;
            }
            case Duo.Sticker:
            {
                var box = See(c, c.Tail, -44) + new Vector3(0, 0, 3); bool stick_ = at < 2.15f; float to = Smooth(1.45f, 2.05f, at); if (At(.2f)) Say("ТС-С...", 1.4f); if (at < 2.5f) { var rest = b.Common(new(G(near) * 21 - 1.7f, -32, 56)); var p = Vector3.Lerp(rest, box, to); b.Reach(near, p, 20); b.Fist(near, .2f); b.Smile = 1; b.Lid = .75f; b.Face = -s * 30; b.LookAt = at < 1.2f ? You : box; if (stick_) Paper(Sprite.Kick, b.HandNow[near] + new Vector3(0, -8, 5), 25, -.07f); if (at is > .4f and < 1.2f) { b.Hand[far] = Fore(far, 7, 26, 60); b.Point(far); } } Track(place - s * 10 * Px * In(1.2f, 7, .4f));
                if (At(2.2f)) b.Bump(-1); Laugh(In(2.45f, 3.6f)); foreach (float k in new[] { 3.95f, 6.25f }) if (at > k - .4f && at < k + .25f) { b.Reach(near, Vector3.Lerp(b.Common(new(G(near) * 24 - 1.7f, -26, 40)), box, Smooth(k - .22f, k, at)), 38); b.Fist(near, 1); b.LookAt = box; b.Smile = 1; } if (At(3.95f) || At(6.25f)) Stars(box, 6, 60, Gold);
                if (at is > 4.25f and < 5.7f) { b.Face = s * 40; b.LookAt = new Vector3(b.X + s * 130, -110, 118); b.Shape = Eyes.Round; b.Smile = 0; for (int i = 0; i < 2; i++) b.Hand[i] = Fore(i, 9, -14, 34); if (Each(.45f, 4.5f, 5.6f)) Emit(Sprite.Note, b.TopNow + new Vector3(s * 14, -30, -14), new(s * 16, 0, 16), 15, 1.1f, Sky, 0, .4f); } if (At(4.4f)) Say("ФЬЮ-ФЬЮ", 1.2f); Laugh(In(6.5f, 7.7f));
                if (at > 8.3f) Paper(Sprite.Kick, b.Heart + new Vector3(0, -24, 2), 20, .06f); if (At(8.3f)) { b.Bump(-1.6f); Say("ОЙ", 1.1f); } if (at is > 8.3f and < 10.2f) { b.LookAt = at < 9.2f ? b.Heart with { Y = -60 } : him; b.Lid = 1; b.Smile = 0; b.Big = 1.25f; for (int i = 0; i < 2; i++) b.Swing(i, 24); } if (At(10.6f)) { b.Hop(250, .05f); b.Whip(s * 160, 90); Stars(See(c, c.Nose, -44), 8, 80, Gold); } if (at > 10.55f) Track(place + s * 12 * Px); if (At(10.7f)) Say("Э-ЭЙ!", 1); if (at > 11.3f) { Joy(); b.Hand[far] = Up(far, .9f); b.Fist(far, .2f); } break;
            }
            case Duo.Push:
            {
                float stand = at_.X + c.Tail.X + s * 27 * Px; bool first = at is > .8f and < 4.1f, second = at is > 7.8f and < 8.5f; if (At(.12f)) Say("ПОМОГУ!", 1.2f); if (at < .8f) { b.Hand[far] = Up(far, .8f); b.Fist(far, .9f); b.Smile = 1; }
                if (first || second) { float k = first ? In(1.2f, 4.1f, .4f) : 1; Human("push", first ? .8f : 7.8f, .7f, 0); Track(stand, c.V.X); b.Face = f * 58; b.Rooted = true; for (int i = 0; i < 2; i++) { b.Reach(i, tail + new Vector3(s * 5, i == near ? -9 : 9, i == near ? 6 : 0), 24); b.Fist(i, .05f); float p = at * 11 + i * MathF.PI; b.Foot[i] = new(0, 6 * MathF.Sin(p) * k, 2.4f * MathF.Max(0, MathF.Cos(p)) * k); b.FootTilt[i] = new(14 * MathF.Max(0, -MathF.Sin(p)) * k, 0, 0); } b.Pitch = 15 * k + 1.5f * MathF.Sin(at * 17); b.Sink = 2.6f * k; b.Lid = .45f; b.LidTilt = 8; b.LookAt = tail; b.Lamp = 1.4f; if (first && Each(.16f, 1.4f, 4)) Emit(Sprite.Puff, new(b.X + s * 14, -10, 4), new(s * R(20, 60), 0, R(3, 12)), R(8, 14), .5f, Dust); }
                if (At(2.4f)) Say("У-У-УФ!", 1.5f); if (at is > 4.1f and < 5.45f) { Track(place + s * 15 * Px); b.Hand[near] = Fore(near, 3, 26, 58); b.Fist(near, .5f); b.Lid = .7f; b.Turn("head", 0, 7); } if (At(4.25f)) Say("ХМ...", 1); if (at is > 5.45f and < 5.8f) { Track(stand - s * 6 * Px, 0, 240); b.Rooted = true; b.Roll = -s * 16; b.LidTilt = 12; b.Swing(near, 60); }
                if (At(5.75f)) { Stars(new(b.X - s * 20, -40, 58), 9, 80, Gold); Say("БАМ!", .8f); b.Whip(s * 200, 40); Puffs(40, 5); } if (at is > 5.8f and < 7.8f) { Track(place); float k = Hit(5.8f, 3); b.Roll = s * 16 * k * MathF.Cos((at - 5.8f) * 8); if (at < 6.6f) { b.Shape = Eyes.Spiral; b.Swing(0, 50 * k); b.Swing(1, 50 * k); } else b.Lid = .8f; } if (At(7.3f)) Say("А-А...", .8f);
                if (at is > 8.5f and < 9.7f) { float k = In(8.5f, 9.7f, .2f); Track(place + f * 26 * Px); b.Rooted = true; b.Roll = f * 30 * k; b.Big = 1.3f; for (int i = 0; i < 2; i++) { b.Swing(i, 70 + 30 * MathF.Sin(at * 22 + i * 3)); b.Foot[i] = new(3, 6 * MathF.Sin(at * 18 + i * 3), 2); } } if (At(8.55f)) Say("О-О-ОЙ!", 1.2f); if (At(9.65f)) { b.Bump(-2.5f); Puffs(40, 5); }
                if (at > 9.7f) { Track(place + f * 26 * Px); Joy(); b.Face = f * 12; float k = In(10, 12.3f); if (k > .05f) { Hands(.75f * k); Fists(1); b.Hand[near] = new(G(near) * 25 - 1.7f, -10, 38); } } if (At(10.1f)) { Say("ВОТ ТАК!", 1.5f); b.Hop(190); } break;
            }
            case Duo.Race:
            {
                float end = d.Away + s * d.GapB; b.Face = -s * 20; if (At(.12f)) Say("КТО БЫСТРЕЕ?", 1.8f); if (at < 1.9f) { b.Hand[near] = Fore(near, 22, 26, 52 + 3 * MathF.Sin(at * 10)); b.Point(near); b.Smile = 1; } for (int i = 0; i < 3; i++) if (At(2.2f + i * .5f)) { Say((3 - i).ToString(), .45f); b.Bump(-.8f); } if (at is > 2 and < 3.7f) { b.Face = f * 56; b.Sink = 2.6f; b.Pitch = 9; b.LookAt = new Vector3(b.X + f * 220, -110, 66); for (int i = 0; i < 2; i++) { b.Swing(i, 24, i == near ? 30 : -30); b.Fist(i, 1); } b.LidTilt = 9; }
                if (At(3.7f)) { Say("СТАРТ!", 1); Walk(end, 235); Puffs(70, 8); } if (at is > 3.7f and < 6 && MathF.Abs(end - Position.X) > 6 * Px) { if (!walking) Walk(end, 235); b.Face = null; walking = true; b.LookAt = new Vector3(b.X + f * 220, -110, 70); b.Smile = 1; if (Each(.09f, 3.7f, 6)) Emit(Sprite.Puff, new(b.X - f * 14, -10, 5), new(-f * R(20, 60), 0, R(3, 12)), R(8, 16), .5f, Dust); } if (at > 6) Track(end);
                if (At(6.1f)) Say("ЧЕРЕПАХА!", 1.4f); if (at is > 5.9f and < 7.5f) { b.Smile = 1; b.Hand[far] = Up(far, .9f); Wave(far); } if (At(7.6f)) Say("Я ПОСПЛЮ", 1.2f); if (at is > 7.4f and < 8.6f) { b.Lid = .6f; b.Turn("head", -12 * In(7.4f, 8.5f)); b.Hand[near] = Fore(near, 3, 29, 57); b.Fist(near, .1f); b.Shape = at is > 7.8f and < 8.3f ? Eyes.Lens : Eyes.Round; }
                if (at is > 8.6f and < 12.25f) { b.Lid = .04f; b.LookShare = -1; b.Sink = 2.6f + .5f * MathF.Sin(at * 1.7f); b.Turn("head", 13, s * 6); b.Lamp = .4f; b.Face = -s * 14; if (Each(1.05f, 8.9f, 12)) Emit(Sprite.Z, b.TopNow + new Vector3(s * 10, -40, 0), new(s * 7, 0, 15), R(13, 21), 2, Sky, 0, R(-.2f, .2f)); }
                if (at is > 8.8f and < 12.35f) { float dx = Position.X - at_.X, up = Company.Need(new(at_.X + dx * .62f, floor - Middle * Px), Show(0).Shape, at_, c.Shape, 2 * Px); lifted += (up - lifted) * (1 - MathF.Exp(-dt * 12)); up = Math.Max(lifted, Company.Need(new(Position.X, floor - Middle * Px), Show(0).Shape, at_, c.Shape, 0)); raise = up > 1 ? up : 0; if (raise <= 0) raised = Math.Min(raised, 13 * Px); if (up > 30 * Px) { b.Rooted = true; b.Roll = -f * 5 * MathF.Sin(at * 3); } } else lifted = 0; // it carries the sleeper over itself and he does not notice
                if (At(12.35f)) { Say("А? ЧТО?", 1); b.Hop(210); } if (at > 12.3f) { b.Big = 1.25f; b.LookAt = at < 12.75f ? new Vector3(b.X - s * 200, -110, 70) : him; b.Face = at < 12.75f ? -s * 30 : s * 26; if (at > 13) { float k = In(13, 14.9f); for (int i = 0; i < 2; i++) { b.Hand[i] = new(G(i) * 21 - 1.7f, -8, 76); b.HandHard[i] = 20; b.Fist(i, .1f); } b.Roll = 4 * MathF.Sin(at * 7) * k; } } if (At(13.25f)) Say("КАК?!", 1.4f); break;
            }
            case Duo.Banter:
            {
                var (ask, answer) = Company.Talk[d.Seed % Company.Talk.Length]; int way_ = d.Seed / 16 % 3; b.Face = -s * 24; if (At(.15f)) Say(ask, 2); if (ask == "БИ-БИП!" && At(.2f)) b.Whip(200, 60); float k = In(.2f, 2.2f); if (k > .05f) switch (way_) { case 0: b.Hand[near] = Fore(near, 24, 26, 54 + 3 * MathF.Sin(at * 9)); b.Point(near); break; case 1: b.Hand[near] = Up(near, .9f); Wave(near); break; default: Hands(.35f * k); Fists(.1f); b.Roll = -s * 5 * k; break; } b.Smile = at < 2.2f ? .8f : 0; if (at is > 2.4f and < 3.4f) b.Big = 1.1f;
                Human("talk", .2f, .8f, .2f); if (answer is "ДА, ЧАЙНИК?" or "ЭТО ТЫ" or "САМ ТЫ") { if (at is > 2.9f and < 4) { b.Big = 1.3f; b.Hand[near] = Fore(near, 2, 28, 40); b.Point(near); } if (At(3)) Say("Я?!", 1); if (At(4.2f)) Say("ХА-ХА!", 1.3f); if (at > 4.1f) Laugh(In(4.1f, 5.7f)); } else { if (At(3.6f)) Say(d.Seed % 2 == 0 ? "ХИ-ХИ" : "НУ-НУ", 1.4f); if (at > 3.5f) Laugh(In(3.5f, 5.7f)); } break;
            }
            case Duo.Toss:
            {
                Track(place - s * 6 * Px); var (from, to, fly, _) = Company.Toss(at); bool have = from == 1 && to == 1, get = to == 1 && fly > .3f; float wind = 0, away = 0; foreach (var x in Company.Throws) if (x.From == 1) { wind += Smooth(x.At - .3f, x.At - .1f, at) * (1 - Smooth(x.At - .1f, x.At, at)); away += Smooth(x.At - .08f, x.At + .05f, at) * (1 - Smooth(x.At + .15f, x.At + .4f, at)); } var hold = b.Common(new(-1.7f, -28, 45)) + new Vector3(0, 0, -7 * wind + 24 * away); b.Face = -s * 20;
                if (at < 8.7f) { if (have || get || away > .05f) for (int i = 0; i < 2; i++) { b.Reach(i, hold + new Vector3(G(i) * 12, 0, 0), 26); b.Fist(i, .1f); } else { Hands(.85f); Fists(.1f); b.Hand[near] = Up(near, .9f) + new Vector3(0, 0, 4 * MathF.Sin(at * 12)); } b.Smile = 1; b.Sink = 3 * wind; if (from != to) b.LookAt = new Vector3(him.X * (from == 1 ? fly * 1.6f : 1.6f - fly * 1.6f), -50, 74 + 34 * MathF.Sin(fly * MathF.PI)); foreach (var x in Company.Throws) if (x.To == 1 && At(x.At + x.Long)) b.Bump(-1.4f); }
                if (At(.15f)) Say("ЛОВИ!", 1); if (At(2.3f)) Say("МНЕ!", 1); if (At(3.85f)) Say("ХОП!", .9f); if (At(6.2f)) Say("ВЫШЕ!", 1); if (at is > 8.7f and < 10) { b.Big = 1.3f; b.Rooted = true; for (int i = 0; i < 2; i++) b.Hand[i] = Fore(i, 22, 20, 44); } if (At(8.9f)) Say("Э-Э-Э...", 1); if (at > 10) { Joy(); for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 5 + 8 * MathF.Abs(MathF.Sin(at * 13)), 28, 52); b.HandHard[i] = 30; b.Fist(i, 0); } } if (At(10.1f)) { Say("ЛОВКО!", 1.6f); b.Hop(200); } break;
            }
            case Duo.Band:
            {
                float beat = at * 1.8f; b.Lamp = 1 + .7f * MathF.Pow(.5f + .5f * MathF.Sin(beat * 2 * MathF.PI), 3); b.LampTint = ((int)beat % 4) switch { 0 => NavBody.Amber, 1 => NavBody.Pink, 2 => NavBody.Ice, _ => NavBody.Mint }; b.LookAt = You; if (at is > 1.1f and < 8.4f) { b.Rooted = true; b.Play = "dance"; b.Fade = .4f; b.LookShare = -1; b.Smile = 1; if (Each(1.11f, 1.6f, 8)) Notes(); } if (At(1.3f)) Say("ЛЯ-ЛЯ-ЛЯ", 1.9f); if (At(4.2f)) Say("ТЫЦ-ТЫЦ", 1.8f); if (At(6.8f)) Say("О-О-О!", 1.4f);
                if (at is > 8.4f and < 9.3f) { b.Big = 1.15f; b.LookAt = him; for (int i = 0; i < 2; i++) b.Hand[i] = Fore(i, 20, 18, 42); } if (at > 9.3f) { b.LookAt = him; b.Face = -s * 20; } if (at is > 9.5f and < 12.4f) Laugh(In(9.6f, 12.4f)); if (At(9.8f)) Say("ХА-ХА-ХА!", 1.6f); if (at > 11.2f) { b.Hand[far] = Up(far, .9f); Wave(far); } break;
            }
            case Duo.Photo:
            {
                float k = In(1.2f, 9.8f, .4f); Track(place - s * 13 * Px * k); b.LookAt = You with { X = You.X * .3f }; b.Face = -s * 9; if (At(.15f)) Say("ФОТО!", 1.4f); if (at < 1.2f) { b.Hand[near] = Up(near); Wave(near); b.LookAt = him; } if (at > 1.2f) { b.Smile = 1; b.Roll = -s * 6 * k; b.Hand[far] = Up(far, .9f) + new Vector3(0, 0, 2 * MathF.Sin(at * 3)); b.Fist(far, 1); b.Grip[far, 0] = b.Grip[far, 1] = 0; b.Hand[near] = new(G(near) * 24 - 1.7f, -12, 39); } if (At(3.9f)) Say("СЫ-Ы-ЫР!", 1); if (at is > 5.2f and < 6.9f) { Laugh(In(5.2f, 6.9f)); b.LookAt = him; } if (at is > 8.15f and < 8.9f) { b.Lid = .04f; b.Smile = 0; } if (At(9.2f)) Say("Я МОРГНУЛ!", 1.5f); if (at > 9.1f) { b.Big = 1.2f; b.Smile = 0; b.LookAt = him; } break;
            }
            case Duo.Train:
            {
                float stand = at_.X + c.Tail.X + s * 27 * Px, on = Smooth(.5f, 1.3f, at), ride = In(1.2f, 7.9f, .3f); if (at < 8.5f) { stick = place + (stand - place) * on; glide = c.V.X / Px * on; } else Track(place + d.Away - d.Meet); b.Face = f * (at < 8.4f ? 52 : 14); b.LookAt = at is > 1.6f and < 7.8f ? new Vector3(b.X + f * 220, -120, 74) : him; if (at is > .9f and < 8.4f) for (int i = 0; i < 2; i++) { b.Reach(i, tail + new Vector3(s * 5, i == near ? -9 : 9, 5), 24); b.Fist(i, .3f); }
                if (At(.2f)) Say("ТУ-ТУ!", 1.2f); if (at < .9f || at is > 4.5f and < 5.6f) { b.Hand[far] = Up(far, 1) + new Vector3(0, 0, -9 * MathF.Max(0, MathF.Sin(at * 9))); b.Fist(far, 1); } if (At(2.2f)) Say("ЧУХ-ЧУХ", 1.8f); if (At(4.6f)) Say("ТУ-ТУ-У!", 1.4f); if (At(6.4f)) Say("ЧУХ-ЧУХ", 1.2f); b.Smile = at < 7.7f || at > 9.4f ? 1 : 0; b.Sink = 1.4f * ride * MathF.Abs(MathF.Sin(at * 7.5f)); b.Pitch = 4 * ride;
                if (At(7.85f)) { b.Whip(f * 200, 60); b.Bump(-1.6f); Say("ОЙ!", .9f); Stars(new(b.X + f * 20, -40, 60), 7, 75, Gold); } if (At(8.1f)) { b.Whip(f * 160, 60); b.Bump(-1.2f); } b.Roll = f * 15 * Hit(7.85f, 4) * MathF.Cos((at - 7.85f) * 9) + f * 10 * Hit(8.1f, 4); if (at is > 7.85f and < 9) b.Big = 1.25f; if (at > 9.5f) Laugh(In(9.5f, 12.8f)); if (At(9.8f)) Say("ХА-ХА-ХА!", 1.8f); break;
            }
        }
    }
}

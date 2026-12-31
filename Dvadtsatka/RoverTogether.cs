using System.Numerics;
namespace Dvadtsatka;

// How the rover behaves towards the other two: they joke, it stays calm. Who plays what is decided in Company.cs, the parts of the jokers are in Pranks.cs.
internal sealed partial class RoverBrain
{
    private Duet? duet; private float watchFor, noticeCool, hitCool, waitMate, waitCool, duoWas; private bool glanceMate; private Vector2 hitFrom; private string cheer = "";
    private Vector3 See(Seen o, Vector2 part, float y = -40) => From(o.Where(Crew!.Clock()) + part, y);

    public override Seen Show(double now)
    {
        float k = Px, s = MathF.Sin(b.Yaw * .01745f), w = Wide; Bubble B(float dx, float z, float r) => new(dx * k, (Focus - z) * k, r * k); bool grounded = standing && !Dragged; float l = Left, r = Right, mid = b.X - 3 * s; var list = new List<Bubble> { B(mid - (w - 25), 33, 25), B(mid, 33, 26), B(mid + (w - 25), 33, 25), B(b.HeadNow.X, 66, 9) };
        return new() { Id = "rover", When = now, Steps = grounded ? [.. b.WheelNow.Select(p => new Vector4(p.X, p.Y, 7.2f, 0))] : [], At = Position, V = Velocity, Px = k, Wide = w, Shape = [.. list], Head = To(b.HeadNow), Top = To(In(new Vector3(0, 17, 60))), HandL = To(s > 0 ? b.TailNow : b.NoseNow), HandR = To(s > 0 ? b.NoseNow : b.TailNow), State = State, Asleep = Asleep, Dragged = Dragged, Attend = Attend, Stands = standing, Wander = Wander, Mood = Mood, Area = Area, Floor = (l, r),
            Core = To(In(new Vector3(0, 0, 36))), Crown = To(In(new Vector3(0, 17, 60))), Turn = b.Yaw, Flag = To(b.FlagNow), Tail = To(b.TailNow), Nose = To(b.NoseNow), RimA = To(b.Rim[0]), RimB = To(b.Rim[1]), LipA = To(b.Lip[0]), LipB = To(b.Lip[1]), Lid = b.LidNow, Feet = Middle * k,
            Free = scene is null && standing && !Dragged && !Attend && !Asleep && !walking && !petted && lidFor < .7f, Give = Dragged ? new(.02f, .02f) : Attend ? new(.006f, 0) : new(.34f, grounded ? 0 : .5f), Wall = new(Position.X <= l + 1 ? -1 : Position.X >= r - 1 ? 1 : 0, 0) };
    }
    public override void Nudge(Vector2 s) { Position.X += s.X; if (!standing || Dragged) Position.Y += s.Y; else if (!onWindow) Position.X = Math.Clamp(Position.X, Left, Right); }
    public override void Calm() { if (Asleep) Asleep = false; still = 0; Mood = UserMood; moodLeft = 0; EndScene(); walking = false; fidget = null; petted = false; strokes = 0; lidFor = noseFor = aboveFor = 0; }
    public override void Hit(Knock h) { b.Whip(Math.Clamp(-h.From.X * h.Speed * 2, -320, 320), 60); b.Tilt(0, Math.Clamp(h.From.X * h.Speed * 1.1f, -120, 120)); hitFrom = h.From; if (Dragged || h.Speed < 26 || scene == RoverScene.Together) { watchFor = Math.Max(watchFor, 1.4f); return; } F.Bump(h.Speed); Stars(new(b.X - h.From.X * Wide, -44, 34), h.Speed > 90 ? 9 : 5, 75, Gold); if (Asleep) { Wake(); return; } if (hitCool > 0 || Attend || !standing) return; hitCool = 3; walking = false; Begin(RoverScene.Bumped); }

    /// <summary>News about the others. The answer is short and polite.</summary>
    public override void Notice(string what, Seen who)
    {
        if (what.StartsWith("snow:")) { Snowy(what[5..], who); return; }
        if (what == "pass") return; // over the rover one leaps or flies
        if (what.StartsWith("aside:")) { if (!Dragged && !Attend && !Asleep && standing) { watchFor = 14; bool stuck = false; if ((Company.Aside(what, Position.X, (Side + 18) * Px, Left, Right, out _) ?? Company.Aside(what, Position.X, Side * Px, Left, Right, out stuck)) is { } x) { EndScene(); Crew!.Stay(this); Walk(x, Math.Clamp(MathF.Abs(x - Position.X) / Px / 3, 110, 190)); } else if (stuck) Crew!.Stay(this); } return; }
        if (what == "left") { if (!Dragged && !Asleep && standing) Say("НУ ЛАДНО", 1.6f); return; }
        if (what is "begin:dragged" or "begin:Fell" or "begin:Dizzy" or "begin:Bumped" or "begin:Dance" or "begin:Flip" or "begin:Barrel" or "begin:Ball" or "begin:Juggle" or "begin:Balloon") watchFor = Math.Max(watchFor, what is "begin:Dance" or "begin:Juggle" ? 9 : 4);
        if (scene is not null || Attend || Asleep || Dragged || !standing || walking || petted || noticeCool > 0 || rnd.Next(5) < 2) return; int n = rnd.Next(4);
        cheer = what switch
        {
            "end:Dance" or "end:Twirl" or "end:Flip" or "end:Barrel" or "end:Juggle" or "end:Gym" => n switch { 0 => "НЕПЛОХО", 1 => "7 ИЗ 10", 2 => "ПОСТАРАЛСЯ", _ => "ВИДЕЛ" }, "end:Sneeze" => "НЕ БОЛЕЙ", "begin:Dizzy" => "ПОСТОЙ", "begin:dragged" => "УВОЗЯТ", "end:dragged" => "ВЕРНУЛИ", "begin:asleep" => "ТИХИЙ ЧАС", "end:Race" or "end:Course" => "КУДА СПЕШИМ?",
            "end:Together" => n switch { 0 => "ДЕТСКИЙ САД", 1 => "МИЛО", 2 => "ШУМНО", _ => "НАИГРАЛИСЬ?" }, _ => ""
        };
        if (cheer == "") return; noticeCool = 14; watchFor = 3; Begin(RoverScene.Cheer);
    }
    private void Social(float dt)
    {
        watchFor -= dt; noticeCool -= dt; hitCool -= dt; waitCool -= dt; if (scene == RoverScene.Together || Dragged || Attend || !standing || Crew?.Of(this) is not { Over: false } d || d == duet) return; if (Asleep) { Asleep = false; still = 0; } petted = false; lidFor = noseFor = aboveFor = 0; Begin(RoverScene.Together); if (scene == RoverScene.Together) { duet = d; duoWas = -1; if (MathF.Abs(d.Meet - Position.X) > 14 * Px) Walk(d.Meet, Math.Clamp(MathF.Abs(d.Meet - Position.X) / Px / 6, 90, 190)); }
    }
    /// <summary>Somebody stands in the way: it asks and waits. The robot goes up, Navigator leaps over to the other side; when nobody can, it stays where it is.</summary>
    private bool Blocked(int dir, float dt)
    {
        if (scene is not null && (scene != RoverScene.Together || duet is not { T0: null })) { waitMate = 0; return false; }
        for (int i = 0; i < 2; i++)
        {
            if (Crowd[i] is not { } m || m.Area != Area) continue; float dx = (m.At.X - Position.X) * dir, touch = Company.Reach(m.Shape, -dir) + Company.Reach(Show(0).Shape, dir), way = (goalX - Position.X) * dir; if (Crew!.Partner(this, i)) touch -= 15 * Px; if (m.Leaps && MathF.Abs(dx) < touch * 1.6f) return true; if (dx < 0 || dx > touch + 44 * Px || way < dx - touch || m.At.Y + 20 * m.Px < Position.Y - 62 * Px - 40 * m.Px) continue;
            if (waitMate == 0 && waitCool < 0) { waitCool = 8; Say("ПОЗВОЛЬТЕ", 1.8f); b.Blink(); watchFor = 2.4f; } if ((askIn -= dt) < 0) { askIn = .5f; Crew!.Ask(this, i, "pass"); } if ((waitMate += dt) > 6 && scene is null) { waitMate = 0; walking = false; } return true;
        }
        waitMate = 0; return false;
    }
    private float askIn;

    /// <summary>The middle of the side of the box that is turned to the user, near the tail. seen: 1 straight on, 0 edge-on.</summary>
    private Vector3 Side_(out float seen) { var a = In(new Vector3(27.5f, 29, 40)); var c = In(new Vector3(-27.5f, 29, 40)); seen = Math.Clamp(MathF.Abs(a.Y - c.Y) / 55, 0, 1); var p = a.Y < c.Y ? a : c; return p with { Y = p.Y - 6 }; }
    // ================================================================ the common scenes
    /// <summary>Drives to a place on the screen that moves with v pixels a second.</summary>
    private void Track(float x, float v = 0) { float g = v / Px + Math.Clamp((x - Position.X) / Px * 4, -70, 70); glide = MathF.Abs(g) < 1.2f ? 0 : g; }
    /// <summary>A ride between two moments. Hard: at full speed until the brakes bite.</summary>
    private void Drive(float t0, float t1, float from, float to, bool hard = false)
    {
        float len = t1 - t0, s = Math.Clamp((at - t0) / len, 0, 1), k, v; if (!hard) { k = s * s * (3 - 2 * s); v = 6 * s * (1 - s) / len; } else { const float a = .28f, c = 1 / (1 - a / 2); k = s < a ? c * s * s / (2 * a) : c * (s - a / 2); v = s is <= 0 or >= 1 ? 0 : s < a ? c * s / a / len : c / len; }
        Track(from + (to - from) * k, (to - from) * v); if (s is > 0 and < 1) { b.StripMode = Strip.Waves; b.StripPhase = -at * 7; b.Rev = 1.5f; }
    }
    private static float StartYaw(Duet d) => d.Kind switch { Duo.Stowaway or Duo.Leaf or Duo.Sticker => -d.Side * 74, Duo.Knock => -d.Side * 62, Duo.Hat => -d.Side * 60, Duo.Banter => d.Side * 60, Duo.Photo => d.Side * 44, Duo.Flag => -d.Side * 34, Duo.Band => 34, Duo.Surf or Duo.Push or Duo.Train => d.Dir * 76, Duo.Lights => d.Side * 40, Duo.Taxi => d.Dir * 30, Duo.Race => d.Dir * 40, Duo.Spot => d.Side * 60, Duo.Feast or Duo.Snow or Duo.Party => d.Side * 24, _ => d.Side * 38 };

    private void Together(float dt)
    {
        if (duet is not { Over: false } d || Crew is null) { EndScene(); return; } var joker = d.A is not null ? Crowd[0] : Crowd[1]; var second = d.B is not null ? Crowd[1] : null; if (joker is null || d.B is not null && second is null) { EndScene(); return; }
        double now = Crew.Clock(); float t = d.T0 is { } z ? (float)(now - z) : -1; if (t >= d.Length) { EndScene(); return; } still = Math.Min(still, 20); idleFor = 0; at = Math.Max(0, t); was = duoWas; duoWas = t < 0 ? -1 : t; int s = d.Side, f = d.Dir; var him = See(joker, joker.Head); b.LookAt = him; b.Smile = .1f; b.Open = .95f; b.TurnPace = 150;
        if (t < 0) { if (!walking) { b.Unwind(StartYaw(d)); b.Face = StartYaw(d); if (MathF.Abs(Position.X - d.Meet) > 14 * Px) Walk(d.Meet, 90); else Track(d.Meet); } d.Ready[2] = !walking && MathF.Abs(Velocity.X) < 12 * Px && MathF.Abs(Position.X - d.Meet) < 5 * Px && MathF.Abs(b.Yaw - StartYaw(d)) < 8; return; }
        walking = false; Track(d.Meet); b.Face = StartYaw(d);
        if (d.Kind is Duo.Feast or Duo.Snow or Duo.Party) { if (d.Kind == Duo.Party) Party(d, s, joker, second!); else Feast(d, s, joker, second!); return; }
        switch (d.Kind)
        {
            case Duo.Stowaway:
            {   // somebody climbs into the box; it noticed long ago
                bool front = at is > 4.3f and < 6.8f || at > 12.5f, inside = at is > 3.5f and < 11.5f; b.Face = front ? -s * 24 : -s * 76; b.TurnPace = 170; b.Lid = at is > 1.2f and < 3.5f or > 10.6f and < 12.4f ? 1 : at is > 7.4f and < 8.55f ? .29f : at is > 9.25f and < 10.1f ? .34f : 0; b.LidSpeed = at is > 10.5f and < 11.2f ? 22 : at is > 7 and < 10.5f ? 13 : 10;
                b.LookAt = at < 4 ? new Vector3(b.X - s * 200, -120, 72) : at is > 7.9f and < 10.6f ? new Vector3(b.X + s * 120, -120, 80) : front ? You : him; if (inside) { b.Heave = -1.7f; b.Pitch = 1.6f; } if (At(3.5f)) b.Bump(-2.4f); if (At(4.7f)) Say("ТЯЖЕЛО", 1); if (At(5.7f)) Say("СТРАННО", 1.1f); if (at is > 4.5f and < 6.7f) b.Pan = 10 * MathF.Sin(at * 2);
                if (At(8.6f) || At(10.15f)) b.Bump(-.8f); if (at is > 7.4f and < 10.6f) b.Rev = 2.4f; if (At(10.6f)) { b.Bump(1.6f); b.Whip(R(-150, 150), 200); } if (at is > 10.7f and < 12.3f) b.Open = .55f; if (At(11.6f)) b.Bump(1.2f); if (At(12.9f)) Say("Я ЗНАЛ", 1.6f); break;
            }
            case Duo.Surf:
            {
                b.Face = at < 7.3f ? f * 76 : at < 12 ? f * 36 : f * 66; Drive(2, 6.2f, d.Meet, d.Away, true); if (At(1.2f)) b.Bump(-3); b.LookAt = at < 1.9f || at > 6.3f ? him : new Vector3(b.X + f * 250, -120, 60); if (at is > 6.15f and < 7.2f) b.Stop = 1.2f; if (at is > 2 and < 6.2f) { Shine(.22f, RoverBody.Cool, 54); if (Each(.2f, 2.1f, 6.1f)) Emit(Sprite.Puff, new(b.X - f * 40, -20, 6), new(-f * R(20, 60), 0, R(3, 9)), R(9, 15), .5f, Dust); } if (At(6.2f)) for (int i = 0; i < 7; i++) Emit(Sprite.Puff, new(b.X + f * R(10, 45), -24, 5), new(f * R(20, 70), 0, R(3, 10)), R(9, 17), .6f, Dust);
                if (At(8.1f)) Say("НУЖЕН РЕМЕНЬ", 1.8f); if (At(10.7f)) Say("НЕТ", 1.3f); Slow(12); break;
            }
            case Duo.Flag:
            {
                b.Face = at < 3.05f ? -s * 34 : at < 5.2f ? s * 36 : at < 7.3f ? -s * 34 : at < 8.3f ? s * 66 : s * 34; b.TurnPace = 190; float one = at < 3 ? Smooth(1.6f, 2.8f, at) : 0, two = at is > 5.5f and < 7.25f ? Smooth(6.1f, 7.1f, at) : 0; if (at is > 1.5f and < 3 or > 6 and < 7.25f) b.Bend = new(s * (46 * one + 57 * two), 0); b.Roll = s * 2.2f * (one + two); if (at is > 1.7f and < 4 or > 6.1f and < 8) b.LookAt = b.FlagNow; if (at is > 3.1f and < 5.4f) b.Open = .62f;
                if (At(3.7f)) Say("ЭТО АНТЕННА", 1.7f); if (at is > 6.1f and < 7.2f) b.Open = .5f; if (At(8.6f)) Say("БЫВАЕТ", 1.5f); if (at > 8.3f) b.Smile = .45f; Slow(10); break;
            }
            case Duo.Lights:
            {
                int on = Company.Lamp(at); float go = at < 4.05f ? 0 : at < 5.9f ? 13 : at < 6.5f ? 21 : 29; if (at < 8.7f) Track(d.Meet + s * go * Px); else Drive(8.7f, 11.2f, d.Meet + s * 29 * Px, d.Away); b.Face = at < 7.2f ? s * 40 : at < 8.5f ? s * 22 : at < 11.4f ? s * 77 : s * -36; b.TurnPace = 170; b.Stop = on == 0 ? 1.1f : 0; b.LookAt = at is > 8.8f and < 11 ? new Vector3(b.X + s * 240, -110, 70) : him;
                if (on >= 0) { b.StripTint = on == 0 ? RoverBody.Red : on == 1 ? RoverBody.Amber : RoverBody.Mint; b.StripLight = .9f; } if (At(.9f)) Say("КРАСНЫЙ", 1.6f); if (At(4.9f)) Say("ЖДУ", .9f); if (at is > 5.9f and < 7.3f) b.Shape = Mouth.Dots; if (At(7.4f)) Say("НЕИСПРАВЕН", 1.4f); if (at is > 8.4f and < 11.4f) b.Signal = 2; if (At(11.7f)) Say("СПАСИБО", 1.2f); Slow(12.1f); break;
            }
            case Duo.Knock:
            {
                foreach (float k in new[] { .9f, 1.15f, 1.4f, 6.3f, 6.55f }) if (At(k)) { b.Bump(.5f); b.Tilt(0, -(k < 3 ? s : -s) * 26); } b.Face = at < 1.75f ? -s * 62 : at < 4 ? s * 38 : at < 6.8f ? s * 14 : at < 8.2f ? -s * 38 : s * 24; b.TurnPace = 190; b.LookAt = at < 1.7f ? new Vector3(b.X - s * 200, -120, 70) : at < 4 ? new Vector3(b.X + s * 200, -120, 66) : at < 5.9f ? You : at < 8.2f ? new Vector3(b.X - s * 200, -120, 66) : at < 9.6f ? You : him;
                if (At(2.4f)) Say("ДА?", 1.2f); if (At(4.6f)) Say("ПОКАЗАЛОСЬ", 1.4f); if (At(7.2f)) Say("ДА-ДА?", 1); if (at is > 8.3f and < 9.7f) { float k = In(8.3f, 9.7f); b.Rev = .45f + 6 * k; Rings((at - 8.3f) * .8f, 96, .95f * k, 1); b.Shape = Mouth.Dots; b.MouthTint = RoverBody.Sky; b.StripMode = Strip.Dot; b.StripPhase = at * .8f; b.StripTint = RoverBody.Sky; } if (At(9.8f)) Say("ВИЖУ ВАС", 1.5f); Slow(10.4f); break;
            }
            case Duo.Taxi:
            {
                float first = d.Meet + (d.Away - d.Meet) * .1f; if (at < 7.5f) Drive(3, 5, d.Meet, first); else Drive(7.7f, 9.3f, first, d.Away, true); b.Face = at < 1.5f ? f * 30 : at < 5 ? f * 74 : at < 7 ? f * 32 : at < 10.4f ? f * 77 : f * 34; b.TurnPace = 180; b.LookAt = at is > 7.6f and < 9.4f ? new Vector3(b.X + f * 250, -120, 60) : him; if (At(2.45f)) b.Bump(-3.4f); if (at is > 2.45f and < 9.3f) { b.Heave = -1.4f; b.StripTint = new(1.6f, 1.15f, .2f); }
                if (At(.95f)) Say("СВОБОДЕН", 1.1f); if (At(5.3f)) Say("ЭТО МАКСИМУМ", 1.6f); if (at is > 7.15f and < 7.75f) { b.Slip = 190; b.Heave = -2.4f; b.Stop = 1; if (Each(.07f, 7.15f, 7.75f)) Emit(Sprite.Puff, new(b.X - f * R(20, 50), -20, 6), new(-f * R(30, 80), 0, R(4, 16)), R(10, 19), .6f, Dust); } b.Wheelie = 7 * In(7.7f, 8.7f); if (at is > 7.7f and < 9.3f) { b.StripMode = Strip.Rainbow; b.StripPhase = -at * 3; Shine(.35f, RoverBody.Warm, 58); if (Each(.1f, 7.8f, 9.2f)) Emit(Sprite.Puff, new(b.X - f * 46, -20, 6), new(-f * R(30, 80), 0, R(3, 10)), R(9, 16), .5f, Dust); } if (at is > 9.25f and < 10.2f) b.Stop = 1.2f;
                if (At(10.9f)) Say("5 ЗВЁЗД?", 1.7f); if (at is > 12.4f and < 13.2f) { b.Shape = Mouth.Star; b.MouthTint = RoverBody.Warm; } if (At(13.2f)) Say("ЗАВТРА", 1.3f); break;
            }
            case Duo.Hat: Hat(s, joker, him); break;
            case Duo.Spot:
            {
                b.Face = at < 1.4f ? s * 60 : at < 3.1f ? s * 26 : at < 6.2f ? -s * 34 : at < 7.2f ? s * 34 : at < 8.5f ? s * 64 : s * 32; b.TurnPace = 180; b.Nod = -26 * In(1.5f, 2.75f, .25f) + 24 * Hit(2.86f, 3); if (at is > 1.6f and < 2.8f) { b.LookShare = 0; b.Pan = 6 * s; } if (At(1.7f)) Say("ГДЕ?", 1); if (At(2.86f)) { b.Bump(1); b.Whip(s * -120, 90); b.Rev = 5; } if (at is > 2.86f and < 3.4f) b.Rev = 7; if (at is > 3 and < 4.4f) b.Open = .6f; if (At(4.7f)) Say("СМЕШНО", 1.3f); Slow(4.1f);
                if (at is > 6.6f and < 7.4f) b.Open = .5f; if (at is > 7.4f and < 8.35f) { var to = him + new Vector3(0, 0, 4); var from = b.HeadNow + new Vector3(0, -8, 4); for (int i = 0; i < 2; i++) if (sprites.Count < 46) { var v = (to - from) * 2.6f; Emit(Sprite.Puff, from, new(v.X + R(-14, 14), 0, v.Z + 34 + R(-10, 10)), R(3.5f, 6), .42f, Rain, -170); } Beam(from, Vector3.Normalize((to - from) with { Y = 0 }), MathF.Min(66, Flat(to - from)), 5, .55f * In(7.4f, 8.35f, .12f), RoverBody.Sky, .7f); b.Nod = 8; b.Pitch = 1.5f; } if (At(8.8f)) Say("ТЕПЕРЬ НЕТ", 1.6f); if (at > 8.6f) b.Smile = .6f; Slow(9.9f); break;
            }
            case Duo.Leaf:
            {   // the robot pulls a sheet out of the box; there is nothing on it
                b.Face = at is > 3.1f and < 6.7f || at > 8.7f ? s * 34 : -s * 74; b.TurnPace = 175; b.Lid = at is > .5f and < 2.95f or > 7 and < 8.35f ? .92f : 0; b.LidSpeed = 10; b.BayLight = 1.9f; if (At(.3f)) Say("ПОРЯДОК", 1.4f); if (at is > .7f and < 1.7f) { b.LookAt = In(new Vector3(0, 14, 52)); b.Nod = 6; } if (At(2.15f)) { b.Bump(.9f); b.Whip(s * 80, 60); } if (at is > 2.2f and < 3.2f) b.Open = .6f;
                if (At(3.7f)) Say("МОЙ ЛИСТОК", 1.4f); if (At(5.2f)) Say("ОН ПУСТОЙ", 1.6f); if (at is > 5.2f and < 6.6f) { b.Shape = Mouth.Line; b.Smile = .5f; } if (at is > 7.72f and < 8.12f) { float k = (at - 7.72f) / .4f; Paper(Sprite.Leaf, In(new Vector3(0, 17, 74 - 32 * k * k)), 25 * (1 - .35f * k), .5f * MathF.Sin(k * 5)); } if (At(8.35f)) { b.Bump(-1.1f); Stars(In(new Vector3(0, 14, 62)), 5, 45, new(.45f, 1.25f, .85f)); } if (At(9)) Say("СПАСИБО", 1.7f); if (at > 8.9f) b.Smile = .7f; Slow(9.6f); break;
            }
            case Duo.Sticker:
            {   // Navigator sticks a note on it; it gives the note back and does what is written there
                b.Face = at is > 4.3f and < 5.5f || at > 8.35f ? s * 34 : -s * 74; b.TurnPace = 185; float shake = In(7.2f, 7.95f, .12f); var spot = Side_(out float seen); float poke = Hit(3.95f, 5) + Hit(6.25f, 5); b.Pitch = -2.2f * poke; if (At(2.15f)) b.Bump(-.7f); if (At(3.95f) || At(6.25f)) { b.Bump(1.5f); b.Whip(-s * 90, 80); } if (At(4.55f)) Say("КТО ТАМ?", 1.2f); if (at is > 4.3f and < 5.5f) b.Open = .8f; if (At(6.5f)) Say("ТАК...", 1); if (at is > 6.4f and < 7.2f) { b.Pan = -14 * s * In(6.4f, 7.2f); b.Open = .55f; }
                b.Roll = 5 * shake * MathF.Sin(at * 38); if (at is > 2.15f and < 7.8f && seen > .68f) Paper(Sprite.Kick, spot + new Vector3(0, 0, .5f * shake * MathF.Sin(at * 60)), 25, -.07f + .12f * shake * MathF.Sin(at * 44)); if (at is >= 7.8f and < 8.3f) { float k = (at - 7.8f) / .5f; var to = See(joker, joker.Core); Paper(Sprite.Kick, Vector3.Lerp(spot, to, k) + new Vector3(0, 0, 4 * 26 * k * (1 - k)), 25 - 5 * k, s * 6.28f * k); }
                if (At(9.1f)) Say("ПНИ МЕНЯ?", 1.3f); if (at is > 8.6f and < 10.3f) b.LookAt = See(joker, joker.Core); float push = In(10.35f, 10.95f, .2f); if (at > 10.2f) Track(d.Meet + s * 13 * Px * push); if (At(10.55f)) { b.Bump(.8f); b.Whip(-s * 70, 60); } if (At(10.75f)) Say("ПО ПРОСЬБЕ", 1.7f); if (at > 10.6f) b.Smile = .8f; Slow(11.5f); break;
            }
            case Duo.Push:
            {
                float shove = In(1.3f, 4, .4f), again = In(7.9f, 8.5f, .2f); b.Face = at is > 6.3f and < 7.9f ? f * 34 : at > 10.3f ? -f * 36 : f * 76; b.Stop = at < 8.2f ? 1.1f : 0; Drive(8.4f, 10.1f, d.Meet, d.Away); b.Roll = 0; b.Pitch = -(1.6f * shove + 1.4f * again) - .5f * shove * MathF.Sin(at * 17); if (At(5.75f)) { b.Bump(1); b.Tilt(-70, 0); b.Whip(f * 60, 160); } b.LookAt = at is > 8.4f and < 10.2f ? new Vector3(b.X + f * 240, -110, 60) : at < 6.2f && !(at is > 4.2f and < 5.6f) ? new Vector3(b.X + f * 160, -200, 66) : him; if (at is > 2 and < 4) b.Open = .7f;
                if (At(6.5f)) Say("ЭТО ТОРМОЗ", 1.4f); if (At(8.2f)) { b.Bump(.8f); b.Blink(); } if (At(10.8f)) Say("СПАСИБО", 1.4f); Slow(11.3f); break;
            }
            case Duo.Race:
            {
                float home = d.Away + 2.15f * s * d.GapB; Drive(4, 12, d.Meet, home); b.Face = at < 2 ? f * 40 : at < 12.1f ? f * 77 : -f * 38; b.LookAt = at < 3.9f || at > 9.2f ? him : new Vector3(b.X + f * 240, -120, 62); if (At(1.2f)) Say("НУ ДАВАЙ", 1.2f); if (at is > 3.9f and < 12) Shine(.14f, RoverBody.Cool, 50); if (at is > 9 and < 11.4f) { b.Rev = .1f; b.StripLight = .15f; b.StripMode = Strip.Steady; } /* quietly past the one who sleeps */ if (At(12.3f)) Say("ПЕРВЫЙ", 1.3f); b.Sway = 26 * In(12.2f, 14, .3f) * MathF.Sin(at * 10.5f); if (at > 12.2f) b.Smile = .5f; if (At(13.75f)) Say("ТИШЕ ЕДЕШЬ", 1.2f); break;
            }
            case Duo.Banter:
            {
                var (_, answer) = Company.Talk[d.Seed % Company.Talk.Length]; if (at is > 1 and < 2) { b.Pan = 0; b.Open = .8f; } b.Face = at < 2 ? s * 60 : at < 4.3f ? s * 30 : -s * 46; Slow(1.05f); if (At(2.3f)) Say(answer, 2); if (answer == "УЛЫБАЮСЬ") b.Smile = 0; if (at > 4.3f) b.Smile = .3f; b.LookAt = at is > 3.2f and < 4.3f ? You : him; break;
            }
            case Duo.Toss: Parcel(s, joker, second!); break;
            case Duo.Band:
            {
                float beat = at * 1.8f, k = In(.6f, 8.4f, .4f), hit = MathF.Exp(-(beat % 1) * 5) * k; b.Face = at < 9.2f ? 34 * MathF.Cos(beat * MathF.PI / 4) + 30 * k * MathF.Sin(beat * MathF.PI / 4) : 16; b.Lid = .16f * hit; b.LidSpeed = 24; b.Heave = -1.7f * hit; b.Rev = 1.8f; b.StripMode = Strip.Fill; b.StripPhase = beat % 1; b.Signal = 0; b.Sway = 22 * k * MathF.Sin(beat * MathF.PI); b.Gape = hit; b.LookAt = You; if (At(.2f)) Say("И РАЗ", 1); if (at is > 1.2f and < 8.3f) { b.Shape = Mouth.Music; if (Each(1.11f, 1.2f, 8.2f)) Note(R(-10, 10)); b.Tint = (int)beat % 4 == 0 ? RoverBody.Warm : RoverBody.Cool; }
                if (at is > 8.4f and < 9.2f) b.Shape = Mouth.Dots; if (At(9.3f)) { Say("ТУ", 1); b.Gape = 1; b.Bump(1); b.Whip(80, 80); Note(); } if (at is > 9.3f and < 9.9f) b.Lid = .35f; if (At(10.6f)) Say("ФИНАЛ", 1.5f); Slow(11.2f); break;
            }
            case Duo.Photo:
            {
                b.LookAt = You with { X = You.X * .3f }; b.Face = at < 1 ? s * 44 : at < 5.2f ? 6 : at < 6.9f ? s * 32 : at < 9 ? -s * 38 : at < 10.4f ? 8 : s * 60; if (At(2.2f)) Say("3", .7f); if (At(3)) Say("2", .7f); if (At(3.8f)) Say("1", .7f); Flash(4.7f); if (at is > 4.55f and < 5.1f) { b.Blinks = false; b.Open = .03f; } if (At(5.4f)) Say("Я МОРГНУЛ", 1.5f); if (At(7.2f)) Say("ЕЩЁ РАЗ", .9f); Flash(8.4f); if (at is > 7.6f and < 9) { b.Blinks = false; b.Open = 1.06f; b.Smile = .8f; } if (At(9.1f)) Say("ХОРОШО", 1.2f); break;
            }
            case Duo.Train:
            {
                Drive(1.7f, 7.6f, d.Meet, d.Away, true); b.Face = at < 8.5f ? f * 77 : -f * 36; b.LookAt = at < 1.6f || at > 8 ? him : new Vector3(b.X + f * 240, -120, 60); if (at is > 1.7f and < 7.6f) { if (Each(.42f, 1.8f, 7.5f)) { Emit(Sprite.Puff, b.HeadNow + new Vector3(-f * 10, -10, 8), new(-f * R(26, 40), 0, R(20, 30)), R(15, 22), 1.1f, White); b.Bump(.45f); } Shine(.3f, RoverBody.Warm, 56); } if (at is > 7.55f and < 8.4f) b.Stop = 1.2f; foreach (float k in new[] { 7.85f, 8.1f }) if (At(k)) { b.Tilt(-46, 0); b.Whip(f * 80, 120); } if (At(9)) Say("КОНЕЧНАЯ", 1.6f); if (at is > 9 and < 11) b.Signal = 2; Slow(10.9f); if (At(11.5f)) Say("ВСЕ ЦЕЛЫ?", 1.3f); break;
            }
        }
    }
    /// <summary>The flash of a camera: everything white for a moment.</summary>
    private void Flash(float t) { if (at < t || at > t + .9f) return; float k = MathF.Exp(-(at - t) * 7); Disc(Ray.Glare, new(b.X, -90, 86), 92, 1.7f * k, 0, new(1.5f, 1.5f, 1.45f)); Disc(Ray.Glare, new(b.X, -92, 128), 30, 2.2f * MathF.Exp(-(at - t) * 12), 0, new(1.6f, 1.6f, 1.6f)); }

    /// <summary>A traffic cone goes onto the lidar, and comes back.</summary>
    private void Hat(int s, Seen o, Vector3 him)
    {
        var hands = (See(o, o.HandL, -46) + See(o, o.HandR, -46)) / 2 + new Vector3(0, 0, -9); var crown = b.HeadNow + new Vector3(0, 0, 3.5f); var up = new Vector3(MathF.Sin(o.Lean * .01745f), 0, MathF.Cos(o.Lean * .01745f)); var his = See(o, o.Top, -30) - 4 * up; float big = Smooth(.1f, .5f, at) * (1 - Smooth(10.9f, 11.3f, at)); Vector3 p; float roll = 0; bool on = at is > 2.6f and < 6.3f;
        if (at < 2) p = hands; else if (at < 2.6f) { float k = (at - 2) / .6f; p = Arc(hands, crown, k, 16); roll = s * 22 * MathF.Sin(k * 3.14f); } else if (at < 6.3f) { p = crown; roll = 7 * s * Hit(2.6f, 3) * MathF.Cos(at * 20) + 1.5f * MathF.Sin(at * 1.3f); } else if (at < 7.25f) { float k = (at - 6.3f) / .95f; p = Arc(crown, his, k, 26); roll = s * 360 * Smooth(0, 1, k) + o.Lean * k; } else { p = his; roll = o.Lean + 9 * Hit(7.25f, 3) * MathF.Cos(at * 20); }
        b.Face = at < 2.7f ? -s * 60 : at < 4.6f ? -s * 32 : at < 6.4f ? s * (74 * Smooth(4.6f, 5.8f, at) - 32) : at < 9.8f ? s * 34 : -s * 64; Put("cone", p, big, 0, roll); b.LookAt = on ? new Vector3(b.X, -300, 60) : him; if (on) { b.Rev = 0; b.Nod = -7; b.Open = .7f; } if (At(2.6f)) { b.Bump(-1.2f); b.Whip(s * -60, 60); } if (At(3)) Say("ТЕМНО", 1.5f); if (at is > 4.6f and < 5.9f) { b.Pan = 26 * MathF.Sin((at - 4.6f) * 4.8f); b.Pitch = 0; } Slow(5);
        if (at is > 5.8f and < 6.3f) b.Heave = -3.4f; if (At(6.28f)) { b.Hop(150); b.Bump(2); } if (at is > 6.25f and < 6.9f) { b.Lid = .5f; b.LidSpeed = 24; b.Nod = 24; } if (at > 7.2f) b.Smile = .7f; if (At(7.9f)) Say("КРАСИВО", 1.6f); Slow(9.7f);
    }
    /// <summary>They throw its parcel to each other over its head, until it has enough and opens the lid.</summary>
    private void Parcel(int s, Seen r, Seen v)
    {
        Vector3 Held(Seen o) => (See(o, o.HandL, -34) + See(o, o.HandR, -34)) / 2 + new Vector3(0, 0, o == r ? 3 : 5); var (from, to, q, high) = Company.Toss(at); var a = Held(from == 0 ? r : v); var z = to == 2 ? In(new Vector3(0, 15, 33)) : Held(to == 0 ? r : v); var p = Arc(a, z, q, high); if (to == 2 && q > 0) { var over = Arc(a, z, Math.Min(1, q * 1.2f), high); p.X = over.X; p.Y = over.Y; } /* the last way goes straight down into the box */ float big = Smooth(.1f, .5f, at); bool mine = from == 2 && to == 2; if (mine) p = In(new Vector3(0, 15, 33 + 4 * Hit(8.65f, 5)));
        if (!mine || b.LidNow > .02f) Put("box", p, big, mine || to == 2 && q > .7f ? b.Yaw : -20 + at * 14, q > 0 ? s * (from == 0 ? -1 : 1) * 24 * MathF.Sin(q * 6.28f) : 0); b.LookAt = mine ? You : p; b.Rev = 1.2f; bool side = at is > 6.3f and < 9.3f; b.Face = side ? -s * 74 : at > 9 ? -s * 28 : Math.Clamp(p.X * .55f, -42, 42); b.TurnPace = 190; b.Lid = at is > 7.3f and < 8.85f ? 1 : 0; b.LidSpeed = 15; b.Heave = side && at > 7.6f && !mine ? 1.5f : 0;
        if (At(.7f)) Say("МОЯ ПОСЫЛКА", 1.7f); if (At(3)) Say("ХРУПКОЕ!", 1.3f); if (At(4.9f)) Say("ОТДАЙТЕ", 1.2f); if (at is > 5.6f and < 6.4f) b.Open = .5f; if (At(8.65f)) { b.Bump(-2.8f); b.Whip(s * 90, 120); Stars(b.BayNow with { Z = 62 }, 7, 70, Gold); } if (At(9.75f)) Say("ДОСТАВЛЕНО", 1.7f); if (at > 9.5f) { b.Smile = .7f; b.StripTint = RoverBody.Mint; b.StripMode = Strip.Fill; b.StripPhase = Smooth(9.5f, 10.4f, at); } Slow(11.4f);
    }

    /// <summary>Somebody ran into it.</summary>
    private void Bumped() { b.Face = Math.Clamp(-hitFrom.X * 3, -1, 1) * (at < 1.8f ? 38 : 68); b.LookAt = Mate is { } m ? See(m, m.Head) : You; if (at < .5f) b.Open = 1.05f; if (At(.35f)) Say((flavour % 4) switch { 0 => "БЫВАЕТ", 1 => "ВНИМАТЕЛЬНЕЙ", 2 => "Я ТУТ СТОЮ", _ => "НЕ СПЕШИ" }, 1.5f); Slow(1.2f); }
    private void Cheering() { var o = Mate; b.LookAt = o is null ? You : See(o, o.Head); b.Face = (o is null || o.At.X > Position.X ? 1 : -1) * (at < 2.1f ? 36 : 70); if (At(.05f)) Say(cheer, 2.1f); if (cheer == "ТИХИЙ ЧАС") { b.Light = .5f; b.StripLight = .1f; b.Rev = .15f; } Slow(1.3f); }
}

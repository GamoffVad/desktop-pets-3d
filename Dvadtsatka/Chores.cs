using System.Numerics;
namespace Dvadtsatka;

/// <summary>What the rover does with notes: it takes them into its box, brings them when their time has come, asks about forgotten ones.</summary>
internal sealed partial class RoverBrain
{
    private Action? moment; private bool serving, calls, fan; private Vector2 workAt; private float letAt;
    public override Vector2 Source => Position + To(In(new Vector3(0, 17, 46)));
    /// <summary>The mouse is over the lid: a double click there opens the box.</summary>
    public bool OnLid => standing && !Dragged && cur.Z is > 44 and < 100 && MathF.Abs(cur.X - b.X) < Wide + 4;
    private void Tell_() { var m = moment; moment = null; m?.Invoke(); } private string taken = "ПРИНЯТО";
    public override void Work(Chore c, Vector2? at_, Action? ready)
    {
        if (c == Chore.Release) { if (serving) { serving = false; letAt = at; } calls = false; return; } if (c == Chore.Cheer) { cheer = "ВСЁ ГОТОВО"; if (!Dragged && standing) { Rouse(); Begin(RoverScene.Cheer); Hearts(2); } return; }
        if (c is Chore.Had or Chore.Miss) { if (Dragged || !standing) return; Rouse(); Say(c == Chore.Had ? "УЖЕ ЕСТЬ" : "НЕ ПОНЯЛ", 2.2f); if (c == Chore.Miss) Sign(Sprite.Ask, RoverBody.Mint); else b.Bump(-1); return; } taken = c == Chore.Got ? "В ЛЮБИМОЕ" : "ПРИНЯТО"; if (c == Chore.Got) c = Chore.Take;
        if (c is not (Chore.Take or Chore.Bring or Chore.Soon or Chore.Found or Chore.Open or Chore.Offer or Chore.Fan)) return; if (Dragged || !standing) { ready?.Invoke(); return; } Rouse();
        if (scene is not null) EndScene(); moment = ready; workAt = at_ ?? Position; serving = c is Chore.Bring or Chore.Open or Chore.Offer or Chore.Fan; fan = c == Chore.Fan; calls |= c == Chore.Bring; letAt = 1000; Begin(c switch { Chore.Take => RoverScene.Take, Chore.Bring => RoverScene.Bring, Chore.Soon => RoverScene.Soon, Chore.Found => RoverScene.Found, Chore.Offer => RoverScene.Offer, _ => RoverScene.Chest });
    }
    private void Rouse() { still = 0; idleFor = 0; if (Asleep) { Asleep = false; Mood = UserMood; } }

    /// <summary>A card flies in: the lid goes up at once and shuts behind it.</summary>
    private void Taking()
    {
        float open = 1 - Smooth(.52f, .64f, at); b.Face = at < .9f ? b.Yaw : way * 20; b.TurnPace = 120; b.Lid = .9f * open; b.LidSpeed = at < .5f ? 30 : 22; b.StripTint = RoverBody.Mint; b.StripLight = 1; b.BayLight = 1 + 2.2f * Smooth(.05f, .4f, at) * open; b.LookAt = at < .6f ? In(new Vector3(0, 10, 100)) : You; b.Smile = .55f;
        if (At(.55f)) { b.Bump(-1.6f); b.Whip(60); Stars(In(new Vector3(0, 14, 62)), 7, 55, new(.45f, 1.25f, .85f)); Say(taken, 1.7f); } b.Shape = at is > .6f and < 2 ? Mouth.Check : Mouth.None; b.MouthTint = RoverBody.Mint; Slow(1.7f);
    }
    /// <summary>It is time: it drives up to the person, opens the lid and lets the card out. The flag blinks until somebody answers.</summary>
    private void Bringing()
    {
        if (At(.02f)) { float d = workAt.X - Position.X; b.Bump(1.4f); Say("ПОРА!", 1.6f); goal = Position.X; if (Wander && MathF.Abs(d) > 300 * Px) goal = Math.Clamp(workAt.X - MathF.Sign(d) * 190 * Px, Left, Right); if (MathF.Abs(goal - Position.X) > 60 * Px) { way = MathF.Sign(goal - Position.X); Walk(goal, 200); } }
        b.Sway = 26 * MathF.Sin(at * 12) * (1 - Smooth(5, 7, at)); if (arrived < 0) { b.StripTint = RoverBody.Amber; if (!walking && at > .4f || at > 3.2f) { walking = false; arrived = at; } return; }
        float t = at - arrived, shut = Smooth(letAt, letAt + .15f, at); Front(24, 190); b.Lid = .88f * Smooth(0, .1f, t) * (1 - shut) * (1 - Smooth(13, 13.2f, t)); b.LidSpeed = shut > 0 ? 16 : 13; b.StripTint = RoverBody.Amber; b.StripMode = Strip.Waves; b.StripPhase = -at * 5; b.StripLight = 1.1f; b.BayLight = 1 + 1.6f * (1 - shut); b.LookAt = t is > .4f and < 1.4f ? In(new Vector3(0, 0, 150)) : You; b.Smile = .5f; if (At(arrived + .3f)) { Say("ПОРА!", 3.4f); b.Bump(-1.2f); Tell_(); } if (At(arrived + 5)) Say("ЖДУ", 2);
    }
    /// <summary>In ten minutes: only the flag, nothing that disturbs.</summary>
    private void Sooning() { Front(26, 90); b.FlagLight = .5f + .5f * MathF.Sin(at * 9); b.Sway = 34 * In(.2f, 2.8f, .4f) * MathF.Sin(at * 9); if (At(.3f)) Say("СКОРО", 2.6f); b.LookAt = at < 1.4f ? b.FlagNow : You; b.Smile = .4f; Slow(2.4f); }
    /// <summary>It looks into the box and finds something that has lain there for a long time.</summary>
    private void Finding()
    {
        Profile(at < .5f ? 36 : at < 3.6f ? 58 : 24, 130); b.Lid = .62f * In(.4f, 3.9f, .4f); b.LidSpeed = 7; b.LookAt = at < 1.5f ? In(new Vector3(0, 14, 52)) : You; b.Nod = 9 * In(.7f, 1.5f, .25f); b.BayLight = 1.8f; if (At(.5f)) Say("ХМ...", 1); if (At(1.6f)) { Say("ЕЩЁ НУЖНО?", 3); b.Bump(.8f); Tell_(); } b.Shape = at is > 1.7f and < 4 ? Mouth.Ask : Mouth.None; Slow(3.9f);
    }
    /// <summary>The person looks into the box: the lid stays up for as long.</summary>
    private void Opening()
    {
        if (serving) still = 0; float shut = Smooth(letAt, letAt + .15f, at); Front(34, 130); b.Lid = .85f * (1 - shut); b.LidSpeed = shut > 0 ? 16 : 10; b.StripTint = RoverBody.Mint; b.StripLight = .9f; b.BayLight = 1.9f * (1 - shut); b.Smile = .4f; b.LookAt = at % 9 is > 5 and < 6.6f ? In(new Vector3(0, 14, 52)) : You; if (At(.2f)) Say(fan ? "ВЫБИРАЙТЕ" : "ЗАМЕТКИ", 2);
    }
    /// <summary>Something is dragged over it: it holds the lid open.</summary>
    private void Offering() { float shut = Smooth(letAt, letAt + .1f, at); Front(22, 120); b.Lid = .85f * (1 - shut); b.LidSpeed = 15; b.StripTint = RoverBody.Mint; b.StripLight = 1; b.BayLight = 1.8f; b.LookAt = cur; if (At(.05f)) Say("КЛАДИТЕ", 20); if (shut > 0 && sayLeft > .3f) sayLeft = .3f; }
    /// <summary>The length of a scene that lasts until it is let go; -1: an ordinary one.</summary>
    private float Lasts(RoverScene s) => s switch { RoverScene.Bring => arrived < 0 ? letAt + .1f : Math.Min(arrived + 14, Math.Max(letAt, arrived + 1.2f) + .8f), RoverScene.Chest => Math.Min(600, letAt + .8f), RoverScene.Offer => Math.Min(40, letAt + .5f), _ => -1 };
}

/// <summary>What Navigator does with notes: he holds the card while one writes, and points at one that waits.</summary>
internal sealed partial class NavBrain
{
    private bool serving, fan, gift; private Vector2 workAt; private float letAt; private int keysWas, palm; private float palmUp = 1; /* which hand holds the fan and how high */ private Vector3 Palm => b.HandNow[palm] + new Vector3(0, -3, 6); public override Vector2 Source { get { var p = fan && scene == NavScene.Hold ? Palm : b.LampNow; return Position + new Vector2(p.X, Middle - p.Z) * Px; } } private Vector3 From(Vector2 s, float y) => new((s.X - Position.X) / Px, y, Middle - (s.Y - Position.Y) / Px);
    public override void Work(Chore c, Vector2? at_, Action? ready)
    {
        if (c == Chore.Release) { if (serving) { serving = false; letAt = at; } return; } if (c is not (Chore.Hold or Chore.Point or Chore.Cheer or Chore.Fan or Chore.Offer or Chore.Got or Chore.Had or Chore.Miss)) return; if (Dragged || !standing) { ready?.Invoke(); return; } still = 0; idleFor = 0; if (Asleep) { Asleep = false; Mood = UserMood; } EndScene(); if (c is Chore.Had or Chore.Miss) { serving = false; Say(c == Chore.Had ? "УЖЕ ЕСТЬ!" : "НЕ ПОНЯЛ", 2.2f); if (c == Chore.Miss) Sign(Sprite.Ask, NavBody.Ice); else b.Hop(170); return; } workAt = at_ ?? Position; serving = c is Chore.Hold or Chore.Fan or Chore.Offer; gift = c == Chore.Offer; fan = c == Chore.Fan || gift; if (c == Chore.Got) Hearts(2); if (fan) { var d = workAt - Position; if (d.Length() < 1) d = new(0, -1); d /= d.Length(); palm = d.X < -.2f ? 1 : 0; palmUp = 1 - .22f * Math.Max(0, d.Y + .3f); } letAt = fan ? 1000 : 99; keysWas = typedAll; if (c is Chore.Cheer or Chore.Got) cheer = c == Chore.Got ? "В ЛЮБИМОЕ!" : "ВСЁ ГОТОВО!"; Begin(c switch { Chore.Hold or Chore.Fan or Chore.Offer => NavScene.Hold, Chore.Point => NavScene.Point, _ => NavScene.Cheer }); ready?.Invoke();
    }
    /// <summary>A small note of light grows over his palm; he writes along, a little with every key of the person.</summary>
    private float written; private void Holding()
    {
        if (fan) { Fanning(); return; }
        if (At(.01f) || at < .02f) written = 0; float on = Smooth(.25f, .7f, at) * (1 - Smooth(letAt, letAt + .3f, at)), hold = Smooth(0, .3f, at) * (1 - Smooth(letAt + .1f, letAt + .4f, at)), push = MathF.Exp(-(time - lastKey) * 10); if (keysWas != typedAll) { written += (typedAll - keysWas) * .028f; keysWas = typedAll; if (typedAll % 14 == 0) b.Bump(-.6f); } if (written > 1.15f) written = .2f;
        var c = b.Common(new(-46.7f, -20, 80)) + new Vector3(0, 0, 1.4f * MathF.Sin(time * 1.7f)); bool rest = time - lastKey > 2.2f, you = rest && at % 5 > 3.2f; if (hold > .05f) { b.Hand[1] = new(-33.7f, -14, 50); b.Fist(1, .28f); b.Wrist[1] = new(-20, 0, 0); float line = Math.Min(4, MathF.Floor(written * 5)), x = written * 5 % 1; b.Hand[0] = rest ? Fore(0, 20, 20, 40) : new(-9.7f - 8 * (1 - x), -31, 57 - line * 2.4f - 1.6f * push); b.HandHard[0] = 20; if (rest) b.Fist(0, .3f); else b.Point(0); }
        Flat_(Ray.Sheet, c, 23 * (.55f + .45f * on), 1.1f * on, Math.Clamp(written, 0, 1), NavBody.Ice, 0, .05f * MathF.Sin(time * 1.1f)); { var palm = b.HandNow[1] + new Vector3(0, -3, 5); var up = c - palm; Beam(palm, Vector3.Normalize(up), up.Length() * 1.1f, 20 * on, .9f * on, NavBody.Ice, .10f, true); }
        b.LookAt = you ? You : c with { Y = -46 }; b.LookShare = .9f; b.LampTint = NavBody.Ice; b.Lamp = 1.2f + .3f * push; b.Roll = 2.5f * hold; b.Smile = you ? 1 : .35f; if (At(.15f)) Say("ПИШИТЕ", 1.8f);
    }
    /// <summary>He holds up the fan: one open palm beside his head, the light goes from it to the cards, and he looks at what the person chooses.</summary>
    private void Fanning()
    {
        if (serving) still = 0; float on = Smooth(.1f, .4f, at) * (1 - Smooth(letAt, letAt + .3f, at)); if (on > .05f) { b.Hand[palm] = Up(palm, palmUp + .02f * MathF.Sin(at * 2.2f), 6); b.HandHard[palm] = 20; b.Fist(palm, .1f); if (palm == 1) b.Wrist[1] = new(0, 0, -70); } b.LookAt = gift ? cur with { Y = -46 } : at % 6 < .9f ? Palm : You; b.Lamp = 1.4f; b.LampTint = NavBody.Ice; b.Smile = .8f; b.Big = gift ? 1.14f : 1.05f; if (At(.1f)) Say(gift ? "ДАВАЙТЕ!" : "ВЫБИРАЙТЕ", gift ? 6 : 2); if (gift && on < .9f && letAt < at && sayLeft > .3f) sayLeft = .3f;
    }
    private void Pointing()
    {
        if (At(.02f)) { float d = workAt.X - Position.X; if (Wander && MathF.Abs(d) > 230 * Px) Walk(workAt.X - MathF.Sign(d) * 110 * Px, 180); Say("ЭЙ!", 1.4f); } if (arrived < 0) { b.LookAt = From(workAt, -60); if (!walking && at > .15f || at > 3.6f) { walking = false; arrived = at; } return; }
        float t = at - arrived, k = Smooth(0, .25f, t) * (1 - Smooth(4.1f, 4.4f, t)); var p = From(workAt, -50); p.X = Math.Clamp(p.X, b.X - 62, b.X + 62); p.Z = Math.Clamp(p.Z, 50, 96); int s = p.X >= b.X - 1.7f ? 0 : 1; if (k > .05f) { b.Reach(s, p + new Vector3(0, 0, 5 * MathF.Max(0, MathF.Sin(t * 8))), 20); b.Point(s); } b.LookAt = t % 2.2f < 1.1f ? From(workAt, -60) : You; b.Big = 1.1f; b.Lamp = 1.6f; b.LampTint = NavBody.Amber; if (At(arrived + .2f)) { b.Hop(230); Say("ЗАМЕТКА!", 3.4f); Sign(Sprite.Bang, Gold, 32); } if (At(arrived + 2.2f)) b.Hop(170); if (t > 3) Joy();
    }
    private float Lasts(NavScene s) => s switch { NavScene.Hold => Math.Min(fan ? 600 : 240, letAt + .45f), NavScene.Point => arrived < 0 ? 99 : arrived + 4.6f, _ => -1 };
}

/// <summary>What the robot does with notes: he waves beside one that waits, throws the die when the person cannot decide, claps when a list is done.</summary>
internal sealed partial class Brain
{
    private Action? moment; private bool toWave, fanned, fanRight; private float waveIn, letAt, fanUp = 150;
    /// <summary>The hand that is up, or the head.</summary>
    public override Vector2 Source { get { if (scene != Scene.Hold && leaving != Scene.Hold) return Head; var h = Hand(fanRight) + new Vector3(fanRight ? -4 : 4, -4, 5); return Position + new Vector2(h.X, Renderer.FocusZ - h.Z) * Px; } }
    public override void Work(Chore c, Vector2? at_, Action? ready)
    {
        if (c == Chore.Release) { if (fanned) { fanned = false; if (scene == Scene.Hold) { fanned = true; letAt = Math.Min(letAt, at); } } return; } if (c is not (Chore.Wave or Chore.Choose or Chore.Cheer or Chore.Fan or Chore.Offer or Chore.Got or Chore.Had or Chore.Miss)) return; if (Dragged) { ready?.Invoke(); return; } still = 0; if (Asleep) { Asleep = false; Mood = UserMood; } switch (c)
        {
            case Chore.Had: fanned = false; Begin(Scene.Yes); break; case Chore.Miss: fanned = false; Begin(Scene.No); Sign(Sprite.Ask, 28, new(.5f, 1.2f, 1.7f)); break;
            case Chore.Fan or Chore.Offer: { DieClock = -1; Pose.Die = 0; DieValue = 0; var d = (at_ ?? Position + new Vector2(0, -100)) - Position; if (d.Length() < 1) d = new(0, -1); d /= d.Length(); fanRight = d.X < -.2f; fanUp = 114 - 8 * d.Y; fanned = true; letAt = 1000; Begin(Scene.Hold); hasTarget = false; ready?.Invoke(); break; }
            case Chore.Choose: moment = ready; DieClock = -1; Roll(); break; case Chore.Cheer or Chore.Got: fanned = false; Feel(Mood.Happy, 5); Begin(Scene.Clap); Sparkles(new(0, 0, 190), 14, 95, new(1.7f, 1.15f, .35f)); break;
            default: EndScene(); toWave = true; waveIn = 5; if (at_ is { } a && Wander) { float s = Position.X < a.X ? -1 : 1; if (a.X + s * 250 * Px > Area.R || a.X + s * 250 * Px < Area.L) s = -s; FlyTo(new(a.X + s * 215 * Px, a.Y - 20 * Px)); flySpeed = 1.5f; } Sign(Sprite.Bang, 32, new(1.6f, 1.3f, .5f)); break;
        }
    }
    private void Waving(float dt) { if (!toWave) return; if (Dragged || Attend || scene is not null) { toWave = false; return; } if ((waveIn -= dt) > 0 && hasTarget) return; toWave = false; flySpeed = 1; hasTarget = false; Feel(Mood.Happy, 4); Begin(Scene.Wave); }
    private void Tell_() { var m = moment; moment = null; m?.Invoke(); }
}

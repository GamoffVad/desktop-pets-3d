using System.Numerics;
namespace Dvadtsatka;

internal enum Mood { Bored, Calm, Happy, Surprised, Sleepy }

/// <summary>Behaviour of the pet, free of windows: positions in screen pixels, one step per frame. The scenes are in Scenes.cs. Tested by --check.</summary>
internal sealed partial class Brain : Mind
{
    public Brain(int seed = 0) => rnd = seed == 0 ? new() : new(seed);
    private readonly Random rnd; public readonly RobotPose Pose = new();
    public int DieValue { get; private set; } public float DieClock { get; private set; } = -1;
    public event Action<int>? Rolled;
    public override bool Lively => Dragged || scene is not null || leaving is not null || DieClock >= 0 || spin > 0 || busy > 0 || Velocity.Length() > 12 || Pose.Emote is not null || Pose.Sprites.Count > 0;

    private Vector2 lastCursor, lookVel, eyeVel, sway, swayVel, lastVel, target, cursorNow; private bool hasTarget, free; private float still, blinkIn = 2, wanderIn = 14, moodLeft, stroke, strokeSign, spin, surpriseCool, flyFor, busy, K = 1, zIn, shake, shakeSign; private float expBlink, expOpen, expHappy; private int strokes, shakes;
    private float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    private static Vector2 Spring(Vector2 x, ref Vector2 v, Vector2 to, float dt, float w) { v += ((to - x) * w * w - 2 * .85f * w * v) * dt; return x + v * dt; }
    internal static readonly Dictionary<string, float> Lengths = new() { ["Bored"] = 4.2f, ["Happy"] = 3f, ["Idle"] = 4f, ["Roll"] = 1.8f, ["Sad"] = 3.8f };

    public void Play(string clip) { F.Chirp(clip switch { "Happy" => "happy", "Sad" => "sad", _ => "calm" }); Pose.Emote = clip; Pose.EmoteTime = 0; }
    public void Feel(Mood m, float seconds) { Mood = m; moodLeft = seconds; }
    public override void SetMood(Mood m) { UserMood = Mood = m; moodLeft = 0; Wake(); EndScene(); if (m == Mood.Happy) Play("Happy"); if (m == Mood.Sleepy) Play("Sad"); if (m == Mood.Bored) Play("Bored"); }
    public override void Wake() { still = 0; if (!Asleep) return; Asleep = false; Feel(Mood.Surprised, 1.4f); Sign(Sprite.Bang, 30, new(1.6f, 1.3f, .5f)); Begin(Scene.Stretch, 1.2f); }
    /// <summary>A click on the robot: a different answer each time.</summary>
    public override void Poke()
    {
        bool was = Asleep; Wake(); if (was) return; EndScene(); F.Do("knock", .22f, 1.4f); Velocity += new Vector2(R(-60, 60), -220) * K;
        switch (rnd.Next(6))
        {
            case 0: spin = 360; Feel(Mood.Surprised, 1.2f); break;
            case 1: Begin(Scene.Flip); Feel(Mood.Happy, 2.5f); break;
            case 2: Begin(Scene.Wave); Feel(Mood.Happy, 2.5f); break;
            case 3: Begin(Scene.Tickle); Feel(Mood.Happy, 2.5f); break;
            case 4: Begin(Scene.Barrel); Feel(Mood.Happy, 2.5f); break;
            default: Feel(Mood.Happy, 2.8f); Play("Happy"); Hearts(3); break;
        }
    }
    public void Roll() { if (DieClock >= 0) return; Wake(); EndScene(); DieClock = 0; DieValue = 0; F.Do("dice", .55f); Pose.DieAt = new(0, 0, 196); Play("Roll"); }
    public void FlyTo(Vector2 p, bool anywhere = false) { target = anywhere ? p : Clamp(p); hasTarget = true; flyFor = 0; }
    public override Vector2 Clamp(Vector2 p) { float w = 78 * Px, up = 72 * Px, down = 108 * Px; return new(Math.Clamp(p.X, Area.L + w, Math.Max(Area.L + w, Area.R - w)), Math.Clamp(p.Y, Area.T + up, Math.Max(Area.T + up, Area.B - down))); }
    public override void Main() => Roll(); public override void Come(Vector2 c) { FlyTo(Clear(Clamp(new(c.X - Size * .4f, c.Y)))); clumsy = false; } public override void Demo(string id) => Demo(Enum.Parse<Scene>(id)); public override string State => scene?.ToString() ?? (Asleep ? "asleep" : "idle"); public override Vector2 Half => new Vector2(66, 82) * Px;
    public override void Listen(bool on) { Attend = on; if (!on) return; Wake(); if (scene is not Scene.Stretch) EndScene(); hasTarget = false; }
    public Vector2 Head => Position + new Vector2(0, (Renderer.HeadAt.Y - .5f) * Size);
    private float Px => Size / Renderer.Span; // pixels in one centimetre of the robot
    private Vector3 ToRobot(Vector2 screen) => new((screen.X - Position.X) / Px, 0, Renderer.FocusZ - (screen.Y - Position.Y) / Px);

    private void Emit(int cell, Vector3 p, Vector3 v, float size, float life, Vector3 colour, float pull = 0, float spin = 0, float turn = 0) { if (Pose.Sprites.Count < 48) Pose.Sprites.Add(new() { Cell = cell, P = p, V = v, Size = size, Life = life, Colour = colour, Pull = pull, Spin = spin, Turn = turn }); }
    private void Paper(Vector3 p, float size, float turn) => Pose.Sprites.Insert(0, new() { Cell = Sprite.Leaf, P = p, Size = size, Turn = turn, Age = 1, Life = 99, Colour = new(1.15f, 1.12f, 1.02f) }); /* for one step */
    private readonly Foley F = new(1); private float spun;
    private void Sign(int cell, float size, Vector3 colour) { if (cell == Sprite.Bang) F.Chirp("wow"); else if (cell == Sprite.Ask) F.Chirp("ask"); Emit(cell, new(44, -30, 172), new(4, 0, 9), size, 1.5f, colour); }
    private void Hearts(int n) { F.Heart(); for (int i = 0; i < n; i++) Emit(Sprite.Heart, new(R(-45, 45), -40, R(140, 170)), new(R(-9, 9), 0, R(18, 32)), R(13, 22), R(1.1f, 1.9f), new(1.5f, .25f, .38f), 0, R(-.5f, .5f), R(-.3f, .3f)); }
    private void Sparkles(Vector3 at, int n, float speed, Vector3 colour) { F.Spark(n); for (int i = 0; i < n; i++) { float a = R(0, 6.28f), life = R(.6f, 1.2f); var v = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * speed * R(.5f, 1); while (life > .2f && (MathF.Abs(at.X + v.X * life) > 165 || at.Z + (v.Z - 35 * life) * life < -75 || at.Z + v.Z * life > 285)) life *= .85f; /* they burn out before the border of the picture */ Emit(Sprite.Star, at, v, R(8, 17), life, colour, -70, R(-4, 4), a); } }

    public override void Step(float dt, Vector2 cursor)
    {
        dt = Math.Min(dt, .05f); var p = Pose; p.Time += dt; K = Size / 480; float k = K; cursorNow = cursor; p.Extra.Clear(); p.Flip = default; p.EyeR = p.EyeL = 1; p.Tint = default; p.Light = default; Array.Clear(p.Cuts); Array.Clear(p.Props); lookAt = null; edges[0] = edges[1] = null; gone = false; Social(dt);
        Vector2 cv = (cursor - lastCursor) / Math.Max(dt, .001f); if (lastCursor == default) cv = default; lastCursor = cursor; float cs = cv.Length(); if (still > 240 && cs > 3 && !Asleep) Begin(Scene.Wave); still = cs > 3 ? 0 : still + dt; busy = cs > 30 ? .8f : Math.Max(0, busy - dt);
        Vector2 d = cursor - Head; float dist = d.Length() / k; surpriseCool -= dt;

        // ---- mood
        if (Asleep) { if (cs > 40 && dist < 420 || Dragged) Wake(); }
        else if (still > 150 && DieClock < 0 && !Dragged) { EndScene(); Asleep = true; Mood = Mood.Sleepy; hasTarget = false; }
        else if (still > 118 && still < 140 && scene is null) Begin(Scene.Nod);
        if (moodLeft > 0 && (moodLeft -= dt) <= 0) Mood = UserMood;
        if (!Asleep && !Dragged)
        {
            // stroking: the mouse goes to and fro over the head
            if (dist < 85) { float s = MathF.Sign(cv.X); if (s != 0 && s != strokeSign && cs > 60) { strokes++; strokeSign = s; stroke = 1.2f; if (strokes > 2) Hearts(1); } if (strokes >= 4 && strokes % 4 == 0) { strokes++; Feel(Mood.Happy, 4); if (scene is null) Begin(Scene.Purr); } }
            if ((stroke -= dt) < 0) strokes = 0;
            // something rushed past the nose
            if (cs > 3800 * k && dist < 190 && surpriseCool < 0 && scene != Scene.Tag) { surpriseCool = 7; Feel(Mood.Surprised, 1.5f); Sign(Sprite.Bang, 32, new(1.6f, 1.3f, .5f)); Velocity -= Vector2.Normalize(d) * 260 * k; }
        }
        // shaken in the hand: it gets dizzy
        if (Dragged) { float s = MathF.Sign(Velocity.X); if (MathF.Abs(Velocity.X) > 900 * k && s != shakeSign) { shakeSign = s; shakes++; shake = .7f; } if ((shake -= dt) < 0) shakes = 0; if (shakes >= 6) dizzy = 4; }
        else if (dizzy > 0 && scene is null) { dizzy = 0; Begin(Scene.Dizzy); }

        if (DieClock < 0) p.Die = 0;
        p.Sprites.RemoveAll(s => s.Life == 99); Waving(dt); Choose(dt, cs);
        thrustWant = -1; quiet = false; RunScene(dt);

        // ---- flight
        if (Dragged) { Velocity = (DragTo - Position) * 14; hasTarget = false; }
        else
        {
            if (Wander && !Attend && !Asleep && DieClock < 0 && scene is null && (wanderIn -= dt) < 0)
            {
                wanderIn = R(22, 55); // mostly along the lower part of the screen, sometimes up
                for (int i = 0; i < 8; i++) { FlyTo(new(R(Area.L, Area.R), rnd.Next(4) == 0 ? R(Area.T, Area.B) : R(Area.B - Size, Area.B))); if ((target - cursor).Length() > Size * .7f && !Covered(target)) break; } target = Clamp(Clear(target)); clumsy = rnd.Next(4) == 0; // now and then he does not look where he flies
            }
            Vector2 want = default;
            if (hasTarget) { var to = target - Position; float l = to.Length(); flyFor += dt; if (l < 12 * k && Velocity.Length() < 70 * k || flyFor > 12) hasTarget = false; else want = to / Math.Max(l, .01f) * Math.Min(420 * k * flySpeed, l * 1.3f * flySpeed); want = Around(want); } if (hold is { } h0) { want = (h0 - Position) * 11; float m0 = 1000 * k; if (want.Length() > m0) want *= m0 / want.Length(); want += holdV; hasTarget = false; }
            Velocity += (want - Velocity) * (1 - MathF.Exp(-dt * (hold is not null ? 24 : hasTarget ? 2.6f * flySpeed : 3.4f)));
        }
        Position += Velocity * dt; Over(dt);
        if (!Dragged && !free) { var c = Clamp(Position); if (c != Position) F.Wall((c.X != Position.X ? MathF.Abs(Velocity.X) : MathF.Abs(Velocity.Y)) / Px); if (c.X != Position.X) Velocity.X *= -.45f; if (c.Y != Position.Y) Velocity.Y *= -.45f; Position += (c - Position) * (1 - MathF.Exp(-dt * 18)); if ((c - Position).Length() < .6f) Position = c; }
        if (spin > 0) spin = Math.Max(0, spin - dt * (420 + 1.6f * spin));

        // ---- look: the eyes jump first, the head follows; when asleep both rest
        const float Reach = 380; Vector2 Toward(Vector2 v) => new(MathF.Atan2(v.X / k, Reach) * 57.3f, MathF.Atan2(v.Y / k, Reach) * 57.3f);
        Vector2 aim = Asleep ? new(0, 16) : lookAt ?? (hasTarget && Velocity.Length() > 90 * k ? new(Math.Clamp(Velocity.X / k * .13f, -48, 48), Math.Clamp(Velocity.Y / k * .05f, -14, 14)) : Follow && still < 25 ? Toward(d) : new(22 * MathF.Sin(p.Time * .37f) * MathF.Sin(p.Time * .11f), 5 * MathF.Sin(p.Time * .29f)));
        aim = new(Math.Clamp(aim.X, -62, 62), Math.Clamp(aim.Y, -26, 24)); Vector2 headAim = aim.Length() < 5 ? aim * .4f : aim;
        p.Look = Spring(p.Look, ref lookVel, headAim, dt, 6.5f); Vector2 rest = aim - p.Look; p.Eyes = Spring(p.Eyes, ref eyeVel, new(Math.Clamp(rest.X * .30f + aim.X * .09f, -7, 7), Math.Clamp(rest.Y * .26f + aim.Y * .08f, -6, 6)), dt, 17);
        p.Turn += ((Asleep || quiet ? 0 : aim.X * .22f) - p.Turn) * (1 - MathF.Exp(-dt * 2.2f)); p.Turn = Math.Clamp(p.Turn, -20, 20); p.Yaw = spin + desk;

        // ---- body, springs of the antenna and the arms
        Vector2 lean = Velocity / (430 * k); lean = new(Math.Clamp(lean.X, -1.4f, 1.4f), Math.Clamp(lean.Y, -1, 1)); p.Lean += (lean - p.Lean) * (1 - MathF.Exp(-dt * 7));
        Vector2 acc = (Velocity - lastVel) / Math.Max(dt, .001f) / k; lastVel = Velocity; Vector2 pull = new(Math.Clamp(-acc.X * .022f, -42, 42), Math.Clamp(acc.Y * .012f, -25, 25)); float h = Math.Min(dt, .033f);
        swayVel += ((pull + whip - sway) * 95 - swayVel * 6.5f) * h; sway += swayVel * h; p.Sway = sway; whip *= MathF.Exp(-dt * 9);
        p.ArmLift += ((Dragged ? .95f : spin > 0 ? 1 : DieClock is >= 0 and < 1.4f ? .8f : Math.Max(0, -lean.Y) * .35f) - p.ArmLift) * (1 - MathF.Exp(-dt * 7)); p.ArmTrail = Math.Clamp(MathF.Abs(p.Lean.X) * .5f, 0, 1);
        if (Dragged) { p.Add("arm_L", 0, 16 * MathF.Sin(p.Time * 15)); p.Add("arm_R", 0, 16 * MathF.Sin(p.Time * 15 + 2)); }
        p.Bow += ((Asleep ? 13 : 0) - p.Bow) * (1 - MathF.Exp(-dt * 1.8f)); p.Lift += ((Asleep ? -5 : 0) - p.Lift) * (1 - MathF.Exp(-dt * 1.5f)); if (Asleep) p.Add("body", 0, 0, 0, 0, 0, 1.6f * MathF.Sin(p.Time * 1.5f));
        p.Thrust += ((Asleep ? .22f : thrustWant >= 0 ? thrustWant : .55f + .4f * Math.Min(1, Velocity.Length() / (430 * k)) + (spin > 0 ? .4f : 0)) - p.Thrust) * (1 - MathF.Exp(-dt * 9)); p.Glow += ((Asleep ? .35f : 1) - p.Glow) * (1 - MathF.Exp(-dt * 2));

        // ---- clips
        if (p.Emote is not null) { p.EmoteTime += dt; float left = Lengths[p.Emote] - p.EmoteTime; p.EmoteWeight = Math.Clamp(Math.Min(p.EmoteWeight + dt * 5, left * 4), 0, 1); if (left <= 0) { p.Emote = null; p.EmoteWeight = 0; } }

        // ---- face
        (float bl, float op, float ha) goal = Asleep ? (.96f, 0, 0) : face ?? Mood switch { Mood.Calm => (0, .55f, 0), Mood.Happy => (0, 0, 1), Mood.Surprised => (0, 1, 0), Mood.Sleepy => (.72f, 0, 0), _ => (0, 0, 0) }; float q = Math.Min(1, dt * 11);
        expBlink += (goal.bl - expBlink) * q; expOpen += (goal.op - expOpen) * q; expHappy += (goal.ha - expHappy) * q; if ((blinkIn -= dt) < 0) blinkIn = rnd.Next(5) == 0 ? .34f : R(1.8f, 5.5f); // sometimes twice in a row
        float b = blinkIn < .16f ? 1 - MathF.Abs(blinkIn - .08f) / .08f : 0; p.Blink = expBlink + (1 - expBlink) * b; p.Open = expOpen * (1 - b); p.Happy = expHappy * (1 - b); face = null;

        // ---- dreams
        if (Asleep && (zIn -= dt) < 0) { zIn = 1.5f; Emit(Sprite.Z, new(38, -20, 150), new(9, 0, 15), R(14, 24), 2.6f, new(.55f, 1.1f, 1.6f), 0, R(-.25f, .25f), R(-.2f, .2f)); }
        for (int i = p.Sprites.Count - 1; i >= 0; i--) { var s = p.Sprites[i]; s.Age += dt; s.V.Z += s.Pull * dt; s.P += s.V * dt; s.Turn += s.Spin * dt; if (s.Age >= s.Life) p.Sprites.RemoveAt(i); else p.Sprites[i] = s; }

        // ---- die
        if (DieClock >= 0)
        {
            float was = DieClock; DieClock += dt; p.Die = Smooth(0, .25f, DieClock) * (1 - Smooth(3.4f, 3.9f, DieClock)); p.DieSpin += dt * (.5f + 9 * Math.Max(0, 1.25f - DieClock)); p.DieAt = new(0, 0, 196 + 3 * MathF.Sin(p.Time * 2.2f));
            if (was < 1.25f && DieClock >= 1.25f)
            {
                DieValue = rnd.Next(1, 21); F.Do(DieValue == 20 ? "bells" : DieValue == 1 ? "beep_sad" : "star", DieValue == 20 ? .55f : .34f); if (DieValue == 20) F.Do("clap", .4f); Rolled?.Invoke(DieValue); Tell_(); Emit(DieValue - 1, p.DieAt + new Vector3(0, -30, 0), new(0, 0, 2.5f), 34, 2.35f, DieValue == 20 ? new(1.7f, 1.25f, .45f) : new(1.5f, 1.7f, 1.8f));
                if (scene == Scene.Together) { if (DieValue >= 12) Sparkles(p.DieAt, 12, 90, new(1.7f, 1.15f, .35f)); } else if (DieValue == 20) { Feel(Mood.Happy, 6); spin = 360; Sparkles(p.DieAt, 16, 95, new(1.7f, 1.15f, .35f)); } else if (DieValue == 1) { Feel(Mood.Sleepy, 4); Play("Sad"); } else if (DieValue >= 12) { Feel(Mood.Surprised, 2); Begin(Scene.Yes); } else if (DieValue <= 5) { Feel(Mood.Calm, 2); Begin(Scene.No); } else Feel(Mood.Calm, 2);
            }
            if (DieClock > 4) { DieClock = -1; p.Die = 0; DieValue = 0; }
        }
        Edges(); if (spin > spun + 90) F.Do("whoosh", .4f); spun = spin; float when = at; F.Step(dt, this, scene == Scene.Together ? Foley.Key(this, duet, ref when) : Foley.Key(scene), when, Velocity.Length() / Px, 0, "wind", false);
    }
}

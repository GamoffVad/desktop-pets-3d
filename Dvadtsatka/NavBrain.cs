using System.IO;
using System.Numerics;
namespace Dvadtsatka;

/// <summary>
/// Navigator: stands on the taskbar or on a window, skates on his wheels, looks at the mouse, plays with it and shines his light.
/// Places are centimetres around the middle of the picture; one step per frame. The scenes are in NavScenes.cs.
/// </summary>
internal sealed partial class NavBrain : Mind
{
    private static NavModel? model; internal static NavModel Model => model ??= NavModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "navigator", "navigator.bin"));
    private const float Middle = NavRenderer.FocusZ, Side = 48, Tall = 122; private readonly Random rnd; private readonly NavBody b; private readonly List<Sprite> sprites = [], pins = []; /* pins: a sheet of paper that is somewhere for one step */ private readonly List<Ray> rays = []; public readonly NavPose Pose = new();
    private Vector2 lastCursor, cursorNow; private Vector3 cur, curV; private float still, busy, idleFor, moodLeft, time, strokeLeft, strokeSign, startleCool, shakeLeft, shakeSign, wanderIn = 14, goalX, goalPace = 60, goFor, zIn, look, glide, dizzy; private int strokes, shakes; private bool walking, standing, onWindow, petted; private (float L, float T, float R, float B)? window;
    private float hopFor, hopCool, hopNext, nose, noseCool, shakeAt = -1, shakeCool, shakeNear, around, aroundLast, glanceIn = 3, glanceLeft, fidgetIn = 3, clockIn = 12, courseShown; private Vector3 glance; private int shakeHand; private (int What, float T, float Len)? fidget; private string say = "", shown = ""; private float sayLeft, sayWeight;

    public NavBrain(int seed = 0) { rnd = seed == 0 ? new() : new(seed); b = new(Model, seed + 7); b.Landed += hit => { F.Land(hit); if (hit > 200) Puffs(Math.Min(hit * .18f, 70), hit > 380 ? 6 : 3); }; }
    private float R(float a, float z) => a + (float)rnd.NextDouble() * (z - a); private static float Smooth(float a, float z, float x) { x = Math.Clamp((x - a) / (z - a), 0, 1); return x * x * (3 - 2 * x); }
    private float Px => Size / NavRenderer.Span; private float FloorY => onWindow && window is { } w ? w.T : Area.B; private float Ground => FloorY - Middle * Px;
    public override bool Lively => Dragged || !standing || scene is not null || walking || busy > 0 || shakeAt >= 0 || sprites.Count > 0 || rays.Count > 0 || Velocity.Length() > 12 || b.Air; public override string State => scene?.ToString() ?? (Asleep ? "asleep" : "idle");
    public override Vector2 Half => new Vector2(36, 58) * Px; public override (float L, float T, float R, float B) Body { get { var p = Clamp(Position); return (p.X - 36 * Px, p.Y - (117 - Middle) * Px, p.X + 34 * Px, p.Y + Middle * Px); } }
    public override Vector2 Clamp(Vector2 p) { float w = Side * Px, l = Area.L, r = Area.R; return new(Math.Clamp(p.X, l + w, Math.Max(l + w, r - w)), Math.Clamp(p.Y, Math.Min(Area.T + (Tall - Middle) * Px, Area.B - Middle * Px), Area.B - Middle * Px)); }
    internal Action<NavBody>? Try; internal NavBody Self => b; internal bool Standing => standing; internal NavScene? Playing => scene; internal int PokeKind => pokeKind; internal string Shown => sayWeight > .5f ? shown : "";

    // ---------------------------------------------------------------- orders from outside
    public void Feel(Mood m, float seconds) { Mood = m; moodLeft = seconds; }
    public override void SetMood(Mood m) { UserMood = Mood = m; moodLeft = 0; if (Asleep) { Asleep = false; still = 0; } EndScene(); switch (m) { case Mood.Happy: b.Hop(R(210, 270)); Hearts(3); break; case Mood.Sleepy: fidget = (4, 0, 2.6f); break; case Mood.Bored: fidget = (2, 0, 4); break; case Mood.Calm: fidget = (1, 0, 3.4f); break; } }
    public override void Wake() { still = 0; if (!Asleep) return; Asleep = false; Feel(Mood.Surprised, 1.2f); Begin(NavScene.Wake); }
    public override void Main() { bool was = Asleep; Wake(); if (!Dragged) Begin(NavScene.Course); if (was) Mood = UserMood; }
    public override void Come(Vector2 c) { Wake(); EndScene(); Walk(c.X, 150); clumsy = false; Say("ИДУ!", 1.6f); } public override void Demo(string id) => Demo(Enum.Parse<NavScene>(id));
    public void Demo(NavScene s) { if (Asleep) { Asleep = false; still = 0; } Mood = UserMood; walking = false; if (s == NavScene.Type) typedFor = LengthOf(s); Begin(s); demo = true; }
    public override void Listen(bool on) { Attend = on; if (!on) return; Wake(); if (scene is not NavScene.Wake) EndScene(); walking = false; }
    private void Walk(float x, float pace) { goalX = Math.Clamp(x, Left, Right); goalPace = pace; walking = true; goFor = 0; clumsy = pace > 200 || rnd.Next(3) == 0; }
    private float Left => (onWindow && window is { } w ? w.L : Area.L) + Side * Px; private float Right => Math.Max(Left, (onWindow && window is { } w ? w.R : Area.R) - Side * Px);
    /// <summary>Words on the glass of the face; without them the glass shows ECHO / 17.</summary>
    private readonly Foley F = new(1.12f); private bool aired;
    private void Say(string s, float seconds) { F.Talk(s); say = s; sayLeft = seconds; }
    /// <summary>A click: the answer depends on where it lands.</summary>
    public override void Poke() => Poke(-1);
    internal const int Antenna = 0, Lamp = 1, Helmet = 2, Five = 3, Boots = 4, Spin = 5, Salute = 6;
    internal void Poke(int kind)
    {
        bool was = Asleep; Wake(); idleFor = 0; if (was || !standing) return; int n = kind; if (n < 0) { n = cur.Z > b.TopNow.Z + 2 || Flat(cur - b.TipNow) < 11 || Flat(cur - (b.TipNow + b.TopNow) / 2) < 8 ? Antenna : Flat(cur - b.LampNow) < 8 ? Lamp : Math.Min(Flat(cur - b.HandNow[0]), Flat(cur - b.HandNow[1])) < 13 ? Five : cur.Z < 20 ? Boots : cur.Z > 50 ? rnd.Next(3) switch { 0 => Helmet, 1 => Salute, _ => Spin } : rnd.Next(7); if (n == lastPoke && rnd.Next(3) > 0) n = (n + 2 + rnd.Next(4)) % 7; }
        lastPoke = pokeKind = n; F.Do(n switch { Lamp => "glass", Boots => "tick", Spin => "whoosh", _ => "knock" }, n == Spin ? .4f : .24f, 1.2f); pokeHand = cur.X > b.X - 1.7f ? 0 : 1; Begin(NavScene.Poked);
    }

    // ---------------------------------------------------------------- signs and light in the air
    private static readonly Vector3 PaperWhite = new(1.15f, 1.12f, 1.02f), PaperYellow = new(1.35f, 1.02f, .26f); private void Paper(int cell, Vector3 p, float size, float turn = 0) => pins.Add(new() { Cell = cell, P = p, Size = size, Turn = turn, Age = 1, Life = 99, Colour = cell == Sprite.Kick ? PaperYellow : PaperWhite });
    private void Emit(int cell, Vector3 p, Vector3 v, float size, float life, Vector3 colour, float pull = 0, float spin = 0, float turn = 0) { if (sprites.Count < 48) sprites.Add(new() { Cell = cell, P = new(Math.Clamp(p.X, -74, 74), p.Y, Math.Min(p.Z, 158)), V = v, Size = size, Life = life, Colour = colour, Pull = pull, Spin = spin, Turn = turn }); }
    private static readonly Vector3 Gold = new(1.6f, 1.2f, .42f), Rose = new(1.5f, .25f, .38f), Sky = new(.5f, 1.1f, 1.6f), Dust = new(.62f, .58f, .52f), White = new(1.4f, 1.4f, 1.35f), Oil = new(.5f, .95f, 1.5f);
    private void Sign(int cell, Vector3 colour, float size = 28) { if (cell == Sprite.Bang) F.Chirp("wow"); else if (cell == Sprite.Ask) F.Chirp("ask"); Emit(cell, b.TopNow + new Vector3(30, -40, 8), new(4, 0, 9), size, 1.3f, colour, 0, 0, .16f); }
    private void Hearts(int n) { F.Heart(); for (int i = 0; i < n; i++) Emit(Sprite.Heart, b.TopNow + new Vector3(R(-26, 26), -45, R(-6, 12)), new(R(-7, 7), 0, R(16, 28)), R(12, 19), R(1, 1.7f), Rose, 0, R(-.5f, .5f), R(-.3f, .3f)); }
    private void Stars(Vector3 at, int n, float speed, Vector3 colour) { F.Spark(n); for (int i = 0; i < n; i++) { float a = R(0, 6.28f), life = R(.45f, .95f); var v = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * speed * R(.5f, 1); while (life > .2f && (MathF.Abs(at.X + v.X * life) > 76 || at.Z + (v.Z - 30 * life) * life < 7)) life *= .85f; /* they burn out before the border of the picture */ Emit(Sprite.Star, at with { Y = -50 }, v, R(7, 14), life, colour, -60, R(-4, 4), a); } }
    private void Puffs(float speed, int n) { F.Dust(n); for (int i = 0; i < n; i++) { float s = i % 2 == 0 ? 1 : -1; Emit(Sprite.Puff, new(b.X + s * 15, b.Y - 14, 5), new(s * speed * R(.5f, 1), 0, R(4, 14)), R(9, 17), R(.35f, .7f), Dust); } }
    private void Notes() => Emit(rnd.Next(2) == 0 ? Sprite.Note : Sprite.Notes, b.TopNow + new Vector3(R(-34, 34), -45, R(0, 10)), new(R(-14, 14), 0, R(18, 28)), R(17, 25), R(1.1f, 1.7f), rnd.Next(3) switch { 0 => Gold, 1 => Sky, _ => new(1.3f, .55f, 1.2f) }, 0, R(-.8f, .8f), R(-.25f, .25f));
    private void Beam(Vector3 from, Vector3 dir, float length, float wide, float power, Vector3 colour, float narrow = .16f, bool holo = false) { var side = Vector3.Cross(dir, Vector3.UnitY); float s = side.Length(); if (s < .03f || power < .01f) return; side *= wide / s; var z = dir * length / 2; var c = from + z; rays.Add(new() { Kind = Ray.Beam, M = new(side.X, side.Y, side.Z, 0, 0, 1, 0, 0, z.X, z.Y, z.Z, 0, c.X, c.Y, c.Z, 1), Power = power * Smooth(.03f, .35f, s), A = narrow, B = holo ? 1 : 0, Colour = colour }); }
    private void Flat_(int kind, Vector3 at, float size, float power, float a, Vector3 colour, float tip = 0, float side = 0, float extra = 0) { if (power < .01f) return; float c = MathF.Cos(tip), s = MathF.Sin(tip), cs = MathF.Cos(side), ss = MathF.Sin(side); rays.Add(new() { Kind = kind, M = new(size * cs, size * ss, 0, 0, 0, 1, 0, 0, -size * ss * s, size * s * cs, size * c, 0, at.X, at.Y, at.Z, 1), Power = power, A = a, B = extra, Colour = colour }); }
    /// <summary>The two eyes as lamps: a beam from each along the look, and a glare when it points at the viewer.</summary>
    private void Shine(float power, float length = 78, float wide = 20) { var d = b.Ahead; for (int s = 0; s < 2; s++) { Beam(b.EyeOut[s] + d * 2, d, length, wide, power * .8f, NavBody.Warm); float to = Math.Clamp(-d.Y, 0, 1); Flat_(Ray.Glare, b.EyeOut[s] with { Y = b.EyeOut[s].Y - 4 }, 15, power * MathF.Pow(to, 14) * 1.1f, 0, NavBody.Warm); } }

    // ================================================================ one step
    public override void Step(float dt, Vector2 cursor)
    {
        dt = Math.Min(dt, .05f); time += dt; idleFor += dt; Pose.Light = default; cursorNow = cursor; Vector2 cv = (cursor - lastCursor) / Math.Max(dt, .001f); if (lastCursor == default) cv = default; lastCursor = cursor; float speed = cv.Length(); cur = new((cursor.X - Position.X) / Px, -78, Middle - (cursor.Y - Position.Y) / Px); curV += (new Vector3(cv.X, 0, -cv.Y) / Px - curV) * (1 - MathF.Exp(-dt * 12)); float cs = curV.Length();
        bool moved = speed > 3; if (still > 240 && moved && !Asleep) Begin(NavScene.Hello); still = moved ? 0 : still + dt; busy = cs > 20 ? .8f : Math.Max(0, busy - dt); startleCool -= dt; hopCool -= dt; noseCool -= dt; shakeCool -= dt; if (moodLeft > 0 && (moodLeft -= dt) <= 0) Mood = UserMood; float dist = Flat(cur - b.EyeNow);

        // ---- sleep and waking
        if (Asleep) { if (cs > 25 && dist < 170 || Dragged) Wake(); }
        else if (still > 150 && !Dragged && standing) { EndScene(); Asleep = true; Mood = Mood.Sleepy; walking = false; fidget = null; }

        rays.Clear(); pins.Clear(); Social(dt); Travel(dt); Pet(dt, cv, cs); Circles(dt, cs); b.Clear();
        if (Dragged || !standing) fidget = null; else if (Asleep) Sleep(dt); else { Idle(dt, cs); Choose(dt); }
        Pose.Ball = null; RunScene(dt); if (Parade) March(dt); if (leapAt >= 0) LeapPose(); if (Dragged || !standing) Carried(dt);
        if (cs > 60 && Flat(cur - b.TipNow) < 8 && !Asleep) { b.Whip(Math.Clamp(curV.X * .9f, -260, 260) * dt * 20); F.Do("star", .09f, 1.6f, .5f); } // the pointer plucks the antenna

        Try?.Invoke(b); b.Step(dt, standing ? Velocity.X / Px : 0);
        for (int i = sprites.Count - 1; i >= 0; i--) { var s = sprites[i]; s.Age += dt; s.V.Z += s.Pull * dt; s.P += s.V * dt; s.Turn += s.Spin * dt; if (MathF.Abs(s.P.X) > 78 || s.P.Z > 160) s.Age += dt * s.Life * 5; /* melts before the border */ if (s.Age >= s.Life || MathF.Abs(s.P.X) > 88 || s.P.Z > 172 || s.P.Z < 0) sprites.RemoveAt(i); else sprites[i] = s; }

        // ---- the words on the glass: the old ones go out, then the new ones light up
        if (sayLeft > 0) { sayLeft -= dt; if (say != shown && sayWeight < .05f) shown = say; } bool same = sayLeft > 0 && say == shown; sayWeight += ((same ? 1 : 0) - sayWeight) * (1 - MathF.Exp(-dt * (same ? 9 : 22)));

        // ---- what the picture needs
        float up = standing ? 0 : Math.Max(0, (Ground - Position.Y) / Px); b.Paint(Pose); float z = Math.Max(0, b.Z) + up, dim = Math.Clamp(1 - z / 80, 0, 1); for (int s = 0; s < 2; s++) { var f = b.BootNow[s]; Pose.Spots[s] = new(f.X, f.Y, 13 * (1 + z / 90), .55f * dim * Math.Clamp(1.15f - (f.Z - b.Z) / 16, .2f, 1)); }
        Pose.Spots[2] = new(b.X - 1.7f, b.Y, 38 * (1 + z / 90), .42f * dim); Pose.Spots[3] = Pose.Ball is { } q ? new(q.M41, q.M42, 11 + q.M43 * .08f, .4f * Math.Clamp(1 - (q.M43 + up) / 150, 0, 1)) : default; Pose.Time = time; Pose.Text = shown; Pose.TextWeight = sayWeight < .02f ? 0 : sayWeight; Pose.Sprites.Clear(); Pose.Sprites.AddRange(pins); Pose.Sprites.AddRange(sprites); Pose.Rays.Clear(); Pose.Rays.AddRange(rays);
        if (b.Air && !aired) F.Hop(); aired = b.Air; float when = at; F.Step(dt, this, scene == NavScene.Together ? Foley.Key(this, duet, ref when) : Foley.Key(scene), when, (standing ? MathF.Abs(Velocity.X) : Velocity.Length()) / Px, b.Yaw, "skate", standing && !b.Air);
    }
    private static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);

    private void Travel(float dt)
    {
        if ((look -= dt) < 0) { look = .25f; var was = window; window = onWindow || !standing ? Window?.Invoke() : null; if (onWindow && (window is not { } w || was is { } v && MathF.Abs(v.T - w.T) > 60 * Px || Position.X < w.L || Position.X > w.R || w.T < Area.T + Tall * Px)) { onWindow = false; standing = false; } } // the window went away from under the feet
        if (Dragged)
        {
            leapAt = -1; raise = raised = 0; if (scene is not null) EndScene(); walking = standing = onWindow = false; idleFor = 0; Velocity = (DragTo - Position) * 14; Position += Velocity * dt; var c = Clamp(Position); Position += (c - Position) * (1 - MathF.Exp(-dt * 18));
            float s = MathF.Sign(Velocity.X); if (MathF.Abs(Velocity.X) > 330 * Px && s != shakeSign) { shakeSign = s; shakes++; shakeLeft = .7f; } if ((shakeLeft -= dt) < 0) shakes = 0; if (shakes >= 6) dizzy = 4; return;
        }
        if (!standing)
        {
            leapAt = -1; raise = raised = 0; float before = Position.Y + Middle * Px; Velocity.Y = Math.Min(Velocity.Y + 1500 * Px * dt, 1500 * Px); Velocity.X = Math.Clamp(Velocity.X, -900 * Px, 900 * Px); Position += Velocity * dt; Sides(); float after = Position.Y + Middle * Px, floor = Area.B; bool top = window is { } w && before <= w.T + 6 * Px && w.T > Area.T + Tall * Px && Position.X > w.L + 34 * Px && Position.X < w.R - 34 * Px && w.T < Area.B - 8 * Px; if (top) floor = window!.Value.T;
            if (after < floor) return; Position.Y = floor - Middle * Px; onWindow = top; standing = true; float hit = Velocity.Y / Px; F.Land(hit); Velocity.Y = 0; b.Bump(-Math.Min(hit / 130, 5)); b.Whip(R(-60, 60), 90); if (hit > 160) { b.Throw(hit * R(.12f, .2f)); Puffs(48, 6); } if (dizzy > 0) { dizzy = 0; Begin(NavScene.Dizzy); } else if (hit > 700) Begin(NavScene.Fell); return;
        }
        if (leapAt >= 0) { Leaping(dt); glide = 0; stick = null; return; }
        if (raise <= 0 && raised > 14 * Px) { raised = 0; stick = null; standing = false; return; } raised = raise; raise = 0; Position.Y = Ground - raised; Velocity.Y = 0; // the thing he stood on is gone: he falls
        if (Wander && !Attend && !Asleep && scene is null && !walking && shakeAt < 0 && (wanderIn -= dt) < 0) { wanderIn = R(22, 55); for (int i = 0; i < 8; i++) { float x = R(Left, Right); if (MathF.Abs(x - Position.X) > 70 * Px && MathF.Abs(x - cursorNow.X) > 70 * Px && !Covered(new(x, Position.Y))) { Walk(x, rnd.Next(4) == 0 ? 150 : 70); break; } } }
        float want = glide * Px; if (walking) { float d = goalX - Position.X; goFor += dt; if (MathF.Abs(d) < 3 * Px && MathF.Abs(Velocity.X) < 16 * Px || goFor > 40) walking = false; else want = Blocked(MathF.Sign(d), dt) ? 0 : MathF.Sign(d) * Math.Min(goalPace * Px, MathF.Abs(d) * 2.4f); }
        Velocity.X += (want - Velocity.X) * (1 - MathF.Exp(-dt * (glide != 0 ? 7 : walking ? 3.2f : 3.6f))); if (!walking && glide == 0 && MathF.Abs(Velocity.X) < 2) Velocity.X = 0; Position.X += Velocity.X * dt; if (stick is { } tie) Position.X += (tie - Position.X) * (1 - MathF.Exp(-dt * 26)); stick = null; Sides(); glide = 0;
    }
    private void Sides() { float w = Side * Px, l = Area.L + w, r = Math.Max(l, Area.R - w); if (Position.X < l || Position.X > r) { Position.X = Math.Clamp(Position.X, l, r); if (MathF.Abs(Velocity.X) > 60 * Px) { F.Wall(MathF.Abs(Velocity.X) / Px); b.Bump(-2); b.Whip(Velocity.X / Px); } Velocity.X *= -.4f; } }

    /// <summary>In the hand or in the air: the legs kick, the arms look for something to hold.</summary>
    private void Carried(float dt)
    {
        b.Clear(); b.Rooted = true; float swing = Math.Clamp(-Velocity.X / Px * .05f, -30, 30); b.Roll = swing + 5 * MathF.Sin(time * 5); b.Pitch = 4 * MathF.Sin(time * 3.7f); b.LookAt = Dragged ? cur with { Y = -110 } : new Vector3(b.X, -90, -40); b.Big = Dragged ? 1.12f : 1.28f; b.Tint = Dragged ? NavBody.Warm : NavBody.Ice; if (!Dragged) b.Shape = Eyes.Round; b.Lamp = .6f + .5f * MathF.Sin(time * 14); b.LampTint = NavBody.Red;
        for (int s = 0; s < 2; s++) { b.Swing(s, (Dragged ? 46 : 88) + 20 * MathF.Sin(time * 12 + s * 2), 12 * MathF.Sin(time * 9 + s * 3)); b.Fist(s, .1f + .5f * MathF.Max(0, MathF.Sin(time * 10 + s * 2))); } if (sayLeft <= 0) Say(Dragged ? "ЭЙ-ЭЙ!" : "ПАДАЮ!", .6f); b.Dangle += ((Dragged ? 1 : .35f) - b.Dangle) * (1 - MathF.Exp(-dt * 9));
    }

    /// <summary>A hand that goes to and fro over the helmet.</summary>
    private void Pet(float dt, Vector2 cv, float cs)
    {
        if ((strokeLeft -= dt) < 0) { strokes = 0; petted = false; } if (Asleep || Dragged || !standing) return; if (Flat(cur - (b.TopNow - new Vector3(0, 0, 14))) > 36) return;
        float s = MathF.Sign(cv.X); if (s != 0 && s != strokeSign && cs is > 18 and < 700) { strokes++; strokeSign = s; strokeLeft = 1.1f; if (strokes > 2) { petted = true; if (scene is NavScene.Poked or null) EndScene(); if (strokes % 2 == 0) Hearts(1); if (strokes == 5) { Feel(Mood.Happy, 5); Say("МУР-Р-Р", 2.5f); } } }
    }
    /// <summary>A pointer that runs in circles around him makes him giddy.</summary>
    private void Circles(float dt, float cs)
    {
        var d = cur - b.EyeNow; float a = MathF.Atan2(d.Z, d.X), step = a - aroundLast; aroundLast = a; if (step > MathF.PI) step -= 2 * MathF.PI; if (step < -MathF.PI) step += 2 * MathF.PI; float r = Flat(d); if (!Follow || cs < 90 || r is < 18 or > 230 || scene is not null || !standing || Asleep || Attend) { around *= MathF.Exp(-dt * 1.6f); return; } around = MathF.Sign(step) == MathF.Sign(around) || MathF.Abs(around) < .3f ? around + step : around * .8f; if (MathF.Abs(around) > 3.4f * 2 * MathF.PI) { around = 0; Begin(NavScene.Dizzy); }
    }

    private void Sleep(float dt)
    {
        float a = MathF.Sin(time * 1.35f); b.LookShare = -1; b.Lid = 0; b.Light = .42f + .06f * a; b.Tint = NavBody.Amber; b.Lamp = .35f + .30f * a; b.Rate = .5f; b.Sink = 2.9f - .5f * a; b.Turn("head", 15 + 1.6f * a, 6); b.Pitch = 3; b.Turn("aerial", 0, 12); for (int s = 0; s < 2; s++) b.Fist(s, .34f);
        if ((zIn -= dt) < 0) { zIn = 1.5f; Emit(Sprite.Z, b.TopNow + new Vector3(24, -40, -4), new(8, 0, 13), R(13, 22), 2.4f, Sky, 0, R(-.25f, .25f), R(-.2f, .2f)); }
    }

    // ================================================================ between the scenes
    private void Idle(float dt, float cs)
    {
        b.Dangle *= MathF.Exp(-dt * 14); if (b.Dangle < .002f) b.Dangle = 0; bool mouse = Follow && still < 25;
        if ((glanceIn -= dt) < 0) { glanceLeft = R(.7f, mouse ? 1.4f : 3); glanceIn = glanceLeft + R(1.5f, mouse ? 8 : 3.5f); glance = new(R(-190, 190), -150, R(20, 170)); glanceMate = Mate is not null && rnd.Next(2) == 0; } glanceLeft -= dt; b.LookAt = mouse ? cur : new Vector3(b.X * .6f, -300, 78); if (glanceLeft > 0 && busy <= 0 && !Attend) b.LookAt = glanceMate && Mate is { } g0 ? See(g0, g0.Head, -110) : glance; if (watchFor > 0 && busy < .4f && !Attend && Mate is { } g1) b.LookAt = See(g1, g1.Head, -80);
        switch (Mood)
        {
            case Mood.Bored: b.Lid = .60f; b.Turn("head", 2, 7); b.Sink = .8f; b.Lamp = .8f; break; case Mood.Calm: b.Lid = .96f; break;
            case Mood.Happy: b.Smile = MathF.Sin(time * .7f) > -.55f ? 1 : 0; b.Roll = 2.5f * MathF.Sin(time * 3.4f); b.Sink = .7f * MathF.Sin(time * 6.8f); b.Lamp = 1.15f + .25f * MathF.Sin(time * 6.8f); break;
            case Mood.Surprised: b.Big = 1.22f; b.Sink = -.8f; break; case Mood.Sleepy: b.Lid = .34f; b.Light = .8f; b.Rate = .7f; b.Sink = 1.4f; { float n = MathF.Pow(Math.Max(0, MathF.Sin(time * .55f)), 6); b.Lid *= 1 - n; b.Turn("head", 14 * n); } break;
        }
        if (Attend || scene is not null) { fidget = null; hopFor = nose = 0; shakeAt = -1; if (Attend) { b.LookAt = cur; b.Turn("head", 0, 5); } return; }
        if (petted) { b.Smile = 1; b.Tint = NavBody.Pink; b.LampTint = NavBody.Pink; b.Lamp = 1.3f; b.Roll = 4 * MathF.Sin(time * 4); b.Turn("head", 4, Math.Clamp((cur.X - b.X) * .35f, -11, 11)); b.Sink = 1 + MathF.Sin(time * 9) * .5f; b.Fist(0, .7f); b.Fist(1, .7f); return; }
        if (!walking) { if (mouse) Mouse(dt, cs); else { hopFor = nose = 0; shakeAt = -1; } Fidget(dt); }
        // the glass shows the course to the mouse, now and then the time
        if (mouse && busy > .5f && still < .3f) { courseShown += dt; if (courseShown > .35f && sayLeft < 1) { var d = cur - b.EyeNow; int deg = ((int)MathF.Round(MathF.Atan2(d.X, d.Z) * 57.3f) + 360) % 360; Say($"КУРС {deg / 3 * 3:000}°", 1.6f); } } else courseShown = 0; if ((clockIn -= dt) < 0) { clockIn = R(28, 60); if (sayLeft <= 0) Say(DateTime.Now.ToString("HH:mm"), 6); }
        // something rushed past the nose
        if (cs > 1500 && Flat(cur - b.EyeNow) < 110 && startleCool < 0) { startleCool = 9; Feel(Mood.Surprised, 1.3f); Begin(NavScene.Startle); }
    }

    /// <summary>Play with the mouse pointer: shakes hands with it, squints when it comes to the nose, jumps for it when it is over the head.</summary>
    private void Mouse(float dt, float cs)
    {
        // ---- a handshake
        if (shakeAt >= 0)
        {
            float t = shakeAt += dt, k = Smooth(0, .2f, t) * (1 - Smooth(2.0f, 2.3f, t)); int s = shakeHand; b.Reach(s, cur with { Y = -24 } + new Vector3(0, 0, 4.5f * MathF.Sin(t * 13) * Smooth(.3f, .5f, t) * (1 - Smooth(1.7f, 1.9f, t))), 24); b.Fist(s, t < 2 ? .75f : 0); b.LookAt = cur; b.Smile = 1; b.Pitch = 5 * k; if (t > 2.3f || Flat(cur - b.HandNow[s]) > 24) { shakeAt = -1; shakeCool = 9; } return;
        }
        for (int s = 0; s < 2; s++) if (shakeCool < 0 && Flat(cur - b.HandNow[s]) < 24 && cs < 260 && cur.Z < 62) { b.Reach(s, cur with { Y = -24 }, 13); b.Fist(s, .05f + .3f * Math.Max(0, MathF.Sin(time * 7))); shakeNear = Flat(cur - b.HandNow[s]) < 8 ? shakeNear + dt : Math.Max(0, shakeNear - dt); if (shakeNear > .45f) { shakeNear = 0; shakeAt = 0; F.Do("clap", .34f, .8f); shakeHand = s; Say("РАД ВСТРЕЧЕ", 2.4f); } break; }
        // ---- right before the eyes
        float e = Flat(cur - b.EyeNow); if (e < 20 && noseCool < 0) { nose += dt; b.LookAt = cur with { Y = -46 }; b.Big = 1.16f; b.Pitch = -6; if (nose > 1.5f) { b.Shape = Eyes.Heart; b.Tint = NavBody.Pink; if (nose - dt <= 1.5f) Hearts(2); } if (nose > 3.4f) { nose = 0; noseCool = 12; } } else nose = 0;
        // ---- the lamp likes company
        if (Flat(cur - b.LampNow) < 8) { b.Lamp = 1.7f; b.LampTint = Vector3.Lerp(NavBody.Mint, NavBody.Pink, .5f + .5f * MathF.Sin(time * 3)); b.LookAt = cur; }
        // ---- over the head: catch it!
        bool above = cur.Z is > 118 and < 176 && MathF.Abs(cur.X - b.X) < 62 && cs < 90; hopFor = above && hopCool < 0 ? hopFor + dt : 0;
        if (hopFor > .7f) { int s = cur.X > b.X - 1.7f ? 0 : 1; b.Hand[s] = Up(s, 1, 0); b.HandHard[s] = 20; b.Fist(s, Math.Max(0, MathF.Sin(time * 12)) * .8f); if (hopFor > 3) b.Hand[1 - s] = Up(1 - s, 1, 0); b.GoX = Math.Clamp(cur.X * .5f, -16, 16); if ((hopNext -= dt) < 0) { hopNext = R(.6f, 1.2f); b.Hop(R(230, 290)); } if (hopFor > 8) { hopFor = 0; hopCool = 14; fidget = (4, 0, 2.6f); } }
    }

    /// <summary>What he does alone the way people do it: talks to himself, mends a wheel, boxes with the air, dances a little, crouches to look at the floor, picks something up.</summary>
    private static readonly (string Clip, float Long)[] Human_ = [("talk", 5.4f), ("kneel", 5.2f), ("jab", 2.9f), ("groove", 4.4f), ("crouch", 3.4f), ("pick", 2.6f), ("press", 2.1f), ("sneak", 4)];
    internal void Lone(int n) => fidget = (10 + n, 0, Human_[n].Long); internal void Small(int n) => fidget = (n, 0, 3.2f);
    private void Alone(string clip, float old, float t, float len, float k)
    {
        bool At(float a) => old < a && t >= a; b.Rooted = true; switch (clip)
        {
            case "talk": Human("talk", t, .95f * k, .5f, 1, 0); b.LookAt = MathF.Sin(t * 1.3f) > .1f ? You : new(b.X + 120, -200, 96); if (At(.4f) || At(2.3f) || At(3.9f)) Emit(Sprite.Dots, b.TopNow + new Vector3(14, -30, -8), new(6, 0, 9), 16, 1.1f, Sky); if (At(.3f)) Say((int)(time / 9 % 4) switch { 0 => "ТАК, ТАК...", 1 => "ПОДУМАЕМ", 2 => "А ЕСЛИ...", _ => "ПЛАН ТАКОЙ" }, 2.4f); break;
            case "kneel": Human("kneel", t, 1, 1, 1, 0); b.Face = -24; b.LookAt = new(b.X + 6, -60, 2); b.LookShare = .35f; b.Lid = .85f; if (At(.5f)) Say("КОЛЕСО?", 1.5f); if (At(1.5f) || At(2.3f) || At(3.2f)) { Stars(b.HandNow[1], 4, 45, Gold); b.Bump(-.5f); } if (At(4.6f)) { Say("ГОТОВО!", 1.2f); } if (t > 4.6f) b.Smile = 1; break;
            case "jab": b.Face = 30; b.LookAt = new(b.X + 190, -200, 74); b.LidTilt = 8 * k; Fists(1); if (t < .87f) Human("jab", t, 1, 1, 1, 0); else if (t < 1.74f) Human("jab", t - .87f, 1, 1, 1, 0); else Human("cross", t - 1.74f, 1, 1, .95f, 0); if (At(.3f) || At(1.17f) || At(2.1f)) b.Whip(70, 20); if (At(2.2f)) Say("ХА!", .8f); break;
            case "groove": Human("groove", t, k, 1, .94f, 0); b.Smile = 1; b.LookShare = .5f; if (At(.5f) || At(1.6f) || At(2.7f)) Emit(Sprite.Note, b.TopNow + new Vector3(R(-16, 16), -30, 4), new(R(-9, 9), 0, 16), 16, 1.2f, Sky); break;
            case "crouch": Human("crouch", t, k, 1, 1, 0); b.Face = 20; b.LookAt = new(b.X + 40 * MathF.Sin(t * 2), -70, 0); b.Big = 1.1f; break;
            case "pick": { float u = Math.Clamp(t - .5f, 0, .83f); Human("pick", u, k, 1, 1, 0); b.LookAt = b.HandNow[1]; if (t > 1.3f) { b.Hand[1] = Fore(1, 13, 27, 50); b.Fist(1, .35f); b.Big = 1.1f; } break; }
            case "press": Human("press", t, 1, .3f, 1, 0); b.LookAt = b.HandNow[0]; b.Point(0); if (At(.85f)) { Emit(Sprite.Star, b.HandNow[0] + new Vector3(0, -30, 0), new(0, 0, 12), 13, .7f, Sky, 0, 2); b.LampTint = NavBody.Mint; b.Lamp = 1.8f; } break;
            default: { int d = (int)(time / 11) % 2 * 2 - 1; Human("sneak", t, k, 1, .8f, 0); b.Rooted = true; b.Face = d * 46 * k; b.LookAt = new(b.X + d * 160, -120, 60); b.Lid = .8f; b.GoX = d * 12 * MathF.Sin(t / len * MathF.PI); b.Pace = 26; break; }
        }
    }
    /// <summary>Small things he does alone: tap a toe, look around, drum with the fingers, sigh, rock on the wheels, catch a radio wave.</summary>
    private void Fidget(float dt)
    {
        if (fidget is null) { if ((fidgetIn -= dt) > 0 || busy > 0) return; fidgetIn = R(2, 6); if (Mood != Mood.Sleepy && rnd.Next(5) < 3) { int m = rnd.Next(Human_.Length); fidget = (10 + m, 0, Human_[m].Long); return; } int what = Mood switch { Mood.Sleepy => rnd.Next(2) == 0 ? 4 : 1, Mood.Happy => rnd.Next(2) == 0 ? 5 : 3, _ => rnd.Next(7) }; fidget = (what, 0, what switch { 0 => 2.6f, 1 => 3.4f, 2 => 4, 3 => 3, 4 => 2.6f, 5 => 3.6f, _ => 2.8f }); return; }
        var (w, t, len) = fidget.Value; float old = t; t += dt; if (t >= len) { fidget = null; return; } fidget = (w, t, len); float k = Smooth(0, .4f, t) * (1 - Smooth(len - .4f, len, t));
        if (w >= 10) { Alone(Human_[w - 10].Clip, old, t, len, k); return; }
        switch (w)
        {
            case 0: b.Sway = 26 * k * MathF.Sin(t * 31); b.LookAt = b.TipNow; b.Turn("head", 0, -8 * k); if (old < .5f && t >= .5f) Say("СИГНАЛ...", 1.8f); if (old < 1.4f && t >= 1.4f) Emit(Sprite.Note, b.TipNow + new Vector3(-6, -20, 6), new(-7, 0, 16), 18, 1.3f, Sky); break;
            case 1: b.Foot[0] = new(3 * k, 4 * k, 0); b.FootTilt[0] = new(-16 * k * Math.Max(0, MathF.Sin(t * 11)), 0, 10 * k); b.Roll = -4 * k; break;
            case 2: b.LookAt = new(170 * MathF.Sin(t * 1.9f), -130, 90 + 30 * MathF.Sin(t * 1.1f)); break;
            case 3: { int s = (int)(time / 7) % 2; b.Hand[s] = new((s == 0 ? 1 : -1) * 19 - 1.7f, -25, 41); b.LookAt = b.HandNow[s]; for (int f = 0; f < 4; f++) b.Grip[s, f] = .5f + .5f * MathF.Sin(t * 9 - f * .8f); } break;
            case 4: b.Sink = t < 1 ? -1.4f * k : 2.2f * k; b.Lid = .45f; b.LookAt = new(b.X, -200, t < 1 ? 130 : 4); if (old < 1.1f && t >= 1.1f) for (int s = -1; s < 2; s += 2) Emit(Sprite.Puff, new(b.X + s * 28, -20, 68), new(s * 16, 0, 5), 13, .8f, White); break;
            case 5: b.GoX = 9 * k * MathF.Sin(t * 3.4f); b.Rooted = true; b.Pace = 90; b.Roll = -4 * k * MathF.Cos(t * 3.4f); break;
            default: for (int s = 0; s < 2; s++) { b.Hand[s] = new((s == 0 ? 1 : -1) * 14 - 1.7f, -23, 37 + 1.5f * MathF.Sin(t * 8)); b.Fist(s, .5f + .4f * MathF.Sin(t * 8 + s * 3)); } b.LookAt = (b.HandNow[0] + b.HandNow[1]) / 2; break;
        }
    }
}

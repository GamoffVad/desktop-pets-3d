using System.IO;
using System.Numerics;
namespace Dvadtsatka;

/// <summary>
/// The rover: a calm delivery robot. It stands on the taskbar or on a window, drives on six wheels, turns on the spot like a tank, follows the mouse with its lidar and says little.
/// Places are centimetres around the middle of the picture; one step per frame. The scenes are in RoverScenes.cs, the games with the others in RoverTogether.cs.
/// </summary>
internal sealed partial class RoverBrain : Mind
{
    private static RoverModel? model; internal static RoverModel Model => model ??= RoverModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "rover", "rover.bin"));
    private const float Focus = RoverRenderer.FocusZ, Middle = 81.6f, Slope = RoverRenderer.Tilt / 570, Side = 54, Tall = 124; private readonly Random rnd; private readonly RoverBody b; private readonly List<Sprite> sprites = [], pins = []; /* pins: a sheet of paper that is somewhere for one step */ private readonly List<Ray> rays = []; private readonly List<(string, Matrix4x4)> things = []; public readonly RoverPose Pose = new();
    private Vector2 lastCursor, cursorNow; private Vector3 cur, curV; private float still, busy, idleFor, moodLeft, time, strokeLeft, strokeSign, startleCool, shakeLeft, shakeSign, wanderIn = 18, goalX, goalPace = 55, goFor, zIn, look, glide, dizzy; private int strokes, shakes; private bool walking, standing, onWindow, petted, moving; private (float L, float T, float R, float B)? window;
    private float idleYaw, otherSide, yawIn = 8, lidFor, lidCool, noseFor, noseCool, aboveFor, aboveCool, around, aroundLast, glanceIn = 4, glanceLeft, fidgetIn = 4, courseCool; private Vector3 glance; private (int What, float T, float Len)? fidget; private string say = "", shown = ""; private float sayLeft, sayWeight;

    public RoverBrain(int seed = 0) { rnd = seed == 0 ? new() : new(seed); b = new(Model, seed + 5); idleYaw = (rnd.Next(2) * 2 - 1) * R(46, 76); b.SetYaw(idleYaw); b.Landed += hit => { F.Land(hit); if (hit > 90) Puffs(Math.Min(hit * .2f, 60), hit > 260 ? 8 : 4); }; Mood = UserMood = Mood.Calm; }
    private float R(float a, float z) => a + (float)rnd.NextDouble() * (z - a); private static float Smooth(float a, float z, float x) { x = Math.Clamp((x - a) / (z - a), 0, 1); return x * x * (3 - 2 * x); }
    private float Px => Size / RoverRenderer.Span; private float FloorY => onWindow && window is { } w ? w.T : Area.B; private float Ground => FloorY - Middle * Px; private float Wide => 27.5f * MathF.Abs(MathF.Cos(b.Yaw * .01745f)) + 44 * MathF.Abs(MathF.Sin(b.Yaw * .01745f));
    public override bool Lively => Dragged || !standing || scene is not null || walking || busy > 0 || sprites.Count > 0 || rays.Count > 0 || Velocity.Length() > 12 || b.Air || Math.Abs(b.LidNow) > .02f; public override string State => scene?.ToString() ?? (Asleep ? "asleep" : "idle");
    public override Vector2 Half => new Vector2(Wide, 60) * Px; public override (float L, float T, float R, float B) Body { get { var p = Clamp(Position); float w = Wide * Px; return (p.X - w, p.Y - (118 - Focus) * Px, p.X + w, p.Y + Middle * Px); } }
    public override Vector2 Clamp(Vector2 p) { float w = Side * Px, l = Area.L, r = Area.R; return new(Math.Clamp(p.X, l + w, Math.Max(l + w, r - w)), Math.Clamp(p.Y, Math.Min(Area.T + (Tall - Focus) * Px, Area.B - Middle * Px), Area.B - Middle * Px)); }
    internal Action<RoverBody>? Try; internal RoverBody Self => b; internal bool Standing => standing; internal RoverScene? Playing => scene; internal int PokeKind => pokeKind; internal string Shown => sayWeight > .5f ? shown : "";
    /// <summary>A place of the picture on the screen, counted from its middle in pixels, and the way back for a chosen depth.</summary>
    private Vector2 To(Vector3 p) => new(p.X * Px, (Focus - p.Z - p.Y * Slope) * Px); private Vector3 From(Vector2 screen, float y = 0) => new((screen.X - Position.X) / Px, y, Focus - (screen.Y - Position.Y) / Px - y * Slope);

    // ---------------------------------------------------------------- orders from outside
    public void Feel(Mood m, float seconds) { Mood = m; moodLeft = seconds; }
    public override void SetMood(Mood m) { UserMood = Mood = m; moodLeft = 0; if (Asleep) { Asleep = false; still = 0; } EndScene(); fidget = m switch { Mood.Happy => (2, 0, 2.6f), Mood.Sleepy => (6, 0, 3), Mood.Bored => (1, 0, 3), Mood.Surprised => (0, 0, 2.4f), _ => (5, 0, 2.8f) }; if (m == Mood.Happy) Hearts(1); }
    public override void Wake() { still = 0; if (!Asleep) return; Asleep = false; Begin(RoverScene.Wake); }
    public override void Main() { bool was = Asleep; Wake(); if (!Dragged) Begin(RoverScene.Delivery); if (was) Mood = UserMood; }
    public override void Come(Vector2 c) { Wake(); EndScene(); Walk(c.X, 95); Say("ЕДУ", 1.6f); } public override void Demo(string id) => Demo(Enum.Parse<RoverScene>(id));
    public void Demo(RoverScene s) { if (Asleep) { Asleep = false; still = 0; } Mood = UserMood; walking = false; if (s == RoverScene.Type) typedFor = LengthOf(s); Begin(s); demo = true; }
    public override void Listen(bool on) { Attend = on; if (!on) return; Wake(); if (scene is not RoverScene.Wake) EndScene(); walking = false; }
    private void Walk(float x, float pace) { goalX = Math.Clamp(x, Left, Right); goalPace = pace; walking = true; goFor = 0; }
    private float Left => (onWindow && window is { } w ? w.L : Area.L) + Side * Px; private float Right => Math.Max(Left, (onWindow && window is { } w ? w.R : Area.R) - Side * Px);
    /// <summary>Words on the glass of the face. The light bars make room for them.</summary>
    private readonly Foley F = new(.8f); private bool aired, open_;
    private void Say(string s, float seconds) { F.Talk(s); say = s; sayLeft = seconds; }
    /// <summary>A click: the answer depends on where it lands.</summary>
    public override void Poke() => Poke(-1);
    internal const int Lidar = 0, Flag = 1, Lid = 2, Glass = 3, Wheels = 4, Wall = 5, Tail = 6;
    internal void Poke(int kind)
    {
        bool was = Asleep; Wake(); idleFor = 0; if (was || !standing) return; int n = kind; if (n < 0) { n = Flat(cur - b.FlagNow) < 13 || Flat(cur - (b.FlagNow with { Z = b.FlagNow.Z - 26 })) < 7 ? Flag : Flat(cur - b.HeadNow) < 13 ? Lidar : cur.Z < 20 ? Wheels : Flat(cur - b.FaceNow) < 19 && MathF.Cos(b.Yaw * .01745f) > .2f ? Glass : Flat(cur - b.TailNow) < 16 && MathF.Cos(b.Yaw * .01745f) < .7f ? Tail : cur.Z > 48 ? Lid : rnd.Next(3) switch { 0 => Wall, 1 => Tail, _ => Lid }; if (n == lastPoke && n > Flag && rnd.Next(3) == 0) n = Wall; }
        lastPoke = pokeKind = n; F.Do(n switch { Glass => "glass", Flag => "star", Lid => "knock", Wheels => "tick", _ => "knock" }, .24f, n == Lid ? .8f : 1); Begin(RoverScene.Poked);
    }

    // ---------------------------------------------------------------- signs, light and things in the air
    private static readonly Vector3 PaperWhite = new(1.15f, 1.12f, 1.02f), PaperYellow = new(1.35f, 1.02f, .26f); private void Paper(int cell, Vector3 p, float size, float turn = 0) => pins.Add(new() { Cell = cell, P = p, Size = size, Turn = turn, Age = 1, Life = 99, Colour = cell == Sprite.Kick ? PaperYellow : PaperWhite });
    private void Emit(int cell, Vector3 p, Vector3 v, float size, float life, Vector3 colour, float pull = 0, float spin = 0, float turn = 0) { if (sprites.Count < 48) sprites.Add(new() { Cell = cell, P = new(Math.Clamp(p.X, -96, 96), p.Y, Math.Min(p.Z, 156)), V = v, Size = size, Life = life, Colour = colour, Pull = pull, Spin = spin, Turn = turn }); }
    private static readonly Vector3 Gold = new(1.6f, 1.2f, .42f), Rose = new(1.5f, .25f, .38f), Blue = new(.5f, 1.1f, 1.6f), Dust = new(.62f, .58f, .52f), White = new(1.4f, 1.4f, 1.35f), Rain = new(.45f, .9f, 1.5f), Leaf = new(.5f, 1.4f, .6f);
    private void Sign(int cell, Vector3 colour, float size = 26) { if (cell == Sprite.Bang) F.Chirp("wow"); else if (cell == Sprite.Ask) F.Chirp("ask"); Emit(cell, b.HeadNow + new Vector3(16, -40, 16), new(3, 0, 8), size, 1.4f, colour, 0, 0, .14f); }
    private void Hearts(int n) { F.Heart(); for (int i = 0; i < n; i++) Emit(Sprite.Heart, b.HeadNow + new Vector3(R(-20, 20), -45, R(6, 18)), new(R(-6, 6), 0, R(14, 24)), R(11, 17), R(1.1f, 1.8f), Rose, 0, R(-.5f, .5f), R(-.3f, .3f)); }
    private void Stars(Vector3 at, int n, float speed, Vector3 colour) { F.Spark(n); for (int i = 0; i < n; i++) { float a = R(0, 6.28f), life = R(.45f, .95f); var v = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * speed * R(.5f, 1); while (life > .2f && (MathF.Abs(at.X + v.X * life) > 96 || at.Z + (v.Z - 30 * life) * life < 7 || at.Z + v.Z * life > 158)) life *= .85f; Emit(Sprite.Star, at with { Y = -50 }, v, R(7, 14), life, colour, -60, R(-4, 4), a); } }
    private void Puffs(float speed, int n) { F.Dust(n); for (int i = 0; i < n; i++) { float s = i % 2 == 0 ? 1 : -1; Emit(Sprite.Puff, new(b.X + s * Wide * .8f, -26, 10), new(s * speed * R(.4f, 1), 0, R(3, 12)), R(9, 17), R(.35f, .75f), Dust); } }
    private void Note(float x = 0) => Emit(rnd.Next(2) == 0 ? Sprite.Note : Sprite.Notes, b.HeadNow + new Vector3(x + R(-26, 26), -45, R(6, 14)), new(R(-12, 12), 0, R(18, 27)), R(16, 24), R(1.1f, 1.7f), rnd.Next(3) switch { 0 => Gold, 1 => Blue, _ => new(1.4f, .5f, .4f) }, 0, R(-.8f, .8f), R(-.25f, .25f));
    private void Beam(Vector3 from, Vector3 dir, float length, float wide, float power, Vector3 colour, float narrow = .16f, bool holo = false) { var side = Vector3.Cross(dir, Vector3.UnitY); float s = side.Length(); if (s < .03f || power < .01f) return; side *= wide / s; var z = dir * length / 2; var c = from + z; rays.Add(new() { Kind = Ray.Beam, M = new(side.X, side.Y, side.Z, 0, 0, 1, 0, 0, z.X, z.Y, z.Z, 0, c.X, c.Y, c.Z, 1), Power = power * Smooth(.03f, .35f, s), A = narrow, B = holo ? 1 : 0, Colour = colour }); }
    private void Disc(int kind, Vector3 at, float size, float power, float a, Vector3 colour, float extra = 0) { if (power < .01f) return; rays.Add(new() { Kind = kind, M = new(size, 0, 0, 0, 0, 1, 0, 0, 0, 0, size, 0, at.X, at.Y, at.Z, 1), Power = power, A = a, B = extra, Colour = colour }); }
    /// <summary>Rings on the floor around the rover.</summary>
    private void Rings(float phase, float size, float power, float sweep) { if (power < .01f) return; rays.Add(new() { Kind = Ray.Radar, M = new(size, 0, 0, 0, 0, 0, 1, 0, 0, size, 0, 0, b.X, 0, .4f, 1), Power = power, A = phase, B = sweep, Colour = RoverBody.Sky }); }
    /// <summary>Head lamps: a beam from each bar along the nose, a glare when they point at the viewer.</summary>
    private void Shine(float power, Vector3 colour, float length = 62) { var d = Vector3.Normalize(b.Ahead + new Vector3(0, 0, -.06f)); for (int s = 0; s < 2; s++) { Beam(b.EyeNow[s] + d * 2, d, length, 17, power * .75f, colour); float to = Math.Clamp(-d.Y, 0, 1); Disc(Ray.Glare, b.EyeNow[s] with { Y = b.EyeNow[s].Y - 4 }, 17, power * MathF.Pow(to, 8) * .8f, 0, colour); } }
    /// <summary>Puts a thing into the picture; turn about the vertical, tip towards the viewer, roll in the plane of the picture, degrees.</summary>
    private void Put(string name, Vector3 at, float size = 1, float turn = 0, float roll = 0, float tip = 0) { if (size > .02f) things.Add((name, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(turn * .01745f) * Matrix4x4.CreateRotationX(tip * .01745f) * Matrix4x4.CreateRotationY(roll * .01745f) * Matrix4x4.CreateTranslation(at))); }
    private void PutIn(string name, Vector3 at, float size = 1, float roll = 0) { if (size > .02f) things.Add((name, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationX(roll * .01745f) * Matrix4x4.CreateTranslation(at) * b.Hull)); } // in the space of the hull

    // ================================================================ one step
    public override void Step(float dt, Vector2 cursor)
    {
        dt = Math.Clamp(dt, 1e-4f, .05f); time += dt; idleFor += dt; Pose.Light = default; cursorNow = cursor; Vector2 cv = (cursor - lastCursor) / Math.Max(dt, .001f); if (lastCursor == default) cv = default; lastCursor = cursor; float speed = cv.Length(); cur = From(cursor, -60); curV += (new Vector3(cv.X, 0, -cv.Y) / Px - curV) * (1 - MathF.Exp(-dt * 12)); float cs = curV.Length();
        bool moved = speed > 3; if (still > 240 && moved && !Asleep) Begin(RoverScene.Hello); still = moved ? 0 : still + dt; busy = cs > 20 ? .8f : Math.Max(0, busy - dt); startleCool -= dt; lidCool -= dt; noseCool -= dt; aboveCool -= dt; courseCool -= dt; if (moodLeft > 0 && (moodLeft -= dt) <= 0) Mood = UserMood; float dist = Flat(cur - b.HeadNow);

        // ---- sleep and waking
        if (Asleep) { if (cs > 25 && dist < 170 || Dragged) Wake(); }
        else if (still > 140 && !Dragged && standing) { EndScene(); idleYaw = MathF.Sign(idleYaw) * R(34, 80); Asleep = true; Mood = Mood.Sleepy; walking = false; fidget = null; }

        rays.Clear(); pins.Clear(); things.Clear(); b.Clear(); Social(dt); Travel(dt); Pet(dt, cv, cs); Circles(dt, cs);
        if (Dragged || !standing) fidget = null; else if (Asleep) Sleep(dt); else { Idle(dt, cs); Choose(dt); }
        RunScene(dt); if (calls) b.FlagLight = Math.Max(b.FlagLight, .5f + .5f * MathF.Sin(time * 5)); if (Dragged || !standing) Carried(dt); if (walking && standing) Road();
        if (cs > 60 && Flat(cur - b.FlagNow) < 11) { b.Whip(Math.Clamp(curV.X * 1.6f, -420, 420) * dt * 12, 0); F.Do("star", .09f, 1.4f, .5f); } // the pointer plucks the flag

        // ---- the words on the glass: the old ones go out, then the new ones light up
        if (sayLeft > 0) { sayLeft -= dt; if (say != shown && sayWeight < .05f) shown = say; } bool same = sayLeft > 0 && say == shown; sayWeight += ((same ? 1 : 0) - sayWeight) * (1 - MathF.Exp(-dt * (same ? 9 : 22))); b.Words = sayLeft > 0 ? 1 : 0;

        Try?.Invoke(b); b.Step(dt, standing ? Velocity.X / Px : 0);
        for (int i = sprites.Count - 1; i >= 0; i--) { var s = sprites[i]; s.Age += dt; s.V.Z += s.Pull * dt; s.P += s.V * dt; s.Turn += s.Spin * dt; if (MathF.Abs(s.P.X) > 97 || s.P.Z > 158) s.Age += dt * s.Life * 5; /* melts before the border */ if (s.Age >= s.Life || MathF.Abs(s.P.X) > 107 || s.P.Z > 168 || s.P.Z < 0) sprites.RemoveAt(i); else sprites[i] = s; }

        // ---- what the picture needs
        float up = standing ? 0 : Math.Max(0, (Ground - Position.Y) / Px); b.Paint(Pose); if (up > 0) for (int i = 0; i < 9; i++) { float k = Math.Clamp(1 - up / 70, 0, 1); Pose.Spots[i].W *= k; }
        Pose.Time = time; Pose.Text = shown; Pose.TextWeight = sayWeight < .02f ? 0 : sayWeight; Pose.Sprites.Clear(); Pose.Sprites.AddRange(pins); Pose.Sprites.AddRange(sprites); Pose.Rays.Clear(); Pose.Rays.AddRange(rays); Pose.Things.Clear(); Pose.Things.AddRange(things);
        if (open_ ? b.LidNow < .07f : b.LidNow > .13f) { open_ = !open_; F.Do(open_ ? "lid_open" : "lid_close", .4f, 1, .5f); } if (b.Air && !aired) F.Hop(); aired = b.Air; float when = at; F.Step(dt, this, scene == RoverScene.Together ? Foley.Key(this, duet, ref when) : Foley.Key(scene), when, (standing ? MathF.Abs(Velocity.X) : Velocity.Length()) / Px, b.Yaw, "rover_drive", standing && !b.Air);
    }
    private static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);

    private void Travel(float dt)
    {
        moving = false; if ((look -= dt) < 0) { look = .25f; var was = window; window = onWindow || !standing ? Window?.Invoke() : null; if (onWindow && (window is not { } w || was is { } v && MathF.Abs(v.T - w.T) > 60 * Px || Position.X < w.L || Position.X > w.R || w.T < Area.T + Tall * Px)) { onWindow = false; standing = false; } } // the window went away from under the wheels
        if (Dragged)
        {
            if (scene is not null) EndScene(); walking = standing = onWindow = false; idleFor = 0; Velocity = (DragTo - Position) * 14; Position += Velocity * dt; var c = Clamp(Position); Position += (c - Position) * (1 - MathF.Exp(-dt * 18));
            float s = MathF.Sign(Velocity.X); if (MathF.Abs(Velocity.X) > 330 * Px && s != shakeSign) { shakeSign = s; shakes++; shakeLeft = .7f; } if ((shakeLeft -= dt) < 0) shakes = 0; if (shakes >= 6) dizzy = 4; return;
        }
        if (!standing)
        {
            float before = Position.Y + Middle * Px; Velocity.Y = Math.Min(Velocity.Y + 1500 * Px * dt, 1500 * Px); Velocity.X = Math.Clamp(Velocity.X, -900 * Px, 900 * Px); Position += Velocity * dt; Sides(); float after = Position.Y + Middle * Px, floor = Area.B; bool top = window is { } w && before <= w.T + 6 * Px && w.T > Area.T + Tall * Px && Position.X > w.L + 40 * Px && Position.X < w.R - 40 * Px && w.T < Area.B - 8 * Px; if (top) floor = window!.Value.T;
            if (after < floor) return; Position.Y = floor - Middle * Px; onWindow = top; standing = true; float hit = Velocity.Y / Px; F.Land(hit); Velocity.Y = 0; b.Bump(-Math.Min(hit / 95, 6)); b.Tilt(R(-40, 40), R(-60, 60)); b.Whip(R(-160, 160), 120); if (hit > 160) { b.Hop(hit * R(.13f, .2f)); Puffs(48, 8); } if (dizzy > 0) { dizzy = 0; Begin(RoverScene.Dizzy); } else if (hit > 620) Begin(RoverScene.Fell); else if (hit > 200) { Say("СТОЮ", 1.4f); } return;
        }
        Position.Y = Ground; Velocity.Y = 0;
        if (Wander && !Attend && !Asleep && scene is null && !walking && !petted && (wanderIn -= dt) < 0) { wanderIn = R(26, 70); for (int i = 0; i < 8; i++) { float x = R(Left, Right); if (MathF.Abs(x - Position.X) > 110 * Px && MathF.Abs(x - cursorNow.X) > 80 * Px && !Covered(new(x, Position.Y))) { Walk(x, R(42, 66)); break; } } }
        float want = glide * Px; if (walking)
        {
            float d = goalX - Position.X, dir = MathF.Sign(d); goFor += dt; float along = dir * MathF.Sin(b.Yaw * .01745f); bool ready = along > .93f || MathF.Abs(d) < 46 * Px && MathF.Abs(along) > .3f; // it turns first and drives then; the last steps it also does backwards
            if (MathF.Abs(d) < 2.5f * Px && MathF.Abs(Velocity.X) < 14 * Px || goFor > 60) { walking = false; idleYaw = MathF.Sign(MathF.Sin(b.Yaw * .01745f)) * R(58, 84); yawIn = R(4, 10); } else { want = !ready || Blocked((int)dir, dt) ? 0 : dir * Math.Min(goalPace * Px, MathF.Abs(d) * 1.9f); moving = ready; }
        }
        Velocity.X += (want - Velocity.X) * (1 - MathF.Exp(-dt * (glide != 0 ? 6 : 3.2f))); if (!walking && glide == 0 && MathF.Abs(Velocity.X) < 2) Velocity.X = 0; Position.X += Velocity.X * dt; Sides(); glide = 0;
    }
    private void Sides() { float w = Side * Px, l = Area.L + w, r = Math.Max(l, Area.R - w); if (Position.X < l || Position.X > r) { Position.X = Math.Clamp(Position.X, l, r); if (MathF.Abs(Velocity.X) > 60 * Px) { F.Wall(MathF.Abs(Velocity.X) / Px); b.Bump(-1.5f); b.Whip(Velocity.X / Px); } Velocity.X *= -.25f; } }
    /// <summary>On the way: turn signal, then straight on; the bow looks along the road.</summary>
    private void Road()
    {
        float d = goalX - Position.X; int dir = MathF.Sign(d); if (dir == 0) return; bool near = MathF.Abs(d) < 46 * Px && MathF.Abs(MathF.Sin(b.Yaw * .01745f)) > .3f; if (!near) { b.Unwind(dir * 79); b.Face = dir * 79; b.TurnPace = 135; } else b.Face = b.Yaw; b.LookAt = new Vector3(b.X + dir * 260, -110, 50); if (!moving) { b.Signal = near ? 0 : dir; b.LookAt = new Vector3(b.X + dir * 200, -160, 60); } else if (MathF.Sign(MathF.Sin(b.Yaw * .01745f)) != dir) b.Reverse = 1;
        b.StripMode = Strip.Waves; b.StripPhase = -time * 7; b.Rev = 1.3f; Shine(.16f, RoverBody.Cool, 54);
    }

    /// <summary>In the hand or in the air: the wheels hang down and go on turning, the face stays calm.</summary>
    private void Carried(float dt)
    {
        b.Clear(); b.Loose = true; float swing = Math.Clamp(-Velocity.X / Px * .045f, -24, 24); if (Dragged) { idleYaw = 64 * MathF.Sin(time * .85f); yawIn = R(1.5f, 4); } b.Unwind(idleYaw); b.Face = idleYaw; b.TurnPace = 110; float turn = b.Yaw * .01745f; /* it turns slowly in the hand, the swing stays in the plane of the picture */ b.Roll = swing * MathF.Cos(turn) + 3 * MathF.Sin(time * 3.1f); b.Pitch = 5 * MathF.Sin(time * 2.3f) - swing * MathF.Sin(turn); b.Slip = Dragged ? 70 : 190; b.LookAt = Dragged ? cur : new Vector3(b.X, -120, -60); b.Open = Dragged ? .85f : 1.1f; b.Shape = Mouth.Line; b.Gape = Dragged ? 0 : .5f; b.Lid = Math.Clamp(Velocity.Length() / Px / 1500 + (Dragged ? 0 : .18f), 0, .45f); b.LidSpeed = 14; b.Signal = 2; if (shakes > 2) b.Shape = Mouth.Spiral;
        if (sayLeft <= 0) { flavour = rnd.Next(100); Say(!Dragged ? "ОПУСКАЮСЬ" : (flavour % 5) switch { 0 => "ЛЕТИМ?", 1 => "ХОРОШО", 2 => "НЕ КАНТОВАТЬ", 3 => "ВЫСОКО", _ => "ЯСНО" }, Dragged ? 2.6f : .7f); }
    }

    /// <summary>A hand that goes to and fro over the lid or the head.</summary>
    private void Pet(float dt, Vector2 cv, float cs)
    {
        if ((strokeLeft -= dt) < 0) { strokes = 0; petted = false; } if (Asleep || Dragged || !standing) return; if (MathF.Abs(cur.X - b.X) > Wide + 4 || cur.Z is < 46 or > 86) return;
        float s = MathF.Sign(cv.X); if (s != 0 && s != strokeSign && cs is > 18 and < 700) { strokes++; strokeSign = s; strokeLeft = 1.2f; if (strokes > 2) { petted = true; if (scene is RoverScene.Poked or null) EndScene(); if (strokes % 4 == 0) Hearts(1); if (strokes == 5) { Feel(Mood.Happy, 4); Say("ПРИЯТНО", 2.4f); } } }
    }
    /// <summary>A pointer that runs in circles around it: the lidar goes round with it until it has had enough.</summary>
    private void Circles(float dt, float cs)
    {
        var d = cur - b.HeadNow; float a = MathF.Atan2(d.Z, d.X), step = a - aroundLast; aroundLast = a; if (step > MathF.PI) step -= 2 * MathF.PI; if (step < -MathF.PI) step += 2 * MathF.PI; float r = Flat(d); if (!Follow || cs < 90 || r is < 18 or > 230 || scene is not null || !standing || Asleep || Attend) { around *= MathF.Exp(-dt * 1.6f); return; } around = MathF.Sign(step) == MathF.Sign(around) || MathF.Abs(around) < .3f ? around + step : around * .8f; if (MathF.Abs(around) > 3.6f * 2 * MathF.PI) { around = 0; Begin(RoverScene.Dizzy); }
    }

    private void Sleep(float dt)
    {
        float a = MathF.Sin(time * 1.1f); b.LookShare = -1; b.Unwind(idleYaw); b.Face = idleYaw; b.TurnPace = 70; b.Open = .05f; b.Blinks = false; b.Light = .5f + .1f * a; b.Tint = RoverBody.Warm; b.StripTint = RoverBody.Sky; b.StripLight = .22f + .16f * a; b.Heave = -2.2f + .5f * a; b.Nod = -12 + a; b.Rev = 0; b.BayLight = 0; b.Lid = .035f * MathF.Max(0, a);
        if ((zIn -= dt) < 0) { zIn = 1.9f; Emit(Sprite.Z, b.HeadNow + new Vector3(14, -40, 10), new(7, 0, 12), R(12, 20), 2.6f, Blue, 0, R(-.2f, .2f), R(-.2f, .2f)); }
    }

    // ================================================================ between the scenes
    /// <summary>A new way to stand, seen from another side: mostly in profile, sometimes half turned, rarely with the face or with the back to the viewer. To: the side of the screen it looks to, 0 for any.</summary>
    private float Stance(int to, bool back)
    {
        if (to == 0) to = rnd.Next(2) * 2 - 1; for (int i = 0; ; i++) { float r = R(0, 1), y = to * (r < .62f ? R(60, 84) : r < .89f ? R(36, 56) : back && r > .92f ? R(112, 152) : R(12, 28)); if (i > 5 || MathF.Abs(y - idleYaw) > 17) return y; }
    }
    private void Idle(float dt, float cs)
    {
        bool mouse = Follow && still < 25; if ((glanceIn -= dt) < 0) { glanceLeft = R(1, mouse ? 1.8f : 3.4f); glanceIn = glanceLeft + R(2.5f, mouse ? 10 : 5); glance = new(R(-220, 220), -150, R(10, 130)); glanceMate = Mate is not null && rnd.Next(2) == 0; } glanceLeft -= dt;
        // ---- the body turns after the mouse, but it takes its time
        int to = watchFor > .5f && busy < .4f && !Attend && Mate is { } g2 ? MathF.Sign(g2.At.X - Position.X) : mouse && MathF.Abs(cur.X - b.X) > 62 ? MathF.Sign(cur.X - b.X) : 0, now = MathF.Sign(idleYaw); if (to != 0 && to != now) { otherSide += dt; if (otherSide > (Attend ? .1f : 1)) { idleYaw = Stance(to, false); otherSide = 0; yawIn = R(6, 13); } } else otherSide = 0;
        // ---- and it never stands the same way for long; whoever comes near does not talk to its back
        if (scene is null && !Attend && !walking && (yawIn -= dt) < 0) { idleYaw = Stance(to != 0 ? to : mouse && rnd.Next(3) > 0 ? now : 0, busy <= 0); yawIn = MathF.Abs(idleYaw) > 100 ? R(3.5f, 6) : R(6, 13); } if (MathF.Abs(idleYaw) > 100 && busy > 0 && Flat(cur - b.HeadNow) < 150) { idleYaw = Stance(now, false); yawIn = R(5, 10); }
        if (fidget is not { What: 8 }) b.Unwind(idleYaw); float open = noseFor > .35f ? 20 : sayLeft > .4f ? 36 : Attend ? 42 : 180; /* the words are on the glass: it turns to the viewer to speak */ b.Face = Math.Clamp(idleYaw, -open, open); b.TurnPace = open < 180 ? 140 : 85; b.LookAt = mouse ? cur : new Vector3(MathF.Sin(b.Yaw * .01745f) * 200, -300, 62); if (glanceLeft > 0 && busy <= 0 && !Attend) b.LookAt = glanceMate && Mate is { } g0 ? See(g0, g0.Head) : glance; if (watchFor > 0 && busy < .4f && !Attend && Mate is { } g1) b.LookAt = See(g1, g1.Head);
        b.Heave = .28f * MathF.Sin(time * 1.5f); b.Shape = Mouth.Line; b.MouthTint = RoverBody.Cool * .8f; b.StripLight = .42f + .16f * MathF.Sin(time * 1.5f);
        switch (Mood)
        {
            case Mood.Calm: b.Open = .92f; b.Smile = .10f; break; case Mood.Bored: b.Open = .55f; b.Smile = -.22f; b.Heave -= .8f; break;
            case Mood.Happy: b.Smile = .9f; b.Tint = RoverBody.Warm; b.MouthTint = RoverBody.Warm; b.StripMode = Strip.Waves; b.StripPhase = -time * 4; b.Roll = 1.1f * MathF.Sin(time * 3); b.Sway = 7 * MathF.Sin(time * 5); break;
            case Mood.Surprised: b.Open = 1.08f; b.Gape = .75f; b.Heave += 1; b.Rev = 2; break; case Mood.Sleepy: b.Open = .30f; b.Light = .8f; b.Rev = .15f; b.Heave -= 1.3f; { float n = MathF.Pow(Math.Max(0, MathF.Sin(time * .5f)), 6); b.Open *= 1 - .8f * n; b.Nod = -10 * n; } break;
        }
        if (Attend || scene is not null) { fidget = null; lidFor = noseFor = aboveFor = 0; if (Attend) b.LookAt = cur; return; }
        if (petted) { b.Open = .35f; b.Smile = 1; b.Tint = b.MouthTint = RoverBody.Pink; b.StripTint = RoverBody.Pink; b.StripLight = .9f; b.Heave = -1.6f + .3f * MathF.Sin(time * 16); b.LookAt = cur; b.Roll = Math.Clamp((cur.X - b.X) * .06f, -3, 3); return; }
        if (walking) return; if (mouse) Mouse(dt, cs); else lidFor = noseFor = aboveFor = 0; Fidget(dt);
        // something rushed past the glass
        if (cs > 1700 && Flat(cur - b.FaceNow) < 100 && startleCool < 0) { startleCool = 12; Begin(RoverScene.Startle); }
    }

    /// <summary>The mouse pointer is a client: over the lid it opens the box, before the glass it is looked at, over the head the lidar measures it.</summary>
    private void Mouse(float dt, float cs)
    {
        bool over = cur.Z is > 60 and < 100 && MathF.Abs(cur.X - b.X) < 34 && cs < 110 && Flat(cur - b.HeadNow) > 14; if (over && lidCool < 0) { lidFor += dt; if (lidFor > .8f) { if (lidFor - dt <= .8f) Say("КЛАДИТЕ", 2); b.Lid = lidFor < 4.4f ? .62f : 0; b.LidSpeed = lidFor < 4.4f ? 7 : 15; b.LookAt = cur; b.StripTint = RoverBody.Mint; b.StripLight = .9f; if (lidFor > 4.4f && lidFor - dt <= 4.4f) { Say("ЗАНЯТО", 1.4f); b.Bump(-1); } if (lidFor > 5) { lidFor = 0; lidCool = 11; } } } else lidFor = Math.Max(0, lidFor - dt * 3);
        bool face = Flat(cur - b.FaceNow) < 17 || noseFor > .35f && MathF.Abs(cur.X - b.X) < 56 && MathF.Abs(cur.Z - b.FaceNow.Z) < 20; if (face && noseCool < 0 && cs < 200) { noseFor += dt; b.LookAt = cur with { Y = -46 }; b.Nod -= 4; b.Pitch = -1.4f; if (noseFor is > 1.3f and < 2) { b.Open = .06f; b.Blinks = false; } if (noseFor > 2.6f) { b.Shape = Mouth.Heart; b.MouthTint = RoverBody.Pink; if (noseFor - dt <= 2.6f) Hearts(1); } if (noseFor > 4.4f) { noseFor = 0; noseCool = 16; } } else noseFor = 0;
        bool above = cur.Z is > 104 and < 170 && MathF.Abs(cur.X - b.X) < 60 && cs < 90; if (above && aboveCool < 0) { aboveFor += dt; if (aboveFor > .7f) { b.Rev = 4.5f; b.Pitch = 2.5f; if (aboveFor - dt <= .7f) Say($"ВЫСОТА {(int)Math.Clamp(cur.Z, 0, 999)}", 2.4f); var d = Vector3.Normalize(cur - b.HeadNow); Beam(b.HeadNow + d * 5, d, Math.Min(60, Flat(cur - b.HeadNow) + 8), 8, .5f * Smooth(.7f, 1, aboveFor), RoverBody.Sky, .5f); if (aboveFor > 5) { aboveFor = 0; aboveCool = 14; } } } else aboveFor = 0;
    }

    /// <summary>Small things it does alone: a turn of the lidar, a sigh of the suspension, a wave of the flag, a wink of the turn lights, a yawn of the lid, a look around with the whole body, a turn on the spot.</summary>
    private void Fidget(float dt)
    {
        if (fidget is null) { if ((fidgetIn -= dt) > 0 || busy > 0) return; fidgetIn = R(3, 9); int what = Mood switch { Mood.Sleepy => rnd.Next(2) == 0 ? 6 : 1, Mood.Happy => rnd.Next(3) switch { 0 => 2, 1 => 4, _ => 8 }, _ => rnd.Next(9) }; fidget = (what, 0, what switch { 0 => 2.4f, 1 => 3, 2 => 2.6f, 3 => 2.4f, 4 => 3, 5 => 2.8f, 7 => 5.4f, 8 => 4.4f, _ => 3 }); return; }
        var (w, t, len) = fidget.Value; float old = t; t += dt; if (t >= len) { fidget = null; return; } fidget = (w, t, len); float k = Smooth(0, .4f, t) * (1 - Smooth(len - .4f, len, t));
        switch (w)
        {
            case 0: b.Rev = .45f + 5 * k; Rings(t / len * 1.3f, 62, .5f * k, 0); b.StripMode = Strip.Dot; b.StripPhase = t * .9f; break;
            case 1: b.Heave = t < 1 ? 1.2f * k : -2.6f * k; b.Open = .5f; if (old < 1.1f && t >= 1.1f) for (int s = -1; s < 2; s += 2) Emit(Sprite.Puff, new(b.X + s * Wide * .8f, -30, 12), new(s * 15, 0, 3), 13, .8f, White); break;
            case 2: b.Sway = 34 * k * MathF.Sin(t * 10.5f); b.LookAt = b.FlagNow; break;
            case 3: b.Signal = 2; b.Smile = .2f; break;
            case 4: for (int i = 0; i < 6; i++) b.Up[i] = 3.2f * k * MathF.Max(0, MathF.Sin(t * 9 - i % 3 * 1.4f)); b.StripMode = Strip.Dot; b.StripPhase = t * 1.4f; break;
            case 5: b.LookShare = -1; b.Pan = 44 * MathF.Sin(t * 2.4f) * k; b.Rev = 1.5f; break;
            case 7: b.Face = idleYaw + 66 * MathF.Sin(t / len * 2 * MathF.PI); b.TurnPace = 130; b.LookShare = .3f; b.Rev = 1.5f; break;
            case 8: b.Face = idleYaw + MathF.Sign(idleYaw) * 360 * Smooth(.2f, 3.9f, t); b.TurnPace = 190; b.LookShare = .5f; b.StripMode = Strip.Dot; b.StripPhase = t * .7f; break;
            default: b.Lid = .16f * k; b.Gape = k; b.Open = 1 - .8f * k; b.Pitch = 2 * k; break;
        }
    }
}

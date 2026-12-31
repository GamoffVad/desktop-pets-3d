using System.Numerics;
namespace Dvadtsatka;

/// <summary>
/// How a pet from a file lives. The file says which motions the model has, what it says and which scenes it plays; everything else is the same for all of them: it stands on the ground, walks, looks at the mouse,
/// is carried and thrown, sleeps, makes room for the others and helps with the notes. What the model cannot do itself is done with the whole body, so even a figure without a single bone is alive.
/// </summary>
internal sealed class GuestBrain : Mind
{
    private const float Focus = GuestRenderer.FocusZ, Span = GuestRenderer.Span; public Guest Self { get; } public GuestPose Pose { get; } = new(); private readonly GuestModel m; private readonly Random rnd; private readonly int head, hand; private readonly bool[] onHead; private readonly float tall; private readonly Bubble[] shape; private readonly float wide;
    private readonly Vector3[] at, at0, size, size0; private readonly Quaternion[] turn, turn0; private readonly Matrix4x4[] where; private Move? clip, clipWas; private float clipAt, clipRate = 1, wasAt, fade = 1; private bool loop = true, wasLoop = true;
    private float time, still, clock = 0, idleIn = 6, walkIn = 9, moodLeft, yaw, yawV, yawTo, look, lookV, nod, nodV, z, vz, squash, squashV, tilt, tiltV, lean, sayLeft, holdLet = -1, watch, stuck, push, typed, typeLast = 9, zz, petFor, petCool, glanceIn = 2, glanceLeft, headNow = 60, bounce; private float? goal; private Vector2 cursor, cursorWas, glance; private string say = ""; private Act? act; private float actAt; private bool said, signed, walking, falling, holding; private string holdKey = ""; private Action? moment; private float momentAt; private readonly Queue<string> recent = new(); private Vector3 handNow, topNow;
    internal float HeadAt => headNow; /* for a picture without signs and words */ internal void Quiet() { Pose.Sprites.Clear(); Pose.TextWeight = 0; } internal string Now => act?.Id ?? (holding ? "hold" : walking ? "walk" : Asleep ? "sleep" : falling ? "fall" : typeLast < 1.2f ? "type" : "stand"); internal float Z => z; internal float Yaw => yaw; internal string Words => sayLeft > 0 ? say : "";
    public GuestBrain(Guest g, int seed = 0)
    {
        Self = g; m = g.Body; rnd = seed == 0 ? new() : new(seed); int n = m.Names.Length; at = new Vector3[n]; at0 = new Vector3[n]; size = new Vector3[n]; size0 = new Vector3[n]; turn = new Quaternion[n]; turn0 = new Quaternion[n]; where = new Matrix4x4[n]; Pose.Skin = new Matrix4x4[m.Bones.Length]; tall = m.High.Z; UserMood = Mood = Mood.Calm; time = R(0, 20); glance = default;
        head = m.Node(g.Head); if (head < 0) head = Array.FindIndex(m.Names, x => x.EndsWith("head", StringComparison.OrdinalIgnoreCase)); if (head < 0) head = Array.FindIndex(m.Names, x => x.Contains("head", StringComparison.OrdinalIgnoreCase)); hand = m.Node(g.Hand); if (hand < 0) hand = Array.FindIndex(m.Names, x => x.Contains("hand", StringComparison.OrdinalIgnoreCase) && (x.Contains("right", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".R") || x.EndsWith("_R")));
        onHead = new bool[n]; if (head >= 0) foreach (int i in m.Order) onHead[i] = i == head || m.Parent[i] >= 0 && onHead[m.Parent[i]]; var b = new List<Bubble>(); foreach (var (a, c) in new[] { (0, 2), (2, 5), (5, 8), (7, 10) }) { float r = Math.Clamp(m.Half[a..c].Max(), tall * .13f, tall * .30f), h = Math.Clamp(tall * (a + c) / 20, r, Math.Max(r, tall - r)); b.Add(new(0, h, r)); } shape = [.. b]; wide = b.Max(x => x.R); Pick("idle", 0); Solve(0);
    }
    private float R(double a, double b) => (float)(a + rnd.NextDouble() * (b - a)); private float Px => Size / Span;
    private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    public override bool Lively => walking || falling || Dragged || act is not null || MathF.Abs(yawV) > 20 || typeLast < 1.2f; public override string State => Asleep ? "Sleep" : Dragged ? "Drag" : act is not null ? "Act" : walking ? "Walk" : "Stand"; public override Vector2 Half => new(wide * Px, tall * .5f * Px);
    public override (float L, float T, float R, float B) Body { get { var p = Clamp(Position); float f = p.Y + Focus * Px; return (p.X - wide * Px, f - tall * Px, p.X + wide * Px, f); } }
    public override Vector2 Clamp(Vector2 p) => new(Math.Clamp(p.X, Area.L + wide * Px, Math.Max(Area.L + wide * Px, Area.R - wide * Px)), Math.Clamp(p.Y, Area.T + (tall - Focus) * Px, Math.Max(Area.T + (tall - Focus) * Px, Area.B - Focus * Px)));
    private Vector2 To(Vector3 p) => new(p.X * Px, (Focus - p.Z) * Px); public override Vector2 Source => Position + (holding && hand >= 0 ? To(handNow) : new(0, (Focus - tall * .8f) * Px));

    // ---- which motion plays
    /// <summary>The motions the person who made the series gave for this occasion, or one of the model with the same name.</summary>
    private Move? For(string key) { if (Self.Clips.TryGetValue(key, out var l) && l.Length > 0) return m.Moves.GetValueOrDefault(l[rnd.Next(l.Length)]); return m.Moves.GetValueOrDefault(key); }
    private bool Pick(string key, float blend = .25f, bool round = true, float rate = 1) { var c = For(key); if (c is null) return false; Set(c, blend, round, rate); return true; }
    private void Set(Move? c, float blend, bool round, float rate = 1) { clipRate = rate; if (c == clip && round && loop) return; clipWas = clip; wasAt = clipAt; wasLoop = loop; clip = c; clipAt = 0; loop = round; fade = blend <= 0 ? 1 : 0; fadeLong = Math.Max(.01f, blend); } private float fadeLong = .25f;
    /// <summary>Motions of the whole body that every guest has.</summary>
    internal static bool Ready(string name) => name is "hop" or "twirl" or "nod" or "shake" or "dance" or "stretch" or "bow";
    private static float ReadyLong(string name) => name switch { "dance" => 5, "stretch" => 2.6f, "twirl" => 1.8f, "hop" => 1.6f, "bow" => 2.2f, _ => 1.6f };
    internal float Lasts(Act a) => a.Length > 0 ? a.Length : m.Moves.TryGetValue(a.Clip, out var c) ? c.Length : ReadyLong(a.Clip.Length > 0 ? a.Clip : a.Id);
    private void Begin(Act a) { walking = false; goal = null; act = a; actAt = 0; said = signed = false; if (m.Moves.TryGetValue(a.Clip, out var c)) Set(c, .22f, a.Length > c.Length + .1f); else Pick("idle"); recent.Enqueue(a.Id); while (recent.Count > Math.Min(6, Self.Acts.Count / 2)) recent.Dequeue(); }
    private void End() { if (act is null) return; act = null; Pick("idle", .3f); idleIn = R(6, 16); }
    private readonly Foley F = new(1.05f);
    private void Say(string s, float sec = 2.2f) { if (s.Length == 0) return; F.Talk(s.ToUpper()); say = s; sayLeft = sec; } private void Say(string key, string or) { var l = Self.Say(key); Say(l.Length > 0 ? l[rnd.Next(l.Length)] : or); }
    private void Sign(string what, int n = 1)
    {
        (int Cell, Vector3 C, float Size)? s = what switch { "star" => (Sprite.Star, new(1.7f, 1.2f, .4f), 15), "heart" => (Sprite.Heart, new(1.7f, .35f, .5f), 17), "note" => (Sprite.Note, new(.5f, 1.3f, 1.7f), 17), "bang" => (Sprite.Bang, new(1.7f, 1.1f, .3f), 24), "ask" => (Sprite.Ask, new(.6f, 1.2f, 1.7f), 24), "z" => (Sprite.Z, new(.7f, 1, 1.5f), 15), "dots" => (Sprite.Dots, new(1, 1.1f, 1.2f), 18), "drop" => (Sprite.Drop, new(.4f, .9f, 1.6f), 12), "puff" => (Sprite.Puff, new(.9f, .9f, .9f), 22), _ => null }; if (s is not { } q) return; if (what is "bang") F.Chirp("wow"); else if (what is "ask") F.Chirp("ask"); else if (what is "star") F.Spark(n * 2); else if (what is "heart") F.Heart();
        for (int i = 0; i < n; i++) if (Pose.Sprites.Count < 40) Pose.Sprites.Add(new() { P = topNow + new Vector3(R(-9, 9), -18, R(-6, 5)), V = new(R(-13, 13), 0, R(12, 24)), Cell = q.Cell, Size = q.Size * R(.8, 1.15), Life = R(1.1, 1.8), Colour = q.C, Turn = R(-.25, .25), Spin = R(-.4, .4) });
    }

    // ---- what the person does
    private void Up() { still = 0; if (!Asleep) return; Asleep = false; Sign("bang"); Say("wake", ""); squashV = 3; Pick("idle"); }
    public override void Wake() => Up(); public override void SetMood(Mood v) { UserMood = Mood = v; moodLeft = 0; if (v != Mood.Sleepy) Up(); else still = Math.Max(still, 40); } private void Feel(Mood v, float s) { Mood = v; moodLeft = s; }
    public override void Poke() { if (Asleep) { Up(); return; } if (holding) return; still = 0; Feel(Mood.Happy, 5); Say("poke", ""); if (For("poke") is { } c) { act = new("poke", "", c.Name, 0, "", 0, "", 0, false); actAt = 0; said = signed = true; walking = false; goal = null; Set(c, .15f, false); } else { if (z <= 0) { vz = 150; F.Hop(); } squashV -= 4; Sign("star", 3); } }
    public override void Main() => Demo(Self.MainAct); public override void Demo(string id) { if (Self.Acts.FirstOrDefault(a => a.Id == id) is { } a) { Up(); Release(); Begin(a); } } public override void Calm() { Up(); act = null; walking = false; goal = null; Release(); Pick("idle"); }
    public override void Come(Vector2 c) { Up(); Release(); act = null; float side = c.X > Position.X ? -1 : 1; Walk(c.X + side * (wide + 24) * Px); Say("come", ""); }
    public override void Typed(int n) { if (n <= 0) return; typed += n; if (typeLast > 1.2f && typed < 3) { typeLast = typeLast > 3 ? 1.3f : typeLast; return; } typeLast = 0; still = 0; bounce = 1; if (act is null && !walking && !holding && !Dragged && !Asleep) Pick("type"); }
    private void Release() { if (!holding) return; holding = false; holdLet = -1; moment = null; if (act is null) Pick("idle", .3f); }
    public override void Work(Chore c, Vector2? a, Action? ready)
    {
        if (c == Chore.Release) { Release(); return; } if (Dragged) { ready?.Invoke(); return; } Up(); End(); walking = false; goal = null; if (a is { } p) { cursor = p; watch = 4; }
        switch (c)
        {
            case Chore.Hold or Chore.Fan or Chore.Open or Chore.Offer or Chore.Bring or Chore.Found: holding = true; holdLet = c is Chore.Bring or Chore.Found ? 6 : -1; holdKey = c == Chore.Fan ? "fan" : c is Chore.Bring or Chore.Found ? "bring" : c == Chore.Open ? "notes" : "hold"; if (!Pick("hold")) Pick("idle"); Say(holdKey, holdKey switch { "fan" => "Выбирайте!", "bring" => "Пора!", "notes" => "Заметки", _ => "" }); break;
            case Chore.Miss: Sign("ask"); break; case Chore.Cheer or Chore.Got: Feel(Mood.Happy, 6); Say("cheer", ""); if (For("cheer") is { } h) { act = new("cheer", "", h.Name, 0, "", 0, "star", 0, false); actAt = 0; said = true; signed = false; Set(h, .2f, false); } else { vz = 150; Sign("star", 4); } break;
            default: Say(c == Chore.Soon ? "soon" : "wave", ""); if (For("wave") is { } w) { act = new("wave", "", w.Name, 0, "", 0, "", 0, false); actAt = 0; said = signed = true; Set(w, .2f, false); } else { squashV = 3; Sign(c == Chore.Soon ? "bang" : "star"); } break;
        }
        moment = ready; momentAt = .45f;
    }
    private void Walk(float x) { goal = Math.Clamp(x, Area.L + wide * Px, Math.Max(Area.L + wide * Px, Area.R - wide * Px)); if (MathF.Abs(goal.Value - Position.X) < 6 * Px) { goal = null; return; } walking = true; stuck = 0; if (!Pick("walk", .2f)) Pick("idle"); }
    private void Halt() { walking = false; goal = null; Velocity.X = 0; if (act is null && !holding) Pick("idle", .25f); walkIn = R(10, 30); }

    // ---- the others
    public override Seen Show(double now)
    {
        float k = Px; bool ground = !Dragged && !falling; float l = Area.L + wide * k, r = Math.Max(l, Area.R - wide * k); return new() { Id = Self.Id, When = now, At = Position, V = Dragged ? default : Velocity, Px = k, Wide = wide, Feet = Focus * k, Shape = [.. shape.Select(b => new Bubble(b.X * k, (Focus - b.Y - z) * k, b.R * k))], Head = To(new(0, 0, headNow + z)), Top = To(topNow), HandL = To(new(-wide, 0, tall * .45f)), HandR = To(new(wide, 0, tall * .45f)), Core = To(new(0, 0, tall * .5f + z)), State = State, Asleep = Asleep, Dragged = Dragged, Attend = Attend || holding, Stands = ground, Free = false, Wander = Wander, Mood = Mood, Area = Area, Floor = (l, r),
            Give = Dragged ? new(.02f, .02f) : Attend || holding ? new(.02f, 0) : falling ? new(1, .6f) : new(1, 0), Wall = new(Position.X <= l + .5f ? -1 : Position.X >= r - .5f ? 1 : 0, ground ? 1 : 0) };
    }
    public override void Nudge(Vector2 s) { Position += s; Position = Clamp(Position); if (!walking && !Dragged && !falling) push += s.X; if (goal is { } g && MathF.Abs(s.X) > .2f) stuck += .02f; }
    public override void Hit(Knock h) { if (Dragged) return; if (h.Speed > 45) { F.Bump(h.Speed); tiltV += Math.Clamp(h.From.X * h.Speed, -260, 260); Sign("star", h.Speed > 150 ? 4 : 2); if (Asleep) Up(); else if (h.Speed > 110) Say("ouch", ""); } }
    public override void Notice(string what, Seen who)
    {
        if (what.StartsWith("snow:")) { if (what.StartsWith("snow:hit")) Hit(new(Math.Min(140, who.V.Length() / Px * .2f), Position - who.At is var d && d.Length() > 1 ? Vector2.Normalize(d) : Vector2.UnitX)); return; }
        if (what.StartsWith("aside:")) { if (!Dragged && !Attend && !holding && !Asleep && Company.Aside(what, Position.X, wide * Px + 6 * Px, Area.L + wide * Px, Area.R - wide * Px, out _) is { } x) { act = null; Walk(x); } return; }
        if (Asleep || Attend || act is not null) return; if (what == "begin:dragged") { watch = 2.5f; cursor = who.At; if (rnd.Next(3) == 0) Sign("ask"); } else if (what is "end:Dance" or "end:Together" && rnd.Next(3) == 0) { Sign("heart", 2); if (z <= 0) vz = 120; }
    }

    // ---- one step
    public override void Step(float dt, Vector2 cur)
    {
        dt = Math.Clamp(dt, .0005f, .05f); time += dt; clock += dt; float moved = Vector2.Distance(cur, cursorWas); cursorWas = cur; watch -= dt; if (watch <= 0) cursor = cur; typeLast += dt; if (typeLast > 2) typed = 0; sayLeft -= dt; bounce *= MathF.Exp(-dt * 6); if (moodLeft > 0 && (moodLeft -= dt) <= 0) Mood = UserMood; float head_ = Vector2.Distance(cur, Position + To(new(0, 0, headNow)));
        if (moved > 1 && head_ < 500 * Px) still = 0; else still += dt; bool near = head_ < 24 * Px && moved > .5f; petFor = near ? petFor + dt : Math.Max(0, petFor - dt * .5f); petCool -= dt; if (petFor > 1.1f && petCool < 0 && !Dragged) { petCool = 9; petFor = 0; Up(); Feel(Mood.Happy, 6); Sign("heart", 3); Say("pet", ""); }
        if (moment is not null && (momentAt -= dt) < 0) { var g = moment; moment = null; g(); } if (holding && holdLet > 0 && (holdLet -= dt) <= 0) Release(); if (typeLast is > 1.2f and < 2 && clip is not null && clip == m.Moves.GetValueOrDefault(Self.Clips.GetValueOrDefault("type")?.FirstOrDefault() ?? "type") && act is null) Pick("idle");
        Travel(dt); if (!Dragged && !falling) Live(dt); Turn(dt); Solve(dt); for (int i = Pose.Sprites.Count - 1; i >= 0; i--) { var s = Pose.Sprites[i]; s.Age += dt; s.P += s.V * dt; s.V *= MathF.Exp(-dt * .8f); s.Turn += s.Spin * dt; if (s.Age > s.Life) Pose.Sprites.RemoveAt(i); else Pose.Sprites[i] = s; }
        Pose.Time = time; Pose.Text = say; Pose.TextWeight = Math.Clamp(sayLeft * 6, 0, 1); Pose.TextAt = new(topNow.X, -30, Math.Min(topNow.Z + 5, Focus + Span / 2 - 28)); if (walking && MathF.Abs(Velocity.X) > 8 * Px) F.Do("step", .16f, 1, .36f); F.Step(dt, this, null, 0, Velocity.Length() / Px, 0, "wind", false);
    }
    /// <summary>Carried, thrown, falling, walking: the place on the screen.</summary>
    private void Travel(float dt)
    {
        float ground = Area.B - Focus * Px; if (Dragged)
        {
            if (!carried) { carried = true; Up(); act = null; Release(); walking = false; goal = null; z = vz = 0; if (!Pick("drag", .15f)) Pick("idle"); Say("drag", ""); } var was = Position; Position += (DragTo - Position) * (1 - MathF.Exp(-dt * 26)); Position = Clamp(Position); var v = (Position - was) / dt; Velocity += (v - Velocity) * (1 - MathF.Exp(-dt * 14)); return;
        }
        if (carried) { carried = false; falling = true; Velocity = Vector2.Clamp(Velocity, new(-2600 * Px), new(2600 * Px)); if (!Pick("fall", .15f)) { } }
        if (Position.Y < ground - 1) falling = true; if (falling)
        {
            Velocity.Y += 1250 * Px * dt; Position += Velocity * dt; float l = Area.L + wide * Px, r = Area.R - wide * Px; if (Position.X < l) { Position.X = l; Velocity.X = MathF.Abs(Velocity.X) * .45f; } if (Position.X > r) { Position.X = r; Velocity.X = -MathF.Abs(Velocity.X) * .45f; } Position.Y = Math.Max(Position.Y, Area.T + (tall - Focus) * Px);
            if (Position.Y >= ground) { Position.Y = ground; float hit = Velocity.Y / Px; F.Land(hit); Velocity.Y = hit > 260 ? -Velocity.Y * .28f : 0; Velocity.X *= .55f; squashV += Math.Min(hit * .016f, 8); if (hit > 120) Sign("puff", 2); if (Velocity.Y == 0) { falling = false; Velocity = default; if (hit < 40) Say("drop", ""); Pick("idle", .2f); walkIn = Math.Max(walkIn, 6); } } return;
        }
        Position.Y = ground; if (!walking) { Velocity = default; if (MathF.Abs(push) > 10 * Px && act is null && !Attend && !holding) { float s = MathF.Sign(push); if (Asleep) Up(); Walk(Position.X + s * (wide * 2 + 40) * Px); } push *= MathF.Exp(-dt * 1.5f); return; } push = 0;
        if (goal is not { } to || Attend) { Halt(); return; } float dir = MathF.Sign(to - Position.X), left = MathF.Abs(to - Position.X), pace = Self.Speed * Px * (Mood switch { Mood.Happy => 1.25f, Mood.Sleepy => .65f, _ => 1 }); foreach (var o in Others) { if (o.Dragged || o.Area != Area) continue; float dx = (o.Where(Crew?.Clock() ?? 0).X - Position.X) * dir, gap = wide * Px + Math.Max(o.Wide, 30) * o.Px + 5 * Px; if (dx <= 0 || dx > gap + 26 * Px) continue; float up = Company.Need(Position, Show(0).Shape, o.At, o.Shape, 6 * Px); if (up <= 0 && dx > gap) continue; if (dx < gap + 3 * Px) { pace = 0; stuck += dt; } else pace *= (dx - gap) / (26 * Px); }
        if (stuck > 1.1f) { Halt(); walkIn = R(4, 9); if (rnd.Next(2) == 0) Sign("dots"); return; } float want = dir * Math.Min(pace, left * 5); Velocity.X += (want - Velocity.X) * (1 - MathF.Exp(-dt * 9)); Position.X += Velocity.X * dt; Position = Clamp(Position); clipRate = Math.Clamp(MathF.Abs(Velocity.X) / Math.Max(1, Self.Speed * Px), .2f, 1.6f); if (left < 2.5f * Px) Halt();
    }
    private bool carried;
    /// <summary>What it does when nobody asks for anything.</summary>
    private void Live(float dt)
    {
        if (act is { } a)
        {
            actAt += dt; float len = Lasts(a); if (!said && actAt >= a.SayAt) { said = true; Say(a.Say, Math.Max(1.6f, Math.Min(3, len - a.SayAt))); } if (!signed && actAt >= Math.Min(a.SayAt, len * .5f)) { signed = true; Sign(a.Sign, 3); } if (!m.Moves.ContainsKey(a.Clip)) Whole(a.Clip.Length > 0 ? a.Clip : a.Id, actAt, len, dt); if (actAt >= len) End(); return;
        }
        if (holding || Attend) { idleIn = Math.Max(idleIn, 3); walkIn = Math.Max(walkIn, 5); return; } if (typeLast < 1.2f) return; if (Asleep) { if ((zz -= dt) < 0) { zz = R(1.6, 2.6); Sign("z"); } return; }
        if (still > (UserMood == Mood.Sleepy ? 45 : 150) && !walking && z <= 0) { Asleep = true; if (!Pick("sleep", .8f)) Pick("idle"); return; } if (walking) return;
        if ((walkIn -= dt) < 0) { walkIn = R(14, 40); if (Wander && Mood != Mood.Sleepy) for (int i = 0; i < 6; i++) { float x = Position.X + R(70, 420) * Px * (rnd.Next(2) * 2 - 1); if (x < Area.L + wide * Px || x > Area.R - wide * Px || Covered(new(x, Position.Y)) || Others.Any(o => o.Area == Area && MathF.Abs(o.At.X - x) < (wide * Px + Math.Max(34, o.Wide) * o.Px) * 1.1f || (o.At.X - Position.X) * (o.At.X - x) < 0 && o.Stands)) continue; Walk(x); return; } }
        if ((idleIn -= dt) < 0) { idleIn = R(9, 24) * (Mood == Mood.Happy ? .7f : Mood == Mood.Sleepy ? 1.6f : 1); var can = Self.Acts.Where(x => x.Weight > 0 && !recent.Contains(x.Id)).ToArray(); if (can.Length == 0) return; float w = R(0, can.Sum(x => x.Weight)); foreach (var x in can) if ((w -= x.Weight) <= 0) { Begin(x); return; } Begin(can[^1]); }
    }
    /// <summary>The ready motions, for models that have none of their own.</summary>
    private void Whole(string name, float t, float len, float dt)
    {
        float k = Smooth(0, .25f, t) * (1 - Smooth(len - .3f, len, t)); switch (name)
        {
            case "hop": if (z <= 0 && t < len - .5f) { vz = 165; squashV -= 2; } break; case "twirl": spin = 360 * Smooth(.1f, len - .2f, t); break; case "nod": addNod = 14 * MathF.Sin(t * 9) * k; if (head < 0) addTilt = 0; break; case "shake": addLook = 26 * MathF.Sin(t * 11) * k; break; case "bow": addNod = 34 * k; addPitch = 14 * k; break;
            case "dance": addTilt = 9 * MathF.Sin(t * 6.2f) * k; if (z <= 0 && k > .5f && MathF.Sin(t * 6.2f) * MathF.Sin((t - dt) * 6.2f) <= 0) { vz = 85; if (rnd.Next(2) == 0) Sign("note"); } addTurn = 24 * MathF.Sin(t * 3.1f) * k; break; case "stretch": squashV -= dt * 26 * MathF.Sin(t / len * MathF.PI); addNod = -16 * k; break;
        }
    }
    private float spin, addNod, addLook, addTilt, addTurn, addPitch;
    /// <summary>Where it faces, and the springs of the body.</summary>
    private void Turn(float dt)
    {
        var to = (cursor - Position) / Px; if ((glanceIn -= dt) < 0) { glanceIn = R(3, 9); glanceLeft = R(.7, 2); glance = Others.Count > 0 && rnd.Next(2) == 0 ? (Others[rnd.Next(Others.Count)].At - Position) / Px : new(R(-200, 200), R(-60, 60)); } glanceLeft -= dt; bool mouse = Follow && still < 40 || Attend || holding || watch > 0; if (!mouse || glanceLeft > 0 && !Attend && !holding) to = glance; float aim = MathF.Atan2(to.X, 150) * 57.3f, down = MathF.Atan2(to.Y - (Focus - headNow), 190) * 57.3f; if (Asleep) { aim = 0; down = 14; }
        yawTo = walking && goal is { } g ? MathF.Sign(g - Position.X) * 66 : Dragged || falling ? 0 : act is not null && m.Moves.ContainsKey(act.Clip) ? Math.Clamp(aim * .25f, -14, 14) : Math.Clamp(aim * .5f, -34, 34) + addTurn; float w = 8; yawV += ((yawTo - yaw) * w * w - 1.9f * w * yawV) * dt; yaw += yawV * dt;
        float share = act is not null && m.Moves.ContainsKey(act.Clip) ? .4f : Asleep ? .6f : 1, lx = Math.Clamp(aim - yaw, -62, 62) * share + addLook, ly = Math.Clamp(down, -30, 26) * share + addNod + (Mood == Mood.Bored && !Attend ? 5 : Mood == Mood.Sleepy ? 11 : 0); lookV += ((lx - look) * 90 - 17 * lookV) * dt; look += lookV * dt; nodV += ((ly - nod) * 90 - 17 * nodV) * dt; nod += nodV * dt;
        if (z > 0 || vz > 0) { vz -= 620 * dt; z += vz * dt; if (z <= 0) { squashV += Math.Min(5, -vz * .02f); z = 0; vz = 0; } } squashV += (-squash * 260 - 13 * squashV) * dt; squash = Math.Clamp(squash + squashV * dt, -.16f, .20f); float lt = Dragged || falling ? Math.Clamp(-Velocity.X / Px * .035f, -24, 24) : walking && For("walk") is null ? 4 * MathF.Sin(time * 11) : addTilt; tiltV += ((lt - tilt) * 120 - 13 * tiltV) * dt; tilt = Math.Clamp(tilt + tiltV * dt, -32, 32);
        if (walking && !m.Moves.ContainsKey(Self.Clips.GetValueOrDefault("walk")?.FirstOrDefault() ?? "walk") && z <= 0) vz = 42; if (act is null || m.Moves.ContainsKey(act.Clip)) spin = 0; addNod = addLook = addTilt = addTurn = 0; lean += (addPitch - lean) * (1 - MathF.Exp(-dt * 10)); addPitch = 0;
    }
    /// <summary>From motions and springs to the matrices of the bones.</summary>
    private void Solve(float dt)
    {
        clipAt += dt * clipRate; if (clip is null) { m.At.CopyTo(at, 0); m.Turn.CopyTo(turn, 0); m.Size.CopyTo(size, 0); } else clip.Sample(clipAt, loop, at, turn, size); if (fade < 1) { fade = Math.Min(1, fade + dt / fadeLong); wasAt += dt; if (clipWas is null) { m.At.CopyTo(at0, 0); m.Turn.CopyTo(turn0, 0); m.Size.CopyTo(size0, 0); } else clipWas.Sample(wasAt, wasLoop, at0, turn0, size0); float k = fade * fade * (3 - 2 * fade); for (int i = 0; i < at.Length; i++) { at[i] = Vector3.Lerp(at0[i], at[i], k); turn[i] = Quaternion.Slerp(turn0[i], turn[i], k); size[i] = Vector3.Lerp(size0[i], size[i], k); } }
        m.Pose(at, turn, size, where); const float D = MathF.PI / 180; if (head >= 0) { var p = where[head].Translation; var r = Matrix4x4.CreateTranslation(-p) * Matrix4x4.CreateRotationZ(-tilt * .25f * D) * Matrix4x4.CreateRotationX(nod * D) * Matrix4x4.CreateRotationY(look * D) * Matrix4x4.CreateTranslation(p); for (int i = 0; i < where.Length; i++) if (onHead[i]) where[i] *= r; }
        float breath = (Asleep ? .012f : .006f) * MathF.Sin(time * (Asleep ? 1.4f : 2.1f)) - squash - .03f * bounce * MathF.Abs(MathF.Sin(time * 14)), sz = 1 + breath, sx = 1 - breath * .55f; float pivot = Dragged || falling ? tall * .8f : 0; if (head < 0) { /* no head to turn: the whole body does it */ }
        var world = Matrix4x4.CreateScale(sx, sx, sz) * Matrix4x4.CreateRotationX((lean + (head < 0 ? nod * .35f : 0) + (Asleep && For("sleep") is null ? 7 : 0)) * D) * Matrix4x4.CreateRotationZ((yaw + spin + (head < 0 ? look * .6f : 0)) * D) * Matrix4x4.CreateTranslation(0, 0, -pivot) * Matrix4x4.CreateRotationY(tilt * D) * Matrix4x4.CreateTranslation(0, 0, pivot + z); var all = m.Fit * world; for (int i = 0; i < Pose.Skin.Length; i++) Pose.Skin[i] = m.Bones[i].Back * where[m.Bones[i].Node] * all;
        topNow = Vector3.Transform(new(0, 0, tall), world); if (head >= 0) { headNow = Math.Clamp(Vector3.Transform(where[head].Translation, all).Z - z, tall * .3f, tall); } else headNow = tall * .75f; if (hand >= 0) handNow = Vector3.Transform(where[hand].Translation, all); float hi = z + (Dragged || falling ? Math.Max(0, (Area.B - Focus * Px - Position.Y) / Px) : 0); Pose.Shade = new(0, 0, wide * (1.5f + hi * .01f), .62f * MathF.Exp(-hi * .035f));
    }
}

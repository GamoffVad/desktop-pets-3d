using System.Diagnostics;
using System.Numerics;
namespace Dvadtsatka;

/// <summary>A round piece of a body: its middle counted from the middle of the picture, in pixels.</summary>
internal readonly record struct Bubble(float X, float Y, float R);
/// <summary>A collision as one of the two feels it: how fast they met (its own centimetres a second) and where the push comes from (points from the other to me).</summary>
internal readonly record struct Knock(float Speed, Vector2 From);
/// <summary>What two pets can play together.</summary>
internal enum Duo { Hello, Five, Dance, Ball, Chase, Ride, Secret, Die, /* with the rover */ Stowaway, Surf, Flag, Lights, Knock, Taxi, Hat, Spot, Push, Race, Toss, Band, Photo, Train, Banter, Leaf, Sticker, /* winter: all three, with a layer of its own for the snow */ Snow, Feast, /* a birthday: a cake, balloons and the name in lights */ Party }

/// <summary>What a pet shows the others: made after every step of its own and never changed afterwards. Head, Top and the hands are counted from the middle of the picture; HandL is the one on the left of the screen.</summary>
internal sealed record Seen
{
    public required string Id; public Vector2 At, V, Give, Wall, Head, Top, HandL, HandR, /* the middle of the body; the rest only the rover has: flag, tail, nose, the near edge of its box and of its lid, front and back */ Core, Flag, Tail, Nose, RimA, RimB, LipA, LipB, /* where snow would lie */ Crown; public /* what it stands on: to the side of the middle, how far back, half its width, how high it is lifted; centimetres of its own */ Vector4[] Steps = []; public float Tilt, Turn; /* of the place where it lies, degrees */ public Vector2? Ball; public Bubble[] Shape = []; public float Px, Wide, Feet, Lid, Lean; /* Feet: the ground under it, from the middle of the picture, pixels; Lid: 0 shut .. 1 open; Lean: how far the head hangs to the right, degrees */ public string State = ""; public bool Asleep, Dragged, Attend, Stands, Free, Wander, /* in the middle of a leap over the rover */ Leaps; public Mood Mood; public int Value; public (float L, float T, float R, float B) Area; public (float L, float R) Floor; public double When;
    /// <summary>Where it is now, if it goes on as it did.</summary>
    public Vector2 Where(double now) => At + V * (float)Math.Clamp(now - When, 0, .05);
}

/// <summary>One common scene. A is the robot, B is Navigator, C is the rover; who does not play is null. All read the same clock, so their moves fit together.</summary>
internal sealed class Duet
{
    public WinterLayout? Layout; /* whose birthday it is, how old; 0: nobody knows */ public (string Name, int Age) Guest = ("", 0);
    public required Duo Kind; public Mind? A, B, C; public required Mind[] Cast; public double Born; public double? T0; public volatile bool Over; public bool Asked; public int Seed; public readonly bool[] Ready = new bool[3]; /// <summary>Those who stood in the way and look on now: the players pass before or behind them.</summary>
    public readonly HashSet<Mind> Past = [];
    /// <summary>Without the rover: Side tells where the robot is, seen from Navigator (1 right, -1 left), Meet is Navigator's place, Gap the way between them. With it: Meet is the place of the rover, Side tells where the joker is, seen from the rover (with three: the robot, Navigator is opposite), Dir the way it drives, Away where it gets, Gap and GapB how far the robot and Navigator are.</summary>
    public int Side = 1, Dir = 1; public float Meet, Gap, GapB, Length, Away, /* the stretch of the ground they need, and when the others were asked to leave it */ From, To; public double Told; /// <summary>Whose window lies on top.</summary>
    public Mind? Front; public bool Pranks => C is not null; public bool Has(Mind m) => A == m || B == m || C == m;
}

/// <summary>
/// All pets that are on the screen now. Every pet steps on its own thread: it leaves a picture of itself here and takes what the others left for it, so nobody ever waits for the lock of another pet.
/// Here they collide, notice each other and agree on what to play together.
/// </summary>
internal sealed class Company
{
    /// <summary>Who plays: A robot, B Navigator, C rover.</summary>
    internal static readonly (Duo Kind, string Name, float Length, float Weight, string Cast)[] Book =
    [
        (Duo.Hello, "Привет", 3.8f, 1, "AB"), (Duo.Five, "Дай пять", 3.4f, 1.3f, "AB"), (Duo.Dance, "Танец", 10.4f, 1.2f, "AB"), (Duo.Ball, "Мячик", 8.4f, 1.3f, "AB"), (Duo.Chase, "Догонялки", 9.6f, 1.2f, "AB"), (Duo.Ride, "Верхом", 12, 1.2f, "AB"), (Duo.Secret, "Секрет", 6.4f, 1, "AB"), (Duo.Die, "Кубик", 6.8f, 1, "AB"),
        (Duo.Stowaway, "Заяц", 14.8f, 2, "AC"), (Duo.Surf, "Сёрфинг", 13, 1.8f, "AC"), (Duo.Flag, "Флажок", 11.6f, 2, "AC"), (Duo.Lights, "Светофор", 13, 1.8f, "AC"), (Duo.Knock, "Тук-тук", 12.2f, 2, "AC"), (Duo.Leaf, "Листок", 11.4f, 2, "AC"),
        (Duo.Taxi, "Такси", 14.8f, 2, "BC"), (Duo.Hat, "Шляпа", 11.6f, 2, "BC"), (Duo.Spot, "Пятно", 11, 2, "BC"), (Duo.Push, "Толкач", 12.4f, 1.8f, "BC"), (Duo.Race, "Гонка", 15, 1.6f, "BC"), (Duo.Banter, "Подколы", 5.8f, 3, "BC"), (Duo.Sticker, "Записка", 12.6f, 2, "BC"),
        (Duo.Toss, "Собачка", 12.6f, 2.4f, "ABC"), (Duo.Band, "Концерт", 12.6f, 2, "ABC"), (Duo.Photo, "Фото", 11.2f, 2.2f, "ABC"), (Duo.Train, "Паровозик", 13, 2, "ABC"), (Duo.Snow, "Снежки", Story.Fight, 0, "ABC"), (Duo.Feast, "Новый год", Story.Long, 0, "ABC"), (Duo.Party, "День рождения", Story.PartyLong, 0, "ABC"),
    ];
    /// <summary>What the menu of a pet offers: the common scenes it plays in, when everybody they need is here.</summary>
    internal static IReadOnlyList<(string Id, string Name)> Menu(string kind, Func<string, bool> here) { static string Id(char c) => c switch { 'A' => "robot", 'B' => "navigator", _ => "rover" }; return [.. Book.Where(b => (Layer || b.Weight > 0) && (b.Weight == 0 || b.Cast.All(c => here(Id(c)))) && (!here(kind) || b.Cast.Any(c => Id(c) == kind))).Select(b => (b.Kind.ToString(), b.Name))]; }
    internal static int Role(Mind m) => m switch { Brain => 0, NavBrain => 1, RoverBrain => 2, _ => 3 + m.Seat }; internal static int Role(string id) => id switch { "robot" => 0, "navigator" => 1, _ => 2 };
    private const double Old = 1.6; /* a pet whose thread was held up for a moment is still there; one that goes away says so (Leave) */ private sealed class Slot { public Seen? Seen; public Vector2 Shift, Kick; public readonly List<Knock> Hits = []; public readonly List<(string What, Seen Who)> News = []; public string Was = ""; public double Typed = -99; }
    private readonly object gate = new(); private readonly Dictionary<Mind, Slot> slots = []; private readonly Random rnd; private readonly Queue<Duo> recent = new(); private volatile Duet? duet; /// <summary>Those who played in one place a moment ago: they slide apart slowly.</summary>
    private readonly HashSet<(Mind, Mind)> apart = []; private int seats; private double squeezed; private double next = 9, pairCool; internal int Knocks; internal float Deepest;
    public (string Name, int Age) Guest = ("", 0); public Func<double> Clock; public volatile bool Together = true, /* there is snow: they may throw it */ Winter; /// <summary>The layer for snow and fire can be shown.</summary>
    internal volatile bool WinterReady = true; // no separate render thread in the windowless tests
    internal static volatile bool Layer = true; internal Duet? Now => duet;
    public Company(int seed = 0, Func<double>? clock = null) { rnd = seed == 0 ? new() : new(seed); var w = Stopwatch.StartNew(); Clock = clock ?? (() => w.Elapsed.TotalSeconds); }
    private double R(double a, double b) => a + rnd.NextDouble() * (b - a);

    public void Join(Mind m) { lock (gate) { slots[m] = new(); m.Seat = seats++; m.Crew = this; next = Math.Max(next, Clock() + 6); } }
    public void Leave(Mind m) { lock (gate) { if (duet is { } d && d.Has(m)) End(true); slots.Remove(m); apart.RemoveWhere(k => k.Item1 == m || k.Item2 == m); } }
    /// <summary>The common scene this pet belongs to.</summary>
    public Duet? Of(Mind m) { return duet is { } d && d.Has(m) ? d : null; }
    /// <summary>The pet whose window must be on top now; null: nobody cares.</summary>
    public Mind? Front => duet?.Front;
    /// <summary>For the layer of snow: the common scene, everybody who is here, the clock.</summary>
    internal (Duet? Duet, List<Seen> All, double Now) Look() { lock (gate) { double now = Clock(); return (duet, [.. slots.Values.Select(s => s.Seen).OfType<Seen>().Where(s => now - s.When < Old)], now); } } /// <summary>The sheet of snow before the pets while it is on the screen, and the two windows under them. A pet that comes to the top stops right below the first one, so it never leaves its place between the sheets.</summary>
    internal (nint Front, nint Back, nint Grip) Sheets { get { lock (gate) return sheets; } set { lock (gate) sheets = value; } } private (nint Front, nint Back, nint Grip) sheets; internal List<nint> Windows() { lock (gate) return [.. slots.Keys.Select(m => m.Handle).Where(h => h != 0)]; }
    /// <summary>A word about the snowballs of the person: to whom, what, where and how fast.</summary>
    internal void Snow(string id, string what, Vector2 at, Vector2 v) { lock (gate) foreach (var s in slots.Values) if (s.Seen is { } x && x.Id == id) s.News.Add((what, x with { At = at, V = v })); }
    /// <summary>One that looks on from its place.</summary>
    public void Stay(Mind m) { lock (gate) duet?.Past.Add(m); } private static (Mind, Mind) Pair(Mind a, Mind b) => Role(a) < Role(b) ? (a, b) : (b, a);
    /// <summary>Do these two play one scene now? Then their touch is meant.</summary>
    public bool Plays(Mind m, int role) => duet is { T0: not null } d && d.Has(m) && d.Cast.Any(x => x != m && Role(x) == role);
    /// <summary>Do these two go to the same scene?</summary>
    public bool Partner(Mind m, int role) => duet is { } d && d.Has(m) && d.Cast.Any(x => x != m && Role(x) == role);
    /// <summary>A word to one of the others only.</summary>
    public void Ask(Mind from, int role, string what) { lock (gate) { if (slots.TryGetValue(from, out var me) && me.Seen is { } s) foreach (var (m, o) in slots) if (Role(m) == role) o.News.Add((what, s)); } }
    /// <summary>The middle of Navigator at the top of his leap over the rover.</summary>
    internal static Vector2 Peak(Seen v, Seen r) => new(r.At.X, r.At.Y + r.Feet - 90 * r.Px - v.Feet);
    /// <summary>How far a body reaches to the right (1) or to the left (-1) of its middle, pixels. The rover is long when it stands sideways.</summary>
    internal static float Reach(Bubble[] a, int dir) { float o = 0; foreach (var x in a) o = Math.Max(o, x.X * dir + x.R); return o; }
    /// <summary>How far the body a at "at" has to go up (pixels) to be clear of the body b at "to".</summary>
    internal static float Need(Vector2 at, Bubble[] a, Vector2 to, Bubble[] b, float air) { float up = 0; foreach (var x in a) foreach (var y in b) { float r = x.R + y.R + air, dx = at.X + x.X - to.X - y.X; if (MathF.Abs(dx) < r) up = Math.Max(up, MathF.Sqrt(r * r - dx * dx) - (to.Y + y.Y - at.Y - x.Y)); } return up; }
    public void Tell(Mind from, string what) { lock (gate) { if (slots.TryGetValue(from, out var me) && me.Seen is { } s) foreach (var (m, o) in slots) if (m != from) o.News.Add((what, s)); } }

    /// <summary>Before a step: what happened to me since the last one. Called inside the lock of the pet.</summary>
    public void Before(Mind m)
    {
        Vector2 shift, kick; Knock[] hits; (string, Seen)[] news; Seen? mate = null;
        lock (gate)
        {
            if (!slots.TryGetValue(m, out var me)) return; double now = Clock(); shift = me.Shift; kick = me.Kick; hits = [.. me.Hits]; news = [.. me.News]; me.Shift = me.Kick = default; me.Hits.Clear(); me.News.Clear();
            Array.Clear(m.Crowd); m.Others.Clear(); foreach (var (o, s) in slots) if (o != m && s.Seen is { } q && now - q.When < Old) { m.Others.Add(q); if (Role(o) < 3) m.Crowd[Role(o)] = q; if (mate is null || Vector2.Distance(q.At, m.Position) < Vector2.Distance(mate.At, m.Position)) mate = q; }
            if (duet is { } d && d.Has(m) && (d.Cast.Length == 2 ? d.Cast[0] == m ? d.Cast[1] : d.Cast[0] : m == d.C ? null : d.C) is { } with && slots.GetValueOrDefault(with)?.Seen is { } w) mate = w; // in a common scene the nearest one is the partner
        }
        var layout = Of(m)?.Layout;
        if (layout is not null) layout.Apply(m);
        else if (m.SceneSize is not null) { m.SceneSize = null; m.Position = m.Clamp(m.Position); }
        m.Mate = mate; if (shift != default) m.Nudge(shift); m.Velocity += kick; foreach (var h in hits) m.Hit(h); foreach (var (what, who) in news) m.Notice(what, who);
    }

    /// <summary>After a step: shows the pet to the others and settles who pushes whom.</summary>
    public void After(Mind m)
    {
        lock (gate)
        {
            if (!slots.TryGetValue(m, out var me)) return; double now = Clock(); var s = m.Show(now); string state = s.Dragged ? "dragged" : s.State;
            if (state != me.Was) { if (me.Was == "Type") me.Typed = now; foreach (var (o, q) in slots) if (o != m) { q.News.Add(("end:" + me.Was, s)); q.News.Add(("begin:" + state, s)); } me.Was = state; }
            foreach (var (o, q) in slots) if (o != m && q.Seen is { } t && now - t.When < Old && t.Area == s.Area) s = Touch(m, me, s, o, q, t, now); me.Seen = s; Direct(now);
        }
    }

    /// <summary>Two bodies must not go through each other. Each gives way as far as it can: one that stands on the ground only sideways, one in the user's hand or at the edge of the screen hardly at all.</summary>
    private Seen Touch(Mind m, Slot me, Seen s, Mind w, Slot o, Seen q, double now)
    {
        bool mine = duet?.Has(m) == true, his = duet?.Has(w) == true; if (mine && his && duet is { T0: not null } && (duet.Pranks || duet.Kind == Duo.Ride)) return s; if ((s.Leaps || q.Leaps) && Role(m) is 1 or 2 && Role(w) is 1 or 2) return s; var pair = Pair(m, w); bool past = apart.Contains(pair); var at = q.Where(now) + o.Shift; float deep = 0; Vector2 n = default;
        foreach (var a in s.Shape) foreach (var b in q.Shape) { var d = s.At + new Vector2(a.X - b.X, a.Y - b.Y) - at; float l = d.Length(), over = a.R + b.R - l; if (over > deep) { deep = over; n = l > .01f ? d / l : -Vector2.UnitY; } }
        if (mine && his && duet is { T0: null }) deep -= 13 * Math.Min(s.Px, q.Px); // the places of a scene may be a little closer than strangers stand: they are about to touch each other
        float aside = s.At.X - at.X; if (n.X * aside < 0 && MathF.Abs(aside) > 1) n.X = -n.X; // bodies of several circles: always apart from the middle of the other one, else two that stand inside each other are pushed to and fro and stay there
        if (past)
        {   // the scene is over and they are still close: slowly to both sides
            if (deep <= 0 || s.Dragged || q.Dragged) { apart.Remove(pair); return s; } if (MathF.Abs(n.X) < .35f) n = Vector2.Normalize(n + new Vector2(s.At.X >= at.X ? .5f : -.5f, 0)); var a = Free(s, n); var b = Free(q, -n); float ka = n.X * n.X * a.X + n.Y * n.Y * a.Y, kb = n.X * n.X * b.X + n.Y * n.Y * b.Y, sum = ka + kb; if (sum < 1e-4f) return s; float go_ = Math.Min(deep * .5f, 1.6f * Math.Max(s.Px, q.Px)) / sum; m.Nudge(new Vector2(n.X * a.X, n.Y * a.Y) * go_); o.Shift -= new Vector2(n.X * b.X, n.Y * b.Y) * go_; return s with { At = m.Position };
        }
        if (deep <= 0) return s; if (duet is { T0: not null } && mine != his && Role(mine ? w : m) > 2 && deep > 9 && (mine ? q : s) is { Wall.X: not 0 } own && own.Wall.X * (mine ? -n.X : n.X) > 0) { End(true); mine = his = false; } /* a guest in the corner has nowhere to go: the players have run into it, their scene is over */ if (duet is { T0: not null } && mine != his) { if (mine) s = s with { Give = default }; else q = q with { Give = default }; } if (duet is { T0: not null } g && mine != his && deep > 5 && now > squeezed && (mine ? q : s).Stands) { squeezed = now + 2; float l_ = float.MaxValue, r_ = float.MinValue; foreach (var x in g.Cast) if (slots.GetValueOrDefault(x)?.Seen is { } z) { l_ = Math.Min(l_, z.At.X - 66 * z.Px); r_ = Math.Max(r_, z.At.X + 66 * z.Px); } (mine ? o : me).News.Add((FormattableString.Invariant($"aside:{l_:0}:{r_:0}"), mine ? s : q)); } // the players came to the one who looks on: he steps away from them
        Deepest = Math.Max(Deepest, deep); if (MathF.Abs(n.X) < .2f) n = Vector2.Normalize(n + new Vector2(s.At.X >= at.X ? .28f : -.28f, 0)); // nobody balances on a helmet, he slides off
        static Vector2 Free(Seen x, Vector2 n) => new(x.Wall.X != 0 && x.Wall.X * n.X > 0 ? 0 : x.Give.X, x.Wall.Y != 0 && x.Wall.Y * n.Y > 0 ? 0 : x.Give.Y); var gm = Free(s, n); var go = Free(q, -n); float km = n.X * n.X * gm.X + n.Y * n.Y * gm.Y, ko = n.X * n.X * go.X + n.Y * n.Y * go.Y, k = km + ko; if (k < 1e-4f) return s;
        const float soft = .55f; m.Nudge(new Vector2(n.X * gm.X, n.Y * gm.Y) * (deep * soft / k)); o.Shift -= new Vector2(n.X * go.X, n.Y * go.Y) * (deep * soft / k);
        float closing = -Vector2.Dot(s.V - q.V - o.Kick, n), speed = closing / Math.Min(s.Px, q.Px); if (closing > 0) { float j = (1 + (speed > 55 ? .5f : 0)) * closing / k; m.Velocity += new Vector2(n.X * gm.X, n.Y * gm.Y) * j; o.Kick -= new Vector2(n.X * go.X, n.Y * go.Y) * j; }
        if (speed > 28 && now > pairCool) { pairCool = now + .8; Knocks++; me.Hits.Add(new(closing / s.Px, n)); o.Hits.Add(new(closing / q.Px, -n)); if (duet is null && speed > 60 && Together && rnd.Next(5) < 2) next = Math.Min(next, now + 3.2); } // after a bump they often make it up
        return s with { At = m.Position, V = m.Velocity };
    }

    // ---------------------------------------------------------------- who plays what
    private void End(bool broken)
    {
        if (duet is not { } d) return; d.Over = true; duet = null; Mind[] near = [.. d.Cast, .. d.Past]; for (int i = 0; i < near.Length; i++) for (int j = i + 1; j < near.Length; j++) if (Role(near[i]) != Role(near[j])) apart.Add(Pair(near[i], near[j]));
        bool rover = slots.Keys.Any(m => m is RoverBrain); next = Clock() + (broken ? R(12, 26) : rover ? R(11, 30) : R(26, 65)); if (broken && d.T0 is not null) foreach (var m in d.Cast) if (slots.TryGetValue(m, out var s) && d.Cast.Where(x => x != m).Select(x => slots.GetValueOrDefault(x)?.Seen).FirstOrDefault(x => x is not null) is { } o) s.News.Add(("left", o));
    }
    private Seen? Now_(Mind? m, double now) => m is not null && slots.GetValueOrDefault(m)?.Seen is { } s && now - s.When <= Old ? s : null; private Mind? Who(int role) => slots.Keys.FirstOrDefault(m => Role(m) == role);
    private void Direct(double now)
    {
        if (duet is { } d)
        {
            foreach (var m in d.Cast) if (Now_(m, now) is not { } s || now - d.Born > .5 && s.State != "Together") { End(true); return; }
            if (d.T0 is not { } t)
            {
                bool winter = d.Kind is Duo.Feast or Duo.Snow or Duo.Party;
                if (winter && !Layer) { End(true); return; }
                if (d.Cast.All(m => d.Ready[Role(m)]))
                {
                    // The shader compiler can take longer than the walk, especially on the first offline launch.
                    if (!winter || WinterReady) d.T0 = now;
                    else if (now - d.Born > 90) End(true);
                }
                else if (now - d.Born > 14) End(true);
                else if (d.Kind != Duo.Banter && now - d.Told > 1.2)
                {
                    d.Told = now;
                    foreach (var (m, s) in slots)
                        if (!d.Has(m) && s.Seen is { } z && MathF.Abs(z.V.X) < 12 * z.Px) Clear(d, m, s);
                }
            }
            else if (now - t > d.Length) End(false);
            return;
        }
        if (now < next || !Together) return; next = now + 1; Mind? a = Who(0), b = Who(1), c = Who(2); var see = new[] { Now_(a, now), Now_(b, now), Now_(c, now) }; bool typed = a is not null && b is not null && now - slots[a].Typed < 6 && now - slots[b].Typed < 6;
        var can = Book.Where(x => (x.Weight > 0 || x.Kind == Duo.Snow && Winter) && x.Cast.All(q => see[q - 'A'] is { Free: true }) && !recent.Contains(x.Kind) && (x.Cast.All(q => see[q - 'A']!.Mood != Mood.Sleepy) || x.Kind is Duo.Hello or Duo.Secret or Duo.Five or Duo.Spot or Duo.Banter or Duo.Hat) && Fits(x.Kind, x.Cast, see, false)).ToArray();
        if (can.Length == 0) { if (rnd.Next(6) == 0) recent.TryDequeue(out _); return; } var pick = can[0]; double w = R(0, can.Sum(x => (x.Weight > 0 ? x.Weight : 1.5f))); foreach (var x in can) if ((w -= (x.Weight > 0 ? x.Weight : 1.5f)) <= 0) { pick = x; break; } if (typed && see[0]!.Free && see[1]!.Free && Fits(Duo.Five, "AB", see, true)) pick = Book.First(x => x.Kind == Duo.Five); Begin(pick.Kind, pick.Cast, see, now, false);
    }
    private static float GapOf(Seen r, Seen v) => r.Wide * r.Px + (v.Wide + 5) * v.Px;
    private bool Fits(Duo k, string cast, Seen?[] see, bool asked)
    {
        if (see[2] is { } c && cast.Contains('C')) return Stage_(k, cast, see, asked) is not null; if (see[0] is not { } r || see[1] is not { } v || r.Area != v.Area) return false; bool walk = v.Wander || asked; float gap = GapOf(r, v), room = v.Floor.R - v.Floor.L; if (!walk && MathF.Abs(r.At.X - v.At.X) > 3.2f * gap) return false; // those who may not walk about play only with a neighbour
        if (gap > r.Area.R - r.Area.L - 160 * r.Px) return false; float up = v.At.Y + v.Top.Y - r.Area.T; return k switch { Duo.Ball => gap / v.Px < 74 && r.Px < 1.7f * v.Px, Duo.Chase => walk && room > 5 * gap, Duo.Ride => walk && room > 3 * gap && up > 185 * r.Px, _ => true };
    }
    /// <summary>Finds the places for a scene with the rover: everybody stays on the screen all the time. Null: there is no room, or the sizes do not fit.</summary>
    private static (int Side, int Dir, float Meet, float Far, float Gap, float GapB, float L, float R)? Stage_(Duo k, string cast, Seen?[] see, bool asked)
    {
        var c = see[2]!; var r = cast.Contains('A') ? see[0] : null; var v = cast.Contains('B') ? see[1] : null; if (r is not null && r.Area != c.Area || v is not null && (v.Area != c.Area || !v.Leaps && MathF.Abs(v.At.Y + v.Feet - c.At.Y - c.Feet) > 6)) return null; float side_ = 54 * c.Px, hr = r is null ? 0 : 80 * r.Px, hv = v is null ? 0 : 49 * v.Px, gr = r is null ? 0 : 44 * c.Px + 54 * r.Px, gb = v is null ? 0 : 52 * c.Px + 36 * v.Px;
        if (r is not null && k is Duo.Stowaway or Duo.Knock && r!.Px > .74f * c.Px || k is Duo.Surf && r!.Px > 1.1f * c.Px || k is Duo.Taxi && v!.Px > 1.4f * c.Px || k is Duo.Toss or Duo.Hat && Math.Max(gr, gb) > 106 * c.Px) return null; // too large for the box, the lid or the picture
        if (k is Duo.Surf or Duo.Lights or Duo.Taxi or Duo.Stowaway or Duo.Leaf && c.At.Y + c.Feet - c.Area.T < 78 * c.Px + 190 * (r?.Px ?? v!.Px * .7f)) return null; if (k == Duo.Banter) return MathF.Abs(v!.At.X - c.At.X) < 700 * c.Px ? (v.At.X >= c.At.X ? 1 : -1, 1, c.At.X, 0, 0, MathF.Abs(v.At.X - c.At.X), 0, 0) : null;
        float lo = Math.Max(c.Area.L, c.Floor.L - side_), hi = Math.Min(c.Area.R, c.Floor.R + side_); int now = r is not null && v is not null ? r.At.X >= v.At.X ? 1 : -1 : (r ?? v)!.At.X >= c.At.X ? 1 : -1, wide = hi - c.At.X > c.At.X - lo ? 1 : -1; if (k == Duo.Train) gr = gb + 34 * v!.Px + 54 * r!.Px; bool snow = k is Duo.Snow or Duo.Feast or Duo.Party; if (snow) { gb = Story.NavX * c.Px; gr = Story.HomeX * c.Px; if (r!.Px > 1.15f * c.Px || r.Px < .28f * c.Px || v!.Px > 1.7f * c.Px || v.Px < .45f * c.Px || c.At.Y + c.Feet - c.Area.T < 250 * c.Px + 74 * r.Px) return null; }
        foreach (float big in new[] { 1, .8f, .6f }) foreach (int turn in new[] { 1, -1 }) foreach (int other in new[] { 1, -1 })
        {
            if (big < 1 && k is not (Duo.Surf or Duo.Taxi or Duo.Train or Duo.Race)) continue; int side = k == Duo.Flag ? -1 : now * other, dir = wide * turn; if (k == Duo.Flag && other < 0) continue; if (k is Duo.Race) dir = side; if (k == Duo.Train) side = -dir; if (k is Duo.Push) dir = -side; if (k == Duo.Lights) dir = side;
            float far = k switch { Duo.Surf => dir * 430 * c.Px, Duo.Taxi => dir * 380 * c.Px, Duo.Train => dir * 440 * c.Px, Duo.Race => dir * 330 * c.Px, _ => 0 } * big; if (k == Duo.Lights) far = side * 2.15f * gr; if (k == Duo.Push) far = dir * 210 * c.Px; float l = Math.Min(0, far) - side_, h = Math.Max(0, far) + side_; void Add(float x, float half) { l = Math.Min(l, x - half); h = Math.Max(h, x + half); }
            if (r is not null) Add(side * gr, hr); if (v is not null) Add((r is null || k == Duo.Train ? side : -side) * gb, hv); if (k == Duo.Surf) Add(far + dir * 1.25f * gr, hr); if (k == Duo.Taxi) Add(far + dir * gb, hv); if (k == Duo.Knock) Add(-side * gr, hr); if (k == Duo.Flag) Add(side * 1.5f * gr, hr); if (k == Duo.Race) { Add(far + side * gb, hv); Add(far + 2.15f * side * gb, side_); }
            float a = Math.Max(lo - l, c.Floor.L), b = Math.Min(hi - h, c.Floor.R); if (a > b) continue; float meet = Math.Clamp(c.At.X, a, b); if (!asked && !c.Wander && (MathF.Abs(meet - c.At.X) > 30 * c.Px || v is not null && MathF.Abs(v.At.X - c.At.X) > 2.6f * gb)) continue; return (side, dir, meet, far, gr, gb, meet + l, meet + h);
        }
        return null;
    }
    /// <summary>From the menu. False when somebody is missing.</summary>
    public bool Ask(Duo k)
    {
        lock (gate)
        {
            bool resizing = duet?.Layout is not null;
            End(false); double now = Clock(); var x = Book.First(b => b.Kind == k); var see = new Seen?[3]; for (int i = 0; i < 3; i++) if (Who(i) is { } m) see[i] = slots[m].Seen; if (x.Cast.Any(q => see[q - 'A'] is null)) return false;
            if (k is Duo.Feast or Duo.Snow or Duo.Party)
            {
                if (!Layer || see.Any(s => s!.Dragged)) return false;
                WinterLayout? layout = null;
                if (resizing || !Fits(k, x.Cast, see, true))
                {
                    layout = WinterLayout.Fit(see);
                    if (!Fits(k, x.Cast, see, true)) return false;
                }
                Begin(k, x.Cast, see, now, true, layout);
                return duet?.Kind == k;
            }
            if (!Fits(k, x.Cast, see, true)) { var y = Book.Where(b => b.Cast == x.Cast && Fits(b.Kind, b.Cast, see, true)).ToArray(); if (y.Length == 0) return false; x = y[0]; } Begin(x.Kind, x.Cast, see, now, true); return true;
        }
    }
    private void Begin(Duo k, string cast, Seen?[] see, double now, bool asked, WinterLayout? layout = null)
    {
        recent.Enqueue(k); while (recent.Count > (slots.Count > 2 ? 9 : 4)) recent.Dequeue(); Mind? a = cast.Contains('A') ? Who(0) : null, b = cast.Contains('B') ? Who(1) : null, c = cast.Contains('C') ? Who(2) : null; Mind[] all = [.. new[] { a, b, c }.OfType<Mind>()]; float length = Book.First(x => x.Kind == k).Length, from, to;
        if (c is not null)
        {
            if (Stage_(k, cast, see, asked) is not { } p) return; from = p.L; to = p.R; duet = new() { Kind = k, A = a, B = b, C = c, Cast = all, Born = now, Layout = layout, Guest = Guest, Side = p.Side, Dir = p.Dir, Meet = p.Meet, Away = p.Meet + p.Far, Gap = p.Gap, GapB = p.GapB, Length = length, Asked = asked, Seed = rnd.Next(1000), Front = k switch { Duo.Stowaway or Duo.Surf or Duo.Flag or Duo.Lights or Duo.Leaf or Duo.Feast or Duo.Snow or Duo.Party => a, Duo.Taxi or Duo.Spot or Duo.Push or Duo.Sticker => b, Duo.Banter => null, _ => c } };
        }
        else
        {
            var (r, v) = (see[0]!, see[1]!); float gap = GapOf(r, v), dx = r.At.X - v.At.X; int side = dx >= 0 ? 1 : -1; float lo = Math.Max(v.Floor.L, v.Area.L + 34 * v.Px), hi = Math.Min(v.Floor.R, v.Area.R - 34 * v.Px), wall = 80 * r.Px; if (k == Duo.Chase) side = v.At.X - lo > hi - v.At.X ? 1 : -1; // the runner starts towards the open side
            float Lo(int s) => Math.Max(lo, s < 0 ? v.Area.L + wall + gap : lo); float Hi(int s) => Math.Min(hi, s > 0 ? v.Area.R - wall - gap : hi); if (Hi(side) < Lo(side)) side = -side; float free = MathF.Abs(dx) - gap, meet = v.At.X + (v.Wander || asked ? Math.Clamp(free, -gap, 900 * v.Px) * .45f * (dx >= 0 ? 1 : -1) : 0); meet = Math.Clamp(meet, Math.Min(Lo(side), Hi(side)), Math.Max(Lo(side), Hi(side)));
            duet = new() { Kind = k, A = a, B = b, Cast = all, Born = now, Side = side, Meet = meet, Gap = gap, Length = length, Asked = asked, Seed = rnd.Next(1000), Away = Math.Clamp(meet - side * (float)R(420, 760) * v.Px, lo, hi), Front = k == Duo.Ride ? a : null }; from = Math.Min(meet - 60 * v.Px, Math.Min(meet + side * (gap + 70 * r.Px), k is Duo.Chase or Duo.Ride ? duet.Away - 60 * v.Px : meet)); to = Math.Max(meet + 60 * v.Px, Math.Max(meet + side * (gap + 70 * r.Px), k is Duo.Chase or Duo.Ride ? duet.Away + 60 * v.Px : meet));
        }
        duet.From = from; duet.To = to; duet.Told = now;
        // somebody who cannot make room is in the way: not now
        if (!asked && k != Duo.Banter) foreach (var (m, s) in slots) if (!all.Contains(m) && Role(m) != 0 && s.Seen is { } z && now - z.When < Old && z.Area == slots[all[0]].Seen!.Area) { float half = (Role(m) switch { 1 => 40, 2 => 62, _ => z.Wide + 6 }) * z.Px; if (z.At.X + half < from || z.At.X - half > to) continue; bool stuck = false; if (z.Asleep || z.Dragged || z.Attend || !z.Stands || !z.Wander || Aside(FormattableString.Invariant($"aside:{from:0}:{to:0}"), z.At.X, half, z.Floor.L, z.Floor.R, out stuck) is null && stuck) { duet = null; next = now + 4; return; } }
        if (k != Duo.Banter) foreach (var (m, s) in slots) if (!all.Contains(m)) Clear(duet, m, s); // the third one makes room and looks on
    }
    private void Clear(Duet d, Mind m, Slot s) { if ((d.Asked || m.Wander) && slots.GetValueOrDefault(d.Cast[0])?.Seen is { } w) s.News.Add((FormattableString.Invariant($"aside:{d.From:0}:{d.To:0}"), w)); }
    /// <summary>A place on the ground outside the given stretch, or null when the one who asks is not in the way or has nowhere to go.</summary>
    internal static float? Aside(string news, float x, float half, float lo, float hi, out bool stuck) { stuck = false; var q = news.Split(':'); float a = float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) - half, b = float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture) + half; if (x < a || x > b) return null; bool l = a >= lo, r = b <= hi; stuck = !l && !r; return l && (!r || x - a < b - x) ? Math.Max(lo, a - 8) : r ? Math.Min(hi, b + 8) : null; }

    // ---- shared clocks of the scenes with the rover
    /// <summary>The robot plays a traffic light: 0 red, 1 yellow, 2 green, -1 it only laughs.</summary>
    internal static int Lamp(float t) => t switch { < .6f => -1, < 3.2f => 0, < 4 => 1, < 4.8f => 2, < 5.9f => 0, < 6.25f => 2, < 6.5f => 0, < 6.75f => 2, < 7.2f => 0, _ => -1 };
    /// <summary>The parcel that is thrown over the rover: who throws (0 robot, 1 Navigator), who catches (2: the box of the rover), when and how long.</summary>
    internal static readonly (float At, float Long, int From, int To)[] Throws = [(1.3f, .9f, 1, 0), (2.6f, .9f, 0, 1), (3.8f, .85f, 1, 0), (5, .8f, 0, 1), (6.1f, .75f, 1, 0), (7.5f, 1.15f, 0, 2)];
    /// <summary>Who has the parcel, or who will get it: at time t, with the part of the flight that is done (0 in the hands).</summary>
    internal static (int From, int To, float Q, float High) Toss(float t) { int who = 1; foreach (var x in Throws) { if (t < x.At) return (who, who, 0, 0); if (t < x.At + x.Long) return (x.From, x.To, (t - x.At) / x.Long, x.To == 2 ? 46 : 44); who = x.To; } return (who, who, 0, 0); }
    /// <summary>What Navigator says to the rover, and what it answers.</summary>
    internal static readonly (string Ask, string Answer)[] Talk = [("ТЫ СПИШЬ?", "РАБОТАЮ"), ("ЧТО В КОРОБКЕ?", "СЮРПРИЗ"), ("УЛЫБНИСЬ!", "УЛЫБАЮСЬ"), ("А ГДЕ РУКИ?", "ДОМА ЗАБЫЛ"), ("ДОГОНЯЙ!", "УСПЕЕТСЯ"), ("ЭЙ, КОРОБКА!", "ДА, ЧАЙНИК?"), ("БИ-БИП!", "И ВАМ"), ("АНЕКДОТ?", "ЭТО ТЫ"), ("ТОРМОЗИШЬ!", "ПО ПРАВИЛАМ"), ("ТЫ ПЫЛЕСОС?", "САМ ТЫ"), ("ПОИГРАЕМ?", "Я ИГРАЮ"), ("СКУЧНО!", "ТИХО. ХОРОШО")];

    /// <summary>The ball that goes from helmet to helmet: where it is at time t, in the space of Navigator (centimetres). Hit counts the touches: 0 he throws, 1 the robot, 2 Navigator again ...</summary>
    internal static (Vector3 P, int Hit, float Q) Pass(float t, Vector3 hold, Vector3 mine, Vector3 his)
    {
        const float first = .95f, lap = .78f; if (t < first) return (hold, -1, 0); float u = (t - first) / lap; int n = (int)u; if (n >= Passes) { float q = Math.Min(1, (u - Passes) / 1.25f); return (Vector3.Lerp(his, hold, q) + new Vector3(0, 0, 4 * 27 * q * (1 - q)), Passes, q); } u -= n; var a = n == 0 ? hold : n % 2 == 1 ? his : mine; var b = n % 2 == 0 ? his : mine; return (Vector3.Lerp(a, b, u) + new Vector3(0, 0, 4 * 24 * u * (1 - u)), n, u);
    }
    internal const int Passes = 5; internal static float PassAt(int hit) => .95f + .78f * hit;
}

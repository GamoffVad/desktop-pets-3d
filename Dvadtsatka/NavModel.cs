using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace Dvadtsatka;

/// <summary>One motion of the original file: for every picture the shift of the body and the turn of every bone against its parent. It ends in the pose it began with.</summary>
internal sealed class Clip(int frames, int bones, float[] data, bool loop = true, bool steps = false)
{
    private const float Fps = 30; private readonly int stride = 3 + bones * 4 + (steps ? 14 : 0); public bool Loop => loop; /// <summary>Where a foot is beside its place: outwards, forward, up; only the human motions have it.</summary>
    public Vector3 Foot(float t, int s) { if (!steps) return default; var (a, k) = At(t); int o = stride - 14 + s * 3; var x = data.AsSpan(a * stride + o, 3); var y = data.AsSpan((a + 1) * stride + o, 3); return Vector3.Lerp(new(x[0], x[1], x[2]), new(y[0], y[1], y[2]), k); }
    /// <summary>How far the fingers are bent, 0 .. 1: index, middle, ring, thumb.</summary>
    public float Finger(float t, int s, int f) { if (!steps) return .16f; var (a, k) = At(t); int o = stride - 8 + s * 4 + f; float x = data[a * stride + o]; return x + (data[(a + 1) * stride + o] - x) * k; }
    private (int, float) At(float t) { if (loop) { t %= Length; if (t < 0) t += Length; } else t = Math.Clamp(t, 0, Length); float f = t * Fps; int a = Math.Min((int)f, frames - 2); return (a, f - a); } public float Length => (frames - 1) / Fps;
    public void Sample(float t, Quaternion[] rot, ref Vector3 off)
    {
        var (a, k) = At(t); var x = data.AsSpan(a * stride, stride); var y = data.AsSpan((a + 1) * stride, stride);
        off = Vector3.Lerp(new(x[0], x[1], x[2]), new(y[0], y[1], y[2]), k); var p = MemoryMarshal.Cast<float, Quaternion>(x[3..(3 + bones * 4)]); var q = MemoryMarshal.Cast<float, Quaternion>(y[3..(3 + bones * 4)]); for (int i = 0; i < bones; i++) rot[i] = Quaternion.Lerp(p[i], q[i], k);
    }
}

/// <summary>Navigator T17: mesh, bones and the two clips, written by navexp.py. Centimetres, Z up, the face looks along -Y, bones are aligned with the world at rest.</summary>
internal sealed class NavModel
{
    public const int Stride = 68; public byte[] Vertices = [], Indices = []; public int IndexCount, Solid; public string[] Bones = []; public int[] Parent = []; public Vector3[] At = []; public readonly Dictionary<string, Clip> Clips = [];
    public NavSolid? Solid_; public int Bone(string name) => Array.IndexOf(Bones, name);
    public static NavModel Load(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file)); if (r.ReadUInt32() != 0x4956414E) throw new InvalidDataException("Файл Навигатора повреждён: " + file);
        using var doc = JsonDocument.Parse(r.ReadBytes(r.ReadInt32())); var h = doc.RootElement; var b = h.GetProperty("bones").EnumerateArray().ToArray();
        var m = new NavModel { Bones = [.. b.Select(x => x.GetProperty("name").GetString()!)], Parent = [.. b.Select(x => x.GetProperty("parent").GetInt32())], At = [.. b.Select(x => { var e = x.GetProperty("at"); return new Vector3(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()); })], IndexCount = h.GetProperty("indices").GetInt32(), Solid = h.GetProperty("solid").GetInt32() };
        m.Vertices = r.ReadBytes(h.GetProperty("vertices").GetInt32() * Stride); m.Indices = r.ReadBytes(m.IndexCount * 4);
        foreach (var c in h.GetProperty("clips").EnumerateArray()) { int n = c.GetProperty("frames").GetInt32(); m.Clips[c.GetProperty("name").GetString()!] = new(n, b.Length, MemoryMarshal.Cast<byte, float>(r.ReadBytes(n * (3 + b.Length * 4) * 4)).ToArray()); }
        string more = Path.Combine(Path.GetDirectoryName(file)!, "human.bin"); if (File.Exists(more)) m.Learn(more, b.Length); m.Solid_ = NavSolid.Load(Path.Combine(Path.GetDirectoryName(file)!, "solids.bin"), b.Length); return m;
    }
    /// <summary>The motions of people (Universal Animation Library by Quaternius, CC0), carried over to this body by retarget.py.</summary>
    private void Learn(string file, int bones)
    {
        using var r = new BinaryReader(File.OpenRead(file)); if (r.ReadUInt32() != 0x484E564E) throw new InvalidDataException("Файл движений повреждён: " + file); using var doc = JsonDocument.Parse(r.ReadBytes(r.ReadInt32())); if (doc.RootElement.GetProperty("bones").GetInt32() != bones) throw new InvalidDataException("Файл движений не от этого скелета: " + file);
        foreach (var c in doc.RootElement.GetProperty("clips").EnumerateArray()) { int n = c.GetProperty("frames").GetInt32(), s = 3 + bones * 4 + 14; Clips[c.GetProperty("name").GetString()!] = new(n, bones, MemoryMarshal.Cast<byte, float>(r.ReadBytes(n * s * 4)).ToArray(), c.GetProperty("loop").GetBoolean(), true); }
    }
}

/// <summary>A number or a point that follows its goal like a weight on a spring.</summary>
internal struct Follow1 { public float X, V; public void Go(float to, float dt, float w, float damp = 1) { V += ((to - X) * w * w - 2 * damp * w * V) * dt; X += V * dt; } }
internal struct Follow3 { public Vector3 X, V; public void Go(Vector3 to, float dt, float w, float damp = 1) { V += ((to - X) * w * w - 2 * damp * w * V) * dt; X += V * dt; } public void Set(Vector3 x) { X = x; V = default; } }

/// <summary>What the two round lamps behind the glass show.</summary>
internal enum Eyes { Round, Heart, Star, Cross, Spiral, Arrow, Bar, Lens, Music, Ask }

/// <summary>
/// The body of Navigator. The brain writes wishes before every step (where to look, where a hand goes, what the eyes show);
/// springs carry the body there, so the scenes never have to care about smooth beginnings and ends. Side 0 is the left arm (+X, the right of the screen), 1 the right one.
/// </summary>
internal sealed partial class NavBody
{
    public readonly NavModel M; public readonly Matrix4x4[] Palette; private readonly Quaternion[] rot, turn, from, clipTurn; private readonly Vector3[] place, clipPlace, add, addV; private Vector3 off, offFrom; private readonly Random rnd; private readonly Dictionary<string, int> index = [];
    private readonly int body, head, aerial; private readonly int[] eye = new int[2], ankle = new int[2], boot = new int[2], front = new int[2], rear = new int[2]; private readonly int[,] arm = new int[2, 3]; private readonly int[,,] finger = new int[2, 4, 2]; private readonly float[] l1 = new float[2], l2 = new float[2]; private const float Palm = 5.5f, Wheel = 2.28f;

    // ---- wishes, cleared before every step
    public Vector3? LookAt; public float LookShare = 1; public string Play = "idle"; public float Rate = 1, Fade = .3f;
    public float Lid = 1, Smile, Wink, LidTilt, Big = 1, Light = 1, Aim; public Eyes Shape; public Vector3 Tint = Warm; public float Lamp = 1; public Vector3 LampTint = Amber;   // the eyes: 0 shut .. 1 open; Wink shuts the left one; tilt above 0 is angry; Aim turns the arrow or fills the bar
    public float? Face, Spin;                                                                                       // turn of the whole body in degrees, plus is to the right of the screen; or a pirouette in degrees a second
    public float GoX, GoY, Pace = 60, Roll, Pitch, Sink, Sway; public bool Rooted;                                  // Sink: how far the body settles on its legs, cm; Sway: push at the antenna; Rooted: the wheels roll, the legs stay still
    /// <summary>A human motion over the pose: which one, at which moment of it (null: it runs by itself), how much of it, and how much the legs take part.</summary>
    public string? Act; public float? ActTime; public float ActOn = 1, ActLegs; private string act = ""; private float actAt, actW, legW, actGone, landAt = 9, landOn; private readonly Quaternion[] mine; private Vector3 actOff; private readonly Vector3[] actFoot = new Vector3[2]; private readonly bool[] low_; private readonly float[,] actGrip = new float[2, 4]; private const float Loose = .16f;
    public readonly Vector3?[] Hand = new Vector3?[2]; public readonly float[] HandHard = [14, 14]; public readonly Vector3[] Wrist = new Vector3[2]; public readonly float[,] Grip = new float[2, 4]; // 0 straight .. 1 fist; index, middle, ring, thumb
    public readonly Vector3[] Foot = new Vector3[2], FootTilt = new Vector3[2]; public readonly Vector3[] Bend;     // Foot: out, forward, up in cm; FootTilt: toes down, roll, turn in degrees
    public static readonly Vector3 Warm = new(1.24f, 1.17f, 1), Amber = new(1.5f, .86f, .34f), Pink = new(1.6f, .42f, .62f), Ice = new(.35f, 1.05f, 1.6f), Red = new(1.7f, .30f, .16f), Mint = new(.45f, 1.45f, .85f);

    // ---- the state of the body
    public float X, Y, Z, VZ, Yaw, Clock, Dangle; private float vel, lastReal, acc, yawV, playAt, fadeLeft, fadeLong = .3f, hop, hopIn = -1, stride, phase, shuffle, brake, lastYawV; private Quaternion[]? lastAct, fromAct; private Vector3 fromOff; private string now = "idle"; private Follow1 lid, wink, smile, lidTilt, big, light, susp, roll, pitch, lamp; private readonly Follow3[] hand = new Follow3[2], foot = new Follow3[2], footTilt = new Follow3[2]; private Follow3 whip; private readonly float[] handOn = new float[2], wheel = new float[2]; private readonly float[,] grip = new float[2, 4]; private readonly Vector3[] wrist = new Vector3[2];
    /// <summary>Measured on the mesh: both hands are built the same way round, the fingers close towards +X, where the thumbs are.</summary>
    private static readonly Vector3 CurlAxis = Vector3.Normalize(new(.23f, -.95f, .22f)), ThumbAxis = Vector3.Normalize(new(.92f, .15f, .36f));
    private Vector2 look, lookV, gaze, gazeV, jitter; private float blinkIn, jitterIn, blink = 1; private Eyes shapeWas, shapeNow; private float shapeMix = 1; private Vector3 tint = Warm, lampTint = Amber;
    public bool Air => Z > .5f || VZ > 1 || hopIn >= 0; public float Speed => lastReal; public float Braking => brake; public string Now => now; public bool Blinking => blinkIn < .2f; public float TurnSpeed => yawV; public event Action<float>? Landed;
    public Vector2 Gaze => new(Yaw + look.X + gaze.X, look.Y + gaze.Y);
    public float Lean; /// <summary>Lean: how far the head hangs to the right of the screen, degrees.</summary>
    public Vector3 EyeNow, TopNow, Heart, LampNow, TipNow; public readonly Vector3[] HandNow = new Vector3[2], BootNow = new Vector3[2], EyeOut = new Vector3[2]; public Vector3 Ahead { get; private set; } = -Vector3.UnitY; private Matrix4x4 world = Matrix4x4.Identity, back = Matrix4x4.Identity;
    internal static readonly Vector2[] EyeAt = [new(6.8f, 70.45f), new(-10.2f, 70.1f)]; private static readonly Vector3 EyeRest = new(-1.7f, -21, 70), TopRest = new(-1.7f, 0, 99), LampRest = new(-1.4f, -14, 32.2f), TipRest = new(-18.6f, 10, 114);

    public NavBody(NavModel m, int seed)
    {
        M = m; rnd = new(seed * 31 + 5); int n = m.Bones.Length; Palette = new Matrix4x4[n]; rot = new Quaternion[n]; turn = new Quaternion[n]; clipTurn = new Quaternion[n]; from = new Quaternion[n]; mine = new Quaternion[n]; low_ = new bool[n]; place = new Vector3[n]; clipPlace = new Vector3[n]; add = new Vector3[n]; addV = new Vector3[n]; Bend = new Vector3[n]; for (int i = 0; i < n; i++) { index[m.Bones[i]] = i; from[i] = rot[i] = Quaternion.Identity; }
        int B(string s) => index[s]; body = B("body"); head = B("head"); aerial = B("aerial"); string[] fs = ["Index", "Middle", "Ring", "Thumb"];
        for (int s = 0; s < 2; s++) { string p = s == 0 ? "L_" : "R_"; eye[s] = B(p + "eye"); ankle[s] = B(p + "ankle"); boot[s] = B(p + "boot"); front[s] = B(p + "FrontRoller"); rear[s] = B(p + "RearRoller"); arm[s, 0] = B(p + "upper"); arm[s, 1] = B(p + "forearm"); arm[s, 2] = B(p + "hand"); for (int f = 0; f < 4; f++) { finger[s, f, 0] = B(p + fs[f]); finger[s, f, 1] = B(p + fs[f] + "Tip"); } l1[s] = Vector3.Distance(m.At[arm[s, 0]], m.At[arm[s, 1]]); l2[s] = Vector3.Distance(m.At[arm[s, 1]], m.At[arm[s, 2]]); }
        foreach (int[] x in new[] { ankle, boot, front, rear }) foreach (int i in x) low_[i] = true; Clock = (float)rnd.NextDouble() * 8; blinkIn = 1 + 3 * (float)rnd.NextDouble(); playAt = Clock; lid.X = big.X = light.X = lamp.X = 1; Clear();
    }
    public void Clear()
    {
        Act = null; ActTime = null; ActOn = 1; ActLegs = 0; LookAt = null; LookShare = 1; Play = "idle"; Rate = 1; Fade = .3f; Lid = Big = Light = Lamp = 1; Smile = Wink = LidTilt = Aim = 0; Shape = Eyes.Round; Tint = Warm; LampTint = Amber; Face = Spin = null; GoX = GoY = 0; Pace = 60; Roll = Pitch = Sink = Sway = 0; Rooted = false; Array.Clear(Bend);
        for (int s = 0; s < 2; s++) { Hand[s] = null; HandHard[s] = 14; Wrist[s] = Foot[s] = FootTilt[s] = default; Fist(s, Loose); }
    }
    /// <summary>Closes the hand: 0 straight fingers, 1 a fist. Point leaves the first finger out, Thumb the thumb.</summary>
    public void Fist(int s, float k) { for (int f = 0; f < 4; f++) Grip[s, f] = k; } public void Point(int s) { Fist(s, 1); Grip[s, 0] = 0; } public void Thumb(int s) { Fist(s, 1); Grip[s, 3] = -.35f; }
    /// <summary>Adds a turn to a bone: nod forward, tilt to the right of the screen, turn to the right of the screen; degrees.</summary>
    public void Turn(string bone, float nod, float tilt = 0, float side = 0) => Bend[index[bone]] += new Vector3(nod, tilt, side);
    /// <summary>Lifts an arm from the shoulder without a goal for the hand: sideways and forward, degrees.</summary>
    public void Swing(int s, float side, float fore = 0) => Bend[arm[s, 0]] += new Vector3(-fore, s == 0 ? -side : side, 0);
    public void Hop(float speed, float crouch = .11f) { if (hopIn >= 0 || Z > 1) return; hop = speed; hopIn = crouch; }
    public void Throw(float up) { VZ = up; hopIn = -1; Z = Math.Max(Z, .6f); } public void Bump(float v) => susp.V += v * 16; public void Whip(float x, float y = 0) => whip.V += new Vector3(y, x, 0);
    public Vector3 Common(Vector3 local) => Vector3.Transform(local, world); public Vector3 Local(Vector3 common) => Vector3.Transform(common, back);
    /// <summary>A hand goes to a place in the common space.</summary>
    public void Reach(int side, Vector3 common, float hard = 14) { Hand[side] = Local(common); HandHard[side] = hard; }

    private static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    private static Quaternion Q(Vector3 d) { const float R = MathF.PI / 180; return Quaternion.CreateFromAxisAngle(Vector3.UnitZ, d.Z * R) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, d.X * R) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, d.Y * R); }
    private static Quaternion Between(Vector3 a, Vector3 b) { a = Vector3.Normalize(a); b = Vector3.Normalize(b); float w = 1 + Vector3.Dot(a, b); return w < 1e-3f ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI) : Quaternion.Normalize(new Quaternion(Vector3.Cross(a, b), w)); }

    /// <summary>One step. "drift" is the speed of the picture over the screen, cm a second.</summary>
    public void Step(float dt, float drift)
    {
        Clock += dt; float half = dt / 2; float want = Math.Clamp((GoX - X) * 5, -Pace, Pace); vel += (want - vel) * (1 - MathF.Exp(-dt * (Air ? 2 : 7))); X += vel * dt; Y += (GoY - Y) * (1 - MathF.Exp(-dt * 6));
        float real = vel + drift, pace = MathF.Abs(real), a0 = Math.Clamp((real - lastReal) / Math.Max(dt, .001f), -900, 900); lastReal = real; acc += (a0 - acc) * (1 - MathF.Exp(-dt * 10)); bool ground = !Air && Dangle < .2f; brake += ((ground && pace > 18 && acc * real < 0 && MathF.Abs(acc) > 90 ? 1 : 0) - brake) * (1 - MathF.Exp(-dt * 12));

        // ---- up and down; the legs are springs
        if (hopIn >= 0 && (hopIn -= dt) < 0) { VZ = hop; Z = .6f; susp.V += 30; }
        if (Z > 0 || VZ > 0) { VZ -= 900 * dt; Z += VZ * dt; if (Z <= 0) { float hit = -VZ; Z = 0; VZ = hit > 360 ? hit * .2f : 0; susp.V -= Math.Min(hit * .22f, 85); whip.V += new Vector3(hit * .5f, 0, 0); if (hit > 140) { landAt = 0; landOn = Math.Clamp(hit / 430, .3f, 1); } Landed?.Invoke(hit); } }
        float rest = hopIn >= 0 ? -3.4f : -Sink + (Z > 0 ? 1.4f : 0) + .3f * MathF.Sin(Clock * 1.9f); for (int i = 0; i < 2; i++) susp.Go(rest, half, 21, .34f); susp.X = Math.Clamp(susp.X, -5.5f, 2.2f);

        // ---- which way: along the road while rolling, else to what it looks at
        Vector3 dir = (LookAt ?? new Vector3(X, -400, 74)) - (EyeNow == default ? new Vector3(X, Y - 20, 70) : EyeNow); float aimYaw = MathF.Atan2(dir.X, Math.Max(-dir.Y, 20)) * 57.3f, aimNod = -MathF.Atan2(dir.Z, new Vector2(dir.X, dir.Y).Length()) * 57.3f; bool along = ground && pace > 24 && !Rooted;
        float face = Face ?? (along ? MathF.Sign(real) * Math.Min(62, 20 + pace * .8f) : MathF.Abs(aimYaw) > 30 ? (aimYaw - MathF.Sign(aimYaw) * 30) * .7f : 0);
        if (Spin is { } sp) { yawV += (sp - yawV) * (1 - MathF.Exp(-dt * 7)); Yaw += yawV * dt; } else { float gap = face - Yaw; while (gap > 180) gap -= 360; while (gap < -180) gap += 360; const float w0 = 8; for (int i = 0; i < 2; i++) { yawV += (gap * w0 * w0 - 1.8f * w0 * yawV) * half; float s = yawV * half; Yaw += s; gap -= s; } } if (Yaw > 180) Yaw -= 360; if (Yaw < -180) Yaw += 360;

        // ---- eyes first, the head after them
        if ((jitterIn -= dt) < 0) { jitterIn = .5f + 1.8f * (float)rnd.NextDouble(); jitter = new Vector2((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f) * 6; }
        Vector2 aim = new(aimYaw - Yaw, aimNod); while (aim.X > 180) aim.X -= 360; while (aim.X < -180) aim.X += 360; aim = new(Math.Clamp(aim.X, -84, 84), Math.Clamp(aim.Y, -34, 30)); if (LookShare < 0 || MathF.Abs(yawV) > 400) aim = default; var by = aim * LookShare * (aim.Length() < 6 ? .5f : .88f); lookV += ((by - look) * 55 - lookV * 12.4f) * dt; look += lookV * dt;
        var left = aim - look + jitter; for (int i = 0; i < 2; i++) { gazeV += ((left - gaze) * 900 - gazeV * 54) * half; gaze += gazeV * half; }

        // ---- the clip that plays, melted out of the one before
        if (Play != now) { Array.Copy(rot, from, rot.Length); offFrom = off; fadeLeft = fadeLong = Math.Max(Fade, .01f); playAt = Play == "idle" ? Clock : 0; now = Play; }
        playAt += dt * Rate; M.Clips[now].Sample(playAt, rot, ref off); if (fadeLeft > 0) { fadeLeft -= dt; float k = Smooth(0, 1, 1 - fadeLeft / fadeLong); for (int i = 0; i < rot.Length; i++) rot[i] = Quaternion.Slerp(from[i], rot[i], k); off = Vector3.Lerp(offFrom, off, k); }
        // ---- a human motion over it
        string? wish = Act; float at_ = ActTime ?? -1, on_ = ActOn, legs = ActLegs; if (wish is null && now == "idle") { if (Dangle > .3f) { wish = "swim"; on_ = .8f; } else if (Z > 2) { wish = "fly"; on_ = .55f; } else if (stride > .12f) { float v = MathF.Abs(real); wish = v < 75 ? "walk" : v < 170 ? "jog" : "sprint"; on_ = Math.Min(1, stride * 1.2f); at_ = (phase / (2 * MathF.PI) + .25f) * M.Clips[wish].Length; } else if (landAt < 1.1f) { wish = "land"; on_ = landOn * (1 - Smooth(.7f, 1.1f, landAt)); at_ = landAt + .08f; legs = .6f; } } landAt += dt;
        if (wish is not null && M.Clips.TryGetValue(wish, out var human))
        {
            if (wish != act) { if (actW > .03f) { Array.Copy(rot, mine, 0); actGone = 1; } act = wish; actAt = 0; if (actW > .03f && lastAct is not null) { Array.Copy(lastAct, fromAct ??= new Quaternion[rot.Length], rot.Length); fromOff = actOff; } else actGone = 0; }
            actAt = at_ >= 0 ? at_ : actAt + dt; human.Sample(actAt, mine, ref actOff); if (actGone > 0 && fromAct is not null) { actGone -= dt * 5.5f; float k = Smooth(0, 1, 1 - actGone); for (int i = 0; i < mine.Length; i++) mine[i] = Quaternion.Slerp(fromAct[i], mine[i], k); actOff = Vector3.Lerp(fromOff, actOff, k); } Array.Copy(mine, lastAct ??= new Quaternion[rot.Length], rot.Length); for (int s = 0; s < 2; s++) { actFoot[s] = human.Foot(actAt, s); for (int f = 0; f < 4; f++) actGrip[s, f] = human.Finger(actAt, s, f); }
        }
        actW += ((wish is null ? 0 : on_) - actW) * (1 - MathF.Exp(-dt * 11)); legW += ((wish is null ? 0 : legs) - legW) * (1 - MathF.Exp(-dt * 11)); if (actW < .003f && wish is null) { actW = legW = 0; act = ""; actGone = 0; }
        if (actW > 0) { for (int i = 1; i < rot.Length; i++) { float k = low_[i] ? actW * legW : actW; if (k > .001f && i != aerial && i != eye[0] && i != eye[1]) rot[i] = Quaternion.Slerp(rot[i], mine[i], k); } off = Vector3.Lerp(off, actOff, actW * Math.Max(legW, .5f)); }
        for (int i = 0; i < rot.Length; i++) { int p = M.Parent[i]; if (p < 0) { clipTurn[i] = Quaternion.Normalize(rot[i]); clipPlace[i] = M.At[i]; } else { clipTurn[i] = Quaternion.Normalize(clipTurn[p] * rot[i]); clipPlace[i] = clipPlace[p] + Vector3.Transform(M.At[i] - M.At[p], clipTurn[p]) + (p == 0 ? off : default); } }

        // ---- legs: skating when it rolls, small steps when it turns on the spot
        bool own = now != "idle"; float push = along && !own ? Math.Clamp((pace - 20) / 60, 0, 1) * (1 - brake) : 0; stride += (push - stride) * (1 - MathF.Exp(-dt * 5)); phase += dt * (5 + pace * .035f); float shuf = ground && !along && !own && Spin is null ? Math.Clamp((MathF.Abs(yawV) - 25) / 120, 0, 1) : 0; shuffle += (shuf - shuffle) * (1 - MathF.Exp(-dt * 9)); float air = Z > 0 ? 1 : Dangle;
        for (int s = 0; s < 2; s++)
        {
            float g = s == 0 ? 1 : -1, p = MathF.Sin(phase + s * MathF.PI), c = Math.Max(0, MathF.Cos(phase + s * MathF.PI)), st = Math.Max(0, MathF.Sin(Clock * 17 + s * MathF.PI)); var w = Foot[s] + actFoot[s] * (actW * legW) + (now != "idle" ? M.Clips[now].Foot(playAt, s) : default); var t = FootTilt[s];
            w += new Vector3(1.2f * Math.Max(0, -p), 5.5f * p, 2.8f * c) * stride + new Vector3(0, 0, 2 * st) * shuffle; t += new Vector3(18 * Math.Max(0, -p) - 9 * c, 0, g * 5) * stride + new Vector3(-7, 0, -MathF.Sign(yawV) * 9) * shuffle * st; if (brake > .02f) { t += new Vector3(s == 0 ? -13 : -5, 0, 0) * brake; w += new Vector3(1.5f, s == 0 ? 4 : -2, 0) * brake; }
            if (air > 0) { t += new Vector3(17 + 6 * MathF.Sin(Clock * 9 + s * 2.4f), g * -4, g * 7) * air; w += new Vector3(.5f, 2.6f * MathF.Sin(Clock * 9 + s * MathF.PI) * Dangle, -1.4f) * air; }
            for (int i = 0; i < 2; i++) { foot[s].Go(w, half, 26, .85f); footTilt[s].Go(t, half, 26, .85f); }
        }
        float lift = foot[0].X.Z - foot[1].X.Z; Vector3[] goal = Bend; float lean = Math.Clamp(MathF.Abs(real) * .055f + acc * MathF.Sign(real) * .03f, -13, 17) * MathF.Abs(MathF.Sin(Yaw * MathF.PI / 180)) * (along ? 1 : .3f);
        roll.Go(Roll - lift * 1.3f + stride * 3.5f * MathF.Sin(phase) + Math.Clamp(acc * .012f, -6, 6) * (along ? 0 : 1), dt, 11, .62f); pitch.Go(Pitch + lean, dt, 11, .7f);
        goal[body] += new Vector3(pitch.X, roll.X, look.X * .2f - stride * 5 * MathF.Sin(phase)); goal[head] += new Vector3(look.Y - pitch.X * .72f, -roll.X * .55f, look.X * .8f + stride * 5 * MathF.Sin(phase));
        float open = Math.Clamp(MathF.Abs(yawV) * .085f, 0, 58) * (Rooted || Spin is not null ? 1 : .3f); for (int s = 0; s < 2; s++) { Swing(s, open + stride * 7 + brake * 26 + (Z > 0 ? 34 : 0), stride * -34 * (1 - .85f * actW) * MathF.Sin(phase + s * MathF.PI)); Bend[arm[s, 1]] += new Vector3(-stride * 16 - brake * 10, 0, 0); }

        // ---- face
        if ((blinkIn -= dt) < 0) blinkIn = rnd.Next(5) == 0 ? .3f : 1.7f + 4.2f * (float)rnd.NextDouble(); blink = blinkIn < .17f ? 1 - Smooth(0, 1, 1 - MathF.Abs(blinkIn - .085f) / .085f) : 1; if (Shape is not (Eyes.Round or Eyes.Heart or Eyes.Star)) blink = 1;
        lid.Go(Lid, dt, 19, .8f); smile.Go(Smile, dt, 18, .8f); wink.Go(Wink, dt, 24, .9f); lidTilt.Go(LidTilt, dt, 14, .8f); big.Go(Big, dt, 17, .55f); light.Go(Light, dt, 13); lamp.Go(Lamp, dt, 12); tint = Vector3.Lerp(tint, Tint, 1 - MathF.Exp(-dt * 9)); lampTint = Vector3.Lerp(lampTint, LampTint, 1 - MathF.Exp(-dt * 7)); if (Shape != shapeNow && shapeMix >= 1) { shapeWas = shapeNow; shapeNow = Shape; shapeMix = 0; } shapeMix = Math.Min(1, shapeMix + dt * 6.5f);

        // ---- turns on top of the clip
        for (int i = 0; i < add.Length; i++) for (int j = 0; j < 2; j++) { addV[i] += ((goal[i] - add[i]) * 380 - addV[i] * 28) * half; add[i] += addV[i] * half; }
        Array.Copy(rot, turn, rot.Length); for (int i = 0; i < rot.Length; i++) if (add[i] != default) turn[i] = Q(add[i]) * turn[i];
        float spinA = (yawV - lastYawV) / Math.Max(dt, .001f); lastYawV = yawV; var wind = new Vector3(Math.Clamp(-VZ * .05f, -24, 24) + Math.Clamp(-MathF.Abs(real) * .05f, -14, 0), Math.Clamp(-acc * .045f * MathF.Cos(Yaw * MathF.PI / 180) - spinA * .006f, -30, 30) + Sway, 0); for (int i = 0; i < 2; i++) whip.Go(wind, half, 19, .10f); whip.X = Vector3.Clamp(whip.X, new(-42), new(42)); turn[aerial] = Q(whip.X) * turn[aerial];
        var g2 = new Vector2(Math.Clamp(gaze.X, -30, 30), Math.Clamp(gaze.Y, -24, 24)); for (int s = 0; s < 2; s++) turn[eye[s]] = Q(new(g2.Y * .22f, 0, g2.X * .22f)) * turn[eye[s]];
        for (int s = 0; s < 2; s++)
        {
            float g = s == 0 ? 1 : -1; wrist[s] += (Wrist[s] - wrist[s]) * (1 - MathF.Exp(-dt * 15)); turn[arm[s, 2]] = turn[arm[s, 2]] * Q(wrist[s]);
            for (int f = 0; f < 4; f++) { float want_ = Grip[s, f]; if (want_ == Loose) { /* no scene asks for these fingers: they do what the hand of the person did, and never stand quite still */ want_ += (actGrip[s, f] - want_) * actW; want_ += (.035f + .05f * Math.Max(0, MathF.Sin(Clock * .43f + s * 2.1f))) * MathF.Sin(Clock * 1.7f - f * .75f + s * 1.9f); } grip[s, f] += (want_ - grip[s, f]) * (1 - MathF.Exp(-dt * 20)); float c = grip[s, f] * MathF.PI / 180; var ax = f == 3 ? ThumbAxis : CurlAxis; turn[finger[s, f, 0]] *= Quaternion.CreateFromAxisAngle(ax, c * (f == 3 ? 42 : 66)); turn[finger[s, f, 1]] *= Quaternion.CreateFromAxisAngle(ax, c * (f == 3 ? 30 : 70)); }
        }

        // ---- the feet stand on their own; the body rests on them
        float low = 99; for (int s = 0; s < 2; s++) { float g = s == 0 ? 1 : -1; int b = boot[s]; var f = foot[s].X; var yawOnly = own ? clipTurn[body] : Quaternion.Identity; turn[b] = Quaternion.Normalize(Q(footTilt[s].X) * clipTurn[b]); place[b] = clipPlace[b] + Vector3.Transform(new Vector3(g * f.X, -f.Y, f.Z), yawOnly); foreach (int r in new[] { front[s], rear[s] }) low = Math.Min(low, place[b].Z + Vector3.Transform(M.At[r] - M.At[b], turn[b]).Z - Wheel); }
        for (int s = 0; s < 2; s++) place[boot[s]].Z -= low;
        turn[0] = Quaternion.Identity; place[0] = default; turn[body] = Quaternion.Normalize(turn[body]); var hips = (M.At[ankle[0]] + M.At[ankle[1]]) / 2 - M.At[body]; var shift = Vector3.Transform(hips, clipTurn[body]) - Vector3.Transform(hips, turn[body]); place[body] = clipPlace[body] + new Vector3(shift.X * .8f - Math.Clamp(lift, -4, 4) * .5f, shift.Y * .8f, susp.X - low * .5f); Stand();
        for (int i = 2; i < turn.Length; i++)
        {
            int p = M.Parent[i]; if (i == boot[0] || i == boot[1]) continue; place[i] = place[p] + Vector3.Transform(M.At[i] - M.At[p], turn[p]); turn[i] = Quaternion.Normalize(turn[p] * turn[i]); int s = i == ankle[0] ? 0 : i == ankle[1] ? 1 : -1;
            if (s >= 0) { var to = place[boot[s]] - place[i]; to.Z = Math.Min(to.Z, -3); turn[i] = Quaternion.Normalize(Between(Vector3.Transform(M.At[boot[s]] - M.At[i], turn[i]), to) * turn[i]); }
        }
        float roadV = real * MathF.Sin(Yaw * MathF.PI / 180); for (int s = 0; s < 2; s++) { wheel[s] += (roadV + (s == 0 ? 1 : -1) * yawV * MathF.PI / 180 * 9.4f) / Wheel * dt; var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, wheel[s] % (2 * MathF.PI)); turn[front[s]] = Quaternion.Normalize(turn[boot[s]] * q * rot[front[s]]); turn[rear[s]] = Quaternion.Normalize(turn[boot[s]] * q * rot[rear[s]]); place[front[s]] = place[boot[s]] + Vector3.Transform(M.At[front[s]] - M.At[boot[s]], turn[boot[s]]); place[rear[s]] = place[boot[s]] + Vector3.Transform(M.At[rear[s]] - M.At[boot[s]], turn[boot[s]]); }
        for (int s = 0; s < 2; s++) { bool on = Hand[s] is not null; if (on) { if (handOn[s] < .02f) hand[s].Set(Tip(s)); var g = Hand[s]!.Value; for (int i = 0; i < 2; i++) hand[s].Go(g, half, HandHard[s], .78f); } handOn[s] += ((on ? 1 : 0) - handOn[s]) * (1 - MathF.Exp(-dt * 10)); if (handOn[s] > .01f) Bow(s, Vector3.Lerp(Tip(s), Around(hand[s].X), Smooth(0, 1, handOn[s]))); }
        Apart(dt);

        // ---- the skin
        const float D = MathF.PI / 180; float pivot = 100 * Dangle; world = Matrix4x4.CreateRotationZ(Yaw * D) * Matrix4x4.CreateTranslation(0, 0, -pivot) * Matrix4x4.CreateRotationX(Dangle * Pitch * D) * Matrix4x4.CreateRotationY(Dangle * Roll * D) * Matrix4x4.CreateTranslation(X, Y, Z + pivot); Matrix4x4.Invert(world, out back);
        for (int i = 0; i < Palette.Length; i++) Palette[i] = Matrix4x4.CreateTranslation(-M.At[i]) * Matrix4x4.CreateFromQuaternion(turn[i]) * Matrix4x4.CreateTranslation(place[i]) * world;
        EyeNow = At(head, EyeRest); TopNow = At(head, TopRest); { var up = Vector3.TransformNormal(Vector3.UnitZ, Palette[head]); Lean = MathF.Atan2(up.X, up.Z) / D; } LampNow = At(body, LampRest); TipNow = At(aerial, TipRest); Heart = At(body, new(-1.7f, 0, 38)); Ahead = Vector3.Normalize(Vector3.TransformNormal(Vector3.Transform(-Vector3.UnitY, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, g2.X * D) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, g2.Y * D)), Palette[head])); for (int s = 0; s < 2; s++) { HandNow[s] = Vector3.Transform(Tip(s), world); BootNow[s] = At(boot[s], new(M.At[boot[s]].X, -1, 0)); EyeOut[s] = At(head, new(EyeAt[s].X, -21.5f, EyeAt[s].Y)); }
    }
    private Vector3 At(int bone, Vector3 rest) => Vector3.Transform(rest, Palette[bone]);
    private Vector3 Tip(int s) { int h = arm[s, 2]; return place[h] + Vector3.Transform(new Vector3(0, 0, -Palm), turn[h]); }
    /// <summary>Bends an arm so that the palm comes to a place (space of the body), as far as the arm reaches. The elbow stays outside and low.</summary>
    private void Bow(int s, Vector3 to)
    {
        int ua = arm[s, 0], la = arm[s, 1], ha = arm[s, 2]; Vector3 S = place[ua], E = place[la], H = place[ha]; float a = l1[s], b = l2[s] + Palm; Vector3 d = to - S; float dist = Math.Max(d.Length(), .01f); d /= dist; dist = Math.Clamp(dist, MathF.Abs(a - b) + .3f, a + b - .1f); var goal = S + d * dist;
        Vector3 pole = Vector3.Normalize(E - S) + new Vector3(s == 0 ? .8f : -.8f, .35f, -.5f); pole -= d * Vector3.Dot(pole, d); pole = pole.Length() < 1e-3f ? Vector3.UnitZ : Vector3.Normalize(pole); float x = (a * a - b * b + dist * dist) / (2 * dist), y = MathF.Sqrt(Math.Max(0, a * a - x * x)); var elbow = S + d * x + pole * y;
        var tip = H + Vector3.Transform(new Vector3(0, 0, -Palm), turn[ha]); var r1 = Between(E - S, elbow - S); var r2 = Between(tip - E, goal - elbow); turn[ua] = Quaternion.Normalize(r1 * turn[ua]); turn[la] = Quaternion.Normalize(r2 * turn[la]); place[la] = elbow; Follow(ha, la, r2); for (int f = 0; f < 4; f++) { Follow(finger[s, f, 0], ha, r2); Follow(finger[s, f, 1], finger[s, f, 0], r2); }
        void Follow(int i, int p, Quaternion r) { turn[i] = Quaternion.Normalize(r * turn[i]); place[i] = place[p] + Vector3.Transform(M.At[i] - M.At[p], turn[p]); }
    }
    /// <summary>Numbers for the shader of the eyes.</summary>
    public void Paint(NavPose p)
    {
        Array.Copy(Palette, p.Skin, Palette.Length); float l = Math.Clamp(lid.X * blink, 0, 1.1f); var g = new Vector2(Math.Clamp(gaze.X * .05f, -1.3f, 1.3f), Math.Clamp(-gaze.Y * .05f, -1.1f, 1.1f));
        for (int s = 0; s < 2; s++) { p.EyeA[s] = new(EyeAt[s], g.X, g.Y); p.EyeB[s] = new(l * (s == 0 ? 1 - Math.Clamp(wink.X, 0, 1) : 1), smile.X * (.25f + .75f * blink), lidTilt.X * (s == 0 ? 1 : -1), big.X); }
        p.EyeC = new((float)shapeWas, (float)shapeNow, shapeMix * shapeMix * (3 - 2 * shapeMix), Aim); p.EyeD = new(tint, light.X); p.Lamp = new(lampTint, lamp.X);
    }
}

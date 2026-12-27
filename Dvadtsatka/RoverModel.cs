using System.IO;
using System.Numerics;
using System.Text.Json;
namespace Dvadtsatka;

/// <summary>Rover A-122: mesh, bones and the things of its scenes, written by roverexp.py. Centimetres, Z up, the face looks along -Y, bones are aligned with the world at rest.</summary>
internal sealed class RoverModel
{
    public const int Stride = 68; public byte[] Vertices = [], Indices = []; public int IndexCount, Body; public string[] Bones = []; public Vector3[] At = []; public readonly Dictionary<string, (int Start, int Count)> Things = []; public int Bone(string n) => Array.IndexOf(Bones, n);
    public static RoverModel Load(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file)); if (r.ReadUInt32() != 0x31564F52) throw new InvalidDataException("Файл ровера повреждён: " + file); using var doc = JsonDocument.Parse(r.ReadBytes(r.ReadInt32())); var h = doc.RootElement; var b = h.GetProperty("bones").EnumerateArray().ToArray();
        var m = new RoverModel { Bones = [.. b.Select(x => x.GetProperty("name").GetString()!)], At = [.. b.Select(x => { var e = x.GetProperty("at"); return new Vector3(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()); })], IndexCount = h.GetProperty("indices").GetInt32(), Body = h.GetProperty("body").GetInt32() };
        foreach (var t in h.GetProperty("things").EnumerateObject()) m.Things[t.Name] = (t.Value[0].GetInt32(), t.Value[1].GetInt32()); m.Vertices = r.ReadBytes(h.GetProperty("vertices").GetInt32() * Stride); m.Indices = r.ReadBytes(m.IndexCount * 4); return m;
    }
}

/// <summary>What the dots between the two light bars show.</summary>
internal enum Mouth { None, Line, Heart, Check, Ask, Dots, Arrow, Park, Battery, Music, Bang, Spiral, Zed, Cross, Parcel, Star }
/// <summary>How the strip under the lid shines.</summary>
internal enum Strip { Steady, Waves, Dot, Fill, Rainbow }

/// <summary>
/// The body of the rover. The brain writes wishes before every step (where to look, how far the lid opens, what the lamps show); springs and wheels carry the body there.
/// Wheels stay on the ground as far as the suspension allows, so every nod, hop and bump looks heavy. Side 0 is +X of the model (left of the rover), 1 is -X with the mast.
/// </summary>
internal sealed class RoverBody
{
    public readonly RoverModel M; public readonly Matrix4x4[] Palette; private readonly Random rnd; private readonly int head, scan, lid, hatch, mast, lift, wheel, arm; private const float Radius = 10.77f, Track = 23.9f, Rear = 27.7f;

    // ---- wishes, cleared before every step
    public float? Face; public float TurnPace = 150; public float GoX, GoY, Heave, Pitch, Roll, Wheelie, Slip, SlipTurn; public readonly float[] Up = new float[6];                   // Face: turn of the body in degrees, plus is to the right of the screen; Pitch above 0 lifts the nose; Up: every wheel by itself, cm (L1..L3, R1..R3, 1 is the last axle)
    public float Lid, LidSpeed = 9, Hatch, Pan, Nod, Rev = .45f, Sway; public Vector3? LookAt; public float LookShare = 1;                                                           // Lid and Hatch: 0 shut .. 1 open; Rev: turns of the lidar a second; Sway pushes the mast
    public float Open = 1, Wink, Gaze, Light = 1, Smile, Gape, Aim; public Vector3 Tint = Cool, MouthTint = Cool; public Mouth Shape = Mouth.None; public bool Blinks = true;
    public Vector3 StripTint = Cool; public float StripLight = .55f, StripPhase; public Strip StripMode; public int Signal; public float Stop, Reverse, BayLight = 1, FlagLight; public Func<float, float>? Ground; public bool Loose; public Vector2? Bend;                       // Signal: -1, 1 turn light on this side of the screen, 2 both
    public static readonly Vector3 Cool = new(1.0f, 1.16f, 1.34f), Warm = new(1.42f, 1.12f, .72f), Amber = new(1.6f, .72f, .12f), Red = new(1.7f, .18f, .10f), Mint = new(.35f, 1.5f, .75f), Pink = new(1.6f, .45f, .72f), Sky = new(.25f, .85f, 1.7f);

    // ---- the state of the body
    public float X, Y, Z, VZ, Yaw, Clock, LidNow, HatchNow; private float hung, yawV, vel, velWas, forward, mz, scanAt, blinkIn = 2, blinkAt = 9, signalAt, mouthMix, wordsUp; private readonly float[] roll6 = new float[6], drop = new float[6]; private Follow1 heave, pitch, roll, tail, lidS, hatchS, pan, nod, open, wink, smile, gape, light, gaze, strip, stop, bay, mx, my; private Follow3 tint, stripTint; private Vector4 mouthA = new(0, 0, 0, 0), mouthB = new(0, 0, 0, 0);
    public Vector3 HeadNow, FlagNow, FaceNow, LidTip, BayNow, NoseNow, TailNow; public readonly Vector3[] EyeNow = new Vector3[2], WheelNow = new Vector3[6], Rim = new Vector3[2], Lip = new Vector3[2]; /* the near edge of the box and the near lower edge of the lid, from the front to the back */ public Matrix4x4 Hull = Matrix4x4.Identity; public Vector3 Ahead = -Vector3.UnitY; public bool Air => Z > .2f; public event Action<float>? Landed; public float Forward => forward; public float Words;

    public RoverBody(RoverModel m, int seed = 0) { M = m; rnd = seed == 0 ? new() : new(seed); Palette = new Matrix4x4[m.Bones.Length]; head = m.Bone("head"); scan = m.Bone("scan"); lid = m.Bone("lid"); hatch = m.Bone("hatch"); mast = m.Bone("m1"); lift = m.Bone("lift.L1"); wheel = m.Bone("wheel.L1"); arm = m.Bone("arm.L1"); open.X = light.X = 1; bay.X = 1; tint.X = stripTint.X = Cool; strip.X = .5f; Clear(); Step(.016f, 0); }
    public void Clear()
    {
        Face = null; TurnPace = 150; GoX = GoY = Heave = Pitch = Roll = Wheelie = Slip = SlipTurn = 0; Array.Clear(Up); Lid = Hatch = Pan = Nod = Sway = 0; LidSpeed = 9; Rev = .45f; LookAt = null; LookShare = 1; Open = Light = 1; Wink = Gaze = Smile = Gape = Aim = 0; Tint = MouthTint = Cool; Shape = Mouth.None; Blinks = true; StripTint = Cool; StripLight = .55f; StripMode = Strip.Steady; Signal = 0; Stop = Reverse = FlagLight = 0; BayLight = 1; Ground = null; Loose = false; Bend = null;
    }
    public void Hop(float v) { if (!Air) VZ = v; } public void Bump(float v) => heave.V += v * 30; public void Tilt(float nose, float side) { pitch.V += nose; roll.V += side; } public void Whip(float x, float y = 0) { mx.V += x; my.V += y; } public void Blink() => blinkAt = 0; public void SetYaw(float y) { Yaw = y; yawV = 0; } /// <summary>The same direction, counted so that the way to the wanted one is the short one.</summary>
    public void Unwind(float near) => Yaw -= MathF.Round((Yaw - near) / 360) * 360;
    private static float Rad(float d) => d * MathF.PI / 180;

    public void Step(float dt, float drift)
    {
        dt = Math.Max(dt, 1e-4f); Clock += dt; // ---- turning on the spot like a tank, with a soft beginning and end
        if (Face is { } want) { float d = want - Yaw, top = Math.Min(TurnPace, MathF.Sqrt(2 * 420 * MathF.Abs(d))); float go = MathF.Abs(d) < .05f ? 0 : MathF.Sign(d) * top; yawV += Math.Clamp(go - yawV, -900 * dt, 900 * dt); if (MathF.Abs(d) < 2.5f) yawV += (d * 6 - yawV) * (1 - MathF.Exp(-dt * 14)); } else yawV *= MathF.Exp(-dt * 9); Yaw += yawV * dt;
        float ox = X, oy = Y; X += (GoX - X) * (1 - MathF.Exp(-dt * 7)); Y += (GoY - Y) * (1 - MathF.Exp(-dt * 7)); float s = MathF.Sin(Rad(Yaw)), c = MathF.Cos(Rad(Yaw)), vx = drift + (X - ox) / dt, vy = (Y - oy) / dt; forward = vx * s - vy * c; float acc = Math.Clamp((forward - velWas) / dt, -900, 900); velWas = forward; vel += (acc - vel) * (1 - MathF.Exp(-dt * 16));
        if (VZ != 0 || Z > 0) { VZ -= 1150 * dt; Z += VZ * dt; if (Z <= 0) { float hit = -VZ; Z = 0; VZ = 0; if (hit > 60) { heave.V -= hit * .55f; lidS.V += hit * .010f; Landed?.Invoke(hit); } } }

        // ---- the ground under every wheel, the body floats on the average of it
        float front = 0, back = 0, right = 0, left = 0; Span<float> g = stackalloc float[6]; for (int i = 0; i < 6; i++) { var w = M.At[wheel + i]; float px = X + w.X * c - w.Y * s; g[i] = (Ground?.Invoke(px) ?? 0) + Up[i]; float q = Ground?.Invoke(px) ?? 0; if (i % 3 == 2) front += q / 2; if (i % 3 == 0) back += q / 2; if (i < 3) left += q / 3; else right += q / 3; } mz = (front + back) / 2;
        heave.Go(Heave + mz, dt, 17, .42f); pitch.Go(Pitch + (front - back) / 55 * 57.3f + Math.Clamp(vel * .012f, -7, 7), dt, 13, .38f); roll.Go(Roll + (right - left) / 47 * 57.3f * (Ground is null ? 0 : 1) + Math.Clamp(yawV * forward * .0006f, -5, 5), dt, 13, .38f); tail.Go(Wheelie, dt, 9, .75f);
        lidS.Go(Math.Clamp(Lid, 0, 1), dt, LidSpeed, .62f); if (lidS.X < 0) { lidS.X = 0; lidS.V *= -.32f; } hatchS.Go(Math.Clamp(Hatch, 0, 1), dt, 8, .5f); if (hatchS.X < 0) { hatchS.X = 0; hatchS.V *= -.3f; } LidNow = lidS.X; HatchNow = hatchS.X;

        // ---- the hull
        float w0 = tail.X, py = w0 >= 0 ? Rear : -Rear; Hull = Matrix4x4.CreateTranslation(0, 0, -14) * Matrix4x4.CreateRotationX(-Rad(pitch.X)) * Matrix4x4.CreateRotationY(Rad(roll.X)) * Matrix4x4.CreateTranslation(0, 0, 14 + heave.X); if (MathF.Abs(w0) > .02f) Hull *= Matrix4x4.CreateTranslation(0, -py, -Radius) * Matrix4x4.CreateRotationX(-Rad(w0)) * Matrix4x4.CreateTranslation(0, py, Radius);
        Hull *= Matrix4x4.CreateRotationZ(Rad(Yaw)) * Matrix4x4.CreateTranslation(X, Y, Z); { float low = 0, hang = 0; for (int i = 0; i < 6; i++) { float z = Vector3.Transform(M.At[wheel + i], Hull).Z; if (Loose) hang = Math.Max(hang, Radius + 4 - z); else low = Math.Max(low, Radius + g[i] - z - 4.6f - hung); } hung += (hang - hung) * (1 - MathF.Exp(-dt * (hang > hung ? 45 : 16))); low = Math.Max(low, 0) + hung; /* in the hand it swings about its lowest hanging wheel, or that wheel would leave the picture */ if (low > .001f) Hull *= Matrix4x4.CreateTranslation(0, 0, low); } /* a wheel at the end of its spring lifts the body */ Palette[0] = Hull; Matrix4x4 On(int k, Matrix4x4 r, Matrix4x4 parent) => Matrix4x4.CreateTranslation(-M.At[k]) * r * Matrix4x4.CreateTranslation(M.At[k]) * parent;

        // ---- wheels: on the ground if the suspension reaches it
        float om = Rad(yawV); for (int i = 0; i < 6; i++)
        {
            var at = M.At[wheel + i]; var w = Vector3.Transform(at, Hull); float to = Loose ? -3.8f : Math.Clamp(Radius + g[i] - w.Z, -3.8f, 4.6f); drop[i] += (to - drop[i]) * (1 - MathF.Exp(-dt * 40)); if (!Loose && to - drop[i] > 1) drop[i] = to - 1; float ground = Loose || w.Z + drop[i] - g[i] > Radius + .6f ? 0 : 1; float sp = (forward - om * at.X) * ground + Slip + (i < 3 ? -SlipTurn : SlipTurn); roll6[i] = (roll6[i] + sp / Radius * dt) % (2 * MathF.PI);
            var down = Matrix4x4.CreateTranslation(0, 0, drop[i]) * Hull; Palette[lift + i] = down; Palette[wheel + i] = On(wheel + i, Matrix4x4.CreateRotationX(roll6[i]), down); WheelNow[i] = Vector3.Transform(at, down);
        }
        for (int i = 0; i < 8; i++) { int side = i / 4, k = i % 4, w = side * 3 + (k == 0 ? 0 : k == 3 ? 2 : 1); float reach = M.At[wheel + w].Y - M.At[arm + i].Y; Palette[arm + i] = On(arm + i, Matrix4x4.CreateRotationX(MathF.Asin(Math.Clamp(drop[w] / reach, -.6f, .6f))), Hull); }

        // ---- lid, hatch, head with the lidar
        Palette[lid] = On(lid, Matrix4x4.CreateRotationX(Rad(96 * lidS.X)), Hull); Palette[hatch] = On(hatch, Matrix4x4.CreateRotationX(-Rad(92 * hatchS.X)), Hull);
        float wp = Pan, wn = Nod; if (LookAt is { } look && LookShare > 0) { var d = look - Vector3.Transform(M.At[head] + new Vector3(0, 0, 5), Hull); float a = MathF.Atan2(d.X, -d.Y) * 57.3f - Yaw; while (a > 180) a -= 360; while (a < -180) a += 360; float h = MathF.Atan2(d.Z, MathF.Sqrt(d.X * d.X + d.Y * d.Y)) * 57.3f; wp += Math.Clamp(a, -40, 40) * LookShare; wn += Math.Clamp(h, -12, 24) * LookShare * MathF.Max(0, MathF.Cos(Rad(Math.Clamp(a, -90, 90)))); }
        pan.Go(Math.Clamp(wp, -48, 48), dt, 11, .85f); nod.Go(Math.Clamp(wn, -14, 26), dt, 11, .8f); Palette[head] = On(head, Matrix4x4.CreateRotationX(-Rad(nod.X)) * Matrix4x4.CreateRotationZ(Rad(pan.X)), Hull); scanAt = (scanAt + Rev * dt) % 1; Palette[scan] = On(scan, Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(new(0, -.1564f, .9877f)), scanAt * 2 * MathF.PI), Palette[head]);

        // ---- the mast is a whip with a flag
        float ax = -(forward - fWas) / dt * .035f, side_ = -(yawV - yWas) / dt * .02f; fWas = forward; yWas = yawV; my.V += Math.Clamp(-ax, -14, 14) * dt * 60 * .5f; mx.V += Math.Clamp(side_, -12, 12) * dt * 60 * .5f + Sway * dt * 60; my.V -= heave.V * dt * 1.2f; if (Bend is { } hold) { mx.Go(hold.X, dt, 12, .9f); my.Go(hold.Y, dt, 12, .9f); } else { mx.Go(Math.Clamp(-roll.V * .02f, -3, 3), dt, 10.5f, .085f); my.Go(Math.Clamp(forward * .035f, -9, 9), dt, 10.5f, .085f); } mx.X = Math.Clamp(mx.X, -58, 58); my.X = Math.Clamp(my.X, -34, 34);
        var bend = Matrix4x4.CreateRotationX(-Rad(my.X * .42f)) * Matrix4x4.CreateRotationY(Rad(mx.X * .42f)); var par = Hull; for (int i = 0; i < 3; i++) { Palette[mast + i] = On(mast + i, bend, par); par = Palette[mast + i]; }

        // ---- the lamps
        blinkAt += dt; if ((blinkIn -= dt) < 0) { blinkIn = 2.4f + (float)rnd.NextDouble() * 5; if (Blinks && blinkAt > 1) blinkAt = 0; } float shut = blinkAt < .34f ? MathF.Pow(MathF.Sin(blinkAt / .34f * MathF.PI), 2) : 0; open.Go(Open, dt, 16); wink.Go(Wink, dt, 18); smile.Go(Smile, dt, 9); gape.Go(Gape, dt, 14); light.Go(Light, dt, 12); gaze.Go(Math.Clamp(Gaze + nod.X * .10f, -3, 3), dt, 12); tint.Go(Tint, dt, 9); strip.Go(StripLight, dt, 8); stripTint.Go(StripTint, dt, 8); stop.Go(Math.Clamp(Stop + (vel * MathF.Sign(forward) < -60 && MathF.Abs(forward) > 4 ? 1 : 0), 0, 1.4f), dt, 16); bay.Go(BayLight * Math.Clamp(LidNow * 5, 0, 1), dt, 12);
        openNow = Math.Clamp(open.X, .03f, 1.1f) * (1 - .96f * shut); signalAt = Signal == 0 ? 0 : signalAt + dt; blinkOn = Signal != 0 && signalAt % .72f < .40f; wordsUp += ((Words > .3f ? 1 : 0) - wordsUp) * (1 - MathF.Exp(-dt * 10)); int kind = (int)Shape; if ((int)mouthB.X != kind && mouthMix >= .99f) { mouthA = mouthB; mouthB = new(kind, 0, 0, Aim); mouthMix = 0; } mouthMix = Math.Min(1, mouthMix + dt * 7); mouthB = mouthB with { Y = smile.X, Z = Math.Clamp(gape.X, 0, 1), W = Aim };

        // ---- places the brain wants to know
        HeadNow = Vector3.Transform(new Vector3(0, -30, 67), Palette[head]); FlagNow = Vector3.Transform(new Vector3(-22.6f, -.5f, 109), Palette[mast + 2]); FaceNow = Vector3.Transform(new Vector3(0, -40, 41), Hull); LidTip = Vector3.Transform(new Vector3(0, 44, 58), Palette[lid]); BayNow = Vector3.Transform(new Vector3(0, 15, 34), Hull); NoseNow = Vector3.Transform(new Vector3(0, -40, 30), Hull); TailNow = Vector3.Transform(new Vector3(0, 46, 40), Hull); for (int i = 0; i < 2; i++) EyeNow[i] = Vector3.Transform(new Vector3(i == 0 ? 9 : -9, -41, 40.7f), Hull); Ahead = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitY, Hull)); float by = s >= 0 ? -26.5f : 26.5f; for (int i = 0; i < 2; i++) { var e = new Vector3(by, i == 0 ? -11.5f : 44, 51.6f); Rim[i] = Vector3.Transform(e, Hull); Lip[i] = Vector3.Transform(e + new Vector3(0, 0, .6f), Palette[lid]); }
    }
    private float fWas, yWas, openNow = 1; private bool blinkOn;

    public void Paint(RoverPose p)
    {
        Palette.CopyTo(p.Skin, 0); float w = Math.Clamp(wordsUp, 0, 1); for (int i = 0; i < 2; i++) { float o = openNow * (1 - (i == 0 ? wink.X : 0)); o = Math.Max(o, .03f); float half = 9.4f * o * (1 - .56f * w), mid = 40.7f + gaze.X * (1 - o * .6f) * 1.6f + 4.7f * w; p.BarA[i] = new(mid, Math.Max(half, .9f), light.X * (o < .06f ? .75f : 1), 0); bool sig = blinkOn && (Signal == 2 || (MathF.Cos(Yaw * MathF.PI / 180) >= 0 ? i == 0 : i == 1) == (Signal > 0)); p.BarC[i] = new(sig ? Amber : tint.X, 1); }
        p.MouthA = mouthA; p.MouthB = mouthB; p.MouthC = new(MouthTint, mouthMix * mouthMix * (3 - 2 * mouthMix)); float l = 0, r = 0; if (blinkOn) { bool plus = MathF.Cos(Yaw * MathF.PI / 180) >= 0; if (Signal == 2) l = r = 1; else if (Signal > 0 == plus) l = 1; else r = 1; } p.StripC = new(Vector3.Max(stripTint.X, default), Math.Max(0, strip.X) * (blinkOn ? .35f : 1)); p.StripM = new((float)StripMode, StripPhase, l, r); p.Back = new(Math.Max(0, stop.X), Reverse, Math.Max(0, bay.X), FlagLight); p.BayAt = new(Vector3.Transform(new Vector3(0, 30, 53), Palette[lid]), 1);
        float dim = Math.Clamp(1 - Z / 70, 0, 1); for (int i = 0; i < 6; i++) { var f = WheelNow[i]; p.Spots[i] = new(f.X, f.Y, 13 * (1 + Z / 80), .62f * dim * Math.Clamp(1.2f - (f.Z - Radius) / 14, .1f, 1)); } for (int i = 0; i < 3; i++) { var f = Vector3.Transform(new Vector3(0, (i - 1) * 25, 0), Hull); p.Spots[6 + i] = new(f.X, f.Y, 34 * (1 + Z / 90), .40f * dim); }
    }
}

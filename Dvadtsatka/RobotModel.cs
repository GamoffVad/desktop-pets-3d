using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Dvadtsatka;

/// <summary>Mesh, skeleton and clips written by petexp.py. Space: centimetres, Z up, the face looks along -Y.</summary>
internal sealed class RobotModel
{
    internal sealed record Part(string Material, int Start, int Count);
    internal sealed class Clip { public required int Frames; public required float[] Data; public float Length => (Frames - 1) / 30f; }
    internal struct Local { public Vector3 P; public Quaternion Q; }

    public byte[] Vertices = []; public byte[] Indices = []; public int Stride; public int IndexCount;
    public string[] Names = []; public int[] Parents = []; public Part[] Parts = []; public Matrix4x4[] Rest = [], RestInverse = [];
    public readonly Dictionary<string, Clip> Clips = [];

    public static RobotModel Load(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file));
        if (r.ReadUInt32() != 0x50303244) throw new InvalidDataException("Файл робота повреждён: " + file);
        using var doc = JsonDocument.Parse(r.ReadBytes(r.ReadInt32())); var h = doc.RootElement; var m = new RobotModel();
        int nv = h.GetProperty("vertices").GetInt32(); m.IndexCount = h.GetProperty("indices").GetInt32(); m.Stride = h.GetProperty("stride").GetInt32();
        m.Names = [.. h.GetProperty("bones").EnumerateArray().Select(b => b.GetProperty("name").GetString()!)];
        m.Parents = [.. h.GetProperty("bones").EnumerateArray().Select(b => b.GetProperty("parent").GetInt32())];
        m.Parts = [.. h.GetProperty("parts").EnumerateArray().Select(p => new Part(p.GetProperty("material").GetString()!, p.GetProperty("start").GetInt32(), p.GetProperty("count").GetInt32()))];
        m.Vertices = r.ReadBytes(nv * m.Stride); m.Indices = r.ReadBytes(m.IndexCount * 4);
        int nb = m.Names.Length; float[] f = Floats(r, nb * 16); m.Rest = new Matrix4x4[nb]; m.RestInverse = new Matrix4x4[nb];
        for (int i = 0; i < nb; i++)
        {
            var s = f.AsSpan(i * 16, 16); // the file has column vectors, System.Numerics wants row vectors: transpose
            m.Rest[i] = new Matrix4x4(s[0], s[4], s[8], s[12], s[1], s[5], s[9], s[13], s[2], s[6], s[10], s[14], s[3], s[7], s[11], s[15]);
            Matrix4x4.Invert(m.Rest[i], out m.RestInverse[i]);
        }
        foreach (var c in h.GetProperty("clips").EnumerateArray())
        {
            int n = c.GetProperty("frames").GetInt32();
            m.Clips[c.GetProperty("name").GetString()!] = new Clip { Frames = n, Data = Floats(r, n * nb * 7) };
        }
        return m;
    }

    private static float[] Floats(BinaryReader r, int n) => MemoryMarshal.Cast<byte, float>(r.ReadBytes(n * 4)).ToArray();

    public void Sample(Clip c, float time, bool loop, Local[] into)
    {
        int nb = Names.Length; float len = c.Length, t = loop ? time % len : Math.Clamp(time, 0, len), x = t * 30f;
        int a = Math.Min((int)x, c.Frames - 1), b = Math.Min(a + 1, c.Frames - 1); float k = x - a;
        for (int i = 0; i < nb; i++)
        {
            var p = c.Data.AsSpan((a * nb + i) * 7, 7); var q = c.Data.AsSpan((b * nb + i) * 7, 7);
            into[i].P = Vector3.Lerp(new(p[0], p[1], p[2]), new(q[0], q[1], q[2]), k);
            into[i].Q = Quaternion.Slerp(new(p[3], p[4], p[5], p[6]), new(q[3], q[4], q[5], q[6]), k);
        }
    }
}

/// <summary>A sign or a spark that flies near the robot. Cells of the picture: 0-19 numbers, then the names below.</summary>
internal struct Sprite { public const int Z = 20, Note = 21, Notes = 22, Heart = 23, Bang = 24, Ask = 25, Star = 26, Dots = 27, Puff = 28, Drop = 29, /* sheets of paper: with lines, with words */ Leaf = 30, Kick = 31; public Vector3 P, V, Colour; public float Age, Life, Size, Turn, Spin, Pull; public int Cell; }

/// <summary>What the pet does right now; the numbers are already smoothed by the brain.</summary>
/// <summary>What the New Year scene throws on a pet: how much darker the evening is, the flash in the sky and where it comes from, the lit tree and its middle in centimetres of the pet.</summary>
internal readonly record struct SceneLight(float Dim, Vector3 Sky, Vector3 SkyFrom, Vector3 Tree, Vector3 TreeAt);

internal sealed class RobotPose
{
    public SceneLight Light;
    public Vector2 Look, Eyes;               // degrees: X to the right of the screen, Y down
    public Vector2 Lean, Sway;               // -1..1 from the speed; antenna deflection in degrees
    public float Time, Yaw, ArmLift, ArmTrail, Turn, Bow, Lift;
    public string? Emote; public float EmoteTime, EmoteWeight;
    public float Blink, Open, Happy, Glow = 1, Thrust = .6f;
    public float Die, DieSpin; public Vector3 DieAt = new(0, 0, 196);  // hologram over the head
    public readonly Dictionary<string, (Vector3 Turn, Vector3 Move)> Extra = []; // what a scene adds to a bone: nod, tilt, turn in degrees and a shift in cm
    public Vector3 Flip; public float EyeR = 1, EyeL = 1;                  // somersault about the middle of the body; size of the eyes
    public readonly Matrix4x4?[] Props = new Matrix4x4?[8];                  // where the things are, null when hidden
    public Matrix4x4 HeadNow = Matrix4x4.Identity, ArmRNow = Matrix4x4.Identity, ArmLNow = Matrix4x4.Identity, AntennaNow = Matrix4x4.Identity; // written by the rig: how these parts have moved from rest
    public Vector4 Tint; /* another colour of the lamps, W: how much */ public readonly Vector4[] Cuts = new Vector4[2]; /* he sits in the box of the rover: nothing is drawn beyond a straight edge; X, Y: the way to what stays, pixels down; Z: centimetres; W: on */
    public readonly List<Sprite> Sprites = [];
    public void Add(string bone, float nod = 0, float tilt = 0, float turn = 0, float x = 0, float y = 0, float z = 0) { Extra.TryGetValue(bone, out var e); Extra[bone] = (e.Turn + new Vector3(nod, tilt, turn), e.Move + new Vector3(x, y, z)); }
}

internal sealed class RobotRig(RobotModel m)
{
    private readonly RobotModel.Local[] idle = new RobotModel.Local[m.Names.Length], emote = new RobotModel.Local[m.Names.Length];
    private readonly Matrix4x4[] world = new Matrix4x4[m.Names.Length];
    public readonly Matrix4x4[] Palette = new Matrix4x4[m.Names.Length];
    public Matrix4x4 World(string bone) => world[Array.IndexOf(m.Names, bone)];
    private const float D = MathF.PI / 180;

    public void Evaluate(RobotPose p)
    {
        m.Sample(m.Clips["Idle"], p.Time, true, idle);
        if (p.Emote is { } em && p.EmoteWeight > .001f)
        {
            m.Sample(m.Clips[em], p.EmoteTime, false, emote); float w = p.EmoteWeight * p.EmoteWeight * (3 - 2 * p.EmoteWeight);
            for (int i = 0; i < idle.Length; i++) { idle[i].P = Vector3.Lerp(idle[i].P, emote[i].P, w); idle[i].Q = Quaternion.Slerp(idle[i].Q, emote[i].Q, w); }
        }
        float s = p.Time, speed = MathF.Min(1, p.Lean.Length());
        for (int i = 0; i < idle.Length; i++)
        {
            var local = Matrix4x4.CreateFromQuaternion(idle[i].Q) * Matrix4x4.CreateTranslation(idle[i].P);
            world[i] = m.Parents[i] < 0 ? local : local * world[m.Parents[i]];
            string n = m.Names[i];
            switch (n)
            {
                case "body": Rotate(i, 10 * p.Lean.Y + p.Bow * .35f, 17 * p.Lean.X, p.Turn + p.Yaw, new(0, 0, MathF.Sin(s * 1.9f) * 2.2f + p.Lift)); break;
                case "thruster": Rotate(i, 0, 13 * p.Lean.X, 0); break;
                case "neck": Rotate(i, p.Look.Y * .2f, -6 * p.Lean.X, p.Look.X * .25f); break;
                case "head": Rotate(i, p.Look.Y * .8f + p.Bow, -5 * p.Lean.X + MathF.Sin(s * .83f) * 1.6f + p.Look.X * .06f, p.Look.X * .75f); break;
                case "eyes": Slide(i, p.Eyes); break;
                case "antenna_01" or "antenna_02" or "antenna_03" or "antenna_04": float k = .10f + .10f * (n[^1] - '1'); Rotate(i, p.Sway.Y * k, p.Sway.X * k, 0); break;
                case "arm_L": Rotate(i, -30 * p.ArmTrail, -(50 * p.ArmLift + 9 * speed + MathF.Sin(s * 1.9f + .7f) * 2.5f), 0); break;
                case "arm_R": Rotate(i, -30 * p.ArmTrail, 50 * p.ArmLift + 9 * speed + MathF.Sin(s * 1.9f + .7f) * 2.5f, 0); break;
            }
            if (n == "root" && p.Flip != Vector3.Zero) { var c = new Vector3(0, 0, 90); world[i] *= Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateRotationY(p.Flip.Y * D) * Matrix4x4.CreateRotationX(p.Flip.X * D) * Matrix4x4.CreateRotationZ(p.Flip.Z * D) * Matrix4x4.CreateTranslation(c); }
            if (p.Extra.TryGetValue(n, out var e2)) Rotate(i, e2.Turn.X, e2.Turn.Y, e2.Turn.Z, e2.Move);
            float big = n == "eye_R" ? p.EyeR : n == "eye_L" ? p.EyeL : 1; // a bigger eye also comes forward, or its edges would sink into the curved glass
            if (big != 1) { int h = m.Parents[i]; world[i] = Matrix4x4.CreateScale(big) * world[i] * Matrix4x4.CreateTranslation(Vector3.TransformNormal(new(0, -9 * MathF.Max(0, big - 1), 0), m.RestInverse[h] * world[h])); }
            Palette[i] = m.RestInverse[i] * world[i];
        }
        Matrix4x4 Of(string b) => Palette[Array.IndexOf(m.Names, b)]; p.HeadNow = Of("head"); p.ArmRNow = Of("arm_R"); p.ArmLNow = Of("arm_L"); p.AntennaNow = Of("antenna_04");
    }

    // component axes: nod about X, tilt to the right of the screen about Y, turn to the right about Z
    private void Rotate(int i, float nod, float tilt, float turn, Vector3 move = default)
    {
        var at = world[i].Translation; world[i].Translation = Vector3.Zero;
        world[i] *= Matrix4x4.CreateRotationY(tilt * D) * Matrix4x4.CreateRotationX(nod * D) * Matrix4x4.CreateRotationZ(turn * D); world[i].Translation = at + move;
    }

    // the eyes glide over the curved screen: a turn about the middle of the head in the head's own axes
    private void Slide(int i, Vector2 deg)
    {
        int h = Array.IndexOf(m.Names, "head"); var head = world[h]; var c = Vector3.Transform(new Vector3(0, 0, 98), m.RestInverse[h] * head);
        var turn = m.RestInverse[h] * head; turn.Translation = Vector3.Zero; Matrix4x4.Invert(turn, out var back);
        world[i] *= Matrix4x4.CreateTranslation(-c) * back * Matrix4x4.CreateRotationX(deg.Y * D) * Matrix4x4.CreateRotationZ(deg.X * D) * turn * Matrix4x4.CreateTranslation(c);
    }
}

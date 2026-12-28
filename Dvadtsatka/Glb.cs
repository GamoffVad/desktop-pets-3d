using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace Dvadtsatka;

/// <summary>Something in a file from outside is not as it should be. The message is for the person.</summary>
internal sealed class PackException(string text) : Exception(text);

/// <summary>One motion of a guest, thirty pictures a second: place, turn and size of every node against its parent.</summary>
internal sealed class Move(string name, int frames, int nodes, float[] data)
{
    public const float Fps = 30; public const int Step = 10; public string Name => name; public float Length => Math.Max(1, frames - 1) / Fps; private readonly int stride = nodes * Step;
    public void Sample(float t, bool loop, Vector3[] at, Quaternion[] turn, Vector3[] size)
    {
        float l = Length; t = loop ? t - MathF.Floor(t / l) * l : Math.Clamp(t, 0, l); float f = t * Fps; int a = Math.Clamp((int)f, 0, frames - 1), b = Math.Min(a + 1, frames - 1); float k = f - a; var x = data.AsSpan(a * stride, stride); var y = data.AsSpan(b * stride, stride);
        for (int i = 0; i < nodes; i++) { int o = i * Step; at[i] = Vector3.Lerp(new(x[o], x[o + 1], x[o + 2]), new(y[o], y[o + 1], y[o + 2]), k); turn[i] = Quaternion.Lerp(new(x[o + 3], x[o + 4], x[o + 5], x[o + 6]), new(y[o + 3], y[o + 4], y[o + 5], y[o + 6]), k); size[i] = Vector3.Lerp(new(x[o + 7], x[o + 8], x[o + 9]), new(y[o + 7], y[o + 8], y[o + 9]), k); }
    }
}

/// <summary>What a surface looks like. Pictures are numbers in GuestModel.Images, -1: none.</summary>
internal sealed record Cloth(Vector4 Colour, float Rough, float Metal, Vector3 Light, int Base, int Orm, int Normal, int Ao, int Glow, float Cut, bool Blend);
internal readonly record struct Piece(int First, int Count, int Cloth);

/// <summary>
/// A pet that comes from a file: a glTF 2.0 model in one piece (.glb), as Blender and the others write it. Only data is read, and everything is measured before it is used: a broken file gives a PackException, never more.
/// Inside: a hundred units tall at size 1, Z up, the face looks along -Y.
/// </summary>
internal sealed class GuestModel
{
    public const int Stride = 68, MostBones = 200, MostTriangles = 400_000, MostNodes = 1000; private const float Tall = 100;
    public byte[] Vertices = [], Indices = []; public readonly List<Piece> Pieces = []; public readonly List<Cloth> Cloths = []; public readonly List<byte[]> Images = []; public readonly Dictionary<string, Move> Moves = new(StringComparer.OrdinalIgnoreCase);
    public string[] Names = []; public int[] Parent = [], Order = []; public Vector3[] At = [], Size = []; public Quaternion[] Turn = []; public (int Node, Matrix4x4 Back)[] Bones = []; /// <summary>From the space of the file to ours.</summary>
    public Matrix4x4 Fit = Matrix4x4.Identity; public Vector3 Low, High; public float[] Half = []; public int Triangles;
    public int Node(string? name) => name is null ? -1 : Array.FindIndex(Names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

    private JsonElement root; private byte[] bin = []; private readonly List<Vertex> verts = []; private readonly List<uint> index = []; private readonly Dictionary<(int Skin, int Joint), int> bone = []; private readonly List<(int, Matrix4x4)> bones = [];
    [StructLayout(LayoutKind.Sequential)] internal struct Vertex { public Vector3 P, N; public Vector4 T; public Vector2 U; public uint I; public Vector4 W; }
    private static PackException Bad(string s) => new("Модель: " + s); private JsonElement[] List(string name) => root.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? [.. a.EnumerateArray()] : [];
    private static int Int(JsonElement e, string n, int or = -1) => e.TryGetProperty(n, out var v) && v.TryGetInt32(out int i) ? i : or; private static float Num(JsonElement e, string n, float or) => e.TryGetProperty(n, out var v) && v.TryGetSingle(out float f) && float.IsFinite(f) ? f : or;
    private static float[] Nums(JsonElement e, string n, params float[] or) { if (!e.TryGetProperty(n, out var v) || v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != or.Length) return or; var o = v.EnumerateArray().Select(x => x.GetSingle()).ToArray(); return o.All(float.IsFinite) ? o : or; }

    public static GuestModel Load(byte[] file, float size = 1)
    {
        try { var m = new GuestModel(); m.Read(file); m.Measure(size); m.root = default; m.bin = []; m.verts.Clear(); m.index.Clear(); return m; }
        catch (PackException) { throw; } catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or IndexOutOfRangeException or KeyNotFoundException or FormatException or OverflowException) { throw Bad("файл повреждён"); }
    }
    private void Read(byte[] f)
    {
        if (f.Length < 28 || BitConverter.ToUInt32(f, 0) != 0x46546C67) throw Bad("это не файл GLB"); if (BitConverter.ToUInt32(f, 4) != 2) throw Bad("нужен glTF версии 2"); long at = 12; string? text = null;
        while (at + 8 <= f.Length) { long n = BitConverter.ToUInt32(f, (int)at); uint kind = BitConverter.ToUInt32(f, (int)at + 4); at += 8; if (at + n > f.Length) throw Bad("файл обрывается"); if (kind == 0x4E4F534A && text is null) text = System.Text.Encoding.UTF8.GetString(f, (int)at, (int)n); else if (kind == 0x004E4942 && bin.Length == 0) bin = f.AsSpan((int)at, (int)n).ToArray(); at += n; }
        if (text is null) throw Bad("в файле нет описания"); using var doc = JsonDocument.Parse(text, new() { MaxDepth = 64 }); root = doc.RootElement.Clone(); foreach (var x in List("extensionsRequired")) if (x.GetString() is { } s && s is not ("KHR_materials_emissive_strength" or "KHR_materials_specular" or "KHR_materials_ior" or "KHR_materials_clearcoat" or "KHR_materials_sheen")) throw Bad($"сохранена со сжатием или с дополнением {s}, сохраните её без него");
        Nodes(); Look(); var nodes = List("nodes"); for (int i = 0; i < nodes.Length; i++) if (Int(nodes[i], "mesh") is >= 0 and var m) Mesh(List("meshes")[m], i, Int(nodes[i], "skin")); if (index.Count == 0) throw Bad("в ней нет ни одной поверхности"); Bones = [.. bones]; Clips();
    }

    // ---- numbers of the file
    private float[] Floats(int id, int width, bool scaled = false)
    {
        var a = List("accessors")[id]; if (a.TryGetProperty("sparse", out _)) throw Bad("редкие данные не поддерживаются"); int n = Int(a, "count"), kind = Int(a, "componentType"), w = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => 0 }; if (w != width || n <= 0 || n > 4_000_000) throw Bad("неверные данные"); int one = kind switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw Bad("неверные данные") };
        var v = List("bufferViews")[Int(a, "bufferView")]; if (Int(v, "buffer", 0) != 0) throw Bad("части модели лежат в других файлах"); long start = (long)Int(v, "byteOffset", 0) + Int(a, "byteOffset", 0), step = Int(v, "byteStride", one * w); if (step < one * w || start < 0 || start + step * (n - 1) + one * w > bin.Length) throw Bad("данные выходят за край файла"); bool norm = scaled || a.TryGetProperty("normalized", out var q) && q.ValueKind == JsonValueKind.True; var o = new float[(long)n * w];
        for (int i = 0; i < n; i++) for (int j = 0; j < w; j++) { int p = (int)(start + i * step + j * one); float x = kind switch { 5126 => BitConverter.ToSingle(bin, p), 5120 => (sbyte)bin[p] / (norm ? 127f : 1), 5121 => bin[p] / (norm ? 255f : 1), 5122 => BitConverter.ToInt16(bin, p) / (norm ? 32767f : 1), 5123 => BitConverter.ToUInt16(bin, p) / (norm ? 65535f : 1), _ => BitConverter.ToUInt32(bin, p) }; if (!float.IsFinite(x)) throw Bad("в ней есть испорченные числа"); o[i * w + j] = x; }
        return o;
    }

    private void Nodes()
    {
        var l = List("nodes"); int n = l.Length; if (n == 0 || n > MostNodes) throw Bad($"частей должно быть от 1 до {MostNodes}"); Names = new string[n]; Parent = new int[n]; At = new Vector3[n]; Size = new Vector3[n]; Turn = new Quaternion[n]; Array.Fill(Parent, -1);
        for (int i = 0; i < n; i++)
        {
            var e = l[i]; Names[i] = e.TryGetProperty("name", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : "node" + i; if (e.TryGetProperty("matrix", out _)) { var m = ToMatrix(Nums(e, "matrix", 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), 0); if (!Matrix4x4.Decompose(m, out Size[i], out Turn[i], out At[i])) throw Bad("неверное положение частей"); }
            else { var t = Nums(e, "translation", 0, 0, 0); var r = Nums(e, "rotation", 0, 0, 0, 1); var z = Nums(e, "scale", 1, 1, 1); At[i] = new(t[0], t[1], t[2]); var q = new Quaternion(r[0], r[1], r[2], r[3]); Turn[i] = q.LengthSquared() > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity; Size[i] = new(z[0], z[1], z[2]); }
            if (e.TryGetProperty("children", out var c)) foreach (var k in c.EnumerateArray()) { int j = k.GetInt32(); if (j < 0 || j >= n || Parent[j] >= 0 || j == i) throw Bad("неверный порядок частей"); Parent[j] = i; }
        }
        var order = new List<int>(); var done = new bool[n]; for (int turn = 0; order.Count < n; turn++) { int was = order.Count; for (int i = 0; i < n; i++) if (!done[i] && (Parent[i] < 0 || done[Parent[i]])) { done[i] = true; order.Add(i); } if (order.Count == was) throw Bad("части замкнуты в кольцо"); } Order = [.. order];
    }
    private static Matrix4x4 ToMatrix(float[] f, int o) => new(f[o], f[o + 1], f[o + 2], f[o + 3], f[o + 4], f[o + 5], f[o + 6], f[o + 7], f[o + 8], f[o + 9], f[o + 10], f[o + 11], f[o + 12], f[o + 13], f[o + 14], f[o + 15]);

    private void Look()
    {
        var pics = List("images"); var views = List("bufferViews"); if (pics.Length > 64) throw Bad("слишком много текстур"); foreach (var p in pics) { int v = Int(p, "bufferView"); if (v < 0) throw Bad("текстуры должны лежать внутри файла GLB"); long s = Int(views[v], "byteOffset", 0), n = Int(views[v], "byteLength"); if (n <= 0 || s < 0 || s + n > bin.Length) throw Bad("текстура повреждена"); Images.Add(bin.AsSpan((int)s, (int)n).ToArray()); }
        var tex = List("textures"); int Pic(JsonElement e, string n) { if (!e.TryGetProperty(n, out var t)) return -1; int i = Int(t, "index"); if (i < 0 || i >= tex.Length) return -1; int k = Int(tex[i], "source"); return k >= 0 && k < Images.Count ? k : -1; }
        foreach (var m in List("materials"))
        {
            var p = m.TryGetProperty("pbrMetallicRoughness", out var q) ? q : default; bool has = p.ValueKind == JsonValueKind.Object; var c = has ? Nums(p, "baseColorFactor", 1, 1, 1, 1) : [1, 1, 1, 1]; var g = Nums(m, "emissiveFactor", 0, 0, 0); float power = m.TryGetProperty("extensions", out var x) && x.TryGetProperty("KHR_materials_emissive_strength", out var z) ? Math.Clamp(Num(z, "emissiveStrength", 1), 0, 20) : 1; string mode = m.TryGetProperty("alphaMode", out var a) ? a.GetString() ?? "" : "";
            Cloths.Add(new(new(c[0], c[1], c[2], c[3]), has ? Num(p, "roughnessFactor", 1) : 1, has ? Num(p, "metallicFactor", 1) : 1, new Vector3(g[0], g[1], g[2]) * power, has ? Pic(p, "baseColorTexture") : -1, has ? Pic(p, "metallicRoughnessTexture") : -1, Pic(m, "normalTexture"), Pic(m, "occlusionTexture"), Pic(m, "emissiveTexture"), mode == "MASK" ? Num(m, "alphaCutoff", .5f) : 0, mode == "BLEND"));
        }
        if (Cloths.Count > 64) throw Bad("слишком много материалов"); Cloths.Add(new(new(.8f, .8f, .8f, 1), .7f, 0, default, -1, -1, -1, -1, -1, 0, false));
    }

    private int Bone(int skin, int joint, int node, Matrix4x4 back) { if (bone.TryGetValue((skin, joint), out int i)) return i; if (bones.Count >= MostBones) throw Bad($"костей больше {MostBones}"); bones.Add((node, back)); return bone[(skin, joint)] = bones.Count - 1; }
    private void Mesh(JsonElement mesh, int node, int skin)
    {
        int[] map = []; if (skin >= 0) { var s = List("skins")[skin]; var j = s.GetProperty("joints").EnumerateArray().Select(x => x.GetInt32()).ToArray(); if (j.Any(x => x < 0 || x >= Names.Length)) throw Bad("неверные кости"); int ib = Int(s, "inverseBindMatrices"); var f = ib >= 0 ? Floats(ib, 16) : null; if (f is not null && f.Length < j.Length * 16) throw Bad("неверные кости"); map = [.. j.Select((n, i) => Bone(skin, i, n, f is null ? Matrix4x4.Identity : ToMatrix(f, i * 16)))]; } else map = [Bone(-1 - node, 0, node, Matrix4x4.Identity)];
        foreach (var p in mesh.GetProperty("primitives").EnumerateArray())
        {
            if (Int(p, "mode", 4) != 4) continue; var a = p.GetProperty("attributes"); int first = verts.Count; var pos = Floats(Int(a, "POSITION"), 3); int n = pos.Length / 3; if (verts.Count + n > 3 * MostTriangles) throw Bad("слишком много точек"); float[]? Get(string s, int w, bool scaled = false) { int i = Int(a, s); if (i < 0) return null; var f = Floats(i, w, scaled); return f.Length == n * w ? f : throw Bad("неверные данные"); }
            var nor = Get("NORMAL", 3); var tan = Get("TANGENT", 4); var uv = Get("TEXCOORD_0", 2); var jo = skin >= 0 ? Get("JOINTS_0", 4) : null; var we = skin >= 0 ? Get("WEIGHTS_0", 4, scaled: List("accessors")[Math.Max(0, Int(a, "WEIGHTS_0", 0))].GetProperty("componentType").GetInt32() != 5126) : null;
            uint[] ix; if (Int(p, "indices") is >= 0 and var ii) { var f = Indices_(ii); if (f.Any(x => x >= n)) throw Bad("неверные данные"); ix = f; } else ix = [.. Enumerable.Range(0, n).Select(i => (uint)i)]; int tri = ix.Length / 3; if ((index.Count / 3) + tri > MostTriangles) throw Bad($"треугольников больше {MostTriangles / 1000} тысяч"); Triangles += tri;
            var v = new Vertex[n]; for (int i = 0; i < n; i++)
            {
                ref var x = ref v[i]; x.P = new(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]); if (nor is not null) x.N = new(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]); if (tan is not null) x.T = new(tan[i * 4], tan[i * 4 + 1], tan[i * 4 + 2], tan[i * 4 + 3]); if (uv is not null) x.U = new(uv[i * 2], uv[i * 2 + 1]);
                if (jo is not null && we is not null) { float sum = we[i * 4] + we[i * 4 + 1] + we[i * 4 + 2] + we[i * 4 + 3]; if (sum < 1e-5f) { x.I = (uint)map[0]; x.W = new(1, 0, 0, 0); continue; } uint pack = 0; for (int k = 0; k < 4; k++) { int j = (int)jo[i * 4 + k]; if (j < 0 || j >= map.Length) j = 0; pack |= (uint)map[j] << (8 * k); } x.I = pack; x.W = new Vector4(we[i * 4], we[i * 4 + 1], we[i * 4 + 2], we[i * 4 + 3]) / sum; } else { x.I = (uint)map[0]; x.W = new(1, 0, 0, 0); }
            }
            if (nor is null) for (int i = 0; i + 2 < ix.Length; i += 3) { var c = Vector3.Cross(v[ix[i + 1]].P - v[ix[i]].P, v[ix[i + 2]].P - v[ix[i]].P); v[ix[i]].N += c; v[ix[i + 1]].N += c; v[ix[i + 2]].N += c; }
            if (tan is null && uv is not null) { var t = new Vector3[n]; var b = new Vector3[n]; for (int i = 0; i + 2 < ix.Length; i += 3) { ref var A = ref v[ix[i]]; ref var B = ref v[ix[i + 1]]; ref var C = ref v[ix[i + 2]]; Vector3 e = B.P - A.P, g = C.P - A.P; Vector2 u = B.U - A.U, w = C.U - A.U; float det = u.X * w.Y - w.X * u.Y; if (MathF.Abs(det) < 1e-12f) continue; var s = (e * w.Y - g * u.Y) / det; var r = (g * u.X - e * w.X) / det; foreach (var q in new[] { ix[i], ix[i + 1], ix[i + 2] }) { t[q] += s; b[q] += r; } } for (int i = 0; i < n; i++) { var N = Unit(v[i].N, Vector3.UnitY); var T = t[i] - N * Vector3.Dot(N, t[i]); v[i].T = new(Unit(T, Side(N)), Vector3.Dot(Vector3.Cross(N, T), b[i]) < 0 ? -1 : 1); } }
            for (int i = 0; i < n; i++) { v[i].N = Unit(v[i].N, Vector3.UnitY); if (v[i].T == default) v[i].T = new(Side(v[i].N), 1); } verts.AddRange(v); int mat = Int(p, "material"); if (mat < 0 || mat >= Cloths.Count - 1) mat = Cloths.Count - 1; Pieces.Add(new(index.Count, tri * 3, mat)); for (int i = 0; i < tri * 3; i++) index.Add(ix[i] + (uint)first);
        }
    }
    private uint[] Indices_(int id) { var a = List("accessors")[id]; int n = Int(a, "count"), kind = Int(a, "componentType"), one = kind switch { 5121 => 1, 5123 => 2, 5125 => 4, _ => throw Bad("неверные данные") }; if (n <= 0 || n > 3 * MostTriangles) throw Bad($"треугольников больше {MostTriangles / 1000} тысяч"); var v = List("bufferViews")[Int(a, "bufferView")]; long s = (long)Int(v, "byteOffset", 0) + Int(a, "byteOffset", 0); if (s < 0 || s + (long)n * one > bin.Length) throw Bad("данные выходят за край файла"); var o = new uint[n]; for (int i = 0; i < n; i++) { int p = (int)s + i * one; o[i] = one == 1 ? bin[p] : one == 2 ? BitConverter.ToUInt16(bin, p) : BitConverter.ToUInt32(bin, p); } return o; }
    private static Vector3 Unit(Vector3 v, Vector3 or) { float l = v.Length(); return l > 1e-12f && float.IsFinite(l) ? v / l : or; } private static Vector3 Side(Vector3 n) => Unit(Vector3.Cross(n, MathF.Abs(n.Y) < .9f ? Vector3.UnitY : Vector3.UnitX), Vector3.UnitX);

    private void Clips()
    {
        var all = List("animations"); if (all.Length > 200) throw Bad("слишком много движений"); int n = Names.Length; long sum = 0; int made = 0; foreach (var a in all)
        {
            string name = a.TryGetProperty("name", out var s) && s.GetString() is { Length: > 0 } q ? q : "clip" + made; made++; var sam = a.GetProperty("samplers").EnumerateArray().ToArray(); var ch = new List<(int Node, int Way, float[] Time, float[] Value, int Width, bool Step, bool Cubic)>(); float end = 0; foreach (var c in a.GetProperty("channels").EnumerateArray())
            {
                var to = c.GetProperty("target"); int node = Int(to, "node"), way = to.GetProperty("path").GetString() switch { "translation" => 0, "rotation" => 1, "scale" => 2, _ => -1 }; if (node < 0 || node >= n || way < 0) continue; var x = sam[Int(c, "sampler")]; string how = x.TryGetProperty("interpolation", out var h) ? h.GetString() ?? "" : ""; var time = Floats(Int(x, "input"), 1); int w = way == 1 ? 4 : 3; var val = Floats(Int(x, "output"), w, false); bool cubic = how == "CUBICSPLINE"; if (val.Length < time.Length * w * (cubic ? 3 : 1)) throw Bad("движение повреждено"); ch.Add((node, way, time, val, w, how == "STEP", cubic)); end = Math.Max(end, time[^1]);
            }
            if (ch.Count == 0) continue; if (end > 60) throw Bad($"движение {name} длиннее минуты"); int frames = Math.Max(2, (int)MathF.Round(end * Move.Fps) + 1); sum += (long)frames * n * Move.Step; if (sum > 80_000_000) throw Bad("движений слишком много"); var d = new float[frames * n * Move.Step];
            for (int f = 0; f < frames; f++) for (int i = 0; i < n; i++) { int o = (f * n + i) * Move.Step; d[o] = At[i].X; d[o + 1] = At[i].Y; d[o + 2] = At[i].Z; d[o + 3] = Turn[i].X; d[o + 4] = Turn[i].Y; d[o + 5] = Turn[i].Z; d[o + 6] = Turn[i].W; d[o + 7] = Size[i].X; d[o + 8] = Size[i].Y; d[o + 9] = Size[i].Z; }
            foreach (var c in ch) { int k = 0; Quaternion was = default; for (int f = 0; f < frames; f++) { float t = Math.Min(f / Move.Fps, end); while (k < c.Time.Length - 2 && c.Time[k + 1] <= t) k++; int m = Math.Min(k + 1, c.Time.Length - 1); float gap = c.Time[m] - c.Time[k], u = gap > 1e-6f ? Math.Clamp((t - c.Time[k]) / gap, 0, 1) : t >= c.Time[m] ? 1 : 0; if (c.Step) u = u >= 1 ? 1 : 0; int A = (c.Cubic ? k * 3 + 1 : k) * c.Width, B = (c.Cubic ? m * 3 + 1 : m) * c.Width, o = (f * n + c.Node) * Move.Step; if (c.Way == 1) { var r = Quaternion.Slerp(Fine(new(c.Value[A], c.Value[A + 1], c.Value[A + 2], c.Value[A + 3])), Fine(new(c.Value[B], c.Value[B + 1], c.Value[B + 2], c.Value[B + 3])), u); if (f > 0 && Quaternion.Dot(was, r) < 0) r = -r; was = r; d[o + 3] = r.X; d[o + 4] = r.Y; d[o + 5] = r.Z; d[o + 6] = r.W; } else for (int j = 0; j < 3; j++) d[o + (c.Way == 0 ? 0 : 7) + j] = c.Value[A + j] + (c.Value[B + j] - c.Value[A + j]) * u; } }
            Moves[name] = new(name, frames, n, d); if (name.Contains('|') && name[(name.LastIndexOf('|') + 1)..] is { Length: > 0 } tail) Moves.TryAdd(tail, Moves[name]);
        }
        static Quaternion Fine(Quaternion q) => q.LengthSquared() > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity;
    }

    // ---- how large it is, and how wide at every height
    /// <summary>Where every node is in the space of the file.</summary>
    public void Pose(Vector3[] at, Quaternion[] turn, Vector3[] size, Matrix4x4[] to) { foreach (int i in Order) { var m = Matrix4x4.CreateScale(size[i]) * Matrix4x4.CreateFromQuaternion(turn[i]) * Matrix4x4.CreateTranslation(at[i]); to[i] = Parent[i] < 0 ? m : m * to[Parent[i]]; } }
    private void Measure(float size)
    {
        // the first picture of "idle" when there is one: many models rest with their arms spread
        var at = (Vector3[])At.Clone(); var turn = (Quaternion[])Turn.Clone(); var big = (Vector3[])Size.Clone(); (Moves.GetValueOrDefault("idle") ?? Moves.Values.FirstOrDefault())?.Sample(0, true, at, turn, big); var w = new Matrix4x4[Names.Length]; Pose(at, turn, big, w); var pal = Bones.Select(b => b.Back * w[b.Node]).ToArray(); var pts = new Vector3[verts.Count];
        for (int i = 0; i < pts.Length; i++) { var v = verts[i]; Vector3 p = default; float[] q = [v.W.X, v.W.Y, v.W.Z, v.W.W]; for (int k = 0; k < 4; k++) if (q[k] > 0) p += Vector3.Transform(v.P, pal[(v.I >> (8 * k)) & 255]) * q[k]; pts[i] = new(p.X, -p.Z, p.Y); if (!float.IsFinite(p.X + p.Y + p.Z)) throw Bad("в ней есть испорченные числа"); }
        Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); foreach (uint i in index) { lo = Vector3.Min(lo, pts[i]); hi = Vector3.Max(hi, pts[i]); } float tall = hi.Z - lo.Z; if (tall < 1e-5f) throw Bad("она плоская"); float k_ = Tall * Math.Clamp(size, .4f, 1.25f) / tall, wide = Math.Max(hi.X - lo.X, hi.Y - lo.Y) * k_; if (wide > 150) k_ *= 150 / wide;
        // the middle of the feet, not of the hair or of what it holds, stands on the ground
        float fx = 0, fy = 0; int n = 0; foreach (var p in pts) if (p.Z < lo.Z + tall * .06f) { fx += p.X; fy += p.Y; n++; } fx /= Math.Max(1, n); fy /= Math.Max(1, n); Fit = new Matrix4x4(1, 0, 0, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1) * Matrix4x4.CreateTranslation(-fx, -fy, -lo.Z) * Matrix4x4.CreateScale(k_); Low = (lo - new Vector3(fx, fy, lo.Z)) * k_; High = (hi - new Vector3(fx, fy, lo.Z)) * k_;
        Half = new float[10]; foreach (var p in pts) { int r = Math.Clamp((int)((p.Z - lo.Z) / tall * 10), 0, 9); Half[r] = Math.Max(Half[r], MathF.Abs(p.X - fx) * k_); }
        Vertices = MemoryMarshal.AsBytes<Vertex>(CollectionsMarshal.AsSpan(verts)).ToArray(); Indices = MemoryMarshal.AsBytes<uint>(CollectionsMarshal.AsSpan(index)).ToArray();
    }
}

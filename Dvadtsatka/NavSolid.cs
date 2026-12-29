using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
namespace Dvadtsatka;

/// <summary>The rigid parts of Navigator as solids (written by solids.py): how deep a point lies in a part, and points spread over its skin. Everything in the space of the model at rest.</summary>
internal sealed class NavSolid
{
    internal sealed class Part { public int Bone; public float Cell; public Vector3 Low, Mid; public int Nx, Ny, Nz; public sbyte[] Grid = []; public Vector3[] Skin = []; public float Reach; }
    public readonly Part?[] Of; private NavSolid(int bones) => Of = new Part?[bones];
    public static NavSolid? Load(string file, int bones)
    {
        if (!File.Exists(file)) return null; using var r = new BinaryReader(File.OpenRead(file)); if (r.ReadUInt32() != 0x534E564E) throw new InvalidDataException("Файл повреждён: " + file); var s = new NavSolid(bones); int n = r.ReadInt32(); Vector3 V() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < n; i++) { var p = new Part { Bone = r.ReadInt32(), Cell = r.ReadSingle(), Low = V(), Nx = r.ReadInt32(), Ny = r.ReadInt32(), Nz = r.ReadInt32() }; int k = r.ReadInt32(); p.Grid = MemoryMarshal.Cast<byte, sbyte>(r.ReadBytes(p.Nx * p.Ny * p.Nz)).ToArray(); p.Skin = MemoryMarshal.Cast<byte, Vector3>(r.ReadBytes(k * 12)).ToArray(); var (a, b) = (p.Skin[0], p.Skin[0]); foreach (var x in p.Skin) { a = Vector3.Min(a, x); b = Vector3.Max(b, x); } p.Mid = (a + b) / 2; p.Reach = p.Skin.Max(x => Vector3.Distance(x, p.Mid)); s.Of[p.Bone] = p; }
        return s;
    }
    /// <summary>The distance of a point to the skin of a part, below 0 inside; far away it is just "far".</summary>
    public static float Depth(Part p, Vector3 at)
    {
        var q = (at - p.Low) / p.Cell; int x = (int)MathF.Floor(q.X), y = (int)MathF.Floor(q.Y), z = (int)MathF.Floor(q.Z); if (x < 0 || y < 0 || z < 0 || x >= p.Nx - 1 || y >= p.Ny - 1 || z >= p.Nz - 1) return 9; float u = q.X - x, v = q.Y - y, w = q.Z - z; int o = (x * p.Ny + y) * p.Nz + z, dx = p.Ny * p.Nz, dy = p.Nz; var g = p.Grid;
        float L(int i) => g[i] + (g[i + 1] - g[i]) * w; float a = L(o), b = L(o + dy), c = L(o + dx), d = L(o + dx + dy); a += (b - a) * v; c += (d - c) * v; return (a + (c - a) * u) * .1f;
    }
    /// <summary>The way out of a part from a point in it.</summary>
    public static Vector3 Out(Part p, Vector3 at) { float h = p.Cell; var g = new Vector3(Depth(p, at + new Vector3(h, 0, 0)) - Depth(p, at - new Vector3(h, 0, 0)), Depth(p, at + new Vector3(0, h, 0)) - Depth(p, at - new Vector3(0, h, 0)), Depth(p, at + new Vector3(0, 0, h)) - Depth(p, at - new Vector3(0, 0, h))); float l = g.Length(); return l < 1e-4f ? Vector3.Zero : g / l; }
}

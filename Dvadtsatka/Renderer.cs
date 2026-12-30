using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Dvadtsatka;

/// <summary>Draws the robot into a transparent picture. Uses the power-saving video card, so games keep the fast one.</summary>
/// <summary>Things for the scenes (book, balloon and so on), written by things.py.</summary>
internal sealed class Things_
{
    internal sealed record Part(int Slot, int Look, float Kind, int Start, int Count); public Part[] Parts = []; public string[] Looks = [];
    public static Things_ Load(string file, out byte[] vertices, out byte[] indices)
    {
        using var r = new BinaryReader(File.OpenRead(file)); if (r.ReadUInt32() != 0x50303254) throw new InvalidDataException("Файл предметов повреждён: " + file); using var doc = System.Text.Json.JsonDocument.Parse(r.ReadBytes(r.ReadInt32())); var h = doc.RootElement;
        var t = new Things_ { Looks = [.. h.GetProperty("looks").EnumerateArray().Select(x => x.GetString()!)], Parts = [.. h.GetProperty("parts").EnumerateArray().Select(x => new Part(x.GetProperty("slot").GetInt32(), x.GetProperty("look").GetInt32(), x.GetProperty("kind").GetSingle(), x.GetProperty("start").GetInt32(), x.GetProperty("count").GetInt32()))] };
        vertices = r.ReadBytes(h.GetProperty("vertices").GetInt32() * 104); indices = r.ReadBytes(h.GetProperty("indices").GetInt32() * 4); return t;
    }
}

internal sealed unsafe class Renderer : Stage
{
    private const int ShadowSize = 1024; internal const float FocusZ = 100, Span = 420, Aspect = .95f;          // middle of the picture and its height, cm
    private readonly RobotModel model; private readonly RobotRig rig;
    private readonly ID3D11Buffer vb, ib, dieVb, cbBones; private readonly ID3D11Buffer? thingVb, thingIb; private readonly Things_? things; private readonly ID3D11ShaderResourceView[][] looks = []; private readonly int dieCount; private readonly ID3D11InputLayout layout, dieLayout;
    private readonly ID3D11VertexShader vs, vsShadow, vsDie, vsJet; private readonly ID3D11PixelShader ps, psDie, psJet; private readonly ID3D11ShaderResourceView[] shell, mech;
    public bool HasThings => things is not null;
    /// <summary>Where the middle of the head is in the picture, 0..1; the brain aims the look from here.</summary>
    public static readonly Vector2 HeadAt = new(.5f, .5f - (98 - FocusZ) / Span);
    /// <summary>Height of the window for a robot of the chosen size: there is air around for the light.</summary>
    public const double Air = Span / 262;
    public static float DieAt => .5f - (196 - FocusZ) / Span;

    public Renderer(RobotModel m, RobotRig r) : base(ShadowSize, "Robot.hlsl")
    {
        model = m; rig = r;
        byte[] vsCode = Make("VS", "vs_5_0"), dieCode = Make("VSDie", "vs_5_0"); vs = Keep(dev.CreateVertexShader(vsCode)); vsDie = Keep(dev.CreateVertexShader(dieCode));
        vsShadow = V("VSShadow"); vsJet = V("VSJet"); ps = P("PS"); psDie = P("PSDie"); psJet = P("PSJet");
        layout = Keep(dev.CreateInputLayout([new("POSITION", 0, Format.R32G32B32_Float, 0, 0), new("NORMAL", 0, Format.R32G32B32_Float, 12, 0), new("TANGENT", 0, Format.R32G32B32A32_Float, 24, 0), new("TEXCOORD", 0, Format.R32G32_Float, 40, 0), new("BLENDINDICES", 0, Format.R8G8B8A8_UInt, 48, 0), new("BLENDWEIGHT", 0, Format.R32G32B32A32_Float, 52, 0), new("TEXCOORD", 1, Format.R32G32B32_Float, 68, 0), new("TEXCOORD", 2, Format.R32G32B32_Float, 80, 0), new("TEXCOORD", 3, Format.R32G32B32_Float, 92, 0)], vsCode));
        dieLayout = Keep(dev.CreateInputLayout([new("POSITION", 0, Format.R32G32B32_Float, 0, 0), new("NORMAL", 0, Format.R32G32B32_Float, 12, 0), new("TEXCOORD", 0, Format.R32G32B32_Float, 24, 0)], dieCode));
        vb = Buffer(m.Vertices, BindFlags.VertexBuffer); ib = Buffer(m.Indices, BindFlags.IndexBuffer); var die = Icosahedron(); dieCount = die.Length / 9; dieVb = Buffer(MemoryMarshal.AsBytes<float>(die).ToArray(), BindFlags.VertexBuffer);
        cbBones = Constant(64 * 32);
        string a = Path.Combine(AppContext.BaseDirectory, "Assets"); shell = [Texture(a, "Shell_BC", true), Texture(a, "Shell_N", false), Texture(a, "Shell_ORM", false)]; mech = [Texture(a, "Mech_BC", true), Texture(a, "Mech_N", false), Texture(a, "Mech_ORM", false)];
        string pf = Path.Combine(a, "things.bin");
        if (File.Exists(pf)) { things = Things_.Load(pf, out byte[] tv, out byte[] ti); thingVb = Buffer(tv, BindFlags.VertexBuffer); thingIb = Buffer(ti, BindFlags.IndexBuffer); looks = [.. things.Looks.Select(n => new[] { Texture(a, n + "_BC", true), Texture(a, n + "_N", false), Texture(a, n + "_ORM", false) })]; }
        m.Vertices = m.Indices = []; // they live on the video card now
    }

    private static float[] Icosahedron()
    {
        float t = (1 + MathF.Sqrt(5)) / 2; Vector3[] v = [new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)];
        int[] f = [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1]; var o = new List<float>();
        for (int i = 0; i < 60; i += 3) { var n = Vector3.Normalize(v[f[i]] + v[f[i + 1]] + v[f[i + 2]]); for (int k = 0; k < 3; k++) { var p = Vector3.Normalize(v[f[i + k]]); o.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, k == 0 ? 1 : 0, k == 1 ? 1 : 0, k == 2 ? 1 : 0]); } }
        return [.. o];
    }

    /// <summary>Draws the pose and copies the picture to memory at once. Used by the self-test.</summary>
    public bool Draw(RobotPose p, Vector3 dieColor, nint to, int stride) { Render(p, dieColor); return Read(to, stride, true) == 1; }

    /// <summary>From centimetres around the middle of the picture to its pixels.</summary>
    private Vector4 Edge(Vector4 c) => c.W <= 0 ? default : new(c.X, c.Y, c.Z * h / Span - (c.X * w + c.Y * h) / 2 - c.X * PixelOffset.X - c.Y * PixelOffset.Y, 1);

    /// <summary>Gives the pose to the card and returns without waiting for the picture.</summary>
    public void Render(RobotPose p, Vector3 dieColor)
    {
        rig.Evaluate(p); float aspect = (float)w / h, fov = 20 * MathF.PI / 180, dist = Span / 2 / MathF.Tan(fov / 2); var eye = new Vector3(0, -dist, FocusZ + 16); var at = new Vector3(0, 0, FocusZ);
        var view = Matrix4x4.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix4x4.CreatePerspectiveFieldOfView(fov, aspect, dist - 200, dist + 200);
        var key = Vector3.Normalize(new Vector3(-.55f, -.62f, .72f)); var light = Matrix4x4.CreateLookAt(at + key * 200, at, Vector3.UnitZ) * Matrix4x4.CreateOrthographic(230, 230, 20, 380);
        var die = Matrix4x4.CreateScale(17 * p.Die) * Matrix4x4.CreateFromYawPitchRoll(p.DieSpin * .7f, p.DieSpin, p.DieSpin * .4f) * Matrix4x4.CreateTranslation(p.DieAt);
        MayHide = p.Cuts[0].W > 0 || p.Cuts[1].W > 0;
        var f = new Frame { Scene = p.Light, ViewProj = view, LightProj = light, Eye = new(eye, 1), Morph = new(p.Blink, p.Open, p.Happy, 0), Fx = new(p.Time, p.Glow, p.Thrust, p.Die), Die0 = new(dieColor, 1), DieWorld = die, Size = new(1f / W, 1f / H, 2f / w, 2f / h), Tint = p.Tint, CutA = Edge(p.Cuts[0]), CutB = Edge(p.Cuts[1]) };
        // HLSL reads matrices column by column, System.Numerics stores rows: transpose once here
        f.ViewProj = Project(f.ViewProj); f.LightProj = Matrix4x4.Transpose(f.LightProj); f.DieWorld = Matrix4x4.Transpose(f.DieWorld); ctx.UpdateSubresource(f, cbFrame);
        Span<Matrix4x4> bones = stackalloc Matrix4x4[32]; bones.Fill(Matrix4x4.Identity); for (int i = 0; i < rig.Palette.Length; i++) bones[i] = Matrix4x4.Transpose(rig.Palette[i]);
        bones[31] = Matrix4x4.Transpose(Matrix4x4.CreateTranslation(0, 0, 13) * rig.Palette[Array.IndexOf(model.Names, "thruster")]);
        for (int i = 0; i < p.Props.Length; i++) if (p.Props[i] is { } at2) bones[22 + i] = Matrix4x4.Transpose(at2);
        ctx.UpdateSubresource<Matrix4x4>(bones, cbBones);

        ID3D11Buffer[] cbs = [cbFrame, cbBones, cbPart, cbSprites]; ctx.VSSetConstantBuffers(0, cbs); ctx.PSSetConstantBuffers(0, cbs); ID3D11SamplerState[] sm = [wrap, compare, clamp]; ctx.PSSetSamplers(0, sm);
        ctx.PSUnsetShaderResource(3); ctx.PSUnsetShaderResource(4); ctx.PSUnsetShaderResource(5);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetInputLayout(layout); ctx.IASetVertexBuffer(0, vb, (uint)model.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.OMSetBlendState(solid);
        // shadow of the key light
        ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!, shadowDsv); ctx.ClearDepthStencilView(shadowDsv, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, ShadowPixels, ShadowPixels); ctx.RSSetState(shadowRaster); ctx.OMSetDepthStencilState(depthOn); ctx.VSSetShader(vsShadow); ctx.PSSetShader(null); ctx.DrawIndexed((uint)model.IndexCount, 0, 0); Things(p, false);
        ctx.IASetVertexBuffer(0, vb, (uint)model.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0);
        // robot
        ctx.OMSetRenderTargets(msaaRtv!, dsv); ctx.ClearRenderTargetView(msaaRtv!, new Color4(0, 0, 0, 0)); ctx.ClearDepthStencilView(dsv!, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, W, H); ctx.RSSetState(two); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.PSSetShaderResource(3, shadowSrv);
        foreach (var part in model.Parts)
        {
            float k = part.Material switch { "MI_Shell" => 0, "MI_Mech" => 1, "MI_ScreenGlass" => 2, "MI_Eye" => 3, "MI_Glow" => 4, _ => 5 };
            ctx.UpdateSubresource(new Vector4(k, 31, 0, 0), cbPart); if (k <= 1) ctx.PSSetShaderResources(0, k == 0 ? shell : mech); ctx.DrawIndexed((uint)part.Count, (uint)part.Start, 0);
        }
        Things(p, true);
        // jet and die, over the picture
        ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthRead); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); ctx.VSSetShader(vsJet); ctx.PSSetShader(psJet); ctx.Draw(4, 0);
        if (p.Die > .01f) { ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetInputLayout(dieLayout); ctx.IASetVertexBuffer(0, dieVb, 36); ctx.VSSetShader(vsDie); ctx.PSSetShader(psDie); ctx.Draw((uint)dieCount, 0); }
        Signs(p.Sprites); Finish();
    }

    // the things Tripo made: they use the robot's own shader, each hangs on its own matrix
    private void Things(RobotPose p, bool colour)
    {
        if (things is null) return; bool bound = false; int had = -1;
        foreach (var t in things.Parts)
        {
            if (p.Props[t.Slot] is null) continue; if (!bound) { bound = true; ctx.IASetVertexBuffer(0, thingVb!, (uint)model.Stride); ctx.IASetIndexBuffer(thingIb!, Format.R32_UInt, 0); }
            if (colour) { ctx.UpdateSubresource(new Vector4(t.Kind, 31, 0, .42f), cbPart); if (had != t.Look) { had = t.Look; ctx.PSSetShaderResources(0, looks[t.Look]); } }
            ctx.DrawIndexed((uint)t.Count, (uint)t.Start, 0);
        }
    }
}

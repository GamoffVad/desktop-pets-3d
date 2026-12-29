using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace Dvadtsatka;

/// <summary>Light in the air: a beam, the compass, the globe of stars, rings on the floor, a photograph, a pin, a glare.</summary>
internal struct Ray { public const int Beam = 0, Compass = 1, Globe = 2, Radar = 3, Photo = 4, Pin = 5, Glare = 6, Sheet = 7; public int Kind; public Matrix4x4 M; public float Power, A, B; public Vector3 Colour; }

/// <summary>Everything the picture of Navigator needs. Filled at the end of a step, so drawing never sees a half-made pose.</summary>
internal sealed class NavPose
{
    public SceneLight Light;
    public readonly Matrix4x4[] Skin = new Matrix4x4[40]; public readonly Vector4[] Spots = new Vector4[4], EyeA = new Vector4[2], EyeB = new Vector4[2]; public Vector4 EyeC, EyeD, Lamp; public string Text = ""; public float TextWeight; public Matrix4x4? Ball; public float Time; public readonly List<Sprite> Sprites = []; public readonly List<Ray> Rays = [];
}

/// <summary>Draws Navigator, his glass, his light and his shadow on the ground.</summary>
internal sealed unsafe class NavRenderer : Stage
{
    private const int ShadowSize = 2048, TextW = 704, TextH = 156; internal const float FocusZ = 84, Span = 206, Aspect = 200 / 206f; // middle of the picture and its height, cm
    /// <summary>Height of the window for a robot of the chosen size: there is air around for jumps and signs.</summary>
    public const double Air = 1.2;
    [StructLayout(LayoutKind.Sequential)] private struct Vertex { public Vector3 P, N; public Vector4 T; public Vector2 U; public uint I; public Vector4 W; }
    [StructLayout(LayoutKind.Sequential)] private struct FaceData { public fixed float Spots[16], EyeA[8], EyeB[8]; public Vector4 EyeC, EyeD, Lamp, Text; }
    private readonly ID3D11Buffer vb, ib, ballV, ballI, cbNav, cbFace, cbLight; private readonly int count, solidCount, ballCount; private readonly ID3D11InputLayout layout; private readonly ID3D11VertexShader vs, vsShadow, vsGround, vsLight; private readonly ID3D11PixelShader ps, psGlass, psGround, psLight; private readonly ID3D11ShaderResourceView[] look; private readonly ID3D11ShaderResourceView glow, words; private readonly ID3D11Texture2D wordsTex; private string written = "";

    public NavRenderer(NavModel m) : base(ShadowSize, "Robot.hlsl", "Navigator.hlsl")
    {
        byte[] code = Make("VSNav", "vs_5_0"); vs = Keep(dev.CreateVertexShader(code)); vsShadow = V("VSNavShadow"); vsGround = V("VSGround"); vsLight = V("VSLight"); ps = P("PSNav"); psGlass = P("PSGlass"); psGround = P("PSGround"); psLight = P("PSLight"); cbNav = Constant(64 * 40); cbFace = Constant(sizeof(FaceData)); cbLight = Constant(12 * 96);
        layout = Keep(dev.CreateInputLayout([new("POSITION", 0, Format.R32G32B32_Float, 0, 0), new("NORMAL", 0, Format.R32G32B32_Float, 12, 0), new("TANGENT", 0, Format.R32G32B32A32_Float, 24, 0), new("TEXCOORD", 0, Format.R32G32_Float, 40, 0), new("BLENDINDICES", 0, Format.R8G8B8A8_UInt, 48, 0), new("BLENDWEIGHT", 0, Format.R32G32B32A32_Float, 52, 0)], code));
        vb = Buffer(m.Vertices, BindFlags.VertexBuffer); ib = Buffer(m.Indices, BindFlags.IndexBuffer); count = m.IndexCount; solidCount = m.Solid; string a = Path.Combine(AppContext.BaseDirectory, "Assets", "navigator"); look = [Texture(a, "Navigator_BC", true), Texture(a, "Navigator_N", false), Texture(a, "Navigator_ORM", false)]; glow = Texture(a, "Navigator_Glow", true);
        wordsTex = Keep(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, TextW, TextH, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips))); words = Keep(dev.CreateShaderResourceView(wordsTex)); Write(" ");
        const int R = 24, S = 40; var v = new List<Vertex>(); var ix = new List<int>(); for (int y = 0; y <= R; y++) for (int x = 0; x <= S; x++) { float p = MathF.PI * y / R, q = 2 * MathF.PI * x / S; var n = new Vector3(MathF.Sin(p) * MathF.Cos(q), MathF.Sin(p) * MathF.Sin(q), MathF.Cos(p)); v.Add(new() { P = n, N = n, T = new(n, 1), W = new(1, 0, 0, 0) }); if (y < R && x < S) { int i = y * (S + 1) + x; ix.AddRange([i, i + 1, i + S + 1, i + 1, i + S + 2, i + S + 1]); } }
        ballCount = ix.Count; ballV = Buffer(MemoryMarshal.AsBytes<Vertex>(v.ToArray()).ToArray(), BindFlags.VertexBuffer); ballI = Buffer(MemoryMarshal.AsBytes<int>(ix.ToArray()).ToArray(), BindFlags.IndexBuffer);
    }
    /// <summary>Puts new words on the glass of the face.</summary>
    private void Write(string s)
    {
        if (s == written) return; written = s; var v = new DrawingVisual(); using (var d = v.RenderOpen())
        {
            var f = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, new Typeface(new FontFamily("Bahnschrift, Consolas, Segoe UI Symbol"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.SemiBold, System.Windows.FontStretches.Normal), 104, Brushes.White, 1); double k = Math.Min(1, (TextW - 24) / Math.Max(f.WidthIncludingTrailingWhitespace, 1));
            d.PushTransform(new TranslateTransform(TextW / 2.0, TextH / 2.0)); d.PushTransform(new ScaleTransform(k, k)); d.DrawText(f, new(-f.WidthIncludingTrailingWhitespace / 2, -f.Height / 2)); d.Pop(); d.Pop(); d.DrawRectangle(Brushes.White, null, new(TextW * .12, 5, TextW * .76, 4)); d.DrawRectangle(Brushes.White, null, new(TextW * .12, TextH - 9, TextW * .76, 4));
        }
        var b = new RenderTargetBitmap(TextW, TextH, 96, 96, PixelFormats.Pbgra32); b.Render(v); var px = new byte[TextW * TextH * 4]; b.CopyPixels(px, TextW * 4, 0); fixed (byte* p = px) ctx.UpdateSubresource(wordsTex, 0, null, (nint)p, TextW * 4, 0); ctx.GenerateMips(words);
    }
    /// <summary>Draws and copies at once; for the self-test.</summary>
    public bool Draw(NavPose p, nint to, int stride) { Render(p); return Read(to, stride, true) == 1; }

    public void Render(NavPose p)
    {
        if (p.TextWeight > 0) Write(p.Text); float fov = 20 * MathF.PI / 180, dist = Span / 2 / MathF.Tan(fov / 2); var eye = new Vector3(0, -dist, FocusZ + 16); var at = new Vector3(0, 0, FocusZ);
        var view = Matrix4x4.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix4x4.CreatePerspectiveFieldOfView(fov, (float)w / h, dist - 220, dist + 220); var key = Vector3.Normalize(new Vector3(-.55f, -.62f, .72f)); var mid = new Vector3(0, 0, 80); var light = Matrix4x4.CreateLookAt(mid + key * 260, mid, Vector3.UnitZ) * Matrix4x4.CreateOrthographic(236, 236, 20, 500);
        var f = new Frame { Scene = p.Light, ViewProj = Matrix4x4.Transpose(view), LightProj = Matrix4x4.Transpose(light), Eye = new(eye, 1), Fx = new(p.Time % 1000, 1, 0, 0), DieWorld = Matrix4x4.Identity, Size = new(1f / W, 1f / H, 2f / w, 2f / h) }; ctx.UpdateSubresource(f, cbFrame);
        var d = new FaceData { EyeC = p.EyeC, EyeD = p.EyeD, Lamp = p.Lamp, Text = new(p.TextWeight, 0, 0, 0) }; new Span<Vector4>(d.Spots, 4).Clear(); p.Spots.CopyTo(new Span<Vector4>(d.Spots, 4)); p.EyeA.CopyTo(new Span<Vector4>(d.EyeA, 2)); p.EyeB.CopyTo(new Span<Vector4>(d.EyeB, 2)); ctx.UpdateSubresource(d, cbFace);
        ID3D11Buffer[] cbs = [cbFrame, cbFrame, cbPart, cbSprites, cbNav, cbFace, cbLight]; ctx.VSSetConstantBuffers(0, cbs); ctx.PSSetConstantBuffers(0, cbs); ID3D11SamplerState[] sm = [wrap, compare, clamp]; ctx.PSSetSamplers(0, sm); ctx.PSUnsetShaderResource(3); ctx.PSUnsetShaderResource(4); ctx.PSUnsetShaderResource(5); ctx.PSSetShaderResource(7, glow); ctx.PSSetShaderResource(8, words);
        // shadow of the key light
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetInputLayout(layout); ctx.OMSetBlendState(solid); ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!, shadowDsv); ctx.ClearDepthStencilView(shadowDsv, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, ShadowSize, ShadowSize); ctx.RSSetState(shadowRaster); ctx.OMSetDepthStencilState(depthOn); ctx.VSSetShader(vsShadow); ctx.PSSetShader(null); Body(p, false);
        // ground, then the robot
        ctx.OMSetRenderTargets(msaaRtv!, dsv); ctx.ClearRenderTargetView(msaaRtv!, new Color4(0, 0, 0, 0)); ctx.ClearDepthStencilView(dsv!, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, W, H); ctx.RSSetState(two);
        ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthOff); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); ctx.VSSetShader(vsGround); ctx.PSSetShader(psGround); ctx.DrawInstanced(4, 4, 0, 0); Rays(p, true);
        ctx.OMSetBlendState(solid); ctx.OMSetDepthStencilState(depthOn); ctx.IASetInputLayout(layout); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.PSSetShaderResource(3, shadowSrv); ctx.PSSetShaderResources(0, look); Body(p, true);
        ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthRead); ctx.PSSetShader(psGlass); Bones(p); ctx.UpdateSubresource(new Vector4(0, 0, 0, 0), cbPart); ctx.IASetVertexBuffer(0, vb, NavModel.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.DrawIndexed((uint)(count - solidCount), (uint)solidCount, 0);
        ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); Rays(p, false); Signs(p.Sprites); Finish();
    }
    private void Bones(NavPose p) { Span<Matrix4x4> b = stackalloc Matrix4x4[40]; for (int k = 0; k < 40; k++) b[k] = Matrix4x4.Transpose(p.Skin[k]); ctx.UpdateSubresource<Matrix4x4>(b, cbNav); }
    private void Body(NavPose p, bool colour)
    {
        Bones(p); ctx.UpdateSubresource(new Vector4(0, 0, 0, 0), cbPart); ctx.IASetVertexBuffer(0, vb, NavModel.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.DrawIndexed((uint)solidCount, 0, 0);
        if (p.Ball is { } m) { Span<Matrix4x4> b = stackalloc Matrix4x4[40]; b.Fill(Matrix4x4.Identity); b[0] = Matrix4x4.Transpose(m); ctx.UpdateSubresource<Matrix4x4>(b, cbNav); ctx.UpdateSubresource(new Vector4(2, 0, 0, 0), cbPart); ctx.IASetVertexBuffer(0, ballV, NavModel.Stride); ctx.IASetIndexBuffer(ballI, Format.R32_UInt, 0); ctx.DrawIndexed((uint)ballCount, 0, 0); }
    }
    private void Rays(NavPose p, bool floor) => Lights(p.Rays, floor, cbLight, vsLight, psLight);
}
internal sealed class NavDrawer(NavBrain b) : Drawer
{
    private readonly NavRenderer r = new(NavBrain.Model); public override void Resize(int w, int h) => r.Resize(w, h); public override void Render() => r.Render(b.Pose); public override int Read(nint to, int stride, bool wait) => r.Read(to, stride, wait); public override void Dispose() => r.Dispose();
}

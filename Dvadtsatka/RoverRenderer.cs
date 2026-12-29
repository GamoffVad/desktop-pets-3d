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

/// <summary>Everything the picture of the rover needs. Filled at the end of a step, so drawing never sees a half-made pose.</summary>
internal sealed class RoverPose
{
    public SceneLight Light;
    public readonly Matrix4x4[] Skin = new Matrix4x4[28]; public readonly Vector4[] Spots = new Vector4[9], BarA = new Vector4[2], BarC = new Vector4[2]; public Vector4 MouthA, MouthB, MouthC, StripC, StripM, Back, BayAt; public string Text = ""; public float TextWeight, Time, Burning = -1; /* lamp of the traffic light: 0 red, 1 yellow, 2 green */ public readonly List<Sprite> Sprites = []; public readonly List<Ray> Rays = []; public readonly List<(string Name, Matrix4x4 At)> Things = [];
}

/// <summary>Draws the rover, the things it plays with, its light and its shadow on the ground.</summary>
internal sealed unsafe class RoverRenderer : Stage
{
    private const int ShadowSize = 2048, TextW = 704, TextH = 164; internal const float FocusZ = 80, Span = 200, Aspect = 1.18f, Tilt = 58; /// <summary>Height of the window for a rover of the chosen size: there is air around for the lid, the flag and flying parcels.</summary>
    public const double Air = 1.2;
    [StructLayout(LayoutKind.Sequential)] private struct FaceData { public fixed float Spots[36], BarA[8], BarC[8]; public Vector4 MouthA, MouthB, MouthC, StripC, StripM, Back, BayAt, Words; }
    private readonly RoverModel model; private readonly ID3D11Buffer vb, ib, cbNav, cbLight, cbRover; private readonly ID3D11InputLayout layout; private readonly ID3D11VertexShader vs, vsShadow, vsGround, vsLight; private readonly ID3D11PixelShader ps, psGround, psLight; private readonly ID3D11ShaderResourceView[] look, kit; private readonly ID3D11ShaderResourceView words; private readonly ID3D11Texture2D wordsTex; private string written = "";

    public RoverRenderer(RoverModel m) : base(ShadowSize, "Robot.hlsl", "Navigator.hlsl", "Rover.hlsl")
    {
        model = m; byte[] code = Make("VSRover", "vs_5_0"); vs = Keep(dev.CreateVertexShader(code)); vsShadow = V("VSRoverShadow"); vsGround = V("VSRoverGround"); vsLight = V("VSLight"); ps = P("PSRover"); psGround = P("PSGround"); psLight = P("PSLight"); cbNav = Constant(64 * 40); cbLight = Constant(12 * 96); cbRover = Constant(sizeof(FaceData));
        layout = Keep(dev.CreateInputLayout([new("POSITION", 0, Format.R32G32B32_Float, 0, 0), new("NORMAL", 0, Format.R32G32B32_Float, 12, 0), new("TANGENT", 0, Format.R32G32B32A32_Float, 24, 0), new("TEXCOORD", 0, Format.R32G32_Float, 40, 0), new("BLENDINDICES", 0, Format.R8G8B8A8_UInt, 48, 0), new("BLENDWEIGHT", 0, Format.R32G32B32A32_Float, 52, 0)], code));
        vb = Buffer(m.Vertices, BindFlags.VertexBuffer); ib = Buffer(m.Indices, BindFlags.IndexBuffer); string a = Path.Combine(AppContext.BaseDirectory, "Assets", "rover"); look = [Texture(a, "Rover_BC", true), Texture(a, "Rover_N", false), Texture(a, "Rover_ORM", false)]; kit = [Texture(a, "Things_BC", true), Texture(a, "Things_N", false), Texture(a, "Things_ORM", false)];
        wordsTex = Keep(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, TextW, TextH, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips))); words = Keep(dev.CreateShaderResourceView(wordsTex)); Write(" ");
    }
    /// <summary>Puts new words on the glass of the face.</summary>
    private void Write(string s)
    {
        if (s == written) return; written = s; var v = new DrawingVisual(); using (var d = v.RenderOpen()) { var f = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, new Typeface(new FontFamily("Bahnschrift, Consolas, Segoe UI Symbol"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.SemiBold, System.Windows.FontStretches.Normal), 142, Brushes.White, 1); double k = Math.Min(1, (TextW - 16) / Math.Max(f.WidthIncludingTrailingWhitespace, 1)); d.PushTransform(new TranslateTransform(TextW / 2.0, TextH / 2.0)); d.PushTransform(new ScaleTransform(k, Math.Min(1, k * 1.25))); d.DrawText(f, new(-f.WidthIncludingTrailingWhitespace / 2, -f.Height / 2)); d.Pop(); d.Pop(); }
        var b = new RenderTargetBitmap(TextW, TextH, 96, 96, PixelFormats.Pbgra32); b.Render(v); var px = new byte[TextW * TextH * 4]; b.CopyPixels(px, TextW * 4, 0); fixed (byte* p = px) ctx.UpdateSubresource(wordsTex, 0, null, (nint)p, TextW * 4, 0); ctx.GenerateMips(words);
    }
    /// <summary>Draws and copies at once; for the self-test.</summary>
    public bool Draw(RoverPose p, nint to, int stride) { Render(p); return Read(to, stride, true) == 1; }

    public void Render(RoverPose p)
    {
        if (p.TextWeight > 0) Write(p.Text); float fov = 20 * MathF.PI / 180, dist = Span / 2 / MathF.Tan(fov / 2); var eye = new Vector3(0, -dist, FocusZ + Tilt); var at = new Vector3(0, 0, FocusZ);
        var view = Matrix4x4.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix4x4.CreatePerspectiveFieldOfView(fov, (float)w / h, dist - 230, dist + 230); var key = Vector3.Normalize(new Vector3(-.55f, -.62f, .72f)); var mid = new Vector3(0, 0, 74); var light = Matrix4x4.CreateLookAt(mid + key * 270, mid, Vector3.UnitZ) * Matrix4x4.CreateOrthographic(262, 250, 20, 520);
        var f = new Frame { Scene = p.Light, ViewProj = Matrix4x4.Transpose(view), LightProj = Matrix4x4.Transpose(light), Eye = new(eye, 1), Fx = new(p.Time % 1000, 1, 0, 0), DieWorld = Matrix4x4.Identity, Size = new(1f / W, 1f / H, 2f / w, 2f / h) }; ctx.UpdateSubresource(f, cbFrame);
        var d = new FaceData { MouthA = p.MouthA, MouthB = p.MouthB, MouthC = p.MouthC, StripC = p.StripC, StripM = p.StripM, Back = p.Back, BayAt = p.BayAt, Words = new(p.TextWeight, p.Burning, 0, 0) }; p.Spots.CopyTo(new Span<Vector4>(d.Spots, 9)); p.BarA.CopyTo(new Span<Vector4>(d.BarA, 2)); p.BarC.CopyTo(new Span<Vector4>(d.BarC, 2)); ctx.UpdateSubresource(d, cbRover);
        ID3D11Buffer[] cbs = [cbFrame, cbFrame, cbPart, cbSprites, cbNav, cbNav, cbLight, cbRover]; ctx.VSSetConstantBuffers(0, cbs); ctx.PSSetConstantBuffers(0, cbs); ID3D11SamplerState[] sm = [wrap, compare, clamp]; ctx.PSSetSamplers(0, sm); ctx.PSUnsetShaderResource(3); ctx.PSUnsetShaderResource(4); ctx.PSUnsetShaderResource(5); ctx.PSSetShaderResource(8, words);
        // shadow of the key light
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetInputLayout(layout); ctx.IASetVertexBuffer(0, vb, RoverModel.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.OMSetBlendState(solid); ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!, shadowDsv); ctx.ClearDepthStencilView(shadowDsv, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, ShadowSize, ShadowSize); ctx.RSSetState(shadowRaster); ctx.OMSetDepthStencilState(depthOn); ctx.VSSetShader(vsShadow); ctx.PSSetShader(null); Body(p);
        // ground, then the rover
        ctx.OMSetRenderTargets(msaaRtv!, dsv); ctx.ClearRenderTargetView(msaaRtv!, new Color4(0, 0, 0, 0)); ctx.ClearDepthStencilView(dsv!, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, W, H); ctx.RSSetState(two);
        ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthOff); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); ctx.VSSetShader(vsGround); ctx.PSSetShader(psGround); ctx.DrawInstanced(4, 9, 0, 0); Lights(p.Rays, true, cbLight, vsLight, psLight);
        ctx.OMSetBlendState(solid); ctx.OMSetDepthStencilState(depthOn); ctx.IASetInputLayout(layout); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.PSSetShaderResource(3, shadowSrv); ctx.PSSetShaderResources(0, look); ctx.PSSetShaderResources(9, kit); Body(p);
        ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthRead); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); Lights(p.Rays, false, cbLight, vsLight, psLight); Signs(p.Sprites); Finish();
    }
    private void Body(RoverPose p)
    {
        Span<Matrix4x4> b = stackalloc Matrix4x4[40]; b.Fill(Matrix4x4.Identity); for (int k = 0; k < p.Skin.Length; k++) b[k] = Matrix4x4.Transpose(p.Skin[k]); ctx.UpdateSubresource<Matrix4x4>(b, cbNav); ctx.UpdateSubresource(new Vector4(0, 0, 0, 0), cbPart); ctx.DrawIndexed((uint)model.Body, 0, 0);
        if (p.Things.Count == 0) return; ctx.UpdateSubresource(new Vector4(1, 0, 0, 0), cbPart); foreach (var (n, m) in p.Things) { b[0] = Matrix4x4.Transpose(m); ctx.UpdateSubresource<Matrix4x4>(b, cbNav); var (s, c) = model.Things[n]; ctx.DrawIndexed((uint)c, (uint)s, 0); }
    }
}
internal sealed class RoverDrawer(RoverBrain b) : Drawer
{
    private readonly RoverRenderer r = new(RoverBrain.Model); public override void Resize(int w, int h) => r.Resize(w, h); public override void Render() => r.Render(b.Pose); public override int Read(nint to, int stride, bool wait) => r.Read(to, stride, wait); public override void Dispose() => r.Dispose();
}

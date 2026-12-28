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

/// <summary>Everything the picture of a guest needs at one moment.</summary>
internal sealed class GuestPose { public Matrix4x4[] Skin = []; public Vector4 Shade; public string Text = ""; public float TextWeight; public Vector3 TextAt; public float Time; public readonly List<Sprite> Sprites = []; public readonly List<Ray> Rays = []; }

/// <summary>Draws any pet that came from a file: its own surfaces in the common light, with the common signs.</summary>
internal sealed unsafe class GuestRenderer : Stage
{
    private const int ShadowSize = 2048, MostBones = 200, TalkW = 768, TalkH = 192, MostPicture = 2048; internal const float FocusZ = 76, Span = 190, Aspect = 1; public const double Air = 1.4; /* the size in the menu is the height of a pet of a hundred units */
    [StructLayout(LayoutKind.Sequential)] private struct ClothData { public Vector4 Colour, Rough, Light, Has, Has2; }
    private readonly GuestModel m; private readonly bool painted; private readonly ID3D11Buffer vb, ib, cbBones, cbCloth, cbFace, cbLight; private readonly ID3D11InputLayout layout; private readonly ID3D11VertexShader vs, vsShadow, vsGround, vsLight; private readonly ID3D11PixelShader ps, psShadow, psGround, psLight, psTalk; private readonly Dictionary<(int, bool), ID3D11ShaderResourceView> pics = []; private readonly ID3D11Texture2D talkTex; private readonly ID3D11ShaderResourceView talk; private string written = ""; private float talkWide = 1; private readonly Look? look;

    public GuestRenderer(Guest g) : base(ShadowSize, "Robot.hlsl", "Navigator.hlsl", "Guest.hlsl")
    {
        m = g.Body; look = g.Pack.Look; painted = look.Painted; byte[] code = Make("VSGuest", "vs_5_0"); vs = Keep(dev.CreateVertexShader(code)); vsShadow = V("VSGuestShadow"); vsGround = V("VSGround"); vsLight = V("VSLight"); ps = P("PSGuest"); psShadow = P("PSGuestShadow"); psGround = P("PSGround"); psLight = P("PSLight"); psTalk = P("PSTalk"); cbBones = Constant(64 * MostBones); cbCloth = Constant(sizeof(ClothData)); cbFace = Constant(16 * 12); cbLight = Constant(12 * 96);
        layout = Keep(dev.CreateInputLayout([new("POSITION", 0, Format.R32G32B32_Float, 0, 0), new("NORMAL", 0, Format.R32G32B32_Float, 12, 0), new("TANGENT", 0, Format.R32G32B32A32_Float, 24, 0), new("TEXCOORD", 0, Format.R32G32_Float, 40, 0), new("BLENDINDICES", 0, Format.R8G8B8A8_UInt, 48, 0), new("BLENDWEIGHT", 0, Format.R32G32B32A32_Float, 52, 0)], code)); vb = Buffer(m.Vertices, BindFlags.VertexBuffer); ib = Buffer(m.Indices, BindFlags.IndexBuffer);
        foreach (var p in m.Pieces) { var c = m.Cloths[p.Cloth]; Picture(c.Base, true); Picture(c.Orm, false); Picture(c.Normal, false); Picture(c.Ao, false); Picture(c.Glow, true); }
        talkTex = Keep(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, TalkW, TalkH, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips))); talk = Keep(dev.CreateShaderResourceView(talkTex));
    }
    private void Picture(int i, bool srgb)
    {
        if (i < 0 || pics.ContainsKey((i, srgb))) return; BitmapSource b; using (var s = new MemoryStream(m.Images[i])) b = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0]; int most = Math.Max(b.PixelWidth, b.PixelHeight); if (most > MostPicture) b = new TransformedBitmap(b, new ScaleTransform((double)MostPicture / most, (double)MostPicture / most)); // a pet is a few hundred pixels tall
        b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); int w = b.PixelWidth, h = b.PixelHeight; var px = new byte[w * h * 4]; b.CopyPixels(px, w * 4, 0); pics[(i, srgb)] = Upload(px, w, h, srgb);
    }
    /// <summary>Puts new words into the cloud, in the dress of the series.</summary>
    private void Write(string s)
    {
        if (s == written) return; written = s; var c = look!.Note; var v = new DrawingVisual(); using (var d = v.RenderOpen())
        {
            var f = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, new Typeface(look.Font ?? new FontFamily("Segoe UI"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.Bold, System.Windows.FontStretches.Normal), 74, Skin.Fill(c[4]), 1); double k = Math.Min(1, (TalkW - 90) / Math.Max(1, f.Width)), w = f.Width * k + 70, h = 118; double x = (TalkW - w) / 2; double r = 40 * Math.Min(1, look.Round);
            var g = new CombinedGeometry(GeometryCombineMode.Union, new RectangleGeometry(new(x, 8, w, h), r, r), Geometry.Parse(FormattableString.Invariant($"M {TalkW / 2 - 24},{h - 4} L {TalkW / 2 + 2},{h + 48} L {TalkW / 2 + 24},{h - 4} Z"))); d.DrawGeometry(Skin.Fill(c[2]), Skin.Line(c[1], 6), g); d.PushTransform(new TranslateTransform(TalkW / 2.0 - f.Width * k / 2, 8 + h / 2 - f.Height * k / 2)); d.PushTransform(new ScaleTransform(k, k)); d.DrawText(f, new(0, 0)); d.Pop(); d.Pop(); talkWide = (float)w;
        }
        var b = new RenderTargetBitmap(TalkW, TalkH, 96, 96, PixelFormats.Pbgra32); b.Render(v); var px = new byte[TalkW * TalkH * 4]; b.CopyPixels(px, TalkW * 4, 0); fixed (byte* p = px) ctx.UpdateSubresource(talkTex, 0, null, (nint)p, TalkW * 4, 0); ctx.GenerateMips(talk);
    }
    public bool Draw(GuestPose p, nint to, int stride) { Render(p); return Read(to, stride, true) == 1; }
    public void Render(GuestPose p)
    {
        if (p.TextWeight > 0) Write(p.Text); float fov = 20 * MathF.PI / 180, dist = Span / 2 / MathF.Tan(fov / 2); var eye = new Vector3(0, -dist, FocusZ + 14); var at = new Vector3(0, 0, FocusZ); var view = Matrix4x4.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix4x4.CreatePerspectiveFieldOfView(fov, (float)w / h, dist - 220, dist + 220); var key = Vector3.Normalize(new Vector3(-.55f, -.62f, .72f)); var mid = new Vector3(0, 0, 70); var light = Matrix4x4.CreateLookAt(mid + key * 260, mid, Vector3.UnitZ) * Matrix4x4.CreateOrthographic(236, 236, 20, 500);
        var f = new Frame { ViewProj = Matrix4x4.Transpose(view), LightProj = Matrix4x4.Transpose(light), Eye = new(eye, 1), Fx = new(p.Time % 1000, 1, 0, 0), DieWorld = Matrix4x4.Identity, Size = new(1f / W, 1f / H, 2f / w, 2f / h) }; ctx.UpdateSubresource(f, cbFrame); Span<Vector4> face = stackalloc Vector4[12]; face.Clear(); face[0] = p.Shade; ctx.UpdateSubresource<Vector4>(face, cbFace);
        Span<Matrix4x4> b = stackalloc Matrix4x4[MostBones]; for (int i = 0; i < Math.Min(MostBones, p.Skin.Length); i++) b[i] = Matrix4x4.Transpose(p.Skin[i]); ctx.UpdateSubresource<Matrix4x4>(b, cbBones); ID3D11Buffer[] cbs = [cbFrame, cbFrame, cbPart, cbSprites, cbFrame, cbFace, cbLight, cbBones, cbCloth]; ctx.VSSetConstantBuffers(0, cbs); ctx.PSSetConstantBuffers(0, cbs); ID3D11SamplerState[] sm = [wrap, compare, clamp]; ctx.PSSetSamplers(0, sm); ctx.PSUnsetShaderResource(3); ctx.PSUnsetShaderResource(4); ctx.PSUnsetShaderResource(5); ctx.PSUnsetShaderResource(7); ctx.PSUnsetShaderResource(8); ctx.PSSetShaderResource(11, talk);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetInputLayout(layout); ctx.IASetVertexBuffer(0, vb, GuestModel.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.OMSetBlendState(solid); ctx.OMSetRenderTargets((ID3D11RenderTargetView?)null!, shadowDsv); ctx.ClearDepthStencilView(shadowDsv, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, ShadowSize, ShadowSize); ctx.RSSetState(shadowRaster); ctx.OMSetDepthStencilState(depthOn); ctx.VSSetShader(vsShadow); ctx.PSSetShader(psShadow); Body(false, true);
        ctx.OMSetRenderTargets(msaaRtv!, dsv); ctx.ClearRenderTargetView(msaaRtv!, new Color4(0, 0, 0, 0)); ctx.ClearDepthStencilView(dsv!, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, W, H); ctx.RSSetState(two); ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthOff); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); ctx.VSSetShader(vsGround); ctx.PSSetShader(psGround); ctx.DrawInstanced(4, 1, 0, 0);
        ctx.IASetInputLayout(layout); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.IASetVertexBuffer(0, vb, GuestModel.Stride); ctx.IASetIndexBuffer(ib, Format.R32_UInt, 0); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.PSSetShaderResource(3, shadowSrv); ctx.OMSetBlendState(solid); ctx.OMSetDepthStencilState(depthOn); Body(false, false); ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(depthRead); Body(true, false);
        ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); Lights(p.Rays, false, cbLight, vsLight, psLight); Signs(p.Sprites); if (p.TextWeight > 0) { ctx.OMSetDepthStencilState(depthOff); float half = 34, lim = 78 - talkWide / TalkW * half; var q = p.TextAt; q.X = Math.Clamp(q.X, -Math.Max(0, lim), Math.Max(0, lim)); var r = new Ray { Kind = Ray.Beam, Power = p.TextWeight, Colour = Vector3.One, M = Matrix4x4.CreateScale(half * p.TextWeight, 1, half * TalkH / TalkW * p.TextWeight) * Matrix4x4.CreateTranslation(q + new Vector3(0, 0, half * TalkH / TalkW * p.TextWeight)) }; Lights([r], false, cbLight, vsLight, psTalk); } Finish();
    }
    private void Body(bool clear, bool shadow)
    {
        foreach (var p in m.Pieces)
        {
            var c = m.Cloths[p.Cloth]; if (c.Blend != clear) continue; var x = new ClothData { Colour = c.Colour, Rough = new(c.Rough, c.Metal, c.Cut, c.Blend ? 1 : 0), Light = new(c.Light, 0), Has = new(c.Base >= 0 ? 1 : 0, c.Orm >= 0 ? 1 : 0, c.Normal >= 0 ? 1 : 0, c.Ao >= 0 ? 1 : 0), Has2 = new(c.Glow >= 0 ? 1 : 0, painted ? 1 : 0, 0, 0) }; ctx.UpdateSubresource(x, cbCloth); void T(uint slot, int i, bool srgb) { if (i >= 0 && pics.TryGetValue((i, srgb), out var v)) ctx.PSSetShaderResource(slot, v); }
            T(0, c.Base, true); if (!shadow) { T(1, c.Normal, false); T(2, c.Orm, false); T(9, c.Ao, false); T(10, c.Glow, true); } ctx.DrawIndexed((uint)p.Count, (uint)p.First, 0);
        }
    }
}
internal sealed class GuestDrawer(GuestBrain b) : Drawer { private readonly GuestRenderer r = new(b.Self); public override void Resize(int w, int h) => r.Resize(w, h); public override void Render() => r.Render(b.Pose); public override int Read(nint to, int stride, bool wait) => r.Read(to, stride, wait); public override void Dispose() => r.Dispose(); }

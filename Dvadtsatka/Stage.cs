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

/// <summary>What every pet needs to become a transparent picture: the video card, targets, signs in the air, light around lamps, the copy to memory.</summary>
internal abstract unsafe class Stage : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] protected struct Frame { public Matrix4x4 ViewProj, LightProj; public Vector4 Eye, Morph, Fx, Die0; public Matrix4x4 DieWorld; public Vector4 Size, Tint, CutA, CutB; public Vector4 FarC, FarAt, NearC, NearAt; public SceneLight Scene { set { FarC = new(value.Sky, value.Dim); FarAt = new(value.SkyFrom, 0); NearC = new(value.Tree, 0); NearAt = new(value.TreeAt, 0); } } }
    protected const int Samples = 4;
    protected readonly ID3D11Device dev; protected readonly ID3D11DeviceContext ctx; private readonly List<IDisposable> own = []; private readonly string code;
    protected readonly ID3D11Buffer cbFrame, cbPart, cbSprites; protected readonly ID3D11ShaderResourceView glyphs; protected readonly ID3D11VertexShader vsFull, vsSprite; protected readonly ID3D11PixelShader psSprite, psBright, psX, psY, psFinal;
    protected readonly ID3D11SamplerState wrap, compare, clamp; protected readonly ID3D11BlendState solid, over; protected readonly ID3D11DepthStencilState depthOn, depthRead, depthOff; protected readonly ID3D11RasterizerState two, shadowRaster; protected readonly ID3D11DepthStencilView shadowDsv; protected readonly ID3D11ShaderResourceView shadowSrv;
    private readonly List<IDisposable> sized = []; protected int w, h, W, H;
    protected ID3D11Texture2D? msaa, resolved, final, staging; protected ID3D11RenderTargetView? msaaRtv, finalRtv; protected ID3D11DepthStencilView? dsv; protected ID3D11ShaderResourceView? resolvedSrv;
    private readonly ID3D11RenderTargetView?[] glowRtv = new ID3D11RenderTargetView?[2]; private readonly ID3D11ShaderResourceView?[] glowSrv = new ID3D11ShaderResourceView?[2];
    public string Adapter { get; }

    protected Stage(int shadowSize, params string[] sources)
    {
        // the main card on purpose: the built-in Intel graphics of this computer now and then leaves coloured blocks in empty places (seen in Unreal too)
        IDXGIAdapter1? pick = null;
        try { using var f = DXGI.CreateDXGIFactory1<IDXGIFactory6>(); f.EnumAdapterByGpuPreference(0, Environment.GetEnvironmentVariable("PET_GPU") == "saving" ? GpuPreference.MinimumPower : GpuPreference.HighPerformance, out pick); } catch (Exception) { /* older Windows: the default card */ }
        FeatureLevel[] levels = [FeatureLevel.Level_11_0];
        var ok = D3D11.D3D11CreateDevice(pick, pick is null ? DriverType.Hardware : DriverType.Unknown, DeviceCreationFlags.BgraSupport, levels, out ID3D11Device? d, out ID3D11DeviceContext? c);
        if (ok.Failure || d is null) D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport, levels, out d, out c).CheckError();
        Adapter = pick?.Description1.Description ?? "по умолчанию"; pick?.Dispose(); dev = d!; ctx = c!;

        code = string.Concat(sources.Select(n => { using var s = typeof(Stage).Assembly.GetManifestResourceStream(n)!; return new StreamReader(s).ReadToEnd() + "\n"; }));
        vsSprite = V("VSSprite"); psSprite = P("PSSprite"); vsFull = V("VSFull"); psBright = P("PSBright"); psX = P("PSBlurX"); psY = P("PSBlurY"); psFinal = P("PSFinal"); cbFrame = Constant(sizeof(Frame)); cbPart = Constant(16); cbSprites = Constant(16 * 144);
        wrap = Keep(dev.CreateSamplerState(new SamplerDescription(Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, -.4f, 8, ComparisonFunction.Never, 0, float.MaxValue)));
        clamp = Keep(dev.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0, 1, ComparisonFunction.Never, 0, float.MaxValue)));
        compare = Keep(dev.CreateSamplerState(new SamplerDescription(Filter.ComparisonMinMagLinearMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0, 1, ComparisonFunction.LessEqual, 0, 0)));
        solid = Keep(dev.CreateBlendState(BlendDescription.Opaque)); over = Keep(dev.CreateBlendState(new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha)));
        depthOn = Keep(dev.CreateDepthStencilState(DepthStencilDescription.Default)); depthRead = Keep(dev.CreateDepthStencilState(DepthStencilDescription.DepthRead)); depthOff = Keep(dev.CreateDepthStencilState(DepthStencilDescription.None));
        two = Keep(dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, Vortice.Direct3D11.FillMode.Solid) { MultisampleEnable = true })); shadowRaster = Keep(dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, Vortice.Direct3D11.FillMode.Solid) { DepthBias = 60, SlopeScaledDepthBias = 2 }));
        glyphs = Letters();
        var st = Keep(dev.CreateTexture2D(new Texture2DDescription(Format.R32_Typeless, (uint)shadowSize, (uint)shadowSize, 1, 1, BindFlags.DepthStencil | BindFlags.ShaderResource)));
        shadowDsv = Keep(dev.CreateDepthStencilView(st, new DepthStencilViewDescription(DepthStencilViewDimension.Texture2D, Format.D32_Float))); shadowSrv = Keep(dev.CreateShaderResourceView(st, new ShaderResourceViewDescription(ShaderResourceViewDimension.Texture2D, Format.R32_Float, 0, 1)));
    }

    protected byte[] Make(string e, string t) => Compiler.Compile(code, e, "Pet.hlsl", t, ShaderFlags.OptimizationLevel3).ToArray();
    protected ID3D11VertexShader V(string e) => Keep(dev.CreateVertexShader(Make(e, "vs_5_0"))); protected ID3D11PixelShader P(string e) => Keep(dev.CreatePixelShader(Make(e, "ps_5_0")));
    protected T Keep<T>(T x) where T : IDisposable { own.Add(x); return x; }
    private T KeepSized<T>(T x) where T : IDisposable { sized.Add(x); return x; }
    protected ID3D11Buffer Buffer(byte[] data, BindFlags bind) { fixed (byte* p = data) return Keep(dev.CreateBuffer(new BufferDescription((uint)data.Length, bind, ResourceUsage.Immutable), new SubresourceData((nint)p))); }
    protected ID3D11Buffer Constant(int size) => Keep(dev.CreateBuffer(new BufferDescription((uint)((size + 15) / 16 * 16), BindFlags.ConstantBuffer)));

    protected ID3D11ShaderResourceView Texture(string dir, string name, bool srgb)
    {
        var dec = BitmapDecoder.Create(new Uri(Path.Combine(dir, name + ".png")), BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        BitmapSource b = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0); int s = b.PixelWidth, t = b.PixelHeight; var px = new byte[s * t * 4]; b.CopyPixels(px, s * 4, 0);
        return Upload(px, s, t, srgb);
    }

    protected ID3D11ShaderResourceView Upload(byte[] px, int s, int t, bool srgb)
    {
        var tex = Keep(dev.CreateTexture2D(new Texture2DDescription(srgb ? Format.B8G8R8A8_UNorm_SRgb : Format.B8G8R8A8_UNorm, (uint)s, (uint)t, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips)));
        fixed (byte* p = px) ctx.UpdateSubresource(tex, 0, null, (nint)p, (uint)(s * 4), 0);
        var v = Keep(dev.CreateShaderResourceView(tex)); ctx.GenerateMips(v); return v;
    }

    public void Resize(int width, int height)
    {
        if (width == w && height == h) return;
        foreach (var x in sized) x.Dispose(); sized.Clear(); w = width; h = height; W = w * 2; H = h * 2;
        msaa = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float, (uint)W, (uint)H, 1, 1, BindFlags.RenderTarget, sampleCount: Samples))); msaaRtv = KeepSized(dev.CreateRenderTargetView(msaa));
        var depth = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.D32_Float, (uint)W, (uint)H, 1, 1, BindFlags.DepthStencil, sampleCount: Samples))); dsv = KeepSized(dev.CreateDepthStencilView(depth));
        resolved = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float, (uint)W, (uint)H, 1, 1, BindFlags.ShaderResource | BindFlags.RenderTarget))); resolvedSrv = KeepSized(dev.CreateShaderResourceView(resolved));
        for (int i = 0; i < 2; i++) { var g = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float, (uint)Math.Max(1, w / 2), (uint)Math.Max(1, h / 2), 1, 1, BindFlags.ShaderResource | BindFlags.RenderTarget))); glowRtv[i] = KeepSized(dev.CreateRenderTargetView(g)); glowSrv[i] = KeepSized(dev.CreateShaderResourceView(g)); }
        final = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget))); finalRtv = KeepSized(dev.CreateRenderTargetView(final));
        staging = KeepSized(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)));
    }

    /// <summary>Signs and sparks over the picture.</summary>
    protected void Signs(List<Sprite> all)
    {
        int ns = Math.Min(48, all.Count); if (ns == 0) return;
        Span<Vector4> d = stackalloc Vector4[144]; d.Clear();
        for (int i = 0; i < ns; i++) { var q = all[all.Count - ns + i]; float a = Math.Clamp(q.Age * 7, 0, 1) * Math.Clamp((q.Life - q.Age) * 3, 0, 1), pop = 1 + .5f * MathF.Exp(-q.Age * 9) * MathF.Sin(q.Age * 26); d[i] = new(q.P, q.Size * pop); d[48 + i] = new(q.Colour, a); d[96 + i] = new(q.Cell, q.Turn, 0, 0); }
        ctx.UpdateSubresource<Vector4>(d, cbSprites); ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); ctx.VSSetShader(vsSprite); ctx.PSSetShader(psSprite); ctx.PSSetShaderResource(6, glyphs); ctx.DrawInstanced(4, (uint)ns, 0, 0);
    }

    /// <summary>Light in the air. Rings lie on the floor under the pet, all other light is in front of or behind it as the depth says.</summary>
    protected void Lights(List<Ray> all, bool floor, ID3D11Buffer cb, ID3D11VertexShader vs, ID3D11PixelShader ps)
    {
        int n = 0; Span<Vector4> d = stackalloc Vector4[12 * 6]; d.Clear(); foreach (var r in all) { if (r.Kind == Ray.Radar != floor || n == 12 || r.Power <= .004f) continue; var m = Matrix4x4.Transpose(r.M); d[n * 4] = new(m.M11, m.M12, m.M13, m.M14); d[n * 4 + 1] = new(m.M21, m.M22, m.M23, m.M24); d[n * 4 + 2] = new(m.M31, m.M32, m.M33, m.M34); d[n * 4 + 3] = new(m.M41, m.M42, m.M43, m.M44); d[48 + n] = new(r.Kind, r.Power, r.A, r.B); d[60 + n] = new(r.Colour, 1); n++; }
        if (n == 0) return; ctx.UpdateSubresource<Vector4>(d, cb); ctx.VSSetShader(vs); ctx.PSSetShader(ps); ctx.DrawInstanced(4, (uint)n, 0, 0);
    }

    /// <summary>From the drawn scene to the picture in memory: light around the lamps, tone curve, transparent border.</summary>
    protected void Finish()
    {
        ctx.ResolveSubresource(resolved!, 0, msaa!, 0, Format.R16G16B16A16_Float);
        // glow, as wide as the picture is large
        ctx.UpdateSubresource(new Vector4(0, 31, Math.Max(.75f, h / 380f), 0), cbPart);
        ctx.IASetInputLayout(null); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.OMSetBlendState(solid); ctx.OMSetDepthStencilState(depthOff); ctx.VSSetShader(vsFull);
        Pass(glowRtv[0]!, Math.Max(1, w / 2), Math.Max(1, h / 2), psBright, resolvedSrv!); Pass(glowRtv[1]!, Math.Max(1, w / 2), Math.Max(1, h / 2), psX, glowSrv[0]!); Pass(glowRtv[0]!, Math.Max(1, w / 2), Math.Max(1, h / 2), psY, glowSrv[1]!);
        ctx.PSUnsetShaderResource(4); ctx.OMSetRenderTargets(finalRtv!); ctx.PSSetShaderResource(5, glowSrv[0]!); Pass(finalRtv!, w, h, psFinal, resolvedSrv!);
        ctx.CopyResource(staging!, final!); ctx.Flush();
    }

    /// <summary>Copies the finished picture (BGRA, premultiplied) to memory. 1: done, 0: the card is still busy, -1: the picture is damaged, do not show it.</summary>
    public int Read(nint to, int stride, bool wait)
    {
        if (ctx.Map(staging!, 0, MapMode.Read, wait ? Vortice.Direct3D11.MapFlags.None : Vortice.Direct3D11.MapFlags.DoNotWait, out var map) is { Failure: true } e) { if (e.Code == unchecked((int)0x887A000A)) return 0; e.CheckError(); }
        for (int y = 0; y < h; y++) System.Buffer.MemoryCopy((byte*)map.DataPointer + y * map.RowPitch, (byte*)to + y * stride, w * 4, w * 4);
        ctx.Unmap(staging!, 0);
        // the shader fades to nothing at the border, so the outermost pixels are always empty in a healthy picture
        uint* line = (uint*)to; int step = stride / 4; for (int x = 0; x < w; x++) if (line[x] != 0 || line[(h - 1) * step + x] != 0) return -1; for (int y = 0; y < h; y++) if (line[y * step] != 0 || line[y * step + w - 1] != 0) return -1; return 1;
    }

    // letters and signs: white shape in red, soft shadow in green
    private ID3D11ShaderResourceView Letters()
    {
        const int C = 64, N = 1024, Fine = 2; var v = new DrawingVisual(); DrawingVisual solid = new(); var soft = new DrawingVisual { Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 9 * Fine } }; string[] sign = ["z", "\u266A", "\u266B", "\u2665", "!", "?", "\u2726", "\u2026"];
        void Put(DrawingContext d, bool fat)
        {
            d.PushTransform(new ScaleTransform(Fine, Fine)); for (int i = 0; i < 32; i++)
            {
                double x = i % 8 * C + C / 2.0, y = i / 8 * C + C / 2.0;
                if (i >= 30)
                {   // paper: the words on it stay dark
                    double w = i == 30 ? 21 : 27, h = i == 30 ? 26 : 21; Geometry page = new RectangleGeometry(new(x - w, y - h, 2 * w, 2 * h), 3, 3); if (fat) { d.DrawGeometry(Brushes.White, new Pen(Brushes.White, 3), page); continue; } var ink = new GeometryGroup { FillRule = FillRule.Nonzero };
                    if (i == 30) ink.Children.Add(Geometry.Parse(FormattableString.Invariant($"M {x + w - 12},{y + h} L {x + w - 12},{y + h - 12} L {x + w},{y + h - 12} Z"))); /* an empty sheet with a turned corner */ else foreach (var (s, up) in new[] { ("ПНИ", -10.0), ("МЕНЯ", 9.5) }) { var q = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.Black, System.Windows.FontStretches.Normal), 17, Brushes.White, 1).BuildGeometry(new(0, 0)); var o = q.Bounds; q = q.Clone(); q.Transform = new TranslateTransform(x - o.X - o.Width / 2, y + up - o.Y - o.Height / 2); ink.Children.Add(q); }
                    d.DrawGeometry(Brushes.White, null, new CombinedGeometry(GeometryCombineMode.Exclude, page, ink)); d.DrawGeometry(new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)(i == 30 ? 150 : 34), 255, 255, 255)), null, ink); continue;
                }
                if (i == 28) { d.DrawEllipse(new RadialGradientBrush(System.Windows.Media.Colors.White, System.Windows.Media.Color.FromArgb(0, 255, 255, 255)), null, new(x, y), 27, 27); continue; }
                if (i == 29) { var g0 = Geometry.Parse("M 0,-18 C 5,-8 12,0 12,7 A 12,12 0 1 1 -12,7 C -12,0 -5,-8 0,-18 Z"); g0 = g0.Clone(); g0.Transform = new TranslateTransform(x, y); d.DrawGeometry(Brushes.White, null, g0); continue; }
                string t = i < 20 ? (i + 1).ToString() : sign[i - 20]; var f = new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, new Typeface(new FontFamily(i < 20 ? "Segoe UI" : "Segoe UI, Segoe UI Symbol"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.Black, System.Windows.FontStretches.Normal), i < 20 ? 40 : 44, Brushes.White, 1);
                var g = f.BuildGeometry(new(0, 0)); var b = g.Bounds; g = g.Clone(); g.Transform = new TranslateTransform(x - b.X - b.Width / 2, y - b.Y - b.Height / 2); d.DrawGeometry(Brushes.White, fat ? new Pen(Brushes.White, 7) : null, g);
            }
            d.Pop();
        }
        using (var d = solid.RenderOpen()) { d.PushTransform(new ScaleTransform(Fine, Fine)); foreach (var (i, w, h) in new[] { (30, 21, 26), (31, 27, 21) }) d.DrawRoundedRectangle(Brushes.White, null, new(i % 8 * C + C / 2 - w, i / 8 * C + C / 2 - h, 2 * w, 2 * h), 3, 3); d.Pop(); } /* paper lets nothing through */
        using (var d = v.RenderOpen()) Put(d, false); using (var d = soft.RenderOpen()) Put(d, true);
        byte[] Pixels(Visual q) { var b = new RenderTargetBitmap(N, N, 96, 96, PixelFormats.Pbgra32); b.Render(q); var o = new byte[N * N * 4]; b.CopyPixels(o, N * 4, 0); return o; }
        byte[] hard = Pixels(v), shade = Pixels(soft), full = Pixels(solid), px = new byte[N * N * 4]; for (int i = 0; i < N * N; i++) { px[i * 4] = full[i * 4 + 3]; px[i * 4 + 2] = hard[i * 4 + 3]; px[i * 4 + 1] = (byte)Math.Max(hard[i * 4 + 3], shade[i * 4 + 3]); px[i * 4 + 3] = 255; }
        return Upload(px, N, N, false);
    }

    private void Pass(ID3D11RenderTargetView to, int pw, int ph, ID3D11PixelShader shader, ID3D11ShaderResourceView from)
    { ctx.PSUnsetShaderResource(4); ctx.OMSetRenderTargets(to); ctx.RSSetViewport(0, 0, pw, ph); ctx.PSSetShader(shader); ctx.PSSetShaderResource(4, from); ctx.Draw(3, 0); }

    public void Dispose() { foreach (var x in sized) x.Dispose(); foreach (var x in own) x.Dispose(); ctx.Dispose(); dev.Dispose(); }
}

using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace Dvadtsatka;

/// <summary>One thing of the story: which one, where (centimetres of the rover), its own light, how solid; In: it is still in the box, the front wall hides its lower part.</summary>
internal record struct Thing(string Mesh, Matrix4x4 M, bool Front, float Glow = 0, float Alpha = 1, bool In = false);
/// <summary>Sparks, powder or paper counted in Houdini. At and Scale (pixels in a metre) are on the screen.</summary>
internal record struct Shot(string Track, char Look, Vector2 At, float Scale, float T, bool Front, Vector3 A, Vector3 B, float End = 1, float Tail = .1f, float Size = 1, float Bright = 1, float Shutter = .03f, float Mirror = 1, float Slant = 0, int Embers = 0, float Gold = .55f, bool Split = false); /* Split: it goes round the tree, this layer shows only its own half */
/// <summary>Paper ribbons that uncurl in the air; Shift: centimetres from the place where they were counted; Split: the ones that come down behind the pets are painted behind them.</summary>
internal record struct Ribbon(string Track, bool Front, float T, Vector3 Shift, float Seed, bool Split);
internal record struct Puff(Vector2 At, float R, float Frame, float Turn, float Alpha, Vector3 Light, bool Front);
internal record struct Spot(Vector2 At, float R, Vector3 C, float Star, bool Front, float Kind = 0, float Turn = 0, float Flat = 0); /* Kind: see PSSpot; Flat: height to width */
internal record struct Arc(Vector2 A, Vector2 B, float Seed, float Power, float Thick, float Bend, Vector3 C);
/// <summary>Who stands in the snow: place in centimetres, half width, how deep (0..1); its shadow is thrown by what is between Low and High.</summary>
internal record struct Foot(float X, float Y, float Half, float Deep, float High = 0, float Low = 0, float Dark = .7f);

// Window coordinates stay fixed while a pet flies. Only the pixels that need
// shading or copying follow the pet, with room for the largest flakes.
internal readonly record struct SnowRect(int L, int T, int R, int B)
{
    public int Width => R - L;
    public int Height => B - T;
    public SnowRect Union(SnowRect b) => new(Math.Min(L, b.L), Math.Min(T, b.T), Math.Max(R, b.R), Math.Max(B, b.B));
    public SnowRect Clip(int w, int h)
    {
        int x = Math.Clamp(L, 0, w - 1), y = Math.Clamp(T, 0, h - 1);
        return new(x, y, Math.Clamp(R, x + 1, w), Math.Clamp(B, y + 1, h));
    }
}

/// <summary>Everything that is in the air and on the ground at one moment. The story fills it, the renderer paints it.</summary>
internal sealed class Air
{
    public float Time, X, Y, Q = 2, Scale = 1, Half = 170, Middle, Phase, Fade = 1; /* Phase: the snow is the same one wherever the middle of the scene is */ /* X: the middle of the scene, Y: the ground, pixels of the window; Q: pixels in a centimetre */ public float Fall, FallFrom = -99, FallTo = 1e6f, Drift, Veil; public Vector3 Sky; public Vector3 SkyAt = new(0, 60, 300);
    public Vector4 SnowField; // desktop left, top, width and height in local pixels
    internal SnowRect? Active;
    internal Air? Under; // while a story comes or goes: the snow of the screen, which stays
    public bool Round; /* only near the places in Feet, which are pixels then */ public bool Tree, TreeFront, TreeIn; public Vector3 TreeAt; public float Folded, TreeSize = 1, TreeLean, TreeSnow, Lit, Star, Hung, Burn, StarGlow, Litter; /* paper on the snow */ public readonly float[] Lamps = [1, 1, 1, 1, 1]; public (Vector2 A, Vector2 B) Rim; /* the near edge of the box, pixels */
    public readonly List<Thing> Things = []; public readonly List<Shot> Shots = []; public readonly List<Puff> Puffs = []; public readonly List<Spot> Spots = [], Lens = []; /* what happens in the lens, over everything */ public float GrowW = 1, GrowH = 1, Grown, Iris = 1, Soft; /* the tree is wider, higher; the iris; how blurred the nearest snow is, pixels */ public readonly List<Arc> Arcs = []; public readonly List<Foot> Feet = []; /* soles and wheels in the snow: x, depth, half width, how firmly it stands */ public readonly List<Vector4> Steps = []; public readonly List<Ribbon> Ribbons = [];
    public const float Sin = .156434f, Cos = .987688f, Edge = 14; /* the view: 9 degrees from above; the front edge of the snow is 14 cm before the pets, the back one 30 behind: more of it would rise high up the screen */
    public Vector2 Px(Vector3 p) => new(X + p.X * Q, Y - (p.Z * Cos + (p.Y + Edge) * Sin) * Q);
    /// <summary>The place in the scene that lies at this point of the window, y centimetres deep.</summary>
    public Vector3 From(Vector2 p, float y) => new((p.X - X) / Q, y, ((Y - p.Y) / Q - (y + Edge) * Sin) / Cos);
    /// <summary>The snow of the story lies from one side of the window to the other; least: how deep it was before the story.</summary>
    public void Spread(int w, float least) { Middle = (w / 2f - X) / Q; Phase = -Middle; Half = SnowHeap.Half(w, Q); Drift = Math.Max(Drift, least); }
    /// <summary>The soles and wheels of a pet press the snow. at: its middle, pixels of the window.</summary>
    public void Tread(Seen o, float at) { if (o.Steps.Length == 0) return; float k = o.Px / Q, near = o.Steps.Min(p => p.Y); foreach (var p in o.Steps) { float firm = Math.Clamp(1 - p.W * k / 3.5f, 0, 1); if (firm > .01f && Steps.Count < 12 /* the rest is for the snowballs */) Steps.Add(new((at + p.X * o.Px - X) / Q, Line + 1 + Math.Min((p.Y - near) * k * .34f, 15), p.Z * k, firm)); } }
    public const float Line = -6; /* here the pets stand: the snow before it covers their soles, the snow behind it is behind them */
    internal void DesktopSnow(SnowBed bed, IReadOnlyList<Seen> pets, SnowPlay play, float scale, float time, bool heavy)
    {
        Clear();
        var (left, top, right, bottom) = bed.Area;
        SnowField = new(0, 0, right - left, bottom - top);
        Time = time; X = bed.X - left; Y = bed.Y - top; Q = bed.Q; Middle = Phase = 0; Half = bed.Half;
        Scale = scale; Fall = heavy ? 1.5f : .55f; FallFrom = 0; FallTo = 1e6f;
        Drift = bed.High; Fade = 1; Round = true;
        float l = X - Half * Q, r = X + Half * Q, t = Y - 45 * Q;
        foreach (var s in pets)
        {
            float radius = Math.Max(s.Wide, 40) * s.Px * 3.1f;
            float x = s.At.X - left, y = s.At.Y - top;
            l = Math.Min(l, x - radius); r = Math.Max(r, x + radius); t = Math.Min(t, y - radius * 1.15f);
            if (Feet.Count < 7) Feet.Add(new(x, y, radius, 0));
            // A pet on a window ledge, being carried, or airborne cannot
            // make an imprint in the heap at the bottom of the desktop.
            if (bed.Touches(s)) Tread(s, x);
        }
        // A burst or a ball in flight can cross the desk in a few frames.
        // They are free to use the whole existing surface without a resize.
        if (play.Busy) return;
        foreach (var b in play.Balls)
        {
            float pad = (b.R * 2.4f + 6) * Q;
            l = Math.Min(l, b.P.X - left - pad); r = Math.Max(r, b.P.X - left + pad);
            t = Math.Min(t, b.P.Y - top - pad);
        }
        float margin = 32 * Scale;
        Active = new SnowRect((int)MathF.Floor(l - margin), (int)MathF.Floor(t - margin),
            (int)MathF.Ceiling(r + margin), (int)Y).Clip((int)SnowField.Z, (int)SnowField.W);
    }
    public void Clear()
    {
        Things.Clear(); Shots.Clear(); Puffs.Clear(); Spots.Clear(); Lens.Clear(); GrowW = GrowH = Iris = 1; Grown = Soft = 0; Arcs.Clear(); Feet.Clear(); Steps.Clear(); Ribbons.Clear();
        // The same Air is reused for the party, a snowball fight and ordinary snow.
        // Ground lighting also reads the bulbs when the tree itself is off screen.
        SnowField = default; Active = null; Under = null; Round = Tree = TreeFront = TreeIn = false;
        Folded = TreeLean = TreeSnow = Lit = Star = Hung = Burn = StarGlow = Litter = Veil = 0;
        TreeSize = 1; Phase = 0; TreeAt = Sky = default; SkyAt = new(0, 60, 300); Rim = default;
        Array.Fill(Lamps, 1f);
    }
}

/// <summary>Paints the two layers of the story: what is behind the pets and what is before them.</summary>
internal sealed unsafe class FeastRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Frame { public Vector4 Size, Cam, Look, Snow, Tree, Tree2, Tree3, Sky, SkyAt, Wide; public fixed float Blob[32]; public fixed float Bulb[20]; public Vector4 Cut; public fixed float Cast[32]; public Vector4 Night; public fixed float Step[64]; public Vector4 Many, Grow; }
    [StructLayout(LayoutKind.Sequential)] private struct Own { public Vector4 A, B, C, D, E, F, G; } [StructLayout(LayoutKind.Sequential)] private struct Inst { public Vector4 A, B, C, E; }
    private int Samples;
    private bool desktopSurface;
    private readonly ID3D11RasterizerState clipped;
    internal bool Simple { get; set; } = GraphicsProfile.Compatible;
    private int GlowDivisor => Samples == 1 ? 4 : 2;
    private const int MaxThings = 160; public const float Most = 116; /* height of the tree */
    private readonly List<IDisposable> own = [], sized = []; private readonly ID3D11DeviceContext ctx; private readonly string code; public ID3D11Device Device { get; } public string Adapter { get; }
    private readonly ID3D11Buffer cbFrame, cbOwn, cbMany, index, insts, snowIndex; private readonly ID3D11ShaderResourceView verts, instsV, branches, cards, lumps, lamps, sparks, keys, carpet, smoke, twig, twigN, flakes, snow, snowN, bark, barkN; private readonly Dictionary<string, (int Sheet, uint Start, uint Count)> parts = []; private readonly ID3D11ShaderResourceView[][] sheets;
    internal sealed record Track(int Start, int Count, int Keys, int First, float Fps, float Long, float High, float Wide); internal readonly Dictionary<string, Track> Tracks = []; private readonly uint nCards, nLumps, nLamps; /// <summary>The places of the balls: x, y, z, branch.</summary>
    public readonly Vector4[] Balls; /* mirrored glass, two rows each: place, radius; shape, colour, finish, chance */ public readonly Vector4[] Glass; public readonly Vector4[] LampsAt; public readonly float[] Climb; /* how high the head of a rocket is, metres, 20 a second */
    private readonly ID3D11VertexShader vsItem, vsTwig, vsLump, vsWire, vsBulb, vsDrift, vsFlake, vsFire, vsEmber, vsPowder, vsPaper, vsLitter, vsRibbon, vsPuff, vsArc, vsFull; private readonly ID3D11PixelShader psItem, psTwig, psLump, psWire, psBulb, psDrift, psFlake, psFire, psEmber, psPowder, psPaper, psLitter, psRibbon, psPuff, psSpot, psArc, psVeil, psResolve, psBright, psDown, psBlur, psFinal;
    private readonly ID3D11SamplerState wrap, clamp; private readonly ID3D11BlendState solid, over; private readonly ID3D11DepthStencilState on, look, off; private readonly ID3D11RasterizerState two; private int w, h; private ID3D11Texture2D? ms, flat, shot;
    private readonly ID3D11Texture2D?[] staging = new ID3D11Texture2D?[2]; private ID3D11ShaderResourceView? msS; private ID3D11RenderTargetView? msV, flatV, shotV; private ID3D11DepthStencilView? depth; private ID3D11ShaderResourceView? flatS; private readonly (ID3D11RenderTargetView T, ID3D11ShaderResourceView S)[] glow = new (ID3D11RenderTargetView, ID3D11ShaderResourceView)[4];

    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Assets", "feast");
    public FeastRenderer()
    {
        (Device, ctx, Adapter) = GraphicsProfile.Open();
        clipped = Keep(Device.CreateRasterizerState(new RasterizerDescription(CullMode.None, Vortice.Direct3D11.FillMode.Solid)
            { MultisampleEnable = true, DepthClipEnable = false, ScissorEnable = true }));
        snowIndex = CreateDriftIndex();
        if (ShaderLibrary.Baked) code = "";
        else { using var s = typeof(Stage).Assembly.GetManifestResourceStream("Feast.hlsl")!; code = new StreamReader(s).ReadToEnd(); }
        var raw = File.ReadAllBytes(Path.Combine(Folder, "feast.bin")); int head = BitConverter.ToInt32(raw, 4), at = 8 + head; using var j = JsonDocument.Parse(Encoding(raw, 8, head)); var root = j.RootElement; var sec = root.GetProperty("sections"); (byte[] B, int N, int Stride) Sec(string n) { var q = sec.GetProperty(n); int o = q[0].GetInt32(), k = q[1].GetInt32(), st = q[2].GetInt32(); return (raw[(at + o)..(at + o + k * st)], k, st); }
        ID3D11ShaderResourceView List(string n, out uint count) { var (b, k, st) = Sec(n); count = (uint)k; return Structured(b, k, st); }
        verts = List("V", out _); branches = List("B", out _); cards = List("T", out nCards); lumps = List("S", out nLumps); lamps = List("L", out nLamps); carpet = List("C", out _); sparks = List("P", out _); { var (b, k, st) = Sec("K"); ID3D11Buffer kb; fixed (byte* p = b) kb = Keep(Device.CreateBuffer(new BufferDescription((uint)b.Length, BindFlags.ShaderResource, ResourceUsage.Immutable), new SubresourceData((nint)p))); keys = Keep(Device.CreateShaderResourceView(kb, new ShaderResourceViewDescription(kb, Format.R16G16B16A16_Float, 0, (uint)k))); }
        Balls = MemoryMarshal.Cast<byte, Vector4>(Sec("A").B).ToArray(); LampsAt = MemoryMarshal.Cast<byte, Vector4>(Sec("L").B).ToArray(); Glass = MemoryMarshal.Cast<byte, Vector4>(Sec("M").B).ToArray();
        foreach (var p in root.GetProperty("parts").EnumerateArray()) parts[p.GetProperty("name").GetString()!] = (p.GetProperty("sheet").GetInt32(), p.GetProperty("start").GetUInt32(), p.GetProperty("count").GetUInt32()); foreach (var p in root.GetProperty("tracks").EnumerateArray()) { int I(string n) => p.GetProperty(n).GetInt32(); float R(string n) => p.GetProperty(n).GetSingle(); Tracks[p.GetProperty("name").GetString()!] = new(I("start"), I("count"), I("keys"), I("first"), R("fps"), R("long"), R("high"), R("wide")); }
        {
            var (indices, _, _) = Sec("I");
            if (GraphicsProfile.Compatible) SimplifyTreeSnow(indices, GraphicsProfile.Software ? 2 : 1);
            fixed (byte* p = indices)
                index = Keep(Device.CreateBuffer(new BufferDescription((uint)indices.Length, BindFlags.IndexBuffer,
                    ResourceUsage.Immutable), new SubresourceData((nint)p)));
        }
        { var a = Tracks["ascent"]; var kk = MemoryMarshal.Cast<byte, Half>(Sec("K").B); Climb = new float[a.Keys]; var pp = MemoryMarshal.Cast<byte, Vector4>(Sec("P").B); for (int k = 0; k < a.Keys; k++) for (int i = 0; i < a.Count; i++) if (pp[a.Start + i].X * a.Fps <= k) Climb[k] = Math.Max(Climb[k], (float)kk[(a.First + i * a.Keys + k) * 4 + 2]); }
        insts = Keep(Device.CreateBuffer(new BufferDescription(MaxThings * 64, BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 64))); instsV = Keep(Device.CreateShaderResourceView(insts)); cbFrame = Const(sizeof(Frame)); cbOwn = Const(112); cbMany = Const(192 * 16);
        sheets = [.. new[] { "Toys", "Party", "Nature" }.Select(n => new[] { Picture(n + "_BC", true), Picture(n + "_N", false), Picture(n + "_ORM", false) })]; smoke = Picture("Smoke", false, true); twig = Picture("Twig", true); twigN = Picture("Twig_N", false); snowN = Picture("Snow_N", false); barkN = Picture("Bark_N", false); flakes = Picture("Flakes", false); snow = Picture("Snow", true); bark = Picture("Bark", true);
        vsItem = V("VSItem"); vsTwig = V("VSTwig"); vsLump = V("VSLump"); vsWire = V("VSWire"); vsBulb = V("VSBulb"); vsDrift = V("VSDrift"); vsFlake = V("VSFlake"); vsFire = V("VSFire"); vsEmber = V("VSEmber"); vsLitter = V("VSLitter"); vsRibbon = V("VSRibbon"); vsPowder = V("VSPowder"); vsPaper = V("VSPaper"); vsPuff = V("VSPuff"); vsArc = V("VSArc"); vsFull = V("VSFull");
        psItem = P("PSItem"); psTwig = P("PSTwig"); psLump = P("PSLump"); psWire = P("PSWire"); psBulb = P("PSBulb"); psDrift = P("PSDrift"); psFlake = P("PSFlake"); psFire = P("PSFire"); psEmber = P("PSEmber"); psLitter = P("PSLitter"); psRibbon = P("PSRibbon"); psPowder = P("PSPowder"); psPaper = P("PSPaper"); psPuff = P("PSPuff"); psSpot = P("PSSpot"); psArc = P("PSArc"); psVeil = P("PSVeil"); psResolve = P("PSResolve"); psBright = P("PSBright"); psDown = P("PSDown"); psBlur = P("PSBlur"); psFinal = P("PSFinal");
        wrap = Keep(Device.CreateSamplerState(new SamplerDescription(Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, -.3f, 8, ComparisonFunction.Never, 0, float.MaxValue))); clamp = Keep(Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0, 1, ComparisonFunction.Never, 0, float.MaxValue)));
        solid = Keep(Device.CreateBlendState(BlendDescription.Opaque)); over = Keep(Device.CreateBlendState(new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha))); on = Keep(Device.CreateDepthStencilState(DepthStencilDescription.Default)); look = Keep(Device.CreateDepthStencilState(DepthStencilDescription.DepthRead)); off = Keep(Device.CreateDepthStencilState(DepthStencilDescription.None)); two = Keep(Device.CreateRasterizerState(new RasterizerDescription(CullMode.None, Vortice.Direct3D11.FillMode.Solid) { MultisampleEnable = true, DepthClipEnable = false }));
    }
    private static ReadOnlyMemory<byte> Encoding(byte[] b, int at, int n) => new(b, at, n);
    private T Keep<T>(T x) where T : IDisposable { own.Add(x); return x; } private T Sized<T>(T x) where T : IDisposable { sized.Add(x); return x; } private ID3D11Buffer Const(int size) => Keep(Device.CreateBuffer(new BufferDescription((uint)((size + 15) / 16 * 16), BindFlags.ConstantBuffer)));
    private byte[] Make(string e, string t) => ShaderLibrary.Get(Device, "Feast", e, t, code); private ID3D11VertexShader V(string e) => Keep(Device.CreateVertexShader(Make(e, "vs_5_0"))); private ID3D11PixelShader P(string e) => Keep(Device.CreatePixelShader(Make(e, "ps_5_0")));
    private ID3D11ShaderResourceView Structured(byte[] b, int n, int stride) { ID3D11Buffer q; fixed (byte* p = b) q = Keep(Device.CreateBuffer(new BufferDescription((uint)b.Length, BindFlags.ShaderResource, ResourceUsage.Immutable, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, (uint)stride), new SubresourceData((nint)p))); return Keep(Device.CreateShaderResourceView(q)); }
    private ID3D11ShaderResourceView Picture(string name, bool srgb, bool flat_ = false)
    {
        var dec = BitmapDecoder.Create(new Uri(Path.Combine(Folder, name + ".png")), BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); BitmapSource b = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0); int s = b.PixelWidth, t = b.PixelHeight; var px = new byte[s * t * 4]; b.CopyPixels(px, s * 4, 0);
        var tex = Keep(Device.CreateTexture2D(new Texture2DDescription(srgb ? Format.B8G8R8A8_UNorm_SRgb : Format.B8G8R8A8_UNorm, (uint)s, (uint)t, 1, 0, BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips))); fixed (byte* p = px) ctx.UpdateSubresource(tex, 0, null, (nint)p, (uint)(s * 4), 0); var v = Keep(Device.CreateShaderResourceView(tex)); ctx.GenerateMips(v); return v;
    }

    public void Resize(int width, int height, bool desktop = false)
    {
        if (width == w && height == h && desktopSurface == desktop && (!Simple || Samples == 1)) return;
        ctx.ClearState();
        foreach (var x in sized) x.Dispose();
        sized.Clear(); w = width; h = height; desktopSurface = desktop;
        // A single-sample target on older drivers avoids Texture2DMS reads altogether.
        // On newer GPUs reserve memory for both full-width sheets and the three pets.
        bool large = (long)w * h > 3_200_000;
        uint limit = Simple || Adapter == "WARP" || (desktop && large) ? 1u : desktop || large ? 2u : 4u;
        Samples = (int)GraphicsProfile.Samples(Device, limit);
        ID3D11Texture2D T(int a, int b, Format f, BindFlags bind, int s = 1) => Sized(Device.CreateTexture2D(new Texture2DDescription(f, (uint)Math.Max(1, a), (uint)Math.Max(1, b), 1, 1, bind, sampleCount: (uint)s))); const Format F = Format.R16G16B16A16_Float;
        flat = T(w, h, F, BindFlags.ShaderResource | BindFlags.RenderTarget);
        flatS = Sized(Device.CreateShaderResourceView(flat));
        flatV = Sized(Device.CreateRenderTargetView(flat));
        if (Samples == 1) { ms = flat; msV = flatV; msS = null; }
        else
        {
            ms = T(w, h, F, BindFlags.RenderTarget | BindFlags.ShaderResource, Samples);
            msS = Sized(Device.CreateShaderResourceView(ms)); msV = Sized(Device.CreateRenderTargetView(ms));
        }
        depth = Sized(Device.CreateDepthStencilView(T(w, h, Format.D32_Float, BindFlags.DepthStencil, Samples)));
        for (int i = 0; i < 4; i++) { int k = i < 2 ? GlowDivisor : 8; var t = T(w / k, h / k, F, BindFlags.ShaderResource | BindFlags.RenderTarget); glow[i] = (Sized(Device.CreateRenderTargetView(t)), Sized(Device.CreateShaderResourceView(t))); } shot = null; Array.Clear(staging);
    }
    private Own o; private void Set(Vector4 a, Vector4 b = default, Vector4 c = default, Vector4 d = default, Vector4 e = default, Vector4 f = default, Vector4 g = default) { o = new() { A = a, B = b, C = c, D = d, E = e, F = f, G = g }; ctx.UpdateSubresource(o, cbOwn); }
    private void Use(ID3D11VertexShader v, ID3D11PixelShader p, bool strip = true) { ctx.VSSetShader(v); ctx.PSSetShader(p); ctx.IASetPrimitiveTopology(strip ? PrimitiveTopology.TriangleStrip : PrimitiveTopology.TriangleList); }

    /// <summary>One layer of the moment into the given target of the size of the window.</summary>
    public void Render(Air a, bool front, ID3D11RenderTargetView to)
    {
        if (a.Under is { } under) Render(under, front, to);
        var f = new Frame { Size = new(w, h, 1f / w, 1f / h), Cam = new(a.X, a.Y, a.Q, a.Time), Look = new(Air.Sin, Air.Cos, Air.Edge, front ? 1 : 0), Snow = new(a.Fall, a.FallFrom, a.FallTo, a.Drift), Tree = new(a.TreeAt, a.Folded), Tree2 = new(a.TreeSize, a.TreeLean, a.TreeSnow, a.Lit), Tree3 = new(a.Star, 0, a.Hung, a.Burn), Sky = new(a.Sky, 0), SkyAt = new(a.SkyAt, a.Veil), Wide = new(a.Half, a.Scale, a.SnowField.Y, a.Middle) };
        for (int i = 0; i < 8 && i < a.Feet.Count; i++) { var q = a.Feet[i]; f.Blob[i * 4] = q.X; f.Blob[i * 4 + 1] = q.Y; f.Blob[i * 4 + 2] = q.Half; f.Blob[i * 4 + 3] = q.Deep; if (q.High > 0) { f.Cast[i * 4] = q.Low; f.Cast[i * 4 + 1] = q.High; f.Cast[i * 4 + 2] = q.Dark; } } f.Night = new(a.Tree && !a.TreeFront ? Math.Clamp(1 - a.Folded, 0, 1) : 0, 0, a.Litter, Samples); for (int i = 0; i < 16 && i < a.Steps.Count; i++) { var q = a.Steps[i]; f.Step[i * 4] = q.X; f.Step[i * 4 + 1] = q.Y; f.Step[i * 4 + 2] = q.Z; f.Step[i * 4 + 3] = q.W; } f.Many = new(Math.Min(16, a.Steps.Count), Air.Line, a.Phase, 0); f.Grow = new(a.GrowW, a.GrowH, a.Grown, a.StarGlow); ReadOnlySpan<Vector3> tone = [new(1.9f, 1.25f, .50f), new(1.9f, .16f, .10f), new(.18f, 1.5f, .34f), new(.16f, .55f, 2.1f), new(1.9f, .62f, .08f)]; for (int i = 0; i < 5; i++) { f.Bulb[i * 4] = tone[i].X; f.Bulb[i * 4 + 1] = tone[i].Y; f.Bulb[i * 4 + 2] = tone[i].Z; f.Bulb[i * 4 + 3] = a.Lamps[i]; }
        { var (p, q) = a.Rim; var n = p == q ? new Vector2(0, -1) : Vector2.Normalize(new(q.Y - p.Y, p.X - q.X)); if (n.Y > 0) n = -n; f.Cut = p == q ? default : new(n, -Vector2.Dot(n, p), 1); } ctx.UpdateSubresource(f, cbFrame);
        var things = a.Things.Where(x => x.Front == front && x.Alpha > .003f && parts.ContainsKey(x.Mesh)).OrderBy(x => x.Mesh, StringComparer.Ordinal).Take(MaxThings).ToArray(); if (things.Length > 0) { Span<Inst> q = stackalloc Inst[things.Length]; for (int i = 0; i < things.Length; i++) { var m = things[i].M; q[i] = new() { A = new(m.M11, m.M21, m.M31, m.M41), B = new(m.M12, m.M22, m.M32, m.M42), C = new(m.M13, m.M23, m.M33, m.M43), E = new(things[i].Glow, things[i].Alpha, things[i].Mesh is "star" ? 3 : things[i].Mesh is "snowball" or "lump" || things[i].Mesh.StartsWith("cover") ? 1 : things[i].Mesh switch { "carrot" => 4, "coal" => 5, "stick" => 6, "mirror" or "drop" or "icicle" => 7, "facet" => 8, "balloon" or "cord" => 10, "cake" or "candle" => 9, _ => things[i].Mesh.StartsWith("num") ? 9 : 0 }, things[i].In ? 1 : 0) }; } ctx.UpdateSubresource<Inst>(q, insts, 0, 0, 0, new Box(0, 0, 0, things.Length * 64, 1, 1)); }
        ctx.ClearState(); ctx.OMSetRenderTargets(msV!, depth!); ctx.ClearRenderTargetView(msV!, new Color4(0, 0, 0, 0)); ctx.ClearDepthStencilView(depth!, DepthStencilClearFlags.Depth, 1, 0); ctx.RSSetViewport(0, 0, w, h); ctx.RSSetState(two); ctx.OMSetBlendState(over); ctx.OMSetDepthStencilState(off);
        ID3D11Buffer[] cb = [cbFrame, cbOwn, cbMany]; ctx.VSSetConstantBuffers(0, cb); ctx.PSSetConstantBuffers(0, cb); ID3D11ShaderResourceView[] data = [verts, instsV, branches, cards, lumps, lamps, sparks, keys]; ctx.VSSetShaderResources(0, data); ctx.VSSetShaderResource(16, carpet); ctx.PSSetShaderResource(5, lamps); ctx.PSSetShaderResource(16, carpet); ctx.PSSetShaderResource(17, twigN); ctx.PSSetShaderResource(18, snowN); ctx.PSSetShaderResource(12, snow); ctx.PSSetSampler(0, wrap); ctx.PSSetSampler(1, clamp); ctx.IASetIndexBuffer(index, Format.R32_UInt, 0);
        if (!front) { if (a.Veil > .004f) { Use(vsFull, psVeil, false); ctx.Draw(3, 0); } Puffs(a, false); Shots(a, false, 'f'); Flakes(a, false); ctx.OMSetDepthStencilState(on); Drift(a, true); }
        ctx.OMSetDepthStencilState(on); if (a.Tree && a.TreeFront == front) TheTree(a);
        for (int i = 0; i < things.Length;) { int n = 1; while (i + n < things.Length && things[i + n].Mesh == things[i].Mesh) n++; var (sheet, start, count) = parts[things[i].Mesh]; Use(vsItem, psItem, false); ctx.PSSetShaderResources(8, sheets[sheet]); Set(new(i, 0, 0, 0)); ctx.DrawIndexedInstanced(count, (uint)n, start, 0, 0); i += n; }
        if (front) Drift(a, false); Paper(a, front); ctx.OMSetDepthStencilState(look); if (a.Tree && a.TreeFront == front && a.Burn > .01f) { Use(vsBulb, psBulb); Set(new(1, 1, .40f * a.Burn, 0)); ctx.DrawInstanced(4, Garland(a), 0, 0); } ctx.OMSetDepthStencilState(off);
        Spots(a, front); if (front) { Shots(a, true, 'w'); Puffs(a, true); Arcs(a); Shots(a, true, 'f'); Shots(a, true, 'p'); Flakes(a, true); Batch(a.Lens); } else Shots(a, false, 'w');
        // Snow alone does not need six full-screen passes for lamp and fire halos.
        bool lit = a.Tree && a.TreeFront == front && (a.Burn > 0 || a.StarGlow > 0) || front && a.Arcs.Count > 0 ||
            a.Spots.Any(x => x.Front == front) || front && a.Lens.Count > 0 || a.Shots.Any(x => x.Front == front && x.Look != 'w') ||
            things.Any(x => x.Glow > 0);
        ctx.OMSetBlendState(solid);
        ctx.OMSetRenderTargets((ID3D11RenderTargetView)null!);
        if (Samples > 1)
        {
            if (lit)
            {
                ctx.OMSetRenderTargets(flatV!);
                Use(vsFull, psResolve, false);
                ctx.PSSetShaderResource(19, msS!); ctx.Draw(3, 0); ctx.PSUnsetShaderResource(19);
            }
            else ctx.ResolveSubresource(flat!, 0, ms!, 0, Format.R16G16B16A16_Float);
        }
        if (lit)
        {
            int w2 = Math.Max(1, w / GlowDivisor), h2 = Math.Max(1, h / GlowDivisor), w8 = Math.Max(1, w / 8), h8 = Math.Max(1, h / 8);
            float s = Math.Clamp(a.Scale, .7f, 2.4f), near = s * 1.8f / GlowDivisor;
            Pass(0, w2, h2, psBright, flatS!);
            Set(new(near / w2, 0, 0, 0)); Pass(1, w2, h2, psBlur, glow[0].S);
            Set(new(0, near / h2, 0, 0)); Pass(0, w2, h2, psBlur, glow[1].S);
            Set(new(4f / GlowDivisor / w2, 4f / GlowDivisor / h2, 0, 0)); Pass(2, w8, h8, psDown, glow[0].S);
            Set(new(s * 1.1f / w8, 0, 0, 0)); Pass(3, w8, h8, psBlur, glow[2].S);
            Set(new(0, s * 1.1f / h8, 0, 0)); Pass(2, w8, h8, psBlur, glow[3].S);
        }
        Set(new(a.Fade, lit ? 1 : 0, a.Half * a.Q > w / 2f + 20 * a.Q ? 1 : 0, a.Iris), new(front && !Simple ? a.Soft : 0, 0, 0, 0));
        ctx.PSUnsetShaderResource(13); ctx.OMSetRenderTargets(to); ctx.RSSetViewport(0, 0, w, h);
        if (a.Active is { } area)
        {
            // Both buffers of a swap chain can contain an old position.
            // Always start transparent outside the active pixels.
            ctx.ClearRenderTargetView(to, new Color4(0, 0, 0, 0));
            ctx.RSSetState(clipped);
            ctx.RSSetScissorRect(area.L, area.T, area.Width, area.Height);
        }
        if (a.Under is not null) ctx.OMSetBlendState(over);
        Use(vsFull, psFinal, false);
        ctx.PSSetShaderResource(13, flatS!);
        if (lit) { ctx.PSSetShaderResource(14, glow[0].S); ctx.PSSetShaderResource(15, glow[2].S); }
        ctx.Draw(3, 0); ctx.OMSetRenderTargets((ID3D11RenderTargetView)null!);
    }
    private void Pass(int to, int pw, int ph, ID3D11PixelShader p, ID3D11ShaderResourceView from) { ctx.PSUnsetShaderResource(13); ctx.OMSetRenderTargets(glow[to].T); ctx.RSSetViewport(0, 0, pw, ph); Use(vsFull, p, false); ctx.PSSetShaderResource(13, from); ctx.Draw(3, 0); }
    // The little clumps of snow on the tree are subdivided icospheres. Each
    // group of four triangles has its three original corners at indices 0, 3, 6.
    // Undo a subdivision only when that topology is present. The larger meshes
    // used for throwing snowballs and for the snowman retain their full detail.
    private void SimplifyTreeSnow(byte[] bytes, int levels)
    {
        var (sheet, start, count) = parts["lump"];
        var indices = MemoryMarshal.Cast<byte, uint>(bytes.AsSpan()).Slice((int)start, (int)count);
        for (int level = 0; level < levels && count >= 240 && count % 12 == 0; level++)
        {
            for (int n = 0; n < count; n += 12)
            {
                var t = indices.Slice(n, 12);
                if (t[1] != t[5] || t[2] != t[7] || t[4] != t[8] ||
                    t[9] != t[1] || t[10] != t[4] || t[11] != t[2]) return;
            }
            for (int n = 0; n < count; n += 12)
            {
                indices[n / 4] = indices[n];
                indices[n / 4 + 1] = indices[n + 3];
                indices[n / 4 + 2] = indices[n + 6];
            }
            count /= 4;
            parts["lump"] = (sheet, start, count);
        }
    }

    private ID3D11Buffer CreateDriftIndex()
    {
        // Six neighbouring triangles can share a vertex and its expensive snow-height calculation.
        var indices = new ushort[260 * 18 * 6];
        int i = 0;
        for (int y = 0; y < 18; y++)
        for (int x = 0; x < 260; x++)
        {
            int j = y * 261 + x;
            indices[i++] = (ushort)j; indices[i++] = (ushort)(j + 1); indices[i++] = (ushort)(j + 261);
            indices[i++] = (ushort)(j + 261); indices[i++] = (ushort)(j + 1); indices[i++] = (ushort)(j + 262);
        }
        fixed (ushort* p = indices)
            return Keep(Device.CreateBuffer(new BufferDescription((uint)(indices.Length * 2), BindFlags.IndexBuffer,
                ResourceUsage.Immutable), new SubresourceData((nint)p)));
    }

    private void Drift(Air a, bool back)
    {
        if (a.Drift < .05f) return;
        ctx.OMSetDepthStencilState(on);
        // 260 columns are enough for some five metres; a whole screen takes several pieces side by side.
        int n = Math.Clamp((int)MathF.Ceiling(a.Half / (Simple ? 520 : 260)), 1, 12);
        Set(new(n, 0, a.StarGlow, 0));
        Use(vsDrift, psDrift, false);
        ctx.IASetIndexBuffer(snowIndex, Format.R16_UInt, 0);
        ctx.DrawIndexedInstanced(260 * 18 * 6, (uint)n, 0, 0, 0);
        ctx.IASetIndexBuffer(index, Format.R32_UInt, 0);
    }
    private void Flakes(Air a, bool front) { if (a.Fall <= .001f) return; float k = a.SnowField.Z > 0 ? a.SnowField.Z * a.SnowField.W / 1e6f : w * h / 1e6f, most = (front ? 420 : 1500) * Math.Clamp(k, .3f, 3) / Math.Max(1, a.Scale * a.Scale * .8f); Use(vsFlake, psFlake); ctx.PSSetShaderResource(11, flakes); Set(new(most, a.Round ? 1 : 0, a.SnowField.X, a.SnowField.Z > 0 ? a.SnowField.Z : w)); ctx.DrawInstanced(4, (uint)Math.Ceiling(most * Math.Min(1.6f, a.Fall)), 0, 0); }
    private void TheTree(Air a)
    {
        Use(vsItem, psItem, false); var (sheet, start, count) = parts["trunk"]; var m = Matrix4x4.CreateScale(a.TreeSize * a.GrowW * .62f, a.TreeSize * a.GrowW * .62f, a.TreeSize * a.GrowH * 112 / 147f) * Matrix4x4.CreateRotationY(a.TreeLean) * Matrix4x4.CreateTranslation(a.TreeAt); Inst t = new() { A = new(m.M11, m.M21, m.M31, m.M41), B = new(m.M12, m.M22, m.M32, m.M42), C = new(m.M13, m.M23, m.M33, m.M43), E = new(0, 1, 2, a.TreeIn ? 1 : 0) }; ctx.UpdateSubresource<Inst>(new ReadOnlySpan<Inst>(in t), insts, 0, 0, 0, new Box((MaxThings - 1) * 64, 0, 0, MaxThings * 64, 1, 1)); ctx.PSSetShaderResources(8, sheets[sheet]); ctx.PSSetShaderResource(11, bark); ctx.PSSetShaderResource(17, barkN); Set(new(MaxThings - 1, a.TreeIn ? 1 : 0, 0, 0)); ctx.DrawIndexedInstanced(count, 1, start, 0, 0);
        Set(new(0, a.TreeIn ? 1 : 0, a.StarGlow, nCards * 2)); Use(vsTwig, psTwig, false); ctx.PSSetShaderResource(11, twig); ctx.PSSetShaderResource(17, twigN); ctx.DrawInstanced(6, nCards * (a.Grown > .02f && !Simple ? 4u : 2u), 0, 0); if (a.TreeSnow > .01f) { Use(vsLump, psLump, false); (_, start, count) = parts["lump"]; ctx.DrawIndexedInstanced(count, nLumps, start, 0, 0); }
        if (a.Hung > .001f) { Use(vsWire, psWire); ctx.DrawInstanced(14, nLamps - 1, 0, 0); Set(default); Use(vsBulb, psBulb); ctx.DrawInstanced(4, Garland(a), 0, 0); }
    }
    private uint Garland(Air a) => a.Grown > .02f ? nLamps * 2 : nLamps;
    /// <summary>Ribbons, and the pieces that lie on the snow.</summary>
    private void Paper(Air a, bool front)
    {
        if (a.Litter > .005f && a.Drift > 1) { Set(default); Use(vsLitter, psLitter); ctx.DrawInstanced(10, 900, 0, 0); }
        foreach (var x in a.Ribbons) { if (!x.Split && x.Front != front || x.T < 0 || !Tracks.TryGetValue(x.Track, out var t)) continue; Set(new(x.Seed < 0 ? -1 : 1, 0, 0, x.T), new(x.Shift, x.Split ? 1 : 0), new(1, t.Long, 0, MathF.Abs(x.Seed)), new(t.Start, 26, t.Keys, t.First), new(t.Fps, 0, 0, 0)); Use(vsRibbon, psRibbon); ctx.DrawInstanced(462, (uint)(t.Count / 26), 0, 0); }
    }
    private void Shots(Air a, bool front, char kind)
    {
        foreach (var x in a.Shots) { if (x.Front != front || x.Look != kind || x.T < 0 || !Tracks.TryGetValue(x.Track, out var t) || x.T > t.Long + x.Tail) continue; bool own_ = spelled.TryGetValue(x.Track, out var letters); if (own_) { ctx.VSSetShaderResource(6, letters.Sparks); ctx.VSSetShaderResource(7, letters.Keys); } Set(new(x.At, x.Scale, x.T), new(x.A, kind == 'w' ? x.Mirror : x.End), new(x.B, x.Tail), new(t.Start, t.Count, t.Keys, t.First), new(t.Fps, x.Size, x.Bright, x.Shutter), new(x.Slant, x.Gold, .055f, 1), new(x.Split ? front ? -1 : 1 : 0, 0, 0, 0)); if (kind == 'f') { Use(vsFire, psFire); ctx.DrawInstanced(28, (uint)t.Count, 0, 0); if (x.Embers > 0) { Use(vsEmber, psEmber); ctx.DrawInstanced(4, (uint)(t.Count * x.Embers), 0, 0); } } else { Use(kind == 'w' ? vsPowder : vsPaper, kind == 'w' ? psPowder : psPaper); ctx.DrawInstanced(kind == 'w' ? 4u : 10u, (uint)t.Count, 0, 0); } if (own_) { ctx.VSSetShaderResource(6, sparks); ctx.VSSetShaderResource(7, keys); } }
    }
    private readonly Dictionary<string, (ID3D11ShaderResourceView Sparks, ID3D11ShaderResourceView Keys)> spelled = [];
    /// <summary>Any words as a firework: sparks fly out of one point, stand as letters and burn down. One metre of the track is the height of a capital letter. Returns how wide the words are in these metres.</summary>
    public float Spell(string track, string words, int most, float life)
    {
        var f = new FormattedText(words, NoteDates.Ru, System.Windows.FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), System.Windows.FontStyles.Normal, System.Windows.FontWeights.Bold, System.Windows.FontStretches.Normal), 100, Brushes.White, 1);
        var g = f.BuildGeometry(new System.Windows.Point(0, 0)).GetFlattenedPathGeometry(); var box = g.Bounds; if (box.IsEmpty || box.Width < 1) return 0; const double cap = 71; var mid = new System.Windows.Point(box.X + box.Width / 2, f.Baseline - cap / 2); double step = Math.Max(3.4, Math.Sqrt(g.GetArea() / (most * .866))); var at = new List<Vector2>();
        for (double y = box.Top + step * .35, odd = 0; y < box.Bottom; y += step * .866, odd = step / 2 - odd) for (double x = box.Left + step * .3 + odd; x < box.Right; x += step) if (g.FillContains(new System.Windows.Point(x, y))) at.Add(new((float)((x - mid.X) / cap), (float)((mid.Y - y) / cap)));
        int n = at.Count; if (n == 0) return 0; const int frames = 72; const float fps = 24; var rnd = new Random(words.Length * 31 + n); float wide = (float)(box.Width / cap); var s = new float[n * 4]; var k = new float[n * frames * 4]; for (int i = 0; i < n; i++)
        {
            var p = at[i]; float birth = .30f * (p.X / wide + .5f) + .05f * (float)rnd.NextDouble(), a = (float)rnd.NextDouble() * 6.28f, turn = .30f * (float)(rnd.NextDouble() - .5); s[i * 4] = birth; s[i * 4 + 1] = life * (.90f + .10f * (float)rnd.NextDouble()); s[i * 4 + 2] = .8f + .4f * (float)rnd.NextDouble(); s[i * 4 + 3] = (float)rnd.NextDouble();
            for (int j = 0; j < frames; j++) { float t = j / fps - birth, u = t <= 0 ? 0 : 1 - MathF.Exp(-t * 5.2f), bow = turn * MathF.Sin(Math.Min(1, u) * MathF.PI); int o = (i * frames + j) * 4; k[o] = p.X * u - p.Y * bow + .010f * MathF.Sin(a + t * 2.1f) * u; k[o + 1] = 0; k[o + 2] = p.Y * u + p.X * bow * .5f + .010f * MathF.Cos(a * 1.7f + t * 1.7f) * u; }
        }
        var sb = new byte[s.Length * 4]; System.Buffer.BlockCopy(s, 0, sb, 0, sb.Length); var raw = new byte[k.Length * 4]; System.Buffer.BlockCopy(k, 0, raw, 0, raw.Length); ID3D11Buffer kb; fixed (byte* p = raw) kb = Keep(Device.CreateBuffer(new BufferDescription((uint)raw.Length, BindFlags.ShaderResource, ResourceUsage.Immutable), new SubresourceData((nint)p)));
        spelled[track] = (Structured(sb, n, 16), Keep(Device.CreateShaderResourceView(kb, new ShaderResourceViewDescription(kb, Format.R32G32B32A32_Float, 0, (uint)(n * frames))))); Tracks[track] = new(0, n, frames, 0, fps, life + .5f, 1, wide); return wide;
    }
    private void Many(int n, Func<int, (Vector4, Vector4, Vector4)> get) { Span<Vector4> d = stackalloc Vector4[192]; d.Clear(); for (int i = 0; i < n; i++) (d[i], d[64 + i], d[128 + i]) = get(i); ctx.UpdateSubresource<Vector4>(d, cbMany); ctx.DrawInstanced(4, (uint)n, 0, 0); }
    private void Puffs(Air a, bool front) { var p = a.Puffs.Where(x => x.Front == front && x.Alpha > .004f).TakeLast(64).ToArray(); if (p.Length == 0) return; Use(vsPuff, psPuff); ctx.PSSetShaderResource(11, smoke); Many(p.Length, i => (new(p[i].At, p[i].R, p[i].Frame), new(p[i].Turn, p[i].Alpha, 0, 0), new(p[i].Light, 1))); }
    private void Spots(Air a, bool front) { Batch(a.Spots.Where(x => x.Front == front)); }
    private void Batch(IEnumerable<Spot> all) { var p = all.TakeLast(64).ToArray(); if (p.Length == 0) return; Use(vsPuff, psSpot); Many(p.Length, i => (new(p[i].At, p[i].R, p[i].Kind), new(p[i].Turn, p[i].Star, 0, p[i].Flat), new(p[i].C, 1))); }
    private void Arcs(Air a) { var p = a.Arcs.Where(x => x.Power > .01f).Take(64).ToArray(); if (p.Length == 0) return; Use(vsArc, psArc); Span<Vector4> d = stackalloc Vector4[192]; d.Clear(); for (int i = 0; i < p.Length; i++) { d[i] = new(p[i].A, p[i].B.X, p[i].B.Y); d[64 + i] = new(p[i].Seed, p[i].Power, p[i].Thick, p[i].Bend); d[128 + i] = new(p[i].C, 1); } ctx.UpdateSubresource<Vector4>(d, cbMany); ctx.DrawInstanced(82, (uint)p.Length, 0, 0); }

    /// <summary>For the tests: the layer as a picture in memory, BGRA, premultiplied.</summary>
    internal void QueuePixels(Air a, bool front, SnowRect? copyArea = null)
    {
        if (shot is null)
        {
            shot = Sized(Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget)));
            shotV = Sized(Device.CreateRenderTargetView(shot));
        }
        var copy = staging[front ? 1 : 0] ??= Sized(Device.CreateTexture2D(new Texture2DDescription(
            Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)));
        Render(a, front, shotV!);
        if (copyArea is { } section)
        {
            var b = section.Clip(w, h);
            ctx.CopySubresourceRegion(copy, 0, (uint)b.L, (uint)b.T, 0, shot, 0,
                new Box(b.L, b.T, 0, b.R, b.B, 1));
        }
        else ctx.CopyResource(copy, shot);
    }

    internal void ReadPixels(bool front, nint dest, int stride, SnowRect? copyArea = null)
    {
        var copy = staging[front ? 1 : 0] ?? throw new InvalidOperationException("Слой снега ещё не готов.");
        if (dest == 0 || stride < w * 4) throw new ArgumentException(nameof(dest));
        ctx.Map(copy, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None, out var map).CheckError();
        try
        {
            if (map.DataPointer == 0 || map.RowPitch < w * 4) throw new InvalidOperationException("Ошибка чтения слоя снега.");
            var b = copyArea?.Clip(w, h) ?? new SnowRect(0, 0, w, h);
            for (int y = b.T; y < b.B; y++)
                System.Buffer.MemoryCopy((byte*)map.DataPointer + y * map.RowPitch + b.L * 4,
                    (byte*)dest + y * stride + b.L * 4, b.Width * 4, b.Width * 4);
        }
        finally { ctx.Unmap(copy, 0); }
    }

    public byte[] Shoot(Air a, bool front)
    {
        QueuePixels(a, front);
        var bytes = new byte[w * h * 4];
        fixed (byte* p = bytes) ReadPixels(front, (nint)p, w * 4);
        return bytes;
    }
    public void Dispose() { foreach (var x in sized) x.Dispose(); foreach (var x in own) x.Dispose(); ctx.Dispose(); Device.Dispose(); }
}

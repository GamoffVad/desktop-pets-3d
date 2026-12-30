using DX = SharpDX.Direct3D11;
using SharpDX.DXGI;
using System.IO;

namespace Dvadtsatka;

// The shared renderer uses Vortice conventions. The CLR 2 backend maps the
// operations to Direct3D 11.0 through the net20 build of SharpDX.
internal struct RasterizerDescription
{
    internal CullMode Cull;
    internal FillMode Fill;
    internal bool MultisampleEnable, DepthClipEnable, ScissorEnable;
    internal int DepthBias;
    internal float SlopeScaledDepthBias;
    internal RasterizerDescription(CullMode c, FillMode f) { this = default; Cull = c; Fill = f; DepthClipEnable = true; }
}

internal static class LegacyD3D
{
    public static Texture2DDescription Texture(Format format, uint width, uint height, uint arraySize, uint mips,
        BindFlags bind, ResourceUsage usage = ResourceUsage.Default, CpuAccessFlags cpu = CpuAccessFlags.None,
        uint sampleCount = 1, ResourceOptionFlags miscFlags = ResourceOptionFlags.None) => new()
    {
        Format = format, Width = (int)width, Height = (int)height, MipLevels = (int)mips, ArraySize = (int)arraySize,
        SampleDescription = new((int)sampleCount, 0), BindFlags = bind, Usage = usage, CpuAccessFlags = cpu, OptionFlags = miscFlags
    };
    public static BufferDescription Buffer(uint size, BindFlags bind, ResourceUsage usage = ResourceUsage.Default,
        CpuAccessFlags cpu = CpuAccessFlags.None, ResourceOptionFlags flags = ResourceOptionFlags.None, uint stride = 0) => new()
    {
        SizeInBytes = (int)size, BindFlags = bind, Usage = usage, CpuAccessFlags = cpu,
        OptionFlags = flags, StructureByteStride = (int)stride
    };
    public static ID3D11Buffer CreateBuffer(this ID3D11Device d, BufferDescription b, IntPtr data = default)
    {
        if ((b.OptionFlags & ResourceOptionFlags.BufferStructured) != 0 && GraphicsProfile.Level10(d))
        {
            b.OptionFlags &= ~ResourceOptionFlags.BufferStructured;
            b.StructureByteStride = 0;
        }
        return data == IntPtr.Zero ? new(d, b) : new(d, data, b);
    }
    public static ID3D11ShaderResourceView SceneData(this ID3D11Device d, ID3D11Buffer b, int stride)
    {
        if (!GraphicsProfile.Level10(d)) return new(d, b);
        bool scalar = stride == 108;
        int width = scalar ? 4 : 16;
        if (stride % width != 0) throw new InvalidDataException("Неверный формат данных сцены.");
        return new(d, b, BufferView(b, scalar ? Format.R32_Float : Format.R32G32B32A32_Float, 0,
            (uint)(b.Description.SizeInBytes / width)));
    }
    public static ID3D11Texture2D CreateTexture2D(this ID3D11Device d, Texture2DDescription t) => new(d, t);
    public static ID3D11ShaderResourceView CreateShaderResourceView(this ID3D11Device d, DX.Resource r) => new(d, r);
    public static ID3D11ShaderResourceView CreateShaderResourceView(this ID3D11Device d, DX.Resource r, ShaderResourceViewDescription s) => new(d, r, s);
    public static ShaderResourceViewDescription TextureView(ShaderResourceViewDimension dimension, Format format, int first, int mips) =>
        new() { Format = format, Dimension = dimension, Texture2D = new() { MostDetailedMip = first, MipLevels = mips } };
    public static ShaderResourceViewDescription BufferView(ID3D11Buffer buffer, Format format, int first, uint count) =>
        new() { Format = format, Dimension = ShaderResourceViewDimension.Buffer, Buffer = new() { FirstElement = first, ElementCount = (int)count } };
    public static DepthStencilViewDescription DepthView(DepthStencilViewDimension type, Format format) => new() { Format = format, Dimension = type };
    public static ID3D11DepthStencilView CreateDepthStencilView(this ID3D11Device d, DX.Resource r) => new(d, r);
    public static ID3D11DepthStencilView CreateDepthStencilView(this ID3D11Device d, DX.Resource r, DepthStencilViewDescription s) => new(d, r, s);
    public static ID3D11RenderTargetView CreateRenderTargetView(this ID3D11Device d, DX.Resource r) => new(d, r);

    public static ID3D11RasterizerState CreateRasterizerState(this ID3D11Device d, RasterizerDescription rs) =>
        new(d, new RasterizerStateDescription { CullMode = rs.Cull, FillMode = rs.Fill, IsMultisampleEnabled = rs.MultisampleEnable,
            IsDepthClipEnabled = rs.DepthClipEnable, IsScissorEnabled = rs.ScissorEnable, DepthBias = rs.DepthBias, SlopeScaledDepthBias = rs.SlopeScaledDepthBias });
    public static SamplerStateDescription Sample(DX.Filter filter, TextureAddressMode u, TextureAddressMode v,
        TextureAddressMode w, float bias, int anisotropy, Comparison cmp, float min, float max) =>
        new() { Filter = filter, AddressU = u, AddressV = v, AddressW = w, MipLodBias = bias,
            MaximumAnisotropy = anisotropy, ComparisonFunction = cmp, MinimumLod = min, MaximumLod = max };
    public static ID3D11SamplerState CreateSamplerState(this ID3D11Device d, SamplerStateDescription s) => new(d, s);
    public static BlendStateDescription Alpha()
    {
        var desc = BlendStateDescription.Default();
        desc.RenderTarget[0] = new RenderTargetBlendDescription
        {
            IsBlendEnabled = true, SourceBlend = BlendOption.One, DestinationBlend = BlendOption.InverseSourceAlpha,
            SourceAlphaBlend = BlendOption.One, DestinationAlphaBlend = BlendOption.InverseSourceAlpha,
            BlendOperation = BlendOperation.Add, AlphaBlendOperation = BlendOperation.Add, RenderTargetWriteMask = ColorWriteMaskFlags.All
        };
        return desc;
    }
    public static ID3D11BlendState CreateBlendState(this ID3D11Device d, BlendStateDescription description) => new(d, description);
    public static DepthStencilStateDescription Depth(bool on, bool write)
    {
        var desc = DepthStencilStateDescription.Default();
        desc.IsDepthEnabled = on;
        desc.DepthWriteMask = write ? DepthWriteMask.All : DepthWriteMask.Zero;
        return desc;
    }
    public static ID3D11DepthStencilState CreateDepthStencilState(this ID3D11Device d, DepthStencilStateDescription desc) => new(d, desc);
    public static ID3D11VertexShader CreateVertexShader(this ID3D11Device d, byte[] bytes) => new(d, bytes);
    public static ID3D11PixelShader CreatePixelShader(this ID3D11Device d, byte[] bytes) => new(d, bytes);
    public static ID3D11InputLayout CreateInputLayout(this ID3D11Device d, InputElement[] elements, byte[] signature) =>
        new(d, signature, elements);
}

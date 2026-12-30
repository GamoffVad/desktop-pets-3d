using DX = SharpDX.Direct3D11;
namespace Dvadtsatka;

internal static class DeviceCommands
{
    internal static void IASetVertexBuffer(this ID3D11DeviceContext c, int slot, ID3D11Buffer buffer, uint stride) =>
        c.InputAssembler.SetVertexBuffers(slot, new VertexBufferBinding(buffer, (int)stride, 0));
    internal static void IASetInputLayout(this ID3D11DeviceContext c, ID3D11InputLayout? layout) => c.InputAssembler.InputLayout = layout;
    internal static void IASetPrimitiveTopology(this ID3D11DeviceContext c, PrimitiveTopology topology) => c.InputAssembler.PrimitiveTopology = topology;
    internal static void IASetIndexBuffer(this ID3D11DeviceContext c, ID3D11Buffer buffer, Format format, int offset) =>
        c.InputAssembler.SetIndexBuffer(buffer, format, offset);
    internal static void VSSetConstantBuffers(this ID3D11DeviceContext c, int at, ID3D11Buffer[] buffers) => c.VertexShader.SetConstantBuffers(at, buffers);
    internal static void PSSetConstantBuffers(this ID3D11DeviceContext c, int at, ID3D11Buffer[] buffers) => c.PixelShader.SetConstantBuffers(at, buffers);
    internal static void VSSetShader(this ID3D11DeviceContext c, ID3D11VertexShader? shader) => c.VertexShader.Set(shader);
    internal static void PSSetShader(this ID3D11DeviceContext c, ID3D11PixelShader? shader) => c.PixelShader.Set(shader);
    internal static void PSSetSampler(this ID3D11DeviceContext c, int at, ID3D11SamplerState sampler) => c.PixelShader.SetSampler(at, sampler);
    internal static void PSSetSamplers(this ID3D11DeviceContext c, int at, ID3D11SamplerState[] samplers) => c.PixelShader.SetSamplers(at, samplers);
    internal static void VSSetShaderResource(this ID3D11DeviceContext c, int at, ID3D11ShaderResourceView? v) => c.VertexShader.SetShaderResource(at, v);
    internal static void PSSetShaderResource(this ID3D11DeviceContext c, int at, ID3D11ShaderResourceView? v) => c.PixelShader.SetShaderResource(at, v);
    internal static void VSSetShaderResources(this ID3D11DeviceContext c, int at, ID3D11ShaderResourceView[] v) => c.VertexShader.SetShaderResources(at, v);
    internal static void PSSetShaderResources(this ID3D11DeviceContext c, int at, ID3D11ShaderResourceView[] v) => c.PixelShader.SetShaderResources(at, v);
    internal static void PSUnsetShaderResource(this ID3D11DeviceContext c, int at) => c.PixelShader.SetShaderResource(at, null);
    internal static void OMSetBlendState(this ID3D11DeviceContext c, ID3D11BlendState b) => c.OutputMerger.SetBlendState(b, null, uint.MaxValue);
    internal static void OMSetDepthStencilState(this ID3D11DeviceContext c, ID3D11DepthStencilState b) => c.OutputMerger.SetDepthStencilState(b, 0);
    internal static void OMSetRenderTargets(this ID3D11DeviceContext c, ID3D11RenderTargetView? v, ID3D11DepthStencilView? z = null) =>
        c.OutputMerger.SetTargets(z, v);
    internal static void RSSetViewport(this ID3D11DeviceContext c, int x, int y, int w, int h) => c.Rasterizer.SetViewport(x, y, w, h, 0, 1);
    internal static void RSSetScissorRect(this ID3D11DeviceContext c, int x, int y, int w, int h) => c.Rasterizer.SetScissorRectangle(x, y, x + w, y + h);
    internal static void RSSetState(this ID3D11DeviceContext c, ID3D11RasterizerState state) => c.Rasterizer.State = state;
    internal static void Draw(this ID3D11DeviceContext c, uint count, uint start) => c.Draw((int)count, (int)start);
    internal static void DrawIndexed(this ID3D11DeviceContext c, uint count, uint start, int first) => c.DrawIndexed((int)count, (int)start, first);
    internal static void DrawIndexedInstanced(this ID3D11DeviceContext c, uint count, uint instances, uint start, int first, int index) =>
        c.DrawIndexedInstanced((int)count, (int)instances, (int)start, first, index);
    internal static void DrawInstanced(this ID3D11DeviceContext c, uint count, uint instances, uint start, uint index) =>
        c.DrawInstanced((int)count, (int)instances, (int)start, (int)index);
    internal static void Upload<T>(this ID3D11DeviceContext c, T data, DX.Resource buffer) where T : unmanaged =>
        c.UpdateSubresource(ref data, buffer);
    internal static void Upload<T>(this ID3D11DeviceContext c, T[] data, DX.Resource buffer, int sub = 0, int row = 0,
        int depth = 0, Box? region = null) where T : unmanaged => c.UpdateSubresource(data, buffer, sub, row, depth, region);
    internal static void Upload(this ID3D11DeviceContext c, DX.Resource to, int sub, Box? region, IntPtr data, uint row, uint depth) =>
        c.UpdateSubresource(to, sub, region, data, (int)row, (int)depth);
    // Source and destination order differs between these bindings.
    internal static void CopyToResource(this ID3D11DeviceContext c, DX.Resource dest, DX.Resource src) => c.CopyResource(src, dest);
    internal static void ResolveTo(this ID3D11DeviceContext c, DX.Resource dest, int to, DX.Resource src, int from, Format format) =>
        c.ResolveSubresource(src, from, dest, to, format);
    internal static void CopyToRegion(this ID3D11DeviceContext c, DX.Resource dest, int to, uint x, uint y, uint z, DX.Resource src, int sub, Box box) =>
        c.CopySubresourceRegion(src, sub, box, dest, to, (int)x, (int)y, (int)z);
    internal static SharpDX.Result Map(this ID3D11DeviceContext c, DX.Resource src, int index, MapMode mode, MapFlags flags, out SharpDX.DataBox result)
    {
        result = c.MapSubresource(src, index, mode, flags);
        return new SharpDX.Result(result.DataPointer == IntPtr.Zero ? unchecked((int)0x887A000A) : 0);
    }
    internal static void Unmap(this ID3D11DeviceContext c, DX.Resource src, int index) => c.UnmapSubresource(src, index);
}

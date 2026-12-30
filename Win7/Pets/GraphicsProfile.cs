using SharpDX;
using SharpDX.Direct3D;
using D3DDevice = SharpDX.Direct3D11.Device;
namespace Dvadtsatka;

internal static class GraphicsProfile
{
    [ThreadStatic] private static bool fallback;
    internal static bool Compatible => true;
    internal static bool Software { get => fallback || Environment.GetEnvironmentVariable("PET_GRAPHICS") == "software"; set => fallback = value; }
    internal static (ID3D11Device Device, ID3D11DeviceContext Context, string Name) Open()
    {
        var levels = Environment.GetEnvironmentVariable("PET_D3D_LEVEL") switch
        {
            "10.0" => new[] { FeatureLevel.Level_10_0 },
            "10.1" => new[] { FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 },
            _ => new[] { FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 }
        };
        if (!Software)
        {
            D3DDevice? hardware = null;
            try
            {
                hardware = new D3DDevice(DriverType.Hardware, DeviceCreationFlags.BgraSupport, levels);
                using var dxgi = hardware.QueryInterface<IDXGIDevice>();
                using var adapter = dxgi.Adapter;
                return (hardware, hardware.ImmediateContext, adapter.Description.Description + " (" + hardware.FeatureLevel + ")");
            }
            catch (SharpDXException) { hardware?.Dispose(); }
        }
        Software = true;
        var d = new D3DDevice(DriverType.Warp, DeviceCreationFlags.BgraSupport, levels);
        return (d, d.ImmediateContext, "WARP");
    }
    internal static bool Level10(ID3D11Device device) => device.FeatureLevel < FeatureLevel.Level_11_0;
    internal static uint Samples(ID3D11Device device, uint limit)
    {
        for (int n = (int)limit; n > 1; n /= 2)
            if (device.CheckMultisampleQualityLevels(Format.R16G16B16A16_Float, n) > 0 &&
                device.CheckMultisampleQualityLevels(Format.D32_Float, n) > 0) return (uint)n;
        return 1;
    }
}

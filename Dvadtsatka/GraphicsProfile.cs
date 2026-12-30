using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Dvadtsatka;

internal static class GraphicsProfile
{
    // Each pet has its own drawing thread. A broken driver on one device
    // should not switch the other pets to software rendering.
    [ThreadStatic] private static bool fallback;
    private static readonly string? Mode = Environment.GetEnvironmentVariable("PET_GRAPHICS");
    internal static bool Software { get => fallback || Mode == "software"; set => fallback = value; }
    // The legacy installer payload targets Windows 8 / 8.1 and early Windows 10.
    // PET_GRAPHICS=compat also permits testing its graphics path on a newer PC.
#if NET8_0
    internal static bool Compatible => true;
#else
    internal static bool Compatible => !OperatingSystem.IsWindowsVersionAtLeast(10) || Mode == "compat" || Software;
#endif

    internal static (ID3D11Device Device, ID3D11DeviceContext Context, string Name) Open()
    {
        FeatureLevel[] levels = [FeatureLevel.Level_11_0];
        if (!Software)
        {
            IDXGIAdapter1? pick = null;
            try
            {
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
                {
                    using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
                    var gpu = Environment.GetEnvironmentVariable("PET_GPU") == "saving" ?
                        GpuPreference.MinimumPower : GpuPreference.HighPerformance;
                    factory.EnumAdapterByGpuPreference(0, gpu, out pick);
                }
            }
            catch (SharpGen.Runtime.SharpGenException) { /* default adapter */ }
            using (pick)
            {
                var result = D3D11.D3D11CreateDevice(pick, pick is null ? DriverType.Hardware : DriverType.Unknown,
                    DeviceCreationFlags.BgraSupport, levels, out ID3D11Device? d, out ID3D11DeviceContext? c);
                if (result.Success && d != null && c != null)
                    return (d, c, pick?.Description1.Description ?? "по умолчанию");
                c?.Dispose(); d?.Dispose();
            }
        }
        D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport, levels,
            out ID3D11Device? warp, out ID3D11DeviceContext? context).CheckError();
        Software = true;
        return (warp!, context!, "WARP");
    }

    internal static uint Samples(ID3D11Device device, uint limit)
    {
        for (uint count = limit; count > 1; count /= 2)
            if (device.CheckMultisampleQualityLevels(Format.R16G16B16A16_Float, count) > 0 &&
                device.CheckMultisampleQualityLevels(Format.D32_Float, count) > 0)
                return count;
        return 1;
    }
}

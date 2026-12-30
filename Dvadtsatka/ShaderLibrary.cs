using System.IO;
using Vortice.D3DCompiler;
using Vortice.Direct3D11;

namespace Dvadtsatka;

/// <summary>Release builds have shaders compiled at packaging time.
/// Starting snow should not compile dozens of programs while the pets move.</summary>
internal static class ShaderLibrary
{
    private static readonly Dictionary<string, byte[]> Shaders = Load();
    internal static bool Baked => Shaders.Count > 0;
    private static Dictionary<string, byte[]> Load()
    {
        var result = new Dictionary<string, byte[]>();
        using var stream = typeof(ShaderLibrary).Assembly.GetManifestResourceStream("shaders.bin");
        if (stream == null) return result;
        using var reader = new BinaryReader(stream);
        while (stream.Position < stream.Length)
        {
            string key = reader.ReadString();
            int n = reader.ReadInt32();
            if (n < 4 || n > stream.Length - stream.Position) throw new InvalidDataException(key);
            result.Add(key, reader.ReadBytes(n));
        }
        return result;
    }

    internal static byte[] Get(ID3D11Device device, string name, string entry, string profile, string source)
    {
#if NET35
        string version = GraphicsProfile.Level10(device) ? ".4_0" : ".5_0";
#else
        // A regular developer build can still run from the embedded source files.
        if (!Baked) return Compiler.Compile(source, entry, name + ".hlsl", profile, ShaderFlags.OptimizationLevel3).ToArray();
        const string version = ".5_0";
#endif
        return Shaders[name + "." + entry + version];
    }
}

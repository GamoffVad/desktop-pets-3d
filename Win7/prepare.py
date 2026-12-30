"""Adapt the shared desktop sources to the Windows 7 inbox framework.

The generated sources stay in obj/. No changes are made to the main project.
"""
import sys
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]


def setup(code):
    # 3.5 has no WindowChrome / taskbar progress. The window already contains
    # its own caption, close button, progress meter and mouse drag handler.
    code = code.replace('using System.Threading.Tasks;', '').replace('using System.Windows.Shell;', '')
    code = code.replace('UseLayoutRounding = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);', '')
    code = code.replace('Icon = Look.Picture("icon.png");', '')  # WPF 3.5 uses the embedded .ico
    code = code.replace('SystemParameters.ClientAreaAnimation', 'SystemParameters.MenuAnimation')
    code = code.replace('Directory.EnumerateFileSystemEntries(', 'Directory.GetFileSystemEntries(')
    code = code.replace('Directory.EnumerateFiles(', 'Directory.GetFiles(')
    code = code.replace('Environment.GetFolderPath(Environment.SpecialFolder.Windows)', 'Path.GetDirectoryName(Environment.SystemDirectory)')
    code = code.replace('List<Tuple<string, string>>', 'List<KeyValuePair<string, string>>')
    code = code.replace('Tuple.Create(b, a)', 'new KeyValuePair<string, string>(b, a)')
    code = code.replace('back[i].Item1', 'back[i].Key').replace('back[i].Item2', 'back[i].Value')
    if 'WindowChrome.SetWindowChrome' in code:
        start = code.index('WindowChrome.SetWindowChrome')
        end = code.index('var area = SystemParameters.WorkArea;', start)
        code = code[:start] + 'WindowStyle = WindowStyle.None; ' + code[end:]
    if 'TaskbarItemInfo.ProgressState' in code:
        start = code.index('TaskbarItemInfo.ProgressState')
        end = code.index('TaskbarItemInfo.ProgressValue = 1;', start) + len('TaskbarItemInfo.ProgressValue = 1;')
        code = code[:start] + code[end:]
    code = code.replace('TaskbarItemInfo.ProgressValue = w.Shown;', '')
    code = code.replace('var ease = new CubicEase { EasingMode = EasingMode.EaseOut };', '')
    code = code.replace('EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }', 'DecelerationRatio = .8')
    code = code.replace('EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }', 'DecelerationRatio = .5, AccelerationRatio = .5')
    code = code.replace('EasingFunction = ease', 'DecelerationRatio = .8')
    code = code.replace('if (places.Test is not null && Environment.GetEnvironmentVariable("SETUP_SOFT") is not null) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;', '')
    # BinaryReader in v2 closes the shared input when disposed. Its owner
    # (Box) keeps the stream open while validating and extracting the files.
    code = code.replace('using var r = new BinaryReader(f, Encoding.ASCII, true);', 'var r = new BinaryReader(f, Encoding.ASCII);')
    code = code.replace('using var r = new BinaryReader(f, Encoding.UTF8, true);', 'var r = new BinaryReader(f, Encoding.UTF8);')
    code = code.replace('new BinaryWriter(output, Encoding.ASCII, true)', 'new BinaryWriter(output, Encoding.ASCII)')
    code = code.replace(': a))); return 0;', ': a).ToArray())); return 0;')
    code = code.replace('.Concat(new[] { Remover, List }),', '.Concat(new[] { Remover, List }).ToArray(),')
    code = code.replace('DeleteSubKeyTree(p.Uninstall, false)', 'DeleteSubKeyTree(p.Uninstall)')
    code = code.replace('!names.Contains("Dvadtsatka.dll")',
                        'new [] { "Dvadtsatka.exe.config", "Theraot.Core.dll", "Newtonsoft.Json.dll", "SharpDX.dll", '
                        '"SharpDX.Direct3D11.dll", "SharpDX.DXGI.dll", "Assets/robot.bin", "Assets/feast/feast.bin" }'
                        '.Any(item => !names.Contains(item))')
    return code


def pixels(code):
    """Keep the original bitmap implementation. Win7 has no DirectComposition."""
    i = code.index('    [StructLayout')
    j = code.index('    public bool Read(FeastRenderer')
    k = code.index('        if (geometry != rect', j)
    m = code.index('/// <summary>Snow, the tree', k)
    return code[:i] + '''
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint w, int c);
    private readonly LayeredWindow bitmap;
    private (int X, int Y, int W, int H)? geometry;
    private SnowRect? previous, current, dirty;
    public bool UsesBitmap => true;
    public nint Handle => bitmap.Handle;
    public int W { get; private set; }
    public int H { get; private set; }
    public void Invalidate() => previous = null;
    public SnowSheet(ID3D11Device d, string title) => bitmap = new LayeredWindow(title, clickThrough: true);
    public void Draw(FeastRenderer renderer, Air air, bool front, int w, int h)
    {
        bitmap.Resize(w, h);
        current = air.Active;
        dirty = W == w && H == h && current is { } now && previous is { } old ? old.Union(now).Clip(w, h) : null;
        W = w; H = h;
        renderer.QueuePixels(air, front, dirty);
    }
''' + code[j:k] + '''
    }
    public void Show(bool on) => ShowWindow(Handle, on ? 4 : 0);
    public void SwitchToBitmap() { }
    public void Dispose() { bitmap.Free(); bitmap.Destroy(); }
}

''' + code[m:]


def pets(code):
    code = re.sub(r'^using Vortice\..*?;\s*$', '', code, flags=re.MULTILINE)
    if 'class SnowSheet :' in code:
        code = pixels(code)
    code = re.sub(r'\[GeneratedRegex\((.*?)\)\]\s+(\w+) static partial Regex (\w+)\(\);',
                  r'private static readonly Regex rx\3 = new(\1); \2 static Regex \3() => rx\3;', code)
    code = re.sub(r'\brequired\s+(?=\w)', '', code)
    code = code.replace('System.Numerics.Vector2', 'Vector2')
    # SharpDX uses the same row-vector order and right-handed view matrices.
    code = re.sub(r'\.Translation\b', '.TranslationVector', code)
    for name, old in {
        'CreateLookAt': 'LookAtRH', 'CreateOrthographic': 'OrthoRH',
        'CreatePerspectiveFieldOfView': 'PerspectiveFovRH', 'CreateFromAxisAngle': 'RotationAxis',
        'CreateFromQuaternion': 'RotationQuaternion', 'CreateFromYawPitchRoll': 'RotationYawPitchRoll',
        'CreateTranslation': 'Translation', 'CreateScale': 'Scaling',
        'CreateRotationX': 'RotationX', 'CreateRotationY': 'RotationY', 'CreateRotationZ': 'RotationZ',
    }.items():
        code = code.replace('Matrix4x4.' + name, 'Matrix4x4.' + old)
    code = code.replace('Quaternion.CreateFromAxisAngle', 'Quaternion.RotationAxis')
    code = code.replace('Matrix4x4.Decompose(', 'LegacyMath.Decompose(').replace('Matrix4x4.Invert(', 'LegacyMath.Invert(')
    code = code.replace('Vector3.Transform(', 'LegacyMath.Transform(')
    code = code.replace('Math.Clamp(', 'LegacyMath.Clamp(')
    code = code.replace('float.IsFinite(', 'LegacyMath.Finite(').replace('double.IsFinite(', 'LegacyMath.Finite(')
    code = code.replace('Environment.TickCount64', 'LegacySystem.Ticks').replace('Environment.ProcessPath', 'LegacySystem.Exe')
    code = code.replace('Environment.ProcessId', 'LegacySystem.PID')
    code = code.replace('System.Buffer.MemoryCopy(', 'LegacySystem.MemoryCopy(')
    code = code.replace('SharpGen.Runtime.SharpGenException', 'SharpDX.SharpDXException')
    code = code.replace('Vortice.Direct3D11.', 'SharpDX.Direct3D11.')
    code = code.replace('System.Text.Json.Serialization.JsonIgnore]', 'Newtonsoft.Json.JsonIgnore]')
    code = code.replace('System.Text.Json.Serialization.JsonPropertyName(', 'Newtonsoft.Json.JsonProperty(')
    code = code.replace('using System.Text.Encodings.Web;', '').replace('Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, ', '')
    code = code.replace('using System.Net.Http;', '')
    code = re.sub(r'private static readonly Lazy<HttpClient> web = .*?return c; \}\);', '', code)
    code = code.replace('web.Value.GetByteArrayAsync(new Uri(u, "/favicon.ico"))',
                        'Task.Factory.StartNew(() => LegacySite.Read(new Uri(u, "/favicon.ico"), Most))')
    code = code.replace('HttpRequestException', 'System.Net.WebException')
    code = re.sub(r'private static byte\[\] Zip\(string\? json, params \(string, byte\[\]\)\[\] parts\).*',
                  'private static byte[] Zip(string? json, params (string, byte[])[] parts) => ZipFile.TestArchive(json, parts);', code)
    code = code.replace('count /= 4;\n            parts["lump"]', '''count /= 4;
            System.Buffer.BlockCopy(indices.Source, (int)start * 4, bytes, (int)start * 4, (int)count * 4);
            parts["lump"]''')
    code = code.replace('using System.Text.Json.Nodes;', '')
    code = code.replace('JsonNode.Parse(Story)!', 'Newtonsoft.Json.Linq.JToken.Parse(Story)')
    code = code.replace('Action<JsonNode>', 'Action<Newtonsoft.Json.Linq.JToken>')
    code = code.replace('new JsonArray()', 'new Newtonsoft.Json.Linq.JArray()')
    code = code.replace('new JsonObject()', 'new Newtonsoft.Json.Linq.JObject()')
    code = code.replace('j.ToJsonString()', 'j.ToString(Newtonsoft.Json.Formatting.None)')
    code = code.replace('PixelsPerDip = dpi;', '').replace('TextFormatter.Create(mode)', 'TextFormatter.Create()')
    # WPF 3.5 repeatedly shapes all remaining text on each wrapped line.
    code = code.replace('new TextCharacters(s, i, end - i, look)', 'new TextCharacters(s, i, LegacyExtensions.RunLength(s, i, end), look)')
    if 'private static void Shape(Row r, Hand h)' in code:
        code = code.replace('Shape(r, h);', 'if (same && was.Count == 1 && text.Length == s.Length) KeepPrefix(r, was[0]); Shape(r, h);')
        code = code.replace('int i = 0; TextLineBreak? brk = null;',
                            'int i = r.Lines.Sum(line => line.Length); TextLineBreak? brk = r.Lines.LastOrDefault()?.GetTextLineBreak();')
    code = re.sub(r'TextOptions.SetTextFormattingMode\([^;]+;', '', code)
    code = code.replace('ReadOnlyMemory<byte> Encoding(byte[] b, int at, int n) => new(b, at, n);',
                        'byte[] Encoding(byte[] b, int at, int n) => b.AsSpan(at, n).ToArray();')
    code = re.sub(r'\bReadOnlySpan<(\w+)>', r'\1[]', code)
    code = re.sub(r'\bSpan<(\w+)> (\w+) = stackalloc \1\[', r'\1[] \2 = new \1[', code)
    code = code.replace('Span<float> o)', 'float[] o)')
    code = code.replace('CollectionsMarshal.AsSpan(verts)', 'verts.ToArray()').replace('CollectionsMarshal.AsSpan(index)', 'index.ToArray()')
    code = code.replace('string.Concat(text.AsSpan(0, a), s, text.AsSpan(b))', 'string.Concat(text.Substring(0, a), s, text.Substring(b))')
    code = code.replace('MemoryMarshal.', 'ArrayMemory.')
    code = code.replace('new Span<', 'new NativeBlock<')
    code = code.replace('dxgi.GetAdapter()', 'dxgi.Adapter')
    code = code.replace('Device.CreateShaderResourceView(q)', 'Device.SceneData(q, stride)')
    code = code.replace('Device.CreateShaderResourceView(insts)', 'Device.SceneData(insts, 64)')
    code = code.replace('uint limit = Simple || Adapter == "WARP"', 'uint limit = Simple || GraphicsProfile.Level10(Device) || Adapter == "WARP"')
    code = code.replace('string.Concat(sources.', 'LegacySystem.Join("", sources.')
    for src, dst in {
        'new Texture2DDescription(': 'LegacyD3D.Texture(',
        'new BufferDescription(': 'LegacyD3D.Buffer(',
        'new SamplerDescription(': 'LegacyD3D.Sample(',
        'ComparisonFunction.': 'Comparison.',
        'new SubresourceData((nint)p)': '(nint)p',
        'new ShaderResourceViewDescription(ShaderResourceViewDimension.': 'LegacyD3D.TextureView(ShaderResourceViewDimension.',
        'new ShaderResourceViewDescription(kb,': 'LegacyD3D.BufferView(kb,',
        'new DepthStencilViewDescription(': 'LegacyD3D.DepthView(',
        'new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha)': 'LegacyD3D.Alpha()',
        'BlendDescription.Opaque': 'BlendStateDescription.Default()',
        'DepthStencilDescription.Default': 'LegacyD3D.Depth(true, true)',
        'DepthStencilDescription.DepthRead': 'LegacyD3D.Depth(true, false)',
        'DepthStencilDescription.None': 'LegacyD3D.Depth(false, false)',
        'ResourceOptionFlags.GenerateMips': 'ResourceOptionFlags.GenerateMipMaps',
        'ctx.CopyResource(': 'ctx.CopyToResource(',
        'ctx.CopySubresourceRegion(': 'ctx.CopyToRegion(',
        'ctx.ResolveSubresource(': 'ctx.ResolveTo(',
        'ctx.UpdateSubresource': 'ctx.Upload',
        'new Inst[](in t)': 'new Inst[] { t }',
        'IReadOnlyList<': 'IList<',
        'IReadOnlyDictionary<': 'IDictionary<',
        'IReadOnlyCollection<': 'ICollection<',
        'AppContext.BaseDirectory': 'AppDomain.CurrentDomain.BaseDirectory',
        'Array.Fill(': 'ArrayMemory.Fill(',
        'Random.Shared': 'LegacySystem.Rng',
        'string.Join(': 'LegacySystem.Join(',
        'string.Concat(Enumerable.': 'LegacySystem.Join("", Enumerable.',
        'string.Concat(s.Where(': 'LegacySystem.Join("", s.Where(',
        'Enum.Parse<': 'LegacySystem.Parse<',
        'Enum.GetValues<': 'LegacySystem.Values<',
        'Enum.GetNames<': 'LegacySystem.Names<',
        'args[3..]': 'args.Skip(3).ToArray()',
        'args[2..]': 'args.Skip(2).ToArray()',
        'what[1..]': 'what.Skip(1).ToArray()',
        'm.Half[a..c]': 'm.Half.Skip(a).Take(c - a)',
        'whole[..(whole.Length / 2)]': 'whole.Take(whole.Length / 2).ToArray()',
        'glb[..(glb.Length / 2)]': 'glb.Take(glb.Length / 2).ToArray()',
        'Path.Combine(': 'LegacyExtensions.Combine(',
        'Directory.EnumerateFiles(a, "*" + Pack.Ending, how)': 'LegacyExtensions.FindPacks(a, "*" + Pack.Ending)',
        'Directory.EnumerateFiles(': 'Directory.GetFiles(',
        'Directory.EnumerateFileSystemEntries(': 'Directory.GetFileSystemEntries(',
        'System.IO.File.Move(half, to, true)': 'LegacyExtensions.Move(half, to, true)',
        'File.Move(File_,': 'LegacyExtensions.Move(File_,',
        'File.WriteAllLines(file, log)': 'File.WriteAllLines(file, log.ToArray())',
        'dir, "film.txt"), log)': 'dir, "film.txt"), log.ToArray())',
        's.Read(b)) > 0': 's.Read(b, 0, b.Length)) > 0',
        'f.Flush(true)': 'LegacyExtensions.FlushDisk(f)',
        'SHA256.HashData(': 'LegacyExtensions.HashData(',
        'Convert.ToHexString(': 'LegacyExtensions.Hex(',
        'NativeMemory.AllocZeroed(': 'LegacyExtensions.AllocZeroed(',
        'Words().Matches(low).Select': 'Words().Matches(low).Cast<Match>().Select',
        'Enum.IsDefined(n.Glow)': 'Enum.IsDefined(typeof(Glow), n.Glow)',
        'Enum.IsDefined(n.Every)': 'Enum.IsDefined(typeof(Every), n.Every)',
        'span * (Math.Floor((now - from) / span) + 1)': 'TimeSpan.FromTicks(span.Ticks * (((now - from).Ticks / span.Ticks) + 1))',
        'map.DataPointer == 0': 'map.DataPointer == IntPtr.Zero',
        'source?.Handle ?? 0': 'source?.Handle ?? IntPtr.Zero',
        'ctx.PSSetShaderResource(slot, v)': 'ctx.PSSetShaderResource((int)slot, v)',
        'All(float.IsFinite)': 'All(x => LegacyMath.Finite(x))',
        'UseLayoutRounding = true;': '',
        'TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);': '',
        ', TreatAncestorsAsNonClientArea = false': '',
        'source.DpiChanged += (_, e) => { e.Handled = true; reborn = true; if (!held) Dispatcher.BeginInvoke(Settle); };': '',
        ', null, TextFormattingMode.Ideal, dpi);': ');',
        ', null, Skin.Face(bold) is null ? Ink.Mode(Dpi) : TextFormattingMode.Ideal, Dpi);': ');',
        ', Brushes.White, 1)': ', Brushes.White)',
        ', Skin.Fill(c[4]), 1)': ', Skin.Fill(c[4]))',
        'Effect = new System.Windows.Media.Effects.BlurEffect': 'BitmapEffect = new System.Windows.Media.Effects.BlurBitmapEffect',
        'raw[(at + o)..(at + o + k * st)]': 'raw.AsSpan(at + o, k * st).ToArray()',
    }.items():
        code = code.replace(src, dst)
    code = re.sub(r'Marshal.SizeOf<([^>]+)>\(\)', r'Marshal.SizeOf(typeof(\1))', code)
    code = re.sub(r'var how = new EnumerationOptions \{[^}]+\};', '', code)
    code = re.sub(r'System.Diagnostics.Stopwatch.GetElapsedTime\((\w+)\).TotalMilliseconds', r'LegacyExtensions.ElapsedMs(\1)', code)
    code = code.replace('StringInfo.GetNextTextElementLength(', 'LegacyExtensions.GraphemeLength(')
    code = re.sub(r'Array.Clear\(([\w.]+)\)', r'ArrayMemory.Clear(\1)', code)
    code = re.sub(r'"([^"\n]+)"u8', r'System.Text.Encoding.ASCII.GetBytes("\1")', code)
    # Before CLR 4, System.Type has no == operator. Supply typed equality
    # for the sealed records, including any fields added in their bodies.
    code = re.sub(r'(sealed record (\w+)\b(?:\([^;{}]*?\))?\s*)([;{])',
                  lambda m: m[1] + '{ public bool Equals(' + m[2] +
                  '? other) => RecordFields<' + m[2] + '>.Equal(this, other); ' +
                  'public override int GetHashCode() => RecordFields<' + m[2] +
                  '>.Hash(this); ' + ('}' if m[3] == ';' else ''), code)
    code = code.replace('GPU {adapter.Description1.Description} compatibility=', 'GPU {adapter.Description1.Description} {r.Device.FeatureLevel} compatibility=')
    return code


def probe(code):
    """Run the normal WPF app, pets and desktop layers with hidden test windows."""
    code = pets(code)
    code = code.replace('tray = new Tray(ear.Handle, "Питомцы");', '').replace('Keys(true);', '')
    code = code.replace('ShowWindowAsync(Handle, on ? 4 : 0)', 'ShowWindowAsync(Handle, 0)')
    code = code.replace('ShowWindow(Handle, on ? 4 : 0)', 'ShowWindow(Handle, 0)')
    code = code.replace('Native.FullScreen(win.Handle)', 'false').replace('Native.FullScreen(front.Handle)', 'false')
    return code


if __name__ == '__main__':
    target, output = sys.argv[1:]
    target_dir = Path(output)
    target_dir.mkdir(parents=True, exist_ok=True)
    source, adapt = {'Setup': ('Ustanovshchik', setup), 'Pets': ('Dvadtsatka', pets), 'Probe': ('Dvadtsatka', probe)}[target]
    for path in (root / source).glob('*.cs'):
        if target in ('Pets', 'Probe') and path.name == 'GraphicsProfile.cs':
            continue
        dst = target_dir / path.name
        text = adapt(path.read_text(encoding='utf-8-sig'))
        if not dst.is_file() or dst.read_text(encoding='utf-8') != text:
            dst.write_text(text, encoding='utf-8')

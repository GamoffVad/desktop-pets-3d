using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>The dress of a series: the colours of its menu by day and by night, of its notes and of the fan, how round the corners are, what the surface is made of and the letters.</summary>
internal sealed class Look
{
    public enum Of { Glass, Paper, Plain } public Color[] Day = [], Night = [], Note = []; public Dictionary<Glow, Color> Tints = []; public double Round = 1; public Of Cloth = Of.Plain; public FontFamily? Font; public bool Painted;
    /// <summary>The order in the arrays: panel, edge, card, hover, ink, soft, track, danger, accent, onAccent.</summary>
    internal static readonly string[] Names = ["panel", "edge", "card", "hover", "ink", "soft", "track", "danger", "accent", "onAccent"];
    private Skin Make(Color[] c, Color accent, bool motion) => new(c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], accent, On(accent, c[9]), false, motion) { Look = this };
    public Skin Menu(bool light, bool motion) { var c = light ? Day : Night; return Make(c, c[8], motion); } public Skin Sheet(Glow g, bool motion) => Make(Note, Tints.GetValueOrDefault(g, Note[8]), motion);
    /// <summary>What the notes and the fan wear now: the dress of the series that is on the screen. Null: the glass of the robots.</summary>
    public static Look? Now { get; set; }

    internal static double Clear(Color a, Color b) { static double L(Color c) { static double F(byte v) { double x = v / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); } return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B); } double p = L(a), q = L(b); return (Math.Max(p, q) + .05) / (Math.Min(p, q) + .05); }
    private static Color On(Color back, Color want) => Clear(want, back) >= 4.5 ? want : Clear(Colors.Black, back) > Clear(Colors.White, back) ? Colors.Black : Colors.White;
    /// <summary>Whatever the file says, the words can be read: a colour that is too weak goes towards black or white until it is not.</summary>
    private static Color Strong(Color c, double least, params Color[] on) { for (int i = 0; i <= 20; i++) { if (on.All(b => Clear(c, b) >= least)) return c; var to = Clear(Colors.White, on[0]) > Clear(Colors.Black, on[0]) ? Colors.White : Colors.Black; c = Skin.Mix(c, to, i < 20 ? .16 : 1); } return c; }
    private static Color[] Safe(Color[] c)
    {
        // a middle grey leaves no room for any ink: the panel goes to the nearer end, cards stay on its side
        c = [.. c]; var ink = Clear(Colors.White, c[0]) > Clear(Colors.Black, c[0]) ? Colors.White : Colors.Black; var far = ink == Colors.White ? Colors.Black : Colors.White; for (int i = 0; i < 40 && Clear(ink, c[0]) < 9; i++) c[0] = Skin.Mix(c[0], far, .1); foreach (int k in new[] { 2, 3, 6 }) for (int i = 0; i < 40 && Clear(ink, c[k]) < 8; i++) c[k] = Skin.Mix(c[k], c[0], .15); c[4] = Strong(c[4], 7, c[0], c[2], c[3]); c[5] = Strong(c[5], 4.5, c[0], c[2]); c[7] = Strong(c[7], 4.5, c[0], c[2]); c[8] = Strong(c[8], 3, c[0], c[2]); c[9] = On(c[8], c[9]); return c;
    }

    private static Color? Hex(JsonElement e) => e.ValueKind == JsonValueKind.String && Regex.Match(e.GetString() ?? "", "^#([0-9a-fA-F]{6})$") is { Success: true } m ? Color.FromRgb(Convert.ToByte(m.Groups[1].Value[..2], 16), Convert.ToByte(m.Groups[1].Value[2..4], 16), Convert.ToByte(m.Groups[1].Value[4..], 16)) : null;
    private static Color[] Set(JsonElement e, string name, Color[] or) { var o = (Color[])or.Clone(); if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var s) && s.ValueKind == JsonValueKind.Object) for (int i = 0; i < Names.Length; i++) if (s.TryGetProperty(Names[i], out var c)) o[i] = Hex(c) ?? throw new PackException($"Стиль: цвет {name}.{Names[i]} пишется так: #A1B2C3"); return Safe(o); }
    private static Color C(uint x) => Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x); private static Color[] All(params uint[] x) => [.. x.Select(C)];
    /// <summary>What stands in for everything the file does not say: warm paper by day, a lamp-lit evening at night.</summary>
    private static readonly Color[] PaperDay = All(0xF7EBD3, 0xB98A4A, 0xFFF7E6, 0xF0DCB4, 0x2E2219, 0x6A5340, 0xC9AE82, 0xA8321F, 0x1F5F63, 0xFFFFFF), PaperNight = All(0x1E2A30, 0x8A6632, 0x2A3A40, 0x37494F, 0xFBEFD8, 0xC9B898, 0x55656A, 0xFF8E74, 0xF0B347, 0x241806);
    public static Look Read(JsonElement e)
    {
        string S(string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : ""; var l = new Look { Day = Set(e, "day", PaperDay), Night = Set(e, "night", PaperNight), Note = Set(e, "note", PaperDay), Painted = S("shading") == "painted" };
        l.Cloth = S("surface") switch { "" or "plain" => Of.Plain, "paper" => Of.Paper, "glass" => Of.Glass, var x => throw new PackException($"Стиль: поверхность бывает plain, paper или glass, а не {x}") }; if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("round", out var r) && r.TryGetDouble(out double k) && double.IsFinite(k)) l.Round = Math.Clamp(k, .15, 1.4);
        // only letters that every Windows has; a font of its own in the file would be one more thing that can be broken
        l.Font = S("letters") switch { "" or "plain" => null, "round" => new("Segoe Print, Comic Sans MS, Segoe UI"), "book" => new("Cambria, Georgia, Segoe UI"), "strict" => new("Bahnschrift, Segoe UI"), "hand" => new("Segoe Print, Segoe UI"), "typed" => new("Consolas, Segoe UI"), var x => throw new PackException($"Стиль: буквы бывают plain, round, book, strict, hand или typed, а не {x}") };
        var t = e.ValueKind == JsonValueKind.Object && e.TryGetProperty("tints", out var q) && q.ValueKind == JsonValueKind.Object ? q : default; foreach (var (g, d) in new[] { (Glow.Ice, l.Note[8]), (Glow.Mint, C(0x3C8A55)), (Glow.Amber, C(0xC77A12)), (Glow.Rose, C(0xC2465C)), (Glow.Violet, C(0x7A55B0)), (Glow.White, l.Note[5]) }) l.Tints[g] = Strong(t.ValueKind == JsonValueKind.Object && t.TryGetProperty(g.ToString().ToLowerInvariant(), out var c) ? Hex(c) ?? d : d, 3, l.Note[0], l.Note[2]); return l;
    }
}

/// <summary>One scene of a guest: a motion of the model, or one of the ready ones, with words and signs.</summary>
internal sealed record Act(string Id, string Name, string Clip, float Length, string Say, float SayAt, string Sign, float Weight, bool Walks);
/// <summary>One pet of a series that came from a file.</summary>
internal sealed class Guest
{
    public string Id = "", Name = "", Model = "", MainName = "", MainAct = "", Head = "", Hand = ""; public float Size = 1, Speed = 55; public Color? Accent; public readonly List<Act> Acts = []; public readonly Dictionary<string, string[]> Clips = [], Words = []; public required Pack Pack; private GuestModel? model; private readonly object gate = new();
    /// <summary>Read once and kept as long as a pet of this kind is about.</summary>
    public GuestModel Body { get { lock (gate) return model ??= GuestModel.Load(Pack.Bytes(Model), Size); } } public void Drop() { lock (gate) model = null; }
    public string[] Say(string when) => Words.GetValueOrDefault(when) ?? [];
}

/// <summary>
/// A series of pets in one file (*.pets): a zip with series.json, the models (.glb) and nothing that runs. Names inside the file never become paths on the disk.
/// The file is copied into the folder of the program as it is and read from there.
/// </summary>
internal sealed class Pack
{
    public const string Ending = ".pets"; private const long MostFile = 600L << 20, MostPart = 300L << 20; public string Id = "", Name = "", Author = "", File = ""; public Look Look = null!; public readonly List<Guest> Pets = []; /// <summary>The pictures for the menu, made here from the models.</summary>
    public string Pictures => Path.Combine(Folder, Id);
    public static string Folder => Environment.GetEnvironmentVariable("PET_SERIES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dvadtsatka", "series"); /// <summary>The series that are here now.</summary>
    public static List<Pack> All { get; } = []; /// <summary>Files that could not be read at the start, with the reason.</summary>
    public static readonly List<string> Broken = [];

    public byte[] Bytes(string name)
    {
        try { using var z = ZipFile.OpenRead(File); var e = z.Entries.FirstOrDefault(x => x.FullName.Replace('\\', '/').Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new PackException($"В файле нет {name}"); return Take(e); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { throw new PackException("Файл серии не читается"); }
    }
    /// <summary>Stops at the limit whatever size the zip promises.</summary>
    private static byte[] Take(ZipArchiveEntry e) { if (e.Length > MostPart) throw new PackException($"{e.Name} слишком велик"); using var s = e.Open(); using var m = new MemoryStream(); var b = new byte[1 << 16]; int n; while ((n = s.Read(b)) > 0) { m.Write(b, 0, n); if (m.Length > MostPart) throw new PackException($"{e.Name} слишком велик"); } return m.ToArray(); }

    private static string Word(JsonElement e, string n, int most, bool must = false) { string s = e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? new string([.. v.GetString()!.Where(c => !char.IsControl(c))]).Trim() : ""; if (must && s.Length == 0) throw new PackException($"В описании не хватает «{n}»"); return s.Length > most ? s[..most] : s; }
    private static float Number(JsonElement e, string n, float or, float lo, float hi) => e.TryGetProperty(n, out var v) && v.TryGetSingle(out float f) && float.IsFinite(f) ? Math.Clamp(f, lo, hi) : or;
    private static string[] Words(JsonElement v, int most) => v.ValueKind == JsonValueKind.String ? [v.GetString()!] : v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Take(12).Select(s => s.Length > most ? s[..most] : s)] : [];
    private static string Key(string s) => Regex.IsMatch(s, "^[a-z0-9][a-z0-9-]{1,30}$") ? s : throw new PackException($"Имя «{s}» пишется маленькими латинскими буквами, цифрами и чёрточкой");

    /// <summary>Reads the description; deep: the models are looked through too.</summary>
    public static Pack Read(string file, bool deep)
    {
        try
        {
            if (new FileInfo(file).Length > MostFile) throw new PackException("Файл серии больше 600 МБ"); var p = new Pack { File = file }; using (var z = ZipFile.OpenRead(file)) { if (z.Entries.Count > 500) throw new PackException("В файле слишком много частей"); }
            using var doc = JsonDocument.Parse(p.Bytes("series.json"), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 24 }); var r = doc.RootElement; int form = r.TryGetProperty("format", out var f) && f.TryGetInt32(out int q) ? q : 0; if (form != 1) throw new PackException(form > 1 ? "Эта серия сделана для более новой версии программы" : "В описании не хватает «format»: 1");
            p.Id = Key(Word(r, "id", 40, true)); if (p.Id is "robots" or "robot" or "navigator" or "rover" or "painted" or "duo") throw new PackException($"Имя «{p.Id}» занято"); p.Name = Word(r, "name", 40, true); p.Author = Word(r, "author", 60); p.Look = Look.Read(r.TryGetProperty("style", out var st) ? st : default);
            var pets = r.TryGetProperty("pets", out var pl) && pl.ValueKind == JsonValueKind.Array ? pl.EnumerateArray().ToArray() : []; if (pets.Length is < 1 or > 12) throw new PackException("В серии должно быть от 1 до 12 питомцев");
            foreach (var e in pets)
            {
                var g = new Guest { Pack = p, Id = p.Id + "." + Key(Word(e, "id", 40, true)), Name = Word(e, "name", 24, true), Model = Word(e, "model", 200, true).Replace('\\', '/'), Size = Number(e, "size", 1, .4f, 1.25f), Speed = Number(e, "speed", 55, 15, 220), Head = Word(e, "head", 80), Hand = Word(e, "hand", 80) }; if (p.Pets.Any(x => x.Id == g.Id)) throw new PackException($"Два питомца с именем {g.Id}"); if (e.TryGetProperty("accent", out var ac) && ac.ValueKind == JsonValueKind.String && Regex.IsMatch(ac.GetString()!, "^#[0-9a-fA-F]{6}$")) g.Accent = (Color)ColorConverter.ConvertFromString(ac.GetString()!);
                if (e.TryGetProperty("clips", out var cl) && cl.ValueKind == JsonValueKind.Object) foreach (var c in cl.EnumerateObject()) g.Clips[c.Name] = Words(c.Value, 100); if (e.TryGetProperty("words", out var wo) && wo.ValueKind == JsonValueKind.Object) foreach (var w in wo.EnumerateObject()) g.Words[w.Name] = Words(w.Value, 40);
                if (e.TryGetProperty("scenes", out var sc) && sc.ValueKind == JsonValueKind.Array) foreach (var s in sc.EnumerateArray().Take(40)) { var a = new Act(Key(Word(s, "id", 30, true)), Word(s, "name", 16, true), Word(s, "clip", 100), Number(s, "seconds", 0, .5f, 30), Word(s, "say", 40), Number(s, "sayAt", .3f, 0, 30), Word(s, "sign", 12), Number(s, "weight", 1, 0, 10), false); if (g.Acts.Any(x => x.Id == a.Id)) throw new PackException($"{g.Name}: две сценки с именем {a.Id}"); g.Acts.Add(a); }
                if (g.Acts.Count == 0) g.Acts.AddRange([new("hop", "Прыжок", "", 1.6f, "", 0, "star", 1, false), new("twirl", "Поворот", "", 2, "", 0, "note", 1, false), new("nod", "Кивок", "", 1.8f, "", 0, "", 1, false)]);
                if (e.TryGetProperty("main", out var ma) && ma.ValueKind == JsonValueKind.Object) { g.MainName = Word(ma, "name", 18); g.MainAct = Word(ma, "scene", 30); } if (g.Acts.All(a => a.Id != g.MainAct)) g.MainAct = g.Acts[0].Id; if (g.MainName.Length == 0) g.MainName = g.Acts.First(a => a.Id == g.MainAct).Name;
                if (deep) try { var m = g.Body; foreach (var (k, names) in g.Clips) foreach (var n in names) if (!m.Moves.ContainsKey(n)) throw new PackException($"в модели нет движения {n}, есть: {string.Join(", ", m.Moves.Keys.Take(12))}"); foreach (var a in g.Acts) if (a.Clip.Length > 0 && !m.Moves.ContainsKey(a.Clip) && !GuestBrain.Ready(a.Clip)) throw new PackException($"в модели нет движения {a.Clip}"); foreach (var b in new[] { g.Head, g.Hand }) if (b.Length > 0 && m.Node(b) < 0) throw new PackException($"в модели нет кости {b}"); foreach (var i in m.Images) Sizes(i); } catch (PackException x) { throw new PackException($"{g.Name}: {x.Message}"); }
                p.Pets.Add(g);
            }
            return p;
        }
        catch (PackException) { throw; } catch (JsonException) { throw new PackException("Описание серии (series.json) написано с ошибкой"); } catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or FormatException) { throw new PackException("Это не файл серии питомцев, или он повреждён"); }
    }
    private static void Sizes(byte[] b) { try { using var m = new MemoryStream(b); var d = System.Windows.Media.Imaging.BitmapDecoder.Create(m, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation | System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile, System.Windows.Media.Imaging.BitmapCacheOption.None); var f = d.Frames[0]; if (f.PixelWidth > 8192 || f.PixelHeight > 8192) throw new PackException("текстура больше 8192 точек"); } catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException or OverflowException or System.Runtime.InteropServices.COMException) { throw new PackException("текстура не читается, нужны PNG или JPEG"); } }

    // ---- what is here
    /// <summary>At the start: everything in the folder. A broken file is passed over and named.</summary>
    public static void Begin() { All.Clear(); Broken.Clear(); try { if (Directory.Exists(Folder)) foreach (var f in Directory.EnumerateFiles(Folder, "*" + Ending).Order()) try { var p = Read(f, false); if (All.All(x => x.Id != p.Id)) All.Add(p); } catch (PackException e) { Broken.Add($"{Path.GetFileName(f)}: {e.Message}"); } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Broken.Add(e.Message); } Series.Again(); }
    /// <summary>Looks a file through, copies it and makes its pictures. Runs aside; the list changes in Accept. A series with the same name is replaced.</summary>
    public static Pack Bring(string file)
    {
        var p = Read(file, true); Directory.CreateDirectory(Folder); string to = Path.Combine(Folder, p.Id + Ending); try { if (!Path.GetFullPath(file).Equals(Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase)) { string half = to + ".new"; System.IO.File.Copy(file, half, true); System.IO.File.SetAttributes(half, FileAttributes.Normal); System.IO.File.Move(half, to, true); } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new PackException("Не удалось сохранить файл серии"); }
        p.File = to; foreach (var g in p.Pets) { GuestThumbs.Make(g, Path.Combine(p.Pictures, g.Id)); g.Drop(); } return p;
    }
    public static void Accept(Pack p) { int i = All.FindIndex(x => x.Id == p.Id); if (i >= 0) All[i] = p; else All.Add(p); Series.Again(); }
    /// <summary>Takes away the copy and the pictures made here, nothing else. The file the person brought stays where it was.</summary>
    public static bool Remove(Pack p)
    {
        All.Remove(p); Series.Again(); if (Look.Now == p.Look) Look.Now = null; try { string f = Path.Combine(Folder, p.Id + Ending); if (System.IO.File.Exists(f)) System.IO.File.Delete(f); if (Directory.Exists(p.Pictures)) foreach (var g in p.Pets) { string d = Path.Combine(p.Pictures, g.Id); if (!Directory.Exists(d)) continue; foreach (var x in Directory.EnumerateFiles(d, "*.png")) System.IO.File.Delete(x); if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } if (Directory.Exists(p.Pictures) && !Directory.EnumerateFileSystemEntries(p.Pictures).Any()) Directory.Delete(p.Pictures); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    public static Guest? Find(string kind) => All.SelectMany(p => p.Pets).FirstOrDefault(g => g.Id == kind); public static Look? LookOf(string kind) => Find(kind)?.Pack.Look;
}

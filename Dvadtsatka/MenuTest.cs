using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--menu folder": paints every page of the menu in every theme into pictures and checks places, texts and the way of the arrows, without a window.</summary>
internal static class MenuTest
{
    private sealed class Stub(string kind, bool two = false) : IMenuHost
    {
        public IReadOnlyList<Series> Families => two ? [.. Series.All, new("test", "Вторая серия", false, ["rover", "robot"])] : Series.All;
        private readonly Kind k = Dvadtsatka.Kind.All.FirstOrDefault(x => x.Id == kind) ?? Dvadtsatka.Kind.All[0]; private readonly HashSet<string> here = ["robot", "navigator", "rover"]; private readonly bool[] on = [true, true, false, false, true, false, true, true, true, true, false, true, true, true]; public int Volume { get; set; } = 60; public int Snow { get; set; } = 1; public bool Festive => two; public int FavCount => 5; public void AddSeries() => Said = "series"; public void OpenFavs() => Said = "favs"; public int NoteCount => 12; public NoteSettings Notes { get; } = new(); public void NewNote() => Said = "note"; public void OpenNotes() => Said = "notes"; public void NewBirthday() => Said = "birthday"; public string? Birthday => two ? "Маша" : null; public bool Taken(int n) => n == 1; public bool Held; public void HoldKeys(bool h) => Held = h; public void SetKey(int n, int k) { if (n == 0) Notes.KeyNew = k; else Notes.KeyClip = k; } public IReadOnlyList<(string Id, string Name)> Duets => Company.Menu(kind, here.Contains); public void PlayDuet(string id) => Said = "duo " + id;
        public string Kind => kind; public Mood Mood { get; set; } = Mood.Calm; public string MainTitle => k.MainTitle; public Geometry MainSign => k.MainSign; public double Size { get; set; } = 330; public IReadOnlyList<(string Id, string Name)> Scenes => k.Scenes; public IReadOnlyList<(string Kind, string Name)> Pets => [.. Dvadtsatka.Kind.All.Select(x => (x.Id, x.Name))];
        public string Said = ""; public void Main() => Said = "main"; public void Come() => Said = "come"; public void Play(string id) => Said = id; public bool Here(string x) => here.Contains(x); public void Call(string x, bool h) { if (h) here.Add(x); else here.Remove(x); } public bool this[Option o] { get => on[(int)o]; set => on[(int)o] = value; } public bool Hidden { get; set; } public void HideAll(bool hide) => Said = "hide"; public void Quit() => Said = "quit"; public void Kept() { }
    }
    /// <summary>All pages of the menu of one kind, by night and by day.</summary>
    internal static void Pictures(string dir, string kind)
    {
        foreach (bool light in new[] { false, true })
        {
            var all = new List<BitmapSource>(); int pages = 99; for (int p = 0; p < Math.Min(pages, 9); p++) { var m = new PetMenu(new Stub(kind), Skin.For(kind, light, false, true), new(0, 0, 1720, 680), new(1300, 300, 150, 190), 1.25); m.Measure(new(m.Width, m.Height)); m.Arrange(new(0, 0, m.Width, m.Height)); pages = m.Pages.Count; for (int i = 0; i < 90; i++) m.Step(1 / 60.0); if (p > 0) m.Go(p); for (int i = 0; i < 90; i++) m.Step(1 / 60.0); all.Add(NoteCheck.Shot(m, 1.25)); }
            NoteCheck.Sheet_(Path.Combine(dir, "menu_" + (light ? "day" : "night") + ".png"), false, 1.25, 1900, [.. all]);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint SendMessage(nint w, uint m, nint a, nint b);
    public static int Run(string dir)
    {
        Directory.CreateDirectory(dir); int bad = 0; using var log = new StreamWriter(Path.Combine(dir, "menu.txt")); void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); if (!ok) bad++; }
        PetMenu New(IMenuHost h, bool light, double k, Rect? area = null, Rect? pet = null, bool contrast = false, bool motion = true) { var m = new PetMenu(h, Skin.For(h.Kind, light, contrast, motion), area ?? new(0, 0, 1720, 680), pet ?? new(1300, 300, 150, 190), k); m.Measure(new(m.Width, m.Height)); m.Arrange(new(0, 0, m.Width, m.Height)); return m; }
        RenderTargetBitmap Shot(PetMenu m, double k) { m.UpdateLayout(); var t = new RenderTargetBitmap((int)Math.Ceiling(m.Width * k), (int)Math.Ceiling(m.Height * k), 96 * k, 96 * k, PixelFormats.Pbgra32); t.Render(m); return t; } void Settle(PetMenu m) { for (int i = 0; i < 90; i++) m.Step(1 / 60.0); }
        void Save(string name, Color back, params BitmapSource[] all) { double w = all.Sum(b => b.PixelWidth), h = all.Max(b => b.PixelHeight); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(new SolidColorBrush(back), null, new(0, 0, w, h)); double x = 0; foreach (var b in all) { d.DrawImage(b, new(x, 0, b.PixelWidth, b.PixelHeight)); x += b.PixelWidth; } } var t = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); t.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using var f = File.Create(Path.Combine(dir, name + ".png")); e.Save(f); }

        foreach (var kind in Kind.All) foreach (var (name, light, contrast, k) in new[] { ("dark", false, false, 1.5), ("light", true, false, 1.5), ("contrast", false, true, 1.0), ("small", false, false, 1.0) })
        {
            var all = new List<BitmapSource>(); for (int p = 0; p < 6; p++) { var m = New(new Stub(kind.Id), light, k, contrast: contrast); Settle(m); if (p > 0) m.Go(p); Settle(m); all.Add(Shot(m, k)); } Save($"menu_{kind.Id}_{name}", light ? Color.FromRgb(120, 150, 175) : Color.FromRgb(70, 92, 110), [.. all]);
        }
        // two series: the list, the pets of each, the way back, and the colours of the painted one
        foreach (bool light in new[] { false, true })
        {
            var all = new List<BitmapSource>(); var skin = Skin.For("painted", light, false, true); foreach (int p in new[] { 0, 3, 6, 7 }) { var m = new PetMenu(new Stub("robot", true), skin, new(0, 0, 1720, 680), new(1300, 300, 150, 190), 1.5); m.Measure(new(m.Width, m.Height)); m.Arrange(new(0, 0, m.Width, m.Height)); Settle(m); if (p > 0) m.Go(p); Settle(m); all.Add(Shot(m, 1.5)); } Save("menu_series_" + (light ? "light" : "dark"), light ? Color.FromRgb(120, 150, 175) : Color.FromRgb(70, 92, 110), [.. all]);
            static double L(Color c) { static double F(byte b) { double x = b / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); } return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B); } static double Clear(Color a, Color b) { double x = L(a), y = L(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
            double worst = new[] { Clear(skin.Ink, skin.Card), Clear(skin.Soft, skin.Card), Clear(skin.Ink, skin.Hover), Clear(skin.OnAccent, skin.Accent), Clear(skin.Danger, skin.Panel) }.Min(); Say(worst >= 4.5, $"painted colours, {(light ? "light" : "dark")}: the weakest text has contrast {worst:0.0}");
        }
        { var h = new Stub("robot", true); var m = New(h, false, 1); Say(m.Pages.Count == 9, $"two series: {m.Pages.Count} pages"); m.Go(3); Settle(m); m.Pages[3].Items.ElementAt(2).P.Press(); Settle(m); Say(m.Page == 7, $"the second series opens page {m.Page}"); m.Pages[7].Items.ElementAt(1).P.Press(); Say(h.Pets.Count(p => h.Here(p.Kind)) == 2, "a pet of the series is sent away"); m.Pages[7].Items.First().P.Press(); Settle(m); Say(m.Page == 3, "and back to the list of series"); Say(New(new Stub("robot"), false, 1).Pages.Count == 7, "one series: no extra step"); }
        { var all = new List<BitmapSource>(); var m = New(new Stub("robot"), false, 1); foreach (int n in new[] { 2, 3, 3, 40 }) { for (int i = 0; i < n; i++) m.Step(1 / 60.0); all.Add(Shot(m, 1)); } m.Go(1); foreach (int n in new[] { 2, 3, 4, 40 }) { for (int i = 0; i < n; i++) m.Step(1 / 60.0); all.Add(Shot(m, 1)); } Save("menu_motion", Color.FromRgb(70, 92, 110), [.. all]); }
        // windows made at the same moment: each must hear its own clicks and nobody else's
        { var w = Enumerable.Range(0, 12).Select(i => new LayeredWindow("test " + i)).ToArray(); var heard = new List<int>[w.Length]; for (int i = 0; i < w.Length; i++) { int me = i; heard[i] = []; w[i].On = (m, a, _) => { if (m != 0x0205) return false; heard[me].Add((int)a); return true; }; } for (int i = 0; i < w.Length; i++) SendMessage(w[i].Handle, 0x0205, i, 0); Say(heard.Select((h, i) => h.Count == 1 && h[0] == i).All(x => x), $"{w.Length} windows made at once, each hears its own click: {string.Join(' ', heard.Select(h => h.Count))}"); foreach (var x in w) { x.Destroy(); x.Free(); } }
        // what is offered follows from who is here
        foreach (var (who, kind, n) in new[] { ("robot navigator rover", "robot", 21), ("robot navigator rover", "navigator", 22), ("robot navigator rover", "rover", 20), ("robot navigator", "robot", 11), ("robot rover", "rover", 9), ("navigator rover", "navigator", 10), ("rover", "rover", 3), ("robot navigator", "rover", 11) }) { var l = Company.Menu(kind, x => who.Split(' ').Contains(x)); Say(l.Count == n, $"on the screen {who}, menu of {kind}: {l.Count} common scenes"); }
        // nothing overlaps or leaves the panel, whatever the page
        foreach (var kind in Kind.All) { var m = New(new Stub(kind.Id), false, 1); foreach (var (p, n) in m.Pages.Select((p, n) => (p, n))) { var r = p.Items.Select(i => i.R).ToList(); Say(r.All(a => a.Left >= PetMenu.Pad - .1 && a.Right <= PetMenu.Wide - PetMenu.Pad + .1 && a.Bottom <= p.Tall - PetMenu.Pad + 3 && a.Top >= PetMenu.Pad - 3), $"{kind.Id}, page {n}: {r.Count} things inside {p.Tall:0}"); Say(!r.Where((a, i) => r.Skip(i + 1).Any(b => { var c = Rect.Intersect(a, b); return !c.IsEmpty && c.Width > .1 && c.Height > .1; })).Any(), $"{kind.Id}, page {n}: nothing overlaps"); } }
        // every thing can be reached with the arrows
        foreach (var kind in Kind.All) { var m = New(new Stub(kind.Id), false, 1); foreach (var (p, n) in m.Pages.Select((p, n) => (p, n))) { var l = p.Items.ToList(); var seen = new HashSet<Part> { l[0].P }; var go = new Queue<Part>(seen); while (go.TryDequeue(out var a)) { var r = l.First(i => i.P == a).R; foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down }) if (PetMenu.Near(l, r, key) is { } b && seen.Add(b)) go.Enqueue(b); } Say(seen.Count == l.Count, $"{kind.Id}, page {n}: arrows reach {seen.Count} of {l.Count}"); } }
        // whole on the screen and never over the pet, wherever the pet stands
        int places = 0, over = 0, outside = 0; var rnd = new Random(1); foreach (var area in new[] { new Rect(0, 0, 3440, 1392), new Rect(0, 0, 1920, 1040), new Rect(-1536, 0, 1536, 824), new Rect(0, 48, 1366, 720) }) for (int i = 0; i < 60; i++) { double w = rnd.Next(80, 330), h = w * 1.25; var pet = new Rect(area.Left + rnd.NextDouble() * (area.Width - w), area.Top + rnd.NextDouble() * Math.Max(0, area.Height - h), w, h); var m = New(new Stub("robot"), false, 1, area, pet); places++; foreach (var p in m.Pages) { var r = new Rect(m.Origin.X + PetMenu.Air, m.Origin.Y + p.Top, PetMenu.Wide, p.Tall); if (r.Left < area.Left || r.Right > area.Right || r.Top < area.Top - .1 || r.Bottom > area.Bottom + .1 && p.Tall < area.Height - 16) outside++; if (r.IntersectsWith(pet)) over++; } }
        Say(outside == 0, $"{places} places on four screens: outside the screen {outside}"); Say(over == 0, $"covers the pet {over}");
        // no motion when Windows asks for none: two frames and everything stands
        { var m = New(new Stub("robot"), false, 1, motion: false); m.Step(.016); m.Step(.016); m.Go(2); m.Step(.016); m.Step(.016); Say(!m.Step(.016), "without animations the menu is at rest after two frames"); }
        // does it come to rest at all? An idle menu must cost nothing
        { var m = New(new Stub("robot"), false, 1); int n = 0; while (m.Step(1 / 60.0) && n < 400) n++; Say(n < 90, $"opened and at rest after {n} frames"); m.Go(3); n = 0; while (m.Step(1 / 60.0) && n < 400) n++; Say(n < 90, $"page turned and at rest after {n} frames"); }
        return bad;
    }
}

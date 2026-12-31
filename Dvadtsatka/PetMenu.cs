using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Dvadtsatka;

internal enum Option { Follow, Typing, Wander, Top, Autostart, Together, NoteSound, NoteEarly, NoteQuiet, Spheres, Sounds, BirthEarly, BirthFeast }

/// <summary>What the menu needs to know about the pet it was opened for.</summary>
internal interface IMenuHost
{
    string Kind { get; } Mood Mood { get; set; } string MainTitle { get; } Geometry MainSign { get; } void Main(); void Come(); double Size { get; set; }
    IReadOnlyList<(string Id, string Name)> Scenes { get; } void Play(string id); IReadOnlyList<(string Id, string Name)> Duets { get; } void PlayDuet(string id); IReadOnlyList<(string Kind, string Name)> Pets { get; } /// <summary>The pets by series. With one series its pets are shown at once.</summary>
    IReadOnlyList<Series> Families { get; } bool Here(string kind); void Call(string kind, bool here);
    bool this[Option o] { get; set; } bool Hidden { get; } void HideAll(bool hide); void Quit(); void Kept();
    /// <summary>Loudness 0..100; snow between the scenes 0 none, 1 a little, 2 much; is it the time of the New Year now.</summary>
    int Volume { get; set; } int Snow { get; set; } bool Festive { get; }
    void AddSeries(); int FavCount { get; } void OpenFavs(); int NoteCount { get; } NoteSettings Notes { get; } void NewNote(); void OpenNotes(); /* a card for a birthday; whose it is today, null when nobody's */ void NewBirthday(); string? Birthday { get; } /// <summary>The shortcuts: 0 a new note, 1 from the clipboard. HoldKeys: they sleep while a new one is being chosen.</summary>
    bool Taken(int which); void SetKey(int which, int key); void HoldKeys(bool hold);
}

/// <summary>One page of the menu: things at fixed places.</summary>
internal sealed class Sheet : FrameworkElement
{
    private readonly List<(Part P, Rect R)> items = []; public double Tall; public double Top; public IEnumerable<(Part P, Rect R)> Items => items;
    public T Put<T>(T p, double x, double y, double w, double h) where T : Part { items.Add((p, new(x, y, w, h))); AddVisualChild(p); AddLogicalChild(p); return p; }
    protected override int VisualChildrenCount => items.Count; protected override Visual GetVisualChild(int i) => items[i].P;
    protected override Size MeasureOverride(Size s) { foreach (var (p, r) in items) p.Measure(r.Size); return new(PetMenu.Wide, Tall); } protected override Size ArrangeOverride(Size s) { foreach (var (p, r) in items) p.Arrange(r); return s; }
    protected override AutomationPeer OnCreateAutomationPeer() => new Shell(this);
    /// <summary>Only holds other things: a screen reader walks through it, and past a page that is not shown.</summary>
    internal sealed class Shell(FrameworkElement e) : FrameworkElementAutomationPeer(e)
    {
        protected override bool IsControlElementCore() => false; protected override bool IsContentElementCore() => false; protected override List<AutomationPeer> GetChildrenCore() => Owner.Visibility == Visibility.Visible ? base.GetChildrenCore() ?? [] : [];
    }
}

/// <summary>The menu of the pets. Nothing in it is a control of Windows: the window is one transparent picture, everything on it is painted by the parts in MenuParts.cs.</summary>
internal sealed class PetMenu : FrameworkElement, IDesk
{
    internal const double Wide = 300, Pad = 10, Air = 24, Inner = Wide - 2 * Pad, Gap = 6;
    private readonly IMenuHost host; private readonly Holder view; private readonly Sheet[] pages; private readonly double dpi; private HwndSource? source; private readonly ScaleTransform grow = new(.94, .94); private readonly TranslateTransform[] slide;
    private int page, before = -1; private double turn = 1, open, tall, top; private bool closing, ticking; private TimeSpan last; private readonly List<Part> parts = []; private readonly Dictionary<string, BitmapSource?> cache = []; private Point mouse; private readonly bool right;
    public Skin Skin { get; } public bool Keys { get; private set; } public event Action? Closed; internal int Page => page; internal IReadOnlyList<Sheet> Pages => pages; internal double WindowHeight { get; private set; } internal nint Handle => source?.Handle ?? 0;
    /// <summary>The edges of the panel on the screen, in pixels: the pet stands beside it.</summary>
    internal (double L, double R, bool PetOnLeft) Panel { get; private set; }

    /// <summary>area and pet are in units of 1/96 inch, as everything here.</summary>
    internal PetMenu(IMenuHost h, Skin skin, Rect area, Rect pet, double scale)
    {
        host = h; Skin = skin; dpi = scale; Focusable = true; FocusVisualStyle = null; UseLayoutRounding = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);
        pages = [Root(), Scenes(), Settings(), Pets(), Notes(), .. host.Duets.Count > 0 ? new[] { Common() } : [], .. host.Families.Count > 1 ? host.Families.Select(f => Cards(f.Name, f.Pets, 3)) : [], Moods()]; slide = [.. pages.Select(_ => new TranslateTransform())]; view = new Holder(pages) { Bow = Bow - 1 }; AddVisualChild(view); AddLogicalChild(view); for (int i = 0; i < pages.Length; i++) { pages[i].RenderTransform = slide[i]; pages[i].Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed; }
        // beside the pet, on the side with more room, level with it, always whole on the screen
        right = area.Right - pet.Right >= pet.Left - area.Left; double x = right ? pet.Right + 6 : pet.Left - 6 - Wide; x = Math.Clamp(x, area.Left + 8, Math.Max(area.Left + 8, area.Right - Wide - 8)); double mid = pet.Top + pet.Height * .5, first = double.MaxValue, end = double.MinValue;
        foreach (var p in pages) { p.Top = Math.Clamp(mid - p.Tall * .5, area.Top + 8, Math.Max(area.Top + 8, area.Bottom - p.Tall - 8)); first = Math.Min(first, p.Top); end = Math.Max(end, p.Top + p.Tall); }
        Origin = new(x - Air, first - Air); foreach (var p in pages) p.Top -= Origin.Y; WindowHeight = end - first + 2 * Air; Width = Wide + 2 * Air; Height = WindowHeight; tall = pages[0].Tall; top = pages[0].Top; Panel = (x * scale, (x + Wide) * scale, right); view.RenderTransform = Transform.Identity;
        grow.CenterX = right ? Air : Air + Wide; grow.CenterY = Math.Clamp(mid - Origin.Y, top, top + tall); RenderTransform = grow; Opacity = 0;
    }
    internal Point Origin { get; private set; }

    // ---- pages
    private Sheet Root()
    {
        var s = new Sheet(); double y = Pad, w = (Inner - 3 * Gap) / 4, half = (Inner - Gap) / 2; var faces = Cells($"{host.Kind}/moods", 4, 1, 4); int i = 0;
        foreach (var (t, v) in new[] { ("Скучно", Mood.Bored), ("Спокойно", Mood.Calm), ("Радостно", Mood.Happy), ("Сонно", Mood.Sleepy) }) { s.Put(Add(new FaceTile(this, t, faces?[i], () => host.Mood == v) { Do = () => host.Mood = v }), Pad + i * (w + Gap), y, w, 74); i++; } y += 74 + Gap;
        s.Put(Add(new ActButton(this, host.MainTitle, host.MainSign, main: true) { Do = () => { Close(); host.Main(); } }), Pad, y, half, 34); s.Put(Add(new ActButton(this, "Иди ко мне", Signs.Come) { Do = () => { Close(); host.Come(); } }), Pad + half + Gap, y, half, 34); y += 34 + Gap;
        s.Put(Add(new ActButton(this, "Новая заметка", Signs.Note, slim: true) { Do = () => { Close(); host.NewNote(); } }), Pad, y, half, 32); s.Put(Add(new LinkRow(this, "Заметки", host.NoteCount > 0 ? host.NoteCount.ToString() : null) { Do = () => { Close(); host.OpenNotes(); } }), Pad + half + Gap, y, half, 32); y += 32 + Gap;
        s.Put(Add(new SizeBar(this, () => host.Size, v => host.Size = v)), Pad, y, Inner, 46); y += 46 + Gap; if (host.Birthday is { } who) { s.Put(Add(new ActButton(this, who.Length > 0 ? "Праздник: " + who : "Праздник с тортом", Signs.Cake) { Do = () => { Close(); host.PlayDuet(nameof(Duo.Party)); } }), Pad, y, Inner, 34); y += 34 + Gap; } if (host.Festive) { s.Put(Add(new ActButton(this, "Встретить Новый год", Signs.Star) { Do = () => { Close(); host.PlayDuet(nameof(Duo.Feast)); } }), Pad, y, Inner, 34); y += 34 + Gap; }
        s.Put(Add(new LinkRow(this, "Питомцы", null, () => Heads(host.Pets.Where(p => host.Here(p.Kind)).Select(p => p.Kind))) { Do = () => Go(3) }, 3), Pad, y, Inner, 34); y += 34 + Gap; if (host.Duets.Count > 0) { s.Put(Add(new LinkRow(this, "Вместе", host.Duets.Count.ToString()) { Do = () => Go(5) }, 5), Pad, y, Inner, 32); y += 32 + Gap; }
        s.Put(Add(new LinkRow(this, "Любимое", host.FavCount > 0 ? host.FavCount.ToString() : null) { Do = () => { Close(); host.OpenFavs(); } }), Pad, y, half, 32); s.Put(Add(new LinkRow(this, "Сценки", host.Scenes.Count.ToString()) { Do = () => Go(1) }, 1), Pad + half + Gap, y, half, 32); y += 32 + Gap; s.Put(Add(new LinkRow(this, "Настройки", null) { Do = () => Go(2) }, 2), Pad, y, Inner, 32); y += 32 + Gap;
        s.Put(Add(new ActButton(this, host.Hidden ? "Показать" : "Скрыть в трей", host.Hidden ? Signs.Show : Signs.Hide, quiet: true) { Do = () => { Close(); host.HideAll(!host.Hidden); } }), Pad, y, half, 30); s.Put(Add(new ActButton(this, "Выйти", Signs.Exit, quiet: true, danger: true) { Do = () => { Close(); host.Quit(); } }), Pad + half + Gap, y, half, 30); s.Tall = y + 30 + Pad - 2; return s;
    }
    private int First => host.Duets.Count > 0 ? 6 : 5; /* the page of the first series */ private int Extra => First + (host.Families.Count > 1 ? host.Families.Count : 0); /* sounds and snow */ private int Up(int p) => p == 4 || p == Extra ? 2 : p >= First ? 3 : 0; /* the page one comes back to */ private double Head(Sheet s, string title, int back = 0) { s.Put(Add(new BackRow(this, title) { Do = () => Go(back) }), Pad, Pad - 3, Inner, 30); return Pad + 30 + 3; }
    private Sheet Scenes()
    {
        var s = new Sheet(); double y = Head(s, "Сценки"), g = 5, w = (Inner - 3 * g) / 4, h = 74; const int row = 4; var all = host.Scenes; var still = Cells($"{host.Kind}/scenes", 6, (all.Count + 5) / 6, all.Count); int i = 0;
        foreach (var (id, name) in all) { s.Put(Add(new SceneTile(this, name, still is not null && i < still.Length ? still[i] : null, $"{host.Kind}/film_{id}", 52, 52) { Do = () => { Close(); host.Play(id); } }), Pad + i % row * (w + g), y + i / row * (h + g), w, h); i++; }
        s.Tall = y + (all.Count + row - 1) / row * (h + g) - g + Pad; return s;
    }
    /// <summary>What the pets play with each other.</summary>
    private Sheet Common()
    {
        var s = new Sheet(); const int row = 3; double y = Head(s, "Вместе"), g = 5, w = (Inner - (row - 1) * g) / row, h = 72; var all = host.Duets; int n = Company.Book.Length, i = 0; var still = Cells("duo/scenes", 4, (n + 3) / 4, n); int At(string id) => Array.FindIndex(Company.Book, b => b.Kind.ToString() == id);
        foreach (var (id, name) in all) { s.Put(Add(new SceneTile(this, name, still?[At(id)], $"duo/film_{id}", 82, 50) { Do = () => { Close(); host.PlayDuet(id); } }), Pad + i % row * (w + g), y + i / row * (h + g), w, h); i++; }
        s.Tall = y + (all.Count + row - 1) / row * (h + g) - g + Pad; return s;
    }
    private Sheet Settings()
    {
        var s = new Sheet(); double y = Head(s, "Настройки"); void Row(string t, string help, Option o) { s.Put(Add(new EyeSwitch(this, t, help, () => host[o], v => host[o] = v)), Pad, y, Inner, 40); y += 40 + 5; }
        Row("Следить за мышкой", "Поворачивает голову за курсором", Option.Follow); Row("Печатать вместе со мной", "Слышит ритм, но не сами клавиши", Option.Typing); Row("Играть друг с другом", "Сами затевают общие сценки", Option.Together); Row("Гулять по экрану", "Время от времени меняет место", Option.Wander);
        Row("Поверх всех окон", "Не прячется за программами", Option.Top); Row("Запускать вместе с Windows", "Появляется сразу после входа", Option.Autostart); double half = (Inner - Gap) / 2; foreach (var (t, v) in new[] { ("Карточки", false), ("Сферы", true) }) s.Put(Add(new ViewTile(this, t, v, () => host[Option.Spheres] == v, () => host[Option.Spheres] = v, "Вид любимого")), v ? Pad + half + Gap : Pad, y, half, 38); y += 38 + 5; // how the favourites look
        s.Put(Add(new LinkRow(this, "Звуки и снег", null) { Do = () => Go(Extra) }, Extra), Pad, y, Inner, 32); y += 32 + 5; s.Put(Add(new LinkRow(this, "Заметки и напоминания", null) { Do = () => Go(4) }, 4), Pad, y, Inner, 32); s.Tall = y + 32 + Pad; return s;
    }
    /// <summary>What is heard, and whether it snows round the pets.</summary>
    private Sheet Moods()
    {
        var s = new Sheet(); double y = Head(s, "Звуки и снег", 2), w = (Inner - 2 * Gap) / 3; s.Put(Add(new EyeSwitch(this, "Звуки питомцев", "Шаги, хлопки, снег и салют", () => host[Option.Sounds], v => { host[Option.Sounds] = v; Stir(true); })), Pad, y, Inner, 40); y += 45;
        s.Put(Add(new SizeBar(this, () => host.Volume, v => host.Volume = (int)v, "Громкость", 0, 100, [25, 50, 75], 5, v => $"{v:0} %") { Alive = () => host[Option.Sounds] }), Pad, y, Inner, 46); y += 46 + 5;
        foreach (var (i, t) in new[] { (0, "Без снега"), (1, "Снежок"), (2, "Снегопад") }) s.Put(Add(new SnowTile(this, t, i, () => host.Snow == i, () => host.Snow = i)), Pad + i * (w + Gap), y, w, 58); y += 58 + 5;
        if (host.Duets.Any(d => d.Id == nameof(Duo.Feast))) { s.Put(Add(new ActButton(this, "Встретить Новый год", Signs.Star) { Do = () => { Close(); host.PlayDuet(nameof(Duo.Feast)); } }), Pad, y, Inner, 34); y += 39; } s.Tall = y - 5 + Pad; return s;
    }
    /// <summary>How the notes remind, when they are silent, and which keys call them.</summary>
    private Sheet Notes()
    {
        var s = new Sheet(); double y = Head(s, "Заметки", 2), half = (Inner - Gap) / 2; void Row(string t, string help, Option o) { s.Put(Add(new EyeSwitch(this, t, help, () => host[o], v => host[o] = v)), Pad, y, Inner, 40); y += 40 + 5; } var n = host.Notes;
        Row("Звук напоминания", "Короткий и тихий", Option.NoteSound); Row("Предупреждать заранее", Skin.Look is null ? "За 10 минут Ровер помашет флажком" : "За 10 минут питомец подаст знак", Option.NoteEarly); Row("Тихие часы", "Без звука, питомцы не отвлекают", Option.NoteQuiet); Row("Дни рождения заранее", "За неделю и за день", Option.BirthEarly); Row("Праздник от питомцев", "Торт, шарики и имя в сам день", Option.BirthFeast);
        s.Put(Add(new ActButton(this, "Добавить день рождения", Signs.Cake, slim: true) { Do = () => { Close(); host.NewBirthday(); } }), Pad, y, Inner, 32); y += 32 + 5;
        s.Put(Add(new Hours(this, "Тихие часы с", () => TimeSpan.FromMinutes(n.QuietFrom), v => n.QuietFrom = (int)v.TotalMinutes) { Lead = "с" }), Pad, y, half, 30); s.Put(Add(new Hours(this, "Тихие часы до", () => TimeSpan.FromMinutes(n.QuietTo), v => n.QuietTo = (int)v.TotalMinutes) { Lead = "до" }), Pad + half + Gap, y, half, 30); y += 30 + 5;
        foreach (var (i, t) in new[] { (0, "Новая заметка"), (1, "Из буфера обмена") }) { s.Put(Add(new KeyRow(this, t, () => i == 0 ? n.KeyNew : n.KeyClip, k => host.SetKey(i, k), () => host.Taken(i), host.HoldKeys)), Pad, y, Inner, 36); y += 36 + 5; } s.Tall = y - 5 + Pad; return s;
    }
    private Sheet Pets()
    {
        if (host.Families.Count < 2) { var one = Cards("Питомцы", [.. host.Pets.Select(p => p.Kind)], 0); Bring(one, one.Tall - Pad + Gap); return one; }
        var a = new Sheet(); double t = Head(a, "Серии питомцев"); int n = 0; foreach (var f in host.Families) { int to = First + n++; a.Put(Add(new LinkRow(this, f.Name, null, () => Heads(f.Pets)) { Do = () => Go(to) }, to), Pad, t, Inner, 38); t += 38 + Gap; } Bring(a, t); return a;
    }
    private void Bring(Sheet s, double y) { s.Put(Add(new ActButton(this, "Серии из файла", Signs.Layers, slim: true) { Do = () => { Close(); host.AddSeries(); } }), Pad, y, Inner, 32); s.Tall = y + 32 + Pad; }
    /// <summary>The pets of one series, each can be called or sent away.</summary>
    private Sheet Cards(string title, IReadOnlyList<string> kinds, int back)
    {
        var s = new Sheet(); int row = kinds.Count > 2 ? 3 : 2, i = 0; double y = Head(s, title, back), w = (Inner - (row - 1) * Gap) / row; foreach (var (kind, name) in host.Pets.Where(p => kinds.Contains(p.Kind))) { s.Put(Add(new PetCard(this, name, Portrait(kind), () => host.Here(kind), v => host.Call(kind, v))), Pad + i % row * (w + Gap), y + i / row * (124 + Gap), w, 124); i++; }
        s.Tall = y + (i + row - 1) / row * (124 + Gap) - Gap + Pad; return s;
    }
    private readonly Dictionary<int, Part> doors = []; private T Add<T>(T p, int door = 0) where T : Part { parts.Add(p); if (door > 0) doors[door] = p; return p; }

    // ---- pictures and words
    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Assets", "menu");
    private static BitmapSource? Load(string name) { string home = name.Split('/')[0], file = Pack.Find(home) is { } g ? Path.Combine(g.Pack.Pictures, name) : Path.Combine(Folder, name); try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.UriSource = new(file + ".png"); b.EndInit(); b.Freeze(); return b; } catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException) { return null; } }
    private static ImageSource[] Slice(BitmapSource b, int row, int rows, int n) { int w = b.PixelWidth / row, h = b.PixelHeight / rows; var o = new ImageSource[n]; for (int i = 0; i < n; i++) { var c = new CroppedBitmap(b, new(i % row * w, i / row * h, w, h)); c.Freeze(); o[i] = c; } return o; }
    private static ImageSource[]? Cells(string name, int row, int rows, int n) => n > 0 && Load(name) is { } b ? Slice(b, row, rows, n) : null;
    private BitmapSource? Portrait(string kind) { if (!cache.TryGetValue(kind, out var b)) cache[kind] = b = Load(kind + "/portrait"); return b; }
    private IReadOnlyList<ImageSource> Heads(IEnumerable<string> kinds) => [.. kinds.Select(Portrait).OfType<BitmapSource>()];
    public void Film(string name, Action<ImageSource[]> ready) => Task.Run(() => { var f = Cells(name, Thumbs.Row, Thumbs.Frames / Thumbs.Row, Thumbs.Frames); if (f is not null) Dispatcher.BeginInvoke(() => { if (!closing) ready(f); }); });
    private static readonly FontFamily Family = new("Segoe UI Variable Text, Segoe UI"); private static readonly Typeface Plain = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    public FormattedText Text(string s, double size, bool bold, Color c, double max = 0) { var t = new FormattedText(s, Ru, FlowDirection.LeftToRight, Skin.Face(bold) ?? (bold ? Bold : Plain), size, Skin.Fill(c), null, TextFormattingMode.Ideal, dpi); if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; } return t; }

    // ---- motion
    /// <summary>Something has changed: run frames until all is at rest again.</summary>
    public void Stir(bool redraw = false) { if (redraw) foreach (var p in parts) p.InvalidateVisual(); if (ticking || source is null) return; ticking = true; last = default; CompositionTarget.Rendering += Frame; }
    private void Frame(object? o, EventArgs e) { var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == default ? 1 / 60.0 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!Step(dt)) { ticking = false; CompositionTarget.Rendering -= Frame; } }
    /// <summary>One frame of the whole menu. True while something moves. The self-test calls it too.</summary>
    internal bool Step(double dt)
    {
        bool m = false; foreach (var (p, _) in pages[page].Items) m |= p.Tick(dt); if (sweep < 1) { sweep = Skin.Motion ? Math.Min(1, sweep + dt / .55) : 1; InvalidateVisual(); m = true; }
        if (closing || open < 1) { open = Skin.Motion ? Math.Clamp(open + (closing ? -dt / .10 : dt / .17), 0, 1) : closing ? 0 : 1; double k = 1 - Math.Pow(1 - open, 3); Opacity = Math.Min(1, open * 1.6); grow.ScaleX = grow.ScaleY = .94 + .06 * k; m = true; if (closing && open <= 0) { End(); return false; } }
        if (turn < 1)
        {
            turn = Skin.Motion ? Math.Min(1, turn + dt / .24) : 1; double k = 1 - Math.Pow(1 - turn, 3); int dir = Up(before) == page ? -1 : 1; var a = pages[before]; var b = pages[page]; tall = a.Tall + (b.Tall - a.Tall) * k; top = a.Top + (b.Top - a.Top) * k; slide[before].X = -30 * dir * k; slide[page].X = 44 * dir * (1 - k); a.Opacity = Math.Max(0, 1 - turn * 2.6); b.Opacity = Math.Clamp(turn * 1.8 - .25, 0, 1);
            if (turn >= 1) { a.Visibility = Visibility.Collapsed; a.Opacity = b.Opacity = 1; tall = b.Tall; top = b.Top; foreach (var p in pages) UIElementAutomationPeer.FromElement(p)?.InvalidatePeer(); } view.Window(top, tall); InvalidateVisual(); m = true;
        }
        return m;
    }
    internal void Go(int to)
    {
        if (to == page || closing) return; if (turn < 1) { pages[before].Visibility = Visibility.Collapsed; pages[before].Opacity = 1; } int old = page; before = page; page = to; turn = 0; sweep = 0; pages[to].Visibility = Visibility.Visible; pages[to].Opacity = 0;
        foreach (var (p, _) in pages[to].Items) p.InvalidateVisual(); bool keys = Keys; Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (closing || page != to) return; var first = old != 0 && Up(old) == to ? doors.GetValueOrDefault(old) : pages[to].Items.Select(i => i.P).Skip(1).FirstOrDefault(); Keyboard.Focus(first ?? (IInputElement)this); }); Stir();
    }

    // ---- painting of the panel
    protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => view; protected override Size MeasureOverride(Size s) { var z = new Size(Width, Height); view.Measure(z); return z; } protected override Size ArrangeOverride(Size s) { view.Arrange(new(0, 0, Width, Height)); view.Window(top, tall); return new(Width, Height); }
    protected override void OnRender(DrawingContext d)
    {
        coat ??= new(Skin, dpi); var r = new Rect(Air, top, Wide, tall); if (!Skin.Contrast) for (int i = 9; i >= 1; i--) { var q = r; q.Offset(0, 3); q.Inflate(i * 1.8 - 1, i * 1.8 - 1); d.DrawRoundedRectangle(Skin.Fill(Colors.Black, .012 + .026 * (9 - i) / 9), null, q, Bow + i * 1.6, Bow + i * 1.6); }
        var o = new Rect(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1); d.DrawRoundedRectangle(coat.Fill, null, o, Bow, Bow); if (coat.Bottom is not null) { d.DrawRoundedRectangle(coat.Bottom, null, o, Bow, Bow); d.DrawRoundedRectangle(coat.Lines, null, o, Bow, Bow); d.DrawLine(Skin.Line(Colors.White, 1, .20), new(r.X + Bow, r.Y + 1.5), new(r.Right - Bow, r.Y + 1.5)); } else Skin.Cloth(d, o, Bow); Coat.Sweep(d, Skin, o, Bow, sweep); d.DrawRoundedRectangle(null, coat.Edge, o, Bow, Bow);
    }

    private double Bow => (Skin.Holo ? 14 : 18) * Skin.Bend; private Coat? coat; private double sweep; /* the light that runs over the glass when it comes */
    // ---- keyboard: arrows go to the nearest thing, Esc steps back
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key; var here = Keyboard.FocusedElement as Part; if (here is not null && !pages[page].Items.Any(i => i.P == here)) here = null; if (here is KeyRow { Waiting: true } row) { row.Catch(k, Keyboard.Modifiers | ((Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) ? ModifierKeys.Windows : 0)); Stir(); return; } if (k is Key.LeftAlt or Key.RightAlt or Key.F10) { Close(); return; }
        if (k is Key.Escape or Key.BrowserBack or Key.Back) { if (page != 0) { Keys = true; Go(Up(page)); } else if (k == Key.Escape) Close(); return; } if (here is Hours && here.Key(k)) { Keys = true; Stir(); return; }
        if (k is not (Key.Up or Key.Down or Key.Left or Key.Right or Key.Tab or Key.Home or Key.End or Key.Enter or Key.Space or Key.PageDown or Key.PageUp)) return; bool first = !Keys; Keys = true; mouse = Mouse.GetPosition(this); var list = pages[page].Items.ToList();
        if (here is null) { if (k is not (Key.Enter or Key.Space)) Keyboard.Focus(k is Key.Up or Key.End ? list[^1].P : list[page == 0 ? 0 : 1].P); Stir(); return; }
        if (here.Key(k)) { Stir(); return; } int at = list.FindIndex(i => i.P == here); Part? to = k switch { Key.Home => list[0].P, Key.End => list[^1].P, Key.Tab => list[(at + ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? list.Count - 1 : 1)) % list.Count].P, _ => Near(list, list[at].R, k) }; if (to is not null && !(first && k == Key.Tab)) Keyboard.Focus(to); Stir();
    }
    internal static Part? Near(List<(Part P, Rect R)> all, Rect f, Key k)
    {
        Part? best = null; double least = double.MaxValue; bool side = k is Key.Left or Key.Right; int s = k is Key.Right or Key.Down ? 1 : -1;
        foreach (var (p, r) in all) { double go = side ? (s > 0 ? r.Left - f.Right : f.Left - r.Right) : (s > 0 ? r.Top - f.Bottom : f.Top - r.Bottom); if (go < 0) continue; double miss = side ? Math.Max(0, Math.Max(r.Top - f.Bottom, f.Top - r.Bottom)) : Math.Max(0, Math.Max(r.Left - f.Right, f.Left - r.Right)); if (side && miss > 0) continue; double off = side ? Math.Abs(r.Top - f.Top) : Math.Abs(r.Left + r.Width / 2 - f.Left - f.Width / 2); double c = go + miss * 3 + off * .1; if (c < least) { least = c; best = p; } }
        if (best is null && !side) { var edge = s > 0 ? all.Min(i => i.R.Top) : all.Max(i => i.R.Bottom); best = all.Where(i => Math.Abs((s > 0 ? i.R.Top : i.R.Bottom) - edge) < 1).MinBy(i => Math.Abs(i.R.Left + i.R.Width / 2 - f.Left - f.Width / 2)).P; } return best; // from the last row back to the first
    }
    protected override void OnPreviewMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); if (Keys && (p - mouse).Length > 3) { Keys = false; Stir(); } if (!Keys) mouse = p; }
    protected override void OnMouseDown(MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.XButton1 && page != 0) Go(Up(page)); base.OnMouseDown(e); }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer(PetMenu m) : FrameworkElementAutomationPeer(m) { protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Menu; protected override string GetNameCore() => "Меню питомца"; protected override bool IsControlElementCore() => true; }

    // ---- window
    internal void Show()
    {
        Sounds.Touch("holo", .24f, 1.1f);
        var p = new HwndSourceParameters("Меню питомца") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 8, PositionX = (int)Math.Round(Origin.X * dpi), PositionY = (int)Math.Round(Origin.Y * dpi), Width = (int)Math.Ceiling(Width * dpi), Height = (int)Math.Ceiling(Height * dpi), UsesPerPixelOpacity = true, TreatAncestorsAsNonClientArea = false };
        source = new HwndSource(p) { SizeToContent = SizeToContent.Manual }; source.CompositionTarget!.BackgroundColor = Colors.Transparent; double at = source.CompositionTarget.TransformToDevice.M11; if (Math.Abs(at - dpi) > .001) view.LayoutTransform = Transform.Identity; source.RootVisual = this; source.AddHook(Hook);
        Native.SetWindowPos(source.Handle, -1, p.PositionX, p.PositionY, p.Width, p.Height, 0x0040); LayeredWindow.SetForegroundWindow(source.Handle); Keyboard.Focus(this); Stir();
    }
    private nint Hook(nint w, int m, nint a, nint b, ref bool done) { if (m == 0x0006 && (a & 0xFFFF) == 0) Close(); return 0; } // another window became active
    internal void Close() { if (closing) return; closing = true; if (source is null) { End(); return; } Stir(); }
    private void End() { ticking = false; CompositionTarget.Rendering -= Frame; var s = source; source = null; foreach (var r in parts.OfType<KeyRow>()) r.Stop(); host.Kept(); Closed?.Invoke(); s?.Dispose(); }

    /// <summary>Holds the pages and lets out only what is inside the panel.</summary>
    private sealed class Holder : FrameworkElement
    {
        private readonly Sheet[] pages; public double Bow = 21; public Holder(Sheet[] p) { pages = p; foreach (var s in p) { AddVisualChild(s); AddLogicalChild(s); } } protected override int VisualChildrenCount => pages.Length; protected override Visual GetVisualChild(int i) => pages[i];
        protected override Size MeasureOverride(Size s) { foreach (var p in pages) p.Measure(new(Wide, p.Tall)); return s; } protected override Size ArrangeOverride(Size s) { foreach (var p in pages) p.Arrange(new(Air, p.Top, Wide, p.Tall)); return s; }
        public void Window(double top, double tall) { var g = new RectangleGeometry(new(Air + 1, top + 1, Wide - 2, tall - 2), Bow, Bow); g.Freeze(); Clip = g; } protected override AutomationPeer OnCreateAutomationPeer() => new Sheet.Shell(this);
    }
}

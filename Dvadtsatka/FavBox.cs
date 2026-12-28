using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>Where the favourites are chosen: one line to type in, below it what is chosen already and all programs of this computer. An address typed there becomes a site.</summary>
internal sealed class FavBox : Pane
{
    public const double Wide = 356, High = 548; private readonly ViewTile[] views; private readonly FavSettings set; private readonly Editor find; private readonly FavList list; private readonly SignButton close; private readonly ClickSwitch click; private Fav? named; private string said = ""; private double left; /// <summary>Something has changed: it is to be saved.</summary>
    public Action? Changed;
    public FavBox(FavSettings s, double dpi, bool contrast, bool motion) : base("Любимые сайты и программы", Glow.Ice, dpi, contrast, motion)
    {
        set = s; find = Own(new Editor(this, "Найти программу или вписать адрес сайта") { Single = true, Ghost = "Найти программу или вписать адрес сайта", Size = 13.5 }); list = Own(new FavList(this, s)); find.Edited = () => { if (named is null) list.Look(find.Text); InvalidateVisual(); }; find.Submit = Submit; close = Own(new SignButton(this, "Закрыть", Signs.Cross, size: 13, key: "Esc") { Do = Close });
        views = [.. new[] { false, true }.Select(v => Own(new ViewTile(this, v ? "Сферы" : "Карточки", v, () => set.Spheres == v, () => { set.Spheres = v; Changed?.Invoke(); })))]; click = Own(new ClickSwitch(this, set, () => Changed?.Invoke())); list.Say = Say; list.Rename = f => { named = f; find.Text = f.Name; Keyboard.Focus(find); InvalidateVisual(); }; list.Kept = () => { Changed?.Invoke(); InvalidateVisual(); click.InvalidateVisual(); }; list.Ask = () => { Say("Ссылки нет, впишите адрес"); Keyboard.Focus(find); }; list.Look("");
    }
    internal Editor Find => find; internal FavList List => list; internal ClickSwitch Switch => click; internal Fav? Named => named; protected override Part? First => find; internal string Said => said;
    private void Submit() { if (named is { } f) { var t = find.Text.Trim(); if (t.Length > 0) { f.Name = t.Length > 40 ? t[..40].Trim() : t; Changed?.Invoke(); } named = null; find.Text = ""; list.Look(""); InvalidateVisual(); return; } if (list.Enter()) { find.Text = ""; list.Look(""); } }
    public void Say(string s) { said = s; left = 4; InvalidateVisual(); Stir(); } protected override bool Alive(double dt) { if (left <= 0) return false; if ((left -= dt) <= 0) { said = ""; InvalidateVisual(); } return true; }
    protected override void Back() { if (named is not null || find.Text.Length > 0) { named = null; find.Text = ""; list.Look(""); InvalidateVisual(); } else Close(); }
    protected override bool Extra(Key k, ModifierKeys m) => m == ModifierKeys.None && Keyboard.FocusedElement == find && k is Key.Down or Key.Up or Key.PageDown or Key.PageUp && Keyboard.FocusedElement == find && list.Key(k);
    protected override double Lay(double w) { Put(close, w - 28, 9, 20, 20); Put(find, 36, 40, w - 56, 28); Put(list, 6, 76, w - 12, High - 76 - 106); for (int i = 0; i < 2; i++) Put(views[i], 12 + i * ((w - 30) / 2 + 6), High - 98, (w - 30) / 2, 42); Put(click, 8, High - 51, w - 16, 44); return High; }
    protected override void Face(DrawingContext d)
    {
        var s = Skin; double w = Place.Width; var t = Text(named is null ? "Любимое" : "Новое имя", 14, true, s.Ink); d.DrawText(t, new(13, 10)); if (said.Length > 0) { var q = Text(said, 12, false, s.Accent, w - t.Width - 60); d.DrawText(q, new(13 + t.Width + 12, 12)); } else if (named is null) d.DrawText(Text(set.All.Count.ToString(), 12, false, s.Soft), new(13 + t.Width + 7, 12)); else d.DrawText(Text("Enter: сохранить", 12, false, s.Soft), new(13 + t.Width + 12, 12));
        d.DrawRoundedRectangle(Skin.Fill(s.Card), Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, find.IsKeyboardFocused ? .6 : .16), new(10.5, 40.5, w - 21, 27), 9, 9); d.PushTransform(new MatrixTransform(15 / 24.0, 0, 0, 15 / 24.0, 17, 46.5)); d.DrawGeometry(null, Skin.Line(s.Soft, 2.6), Signs.Search); d.Pop(); d.DrawLine(Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, .14), new(12, High - 104.5), new(w - 12, High - 104.5));
    }
}

/// <summary>Does a click on a pet open the fan? A switch with words that say how it stands now: as a bright button it was pressed like "OK" and turned the click off.</summary>
internal sealed class ClickSwitch(IDesk m, FavSettings set, Action kept) : Part(m, "Открывать щелчком по питомцу")
{
    private double on = set.Click ? 1 : 0; protected override double Round => 10; protected override bool? Is => set.Click; protected override AutomationControlType Kind => AutomationControlType.CheckBox;
    internal string State => !set.Click ? "Выключено, веер открывается из меню" : set.All.Count == 0 ? "Включено, добавьте сюда первую карточку" : "Включено";
    public override void Press() { set.Click = !set.Click; kept(); base.Press(); InvalidateVisual(); }
    public override bool Tick(double dt) { bool b = Go(ref on, set.Click ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, x = w - 46, y = h / 2 - 10; Plate(d, S.Card, 0); var t = M.Text(Title, 13, true, S.Ink, w - 64); var n = M.Text(State, 11.5, false, S.Soft, w - 64); double top = (h - t.Height - n.Height) / 2; d.DrawText(t, new(7, top)); d.DrawText(n, new(7, top + t.Height));
        d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(S.Contrast ? S.Panel : S.Track, S.Accent, on)), Skin.Line(S.Contrast ? S.Ink : S.Soft, S.Contrast ? 1.5 : 1, S.Contrast ? 1 : .5 * (1 - on)), new(x, y, 38, 20), 10, 10); d.DrawEllipse(Skin.Fill(Skin.Mix(S.Contrast ? S.Ink : S.Soft, S.OnAccent, on)), null, new(x + 10 + 18 * on, y + 10), 6.5, 6.5);
    }
}

/// <summary>The rows of the box. Only what is in sight is painted.</summary>
internal sealed class FavList : Part, IHint
{
    public const double Line = 40, Head = 26; internal enum What { Head, /* the line that takes a copied link */ Link, Site, Mine, Program } internal sealed record Row(What Kind, string Text, Fav? Fav, double Y); private readonly FavSettings set; private List<Row> rows = []; private List<Fav> programs = []; private bool loading = true, keys; private double top, goal, tall; private int at = -1, act = -1; private string words = ""; protected override double Round => 9;
    public Action<string>? Say; public Action<Fav>? Rename; public Action? Kept; internal IReadOnlyList<Row> Rows => rows; protected override AutomationControlType Kind => AutomationControlType.List; private Row? Here => at >= 0 && at < rows.Count ? rows[at] : null; internal int At { get => at; set => at = value; } internal int Act { get => act; set => act = value; }
    public FavList(IDesk m, FavSettings s) : base(m, "Сайты и программы") { set = s; var ui = Dispatcher; Apps.All(true).ContinueWith(t => ui.BeginInvoke(() => Got(t.Result))); } internal void Got(List<Fav> l) { programs = l; loading = false; Look(words); M.Stir(); }
    public string? Hint => Here is { Kind: What.Mine } ? act switch { 0 => "Тема", 1 => "Переименовать", 2 => "Убрать", _ => null } : null;
    public void Look(string s)
    {
        if (s != words) goal = top = 0; var was = Here?.Fav; words = s; var o = new List<Row>(); double y = 0; void Add(What k, string t, Fav? f) { o.Add(new(k, t, f, y)); y += k == What.Head ? Head : Line; }
        if (s.Length == 0) Add(What.Link, "Добавить сайт", null); if (FavSettings.Address(s) is { } site && set.Find(site.Target) is null) { Add(What.Site, "Добавить сайт " + site.Name, site); } var mine = set.All.Where(f => FavSettings.Fits(f.Name, s)).ToList(); if (mine.Count > 0) { Add(What.Head, "Уже в веере", null); foreach (var f in mine) Add(What.Mine, f.Name, f); }
        var rest = programs.Where(f => FavSettings.Fits(f.Name, s) && set.Find(f.Target) is null).ToList(); if (rest.Count > 0) { Add(What.Head, "Программы на этом компьютере", null); foreach (var f in rest) Add(What.Program, f.Name, f); } rows = o; tall = y + 4; at = was is null ? -1 : rows.FindIndex(r => r.Fav?.Target == was.Target); if (at < 0 && s.Length > 0) at = rows.FindIndex(r => r.Kind is What.Site or What.Program); if (at < 0 && s.Length > 0) at = rows.FindIndex(r => r.Kind != What.Head); goal = Math.Clamp(goal, 0, Math.Max(0, tall - ActualHeight)); top = Math.Min(top, goal); act = -1; AutomationProperties.SetName(this, $"Сайты и программы: {rows.Count(r => r.Kind != What.Head)}"); InvalidateVisual();
    }
    /// <summary>Enter in the line above: takes what is lit. True: something was added.</summary>
    public bool Enter() { if (Here is not { Kind: What.Site or What.Program }) return false; act = -1; Press(); return true; }
    private double High(Row r) => r.Kind == What.Head ? Head : Line; private int First(double y) { int a = 0, z = rows.Count - 1; while (a < z) { int m = (a + z) / 2; if (rows[m].Y + Line < y) a = m + 1; else z = m; } return a; } private int RowAt(double y) { y += top; for (int i = First(y); i < rows.Count && rows[i].Y <= y; i++) if (y < rows[i].Y + High(rows[i])) return i; return -1; }
    private const double ThemeW = 84; private int ActAt(Point p) { double x = ActualWidth - 8 - p.X; return x < 0 ? -1 : x < 26 ? 2 : x < 52 ? 1 : x < 52 + ThemeW ? 0 : -1; }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); int i = RowAt(p.Y); if (i >= 0 && rows[i].Kind == What.Head) i = -1; int a = i >= 0 && rows[i].Kind == What.Mine ? ActAt(p) : -1; keys = false; if (i != at || a != act) { at = i; act = a; InvalidateVisual(); M.Stir(); } }
    protected override void OnMouseLeave(MouseEventArgs e) { if (!keys) { at = act = -1; InvalidateVisual(); } base.OnMouseLeave(e); } protected override void OnMouseWheel(MouseWheelEventArgs e) { goal = Math.Clamp(goal - Math.Sign(e.Delta) * Line * 2, 0, Math.Max(0, tall - ActualHeight)); M.Stir(); e.Handled = true; } public override bool Tick(double dt) { bool b = Go(ref top, goal, 18, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    /// <summary>The link that was copied in the browser; also when there are words around it. The clipboard is looked at only here, on a click.</summary>
    private static Fav? Copied() { var s = Board.Text(); if (s is null || s.Length > 20000) return null; return FavSettings.Address(s) ?? s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Contains("://")).Select(FavSettings.Address).FirstOrDefault(x => x is not null); }
    public Action? Ask; /* no link was copied: it has to be typed */
    private void Take(Fav f) { if (set.All.Count >= FavSettings.Most) { Say?.Invoke($"Не больше {FavSettings.Most}"); return; } set.All.Add(f); if (f.Site) _ = Fetch?.Invoke(f.Target); Say?.Invoke("Добавлено: " + f.Name); Kept?.Invoke(); Look(words); }
    public override void Press()
    {
        if (Here is { Kind: What.Link }) { if (Copied() is not { } c) Ask?.Invoke(); else if (set.Find(c.Target) is { } had) Say?.Invoke("Уже в веере: " + had.Name); else Take(c); M.Stir(); return; }
        if (Here is not { Fav: { } f } r) return; switch (r.Kind)
        {
            case What.Site or What.Program: Take(r.Kind == What.Site ? f : new Fav { Name = f.Name, Target = f.Target }); break;
            case What.Mine: switch (act) { case 0: { int i = Array.IndexOf(FavSettings.Themes, f.Theme); f.Theme = i + 1 < FavSettings.Themes.Length ? FavSettings.Themes[i + 1] : ""; Kept?.Invoke(); InvalidateVisual(); break; } case 1: Rename?.Invoke(f); break; case 2: { double y = goal; set.All.Remove(f); Apps.Forget(f.Target); Say?.Invoke("Убрано: " + f.Name); Kept?.Invoke(); Look(words); goal = Math.Clamp(y, 0, Math.Max(0, tall - ActualHeight)); break; } } break;
        }
        M.Stir();
    }
    /// <summary>Asks a site for its picture; the self-test puts something else here.</summary>
    internal Func<string, Task>? Fetch { get; set; } = null; internal void Web() { var ui = Dispatcher; Fetch = t => Sites.Fetch(t, () => ui.BeginInvoke(InvalidateVisual)); }
    public override bool Key(Key k)
    {
        int n = k switch { System.Windows.Input.Key.Down => 1, System.Windows.Input.Key.Up => -1, System.Windows.Input.Key.PageDown => 9, System.Windows.Input.Key.PageUp => -9, _ => 0 }; if (k == System.Windows.Input.Key.Delete && Here is { Kind: What.Mine }) { act = 2; Press(); return true; } if (k is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right && Here is { Kind: What.Mine }) { act = Math.Clamp(act + (k == System.Windows.Input.Key.Right ? 1 : -1), 0, 2); InvalidateVisual(); M.Stir(); return true; } if (k is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space) { if (act < 0) act = 0; Press(); return true; }
        if (n == 0) return false; keys = true; int i = at, step = Math.Sign(n); for (int left = Math.Abs(n); left > 0; left--) { int j = i < 0 ? step > 0 ? 0 : rows.Count - 1 : i + step; while (j >= 0 && j < rows.Count && rows[j].Kind == What.Head) j += step; if (j < 0 || j >= rows.Count) break; i = j; } if (i == at && IsKeyboardFocused) return false; at = i; act = -1; if (at >= 0) { double y = rows[at].Y, lead = at > 0 && rows[at - 1].Kind == What.Head ? Head : 0; if (y - lead < goal) goal = y - lead; if (y + Line > goal + ActualHeight) goal = y + Line - ActualHeight; } InvalidateVisual(); M.Stir(); return true;
    }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (rows.Count == 0) { var e = M.Text(loading ? "Смотрю, что установлено…" : "Ничего не нашлось", 13, false, S.Soft); d.DrawText(e, new((w - e.Width) / 2, h * .42)); return; }
        d.PushClip(new RectangleGeometry(new(0, 0, w, h))); for (int i = First(top); i < rows.Count && rows[i].Y < top + h; i++)
        {
            var r = rows[i]; double y = Math.Round(r.Y - top); if (r.Kind == What.Head) { d.DrawText(M.Text(r.Text, 11.5, true, S.Contrast ? S.Ink : S.Accent), new(8, y + 8)); continue; } bool on = i == at; if (on) d.DrawRoundedRectangle(Skin.Fill(S.Card, .95), S.Contrast ? Skin.Line(S.Ink, 1.5) : null, new(1, y + 1, w - 2, Line - 2), Round, Round);
            if (r.Kind == What.Link) { d.DrawRoundedRectangle(Skin.Fill(S.Accent, on ? .3 : .18), S.Contrast ? Skin.Line(S.Ink, 1) : null, new(8, y + 7, 26, 26), 8, 8); Sign(d, Signs.Link, 12.5, y + 11.5, 17, S.Accent, 1.7); var a = M.Text(r.Text, 13, true, S.Ink, w - 78); var b = M.Text("Скопируйте ссылку и нажмите сюда", 11.5, false, S.Soft, w - 78); double z = y + (Line - a.Height - b.Height) / 2; d.DrawText(a, new(43, z)); d.DrawText(b, new(43, z + a.Height)); Sign(d, Signs.Plus, w - 30, y + 11.5, 17, on ? S.Accent : S.Soft, 1.6); continue; }
            var f = r.Fav!;
            if (r.Kind == What.Site) { d.DrawRoundedRectangle(Skin.Fill(S.Accent, .18), null, new(8, y + 7, 26, 26), 8, 8); Sign(d, Signs.Link, 12.5, y + 11.5, 17, S.Accent, 1.7); } else FanCard.Picture(d, f, new(8, y + 7, 26, 26), S, M, () => { InvalidateVisual(); M.Stir(); });
            double room = r.Kind == What.Mine ? w - 44 - 60 - ThemeW : w - 44 - 34; var t = M.Text(r.Text, 13, r.Kind != What.Program, S.Ink, room); d.DrawText(t, new(43, y + (Line - t.Height) / 2)); if (r.Kind != What.Mine) { Sign(d, Signs.Plus, w - 30, y + 11.5, 17, on ? S.Accent : S.Soft, 1.6); continue; }
            var c = M.Text(f.Theme.Length > 0 ? f.Theme : "без темы", 11.5, false, on && act == 0 ? S.Ink : f.Theme.Length > 0 && !S.Contrast ? S.Accent : S.Soft, ThemeW - 14); double cw = c.Width + 14, cx = w - 8 - 52 - 4 - cw; d.DrawRoundedRectangle(Skin.Fill(on && act == 0 ? S.Hover : S.Card, on && act == 0 ? 1 : .8), S.Contrast ? Skin.Line(S.Ink, 1) : null, new(cx, y + 9, cw, 22), 8, 8); d.DrawText(c, new(cx + 7, y + 9 + (22 - c.Height) / 2));
            for (int k = 1; k < 3; k++) { double x = w - 8 - (3 - k) * 26; bool lit = on && act == k; if (lit) d.DrawRoundedRectangle(Skin.Fill(S.Hover), null, new(x, y + 7, 26, 26), 7, 7); Sign(d, k == 1 ? Pencil : Signs.Bin, x + 5.5, y + 12.5, 15, lit ? k == 2 ? S.Danger : S.Ink : S.Soft, 1.5); }
        }
        d.Pop(); if (tall > h + 1) { double z = Math.Max(20, h * h / tall), t = top / (tall - h) * (h - z); d.DrawRoundedRectangle(Skin.Fill(S.Soft, .5), null, new(w - 3, t, 3, z), 1.5, 1.5); }
    }
    private static readonly Geometry Pencil = Freeze("M4.4 19.6 L5.6 14.8 L16 4.4 L19.6 8 L9.2 18.4 Z M13.8 6.6 L17.4 10.2"); private static Geometry Freeze(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
}

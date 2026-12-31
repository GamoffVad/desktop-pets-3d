using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>Where the favourites are chosen: one line takes the link of a site and says what became of it, another one searches; below what is chosen already and all programs of this computer.</summary>
internal sealed class FavBox : Pane
{
    public const double Wide = 356, High = 606; private const double Upper = 98; /* where the search begins */ private readonly ViewTile[] views; private readonly FavSettings set; private readonly Editor find, link; private readonly Pill add; private string told = ""; private bool sad; private readonly FavList list; private readonly SignButton close; private readonly ClickSwitch click; private Fav? named; private string said = ""; private double left; /// <summary>Something has changed: it is to be saved.</summary>
    public Action? Changed;
    public FavBox(FavSettings s, double dpi, bool contrast, bool motion) : base("Любимые сайты и программы", Glow.Ice, dpi, contrast, motion)
    {
        set = s; link = Own(new Editor(this, "Ссылка на сайт") { Single = true, Ghost = "Ссылка на сайт", Size = 13.5 }); add = Own(new Pill(this, "Добавить", true) { Do = Link }); link.Submit = Link; link.Edited = () => { told = ""; sad = false; InvalidateVisual(); }; find = Own(new Editor(this, "Найти программу") { Single = true, Ghost = "Найти программу или сайт", Size = 13.5 }); list = Own(new FavList(this, s)); find.Edited = () => { if (named is null) list.Look(find.Text); InvalidateVisual(); }; find.Submit = Submit; close = Own(new SignButton(this, "Закрыть", Signs.Cross, size: 13, key: "Esc") { Do = Close });
        AllowDrop = true; views = [.. new[] { false, true }.Select(v => Own(new ViewTile(this, v ? "Сферы" : "Карточки", v, () => set.Spheres == v, () => { set.Spheres = v; Changed?.Invoke(); })))]; click = Own(new ClickSwitch(this, set, () => Changed?.Invoke())); list.Say = Say; list.Rename = f => { named = f; find.Text = f.Name; Keyboard.Focus(find); InvalidateVisual(); }; list.Kept = () => { Changed?.Invoke(); InvalidateVisual(); click.InvalidateVisual(); }; list.Look("");
    }
    /// <summary>Adds the site from the line; when the line is empty, the link that was copied in the browser. What came of it stands below the line until something else is typed.</summary>
    private void Link()
    {
        string why; Fav? f; if (link.Text.Trim().Length > 0) f = FavSettings.Address(link.Text, out why); else f = FavList.Copied(out why); if (f is null) { Tell(why, true); Keyboard.Focus(link); return; }
        if (set.Find(f.Target) is { } had) { link.Text = ""; Tell("Уже в веере: " + had.Name, false); Show_(had); return; } if (!list.Take(f)) { Tell($"Не больше {FavSettings.Most}, сначала уберите лишнее", true); return; } link.Text = ""; Tell("Добавлено: " + f.Name, false); Show_(f);
    }
    // ---- a link or an icon that is dragged here
    private bool hangs; protected override bool Awake => hangs; private void Hang(bool on) { if (on == hangs) return; hangs = on; InvalidateVisual(); Stir(); }
    private void Way(DragEventArgs e) { bool ok = Haul.Fits(e.Data); e.Effects = !ok ? DragDropEffects.None : (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects & DragDropEffects.Link; e.Handled = true; Hang(e.Effects != DragDropEffects.None); }
    protected override void OnDragEnter(DragEventArgs e) => Way(e); protected override void OnDragOver(DragEventArgs e) => Way(e); protected override void OnDragLeave(DragEventArgs e) { e.Handled = true; Hang(false); } protected override void OnDrop(DragEventArgs e) { Way(e); Hang(false); if (e.Effects != DragDropEffects.None) Bring(Haul.Read(e.Data)); }
    internal void Bring(Haul h) => Apps.Ask(l => { var f = h.Favs(true, l, out _, out string why); return (f, why); }, r => { if (!Closing) Got(r.f, r.why); });
    /// <summary>The favourites were changed elsewhere.</summary>
    internal void Fresh() { list.Look(list.Words); InvalidateVisual(); click.InvalidateVisual(); }
    private void Got(List<Fav> l, string why)
    {
        if (l.Count == 0) { Tell(why, true); return; } bool full = set.Put(l, out var came, out var had); foreach (var f in came) list.Ask(f); if (came.Count > 0) Changed?.Invoke(); if (named is null) { find.Text = ""; list.Look(""); }
        Tell(full ? $"Не больше {FavSettings.Most}, сначала уберите лишнее" : came.Count > 1 ? $"Добавлено: {came.Count}" : came.Count == 1 ? "Добавлено: " + came[0].Name : "Уже в веере: " + had[0].Name, full); if ((came.Count > 0 ? came : had).LastOrDefault() is { } x) list.Reveal(x);
    }
    private void Show_(Fav f) { if (find.Text.Length > 0 && named is null) { find.Text = ""; list.Look(""); } list.Reveal(f); } private void Tell(string s, bool bad) { told = s; sad = bad; said = ""; InvalidateVisual(); }
    /// <summary>What stands below the line of the link.</summary>
    internal string Told => hangs ? "Отпустите, и появится в любимом" : told.Length > 0 ? told : link.Text.Trim().Length == 0 ? "Или перетащите ссылку или значок сюда или на питомца" : FavSettings.Address(link.Text, out string why) is { } f ? set.Find(f.Target) is { } had ? "Уже в веере: " + had.Name : "Нажмите «Добавить» или Enter" : why; internal Editor Line => link; internal Pill Plus => add;
    internal Editor Find => find; internal FavList List => list; internal ClickSwitch Switch => click; internal Fav? Named => named; protected override Part? First => link; internal string Said => said;
    private void Submit() { if (named is { } f) { var t = find.Text.Trim(); if (t.Length > 0) { f.Name = t.Length > 40 ? t[..40].Trim() : t; Changed?.Invoke(); } named = null; find.Text = ""; list.Look(""); InvalidateVisual(); return; } if (list.Enter()) { find.Text = ""; list.Look(""); } else if (find.Text.Contains("://") && FavSettings.Address(find.Text, out string why) is null) Say(why); }
    public void Say(string s) { said = s; left = 4; InvalidateVisual(); Stir(); } protected override bool Alive(double dt) { if (left <= 0) return false; if ((left -= dt) <= 0) { said = ""; InvalidateVisual(); } return true; }
    protected override void Back() { if (named is not null || find.Text.Length > 0 || link.Text.Length > 0) { named = null; find.Text = link.Text = told = ""; sad = false; list.Look(""); InvalidateVisual(); } else Close(); }
    protected override bool Extra(Key k, ModifierKeys m) => m == ModifierKeys.Control && k == Key.V && Keyboard.FocusedElement is not Editor ? Keyboard.Focus(link) is not null && link.Act(k, m) : m == ModifierKeys.None && Keyboard.FocusedElement == find && k is Key.Down or Key.Up or Key.PageDown or Key.PageUp && Keyboard.FocusedElement == find && list.Key(k);
    protected override double Lay(double w) { Put(close, w - 28, 9, 20, 20); Put(link, 36, 40, w - 56 - 90, 28); Put(add, w - 94, 40, 84, 28); Put(find, 36, Upper, w - 56, 28); Put(list, 6, Upper + 36, w - 12, High - Upper - 36 - 92); for (int i = 0; i < 2; i++) Put(views[i], 12 + i * ((w - 30) / 2 + 6), High - 84, (w - 30) / 2, 34); Put(click, 8, High - 45, w - 16, 38); return High; }
    protected override void Face(DrawingContext d)
    {
        var s = Skin; double w = Place.Width; var t = Text(named is null ? "Любимое" : "Новое имя", 14, true, s.Ink); d.DrawText(t, new(13, 10)); if (said.Length > 0) { var q = Text(said, 12, false, s.Accent, w - t.Width - 60); d.DrawText(q, new(13 + t.Width + 12, 12)); } else if (named is null) d.DrawText(Text(set.All.Count.ToString(), 12, false, s.Soft), new(13 + t.Width + 7, 12)); else d.DrawText(Text("Enter: сохранить", 12, false, s.Soft), new(13 + t.Width + 12, 12));
        void Field(double y, double wide, Editor e, Geometry sign, bool strong) { bool on = e.IsKeyboardFocused; d.DrawRoundedRectangle(Skin.Fill(s.Card), Skin.Line(sad && strong ? s.Danger : s.Contrast ? s.Ink : s.Accent, 1, on ? .7 : strong ? .42 : .16), new(10.5, y + .5, wide, 27), 9, 9); d.PushTransform(new MatrixTransform(15 / 24.0, 0, 0, 15 / 24.0, 17, y + 6.5)); d.DrawGeometry(null, Skin.Line(strong ? s.Accent : s.Soft, 2.6), sign); d.Pop(); }
        Field(40, w - 21 - 90, link, Signs.Link, true); Field(Upper, w - 21, find, Signs.Search, false); d.DrawText(Text(Told, 12, false, sad && !hangs ? s.Danger : hangs || told.Length > 0 || link.Text.Length > 0 && FavSettings.Address(link.Text) is not null ? s.Accent : s.Soft, w - 26), new(13, 73)); d.DrawLine(Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, .14), new(12, High - 90.5), new(w - 12, High - 90.5));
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
        double w = ActualWidth, h = ActualHeight, x = w - 46, y = h / 2 - 10; Plate(d, S.Card, 0); var t = M.Text(Title, 13, false, S.Ink, w - 64); var n = M.Text(State, 11, false, S.Soft, w - 64); double top = (h - t.Height - n.Height) / 2; d.DrawText(t, new(7, top)); d.DrawText(n, new(7, top + t.Height));
        if (S.Holo) { S.Light(d, new(x + 3, y + 1, 34, 18), 9, on, 0); var q = new Point(x + 12 + 16 * on, y + 10); d.DrawEllipse(Skin.Fill(S.Accent, .35 * on), null, q, 8, 8); d.DrawEllipse(Skin.Fill(Skin.Mix(S.Soft, Skin.Mix(S.Accent, Colors.White, .72), on)), null, q, 5.5, 5.5); return; }
        d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(S.Contrast ? S.Panel : S.Track, S.Accent, on)), Skin.Line(S.Contrast ? S.Ink : S.Soft, S.Contrast ? 1.5 : 1, S.Contrast ? 1 : .5 * (1 - on)), new(x, y, 38, 20), 10, 10); d.DrawEllipse(Skin.Fill(Skin.Mix(S.Contrast ? S.Ink : S.Soft, S.OnAccent, on)), null, new(x + 10 + 18 * on, y + 10), 6.5, 6.5);
    }
}

/// <summary>The rows of the box. Only what is in sight is painted.</summary>
internal sealed class FavList : Part, IHint
{
    public const double Line = 40, Head = 26; internal enum What { Head, Site, Mine, Program } internal sealed record Row(What Kind, string Text, Fav? Fav, double Y); private readonly FavSettings set; private List<Row> rows = []; private List<Fav> programs = []; private bool loading = true, keys; private double top, goal, tall; private int at = -1, act = -1; private string words = ""; protected override double Round => 9;
    public Action<string>? Say; public Action<Fav>? Rename; public Action? Kept; internal IReadOnlyList<Row> Rows => rows; protected override AutomationControlType Kind => AutomationControlType.List; private Row? Here => at >= 0 && at < rows.Count ? rows[at] : null; internal int At { get => at; set => at = value; } internal int Act { get => act; set => act = value; }
    public FavList(IDesk m, FavSettings s) : base(m, "Сайты и программы") { set = s; var ui = Dispatcher; Apps.All(true).ContinueWith(t => ui.BeginInvoke(() => Got(t.Result))); } internal void Got(List<Fav> l) { programs = l; loading = false; Look(words); M.Stir(); }
    public string? Hint => Here is { Kind: What.Mine } ? act switch { 0 => "Тема", 1 => "Переименовать", 2 => "Убрать", _ => null } : null;
    internal string Words => words; public void Look(string s)
    {
        if (s != words) goal = top = 0; var was = Here?.Fav; words = s; var o = new List<Row>(); double y = 0; void Add(What k, string t, Fav? f) { o.Add(new(k, t, f, y)); y += k == What.Head ? Head : Line; }
        if (FavSettings.Address(s) is { } site && set.Find(site.Target) is null) { Add(What.Site, "Добавить сайт " + site.Name, site); } var mine = set.All.Where(f => FavSettings.Fits(f.Name, s)).ToList(); if (mine.Count > 0) { Add(What.Head, "Уже в веере", null); foreach (var f in mine) Add(What.Mine, f.Name, f); }
        var rest = programs.Where(f => FavSettings.Fits(f.Name, s) && set.Find(f.Target) is null).ToList(); if (rest.Count > 0) { Add(What.Head, "Программы на этом компьютере", null); foreach (var f in rest) Add(What.Program, f.Name, f); } rows = o; tall = y + 4; at = was is null ? -1 : rows.FindIndex(r => r.Fav?.Target == was.Target); if (at < 0 && s.Length > 0) at = rows.FindIndex(r => r.Kind is What.Site or What.Program); if (at < 0 && s.Length > 0) at = rows.FindIndex(r => r.Kind != What.Head); goal = Math.Clamp(goal, 0, Math.Max(0, tall - ActualHeight)); top = Math.Min(top, goal); act = -1; AutomationProperties.SetName(this, $"Сайты и программы: {rows.Count(r => r.Kind != What.Head)}"); InvalidateVisual();
    }
    /// <summary>Enter in the line above: takes what is lit. True: something was added.</summary>
    public bool Enter() { if (Here is not { Kind: What.Site or What.Program }) return false; act = -1; Press(); return true; }
    private double High(Row r) => r.Kind == What.Head ? Head : Line; private int First(double y) { int a = 0, z = rows.Count - 1; while (a < z) { int m = (a + z) / 2; if (rows[m].Y + Line < y) a = m + 1; else z = m; } return a; } private int RowAt(double y) { y += top; for (int i = First(y); i < rows.Count && rows[i].Y <= y; i++) if (y < rows[i].Y + High(rows[i])) return i; return -1; }
    private const double ThemeW = 84; private int ActAt(Point p) { double x = ActualWidth - 8 - p.X; return x < 0 ? -1 : x < 26 ? 2 : x < 52 ? 1 : x < 52 + ThemeW ? 0 : -1; }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); int i = RowAt(p.Y); if (i >= 0 && rows[i].Kind == What.Head) i = -1; int a = i >= 0 && rows[i].Kind == What.Mine ? ActAt(p) : -1; keys = false; if (i != at || a != act) { at = i; act = a; InvalidateVisual(); M.Stir(); } }
    protected override void OnMouseLeave(MouseEventArgs e) { if (!keys) { at = act = -1; InvalidateVisual(); } base.OnMouseLeave(e); } protected override void OnMouseWheel(MouseWheelEventArgs e) { goal = Math.Clamp(goal - Math.Sign(e.Delta) * Line * 2, 0, Math.Max(0, tall - ActualHeight)); M.Stir(); e.Handled = true; } public override bool Tick(double dt) { bool b = Go(ref top, goal, 18, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    /// <summary>The link that was copied in the browser; also when there are words around it. The clipboard is looked at only here, on a click.</summary>
    internal static Fav? Copied(out string why)
    {
        const string none = "Скопированной ссылки нет. Вставьте её в строку"; var s = Board.Text()?.Trim(); why = none; if (s is null || s.Length is 0 or > 20000) return null; if (FavSettings.Address(s, out string no) is { } f) return f; if (s.Contains("://") && !s.Any(char.IsWhiteSpace)) why = no;
        return s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Contains("://")).Select(FavSettings.Address).FirstOrDefault(x => x is not null);
    }
    /// <summary>Puts it among the favourites. False: there are too many already.</summary>
    internal bool Take(Fav f) { if (set.All.Count >= FavSettings.Most) { Say?.Invoke($"Не больше {FavSettings.Most}"); return false; } set.All.Add(f); if (f.Site) _ = Fetch?.Invoke(f.Target); Say?.Invoke("Добавлено: " + f.Name); Kept?.Invoke(); Look(words); return true; }
    internal void Ask(Fav f) { if (f.Site) _ = Fetch?.Invoke(f.Target); }
    /// <summary>Lights the row of a favourite and brings it into sight.</summary>
    internal void Reveal(Fav f) { int i = rows.FindIndex(r => r.Fav == f && r.Kind == What.Mine); if (i < 0) return; at = i; act = -1; keys = true; goal = Math.Clamp(rows[i].Y - ActualHeight / 2 + Line / 2, 0, Math.Max(0, tall - ActualHeight)); InvalidateVisual(); M.Stir(); }
    public override void Press()
    {
        if (Here is not { Fav: { } f } r) return; switch (r.Kind)
        {
            case What.Site or What.Program: Take(r.Kind == What.Site ? f : new Fav { Name = f.Name, Target = f.Target }); break;
            case What.Mine: switch (act) { case 0: { int i = Array.IndexOf(FavSettings.Themes, f.Theme); f.Theme = i + 1 < FavSettings.Themes.Length ? FavSettings.Themes[i + 1] : ""; Kept?.Invoke(); InvalidateVisual(); break; } case 1: Rename?.Invoke(f); break; case 2: { double y = goal; set.All.Remove(f); Haul.Tidy(set, f); Apps.Forget(f.Target); Say?.Invoke("Убрано: " + f.Name); Kept?.Invoke(); Look(words); goal = Math.Clamp(y, 0, Math.Max(0, tall - ActualHeight)); break; } } break;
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

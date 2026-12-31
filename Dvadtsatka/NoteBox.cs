using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>The box of the rover: all notes on their shelves, with a search.</summary>
internal sealed class NoteBox : Pane
{
    public const double Wide = 330, High = 452; private readonly NoteDesk desk; private readonly Editor find; private readonly NoteList list; private readonly SignButton close, fresh, cake, die, export, bin; private readonly Pill empty; private bool inBin; private string said = ""; private int left;
    public NoteBox(NoteDesk d, double dpi) : base((Look.Now is null ? "Ящик Ровера" : "Заметки"), Glow.Mint, dpi, d.Contrast, d.Motion)
    {
        desk = d; find = Own(new Editor(this, "Поиск") { Single = true, Ghost = "Найти", Size = 13.5 }); find.Edited = () => { list!.Look(find.Text, inBin); InvalidateVisual(); }; find.Submit = () => list!.Press(); list = Own(new NoteList(this, d)); close = Own(new SignButton(this, "Закрыть", Signs.Cross, size: 13, key: "Esc") { Do = Close });
        fresh = Own(new SignButton(this, "Новая заметка", Signs.Plus, size: 17) { Do = () => { desk.New(); } }); cake = Own(new SignButton(this, "Добавить день рождения", Signs.Cake, size: 17) { Do = () => desk.New(birth: true) }); die = Own(new SignButton(this, "Выбрать дело за меня", Signs.Die, size: 17) { Do = desk.Choose }); export = Own(new SignButton(this, "Сохранить все в текстовый файл", Signs.Page) { Do = () => Say(desk.Export() is { } f ? "Сохранено: " + f : "Не удалось записать файл") }); bin = Own(new SignButton(this, "Корзина", Signs.Bin, () => inBin) { Do = () => { inBin = !inBin; list.Look(find.Text, inBin); Relay(); InvalidateVisual(); } }); empty = Own(new Pill(this, "Очистить корзину", size: 12) { Do = () => desk.Ask("Очистить корзину?", $"Заметок: {desk.Store.Find("", true).Count}. Вернуть их будет нельзя.", "Оставить", "Очистить", Glow.Rose, null, () => { desk.Store.EmptyBin(); if (Closing) return; list.Look(find.Text, inBin); Relay(); }) }); list.Look("", false);
    }
    public NoteList List => list; public Editor Find => find; public bool InBin => inBin; internal Part[] Tools => [fresh, die, export, bin, close]; protected override Part? First => find; public void Fresh() { list.Look(find.Text, inBin); if (inBin != Items.Any(i => i.P == empty) && inBin) Relay(); InvalidateVisual(); }
    /// <summary>A few words at the lower edge for some seconds.</summary>
    public void Say(string s) { said = s; left = 260; InvalidateVisual(); Stir(); } protected override bool Alive(double dt) { if (left <= 0) return false; if (--left == 0) { said = ""; InvalidateVisual(); } return true; } protected override void Twice() { }
    /// <summary>A key goes to the list while the search has the caret.</summary>
    protected override bool Extra(Key k, ModifierKeys m) { if (m == ModifierKeys.None && Keyboard.FocusedElement == find && k is Key.Down or Key.Up or Key.PageDown or Key.PageUp && Keyboard.FocusedElement == find) return list.Key(k); if (m == ModifierKeys.None && Keyboard.FocusedElement == find && k == Key.Delete && find.Text.Length == 0) return list.Key(k); if (m == ModifierKeys.Control && k == Key.N) { desk.New(); return true; } if (m == ModifierKeys.Control && k == Key.F) { Keyboard.Focus(find); return true; } return false; }
    protected override double Lay(double w) { double y = 40; Put(close, w - 28, 9, 20, 20); Put(find, 36, y, w - 36 - 20, 28); y += 28 + 8; double foot = 42; Put(list, 6, y, w - 12, High - y - foot); double b = High - 35; Put(fresh, 9, b, 28, 28); Put(cake, 39, b, 28, 28); Put(die, 69, b, 28, 28); Put(export, 99, b, 28, 28); Put(bin, w - 37, b, 28, 28); if (inBin && desk.Store.Find("", true).Count > 0) Put(empty, w - 37 - 126, b + 2, 122, 24); return High; }
    protected override void Face(DrawingContext d)
    {
        var s = Skin; double w = Place.Width; var t = Text(inBin ? "Корзина" : (Look.Now is null ? "Ящик Ровера" : "Заметки"), 14, true, s.Ink); d.DrawText(t, new(13, 10)); var n = Text(list.Count.ToString(), 12, false, s.Soft); d.DrawText(n, new(13 + t.Width + 7, 12)); d.DrawRoundedRectangle(Skin.Fill(s.Card), Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, find.IsKeyboardFocused ? .6 : .16), new(10.5, 40.5, w - 21, 27), 9, 9); d.PushTransform(new MatrixTransform(15 / 24.0, 0, 0, 15 / 24.0, 17, 46.5)); d.DrawGeometry(null, Skin.Line(s.Soft, 2.6), Signs.Search); d.Pop();
        d.DrawLine(Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, .14), new(12, High - 40.5), new(w - 12, High - 40.5)); if (said.Length > 0) { var q = Text(said, 11.5, false, s.Accent, w - 180); d.DrawText(q, new(134, High - 21 - q.Height / 2)); }
    }
}

/// <summary>The shelves of the box. Only what is in sight is painted, so five thousand notes scroll like ten.</summary>
internal sealed class NoteList : Part, IHint
{
    public const double Line = 40, Head = 24; private readonly NoteDesk desk; private List<(Note? Note, int Shelf, double Y)> rows = []; private double top, goal, tall; private int at = -1, act = -1; private string words = ""; private bool bin, keys; protected override double Round => 9; public int Count { get; private set; }
    public NoteList(IDesk m, NoteDesk d) : base(m, "Заметки") => desk = d; protected override AutomationControlType Kind => AutomationControlType.List; public Note? Chosen => at >= 0 && at < rows.Count ? rows[at].Note : null; internal IReadOnlyList<(Note? Note, int Shelf, double Y)> Rows => rows;
    public string? Hint => act switch { 0 => bin ? "Вернуть" : Chosen?.Done is null ? "Готово" : "Вернуть в дела", 1 => "Приколоть на стол", 2 => bin ? "Удалить навсегда" : "В корзину", _ => null };
    public void Look(string s, bool b)
    {
        var was = Chosen; if (s != words || b != bin) goal = top = 0; words = s; bin = b; rows = []; double y = 0; int shelf = -2; Count = 0; foreach (var (n, on) in desk.Store.Find(s, b)) { if (on != shelf && on >= 0) { rows.Add((null, on, y)); y += Head; } shelf = on; rows.Add((n, on, y)); y += Line; Count++; } tall = y + 4; at = was is null ? -1 : rows.FindIndex(r => r.Note == was); if (at < 0 && s.Length > 0) at = rows.FindIndex(r => r.Note is not null); goal = Math.Clamp(goal, 0, Math.Max(0, tall - ActualHeight)); top = Math.Min(top, goal); act = -1; AutomationProperties.SetName(this, $"Заметки: {Count}"); InvalidateVisual();
    }
    private int RowAt(double y) { y += top; for (int i = First(y); i < rows.Count && rows[i].Y <= y; i++) if (y < rows[i].Y + (rows[i].Note is null ? Head : Line)) return i; return -1; } private int First(double y) { int a = 0, z = rows.Count - 1; while (a < z) { int m = (a + z) / 2; if (rows[m].Y + Line < y) a = m + 1; else z = m; } return a; }
    private int Act(Point p) { double x = ActualWidth - 8 - p.X; return x is < 0 or > 78 ? -1 : 2 - (int)(x / 26); }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); int i = RowAt(p.Y), a = i >= 0 && rows[i].Note is not null ? Act(p) : -1; keys = false; if (i != at || a != act) { at = i >= 0 && rows[i].Note is not null ? i : -1; act = a; InvalidateVisual(); M.Stir(); } } protected override void OnMouseLeave(MouseEventArgs e) { if (!keys) { at = act = -1; InvalidateVisual(); } base.OnMouseLeave(e); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { goal = Math.Clamp(goal - Math.Sign(e.Delta) * Line * 2, 0, Math.Max(0, tall - ActualHeight)); M.Stir(); e.Handled = true; } public override bool Tick(double dt) { bool b = Go(ref top, goal, 18, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    public override void Press()
    {
        if (Chosen is not { } n) return; switch (act) { case 0: if (bin) desk.Store.Restore(n); else if (n.Done is null) desk.Store.Finish(n); else desk.Store.Reopen(n); break; case 1 when !bin: desk.PinFromBox(n); break; case 2: if (bin) desk.Store.Erase(n); else desk.Bin(n); break; default: if (bin) desk.Store.Restore(n); else desk.Take(n); break; }
        M.Stir();
    }
    public override bool Key(Key k)
    {
        int n = k switch { System.Windows.Input.Key.Down => 1, System.Windows.Input.Key.Up => -1, System.Windows.Input.Key.PageDown => 8, System.Windows.Input.Key.PageUp => -8, _ => 0 }; act = -1; if (k == System.Windows.Input.Key.Delete) { act = 2; int was = at; Press(); act = -1; at = Math.Min(was, rows.Count - 1); if (at >= 0 && rows[at].Note is null) at = at + 1 < rows.Count ? at + 1 : at - 1; InvalidateVisual(); return true; } if (k is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space) { if (k == System.Windows.Input.Key.Space && IsKeyboardFocused) act = 0; Press(); act = -1; return true; }
        if (n == 0) return false; keys = true; int i = at, step = Math.Sign(n); for (int left = Math.Abs(n); left > 0;) { int j = i + step; if (i < 0) j = step > 0 ? 0 : rows.Count - 1; while (j >= 0 && j < rows.Count && rows[j].Note is null) j += step; if (j < 0 || j >= rows.Count) break; i = j; left--; } if (i == at && IsKeyboardFocused) return false; at = i; if (at >= 0) { double y = rows[at].Y, lead = at > 0 && rows[at - 1].Note is null ? Head : 0; if (y - lead < goal) goal = y - lead; if (y + Line > goal + ActualHeight) goal = y + Line - ActualHeight; } InvalidateVisual(); M.Stir(); return true;
    }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (rows.Count == 0) { var e = M.Text(bin ? "Корзина пуста" : words.Length > 0 ? "Ничего не нашлось" : "Здесь будут ваши заметки", 13, false, S.Soft); d.DrawText(e, new((w - e.Width) / 2, h * .42)); return; }
        d.PushClip(new RectangleGeometry(new(0, 0, w, h))); var now = desk.Now; for (int i = First(top); i < rows.Count && rows[i].Y < top + h; i++)
        {
            var (n, shelf, y0) = rows[i]; double y = Math.Round(y0 - top); if (n is null) { var t = M.Text(NoteStore.Shelves[shelf], 11.5, true, S.Contrast ? S.Ink : S.Accent); d.DrawText(t, new(8, y + 7)); continue; } bool on = i == at; if (on) d.DrawRoundedRectangle(Skin.Fill(S.Card, .95), S.Contrast ? Skin.Line(S.Ink, 1.5) : null, new(1, y + 1, w - 2, Line - 2), Round, Round);
            var c = Skin.Glass(n.Glow, false, false).Accent; d.DrawRoundedRectangle(Skin.Fill(S.Contrast ? S.Ink : c, n.Done is null ? 1 : .4), null, new(8, y + 9, 3, Line - 18), 1.5, 1.5); double room = w - 28 - (on ? 80 : 0); var a = M.Text(n.Title, 13, true, n.Done is null ? S.Ink : S.Soft, room); if (n.Done is not null) a.SetTextDecorations(TextDecorations.Strikethrough); string sub = Sub(n, now); d.DrawText(a, new(18, sub.Length > 0 ? y + 4 : y + (Line - a.Height) / 2)); if (sub.Length > 0) { bool late = n.Rings < now; var b = M.Text(sub, 11.5, false, late ? S.Accent : S.Soft, room); d.DrawText(b, new(18, y + 21)); }
            if (on) { Geometry[] g = [bin ? Signs.Undo : n.Done is null ? Signs.Tick : Signs.Undo, Signs.Pin, Signs.Bin]; for (int k = 0; k < 3; k++) { if (k == 1 && bin) continue; double x = w - 8 - (3 - k) * 26; if (k == act) d.DrawRoundedRectangle(Skin.Fill(S.Hover), null, new(x, y + 7, 26, 26), 7, 7); Sign(d, g[k], x + 5, y + 12, 16, k == act ? k == 2 ? S.Danger : S.Ink : k == 1 && n.Pinned ? S.Accent : S.Soft, 1.6); } }
        }
        d.Pop(); if (tall > h + 1) { double z = Math.Max(20, h * h / tall), t = top / (tall - h) * (h - z); d.DrawRoundedRectangle(Skin.Fill(S.Soft, .5), null, new(w - 3, t, 3, z), 1.5, 1.5); }
    }
    private static string Sub(Note n, DateTime now)
    {
        var p = new List<string>(); if (n.Live && n.Birth && n.Later is null) p.Add(Birthdays.Line(n, now)); else if (n.Done is { } x) p.Add("сделано " + NoteDates.Say(x, now)); else if (n.Rings is { } r) p.Add(n.Later is not null ? "отложено: " + NoteDates.Say(r, now) : NoteDates.Say(r, now, n.Repeat)); if (n.List) { var (a, b) = n.Count; p.Add($"{a} из {b}"); } else { var l = n.Lines.SkipWhile(s => Note.Plain(s).Trim().Length == 0).Skip(1).FirstOrDefault(s => s.Trim().Length > 0); if (l is not null) p.Add(Note.Plain(l).Trim()); } if (n.Links.Count > 0) p.Add(n.Links[0].Name); return string.Join("  ·  ", p);
    }
}

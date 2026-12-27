using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Dvadtsatka;

/// <summary>The place where a note is written. Drawn and driven by this program: letters, caret, selection, clipboard, undo, things to do with boxes.</summary>
internal sealed class Editor : Part
{
    public const int Most = 20000; private readonly Ink ink = new(); private string text = ""; private int caret, anchor; private bool tail, lit = true, picking; private double want = -1, top; private int hot = -1, popped = -1; private double pop; private DispatcherTimer? blink;
    private readonly List<(string T, int C, int A)> undo = [], redo = []; private string kindWas = ""; private long typed; /// <summary>One line and no things to do: the field of a search.</summary>
    public bool Single { get; init; } public string Ghost { get; init; } = ""; public double Size { get; init; } = 14; public bool Headed { get; set; } public bool Fixed { get; set; } /* only for reading; boxes can still be ticked */
    public Action? Edited, Submit, Escape; public Action<int>? Ticked; public Action<string>? Open; /// <summary>Not written in at the moment: a press may be the start of a drag of the whole card.</summary>
    public Action<MouseButtonEventArgs, Action>? Take;
    public Editor(IDesk m, string title) : base(m, title) { Cursor = Cursors.IBeam; InputMethod.SetIsInputMethodEnabled(this, true); }

    public string Text { get => text; set { value = Clean(value); if (value == text) return; text = value; undo.Clear(); redo.Clear(); caret = anchor = Snap(text.Length, 1); top = 0; Again(); } }
    public int Caret => caret; public (int A, int B) Selected => (Math.Min(caret, anchor), Math.Max(caret, anchor)); internal Ink Ink => ink; public double Top => top;
    private Hand Hand(double w) => new(Size, Single ? 100000 : w, Dpi, S.Ink, S.Soft, S.Accent, S.OnAccent, Headed && !Single, S.Contrast); public double Dpi { get; set; } = 1;
    /// <summary>How tall the text is in a column of this width.</summary>
    public double Need(double w) { ink.Set(text, Hand(w)); return ink.High; } public double LineHigh => Hand(100).High;
    private void Again() { if (ActualWidth > 0) { ink.Set(text, Hand(ActualWidth)); Follow(); } InvalidateVisual(); }
    protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); ink.Set(text, Hand(ActualWidth)); Follow(); InvalidateVisual(); }
    /// <summary>The caret stays in sight.</summary>
    private void Follow()
    {
        if (ActualHeight <= 0 || ink.Rows.Count == 0) return; if (Single) { double x = ink.Place(caret).X, w = ActualWidth - 2; if (x - top > w) top = x - w; if (x < top) top = x; top = Math.Clamp(top, 0, Math.Max(0, x)); return; }
        double most = Math.Max(0, ink.High - ActualHeight); if (IsKeyboardFocused) { var c = ink.Place(caret, tail); if (c.Bottom - top > ActualHeight) top = c.Bottom - ActualHeight; if (c.Top < top) top = c.Top; } top = Math.Clamp(top, 0, most);
    }
    private static string Clean(string s) { s = s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    "); if (s.Any(c => c < 32 && c != '\n')) s = string.Concat(s.Where(c => c >= 32 || c == '\n')); return s; }

    // ---- places in the text. Before the box of a thing to do there is no place for the caret
    private int LineStart(int i) => i <= 0 ? 0 : text.LastIndexOf('\n', i - 1) + 1; private int LineEnd(int i) { int e = text.IndexOf('\n', i); return e < 0 ? text.Length : e; }
    private bool Item(int start) => start < text.Length && !Single && text[start] is Note.Open or Note.Ticked && start < text.Length; private int Skip(int start) => Item(start) ? start + 1 < text.Length && text[start + 1] == ' ' ? 2 : 1 : 0;
    private int Snap(int i, int way) { i = Math.Clamp(i, 0, text.Length); int s = LineStart(i), k = Skip(s); if (i - s < k) { if (way < 0 && s > 0) return s - 1; i = s + k; way = 1; } return i < text.Length && i > 0 && char.IsLowSurrogate(text[i]) && char.IsHighSurrogate(text[i - 1]) ? i + (way < 0 ? -1 : 1) : i; }
    private int Next(int i) => i >= text.Length ? i : Snap(text[i] == '\n' ? i + 1 : i + StringInfo.GetNextTextElementLength(text, i), 1);
    private int Before(int i) { if (i <= 0) return Snap(0, 1); int s = LineStart(i); if (i == s) return Snap(i - 1, 1); if (i - s <= Skip(s)) return Snap(s, -1); int p = s, q = s; while (q < i) { p = q; q += StringInfo.GetNextTextElementLength(text, q); } return Snap(p, -1); }
    private static int Class(char c) => c == '\n' ? 3 : char.IsWhiteSpace(c) ? 0 : char.IsLetterOrDigit(c) || c == '_' ? 1 : 2;
    private int WordNext(int i) { if (i >= text.Length) return i; int k = Class(text[i]); if (k == 3) return Snap(i + 1, 1); while (i < text.Length && Class(text[i]) == k) i++; while (i < text.Length && Class(text[i]) == 0) i++; return Snap(i, 1); }
    private int WordBefore(int i) { int s = LineStart(i) + Skip(LineStart(i)); if (i <= s) return Before(i); while (i > s && Class(text[i - 1]) == 0) i--; if (i <= s) return s; int k = Class(text[i - 1]); while (i > s && Class(text[i - 1]) == k) i--; return i; }

    // ---- changes
    private void Remember(string kind) { long now = Environment.TickCount64; if (kind != kindWas || kind == "" || now - typed > 1500) { undo.Add((text, caret, anchor)); if (undo.Count > 300) undo.RemoveAt(0); } kindWas = kind; typed = now; redo.Clear(); }
    private void Put(int a, int b, string s, string kind = "") { if (text.Length - (b - a) + s.Length > Most) s = s[..Math.Max(0, Most - text.Length + (b - a))]; Remember(kind); text = string.Concat(text.AsSpan(0, a), s, text.AsSpan(b)); caret = anchor = Snap(a + s.Length, 1); tail = false; want = -1; Changed(); }
    private void Changed() { Again(); Wake(); Edited?.Invoke(); M.Stir(); }
    private void Back((string T, int C, int A) s, List<(string, int, int)> to) { to.Add((text, caret, anchor)); (text, caret, anchor) = s; kindWas = ""; tail = false; Changed(); }
    /// <summary>What the person types.</summary>
    public void Type(string s)
    {
        if (Fixed) return; s = Clean(s); if (Single) s = s.Replace('\n', ' '); if (s.Length == 0) return; var (a, b) = Selected; int ls = LineStart(a);
        if (!Single && s == " " && a == b && a - ls == 1 && text[ls] is '-' or '*' && a == b && s == " " && a - ls == 1) { Put(ls, a, Note.Open + " "); return; } // "- " begins a thing to do
        Put(a, b, s, a == b && s.Length <= 2 && s != " " ? "type" : a == b && s == " " ? "" : "");
    }
    private void Paste(string s) { s = Clean(s); if (Single) s = s.Replace('\n', ' ').Trim(); else { var l = s.Split('\n'); for (int i = 0; i < l.Length; i++) if (l.Length > 1 && l[i].TrimStart() is var t && (t.StartsWith("- ") || t.StartsWith("* ") || t.StartsWith("• "))) l[i] = Note.Open + " " + t[2..].TrimStart(); var (a0, _) = Selected; int ls = LineStart(a0); if (Item(ls) && Note.IsItem(l[0])) l[0] = Note.Plain(l[0]); else if (a0 != ls && l[0].Length > 0 && Note.IsItem(l[0])) l[0] = Note.Plain(l[0]); s = string.Join('\n', l); } var (a, b) = Selected; if (s.Length > 0) Put(a, b, s); }
    private void NewLine() { var (a, b) = Selected; int ls = LineStart(a); Put(a, b, "\n" + (Item(ls) ? Note.Open + " " : "")); }
    /// <summary>Makes things to do of the chosen lines, or plain lines again.</summary>
    public void ToggleList()
    {
        var (a, b) = Selected; int s = LineStart(a), e = LineEnd(b); var l = text[s..e].Split('\n'); bool off = l.All(x => Note.IsItem(x) || x.Trim().Length == 0) && l.Any(Note.IsItem); int c = text.Length - caret; Remember(""); text = text[..s] + string.Join('\n', l.Select(x => off ? Note.Plain(x) : Note.IsItem(x) ? x : Note.Open + " " + x)) + text[e..]; caret = anchor = Snap(text.Length - c, 1); Changed();
    }
    public void Tick(int row) { var l = text.Split('\n'); if (row < 0 || row >= l.Length || !Note.IsItem(l[row])) return; Remember(""); l[row] = (l[row][0] == Note.Open ? Note.Ticked : Note.Open) + l[row][1..]; text = string.Join('\n', l); popped = row; pop = 1; Again(); Ticked?.Invoke(row); M.Stir(); }

    /// <summary>A key. False: the editor has no use for it.</summary>
    public bool Act(Key k, ModifierKeys mods)
    {
        bool shift = (mods & ModifierKeys.Shift) != 0, ctrl = (mods & ModifierKeys.Control) != 0; if ((mods & ModifierKeys.Alt) != 0) return false; var (a, b) = Selected; void To(int i, bool keep = false, bool atEnd = false) { caret = i; if (!shift) anchor = i; tail = atEnd; if (!keep) want = -1; kindWas = ""; Follow(); Wake(); InvalidateVisual(); }
        switch (k)
        {
            case System.Windows.Input.Key.Left: To(!shift && !ctrl && a != b ? Snap(a, 1) : ctrl ? WordBefore(caret) : Before(caret)); return true; case System.Windows.Input.Key.Right: To(!shift && !ctrl && a != b ? Snap(b, 1) : ctrl ? WordNext(caret) : Next(caret)); return true;
            case System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.PageUp or System.Windows.Input.Key.PageDown:
                if (Single) return false; var at = ink.Place(caret, tail); if (want < 0) want = at.X; double y = at.Y + at.Height / 2 + (k is System.Windows.Input.Key.Up ? -at.Height : k is System.Windows.Input.Key.Down ? at.Height : k is System.Windows.Input.Key.PageUp ? -ActualHeight : ActualHeight); if (y < 0) { To(Snap(0, 1), true); return true; } if (y > ink.High) { To(text.Length, true); return true; } int i = ink.Hit(new(want, y), out bool end); To(Snap(i, 1), true, end); return true;
            case System.Windows.Input.Key.Home: To(ctrl ? Snap(0, 1) : ink.Edge(caret, tail).From); return true; case System.Windows.Input.Key.End: if (ctrl) To(text.Length); else { var g = ink.Edge(caret, tail); To(g.To, false, g.Soft); } return true;
        }
        if (ctrl && k == System.Windows.Input.Key.A) { anchor = 0; caret = text.Length; InvalidateVisual(); return true; } if (ctrl && k is System.Windows.Input.Key.C or System.Windows.Input.Key.Insert && ctrl) { if (a != b) Board.Put(text[a..b]); return true; } if (k is System.Windows.Input.Key.Escape) { if (Escape is null) return false; Escape(); return true; } if (Fixed) return false;
        if (ctrl && k == System.Windows.Input.Key.X || shift && k == System.Windows.Input.Key.Delete) { if (a != b && Board.Put(text[a..b])) Put(a, b, ""); return true; } if (ctrl && k == System.Windows.Input.Key.V || shift && k == System.Windows.Input.Key.Insert) { if (Board.Text() is { } s) Paste(s); return true; }
        if (ctrl && k == System.Windows.Input.Key.Z && !shift) { if (undo.Count > 0) { var u = undo[^1]; undo.RemoveAt(undo.Count - 1); Back(u, redo); } return true; } if (ctrl && k == System.Windows.Input.Key.Y || ctrl && shift && k == System.Windows.Input.Key.Z) { if (redo.Count > 0) { var u = redo[^1]; redo.RemoveAt(redo.Count - 1); Back(u, undo); } return true; }
        switch (k)
        {
            case System.Windows.Input.Key.Back:
                if (a != b) { Put(a, b, ""); return true; } int ls = LineStart(a), sk = Skip(ls); if (sk > 0 && a == ls + sk) { Put(ls, a, ""); return true; } // the box goes first, the line stays
                if (a > 0) { int p = ctrl ? WordBefore(a) : a == ls ? a - 1 : Before(a); Put(p, a, "", ctrl ? "" : "back"); } return true;
            case System.Windows.Input.Key.Delete: if (a != b) { Put(a, b, ""); return true; } if (a < text.Length) Put(a, ctrl ? WordNext(a) : text[a] == '\n' ? a + 1 + Skip(a + 1) : Next(a), "", ctrl ? "" : "del"); return true;
            case System.Windows.Input.Key.Enter:
                if (Single) { Submit?.Invoke(); return true; } int s0 = LineStart(a), k0 = Skip(s0); bool empty = k0 > 0 && a == b && text[(s0 + k0)..LineEnd(a)].Trim().Length == 0; if (ctrl) { if (Submit is not null) Submit(); else if (k0 > 0) Tick(ink.Rows.ToList().IndexOf(ink.RowAt(a))); return true; }
                if (shift) { NewLine(); return true; } if (k0 > 0 && !empty) { NewLine(); return true; } if (empty) { Put(s0, s0 + k0, ""); if (Submit is not null) Submit(); return true; } if (Submit is not null) Submit(); else NewLine(); return true;
        }
        return false;
    }
    public override bool Key(Key k) => Act(k, Keyboard.Modifiers); public override void Press() { }
    protected override void OnTextInput(TextCompositionEventArgs e) { if (e.Text.Length > 0 && e.Text[0] >= 32 && e.Text[0] != 127) { Type(e.Text); e.Handled = true; } }

    // ---- mouse
    private Point In(Point p) => Single ? new(p.X + top, p.Y - (ActualHeight - ink.High) / 2) : new(p.X, p.Y + top);
    internal void Place(Point p, bool keep = false) { caret = Snap(ink.Hit(In(p), out tail), 1); if (!keep) anchor = caret; want = -1; kindWas = ""; Follow(); Wake(); InvalidateVisual(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true; var p = e.GetPosition(this); int box = ink.Box(In(p)); if (box >= 0) { if (Take is not null && !IsKeyboardFocused) Take(e, () => Tick(box)); else Tick(box); return; } if (ink.Link(In(p)) is { } web && Open is not null && (!IsKeyboardFocused || Keyboard.Modifiers == ModifierKeys.Control)) { if (Take is not null) Take(e, () => Open(web)); else Open(web); return; }
        if (!IsKeyboardFocused && Take is not null) { Take(e, () => { if (Fixed) return; Keyboard.Focus(this); Place(p); }); return; } if (Fixed && Take is not null) { Take(e, () => { }); return; }
        Keyboard.Focus(this); if (e.ClickCount == 2) { int i = ink.Hit(In(p), out _); int s = LineStart(i) + Skip(LineStart(i)), a = i, z = i; if (a == LineEnd(i) && a > s) a--; if (a < text.Length && text[a] != '\n') { int k = Class(text[a]); z = a; while (a > s && Class(text[a - 1]) == k) a--; while (z < text.Length && Class(text[z]) == k) z++; } anchor = a; caret = z; tail = false; InvalidateVisual(); return; }
        if (e.ClickCount >= 3) { int i = ink.Hit(In(p), out _), s = LineStart(i); anchor = s + Skip(s); caret = LineEnd(i); InvalidateVisual(); return; } Place(p, (Keyboard.Modifiers & ModifierKeys.Shift) != 0); picking = CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); if (picking) { Place(p, true); return; } int h = ink.Rows.Count > 0 ? ink.Box(In(p)) : -1; Cursor = h >= 0 || ink.Rows.Count > 0 && ink.Link(In(p)) is not null && !IsKeyboardFocused ? Cursors.Hand : Fixed || Take is not null && !IsKeyboardFocused ? Cursors.Arrow : Cursors.IBeam; if (h != hot) { hot = h; InvalidateVisual(); } }
    protected override void OnMouseLeave(MouseEventArgs e) { hot = -1; InvalidateVisual(); base.OnMouseLeave(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (picking) { picking = false; ReleaseMouseCapture(); e.Handled = true; } } protected override void OnLostMouseCapture(MouseEventArgs e) => picking = false;
    protected override void OnMouseWheel(MouseWheelEventArgs e) { double most = ink.High - ActualHeight; if (Single || most <= 0) return; top = Math.Clamp(top - Math.Sign(e.Delta) * LineHigh * 2, 0, most); InvalidateVisual(); e.Handled = true; }

    // ---- caret and picture
    private void Wake() { lit = true; if (blink is { IsEnabled: true }) { blink.Stop(); blink.Start(); } }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e)
    {
        lit = true; if (IsKeyboardFocused) { uint t = GetCaretBlinkTime(); if (t is > 0 and < 5000) { blink ??= new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(t) }; blink.Tick -= Blink; blink.Tick += Blink; blink.Start(); } } else { blink?.Stop(); anchor = caret; } InvalidateVisual(); base.OnIsKeyboardFocusedChanged(e);
    }
    private void Blink(object? o, EventArgs e) { lit = !lit; InvalidateVisual(); } [DllImport("user32.dll")] private static extern uint GetCaretBlinkTime();
    public override bool Tick(double dt) { bool m = Go(ref pop, 0, 9, dt); if (m) InvalidateVisual(); return m; } /// <summary>For pictures: the caret is shown without a window.</summary>
    internal bool Show;
    protected override void Paint(DrawingContext d)
    {
        if (ActualWidth <= 0) return; ink.Set(text, Hand(ActualWidth)); double y = Single ? Math.Round((ActualHeight - ink.High) / 2) : -top, x = Single ? -top : 0; d.PushClip(new RectangleGeometry(new(-3, 0, ActualWidth + 6, ActualHeight))); bool here = IsKeyboardFocused || Show; if (text.Length == 0 && Ghost.Length > 0) { var g = M.Text(Ghost, Size, false, S.Soft, ActualWidth); d.DrawText(g, new(0, y + (LineHigh - g.Height) / 2)); }
        ink.Paint(d, new(x, y), top, top + ActualHeight, here ? Selected : default, here, hot, n => n == popped ? pop : 0); if (here && lit && !Fixed) { var c = ink.Place(caret, tail); double u = Math.Round(x + c.X) + (S.Contrast ? 0 : .0); d.DrawRectangle(Skin.Fill(S.Accent), null, new(Math.Min(u, ActualWidth + 1), y + c.Y + 1.5, 1.6, c.Height - 3)); }
        d.Pop(); if (!Single && ink.High > ActualHeight + 1 && ActualHeight > LineHigh * 1.5) { double h = Math.Max(16, ActualHeight * ActualHeight / ink.High), t = top / (ink.High - ActualHeight) * (ActualHeight - h); d.DrawRoundedRectangle(Skin.Fill(S.Soft, .55), null, new(ActualWidth + 3, t, 3, h), 1.5, 1.5); }
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new Voice(this);
    private sealed class Voice(Editor e) : FrameworkElementAutomationPeer(e), IValueProvider { protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Edit; protected override string GetNameCore() => e.Title; protected override string GetClassNameCore() => "Editor"; protected override bool IsControlElementCore() => true; protected override bool IsContentElementCore() => true; public override object? GetPattern(PatternInterface i) => i == PatternInterface.Value ? this : null; public void SetValue(string v) => e.Dispatcher.BeginInvoke(() => { e.anchor = 0; e.caret = e.text.Length; e.Paste(v); }); public string Value => e.text; public bool IsReadOnly => e.Fixed; }
}

/// <summary>The clipboard. Another program may hold it for a moment, so it is asked a few times.</summary>
internal static class Board
{
    /// <summary>For the tests: a clipboard of their own, the one of the person stays as it is.</summary>
    internal static string? Own; internal static bool Apart;
    public static bool Put(string s) { if (Apart) { Own = s; return true; } s = s.Replace("\n", Environment.NewLine); for (int i = 0; i < 6; i++) try { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, s), true); return true; } catch (COMException) { Thread.Sleep(15); } return false; }
    /// <summary>Words or files, whatever is there.</summary>
    public static (string? Text, string[]? Files) Things() { for (int i = 0; i < 6; i++) try { if (Clipboard.ContainsFileDropList()) return (null, [.. Clipboard.GetFileDropList().Cast<string>()]); return (Clipboard.ContainsText() ? Clipboard.GetText() : null, null); } catch (COMException) { Thread.Sleep(15); } return (null, null); }
    public static string? Text() { if (Apart) return Own; for (int i = 0; i < 6; i++) try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch (COMException) { Thread.Sleep(15); } return null; }
}

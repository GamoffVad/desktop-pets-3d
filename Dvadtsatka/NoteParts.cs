using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>A small sign to press; its name is said below the card.</summary>
internal sealed class SignButton(IDesk m, string title, Geometry sign, Func<bool>? on = null, bool danger = false, double size = 16, string? key = null) : Part(m, title), IHint
{
    private double lit = on?.Invoke() == true ? 1 : 0; protected override double Round => 8; public string? Hint => key is null ? Title : Title + "  " + key; public Geometry Sign_ { get; set; } = sign; protected override bool? Is => on?.Invoke(); public bool Solid { get; init; } protected override AutomationControlType Kind => on is null ? AutomationControlType.Button : AutomationControlType.CheckBox;
    public override bool Tick(double dt) { bool b = Go(ref lit, on?.Invoke() == true ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d) { if (Solid) d.DrawRoundedRectangle(Skin.Fill(S.Contrast || S.Look is not null ? S.Panel : Color.FromRgb(0x1C, 0x29, 0x34), .94), null, All, Round, Round); Plate(d, S.Card, 0); Sign(d, Sign_, Math.Round((ActualWidth - size) / 2), Math.Round((ActualHeight - size) / 2), size, Skin.Mix(Skin.Mix(S.Soft, danger ? S.Danger : S.Ink, Hover), S.Accent, lit), 1.5); }
}

/// <summary>A button with a word, slim.</summary>
internal sealed class Pill(IDesk m, string title, bool main = false, Geometry? sign = null, Func<bool>? on = null, double size = 13, string? hint = null) : Part(m, title), IHint
{
    private double lit = on?.Invoke() == true ? 1 : 0; protected override double Round => 9; public string? Hint => hint; protected override bool? Is => on?.Invoke(); protected override AutomationControlType Kind => on is null ? AutomationControlType.Button : AutomationControlType.RadioButton; public bool Bare { get; init; } /* only the sign is drawn */
    public override bool Tick(double dt) { bool b = Go(ref lit, on?.Invoke() == true ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double k = main ? 1 : lit, w = ActualWidth, h = ActualHeight; Plate(d, S.Card, 1, k); if (k > .01 && !S.Holo) { d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(S.Accent, S.Contrast ? S.Accent : Colors.White, .22 * Hover), k), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : null, All, Round, Round); }
        var ink = S.Holo ? S.Ink : Skin.Mix(S.Ink, S.OnAccent, k); if (Bare && sign is not null) { Sign(d, sign, (w - 15) / 2, (h - 15) / 2, 15, ink, 2); return; } double g = sign is null ? 0 : 15; var t = M.Text(Title, size, main, ink, Math.Max(10, w - g - 10)); double x = (w - t.Width - (g > 0 ? g + 5 : 0)) / 2; if (sign is not null) { Sign(d, sign, x, (h - g) / 2, g, ink, 1.6); x += g + 5; } d.DrawText(t, new(x, (h - t.Height) / 2));
    }
}

/// <summary>A word with a sign that says what the note has: its time, its file. The cross takes it away.</summary>
internal sealed class Chip : Part, IHint
{
    private readonly Func<string> text; private readonly Geometry sign; private readonly Action? cross; private readonly Func<bool>? strong; private double at; public bool Slim { get; init; } public string? Tip { get; init; } /* another sign for the moment: */ public Func<Geometry?>? Other { get; init; }
    public Chip(IDesk m, string title, Func<string> text, Geometry sign, Action? cross = null, Func<bool>? strong = null) : base(m, title) { this.text = text; this.sign = sign; this.cross = cross; this.strong = strong; } protected override double Round => 9; public string? Hint => cross is not null && at > .5 ? "Убрать" : Tip;
    /// <summary>For the self-test: do the words lose their end in a chip of this width?</summary>
    internal bool Cut(double w) { double all = M.Text(text(), Slim ? 12 : 12.5, false, S.Ink).Width; return Math.Abs(M.Text(text(), Slim ? 12 : 12.5, false, S.Ink, Math.Max(12, w - (Slim ? 18 : 28) - (cross is null ? 6 : 22))).Width - all) > .3; }
    protected internal override string Spoken => Title + ": " + text();
    public double Need => Math.Ceiling(M.Text(text(), Slim ? 12 : 12.5, false, S.Ink).WidthIncludingTrailingWhitespace) + 2 + (Slim ? 20 : 30) + (cross is null ? 4 : 20); private bool OnCross(Point p) => cross is not null && p.X > ActualWidth - 22; private bool down;
    protected override void OnMouseMove(MouseEventArgs e) { bool on = OnCross(e.GetPosition(this)); if (on != at > .5) { at = on ? 1 : 0; InvalidateVisual(); M.Stir(); } } protected override void OnMouseLeave(MouseEventArgs e) { at = 0; base.OnMouseLeave(e); } protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { down = OnCross(e.GetPosition(this)); base.OnMouseLeftButtonDown(e); }
    public override void Press() { if (down && at > .5) { down = false; cross!(); M.Stir(true); } else base.Press(); } public override bool Key(Key k) { if (cross is not null && k is System.Windows.Input.Key.Delete or System.Windows.Input.Key.Back && cross is not null) { cross(); M.Stir(true); return true; } down = false; return base.Key(k); }
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, x = Slim ? 0 : 9, g = Slim ? 13 : 14, f = Slim ? 12 : 12.5; bool lit = strong?.Invoke() ?? false; if (Slim) { if (Hover > .01) d.DrawRoundedRectangle(Skin.Fill(S.Hover, .7 * Hover), null, new(-5, 0, ActualWidth + 6, h), Round, Round); } else { Plate(d, S.Card, 1, lit ? .5 : 0); if (!S.Contrast && !S.Holo) d.DrawRoundedRectangle(Skin.Fill(S.Accent, lit ? .16 : .0), Skin.Line(S.Accent, 1, lit ? .5 : .16), new(.5, .5, ActualWidth - 1, h - 1), Round, Round); }
        var c = lit ? S.Accent : Skin.Mix(S.Soft, S.Ink, Hover); Sign(d, Other?.Invoke() ?? sign, x, Math.Round((h - g) / 2), g, S.Contrast ? S.Ink : S.Accent, 1.5); var t = M.Text(text(), f, false, S.Contrast ? S.Ink : Slim ? c : S.Ink, Math.Max(12, ActualWidth - x - g - 5 - (cross is null ? 6 : 22))); d.DrawText(t, new(x + g + 5, (h - t.Height) / 2)); if (cross is not null) Sign(d, Signs.Cross, ActualWidth - 20, (h - 13) / 2, 13, at > .5 ? S.Ink : S.Soft, 1.5);
    }
}

/// <summary>One of the six colours.</summary>
internal sealed class Dot(IDesk m, Glow g, Func<bool> chosen) : Part(m, Names[(int)g]), IHint
{
    private static readonly string[] Names = ["Голубой", "Зелёный", "Янтарный", "Розовый", "Сиреневый", "Белый"]; private double on = chosen() ? 1 : 0; protected override double Round => ActualHeight / 2; public string? Hint => Title; protected override bool? Is => chosen(); protected override AutomationControlType Kind => AutomationControlType.RadioButton;
    public override bool Tick(double dt) { bool b = Go(ref on, chosen() ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d) { var c = Skin.Glass(g, false, false).Accent; var p = new Point(ActualWidth / 2, ActualHeight / 2); double r = 5.5 + 1.1 * Hover; d.DrawEllipse(Skin.Fill(c, .22), null, p, r + 2.6, r + 2.6); d.DrawEllipse(Skin.Fill(c), null, p, r, r); if (on > .01) d.DrawEllipse(null, Skin.Line(S.Ink, 1.6, on), p, r + 3, r + 3); }
}

/// <summary>A line of the small menu of a card.</summary>
internal sealed class MenuLine(IDesk m, string title, Geometry sign, Func<bool>? on = null, bool danger = false) : Part(m, title)
{
    private double lit = on?.Invoke() == true ? 1 : 0; protected override double Round => 8; protected override bool? Is => on?.Invoke(); protected override AutomationControlType Kind => on is null ? AutomationControlType.Button : AutomationControlType.CheckBox; public override bool Tick(double dt) { bool b = Go(ref lit, on?.Invoke() == true ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d) { Plate(d, S.Card, 0); double h = ActualHeight; var c = Skin.Mix(Skin.Mix(S.Soft, danger ? S.Danger : S.Ink, Hover), S.Accent, lit); Sign(d, sign, 7, (h - 15) / 2, 15, c, 1.5); var t = M.Text(Title, 13, false, Skin.Mix(Skin.Mix(S.Ink, S.Soft, .25), danger ? S.Danger : S.Ink, Hover), ActualWidth - 50); d.DrawText(t, new(30, (h - t.Height) / 2)); if (on is not null && lit > .01) { d.PushOpacity(lit); Sign(d, Signs.Tick, ActualWidth - 22, (h - 14) / 2, 14, S.Accent, 1.8); d.Pop(); } }
}

/// <summary>A month to choose a day from.</summary>
internal sealed class Month : Part
{
    public const double Tall = 20 + 16 + 6 * 22; private readonly Func<DateTime?> get; private readonly Action<DateTime> set; private readonly Func<DateTime> now; private DateTime view, mark; private int hot = -1, side; private static readonly string[] Week = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];
    public Month(IDesk m, Func<DateTime?> get, Action<DateTime> set, Func<DateTime> now) : base(m, "День") { this.get = get; this.set = set; this.now = now; Look(); } protected override double Round => 8; public DateTime View => view;
    /// <summary>Turns to the month of the chosen day.</summary>
    public void Look() { mark = (get() ?? now()).Date; view = new(mark.Year, mark.Month, 1); InvalidateVisual(); }
    private double W => ActualWidth / 7; private DateTime First => view.AddDays(-(((int)view.DayOfWeek + 6) % 7)); private int Cell(Point p) { if (p.Y < 36 || p.X < 0 || p.X >= ActualWidth) return -1; int r = (int)((p.Y - 36) / 22), c = (int)(p.X / W); return r is >= 0 and < 6 && c is >= 0 and < 7 ? r * 7 + c : -1; } internal Point Middle(DateTime day) { int n = (int)(day.Date - First).TotalDays; return new((n % 7 + .5) * W, 36 + (n / 7 + .5) * 22); }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); int h = Cell(p), s = p.Y < 22 ? p.X > ActualWidth - 26 ? 1 : p.X > ActualWidth - 52 ? -1 : 0 : 0; if (h != hot || s != side) { hot = h; side = s; InvalidateVisual(); } } protected override void OnMouseLeave(MouseEventArgs e) { hot = -1; side = 0; InvalidateVisual(); base.OnMouseLeave(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { bool was = Held; base.OnMouseLeftButtonUp(e); if (was) Click(e.GetPosition(this)); } internal void Click(Point p) { if (p.Y < 22) { if (p.X > ActualWidth - 26) Turn(1); else if (p.X > ActualWidth - 52) Turn(-1); return; } if (Cell(p) is >= 0 and var c) Choose(First.AddDays(c)); }
    private void Turn(int n) { var v = view.AddMonths(n); if (v.AddMonths(1) <= now().Date) return; view = v; InvalidateVisual(); } private void Choose(DateTime d) { if (d < now().Date) return; mark = d; view = new(d.Year, d.Month, 1); set(d); InvalidateVisual(); M.Stir(true); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Turn(-Math.Sign(e.Delta)); e.Handled = true; } public override void Press() { }
    public override bool Key(Key k) { int n = k switch { System.Windows.Input.Key.Left => -1, System.Windows.Input.Key.Right => 1, System.Windows.Input.Key.Up => -7, System.Windows.Input.Key.Down => 7, _ => 0 }; if (n == 0) { if (k is System.Windows.Input.Key.PageUp or System.Windows.Input.Key.PageDown) { var q = mark.AddMonths(k == System.Windows.Input.Key.PageUp ? -1 : 1); Choose(q < now().Date ? now().Date : q); return true; } return false; } if (n == 7 && (int)(mark - First).TotalDays >= 35 || mark.AddDays(n) < now().Date) return false; Choose(mark.AddDays(n)); return true; }
    protected override void Paint(DrawingContext d)
    {
        var t = M.Text(view.ToString("MMMM yyyy", NoteDates.Ru) is var s ? char.ToUpper(s[0]) + s[1..] : "", 13, true, S.Ink); AutomationProperties.SetName(this, "День: " + (get()?.ToString("d MMMM yyyy", NoteDates.Ru) ?? "не выбран")); d.DrawText(t, new(4, (22 - t.Height) / 2)); bool early = view <= now().Date; Sign(d, Signs.Back, ActualWidth - 46, 3, 16, early ? S.Track : side < 0 ? S.Ink : S.Soft, 1.7); Sign(d, Signs.Next, ActualWidth - 22, 3, 16, side > 0 ? S.Ink : S.Soft, 1.7);
        for (int i = 0; i < 7; i++) { var w = M.Text(Week[i], 10.5, false, S.Soft); d.DrawText(w, new((i + .5) * W - w.Width / 2, 22)); } var today = now().Date; var on = get()?.Date;
        for (int i = 0; i < 42; i++) { var day = First.AddDays(i); var p = new Point((i % 7 + .5) * W, 36 + (i / 7 + .5) * 22); bool past = day < today, other = day.Month != view.Month, sel = day == on; var box = new Rect(p.X - 14, p.Y - 10, 28, 20); if (sel) d.DrawRoundedRectangle(Skin.Fill(S.Accent), null, box, 7, 7); else if (i == hot && !past) d.DrawRoundedRectangle(Skin.Fill(S.Hover), S.Contrast ? Skin.Line(S.Ink, 1) : null, box, 7, 7); if (day == today && !sel) d.DrawRoundedRectangle(null, Skin.Line(S.Accent, 1.1, .8), box, 7, 7); var n = M.Text(day.Day.ToString(), 12, sel || day == today, sel ? S.OnAccent : past ? S.Track : other ? Skin.Mix(S.Soft, S.Track, .45) : i % 7 > 4 ? S.Soft : S.Ink); d.DrawText(n, new(p.X - n.Width / 2, p.Y - n.Height / 2)); }
    }
}

/// <summary>A time of day: the wheel, the arrows or the digits set it.</summary>
internal sealed class Hours : Part
{
    private readonly Func<TimeSpan> get; private readonly Action<TimeSpan> set; public string? Lead { get; init; } /* a word before the time */ private bool minutes; private string typed = ""; private int hot = -1; protected override double Round => 9; public Hours(IDesk m, string title, Func<TimeSpan> get, Action<TimeSpan> set) : base(m, title) { this.get = get; this.set = set; Cursor = Cursors.Hand; }
    protected internal override string Spoken => $"{Title}: {get().Hours}:{get().Minutes:00}";
    private void Add(int h, int m) { int v = ((int)get().TotalMinutes + h * 60 + m) % 1440; if (v < 0) v += 1440; if (m != 0) v = v / 5 * 5; set(TimeSpan.FromMinutes(v)); InvalidateVisual(); M.Stir(true); } private bool Right_(Point p) => p.X > ActualWidth / 2;
    protected override void OnMouseMove(MouseEventArgs e) { int h = Right_(e.GetPosition(this)) ? 1 : 0; if (h != hot) { hot = h; InvalidateVisual(); } } protected override void OnMouseLeave(MouseEventArgs e) { hot = -1; InvalidateVisual(); base.OnMouseLeave(e); } protected override void OnMouseWheel(MouseWheelEventArgs e) { int s = Math.Sign(e.Delta); if (Right_(e.GetPosition(this))) Add(0, 5 * s); else Add(s, 0); e.Handled = true; }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { minutes = Right_(e.GetPosition(this)); typed = ""; base.OnMouseLeftButtonDown(e); } public override void Press() => InvalidateVisual();
    public override bool Key(Key k)
    {
        switch (k) { case System.Windows.Input.Key.Up: Step(1); return true; case System.Windows.Input.Key.Down: Step(-1); return true; case System.Windows.Input.Key.Left when minutes: minutes = false; typed = ""; InvalidateVisual(); return true; case System.Windows.Input.Key.Right when !minutes: minutes = true; typed = ""; InvalidateVisual(); return true; } int n = k is >= System.Windows.Input.Key.D0 and <= System.Windows.Input.Key.D9 ? k - System.Windows.Input.Key.D0 : k is >= System.Windows.Input.Key.NumPad0 and <= System.Windows.Input.Key.NumPad9 ? k - System.Windows.Input.Key.NumPad0 : -1; if (n < 0) return false; Digit(n); return true; void Step(int s) { typed = ""; if (minutes) Add(0, 5 * s); else Add(s, 0); }
    }
    private void Digit(int n)
    {
        typed += n; int v = int.Parse(typed), h = get().Hours, m = get().Minutes; if (!minutes) { if (v > 23) { v = n; typed = n.ToString(); } h = v; if (typed.Length == 2 || v > 2) { minutes = true; typed = ""; } } else { if (v > 59) { v = n; typed = n.ToString(); } m = v; if (typed.Length == 2 || v > 5) typed = ""; } set(new(h, m, 0)); InvalidateVisual(); M.Stir(true);
    }
    protected override void Paint(DrawingContext d)
    {
        var v = get(); Plate(d, S.Card); double c = ActualWidth / 2, h = ActualHeight; if (Lead is not null) { var w = M.Text(Lead, 13, false, S.Soft); d.DrawText(w, new(11, (h - w.Height) / 2)); } var a = M.Text(v.Hours.ToString(), 13, true, S.Ink); var b = M.Text(v.Minutes.ToString("00"), 13, true, S.Ink); var q = M.Text(":", 13, true, S.Soft); bool f = IsKeyboardFocused; int lit = f ? minutes ? 1 : 0 : hot; if (lit >= 0) { var z = lit == 0 ? new Rect(c - 7 - a.Width - 3, 4, a.Width + 6, h - 8) : new Rect(c + 4, 4, b.Width + 6, h - 8); d.DrawRoundedRectangle(Skin.Fill(S.Accent, f ? .34 : .16), null, z, 5, 5); }
        double y = (h - a.Height) / 2; d.DrawText(a, new(c - 7 - a.Width, y)); d.DrawText(q, new(c - q.Width / 2, y - 1)); d.DrawText(b, new(c + 7, y));
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace Dvadtsatka;

/// <summary>Has a few words to say about itself when the mouse rests on it.</summary>
internal interface IHint { string? Hint { get; } }

/// <summary>
/// A sheet of dark glass on the desktop with a light hologram in it: a note, a reminder, the box of the rover. It is put together from below by a beam that comes from a pet;
/// after that everything stands still, and a card that stands still costs nothing. Places are in units of 1/96 inch on the screen; the window is a little larger than the glass.
/// </summary>
internal abstract class Pane : FrameworkElement, IDesk
{
    internal const double Air = 12, Foot = 30; private double Corner => 12 * Skin.Bend; private readonly Holder view; private readonly List<(Part P, Rect R)> items = []; private readonly List<Part> all = []; private HwndSource? source; private Rect shown, goal; private Point origin; private bool ticking, reborn; private TimeSpan last;
    private double made, beam, over, sweep = 1, pulse, ringing, fly = -1, rest; private bool closing; private Point? from; private Point flyTo; private Rect flyFrom; private Part? under; private string hint = ""; private double hinting, wait; private Action? landed; private readonly Random rnd = new(1); private double clock;
    public Skin Skin { get; private set; } public Glow Glow { get; private set; } public bool Keys { get; private set; } public double Dpi { get; private set; } public event Action<Pane>? Gone; internal nint Handle => source?.Handle ?? 0; internal IReadOnlyList<(Part P, Rect R)> Items => items; public bool Closing => closing;
    /// <summary>The glass on the screen.</summary>
    public Rect Place => goal; public Rect Pixels => new(goal.X * Dpi, goal.Y * Dpi, goal.Width * Dpi, goal.Height * Dpi); protected double Over => over; /// <summary>Grows upwards: its lower edge stays above the pet.</summary>
    protected bool Upwards; protected bool CanSize; protected virtual bool OnTop => true; /// <summary>The part of the screen where it may stand.</summary>
    public Rect Area { get; set; } = new(0, 0, 1920, 1040); private readonly bool contrast, motion;

    protected Pane(string name, Glow glow, double dpi, bool contrast, bool motion)
    {
        this.contrast = contrast; this.motion = motion; Dpi = dpi; Glow = glow; Skin = Skin.Glass(glow, contrast, motion); Focusable = true; FocusVisualStyle = null; UseLayoutRounding = true; AutomationProperties.SetName(this, name); view = new Holder(this); AddVisualChild(view); AddLogicalChild(view); TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed); TextOptions.SetTextFormattingMode(this, Ink.Mode(dpi));
    }
    protected T Own<T>(T p) where T : Part { all.Add(p); view.Add(p); if (p is Editor e) e.Dpi = Dpi; return p; }
    public void Tint(Glow g) { if (g == Glow) return; Glow = g; Skin = Skin.Glass(g, contrast, motion); fill = null; Sweep(); foreach (var p in all) p.InvalidateVisual(); InvalidateVisual(); Stir(); }

    // ---- where things stand
    protected abstract double Lay(double w); protected void Put(Part p, double x, double y, double w, double h) => items.Add((p, new(x, y, w, h)));
    /// <summary>Puts everything in its place again, after a change of the text or of what is shown.</summary>
    public void Relay()
    {
        items.Clear(); double w = goal.Width, h = Math.Round(Lay(w)); goal = Hold(new(goal.X, Upwards ? goal.Bottom - h : goal.Y, w, h)); var on = items.Select(i => i.P).ToHashSet(); foreach (var p in all) p.Visibility = on.Contains(p) ? Visibility.Visible : Visibility.Collapsed;
        if (made < 1 || !Skin.Motion || Math.Abs(goal.Height - shown.Height) < 44 && Math.Abs(goal.Width - shown.Width) < 1) shown = goal; Fit(); view.InvalidateMeasure(); view.InvalidateArrange(); InvalidateVisual(); UIElementAutomationPeer.FromElement(this)?.InvalidatePeer(); Stir();
    }
    public void Stand(Rect r) { goal = Hold(r); Relay(); } protected void Widen(double w) { if (Math.Abs(w - goal.Width) < .5) return; goal.Width = w; Relay(); }
    /// <summary>Whole on the screen, on whole pixels.</summary>
    private Rect Hold(Rect r) { double P(double v) => Math.Round(v * Dpi) / Dpi; if (!CanLeave) { r.X = Math.Clamp(r.X, Area.Left + 4, Math.Max(Area.Left + 4, Area.Right - r.Width - 4)); r.Y = Math.Clamp(r.Y, Area.Top + 4, Math.Max(Area.Top + 4, Area.Bottom - r.Height - 4)); } return new(P(r.X), P(r.Y), r.Width, r.Height); }
    protected virtual bool CanLeave => held && moved;
    private void Fit()
    {
        var r = Rect.Union(shown, goal); if (Upwards && Grows > 0) { double t = Math.Max(Area.Top, goal.Bottom - Math.Max(goal.Height, Grows)); if (t < r.Top) r = new(r.X, t, r.Width, r.Bottom - t); } if (from is { } f && beam > 0) { r.Union(new Rect(f.X - 5, f.Y - 5, 10, 10)); }
        double l = Math.Floor((r.Left - Air) * Dpi) / Dpi, u = Math.Floor((r.Top - Air) * Dpi) / Dpi, w = Math.Ceiling((r.Right + Air - l) * Dpi) / Dpi, h = Math.Ceiling((r.Bottom + Foot - u) * Dpi) / Dpi; if (l == origin.X && u == origin.Y && w == Width && h == Height) return; origin = new(l, u); Width = w; Height = h; InvalidateMeasure(); InvalidateArrange(); InvalidateVisual();
        if (source is not null) SetWindowPos(source.Handle, 0, (int)Math.Round(l * Dpi), (int)Math.Round(u * Dpi), (int)Math.Round(w * Dpi), (int)Math.Round(h * Dpi), 0x0214);
    }
    /// <summary>How tall it may become: the room is there from the start, so the window need not jump when it grows upwards.</summary>
    protected virtual double Grows => 0;

    // ---- motion
    public void Stir(bool redraw = false) { if (redraw) foreach (var p in all) p.InvalidateVisual(); if (ticking || source is null) return; ticking = true; last = default; CompositionTarget.Rendering += Frame; }
    private void Frame(object? o, EventArgs e) { var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == default ? 1 / 60.0 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!Step(dt)) { ticking = false; CompositionTarget.Rendering -= Frame; } }
    /// <summary>A line of light runs over the glass once.</summary>
    protected void Sweep() { if (Skin.Motion && !Skin.Contrast) sweep = 0; } /// <summary>The edge breathes for some seconds: it is time.</summary>
    public void Ring(double seconds) { if (Skin.Motion) ringing = seconds; pulse = 1; InvalidateVisual(); Stir(); } public void Calm() { ringing = 0; Stir(); }
    protected static bool Run(ref double x, double to, double speed, double dt, bool motion) { if (x == to) return false; if (!motion) x = to; else { x += (to - x) * (1 - Math.Exp(-dt * speed)); if (Math.Abs(to - x) < .004) x = to; } return true; }
    protected virtual bool Alive(double dt) => false; protected virtual bool Awake => false;
    /// <summary>One frame. True while something moves; the self-test calls it too.</summary>
    internal bool Step(double dt)
    {
        clock += dt; bool m = false, paint = false; foreach (var (p, _) in items) m |= p.Tick(dt); m |= Alive(dt); bool near = IsMouseOver && !Keys || Awake; if (Run(ref over, near ? 1 : 0, 14, dt, Skin.Motion)) { m = paint = true; Shine(over); }
        if (fly >= 0)
        {
            fly = Skin.Motion ? Math.Min(1, fly + dt / .44) : 1; double k = fly * fly * (3 - 2 * fly), s = 1 - .9 * k, x = flyFrom.X + flyFrom.Width / 2 + (flyTo.X - flyFrom.X - flyFrom.Width / 2) * k, y = flyFrom.Y + flyFrom.Height / 2 + (flyTo.Y - flyFrom.Y - flyFrom.Height / 2) * k - Math.Sin(k * Math.PI) * 46; double cx = flyFrom.X + flyFrom.Width / 2 - origin0.X, cy = flyFrom.Y + flyFrom.Height / 2 - origin0.Y;
            RenderTransform = new ScaleTransform(s, s, cx, cy); Opacity = Math.Clamp((1 - fly) * 5, 0, 1); if (source is not null) SetWindowPos(source.Handle, 0, (int)Math.Round((x - cx) * Dpi), (int)Math.Round((y - cy) * Dpi), 0, 0, 0x0215); if (fly >= 1) { End(); return false; } return true;
        }
        if (closing) { made = Skin.Motion ? made - dt / .15 : 0; beam = 0; paint = m = true; if (made <= 0) { made = 0; End(); return false; } }
        else if (made < 1) { made = Skin.Motion ? Math.Min(1, made + dt / .36) : 1; if (from is not null) beam = Math.Min(1, beam + dt / .09); paint = m = true; if (made >= 1) { rest = .5; Built(); } }
        else if (beam > 0) { rest -= dt; if (rest <= 0) beam = Math.Max(0, beam - dt / .45); paint = m = true; if (beam == 0) Fit(); }
        if (shown != goal) { double k = Skin.Motion ? 1 - Math.Exp(-dt * 19) : 1; double L(double a, double b) => Math.Abs(b - a) < .4 ? b : a + (b - a) * k; double t = L(shown.Top, goal.Top), b = L(shown.Bottom, goal.Bottom); shown = new(L(shown.X, goal.X), t, L(shown.Width, goal.Width), Math.Max(1, b - t)); if (shown == goal) Fit(); view.Window(); paint = m = true; }
        if (sweep < 1) { sweep = Math.Min(1, sweep + dt / .7); paint = m = true; } if (ringing > 0) { ringing -= dt; pulse = .55 + .45 * Math.Cos(clock * 4.4); paint = m = true; } else if (pulse > 0 && pulse != Steady) { pulse += (Steady - pulse) * (1 - Math.Exp(-dt * 5)); if (Math.Abs(pulse - Steady) < .01) pulse = Steady; paint = m = true; }
        // the words about a sign come after a short rest of the mouse, and at once when it goes from sign to sign
        var part = Keys ? Keyboard.FocusedElement as Part : IsMouseOver ? Mouse.DirectlyOver as Part : null; string say = closing || part is not IHint h ? "" : h.Hint ?? ""; bool talk = say.Length > 0; if (talk) { under = part; if (hint != say) { hint = say; paint |= hinting > 0; } if (wait < .45) { wait += dt; m = true; } } else if (hinting == 0) wait = 0; if (Run(ref hinting, talk && wait >= .45 ? 1 : 0, 22, dt, Skin.Motion)) paint = m = true;
        if (paint) InvalidateVisual(); if (made < 1) view.Window(); return m;
    }
    protected virtual double Steady => 0; protected virtual void Built() { } /// <summary>How near the mouse is: tools come out of the glass.</summary>
    protected virtual void Shine(double k) { }
    private Point origin0;

    // ---- painting
    protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => view; protected override Size MeasureOverride(Size s) { var z = new Size(Width, Height); view.Measure(z); return z; } protected override Size ArrangeOverride(Size s) { view.Arrange(new(0, 0, Width, Height)); view.Window(); return new(Width, Height); }
    protected override HitTestResult? HitTestCore(PointHitTestParameters p) { var c = Glass; c.Inflate(CanSize ? 3 : 0, CanSize ? 3 : 0); return c.Contains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null; }
    private Rect Glass => new(shown.X - origin.X, shown.Y - origin.Y, shown.Width, shown.Height); private Brush? fill, lines, bottom; private Pen? edge;
    private void Mix()
    {
        LinearGradientBrush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; } static Color A(Color c, double a) => Color.FromArgb((byte)(255 * a), c.R, c.G, c.B); var s = Skin; if (s.Contrast) { fill = Skin.Fill(s.Panel); edge = Skin.Line(s.Edge, 2); return; } if (!s.Glassy) { fill = Skin.Fill(s.Panel, .985); edge = Skin.Line(Skin.Mix(s.Edge, s.Accent, .35), 1.2); return; }
        fill = s.Look is not null ? Down(A(Skin.Mix(s.Panel, Colors.White, .06), .93), A(s.Panel, .96)) : Down(A(Skin.Mix(Color.FromRgb(0x22, 0x32, 0x40), s.Accent, .05), .90), A(Color.FromRgb(0x12, 0x1B, 0x24), .93)); var r = new RadialGradientBrush(A(s.Accent, .17), A(s.Accent, 0)) { Center = new(.5, 1.05), GradientOrigin = new(.5, 1.05), RadiusX = .75, RadiusY = .8 }; r.Freeze(); bottom = r; edge = new Pen(Down(A(Skin.Mix(s.Accent, Colors.White, .55), .62), A(s.Accent, .30)), 1); edge.Freeze();
        double u = 1 / Dpi; int step = Math.Max(3, (int)Math.Round(2.6 * Dpi)); var t = new DrawingBrush(new GeometryDrawing(Skin.Fill(Skin.Mix(s.Accent, Colors.White, .4), .055), null, new RectangleGeometry(new(0, 0, 8 * u, u)))) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, 8 * u, step * u), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(0, 0, 8 * u, step * u), Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }; t.Freeze(); lines = t;
    }
    private static LinearGradientBrush Fade(Color c, double a, Point p, Point q, bool both) { var g = new LinearGradientBrush { StartPoint = p, EndPoint = q }; Color K(double v) => Color.FromArgb((byte)(255 * Math.Clamp(v, 0, 1)), c.R, c.G, c.B); if (both) { g.GradientStops.Add(new(K(0), 0)); g.GradientStops.Add(new(K(a), .5)); g.GradientStops.Add(new(K(0), 1)); } else { g.GradientStops.Add(new(K(a), 0)); g.GradientStops.Add(new(K(a * .16), 1)); } g.Freeze(); return g; }
    protected override void OnRender(DrawingContext d)
    {
        if (fill is null) Mix(); var c = Glass; if (c.Width < 2 || c.Height < 2 || made <= 0 && !Skin.Contrast) return; var s = Skin; double k = 1 - Math.Pow(1 - made, 2.2), cut = c.Bottom - c.Height * k, hum = made < 1 && Skin.Motion ? .72 + .28 * rnd.NextDouble() : 1; view.Opacity = hum;
        if (!s.Contrast)
        {
            if (beam > 0 && from is { } f0) Beam(d, new(f0.X - origin.X, f0.Y - origin.Y), new(c.X, cut, c.Width, c.Bottom - cut), beam * hum);
            if (pulse > .01) for (int i = 5; i >= 1; i--) { var q = c; q.Inflate(i * 1.5, i * 1.5); d.DrawRoundedRectangle(null, Skin.Line(s.Accent, 1.6, .17 * pulse * (6 - i) / 5 * made), q, Corner + i * 1.5, Corner + i * 1.5); }
            if (made < 1) d.PushClip(new RectangleGeometry(new(c.X - 20, cut, c.Width + 40, c.Bottom - cut + 30))); for (int i = 6; i >= 1; i--) { var q = c; q.Offset(0, 2); q.Inflate(i * 1.3 - 1, i * 1.3 - 1); d.DrawRoundedRectangle(Skin.Fill(Colors.Black, .055 * made), null, q, Corner + i, Corner + i); } if (made < 1) d.Pop();
        }
        var body = new Rect(c.X + .5, c.Y + .5, c.Width - 1, c.Height - 1); bool part = made < 1 && !s.Contrast; if (part) d.PushClip(new RectangleGeometry(new(c.X - 2, cut, c.Width + 4, c.Bottom - cut + 2))); if (hum < 1) d.PushOpacity(hum);
        d.DrawRoundedRectangle(fill, null, body, Corner, Corner);
        if (!s.Contrast)
        {
            if (s.Glassy) { d.DrawRoundedRectangle(bottom, null, body, Corner, Corner); d.DrawRoundedRectangle(lines, null, body, Corner, Corner); } else s.Cloth(d, body, Corner); if (over > 0 || pulse > 0) d.DrawRoundedRectangle(null, Skin.Line(s.Accent, 1.2, Math.Clamp(.42 * over + .8 * pulse, 0, 1)), body, Corner, Corner); if (s.Glassy) d.DrawLine(Skin.Line(Colors.White, 1, .20), new(c.X + Corner, c.Y + 1.5), new(c.Right - Corner, c.Y + 1.5));
            if (sweep < 1) { double y = c.Bottom + 14 - (c.Height + 28) * sweep; d.PushClip(new RectangleGeometry(body, Corner, Corner)); d.DrawRectangle(Fade(s.Accent, .26 * Math.Sin(sweep * Math.PI), new(0, 0), new(0, 1), true), null, new(c.X, y - 14, c.Width, 28)); d.Pop(); }
        }
        d.DrawRoundedRectangle(null, edge, body, Corner, Corner); d.PushTransform(new TranslateTransform(goal.X - origin.X, goal.Y - origin.Y)); Face(d); d.Pop(); if (hum < 1) d.Pop(); if (part) d.Pop();
        if (part) { d.DrawRectangle(Fade(s.Accent, .55, new(0, 1), new(0, 0), false), null, new(c.X + 2, cut, c.Width - 4, Math.Min(12, c.Bottom - cut))); d.DrawRectangle(Fade(Skin.Mix(s.Accent, Colors.White, .5), 1, new(0, 0), new(1, 0), true), null, new(c.X - 6, cut - 1, c.Width + 12, 2)); }
        if (hinting > 0 && hint.Length > 0) { var t = Text(hint, 11.5, false, s.Contrast ? s.Ink : Skin.Mix(s.Soft, s.Ink, .6)); double w = t.Width + 14, x = c.X + c.Width / 2 - w / 2; if (under is not null && items.FirstOrDefault(i => i.P == under) is { P: not null } it) x = Math.Clamp(goal.X - origin.X + it.R.X + it.R.Width / 2 - w / 2, 2, Math.Max(2, Width - w - 2)); d.PushOpacity(hinting); d.DrawRoundedRectangle(Skin.Fill(s.Contrast || s.Look is not null ? s.Panel : Color.FromRgb(0x12, 0x1B, 0x24), .95), Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, s.Contrast ? 1 : .35), new(x + .5, c.Bottom + 5.5, w, 20), 7, 7); d.DrawText(t, new(x + 7, c.Bottom + 5.5 + (20 - t.Height) / 2)); d.Pop(); }
    }
    /// <summary>What lies directly on the glass, without being a thing to press.</summary>
    protected virtual void Face(DrawingContext d) { }
    /// <summary>The light of the projector: a cone from the pet to the nearest edge of the card, with thin sheets that run in it.</summary>
    private void Beam(DrawingContext d, Point f, Rect c, double k)
    {
        Point a, b; if (f.Y >= c.Bottom - 2) (a, b) = (new(c.Left + 8, c.Bottom), new(c.Right - 8, c.Bottom)); else if (f.Y <= c.Top + 2) (a, b) = (new(c.Left + 8, c.Top), new(c.Right - 8, c.Top)); else if (f.X < c.Left) (a, b) = (new(c.Left, c.Top + 8), new(c.Left, c.Bottom - 8)); else if (f.X > c.Right) (a, b) = (new(c.Right, c.Top + 8), new(c.Right, c.Bottom - 8)); else return;
        var mid = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2); var br = Fade(Skin.Accent, .13 * k, f, mid, false).Clone(); br.MappingMode = BrushMappingMode.Absolute; br.Freeze(); for (int i = 0; i < 7; i++) { double q = 1 - i * .125; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(f, true, true); x.LineTo(mid + (a - mid) * q, false, false); x.LineTo(mid + (b - mid) * q, false, false); } g.Freeze(); d.DrawGeometry(br, null, g); } /* cones in one another: the light has no hard edge */ var way = b - a; double depth = (mid - f).Length; if (depth < 3) return;
        for (int i = 0; i < 7; i++) { double u = (i + .5) / 7 + .03 * Math.Sin(clock * 2.3 + i * 1.7); var p = a + way * u; d.DrawLine(new Pen(Skin.Fill(Skin.Accent, .16 * k * (.6 + .4 * Math.Sin(clock * 7 + i * 2.1))), 1.1), f, p); }
        for (int i = 0; i < 4; i++) { double u = (clock * .9 + i / 4.0) % 1; Point p = f + (a - f) * u, q = f + (b - f) * u; if ((q - p).Length < 2) continue; bool level = Math.Abs(p.Y - q.Y) < 1; d.DrawRectangle(Fade(Skin.Accent, .5 * k * (1 - u), new(0, 0), level ? new(1, 0) : new(0, 1), true), null, level ? new Rect(p.X, p.Y - .6, q.X - p.X, 1.2) : new Rect(new(p.X - .6, p.Y), new Point(q.X + .6, q.Y))); } d.DrawEllipse(Skin.Fill(Colors.White, .55 * k), null, f, 2.4, 2.4); d.DrawEllipse(Skin.Fill(Skin.Accent, .30 * k), null, f, 5, 5);
    }
    public FormattedText Text(string s, double size, bool bold, Color c, double max = 0) { var t = new FormattedText(s, NoteDates.Ru, FlowDirection.LeftToRight, Skin.Face(bold) ?? (bold ? Bold : Plain), size, Skin.Fill(c), null, Skin.Face(bold) is null ? Ink.Mode(Dpi) : TextFormattingMode.Ideal, Dpi); if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; } return t; }
    private static readonly FontFamily Family = new("Segoe UI Variable Text, Segoe UI"); private static readonly Typeface Plain = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); public void Film(string name, Action<ImageSource[]> ready) { }

    // ---- mouse: the glass itself is the handle to move it, its edges change the size
    [Flags] private enum Side { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }
    private bool held, moved; private Side side; private Native.POINT press; private Rect start; private Action? click; /// <summary>Lets the owner pull the card to an edge or to another card.</summary>
    public Func<Pane, Rect, Rect>? Magnet; public Action<Pane>? Dropped; protected bool Held => held;
    private Side Near(Point p) { if (!CanSize) return Side.None; var c = Glass; const double z = 5; var s = Side.None; if (p.X < c.Left + z - 1) s |= Side.Left; if (p.X > c.Right - z) s |= Side.Right; if (p.Y > c.Bottom - z) s |= Side.Bottom; return s; }
    protected void Take(MouseButtonEventArgs e, Action? then) { held = true; moved = false; click = then; press = Native.Cursor; start = goal; side = Near(e.GetPosition(this)); CaptureMouse(); e.Handled = true; }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (!e.Handled) { if (Keyboard.FocusedElement is Editor) Keyboard.Focus(this); Take(e, e.ClickCount == 2 && side == Side.None ? Twice : null); } }
    protected virtual void Twice() { } protected virtual void Sized(double w, double? h) { }
    protected override void OnPreviewMouseMove(MouseEventArgs e) { if (Keys && !held) { var c = Native.Cursor; if (Math.Abs(c.X - keyAt.X) + Math.Abs(c.Y - keyAt.Y) > 3) { Keys = false; Stir(); } } }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!held) { var n = Mouse.DirectlyOver == this ? Near(e.GetPosition(this)) : Side.None; Cursor = n switch { Side.Left or Side.Right => Cursors.SizeWE, Side.Bottom => Cursors.SizeNS, Side.Bottom | Side.Right => Cursors.SizeNWSE, Side.Bottom | Side.Left => Cursors.SizeNESW, _ => Cursors.Arrow }; return; }
        var c = Native.Cursor; if (!moved && Math.Abs(c.X - press.X) + Math.Abs(c.Y - press.Y) < 5) return; moved = true; Shift((c.X - press.X) / Dpi, (c.Y - press.Y) / Dpi);
    }
    /// <summary>The mouse has gone this far since the press.</summary>
    internal void Shift(double dx, double dy)
    {
        if (side != Side.None) { double w = side.HasFlag(Side.Right) ? start.Width + dx : side.HasFlag(Side.Left) ? start.Width - dx : start.Width; double? h = side.HasFlag(Side.Bottom) ? start.Height + dy : null; if (side.HasFlag(Side.Left)) { double right = start.Right; Sized(w, h); goal.X = Math.Round((right - goal.Width) * Dpi) / Dpi; shown = goal; Fit(); InvalidateArrange(); } else Sized(w, h); return; }
        var r = start; r.Offset(dx, dy); r.Size = goal.Size; if (Magnet is not null && (Keyboard.Modifiers & ModifierKeys.Alt) == 0) r = Magnet(this, r); r.X = Math.Round(r.X * Dpi) / Dpi; r.Y = Math.Round(r.Y * Dpi) / Dpi; var by = r.TopLeft - goal.TopLeft; goal.Offset(by); shown.Offset(by); from = null; beam = 0; double l = origin.X, u = origin.Y; Fit(); if (source is not null && l + by.X == origin.X && u + by.Y == origin.Y) { }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!held) return; held = false; ReleaseMouseCapture(); if (!moved) click?.Invoke(); else { moved = false; Settle(); Dropped?.Invoke(this); } e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { if (e.OriginalSource != this || !held) return; held = false; if (moved) { moved = false; Settle(); Dropped?.Invoke(this); } }
    protected override void OnMouseEnter(MouseEventArgs e) => Stir(); protected override void OnMouseLeave(MouseEventArgs e) => Stir();
    /// <summary>After a drag: the screen it stands on now may be another one, with another scale.</summary>
    private void Settle() { var p = Pixels; int cx = (int)(p.X + p.Width / 2), cy = (int)(p.Y + p.Height / 2); var a = Native.WorkArea(cx, cy); double k = Native.Scale(cx, cy); Area = new(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k); if (Math.Abs(k - Dpi) > .001 || reborn) Rescale(k, p); goal = Hold(goal); shown = goal; Fit(); InvalidateArrange(); }
    private void Rescale(double k, Rect p) { reborn = false; Dpi = k; goal = new(p.X / k, p.Y / k, goal.Width, goal.Height); shown = goal; origin = new(double.NaN, 0); fill = null; TextOptions.SetTextFormattingMode(this, Ink.Mode(k)); foreach (var x in all.OfType<Editor>()) x.Dpi = k; if (source is { } s) { source = null; s.RemoveHook(Hook); s.RootVisual = null; s.Dispose(); items.Clear(); double h = Math.Round(Lay(goal.Width)); goal.Height = shown.Height = h; Fit(); Window(false); } Relay(); }

    // ---- keyboard
    private Native.POINT keyAt; protected virtual void Back() => Close(); protected virtual bool Extra(Key k, ModifierKeys m) => false;
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key; var m = Keyboard.Modifiers; if (k == System.Windows.Input.Key.F4 && (m & ModifierKeys.Alt) != 0) { e.Handled = true; Close(); return; } var here = Keyboard.FocusedElement as Part; if (here is not null && !items.Any(i => i.P == here)) here = null; if (Extra(k, m)) { e.Handled = true; return; }
        if (here is Editor ed && k != System.Windows.Input.Key.Tab) { if (ed.Act(k, m)) e.Handled = true; else if (k == System.Windows.Input.Key.Escape) { e.Handled = true; Back(); } else if (ed.Single && k is System.Windows.Input.Key.Down or System.Windows.Input.Key.Up) { e.Handled = true; Move(k, here); } return; }
        if (here is not null && here.Key(k)) { e.Handled = true; Keys = true; keyAt = Native.Cursor; Stir(); return; } if (k == System.Windows.Input.Key.Escape) { e.Handled = true; Back(); return; } if (k is not (System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Tab)) return; e.Handled = true; Move(k, here);
    }
    private void Move(Key k, Part? here)
    {
        Keys = true; keyAt = Native.Cursor; var list = items.Where(i => i.P.IsHitTestVisible).ToList(); if (list.Count == 0) return; int at = list.FindIndex(i => i.P == here); Part? to = at < 0 ? list[0].P : k == System.Windows.Input.Key.Tab ? list[(at + ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? list.Count - 1 : 1)) % list.Count].P : PetMenu.Near(list, list[at].R, k); if (to is not null) Keyboard.Focus(to); Stir();
    }

    // ---- window
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint w, nint after, int x, int y, int cx, int cy, uint flags); [DllImport("user32.dll")] private static extern bool ShowWindow(nint w, int c);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern bool SetWindowText(nint w, string s);
    /// <summary>The name that Windows and a screen reader see.</summary>
    protected void Call(string name) { AutomationProperties.SetName(this, name); if (source is not null) SetWindowText(source.Handle, name); }
    /// <summary>light: where the beam starts, on the screen; null: it appears without one.</summary>
    public void Show(bool active, Point? light = null) { from = Skin.Motion && !Skin.Contrast ? light : null; beam = from is null ? 0 : .01; made = 0; Fit(); Window(active); Stir(); }
    private void Window(bool active)
    {
        var p = new HwndSourceParameters(AutomationProperties.GetName(this)) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | (OnTop ? 8 : 0), PositionX = (int)Math.Round(origin.X * Dpi), PositionY = (int)Math.Round(origin.Y * Dpi), Width = (int)Math.Round(Width * Dpi), Height = (int)Math.Round(Height * Dpi), UsesPerPixelOpacity = true, TreatAncestorsAsNonClientArea = false };
        source = new HwndSource(p) { SizeToContent = SizeToContent.Manual }; source.CompositionTarget!.BackgroundColor = Colors.Transparent; source.RootVisual = this; source.AddHook(Hook); source.DpiChanged += (_, e) => { e.Handled = true; reborn = true; if (!held) Dispatcher.BeginInvoke(Settle); }; Level(); ShowWindow(source.Handle, 4); if (active) Activate();
    }
    public void Activate() { if (source is null) return; LayeredWindow.SetForegroundWindow(source.Handle); Keyboard.Focus(First ?? (IInputElement)this); } protected virtual Part? First => null;
    /// <summary>Above all windows, or below all of them.</summary>
    public void Level(bool? top = null) { if (source is not null) SetWindowPos(source.Handle, top ?? OnTop ? -1 : 1, 0, 0, 0, 0, 0x0013); } public bool Away { get; private set; } public void Aside(bool away) { if (away == Away || source is null) return; Away = away; ShowWindow(source.Handle, away ? 0 : 4); }
    private nint Hook(nint w, int m, nint a, nint b, ref bool done)
    {
        switch (m) { case 0x0006: if ((a & 0xFFFF) == 0) { Keys = false; Left(); if (!OnTop) Dispatcher.BeginInvoke(() => Level()); } break; case 0x0010: done = true; Close(); break; } return 0;
    }
    /// <summary>The person works in another window now.</summary>
    protected virtual void Left() { }
    /// <summary>It folds into a small light and flies to a place on the screen: into the box of the rover.</summary>
    public void FlyTo(Point at, Action? then = null) { if (closing) return; closing = true; landed = then; if (source is null || !Skin.Motion || Skin.Contrast) { End(); return; } shown = goal; from = null; beam = 0; Fit(); flyFrom = goal; flyTo = at; origin0 = origin; fly = 0; IsHitTestVisible = false; Sweep(); Stir(); }
    public virtual void Close() { if (closing) return; closing = true; if (source is null) { End(); return; } IsHitTestVisible = false; Stir(); }
    private void End() { ticking = false; CompositionTarget.Rendering -= Frame; var s = source; source = null; closing = true; landed?.Invoke(); landed = null; Gone?.Invoke(this); if (s is not null) { s.RemoveHook(Hook); s.Dispose(); } }
    /// <summary>For the pictures of the self-test: as if it had been put together long ago.</summary>
    internal void Ready(double m = 1, Point? light = null) { made = m; from = light; beam = light is null ? 0 : 1; if (m >= 1) shown = goal; origin = new(double.NaN, 0); Fit(); Shine(over = Awake ? 1 : over); view.Window(); InvalidateVisual(); } internal void Hovered(double k) { over = k; Shine(k); InvalidateVisual(); } internal void Told(Part p, string s) { under = p; hint = s; hinting = 1; InvalidateVisual(); } internal (Point Origin, Rect Shown, double Made, double Beam) Inside => (origin, shown, made, beam);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer(Pane m) : FrameworkElementAutomationPeer(m) { protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane; protected override bool IsControlElementCore() => true; }

    /// <summary>Holds the parts and lets out only what is on the glass already put together.</summary>
    private sealed class Holder(Pane m) : FrameworkElement
    {
        private readonly List<Part> parts = []; public void Add(Part p) { parts.Add(p); AddVisualChild(p); AddLogicalChild(p); } protected override int VisualChildrenCount => parts.Count; protected override Visual GetVisualChild(int i) => parts[i];
        protected override Size MeasureOverride(Size s) { foreach (var (p, r) in m.items) p.Measure(r.Size); return s; } protected override Size ArrangeOverride(Size s) { double x = m.goal.X - m.origin.X, y = m.goal.Y - m.origin.Y; foreach (var (p, r) in m.items) p.Arrange(new(r.X + x, r.Y + y, r.Width, r.Height)); return s; }
        public void Window() { var c = m.Glass; if (c.Width < 3 || c.Height < 3) { Clip = Geometry.Empty; return; } double k = m.made >= 1 ? 1 : 1 - Math.Pow(1 - m.made, 2.2), cut = c.Bottom - c.Height * k; var g = new RectangleGeometry(new(c.X + 1, Math.Max(c.Y + 1, cut), c.Width - 2, Math.Max(0, c.Bottom - 1 - Math.Max(c.Y + 1, cut))), k >= 1 ? m.Corner - 1 : 0, k >= 1 ? m.Corner - 1 : 0); g.Freeze(); Clip = g; }
        protected override AutomationPeer OnCreateAutomationPeer() => new Sheet.Shell(this);
    }
}

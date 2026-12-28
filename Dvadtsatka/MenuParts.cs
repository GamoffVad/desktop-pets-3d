using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Colours of the menu. Dark is the glass of the robot's face, light is its porcelain; the accent belongs to the pet. High contrast takes the colours the person chose in Windows.</summary>
internal sealed record Skin(Color Panel, Color Edge, Color Card, Color Hover, Color Ink, Color Soft, Color Track, Color Danger, Color Accent, Color OnAccent, bool Contrast, bool Motion)
{
    /// <summary>The dress of a series from a file; null: the robots.</summary>
    public Look? Look { get; init; } public double Bend => Contrast ? 1 : Look?.Round ?? 1; public bool Glassy => Look is null || Look.Cloth == Dvadtsatka.Look.Of.Glass;
    private static Color C(uint x) => Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x);
    public static Skin For(string kind, bool light, bool contrast, bool motion)
    {
        if (contrast) return new(SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.WindowColor, SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor, true, motion);
        if (Pack.Find(kind) is { } guest) { var s = guest.Pack.Look.Menu(light, motion); return guest.Accent is { } own && Look.Clear(own, s.Panel) >= 3 && Look.Clear(own, s.Card) >= 3 ? s with { Accent = own, OnAccent = Look.Clear(own, Colors.White) >= 4.5 ? Colors.White : Colors.Black } : s; }
        var (dark, day) = kind switch { "navigator" => (0xFFB05Cu, 0xA4500Eu), "rover" => (0x86E3A6u, 0x1D7443u), _ => (0x4CD2FAu, 0x08718Fu) };
        return light ? new(C(0xF6F3EE), C(0xD9D3C8), C(0xFFFFFF), C(0xE9E4DB), C(0x1B2126), C(0x59636C), C(0xBDB6AA), C(0xB4341F), C(day), C(0xFFFFFF), false, motion)
                     : new(C(0x15191D), C(0x323B43), C(0x20262C), C(0x2D363E), C(0xF3F0EA), C(0xA9B3BB), C(0x47525C), C(0xFF8570), C(dark), C(0x0B1B21), false, motion);
    }
    /// <summary>The colours of a note: dark glass, the light in it has the colour of the note.</summary>
    public static Skin Glass(Glow g, bool contrast, bool motion) => contrast ? For("", false, true, motion) : Look.Now is { } own ? own.Sheet(g, motion) : new(C(0x17222D), C(0x9FC4DC), C(0x263541), C(0x344753), C(0xF3F6F8), C(0xA7B6C2), C(0x4A5C69), C(0xFF8570), C(g switch { Glow.Mint => 0x86E3A6u, Glow.Amber => 0xFFB95Eu, Glow.Rose => 0xFF93AAu, Glow.Violet => 0xBCA6FFu, Glow.White => 0xE6EDF2u, _ => 0x5CD8FAu }), C(0x0C1A21), false, motion);
    /// <summary>The letters of the series; null: the usual ones.</summary>
    public Typeface? Face(bool bold) => Contrast || Look?.Font is not { } f ? null : new(f, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
    /// <summary>The surface over the bare colour: fibres of paper and an inner line as if drawn by hand, or a shine of glass.</summary>
    public void Cloth(DrawingContext d, Rect r, double round, double strong = 1)
    {
        if (Contrast || Look is null || Look.Cloth == Dvadtsatka.Look.Of.Plain) return; if (Look.Cloth == Dvadtsatka.Look.Of.Glass) { var g = new LinearGradientBrush(Color.FromArgb((byte)(26 * strong), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90); g.Freeze(); d.DrawRoundedRectangle(g, null, r, round, round); return; }
        d.DrawRoundedRectangle(Fibres(Ink), null, r, round, round); double i = Math.Min(4, r.Width / 20); var q = new Rect(r.X + i, r.Y + i, Math.Max(1, r.Width - 2 * i), Math.Max(1, r.Height - 2 * i)); d.DrawRoundedRectangle(null, Line(Edge, 1, .38 * strong), q, Math.Max(1, round - i), Math.Max(1, round - i));
    }
    private static (Color, Brush)? kept; private static Brush Fibres(Color ink)
    {
        if (kept is { } k && k.Item1 == ink) return k.Item2; const int n = 256; var px = new byte[n * n * 4]; var rnd = new Random(7); void Dot(int x, int y, double a) { int o = ((y & 255) * n + (x & 255)) * 4; byte v = (byte)Math.Clamp(px[o + 3] + 255 * a, 0, 60); px[o + 3] = v; px[o] = (byte)(ink.B * v / 255); px[o + 1] = (byte)(ink.G * v / 255); px[o + 2] = (byte)(ink.R * v / 255); }
        for (int i = 0; i < n * n; i++) if (rnd.Next(5) == 0) Dot(i % n, i / n, .012 + .02 * rnd.NextDouble()); for (int f = 0; f < 90; f++) { double x = rnd.Next(n), y = rnd.Next(n), a = rnd.NextDouble() * 7; for (int j = 0; j < 9 + f % 16; j++) { Dot((int)x, (int)y, .035); x += Math.Cos(a); y += Math.Sin(a); a += (rnd.NextDouble() - .5) * .5; } }
        var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4); b.Freeze(); var br = new ImageBrush(b) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, n, n) }; br.Freeze(); kept = (ink, br); return br;
    }
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    public static Brush Fill(Color c, double alpha = 1) { var b = new SolidColorBrush(Color.FromArgb((byte)(c.A * Math.Clamp(alpha, 0, 1)), c.R, c.G, c.B)); b.Freeze(); return b; }
    public static Pen Line(Color c, double w, double alpha = 1) { var p = new Pen(Fill(c, alpha), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
}

/// <summary>Signs of the menu, drawn for it on a 24 by 24 grid.</summary>
internal static class Signs
{
    private static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    public static readonly Geometry
        Die = G("M12 2.4 L20.4 7.2 V16.8 L12 21.6 L3.6 16.8 V7.2 Z M12 7.4 L16.9 15.6 H7.1 Z M12 2.4 V7.4 M20.4 16.8 L16.9 15.6 M3.6 16.8 L7.1 15.6"),
        Come = G("M10.4 5.2 L19.6 13.4 L14.9 13.9 L17.4 19 L14.9 20.2 L12.5 15.1 L10.4 17.6 Z M2.8 7.4 H6.4 M2.8 12 H7 M2.8 16.6 H6.4"),
        Bite = G("M3.4 9.2 C6 4.2 18 4.2 20.6 9.2 M3.4 9.2 L6.6 12.4 L9.4 9.6 L12 12.6 L14.6 9.6 L17.4 12.4 L20.6 9.2 M4.2 15.4 C7.4 20.6 16.6 20.6 19.8 15.4"),
        Fur = G("M4 19 C4 9 8 4 12 4 C16 4 20 9 20 19 M8 13 L9.6 16 L11.2 13 M12.8 13 L14.4 16 L16 13 M4 19 L6.6 16.6 L9.3 19.4 L12 16.8 L14.7 19.4 L17.4 16.6 L20 19"),
        Compass = G("M12 3.2 A8.8 8.8 0 1 1 11.99 3.2 Z M15.9 8.1 L13.5 13.5 L8.1 15.9 L10.5 10.5 Z"),
        Parcel = G("M12 2.8 L20.2 7 V17 L12 21.2 L3.8 17 V7 Z M3.8 7 L12 11.2 L20.2 7 M12 11.2 V21.2 M7.9 4.9 L16.1 9.1 V12.6"),
        Hide = G("M4 14.6 V18 A2 2 0 0 0 6 20 H18 A2 2 0 0 0 20 18 V14.6 M12 4 V14.4 M7.6 10.2 L12 14.6 L16.4 10.2"),
        Show = G("M4 14.6 V18 A2 2 0 0 0 6 20 H18 A2 2 0 0 0 20 18 V14.6 M12 14.6 V4 M7.6 8.4 L12 4 L16.4 8.4"),
        Exit = G("M12 3.6 V11.6 M7.2 6.4 A7.6 7.6 0 1 0 16.8 6.4"),
        Back = G("M14.6 5.4 L8 12 L14.6 18.6"), Next = G("M9.6 6 L15.6 12 L9.6 18"), Tick = G("M5.6 12.6 L10 17 L18.6 7.6"),
        Clock = G("M12 3.6 A8.4 8.4 0 1 1 11.99 3.6 Z M12 7.4 V12.2 L15.4 14.2"), Bell = G("M5.4 17 H18.6 C17 15.4 17 13.6 17 11 A5 5 0 0 0 7 11 C7 13.6 7 15.4 5.4 17 Z M10 19.6 A2.2 2.2 0 0 0 14 19.6 M12 4 V6"), List = G("M4 6.2 L5.8 8 L8.8 4.8 M12 6.6 H20 M4 12.8 L5.8 14.6 L8.8 11.4 M12 13.2 H20 M4.4 19.6 H8.4 M12 19.6 H20"),
        Pin = G("M9 4 H15 L14.4 10 L17.4 13.4 H6.6 L9.6 10 Z M12 13.4 V20.4"), Dots = G("M5.6 12 A.6 .6 0 1 1 5.59 12 Z M12 12 A.6 .6 0 1 1 11.99 12 Z M18.4 12 A.6 .6 0 1 1 18.39 12 Z"), Cross = G("M6.4 6.4 L17.6 17.6 M17.6 6.4 L6.4 17.6"), Bin = G("M4.6 7 H19.4 M9.4 7 V4.4 H14.6 V7 M6.4 7 L7.4 20 H16.6 L17.6 7 M10.2 10.6 V16.4 M13.8 10.6 V16.4"), Plus = G("M12 5 V19 M5 12 H19"),
        Search = G("M10.6 4.4 A6.2 6.2 0 1 1 10.59 4.4 Z M15.2 15.2 L20 20"), Page = G("M6 3.6 H14 L18.6 8.2 V20.4 H6 Z M14 3.6 V8.2 H18.6 M9 12.4 H15.4 M9 16 H15.4"), Link = G("M10 14 L14 10 M11 7.6 L13.4 5.2 A3.7 3.7 0 0 1 18.8 10.6 L16.4 13 M13 16.4 L10.6 18.8 A3.7 3.7 0 0 1 5.2 13.4 L7.6 11"), Fold = G("M6 14.6 L12 8.6 L18 14.6"), Unfold = G("M6 9.4 L12 15.4 L18 9.4"),
        Star = G("M12 3.4 L14.6 9 L20.6 9.7 L16.1 13.8 L17.4 19.8 L12 16.8 L6.6 19.8 L7.9 13.8 L3.4 9.7 L9.4 9 Z"), Layers = G("M12 4 L20.4 8.6 L12 13.2 L3.6 8.6 Z M4.4 12.6 L12 16.8 L19.6 12.6 M4.4 16.2 L12 20.4 L19.6 16.2"), Undo = G("M8.4 4.6 L4.4 8.6 L8.4 12.6 M4.4 8.6 H14.4 A5 5 0 0 1 14.4 19 H9"), Copy = G("M8.6 8.6 H19.6 V20 H8.6 Z M15.4 8.6 V4.4 H4.4 V15.6 H8.6"), Repeat = G("M5 11 A7 7 0 0 1 18 8.6 M18.4 4.6 V8.8 H14.2 M19 13 A7 7 0 0 1 6 15.4 M5.6 19.4 V15.2 H9.8"), Box = G("M4 9 H20 V19.6 H4 Z M4 9 L6 4.6 H18 L20 9 M9.4 13 H14.6"), Note = G("M5 4.4 H19 V14.4 L14 19.6 H5 Z M19 14.4 H14 V19.6 M8.4 8.6 H15.6 M8.4 12 H12.4");
}

/// <summary>What the parts stand on: the menu of a pet or the card of a note.</summary>
internal interface IDesk { Skin Skin { get; } /* the last thing used was the keyboard */ bool Keys { get; } void Stir(bool redraw = false); FormattedText Text(string s, double size, bool bold, Color c, double max = 0); void Film(string name, Action<ImageSource[]> ready); }

/// <summary>One thing in the menu that can be pressed. Everything is painted here; hovering, pressing and focus are numbers that run to their goal.</summary>
internal abstract class Part : FrameworkElement
{
    protected readonly IDesk M; public string Title; public Action? Do; protected double Hover, Down, Ring; protected bool Held; protected virtual double Round => 12;
    protected Part(IDesk m, string title) { M = m; Title = title; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, title); }
    protected Skin S => M.Skin; protected Rect All => new(0, 0, ActualWidth, ActualHeight);

    protected bool Go(ref double x, double to, double speed, double dt) { if (x == to) return false; if (!S.Motion) x = to; else { x += (to - x) * (1 - Math.Exp(-dt * speed)); if (Math.Abs(to - x) < .004) x = to; } return true; }
    /// <summary>One frame. True while something still moves.</summary>
    public virtual bool Tick(double dt) { bool m = Go(ref Hover, IsMouseOver && !M.Keys || IsKeyboardFocused && M.Keys ? 1 : 0, 18, dt) | Go(ref Down, Held && IsMouseOver ? 1 : 0, 30, dt) | Go(ref Ring, IsKeyboardFocused && M.Keys ? 1 : 0, 24, dt); if (m) InvalidateVisual(); return m; }
    public virtual bool Key(Key k) { if (k is not (System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space)) return false; Down = 1; Press(); return true; }
    public virtual void Press() { Do?.Invoke(); M.Stir(true); }

    protected override HitTestResult? HitTestCore(PointHitTestParameters p) => All.Contains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null;
    protected override void OnMouseEnter(MouseEventArgs e) => M.Stir(); protected override void OnMouseLeave(MouseEventArgs e) => M.Stir();
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Held = true; Keyboard.Focus(this); CaptureMouse(); M.Stir(); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { bool was = Held; Held = false; ReleaseMouseCapture(); if (was && All.Contains(e.GetPosition(this))) Press(); M.Stir(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { Held = false; M.Stir(); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) => M.Stir();

    protected sealed override void OnRender(DrawingContext d)
    {
        double k = 1 - .025 * Down; if (k != 1) d.PushTransform(new ScaleTransform(k, k, ActualWidth / 2, ActualHeight / 2)); Paint(d); if (k != 1) d.Pop();
        if (Ring > .01) { var r = All; r.Inflate(-1, -1); d.DrawRoundedRectangle(null, Skin.Line(S.Ink, 2, Ring), r, Round - 1, Round - 1); }
    }
    protected abstract void Paint(DrawingContext d);
    /// <summary>The plate under a thing: from "at rest" to "under the mouse".</summary>
    protected void Plate(DrawingContext d, Color rest, double restAlpha = 1) { var c = Skin.Mix(Color.FromArgb((byte)(255 * restAlpha), rest.R, rest.G, rest.B), restAlpha == 0 ? S.Card : S.Hover, Hover); if (restAlpha == 0) c.A = (byte)(255 * Hover); d.DrawRoundedRectangle(Skin.Fill(c), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : null, S.Contrast ? new(1, 1, ActualWidth - 2, ActualHeight - 2) : All, Round, Round); }
    protected void Sign(DrawingContext d, Geometry g, double x, double y, double size, Color c, double w = 1.7) { d.PushTransform(new MatrixTransform(size / 24, 0, 0, size / 24, x, y)); d.DrawGeometry(null, Skin.Line(c, w * 24 / size), g); d.Pop(); }

    // for a screen reader and for the tests: the same things as with the mouse
    /// <summary>What a screen reader says: the name, for some also what is set.</summary>
    protected internal virtual string Spoken => Title;
    protected virtual AutomationControlType Kind => AutomationControlType.Button; protected virtual bool? Is => null; protected virtual IRangeValueProvider? Range => null;
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    private sealed class Peer(Part p) : FrameworkElementAutomationPeer(p), IInvokeProvider, IToggleProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => p.Kind; protected override string GetClassNameCore() => p.GetType().Name; protected override string GetNameCore() => p.Spoken; protected override bool IsControlElementCore() => true; protected override bool IsContentElementCore() => true;
        public override object? GetPattern(PatternInterface i) => i switch { PatternInterface.Invoke when p.Is is null && p.Range is null => this, PatternInterface.Toggle when p.Is is not null => this, PatternInterface.RangeValue => p.Range, _ => null };
        public void Invoke() => p.Dispatcher.BeginInvoke(p.Press); public void Toggle() => p.Dispatcher.BeginInvoke(p.Press); public ToggleState ToggleState => p.Is == true ? ToggleState.On : ToggleState.Off;
    }
}

/// <summary>A face for a mood. The chosen one stands on a lit plate.</summary>
internal sealed class FaceTile(IDesk m, string title, ImageSource? face, Func<bool> chosen) : Part(m, title)
{
    private double on = chosen() ? 1 : 0; protected override bool? Is => chosen(); protected override AutomationControlType Kind => AutomationControlType.RadioButton;
    public override bool Tick(double dt) { bool b = Go(ref on, chosen() ? 1 : 0, 14, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double o = on, s = 58 + 4 * Hover, w = ActualWidth; Plate(d, S.Card); if (o > .01) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .16 * o), Skin.Line(S.Accent, 2, o), new(1, 1, w - 2, ActualHeight - 2), Round - 1, Round - 1);
        if (face is not null) { d.PushOpacity(.62 + .38 * Math.Max(o, Hover)); d.DrawImage(face, new((w - s) / 2, 34 - s / 2, s, s)); d.Pop(); }
        var t = M.Text(Title, 12.5, o > .5, Skin.Mix(S.Soft, S.Ink, Math.Max(o, Hover)), w - 6); d.DrawText(t, new((w - t.Width) / 2, ActualHeight - 9 - t.Height));
    }
}

/// <summary>A button with a sign and a word. The main one is filled with the colour of the pet; a quiet one has no plate until the mouse comes.</summary>
internal sealed class ActButton(IDesk m, string title, Geometry sign, bool main = false, bool quiet = false, bool danger = false, bool slim = false) : Part(m, title)
{
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, w = ActualWidth; Color ink = S.Ink;
        if (main) { d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(S.Accent, S.Contrast ? S.Accent : Colors.White, .18 * Hover)), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : null, All, Round, Round); ink = S.OnAccent; }
        else { Plate(d, S.Card, quiet ? 0 : 1); if (quiet) ink = Skin.Mix(S.Soft, danger ? S.Danger : S.Ink, Hover); }
        double size = quiet || slim ? 18 : 22, gap = slim ? 7 : 9; var t = M.Text(Title, 14, !quiet, ink, w - size - (slim ? 20 : 30)); double x = (w - size - gap - t.Width) / 2; Sign(d, sign, x, (h - size) / 2, size, ink); d.DrawText(t, new(x + size + gap, (h - t.Height) / 2));
    }
}

/// <summary>The size of the pet. It grows and shrinks beside the menu while the knob is pulled.</summary>
internal sealed class SizeBar : Part, IRangeValueProvider
{
    public const double Min = 160, Max = 640; private static readonly double[] Marks = [200, 300, 420, 600]; private readonly Func<double> get; private readonly Action<double> set; private double shown = -1;
    public SizeBar(IDesk m, Func<double> get, Action<double> set) : base(m, "Размер") { this.get = get; this.set = set; }
    protected override AutomationControlType Kind => AutomationControlType.Slider; protected override IRangeValueProvider Range => this;
    private double Left => 18; private double Wide => ActualWidth - 36;
    private void At(Point p) { double v = Min + Math.Clamp((p.X - Left) / Wide, 0, 1) * (Max - Min); foreach (double k in Marks) if (Math.Abs(v - k) < 11) v = k; Put(Math.Round(v / 5) * 5); }
    private void Put(double v) { v = Math.Clamp(v, Min, Max); if (v != get()) set(v); M.Stir(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); At(e.GetPosition(this)); } protected override void OnMouseMove(MouseEventArgs e) { if (Held) At(e.GetPosition(this)); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Put(get() + Math.Sign(e.Delta) * 20); e.Handled = true; } public override void Press() { }
    public override bool Key(Key k) { double s = k switch { System.Windows.Input.Key.Right => 20, System.Windows.Input.Key.Left => -20, System.Windows.Input.Key.PageUp => 100, System.Windows.Input.Key.PageDown => -100, _ => 0 }; if (s == 0) return false; Put(get() + s); return true; }
    public override bool Tick(double dt) { if (shown < 0) shown = get(); bool b = Go(ref shown, get(), Held ? 40 : 16, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        Plate(d, S.Card); double v = shown < 0 ? get() : shown, y = ActualHeight - 21, x = Left + (v - Min) / (Max - Min) * Wide; var t = M.Text(Title, 14, true, S.Ink); d.DrawText(t, new(Left - 2, 10)); var n = M.Text($"{Math.Round(get() / 3):0} %", 14, false, Skin.Mix(S.Soft, S.Ink, Math.Max(Hover, Held ? 1 : 0))); d.DrawText(n, new(ActualWidth - Left + 2 - n.Width, 10));
        d.DrawLine(Skin.Line(S.Track, 4), new(Left, y), new(Left + Wide, y)); d.DrawLine(Skin.Line(S.Accent, 4), new(Left, y), new(x, y)); foreach (double k in Marks) { double mx = Left + (k - Min) / (Max - Min) * Wide; if (Math.Abs(mx - x) > 12) d.DrawEllipse(Skin.Fill(k < v ? S.OnAccent : S.Ink, k < v ? .8 : .45), null, new(mx, y), 1.5, 1.5); }
        double r = 9 + 1.5 * Math.Max(Hover, Held ? 1 : 0); d.DrawEllipse(Skin.Fill(S.Ink), S.Contrast ? Skin.Line(S.Panel, 2) : null, new(x, y), r, r); d.DrawEllipse(Skin.Fill(S.Accent), null, new(x, y), r - 4, r - 4);
    }
    public void SetValue(double v) => Dispatcher.BeginInvoke(() => Put(v)); public double Value => get(); public bool IsReadOnly => false; public double Maximum => Max; public double Minimum => Min; public double LargeChange => 100; public double SmallChange => 20;
}

/// <summary>A row that leads to another page; small pictures show what is there.</summary>
internal sealed class LinkRow(IDesk m, string title, string? note, Func<IReadOnlyList<ImageSource>>? pictures = null) : Part(m, title)
{
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, w = ActualWidth; Plate(d, S.Card); var t = M.Text(Title, 14, true, S.Ink); d.DrawText(t, new(16, (h - t.Height) / 2)); double x = w - 34 + 3 * Hover; Sign(d, Signs.Next, x, h / 2 - 9, 18, Skin.Mix(S.Soft, S.Ink, Hover)); x -= 8 + 3 * Hover;
        if (pictures is not null) foreach (var p in pictures().Reverse()) { x -= 30; d.DrawImage(p, new(x, h / 2 - 17, 34, 34)); }
        else if (note is not null) { var n = M.Text(note, 13, false, S.Soft); d.DrawText(n, new(x - n.Width, (h - n.Height) / 2)); }
    }
}

/// <summary>The upper line of an inner page: its name and the way back.</summary>
internal sealed class BackRow(IDesk m, string title) : Part(m, "Назад")
{
    protected override void Paint(DrawingContext d) { double h = ActualHeight; Plate(d, S.Card, 0); Sign(d, Signs.Back, 8 - 2 * Hover, h / 2 - 10, 20, Skin.Mix(S.Soft, S.Ink, Hover), 1.9); var t = M.Text(title, 16, true, S.Ink); d.DrawText(t, new(36, (h - t.Height) / 2)); }
}

/// <summary>A shortcut: press the row, then the keys. Esc leaves it as it was, Backspace takes it away.</summary>
internal sealed class KeyRow(IDesk m, string title, Func<int> get, Action<int> set, Func<bool> taken, Action<bool> hold) : Part(m, title)
{
    public bool Waiting { get; private set; } private string half = ""; protected internal override string Spoken => System.Windows.Automation.AutomationProperties.GetName(this);
    internal static string Say(int k) { if (k == 0) return "Нет"; var s = new List<string>(); int m = k >> 16; if ((m & 2) != 0) s.Add("Ctrl"); if ((m & 8) != 0) s.Add("Win"); if ((m & 1) != 0) s.Add("Alt"); if ((m & 4) != 0) s.Add("Shift"); var key = KeyInterop.KeyFromVirtualKey(k & 0xFFFF); if (key != System.Windows.Input.Key.None) s.Add(key switch { >= System.Windows.Input.Key.D0 and <= System.Windows.Input.Key.D9 => ((char)('0' + (key - System.Windows.Input.Key.D0))).ToString(), System.Windows.Input.Key.Space => "Пробел", System.Windows.Input.Key.OemTilde => "~", System.Windows.Input.Key.OemComma => ",", System.Windows.Input.Key.OemPeriod => ".", _ => key.ToString() }); return string.Join(" + ", s); }
    public override void Press() { if (Waiting) { Stop(); return; } Waiting = true; half = ""; hold(true); InvalidateVisual(); M.Stir(); } public void Stop() { if (!Waiting) return; Waiting = false; hold(false); InvalidateVisual(); }
    public void Catch(Key k, ModifierKeys m)
    {
        if (k == System.Windows.Input.Key.Escape) { Stop(); return; } if (k is System.Windows.Input.Key.Back or System.Windows.Input.Key.Delete && m == 0) { set(0); Stop(); return; } int bits = (m.HasFlag(ModifierKeys.Alt) ? 1 : 0) | (m.HasFlag(ModifierKeys.Control) ? 2 : 0) | (m.HasFlag(ModifierKeys.Shift) ? 4 : 0) | (m.HasFlag(ModifierKeys.Windows) ? 8 : 0);
        if (k is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin or System.Windows.Input.Key.None) { half = Say(bits << 16); InvalidateVisual(); return; }
        bool f = k is >= System.Windows.Input.Key.F1 and <= System.Windows.Input.Key.F24 && k != System.Windows.Input.Key.F12; if ((bits & 11) == 0 && !f || bits == 1 && k is System.Windows.Input.Key.F4 or System.Windows.Input.Key.Tab && bits == 1) { half = "Нужен Ctrl, Alt или Win"; InvalidateVisual(); return; } set(bits << 16 | KeyInterop.VirtualKeyFromKey(k)); Stop();
    }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { if (!IsKeyboardFocused) Stop(); base.OnIsKeyboardFocusedChanged(e); }
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, w = ActualWidth; Plate(d, S.Card); bool busy = !Waiting && get() != 0 && taken(); string say = Waiting ? half.Length > 0 ? half : "Нажмите клавиши" : Say(get()); AutomationProperties.SetName(this, Title + ": " + say + (busy ? ", занято другой программой" : "")); var k = M.Text(say, 13, true, Waiting ? S.OnAccent : busy ? S.Danger : S.Ink, 176); double kw = k.Width + 20; d.DrawRoundedRectangle(Skin.Fill(Waiting ? S.Accent : S.Contrast ? S.Panel : S.Track, Waiting || S.Contrast ? 1 : .55), S.Contrast ? Skin.Line(S.Ink, 1) : null, new(w - kw - 10, h / 2 - 14, kw, 28), 9, 9); d.DrawText(k, new(w - kw, (h - k.Height) / 2));
        var t = M.Text(Title, 14, true, S.Ink, w - kw - 34); if (!busy) { d.DrawText(t, new(16, (h - t.Height) / 2)); return; } var n = M.Text("Занято другой программой", 12, false, S.Danger, w - kw - 34); double top = (h - t.Height - n.Height) / 2; d.DrawText(t, new(16, top)); d.DrawText(n, new(16, top + t.Height));
    }
}

/// <summary>A scene: a still of the pet; under the mouse it comes alive.</summary>
internal sealed class SceneTile(IDesk m, string title, ImageSource? still, string film, double wide = 64, double high = 64) : Part(m, title)
{
    private ImageSource[]? frames; private bool asked; private double clock, mix; private int shown = -1;
    public override bool Tick(double dt)
    {
        bool b = base.Tick(dt), want = Hover > .5 && S.Motion; if (want && !asked) { asked = true; M.Film(film, f => { frames = f; M.Stir(); }); }
        if (frames is null) return b; b |= Go(ref mix, want ? 1 : 0, 14, dt); if (mix == 0) { clock = 0; shown = -1; return b; } clock += dt; int i = (int)(clock * 15) % frames.Length; if (i != shown || b) { shown = i; InvalidateVisual(); } return true;
    }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, k = 1 + .12 * Hover, sw = wide * k, sh = high * k; Plate(d, S.Card); var r = new Rect((w - sw) / 2, 3 + high / 2 - sh / 2, sw, sh); var film2 = frames is not null && shown >= 0 ? frames[shown] : null; if (still is not null && (film2 is null || mix < 1)) d.DrawImage(still, r); if (film2 is not null) { d.PushOpacity(mix); d.DrawImage(film2, r); d.Pop(); }
        var t = M.Text(Title, 12, false, Skin.Mix(S.Soft, S.Ink, Hover), w - 2); d.DrawText(t, new((w - t.Width) / 2, ActualHeight - 6 - t.Height));
    }
}

/// <summary>Yes or no. The knob is an eye: open and bright when the thing is on, shut when it is off.</summary>
internal sealed class EyeSwitch(IDesk m, string title, string help, Func<bool> get, Action<bool> set) : Part(m, title)
{
    private double on = get() ? 1 : 0; protected override bool? Is => get(); protected override AutomationControlType Kind => AutomationControlType.CheckBox;
    public override void Press() { set(!get()); base.Press(); }
    public override bool Tick(double dt) { bool b = Go(ref on, get() ? 1 : 0, 15, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double o = on, h = ActualHeight, w = ActualWidth; Plate(d, S.Card); var t = M.Text(Title, 14, true, S.Ink, w - 88); var n = M.Text(help, 12.5, false, S.Soft, w - 88); double top = (h - t.Height - n.Height - 1) / 2; d.DrawText(t, new(16, top)); d.DrawText(n, new(16, top + t.Height + 1)); Eye(d, w - 60, h / 2 - 12, o);
    }
    internal static void EyeAt(DrawingContext d, Skin s, double x, double y, double o)
    {
        d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(s.Contrast ? s.Panel : s.Track, s.Accent, o)), s.Contrast ? Skin.Line(s.Ink, 1.5) : null, new(x, y, 44, 24), 12, 12); double open = o < .5 ? 0 : (o - .5) * 2, blink = 1 - Math.Sin(Math.Clamp(o, 0, 1) * Math.PI);
        d.DrawEllipse(Skin.Fill(Skin.Mix(s.Contrast ? s.Ink : s.Ink, s.OnAccent, o)), null, new(x + 13 + 18 * o, y + 12), 7.5, 1.4 + 6.1 * open * Math.Max(.3, blink));
    }
    private void Eye(DrawingContext d, double x, double y, double o) => EyeAt(d, S, x, y, o);
}

/// <summary>A pet that lives here or can be called.</summary>
internal sealed class PetCard(IDesk m, string title, ImageSource? picture, Func<bool> get, Action<bool> set) : Part(m, title)
{
    private double on = get() ? 1 : 0; protected override bool? Is => get(); protected override AutomationControlType Kind => AutomationControlType.CheckBox; protected override double Round => 14;
    public override void Press() { set(!get()); base.Press(); }
    public override bool Tick(double dt) { bool b = Go(ref on, get() ? 1 : 0, 13, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        bool slim = ActualWidth < 130 || M.Text(Title, 14, true, S.Ink).Width > ActualWidth - 74; double o = on, w = ActualWidth, h = ActualHeight, s = (slim ? 88 : 104) + 6 * Hover; Plate(d, S.Card); if (o > .01) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .13 * o), Skin.Line(S.Accent, 2, o), new(1, 1, w - 2, h - 2), Round - 1, Round - 1);
        if (picture is not null) { d.PushOpacity(.5 + .5 * Math.Max(o, Hover * .7)); d.DrawImage(picture, new((w - s) / 2, (slim ? 52 : 60) - s / 2, s, s)); d.Pop(); }
        if (slim) { var c = M.Text(Title, 13.5, true, S.Ink, w - 8); d.DrawText(c, new((w - c.Width) / 2, 100)); EyeSwitch.EyeAt(d, S, (w - 44) / 2, h - 34, o); return; }
        var t = M.Text(Title, 14, true, S.Ink, w - 74); d.DrawText(t, new(14, h - 13 - t.Height)); EyeSwitch.EyeAt(d, S, w - 56, h - 36, o);
    }
}

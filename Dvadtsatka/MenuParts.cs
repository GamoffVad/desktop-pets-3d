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
    /// <summary>Is the thing made of light on glass? Not in high contrast and not in a series with its own cloth.</summary>
    public bool Holo => !Contrast && Glassy; private static LinearGradientBrush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; } private static Color A(Color c, double a) => Color.FromArgb((byte)(255 * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);
    /// <summary>A button of the hologram: hardly any body, a thin edge that is brighter above, and a soft light round it when the mouse is near. lit: chosen or the main one.</summary>
    public void Light(DrawingContext d, Rect r, double round, double lit, double hover, double k = 1)
    {
        if (k <= .004 || r.Width < 3 || r.Height < 3) return; var pale = Mix(Accent, Colors.White, .5); double glow = .13 * hover + .10 * lit; if (glow > .01) for (int i = 3; i >= 1; i--) { var q = r; q.Inflate(i * 1.1 - .5, i * 1.1 - .5); d.DrawRoundedRectangle(null, Line(Accent, 1.5, k * glow * (4 - i) / 3), q, round + i, round + i); }
        var b = new Rect(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1); d.DrawRoundedRectangle(Down(A(Accent, k * (.085 + .10 * hover + .20 * lit)), A(Accent, k * (.035 + .08 * hover + .30 * lit))), new Pen(Down(A(pale, k * (.36 + .34 * hover + .42 * lit)), A(Accent, k * (.15 + .34 * hover + .55 * lit))), 1 + .2 * lit), b, round, round);
        if (r.Width > 2 * round + 4) d.DrawLine(Line(Colors.White, 1, k * (.07 + .16 * hover + .20 * lit)), new(r.X + round, r.Y + 1.5), new(r.Right - round, r.Y + 1.5));
    }
    private static Color C(uint x) => Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x);
    public static Skin For(string kind, bool light, bool contrast, bool motion)
    {
        if (contrast) return new(SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.WindowColor, SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor, true, motion);
        if (Pack.Find(kind) is { } guest) { var s = guest.Pack.Look.Menu(light, motion); return guest.Accent is { } own && Look.Clear(own, s.Panel) >= 3 && Look.Clear(own, s.Card) >= 3 ? s with { Accent = own, OnAccent = Look.Clear(own, Colors.White) >= 4.5 ? Colors.White : Colors.Black } : s; }
        uint dark = kind switch { "navigator" => 0xFFB05Cu, "rover" => 0x86E3A6u, _ => 0x4CD2FAu };
        return new(C(0x17222D), C(0x9FC4DC), C(0x263541), C(0x344753), C(0xF3F6F8), C(0xA7B6C2), C(0x4A5C69), C(0xFF8570), C(dark), C(0x0C1A21), false, motion); // the glass of the notes, lit by the pet; the same by day and by night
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

/// <summary>The body of a pane of glass: smoke, a light from below, fine lines of the picture and an edge. The notes and the menu wear the same.</summary>
internal sealed class Coat
{
    public readonly Brush Fill; public readonly Brush? Bottom, Lines; public readonly Pen Edge; private static Color A(Color c, double a) => Color.FromArgb((byte)(255 * a), c.R, c.G, c.B);
    public Coat(Skin s, double dpi)
    {
        LinearGradientBrush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; } if (s.Contrast) { Fill = Skin.Fill(s.Panel); Edge = Skin.Line(s.Edge, 2); return; } if (!s.Glassy) { Fill = Skin.Fill(s.Panel, .985); Edge = Skin.Line(Skin.Mix(s.Edge, s.Accent, .35), 1.2); return; }
        Fill = s.Look is not null ? Down(A(Skin.Mix(s.Panel, Colors.White, .06), .93), A(s.Panel, .96)) : Down(A(Skin.Mix(Color.FromRgb(0x22, 0x32, 0x40), s.Accent, .05), .90), A(Color.FromRgb(0x12, 0x1B, 0x24), .93)); var r = new RadialGradientBrush(A(s.Accent, .17), A(s.Accent, 0)) { Center = new(.5, 1.05), GradientOrigin = new(.5, 1.05), RadiusX = .75, RadiusY = .8 }; r.Freeze(); Bottom = r; Edge = new Pen(Down(A(Skin.Mix(s.Accent, Colors.White, .55), .62), A(s.Accent, .30)), 1); Edge.Freeze();
        double u = 1 / dpi; int step = Math.Max(3, (int)Math.Round(2.6 * dpi)); var t = new DrawingBrush(new GeometryDrawing(Skin.Fill(Skin.Mix(s.Accent, Colors.White, .4), .055), null, new RectangleGeometry(new(0, 0, 8 * u, u)))) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, 8 * u, step * u), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(0, 0, 8 * u, step * u), Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }; t.Freeze(); Lines = t;
    }
    /// <summary>A band of light that runs once over the glass from below. at: 0..1.</summary>
    public static void Sweep(DrawingContext d, Skin s, Rect body, double round, double at)
    {
        if (at >= 1 || s.Contrast) return; double y = body.Bottom + 14 - (body.Height + 28) * at; var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) }; foreach (var (a, p) in new[] { (0.0, 0.0), (.26 * Math.Sin(at * Math.PI), .5), (0, 1) }) g.GradientStops.Add(new(A(s.Accent, a), p)); g.Freeze(); d.PushClip(new RectangleGeometry(body, round, round)); d.DrawRectangle(g, null, new(body.X, y - 14, body.Width, 28)); d.Pop();
    }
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
        Cake = G("M4.4 20 V13.6 A2 2 0 0 1 6.4 11.6 H17.6 A2 2 0 0 1 19.6 13.6 V20 M2.8 20 H21.2 M4.4 15 C6.4 17.4 7.9 17.4 9.5 15.4 C11.1 17.4 12.9 17.4 14.5 15.4 C16.1 17.4 17.6 17.4 19.6 15 M12 11.6 V8 M12 5.9 C10.7 4.8 11.5 3.6 12 2.6 C12.5 3.6 13.3 4.8 12 5.9 Z"),
        Star = G("M12 3.4 L14.6 9 L20.6 9.7 L16.1 13.8 L17.4 19.8 L12 16.8 L6.6 19.8 L7.9 13.8 L3.4 9.7 L9.4 9 Z"), Layers = G("M12 4 L20.4 8.6 L12 13.2 L3.6 8.6 Z M4.4 12.6 L12 16.8 L19.6 12.6 M4.4 16.2 L12 20.4 L19.6 16.2"), Undo = G("M8.4 4.6 L4.4 8.6 L8.4 12.6 M4.4 8.6 H14.4 A5 5 0 0 1 14.4 19 H9"), Copy = G("M8.6 8.6 H19.6 V20 H8.6 Z M15.4 8.6 V4.4 H4.4 V15.6 H8.6"), Repeat = G("M5 11 A7 7 0 0 1 18 8.6 M18.4 4.6 V8.8 H14.2 M19 13 A7 7 0 0 1 6 15.4 M5.6 19.4 V15.2 H9.8"), Box = G("M4 9 H20 V19.6 H4 Z M4 9 L6 4.6 H18 L20 9 M9.4 13 H14.6"), Note = G("M5 4.4 H19 V14.4 L14 19.6 H5 Z M19 14.4 H14 V19.6 M8.4 8.6 H15.6 M8.4 12 H12.4");
}

/// <summary>What the parts stand on: the menu of a pet or the card of a note.</summary>
internal interface IDesk { Skin Skin { get; } /* the last thing used was the keyboard */ bool Keys { get; } void Stir(bool redraw = false); FormattedText Text(string s, double size, bool bold, Color c, double max = 0); void Film(string name, Action<ImageSource[]> ready); }

/// <summary>One thing in the menu that can be pressed. Everything is painted here; hovering, pressing and focus are numbers that run to their goal.</summary>
internal abstract class Part : FrameworkElement
{
    protected readonly IDesk M; public string Title; public Action? Do; protected double Hover, Down, Ring; protected bool Held; protected virtual double Round => 9;
    protected Part(IDesk m, string title) { M = m; Title = title; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, title); }
    protected Skin S => M.Skin; protected Rect All => new(0, 0, ActualWidth, ActualHeight);

    protected bool Go(ref double x, double to, double speed, double dt) { if (x == to) return false; if (!S.Motion) x = to; else { x += (to - x) * (1 - Math.Exp(-dt * speed)); if (Math.Abs(to - x) < .004) x = to; } return true; }
    /// <summary>One frame. True while something still moves.</summary>
    public virtual bool Tick(double dt) { bool m = Go(ref Hover, IsMouseOver && !M.Keys || IsKeyboardFocused && M.Keys ? 1 : 0, 18, dt) | Go(ref Down, Held && IsMouseOver ? 1 : 0, 30, dt) | Go(ref Ring, IsKeyboardFocused && M.Keys ? 1 : 0, 24, dt); if (m) InvalidateVisual(); return m; }
    public virtual bool Key(Key k) { if (k is not (System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space)) return false; Down = 1; Sounds.Touch("tick", .2f, 1.15f); Press(); return true; }
    public virtual void Press() { Do?.Invoke(); M.Stir(true); }

    protected override HitTestResult? HitTestCore(PointHitTestParameters p) => All.Contains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null;
    protected override void OnMouseEnter(MouseEventArgs e) => M.Stir(); protected override void OnMouseLeave(MouseEventArgs e) => M.Stir();
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Held = true; Keyboard.Focus(this); CaptureMouse(); M.Stir(); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { bool was = Held; Held = false; ReleaseMouseCapture(); if (was && All.Contains(e.GetPosition(this))) { Sounds.Touch("tick", .2f, 1.15f); Press(); } M.Stir(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { Held = false; M.Stir(); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) => M.Stir();

    protected sealed override void OnRender(DrawingContext d)
    {
        double k = 1 - .025 * Down; if (k != 1) d.PushTransform(new ScaleTransform(k, k, ActualWidth / 2, ActualHeight / 2)); Paint(d); if (k != 1) d.Pop();
        if (Ring > .01) { var r = All; r.Inflate(-1, -1); d.DrawRoundedRectangle(null, Skin.Line(S.Ink, 2, Ring), r, Round - 1, Round - 1); }
    }
    protected abstract void Paint(DrawingContext d);
    /// <summary>The plate under a thing: from "at rest" to "under the mouse".</summary>
    protected void Plate(DrawingContext d, Color rest, double restAlpha = 1, double lit = 0) { if (S.Holo) { S.Light(d, All, Round, lit, Hover, restAlpha == 0 ? Math.Max(Hover, lit) : 1); return; } var c = Skin.Mix(Color.FromArgb((byte)(255 * restAlpha), rest.R, rest.G, rest.B), restAlpha == 0 ? S.Card : S.Hover, Hover); if (restAlpha == 0) c.A = (byte)(255 * Hover); d.DrawRoundedRectangle(Skin.Fill(c), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : null, S.Contrast ? new(1, 1, ActualWidth - 2, ActualHeight - 2) : All, Round, Round); }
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
        double o = on, s = 46 + 4 * Hover, w = ActualWidth; Plate(d, S.Card, 1, o); if (o > .01 && !S.Holo) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .16 * o), Skin.Line(S.Accent, 2, o), new(1, 1, w - 2, ActualHeight - 2), Round - 1, Round - 1);
        if (face is not null) { d.PushOpacity(.62 + .38 * Math.Max(o, Hover)); d.DrawImage(face, new((w - s) / 2, 28 - s / 2, s, s)); d.Pop(); }
        var t = M.Text(Title, 11.5, o > .5, Skin.Mix(S.Soft, S.Ink, Math.Max(o, Hover)), w - 6); d.DrawText(t, new((w - t.Width) / 2, ActualHeight - 6 - t.Height));
    }
}

/// <summary>A button with a sign and a word. The main one is filled with the colour of the pet; a quiet one has no plate until the mouse comes.</summary>
internal sealed class ActButton(IDesk m, string title, Geometry sign, bool main = false, bool quiet = false, bool danger = false, bool slim = false) : Part(m, title)
{
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, w = ActualWidth; Color ink = S.Ink;
        if (S.Holo) { Plate(d, S.Card, quiet ? 0 : 1, main ? 1 : 0); if (quiet) ink = Skin.Mix(S.Soft, danger ? S.Danger : S.Ink, Hover); }
        else if (main) { d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(S.Accent, S.Contrast ? S.Accent : Colors.White, .18 * Hover)), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : null, All, Round, Round); ink = S.OnAccent; }
        else { Plate(d, S.Card, quiet ? 0 : 1); if (quiet) ink = Skin.Mix(S.Soft, danger ? S.Danger : S.Ink, Hover); }
        double size = quiet || slim ? 15 : 17, gap = 6; var t = M.Text(Title, 13, main, ink, w - size - 16); double x = (w - size - gap - t.Width) / 2; Sign(d, sign, x, (h - size) / 2, size, ink); d.DrawText(t, new(x + size + gap, (h - t.Height) / 2));
    }
}

/// <summary>The size of the pet. It grows and shrinks beside the menu while the knob is pulled.</summary>
internal sealed class SizeBar : Part, IRangeValueProvider
{
    private readonly double Min, Max, jump; private readonly double[] Marks; private readonly Func<double, string> words; /* greyed when it does nothing */ public Func<bool>? Alive { get; init; } private readonly Func<double> get; private readonly Action<double> set; private double shown = -1;
    public SizeBar(IDesk m, Func<double> get, Action<double> set, string title = "Размер", double min = 160, double max = 640, double[]? marks = null, double step = 20, Func<double, string>? say = null) : base(m, title) { this.get = get; this.set = set; Min = min; Max = max; Marks = marks ?? [200, 300, 420, 600]; jump = step; words = say ?? (v => $"{Math.Round(v / 3):0} %"); }
    protected override AutomationControlType Kind => AutomationControlType.Slider; protected override IRangeValueProvider Range => this;
    private double Left => 14; private double Wide => ActualWidth - 28;
    private void At(Point p) { double v = Min + Math.Clamp((p.X - Left) / Wide, 0, 1) * (Max - Min); foreach (double k in Marks) if (Math.Abs(v - k) < (Max - Min) * .023) v = k; Put(Math.Round(v / 5) * 5); }
    private void Put(double v) { v = Math.Clamp(v, Min, Max); if (v != get()) set(v); M.Stir(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); At(e.GetPosition(this)); } protected override void OnMouseMove(MouseEventArgs e) { if (Held) At(e.GetPosition(this)); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Put(get() + Math.Sign(e.Delta) * jump); e.Handled = true; } public override void Press() { }
    public override bool Key(Key k) { double s = k switch { System.Windows.Input.Key.Right => jump, System.Windows.Input.Key.Left => -jump, System.Windows.Input.Key.PageUp => jump * 5, System.Windows.Input.Key.PageDown => -jump * 5, _ => 0 }; if (s == 0) return false; Put(get() + s); return true; }
    public override bool Tick(double dt) { if (shown < 0) shown = get(); bool b = Go(ref shown, get(), Held ? 40 : 16, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        Plate(d, S.Card); bool dim = Alive?.Invoke() == false; if (dim) d.PushOpacity(.45); double v = shown < 0 ? get() : shown, y = ActualHeight - 14, x = Left + (v - Min) / (Max - Min) * Wide; var t = M.Text(Title, 13, false, S.Ink); d.DrawText(t, new(Left - 2, 5)); var n = M.Text(words(get()), 13, false, Skin.Mix(S.Soft, S.Ink, Math.Max(Hover, Held ? 1 : 0))); d.DrawText(n, new(ActualWidth - Left + 2 - n.Width, 5));
        d.DrawLine(Skin.Line(S.Holo ? S.Accent : S.Track, 3, S.Holo ? .22 : 1), new(Left, y), new(Left + Wide, y)); if (S.Holo) d.DrawLine(Skin.Line(S.Accent, 7, .20), new(Left, y), new(x, y)); d.DrawLine(Skin.Line(S.Accent, 3), new(Left, y), new(x, y)); foreach (double k in Marks) { double mx = Left + (k - Min) / (Max - Min) * Wide; if (Math.Abs(mx - x) > 12) d.DrawEllipse(Skin.Fill(k < v ? S.OnAccent : S.Ink, k < v ? .8 : .45), null, new(mx, y), 1.5, 1.5); }
        double r = 6.5 + 1.3 * Math.Max(Hover, Held ? 1 : 0); d.DrawEllipse(Skin.Fill(S.Ink), S.Contrast ? Skin.Line(S.Panel, 2) : null, new(x, y), r, r); d.DrawEllipse(Skin.Fill(S.Accent), null, new(x, y), r - 3, r - 3); if (dim) d.Pop();
    }
    public void SetValue(double v) => Dispatcher.BeginInvoke(() => Put(v)); public double Value => get(); public bool IsReadOnly => false; public double Maximum => Max; public double Minimum => Min; public double LargeChange => jump * 5; public double SmallChange => jump;
}

/// <summary>How much it snows between the scenes.</summary>
internal sealed class SnowTile(IDesk m, string title, int much, Func<bool> chosen, Action take) : Part(m, title)
{
    private double on = chosen() ? 1 : 0; protected override bool? Is => chosen(); protected override AutomationControlType Kind => AutomationControlType.RadioButton; protected internal override string Spoken => "Снег: " + Title.ToLower(); public override void Press() { take(); base.Press(); M.Stir(true); }
    public override bool Tick(double dt) { bool b = Go(ref on, chosen() ? 1 : 0, 14, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; Plate(d, S.Card, 1, on); if (on > .01 && !S.Holo) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .14 * on), Skin.Line(S.Accent, 2, on), new(1, 1, w - 2, h - 2), Round - 1, Round - 1); var c = Skin.Mix(S.Soft, S.Contrast ? S.Ink : S.Accent, Math.Max(on, Hover * .5));
        void Flake(double x, double y, double r, double a) { var p = Skin.Line(c, r > 6 ? 1.5 : 1.2, a); for (int i = 0; i < 6; i++) { var v = new Vector(Math.Cos(i * Math.PI / 3 + .52), Math.Sin(i * Math.PI / 3 + .52)); var o = new Point(x, y); d.DrawLine(p, o, o + v * r); if (r > 5) foreach (int g in new[] { -1, 1 }) { double b = i * Math.PI / 3 + .52 + g * .9; d.DrawLine(p, o + v * r * .55, o + v * r * .55 + new Vector(Math.Cos(b), Math.Sin(b)) * r * .34); } } }
        double x0 = w / 2, y0 = 21; if (much == 0) { Flake(x0, y0, 9, .55); d.DrawLine(Skin.Line(c, 1.7), new(x0 - 9, y0 + 9), new(x0 + 9, y0 - 9)); } else if (much == 1) Flake(x0, y0, 10, 1); else { Flake(x0, y0 + 1, 9, 1); Flake(x0 - 19, y0 - 4, 5.5, .9); Flake(x0 + 19, y0 + 4, 5.5, .9); Flake(x0 - 15, y0 + 9, 3.5, .7); Flake(x0 + 15, y0 - 9, 3.5, .7); } var t = M.Text(Title, 12, false, S.Ink, w - 8); d.DrawText(t, new((w - t.Width) / 2, h - t.Height - 5));
    }
}

/// <summary>A row that leads to another page; small pictures show what is there.</summary>
internal sealed class LinkRow(IDesk m, string title, string? note, Func<IReadOnlyList<ImageSource>>? pictures = null) : Part(m, title)
{
    protected override void Paint(DrawingContext d)
    {
        double h = ActualHeight, w = ActualWidth; Plate(d, S.Card); var t = M.Text(Title, 13, false, S.Ink); d.DrawText(t, new(11, (h - t.Height) / 2)); double x = w - 23 + 2 * Hover; Sign(d, Signs.Next, x, h / 2 - 7, 14, Skin.Mix(S.Soft, S.Ink, Hover)); x -= 5 + 2 * Hover;
        if (pictures is not null) foreach (var p in pictures().Reverse()) { x -= 24; d.DrawImage(p, new(x, h / 2 - 14, 28, 28)); }
        else if (note is not null) { var n = M.Text(note, 12, false, S.Soft); d.DrawText(n, new(x - n.Width, (h - n.Height) / 2)); }
    }
}

/// <summary>The upper line of an inner page: its name and the way back.</summary>
internal sealed class BackRow(IDesk m, string title) : Part(m, "Назад")
{
    protected override void Paint(DrawingContext d) { double h = ActualHeight; Plate(d, S.Card, 0); Sign(d, Signs.Back, 8 - 2 * Hover, h / 2 - 8, 16, Skin.Mix(S.Soft, S.Ink, Hover), 1.8); var t = M.Text(title, 14.5, true, S.Ink); d.DrawText(t, new(30, (h - t.Height) / 2)); }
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
        double h = ActualHeight, w = ActualWidth; Plate(d, S.Card); bool busy = !Waiting && get() != 0 && taken(); string say = Waiting ? half.Length > 0 ? half : "Нажмите клавиши" : Say(get()); AutomationProperties.SetName(this, Title + ": " + say + (busy ? ", занято другой программой" : "")); var k = M.Text(say, 12, true, Waiting && !S.Holo ? S.OnAccent : busy ? S.Danger : S.Ink, 176); double kw = k.Width + 16; if (S.Holo) S.Light(d, new(w - kw - 8, h / 2 - 11.5, kw, 23), 7, Waiting ? 1 : 0, 0); else d.DrawRoundedRectangle(Skin.Fill(Waiting ? S.Accent : S.Contrast ? S.Panel : S.Track, Waiting || S.Contrast ? 1 : .55), S.Contrast ? Skin.Line(S.Ink, 1) : null, new(w - kw - 8, h / 2 - 11.5, kw, 23), 7, 7); d.DrawText(k, new(w - kw, (h - k.Height) / 2));
        var t = M.Text(Title, 13, false, S.Ink, w - kw - 26); if (!busy) { d.DrawText(t, new(11, (h - t.Height) / 2)); return; } var n = M.Text("Занято другой программой", 11, false, S.Danger, w - kw - 26); double top = (h - t.Height - n.Height) / 2; d.DrawText(t, new(11, top)); d.DrawText(n, new(11, top + t.Height));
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
        var t = M.Text(Title, 11, false, Skin.Mix(S.Soft, S.Ink, Hover), w - 2); d.DrawText(t, new((w - t.Width) / 2, ActualHeight - 4 - t.Height));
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
        double o = on, h = ActualHeight, w = ActualWidth; Plate(d, S.Card); var t = M.Text(Title, 13, false, S.Ink, w - 64); var n = M.Text(help, 11, false, S.Soft, w - 64); double top = (h - t.Height - n.Height) / 2; d.DrawText(t, new(11, top)); d.DrawText(n, new(11, top + t.Height)); Eye(d, w - 45, h / 2 - 9.5, o);
    }
    public const double Small = .8; /* the eye is drawn on 44 by 24 */
    internal static void EyeAt(DrawingContext d, Skin s, double x, double y, double o)
    {
        d.PushTransform(new MatrixTransform(Small, 0, 0, Small, x * (1 - Small), y * (1 - Small))); if (s.Holo) s.Light(d, new(x, y, 44, 24), 12, o, 0); else d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(s.Contrast ? s.Panel : s.Track, s.Accent, o)), s.Contrast ? Skin.Line(s.Ink, 1.5) : null, new(x, y, 44, 24), 12, 12); double open = o < .5 ? 0 : (o - .5) * 2, blink = 1 - Math.Sin(Math.Clamp(o, 0, 1) * Math.PI);
        var eye = new Point(x + 13 + 18 * o, y + 12); double tall = 1.4 + 6.1 * open * Math.Max(.3, blink); if (s.Holo) { d.DrawEllipse(Skin.Fill(s.Accent, .35 * o), null, eye, 10.5, tall + 3); d.DrawEllipse(Skin.Fill(Skin.Mix(s.Soft, Skin.Mix(s.Accent, Colors.White, .72), o)), null, eye, 7.5, tall); } else d.DrawEllipse(Skin.Fill(Skin.Mix(s.Ink, s.OnAccent, o)), null, eye, 7.5, tall); d.Pop();
    }
    private void Eye(DrawingContext d, double x, double y, double o) => EyeAt(d, S, x, y, o);
}

/// <summary>A pet that lives here or can be called.</summary>
internal sealed class PetCard(IDesk m, string title, ImageSource? picture, Func<bool> get, Action<bool> set) : Part(m, title)
{
    private double on = get() ? 1 : 0; protected override bool? Is => get(); protected override AutomationControlType Kind => AutomationControlType.CheckBox; protected override double Round => 11;
    public override void Press() { set(!get()); base.Press(); }
    public override bool Tick(double dt) { bool b = Go(ref on, get() ? 1 : 0, 13, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        bool slim = ActualWidth < 130 || M.Text(Title, 13, true, S.Ink).Width > ActualWidth - 60; double o = on, w = ActualWidth, h = ActualHeight, s = (slim ? 72 : 84) + 5 * Hover; Plate(d, S.Card, 1, .8 * o); if (o > .01 && !S.Holo) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .13 * o), Skin.Line(S.Accent, 2, o), new(1, 1, w - 2, h - 2), Round - 1, Round - 1);
        if (picture is not null) { d.PushOpacity(.5 + .5 * Math.Max(o, Hover * .7)); d.DrawImage(picture, new((w - s) / 2, (slim ? 41 : 48) - s / 2, s, s)); d.Pop(); }
        if (slim) { var c = M.Text(Title, 12.5, true, S.Ink, w - 8); d.DrawText(c, new((w - c.Width) / 2, 79)); EyeSwitch.EyeAt(d, S, (w - 35.2) / 2, h - 26, o); return; }
        var t = M.Text(Title, 13, true, S.Ink, w - 60); d.DrawText(t, new(11, h - 10 - t.Height)); EyeSwitch.EyeAt(d, S, w - 45, h - 28, o);
    }
}

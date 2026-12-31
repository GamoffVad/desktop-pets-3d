using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
namespace Ustanovshchik;

/// <summary>Colours, letters and pictures: the same dark glass and light as in the menu of the pets.</summary>
internal static class Look
{
    public static readonly FontFamily Head = new("Segoe UI Variable Display, Segoe UI"), Body = new("Segoe UI Variable Text, Segoe UI"); public static readonly Color Amber = Rgb(0xFFB05C), Cyan = Rgb(0x7FE3F2), Holo = Rgb(0x5CD8FA), Night = Rgb(0x071320); public static readonly Brush White = B(0xF6F1E8), Soft = B(0xC3CDD8), Dim = B(0x93A2B3);
    public static bool Motion = SystemParameters.ClientAreaAnimation; public static Color Rgb(int c, double a = 1) => Color.FromArgb((byte)(a * 255), (byte)(c >> 16), (byte)(c >> 8), (byte)c); public static Brush B(int c, double a = 1) { var b = new SolidColorBrush(Rgb(c, a)); b.Freeze(); return b; }
    public static Color Mix(Color a, Color b, double k) => Color.FromArgb((byte)(a.A + (b.A - a.A) * k), (byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));
    public static BitmapSource Picture(string name, int wide = 0) { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (wide > 0) b.DecodePixelWidth = wide; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; }
    public static FormattedText Words(string s, double size, Brush b, FontWeight w, FontFamily f, double wide = 0)
    {
        var t = new FormattedText(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, w, FontStretches.Normal), size, b);
        if (wide > 0) { t.MaxTextWidth = wide; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; }
        return t;
    }
    public static readonly Dictionary<string, Geometry> Icons = new()
    {
        ["box"] = G("M10,1.5 L10,11 M6,7.4 L10,11.4 L14,7.4 M2.5,12 L2.5,15.6 Q2.5,17.5 4.4,17.5 L15.6,17.5 Q17.5,17.5 17.5,15.6 L17.5,12"), ["tune"] = G("M2,6 L9,6 M14,6 L18,6 M2,14 L6,14 M11,14 L18,14 M14,6 A2.5,2.5 0 1 1 9,6 A2.5,2.5 0 1 1 14,6 M11,14 A2.5,2.5 0 1 1 6,14 A2.5,2.5 0 1 1 11,14"), ["back"] = G("M12,3.5 L5.5,10 L12,16.5"), ["play"] = G("M6,3.6 L16,10 L6,16.4 Z"), ["again"] = G("M16.5,10 A6.5,6.5 0 1 1 14.3,5.1 M14.8,1.8 L14.6,5.4 L11,5.2"),
        ["gone"] = G("M3.5,5 L16.5,5 M8,5 L8,2.8 L12,2.8 L12,5 M5.2,5 L6,17.2 L14,17.2 L14.8,5"), ["heart"] = G("M10,16.8 C2,11.5 1.6,7.6 3.2,5.2 C5,2.8 8.6,3.2 10,6.2 C11.4,3.2 15,2.8 16.8,5.2 C18.4,7.6 18,11.5 10,16.8 Z"), ["shut"] = G("M4.5,4.5 L15.5,15.5 M15.5,4.5 L4.5,15.5"), ["low"] = G("M4,10 L16,10"), ["folder"] = G("M2,5.4 Q2,4 3.4,4 L7.4,4 L9.4,6 L16.6,6 Q18,6 18,7.4 L18,14.6 Q18,16 16.6,16 L3.4,16 Q2,16 2,14.6 Z"),
    };
    private static Geometry G(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
    public static void Icon(DrawingContext d, string id, double x, double y, double size, Brush b, double thick = 1.7) { d.PushTransform(new MatrixTransform(size / 20, 0, 0, size / 20, x, y)); d.DrawGeometry(null, new Pen(b, thick * 20 / size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Icons[id]); d.Pop(); }
    private static Color A(Color c, double a) => Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); private static Brush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; } private static Pen Line(Color c, double thick, double a) => new(new SolidColorBrush(A(c, a)), thick);
    /// <summary>A thing of the hologram, as in the menu of the pets: dark glass with hardly any body, a thin edge that is brighter above, a soft light round it when the mouse is near. lit: chosen or the main one; run: a gleam on its way over the glass, 0 to 1.</summary>
    public static void Light(DrawingContext d, Rect r, double round, double lit, double hover, double k = 1, double run = 1)
    {
        if (k <= .004 || r.Width < 3 || r.Height < 3) return; var c = Holo; var pale = Mix(c, Colors.White, .5); double glow = .15 * hover + .13 * lit; d.DrawRoundedRectangle(new SolidColorBrush(A(Rgb(0x0E1B28), .58 * k)), null, r, round, round);
        if (glow > .01) for (int i = 5; i >= 1; i--) { var q = r; q.Inflate(i * 1.2 - .5, i * 1.2 - .5); d.DrawRoundedRectangle(null, Line(c, 1.6, k * glow * (6 - i) / 5), q, round + i, round + i); }
        var b = new Rect(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1); d.DrawRoundedRectangle(Down(A(c, k * (.085 + .10 * hover + .20 * lit)), A(c, k * (.035 + .08 * hover + .30 * lit))), new Pen(Down(A(pale, k * (.36 + .34 * hover + .42 * lit)), A(c, k * (.15 + .34 * hover + .55 * lit))), 1 + .2 * lit), b, round, round);
        if (r.Width > 2 * round + 4) d.DrawLine(Line(Colors.White, 1, k * (.07 + .16 * hover + .20 * lit)), new Point(r.X + round, r.Y + 1.5), new Point(r.Right - round, r.Y + 1.5));
        if (run <= 0 || run >= 1) return; double at = -.25 + 1.5 * run, a = .34 * k * Math.Sin(Math.PI * run); var s = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .35) }; s.GradientStops.Add(new GradientStop(A(pale, 0), at - .2)); s.GradientStops.Add(new GradientStop(A(pale, a), at)); s.GradientStops.Add(new GradientStop(A(pale, 0), at + .2)); d.DrawRoundedRectangle(s, null, b, round, round);
    }
    public static void Ring(DrawingContext d, UIElement e, double w, double h, double r) { if (e.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice) d.DrawRoundedRectangle(null, new Pen(B(0xF6F1E8), 1.5), new Rect(-3, -3, w + 6, h + 6), r + 3, r + 3); }
}

internal enum Rank { Main, Quiet, Bare }

/// <summary>A button of light on glass. Main is the one the page is about: it shines by itself.</summary>
internal sealed class Push : ButtonBase
{
    private static readonly DependencyProperty HoverProperty = DependencyProperty.Register("Hover", typeof(double), typeof(Push), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)), DownProperty = DependencyProperty.Register("Down", typeof(double), typeof(Push), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)), RunProperty = DependencyProperty.Register("Run", typeof(double), typeof(Push), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender)); private readonly string title; private readonly string? icon; private readonly Rank rank;
    public Push(string title, string? icon, Rank rank, Action act, double w = 0, double h = 40)
    {
        this.title = title; this.icon = icon; this.rank = rank; Template = null; Height = h; Cursor = Cursors.Hand; FocusVisualStyle = null; Focusable = true; KeyboardNavigation.SetAcceptsReturn(this, true); AutomationProperties.SetName(this, title); Width = w > 0 ? w : Look.Words(title, 14.5, Look.White, FontWeights.SemiBold, Look.Body).Width + (icon is null ? 40 : 62); Click += (_, _) => act(); if (rank == Rank.Main) Loaded += (_, _) => Run(900, 420); SnapsToDevicePixels = false;
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer : ButtonBaseAutomationPeer, System.Windows.Automation.Provider.IInvokeProvider { private readonly Push p; public Peer(Push p) : base(p) => this.p = p; protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button; protected override string GetClassNameCore() => "Button"; public override object GetPattern(PatternInterface i) => i == PatternInterface.Invoke ? this : base.GetPattern(i); public void Invoke() { if (!IsEnabled()) throw new ElementNotEnabledException(); p.Dispatcher.BeginInvoke(new Action(p.OnClick)); } }
    private void To(DependencyProperty q, double v, int ms) { if (Look.Motion) BeginAnimation(q, new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); else { BeginAnimation(q, null); SetValue(q, v); } }
    /// <summary>For the tests: as if the mouse were on it, with the gleam half way.</summary>
    internal void Lit() { SetValue(HoverProperty, 1.0); SetValue(RunProperty, .5); }
    private void Run(int ms, int late) { if (Look.Motion) BeginAnimation(RunProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(late), FillBehavior = FillBehavior.Stop }); }
    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); To(HoverProperty, 1, 140); if (rank != Rank.Bare) Run(620, 0); } protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); To(HoverProperty, 0, 220); } protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsPressedChanged(e); To(DownProperty, IsPressed ? 1 : 0, IsPressed ? 60 : 160); } protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); } protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, hover = (double)GetValue(HoverProperty), down = (double)GetValue(DownProperty), r = rank == Rank.Bare ? 8 : 10; var all = new Rect(0, 0, w, h); double k = 1 - .025 * down; d.PushTransform(new ScaleTransform(k, k, w / 2, h / 2)); d.PushOpacity(IsEnabled ? 1 : .45);
        Look.Light(d, all, r, rank == Rank.Main ? 1 : .5 * down, hover, rank == Rank.Bare ? hover : 1, (double)GetValue(RunProperty)); var ink = rank == Rank.Bare && hover < .5 ? Look.Soft : Look.White;
        if (rank == Rank.Bare && icon is not null) Look.Icon(d, icon, (w - 15) / 2, (h - 15) / 2, 15, ink, 1.5); else { var t = Look.Words(title, h < 38 ? 13 : 14.5, ink, FontWeights.SemiBold, Look.Body); double x = icon is null ? (w - t.Width) / 2 : (w - t.Width - 25) / 2; if (icon is not null) { Look.Icon(d, icon, x, (h - 17) / 2, 17, ink, 1.6); x += 25; } d.DrawText(t, new Point(x, (h - t.Height) / 2 - .5)); }
        d.Pop(); d.Pop(); Look.Ring(d, this, w, h, r);
    }
}

/// <summary>A line with a switch: on it looks at you with an open eye, off the eye is shut. As in the menu of the pets.</summary>
internal sealed class Choice : ToggleButton
{
    private static readonly DependencyProperty OnProperty = DependencyProperty.Register("On", typeof(double), typeof(Choice), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)), HoverProperty = DependencyProperty.Register("Hover", typeof(double), typeof(Choice), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); private readonly string title;
    public Choice(string title, bool on, Action<bool> set) { this.title = title; Template = null; Height = 42; Cursor = Cursors.Hand; FocusVisualStyle = null; Margin = new(0, 0, 0, 6); AutomationProperties.SetName(this, title); IsChecked = on; SetValue(OnProperty, on ? 1.0 : 0); void Go() { set(IsChecked == true); To(OnProperty, IsChecked == true ? 1 : 0, 200); } Checked += (_, _) => Go(); Unchecked += (_, _) => Go(); }
    private void To(DependencyProperty q, double v, int ms) { if (Look.Motion) BeginAnimation(q, new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); else { BeginAnimation(q, null); SetValue(q, v); } }
    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); To(HoverProperty, 1, 140); } protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); To(HoverProperty, 0, 220); } protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); } protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, on = (double)GetValue(OnProperty), hover = (double)GetValue(HoverProperty); Look.Light(d, new Rect(0, 0, w, h), 10, 0, hover); var t = Look.Words(title, 14, Look.White, FontWeights.Normal, Look.Body, w - 84); d.DrawText(t, new Point(14, (h - t.Height) / 2 - .5));
        double x = w - 52, y = h / 2 - 11; Look.Light(d, new Rect(x, y, 40, 22), 11, on, 0); var eye = new Point(x + 12 + 16 * on, y + 11); double ry = 1.4 + 5.4 * on; d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(90 * on), Look.Holo.R, Look.Holo.G, Look.Holo.B)), null, eye, 9.6, ry + 2.8); d.DrawEllipse(new SolidColorBrush(Look.Mix(Look.Rgb(0xA7B6C2), Look.Mix(Look.Holo, Colors.White, .72), on)), null, eye, 6.8, ry); Look.Ring(d, this, w, h, 10);
    }
}

/// <summary>The way they still have to go: the rover drives along the line with the robot on its lid.</summary>
internal sealed class Way : FrameworkElement
{
    private const int Count = 41, Row = 8, Cw = 212, Ch = 300; private const double Rw = 144, Rh = 204; private static ImageSource[]? film; private double shown, clock; public double Goal; public event Action? Arrived; private bool told; public double Shown { get => shown; set => shown = value; }
    public Way() { Height = Rh + 34; film ??= Cut(); AutomationProperties.SetName(this, "Ход установки"); }
    private static ImageSource[] Cut() { var b = Look.Picture("ride.png"); var f = new ImageSource[Count]; for (int i = 0; i < Count; i++) { var c = new CroppedBitmap(b, new Int32Rect(i % Row * Cw, i / Row * Ch, Cw, Ch)); c.Freeze(); f[i] = c; } return f; }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer : FrameworkElementAutomationPeer, System.Windows.Automation.Provider.IRangeValueProvider { private readonly Way w; public Peer(Way w) : base(w) => this.w = w; protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar; protected override bool IsControlElementCore() => true; public override object GetPattern(PatternInterface i) => i == PatternInterface.RangeValue ? this : base.GetPattern(i); public void SetValue(double v) => throw new InvalidOperationException(); public bool IsReadOnly => true; public double LargeChange => 0; public double SmallChange => 0; public double Maximum => 100; public double Minimum => 0; public double Value => Math.Round(w.shown * 100); }
    /// <summary>The line follows the work smoothly and never faster than an eye can enjoy.</summary>
    public void Tick(double dt) { clock += dt; shown = Math.Min(Goal, shown + Math.Min(.95 * dt, (Goal - shown) * (1 - Math.Exp(-9 * dt)) + .02 * dt)); if (Goal >= 1 && shown > .9995 && !told) { shown = 1; told = true; Arrived?.Invoke(); } InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, y = Rh + 8, at = 58 + (w - 110) * shown; Look.Light(d, new Rect(0, y - 1, w, 8), 4, 0, 0); double end = Math.Max(8, w * shown); d.DrawRoundedRectangle(Look.B(0x5CD8FA, .16), null, new Rect(-3, y - 4, end + 6, 14), 7, 7); var g = new LinearGradientBrush(Look.Rgb(0x5CD8FA, .45), Look.Mix(Look.Holo, Colors.White, .45), 0); d.DrawRoundedRectangle(g, null, new Rect(1, y, end - 2, 6), 3, 3); double hop = Look.Motion ? 1.1 * Math.Sin(clock * 9) : 0; d.DrawImage(film![(int)(clock * 30) % Count], new Rect(at - Rw / 2, y - Rh + 5 + hop, Rw, Rh));
    }
}

/// <summary>Bright dust that hangs in the light of the picture.</summary>
internal sealed class Dust : FrameworkElement
{
    private sealed class Particle(double x, double y, double r, double v, double p, bool warm)
    {
        public readonly double X = x, Y = y, R = r, V = v, P = p;
        public readonly bool Warm = warm;
    }
    private readonly Particle[] all = new Particle[30]; private double clock; public Dust() { IsHitTestVisible = false; var r = new Random(20); for (int i = 0; i < all.Length; i++) all[i] = new(.34 + .66 * r.NextDouble(), r.NextDouble(), .7 + 1.3 * r.NextDouble(), .008 + .018 * r.NextDouble(), r.NextDouble() * 6.3, r.NextDouble() < .72); }
    public void Tick(double dt) { clock += dt; InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; foreach (var m in all) { double y = 1 - (m.Y + clock * m.V) % 1, x = m.X + .012 * Math.Sin(clock * .5 + m.P), a = Math.Sin(Math.PI * y) * (.35 + .35 * Math.Sin(clock * 1.3 + m.P * 3)); if (a < .02) continue; var c = m.Warm ? Look.Amber : Look.Cyan; var p = new Point(x * w, y * h); d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(a * 46), c.R, c.G, c.B)), null, p, m.R * 3, m.R * 3); d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(a * 255), c.R, c.G, c.B)), null, p, m.R, m.R); }
    }
}

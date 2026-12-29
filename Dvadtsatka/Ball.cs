using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>A favourite as a ball of light: dark glass with a bright rim, lines of a globe that turn slowly, thin lines of the hologram, and the picture of the site or program inside.</summary>
internal static class Ball
{
    public const double R = 32, Middle = 38, Name = 74; private static readonly Brush lines = Lines();
    private static Brush Lines() { var g = new DrawingGroup(); using (var d = g.Open()) { d.DrawRectangle(Brushes.Transparent, null, new(0, 0, 3, 3)); d.DrawRectangle(Skin.Fill(Colors.White), null, new(0, 0, 3, 1)); } var b = new DrawingBrush(g) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, 3, 3) }; b.Freeze(); return b; }
    private static Color A(Color c, double a) => Color.FromArgb((byte)(255 * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);
    private static Brush Round_(Point from, double r, params (double At, Color C)[] stops) { var b = new RadialGradientBrush { Center = new(.5, .5), GradientOrigin = from, RadiusX = r, RadiusY = r }; foreach (var (t, c) in stops) b.GradientStops.Add(new(c, t)); b.Freeze(); return b; }
    /// <summary>What does not move, once for every colour and the two ends of "under the mouse"; between them the lit one is laid over the other.</summary>
    private static (Color A, Color P, bool G, double K) key; private static ImageSource? calm, lit, shine; private const double Far = 50; private static readonly Rect Field = new(-Far, -Far, 2 * Far, 2 * Far);
    private static ImageSource Flat(Drawing g, double k) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.PushTransform(new TranslateTransform(Far, Far)); d.DrawDrawing(g); } int n = (int)Math.Ceiling(2 * Far * k); var b = new RenderTargetBitmap(n, n, 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
    private static void Prepare(Skin s, double k0)
    {
        if (calm is not null && key == (s.Accent, s.Panel, s.Glassy, k0)) return; key = (s.Accent, s.Panel, s.Glassy, k0); var white = Skin.Mix(s.Accent, Colors.White, .55); var c = new Point(0, 0);
        Drawing Body(double k)
        {
            var g = new DrawingGroup(); using (var d = g.Open())
            {
                double halo = R * (1.28 + .22 * k), edge = R / halo; d.DrawEllipse(Round_(new(.5, .5), .5, (edge * .96, A(s.Accent, .34 + .34 * k)), (edge + (1 - edge) * .4, A(s.Accent, .10 + .12 * k)), (1, A(s.Accent, 0))), null, c, halo, halo);
                var deep = s.Glassy ? Skin.Mix(Skin.Mix(s.Panel, Colors.Black, .25), s.Accent, .06 + .1 * k) : Skin.Mix(s.Panel, s.Accent, .05 + .08 * k); d.DrawEllipse(Round_(new(.42, .36), .5, (0, A(Skin.Mix(deep, s.Accent, .10), .90)), (.62, A(deep, .90)), (.86, A(Skin.Mix(deep, s.Accent, .36 + .16 * k), .86)), (1, A(Skin.Mix(deep, s.Accent, .78), .92))), null, c, R, R);
                d.DrawEllipse(Round_(new(.5, 1.02), .62, (0, A(white, .42 + .2 * k)), (.5, A(s.Accent, .12)), (1, A(s.Accent, 0))), null, c, R - 1, R - 1); // light from below, where the pet is
            }
            g.Freeze(); return g;
        }
        calm = Flat(Body(0), k0); lit = Flat(Body(1), k0); var h = new DrawingGroup(); using (var d = h.Open())
        {
            var rim = new LinearGradientBrush(A(Colors.White, .85), A(s.Accent, .45), 65); rim.Freeze(); var p = new Pen(rim, 1.2); p.Freeze(); d.DrawEllipse(null, p, c, R - .6, R - .6);
            d.PushTransform(new RotateTransform(-32)); d.DrawEllipse(Round_(new(.5, .3), .5, (0, A(Colors.White, .62)), (1, A(Colors.White, 0))), null, new(0, -R * .70), R * .46, R * .17); d.Pop();
        }
        shine = Flat(h, k0);
    }

    /// <summary>w: width of the part, hover 0..1, time in seconds; seed: every ball stands a little differently.</summary>
    public static void Paint(DrawingContext d, Skin s, IDesk m, Fav f, double w, double hover, double time, int seed, double dpi, Action came)
    {
        var c = new Point(w / 2, Middle); var icon = Apps.Icon(f, came); double side = 32; var box = new Rect(c.X - side / 2, c.Y - side / 2, side, side); var word = icon is null ? m.Text(f.Name.Length > 0 ? char.ToUpper(f.Name[0]).ToString() : "?", 29, true, s.Contrast ? s.Ink : s.Glassy ? Colors.White : s.Ink) : null;
        if (s.Contrast) { d.DrawEllipse(Skin.Fill(s.Panel), Skin.Line(s.Ink, 1.5 + 2 * hover), c, R - 2, R - 2); if (icon is not null) d.DrawImage(icon, box); else d.DrawText(word!, new(c.X - word!.Width / 2, c.Y - word.Height / 2)); return; }
        Prepare(s, dpi * 1.15); d.PushTransform(new TranslateTransform(c.X, c.Y)); double q = time * (.45 + .5 * hover) + seed * 1.7, ring = q * 1.9; if (hover > .01) Ring(d, s, hover, ring, true); d.PushOpacity(1 - hover); d.DrawImage(calm, Field); d.Pop(); if (hover > .01) { d.PushOpacity(hover); d.DrawImage(lit, Field); d.Pop(); }
        var line = Skin.Line(Skin.Mix(s.Accent, Colors.White, s.Glassy ? .25 : 0), .8, .26 + .22 * hover); for (int i = 0; i < 3; i++) { double x = Math.Abs(Math.Sin(q * .5 + i * Math.PI / 3)) * (R - 1.5); d.DrawEllipse(null, line, new(0, 0), Math.Max(.4, x), R - 1.5); } foreach (double v in new[] { -.5, 0, .5 }) { double x = Math.Sqrt(1 - v * v) * (R - 1.5); d.DrawEllipse(null, line, new(0, v * (R - 1.5) * .96), x, x * .2); }
        // a calm place for the picture, the lines pass behind it
        d.DrawEllipse(Dark(s), null, new(0, 0), R * .86, R * .86); if (icon is not null) { d.DrawImage(icon, new(-side / 2, -side / 2, side, side)); } else d.DrawText(word!, new(-word!.Width / 2, -word.Height / 2));
        if (s.Glassy) { d.PushClip(Whole); d.PushOpacity(.055); d.DrawRectangle(lines, null, new(-R, -R, 2 * R, 2 * R)); d.Pop(); double y = ((time * .28 + seed * .37) % 1.6 - .3) * 2 * R - R; if (y < R && y > -R - 16) { var g = new LinearGradientBrush(A(s.Accent, 0), A(Skin.Mix(s.Accent, Colors.White, .4), .30), 90); g.Freeze(); d.DrawRectangle(g, null, new(-R, y, 2 * R, 15)); } d.Pop(); }
        d.DrawImage(shine, Field); if (hover > .01) Ring(d, s, hover, ring, false); d.Pop();
    }
    private static readonly Geometry Whole = Circle(); private static Geometry Circle() { var g = new EllipseGeometry(new(0, 0), R - 1, R - 1); g.Freeze(); return g; }
    private static (Color, bool, Brush)? dark; private static Brush Dark(Skin s) { if (dark is { } k && k.Item1 == s.Panel && k.Item2 == s.Glassy) return k.Item3; var c = s.Glassy ? Skin.Mix(s.Panel, Colors.Black, .35) : s.Panel; var b = Round_(new(.5, .5), .5, (0, A(c, .78)), (.55, A(c, .62)), (1, A(c, 0))); dark = (s.Panel, s.Glassy, b); return b; }
    /// <summary>The ring of light round the ball under the mouse, with a spark that runs along it; one half behind the ball, one in front.</summary>
    private static void Ring(DrawingContext d, Skin s, double k, double t, bool behind)
    {
        double a = R * 1.24, b = R * .30; d.PushTransform(new RotateTransform(-14)); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new(-a, 0), false, false); x.ArcTo(new(a, 0), new(a, b), 0, false, behind ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false); } g.Freeze();
        d.DrawGeometry(null, Skin.Line(Skin.Mix(s.Accent, Colors.White, .3), 1.3, (behind ? .4 : .9) * k), g); double y = Math.Sin(t) * b; if (y < 0 == behind) { var p = new Point(Math.Cos(t) * a, y); d.DrawEllipse(Skin.Fill(s.Accent, .35 * k), null, p, 4.6, 4.6); d.DrawEllipse(Skin.Fill(Colors.White, k), null, p, 1.9, 1.9); } d.Pop();
    }
}

/// <summary>How the favourites look: one of two tiles with a small drawing.</summary>
internal sealed class ViewTile(IDesk m, string title, bool balls, Func<bool> chosen, Action take, string help = "") : Part(m, title)
{
    private double on = chosen() ? 1 : 0; protected override bool? Is => chosen(); protected override AutomationControlType Kind => AutomationControlType.RadioButton; protected internal override string Spoken => "Вид любимого: " + Title.ToLower();
    public override void Press() { take(); base.Press(); M.Stir(true); }
    public override bool Tick(double dt) { bool b = Go(ref on, chosen() ? 1 : 0, 14, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; Plate(d, S.Card, 1, on); if (on > .01 && !S.Holo) d.DrawRoundedRectangle(Skin.Fill(S.Accent, S.Contrast ? 0 : .14 * on), Skin.Line(S.Accent, 2, on), new(1, 1, w - 2, h - 2), Round - 1, Round - 1);
        var c = Skin.Mix(S.Soft, S.Contrast ? S.Ink : S.Accent, Math.Max(on, Hover * .5)); var p = Skin.Line(c, 1.5); var o = new Point(24, h / 2); d.PushTransform(new ScaleTransform(.82, .82, o.X, o.Y));
        if (balls) foreach (var (x, y, r) in new[] { (-10.5, 4.5, 5.0), (10.5, 4.5, 5), (0, -2.5, 7.5) }) { var q = new Point(o.X + x, o.Y + y); d.DrawEllipse(Skin.Fill(S.Card), p, q, r, r); d.DrawEllipse(null, Skin.Line(c, 1, .6), q, r * .42, r); d.DrawEllipse(null, Skin.Line(c, 1, .6), q, r, r * .3); }
        else foreach (double a in new[] { -24.0, 24, 0 }) { d.PushTransform(new RotateTransform(a, o.X, o.Y + 14)); d.DrawRoundedRectangle(Skin.Fill(S.Card), p, new(o.X - 5.5, o.Y - 11, 11, 17), 2.5, 2.5); d.Pop(); }
        d.Pop(); var t = M.Text(Title, 13, false, S.Ink, w - 48); if (help.Length == 0) { d.DrawText(t, new(43, (h - t.Height) / 2)); return; } var n = M.Text(help, 10.5, false, S.Soft, w - 46); double y0 = (h - t.Height - n.Height) / 2; d.DrawText(t, new(43, y0)); d.DrawText(n, new(43, y0 + t.Height));
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>
/// The favourites as a fan of glass cards that a pet holds up. Seven cards are in sight; what does not fit lies folded at both ends and comes with the wheel, with a drag or with the arrows,
/// like a deck in the hand. Letters typed leave only the cards that fit. Places are in units of 1/96 inch on the screen.
/// </summary>
internal sealed class Fan : FrameworkElement, IDesk
{
    internal const double CardW = 78, CardH = 108, Inner = 146, Lift = 15, Pitch = 17.4, Half = 3; private const double Row = 30, Edge = 8;
    private readonly FavSettings set; private readonly Canvas view = new(); private readonly Dictionary<Fav, FanCard> cards = []; private readonly List<FanCard> deck = []; private readonly List<Pill> themes = []; private readonly SignButton more, seek; private readonly Skin skin; private readonly Rect area; private readonly Point pivot, light; private readonly double tilt, droop, dpi; private readonly bool down, balls; internal const double Apart = 79; /* from ball to ball */ internal bool Balls => balls; internal double Dpi => dpi; internal double Clock { get; private set; }
    private HwndSource? source; private double pos, goal, open, said; private bool closing, ticking, keys, dragged; private string theme = "", words = "", say = ""; private TimeSpan last; private FanCard? chosen; private double pull, from; private Point mouse;
    public Skin Skin => skin; public bool Keys => keys; public event Action? Closed; public Action? Settings; internal nint Handle => source?.Handle ?? 0; internal IReadOnlyList<FanCard> Deck => deck; internal double Pos => pos; internal double Goal => goal; internal Point Origin { get; } internal bool Launched { get; private set; } internal string Words => words; internal string Theme => theme; internal bool Down => down; internal Point Pivot => pivot;

    /// <summary>area and pet are in units of 1/96 inch; lamp is where the light comes from.</summary>
    internal Fan(FavSettings s, Skin k, Rect screen, Rect pet, Point? lamp, double scale)
    {
        set = s; skin = k; area = screen; dpi = scale; balls = s.Spheres; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, "Любимое"); TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); InputMethod.SetIsInputMethodEnabled(this, true);
        // above the pet; below it when there is no room; near an edge of the screen the fan leans away from the edge
        const double tall = Inner + CardH + Lift, wide = 236; double x = pet.X + pet.Width / 2, y = pet.Y + pet.Height * .5; double above = y - screen.Top, under = screen.Bottom - y; down = above < tall + Row + 2 * Edge && under > above; double left = x - screen.Left, right = screen.Right - x; tilt = Math.Clamp(left < wide ? (wide - left) * .26 : right < wide ? -(wide - right) * .26 : 0, -36, 36); if (balls) { droop = 8 - Math.Abs(tilt) / 36 * 6; tilt = 0; } /* balls stand upright in a flat arc; near an edge the arc is flatter still, above the head of the pet */
        double far = tall + Row + 2 * Edge; y = down ? Math.Clamp(y, screen.Top + 40, Math.Max(screen.Top + 40, screen.Bottom - far)) : Math.Clamp(y, Math.Min(screen.Bottom - 40, screen.Top + far), screen.Bottom - 40); // the outermost cards of a leaning fan still have to be on the screen
        double lo = 0, hi = 0; for (double u = -Half; u <= Half; u += .5) foreach (var c in Corners(u, new(0, 0))) { lo = Math.Min(lo, c.X); hi = Math.Max(hi, c.X); } x = Math.Clamp(x, screen.Left - lo + Edge, Math.Max(screen.Left - lo + Edge, screen.Right - hi - Edge)); pivot = new(x, y); light = lamp ?? new(pet.X + pet.Width / 2, y);
        double l = Math.Floor((x - 330) * dpi) / dpi, t = Math.Floor((down ? y - 150 : y - far - 14) * dpi) / dpi; Origin = new(l, t); Width = 660; Height = far + 164; AddVisualChild(view); AddLogicalChild(view); view.Width = Width; view.Height = Height;
        more = new(this, "Добавить или убрать", Signs.Plus, size: 17) { Solid = true, Do = () => { Close(true); Settings?.Invoke(); } }; seek = new(this, "Показать все", Signs.Cross, size: 14) { Solid = true, Do = () => Look("") }; view.Children.Add(more); view.Children.Add(seek); seek.Visibility = Visibility.Collapsed;
        var there = FavSettings.Themes.Where(n => set.All.Any(f => f.Theme == n)).ToArray(); if (there.Length > 0) foreach (var n in new[] { "" }.Concat(there)) { var p = new Pill(this, n.Length == 0 ? "Все" : n, on: () => theme == n, size: 12.5) { Do = () => { theme = n; Deal(true); } }; themes.Add(p); view.Children.Add(p); }
        Deal(true); pos = goal;
    }

    // ---- where a card lies: u counts cards from the middle of the fan
    private static double Squeeze(double u) { double a = Math.Abs(u), k = a <= Half ? a : Half + (1 - Math.Exp(-(a - Half) * .8)) * .62; return Math.Sign(u) * k; }
    private (Point Foot, double Turn, double Size, double Seen) Lie(double u, double lift, double spread, Point c)
    {
        if (balls)
        {   // they come out of the light of the pet and grow on the way
            double v = Squeeze(u), far = Math.Max(0, Math.Abs(u) - Half), dir = down ? 1 : -1; var to = new Point(c.X + v * Apart, c.Y + dir * (Inner + lift - droop * v * v)); var from = c + (light - pivot); return (from + (to - from) * spread, 0, (1 - .22 * Math.Min(1, far)) * (.2 + .8 * spread), Math.Clamp(1.15 - far * .85, 0, 1));
        }
        double q = Squeeze(u) * Pitch * spread, a = (tilt * (down ? -1 : 1) + q) * Math.PI / 180, r = Inner * (.55 + .45 * spread) + lift, over = Math.Max(0, Math.Abs(u) - Half), up = down ? 1 : -1; double seen = Math.Clamp(1.15 - over * .75, 0, 1); return (new(c.X + Math.Sin(a) * r, c.Y + up * Math.Cos(a) * r), (q * .84 + tilt * .4 * (down ? -1 : 1)) * (down ? -1 : 1), (1 - .16 * Math.Min(1, over)) * (.6 + .4 * spread), seen);
    }
    private IEnumerable<Point> Corners(double u, Point c)
    {
        var (f, turn, size, _) = Lie(u, Lift, 1, c); double t = turn * Math.PI / 180, cos = Math.Cos(t), sin = Math.Sin(t); foreach (var (x, y) in new[] { (-CardW / 2, 0.0), (CardW / 2, 0), (-CardW / 2, -CardH), (CardW / 2, -CardH) }) { double v = down ? y + CardH : y; yield return new(f.X + (x * cos - v * sin) * size, f.Y + (x * sin + v * cos) * size); }
    }
    /// <summary>The four corners of a card at rest, on the screen; for the self-test.</summary>
    internal Point[] Place(FanCard c) => [.. Corners(c.At - pos, pivot)]; internal double Seen(FanCard c) => Lie(c.At - pos, 0, 1, pivot).Seen;

    /// <summary>Puts the cards that fit into the hand.</summary>
    private void Deal(bool middle)
    {
        deck.Clear(); foreach (var f in set.Deck(theme, words)) { if (!cards.TryGetValue(f, out var c)) { cards[f] = c = new FanCard(this, f) { At = 0 }; c.Do = () => Launch(c); view.Children.Add(c); } deck.Add(c); } foreach (var c in cards.Values) { int i = deck.IndexOf(c); if (i >= 0) { if (c.On <= 0) c.At = i; c.Index = i; } else c.Index = -1; }
        goal = Bound(middle ? (deck.Count - 1) / 2.0 : goal); if (deck.Count > 2 * Half + 1) goal = Math.Round(goal); seek.Visibility = words.Length > 0 ? Visibility.Visible : Visibility.Collapsed; foreach (var p in themes) p.Visibility = words.Length > 0 ? Visibility.Collapsed : Visibility.Visible; Lines(); InvalidateVisual(); Stir(true);
    }
    /// <summary>All in sight: the fan stands still. Otherwise its end comes to the end of the hand and no further.</summary>
    private double Bound(double v) => deck.Count <= 2 * Half + 1 ? (deck.Count - 1) / 2.0 : Math.Clamp(v, Half, deck.Count - 1 - Half);
    internal void Turn(double by) { goal = Bound(goal + by); Stir(); }
    internal void Look(string s) { words = s; say = ""; Deal(true); if (!closing) Keyboard.Focus(this); }
    /// <summary>The line of themes beyond the cards.</summary>
    private void Lines()
    {
        double y = (down ? pivot.Y + Inner + CardH + Lift + Edge : pivot.Y - Inner - CardH - Lift - Edge - Row) - Origin.Y, all = 34; var w = themes.Select(p => Math.Ceiling(Text(p.Title, 12.5, false, skin.Ink).Width) + 22).ToArray(); if (words.Length == 0) all += w.Sum() + 6 * w.Length; else all += Math.Clamp(Text(words, 13.5, true, skin.Ink).Width + 46, 90, 240) + 46;
        double x = pivot.X + Math.Sin(tilt * Math.PI / 180) * 210 - all / 2; x = Math.Clamp(x, area.Left + Edge, Math.Max(area.Left + Edge, area.Right - all - Edge)) - Origin.X; row = new(x, y, all, Row); void Set(FrameworkElement e, double at, double wide) { e.Width = wide; e.Height = Row - 2; Canvas.SetLeft(e, Math.Round(at)); Canvas.SetTop(e, Math.Round(y)); } double q = x; if (words.Length == 0) for (int i = 0; i < w.Length; i++) { Set(themes[i], q, w[i]); q += w[i] + 6; } else { q = x + all - 74; Set(seek, q, 30); q += 40; } Set(more, q, 34);
    }
    private Rect row; /* the corners of that line on the screen, for the self-test */ internal Point[] Bars => [new(row.X + Origin.X, row.Y + Origin.Y), new(row.Right + Origin.X, row.Bottom + Origin.Y)]; internal void Shape_() => Shape();

    // ---- motion
    public void Stir(bool redraw = false) { if (redraw) { foreach (var c in deck) c.InvalidateVisual(); foreach (var p in themes) p.InvalidateVisual(); } if (ticking || source is null) return; ticking = true; last = default; CompositionTarget.Rendering += Frame; }
    private void Frame(object? o, EventArgs e) { var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == default ? 1 / 60.0 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!Step(dt)) { ticking = false; CompositionTarget.Rendering -= Frame; } }
    private double rest; internal bool Step(double dt)
    {
        bool m = false, move = skin.Motion; bool Go(ref double x, double to, double speed) { if (x == to) return false; x = move ? x + (to - x) * (1 - Math.Exp(-dt * speed)) : to; if (Math.Abs(to - x) < .002) x = to; return true; }
        Clock += dt; if (closing) { open = move ? open - dt / .17 : 0; if (open <= 0) { open = 0; End(); return false; } m = true; } else if (open < 1) { open = move ? Math.Min(1, open + dt / .34) : 1; m = true; } m |= Go(ref pos, goal, 13);
        foreach (var c in cards.Values) { m |= c.Tick(dt); if (c.Index >= 0) m |= Go(ref c.At, c.Index, 14); m |= Go(ref c.On, c.Index >= 0 ? 1 : 0, 17); } foreach (var p in themes) m |= p.Tick(dt); m |= more.Tick(dt) | seek.Tick(dt); if (said > 0) { said -= dt; m = true; if (said <= 0) say = ""; }
        if (balls && move && !closing)
        {   // while nothing else happens the balls float at a lower rate: a window that lets the desktop shine through is dear to paint
            rest += dt; if (!m && rest < (deck.Any(c => c.Rise > .02) ? 1 / 60.0 : 1 / 30.0) - .003) return true; rest = 0; foreach (var c in deck) if (c.Visibility == Visibility.Visible) c.InvalidateVisual(); Shape(); if (m) InvalidateVisual(); return true;
        }
        Shape(); InvalidateVisual(); return m;
    }
    /// <summary>Lays all cards as the numbers say.</summary>
    private void Shape()
    {
        var c0 = new Point(pivot.X - Origin.X, pivot.Y - Origin.Y); double k = closing ? open : 1 - Math.Pow(1 - open, 3); view.Opacity = Math.Clamp(open * 1.8, 0, 1); foreach (var c in cards.Values)
        {
            double u = c.At - pos, late = closing ? k : Math.Clamp(k * 1.25 - Math.Min(3, Math.Abs(u)) * .06, 0, 1); var (f, turn, size, seen) = Lie(u, Lift * c.Rise, late, c0); double see = seen * c.On * (closing && chosen is not null && c != chosen ? open * .6 : 1); if (see < .01) { c.Visibility = Visibility.Collapsed; continue; } c.Visibility = Visibility.Visible; c.Opacity = see; c.IsHitTestVisible = seen > .55 && c.Index >= 0 && !closing; if (closing && c == chosen) size *= 1 + .25 * (1 - open); size *= 1 + .05 * c.Rise;
            if (balls && skin.Motion && !closing) f.Y += Math.Sin(Clock * 1.5 + c.Seed * 2.1) * 2.2 * k;
            var t = new TransformGroup { Children = { new TranslateTransform(-CardW / 2, down ? 0 : -CardH), new ScaleTransform(size, size), new RotateTransform(turn), new TranslateTransform(f.X, f.Y) } }; t.Freeze(); c.RenderTransform = t; Panel.SetZIndex(c, c == chosen ? 900 : (int)(100 - Math.Abs(u) * 10) + (int)(c.Rise * 300));
        }
    }

    // ---- painting: the light from the hand of the pet, and how far the deck is turned
    protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => view; protected override Size MeasureOverride(Size s) { view.Measure(new(Width, Height)); return new(Width, Height); } protected override Size ArrangeOverride(Size s) { view.Arrange(new(0, 0, Width, Height)); return s; } protected override HitTestResult? HitTestCore(PointHitTestParameters p) => null;
    protected override void OnRender(DrawingContext d)
    {
        double k = Math.Clamp(open, 0, 1); var c0 = new Point(pivot.X - Origin.X, pivot.Y - Origin.Y); var l = new Point(light.X - Origin.X, light.Y - Origin.Y);
        if (!skin.Contrast) foreach (var c in deck) { double u = c.At - pos; var (f, _, _, seen) = Lie(u, Lift * c.Rise, 1, c0); if (seen < .3) continue; var way = f - l; if (way.Length < 24) continue; var a = l + way * (18 / way.Length); var g = new LinearGradientBrush(Color.FromArgb(0, skin.Accent.R, skin.Accent.G, skin.Accent.B), Color.FromArgb((byte)(255 * (.20 + .5 * c.Rise) * k * seen), skin.Accent.R, skin.Accent.G, skin.Accent.B), a, f) { MappingMode = BrushMappingMode.Absolute }; g.Freeze(); d.DrawLine(new Pen(g, 1.1 + c.Rise), a, a + (f - a) * k); }
        if (deck.Count > 2 * Half + 1)
        {   // a thin arc below the cards: the bright part is what is in the hand
            double r = Inner - 13, whole = 34, share = (2 * Half + 1) / deck.Count, at = (pos - Half) / (deck.Count - 1 - 2 * Half), b = -whole + 2 * whole * (1 - share) * at; Arc(d, c0, r, -whole, whole, skin.Contrast ? skin.Ink : skin.Accent, skin.Contrast ? .4 : .22, k); Arc(d, c0, r, b, b + 2 * whole * share, skin.Contrast ? skin.Ink : skin.Accent, .95, k);
        }
        string t = say.Length > 0 ? say : deck.Count == 0 ? words.Length > 0 ? "Ничего не нашлось" : theme.Length > 0 ? "Здесь пока пусто" : "Нажмите на плюс и выберите сайты и программы" : ""; if (t.Length > 0) { var q = Text(t, 13, false, skin.Ink, 420); double a = (tilt * (down ? -1 : 1)) * Math.PI / 180, w = q.Width + 26, x = Math.Clamp(c0.X + Math.Sin(a) * 190 - w / 2, area.Left + Edge - Origin.X, Math.Max(area.Left + Edge - Origin.X, area.Right - w - Edge - Origin.X)), y = say.Length > 0 && deck.Count > 0 ? row.Y + (down ? Row + 4 : -Row - 2) : c0.Y + (down ? 1 : -1) * 190 - 16; y = Math.Clamp(y, area.Top - Origin.Y + 2, area.Bottom - Origin.Y - 34); d.PushOpacity(k); Glass(d, new(x, y, w, 32), 11, 0); d.DrawText(q, new(x + 13, y + (32 - q.Height) / 2)); d.Pop(); }
        if (words.Length > 0) { double w = row.Width - 80; d.PushOpacity(k); Glass(d, new(row.X, row.Y, w, Row - 2), 9, .3); d.PushTransform(new MatrixTransform(15 / 24.0, 0, 0, 15 / 24.0, row.X + 9, row.Y + 6.5)); d.DrawGeometry(null, Skin.Line(skin.Soft, 2.6), Signs.Search); d.Pop(); var q = Text(words, 13.5, true, skin.Ink, w - 36); d.DrawText(q, new(row.X + 30, row.Y + (Row - 2 - q.Height) / 2)); d.Pop(); }
    }
    private void Arc(DrawingContext d, Point c, double r, double a, double b, Color col, double alpha, double k)
    {
        Point P(double q) { double t = (tilt * (down ? -1 : 1) + q) * Math.PI / 180; return new(c.X + Math.Sin(t) * r, c.Y + (down ? 1 : -1) * Math.Cos(t) * r); } var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(P(a), false, false); for (double q = a + 2; q < b; q += 2) x.LineTo(P(q), true, true); x.LineTo(P(b), true, true); } g.Freeze(); d.DrawGeometry(null, Skin.Line(col, 3, alpha * k), g);
    }
    /// <summary>The glass of a card or a label: dark, with a thin edge of light.</summary>
    internal void Glass(DrawingContext d, Rect r, double round, double lit)
    {
        var s = skin; if (s.Contrast) { d.DrawRoundedRectangle(Skin.Fill(s.Panel), Skin.Line(s.Ink, 1 + 2 * lit), new(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), round, round); return; }
        round *= s.Bend; if (!s.Glassy) { for (int i = 4; i >= 1; i--) { var q = r; q.Offset(0, 2); q.Inflate(i * 1.2 - 1, i * 1.2 - 1); d.DrawRoundedRectangle(Skin.Fill(Colors.Black, .05), null, q, round + i, round + i); } var b = new Rect(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1); d.DrawRoundedRectangle(Skin.Fill(Skin.Mix(s.Panel, s.Accent, .22 * lit)), Skin.Line(Skin.Mix(s.Edge, s.Accent, lit), 1.2 + lit), b, round, round); s.Cloth(d, b, round); return; }
        static Color A(Color c, double a) => Color.FromArgb((byte)(255 * a), c.R, c.G, c.B); for (int i = 4; i >= 1; i--) { var q = r; q.Offset(0, 2); q.Inflate(i * 1.2 - 1, i * 1.2 - 1); d.DrawRoundedRectangle(Skin.Fill(Colors.Black, .05), null, q, round + i, round + i); }
        var top = Skin.Mix(Skin.Mix(s.Panel, Colors.White, .07), s.Accent, .10 + .42 * lit); var low = Skin.Mix(Skin.Mix(s.Panel, Colors.Black, .12), s.Accent, .22 * lit); var g = new LinearGradientBrush(A(top, .93), A(low, .95), 90); g.Freeze(); var e = new Pen(new LinearGradientBrush(A(Skin.Mix(s.Accent, Colors.White, .45), .65 + .35 * lit), A(s.Accent, .28 + .5 * lit), 90), 1 + .5 * lit); e.Freeze(); d.DrawRoundedRectangle(g, e, new(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1), round, round); d.DrawLine(Skin.Line(Colors.White, 1, .16 + .2 * lit), new(r.X + round, r.Y + 1.7), new(r.Right - round, r.Y + 1.7));
    }
    private static readonly FontFamily Family = new("Segoe UI Variable Text, Segoe UI"); private static readonly Typeface Plain = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    public FormattedText Text(string s, double size, bool bold, Color c, double max = 0) { var t = new FormattedText(s, NoteDates.Ru, FlowDirection.LeftToRight, skin.Face(bold) ?? (bold ? Bold : Plain), size, Skin.Fill(c), null, TextFormattingMode.Ideal, dpi); if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; } return t; }
    public void Film(string name, Action<ImageSource[]> ready) { }

    // ---- mouse
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { Turn(-Math.Sign(e.Delta)); e.Handled = true; }
    protected override void OnPreviewMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); if (keys && (p - mouse).Length > 3) { keys = false; Stir(); } if (!keys) mouse = p; }
    /// <summary>A card is held and the mouse goes: the whole deck is pulled along.</summary>
    internal void Grab(Point p) { pull = p.X; from = goal; dragged = false; } internal bool Pull(Point p) { double by = p.X - pull; if (!dragged && Math.Abs(by) < 7) return false; if (deck.Count <= 2 * Half + 1) return dragged; dragged = true; goal = Bound(from - by / (balls ? Apart : 58)); Stir(); return true; } internal bool Let() { bool was = dragged; if (was) { goal = Bound(Math.Round(goal)); Stir(); } dragged = false; return was; }

    // ---- keyboard: arrows turn the fan, letters search, Enter opens
    protected override void OnTextInput(TextCompositionEventArgs e) { var s = new string([.. e.Text.Where(c => !char.IsControl(c))]); if (s.Length == 0 || words.Length == 0 && s == " ") return; e.Handled = true; if (words.Length < 40) Look(words + s); }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; var here = Keyboard.FocusedElement as FanCard; e.Handled = true; switch (k)
        {
            case Key.Escape: if (words.Length > 0) Look(""); else Close(true); break; case Key.F4 when (Keyboard.Modifiers & ModifierKeys.Alt) != 0: Close(true); break; case Key.Back: if (words.Length > 0) Look(words[..^1]); break;
            case Key.Left or Key.Right or Key.Home or Key.End: { if (deck.Count == 0) break; int at = here is null ? -1 : deck.IndexOf(here), n = k == Key.Home ? 0 : k == Key.End ? deck.Count - 1 : at < 0 ? (int)Math.Round(goal) : Math.Clamp(at + (k == Key.Right ? 1 : -1), 0, deck.Count - 1); Choose(n); break; }
            case Key.Up or Key.Down or Key.Tab: { var l = themes.Where(p => p.Visibility == Visibility.Visible).Cast<Part>().Append(more).ToList(); keys = true; int i = l.IndexOf((Keyboard.FocusedElement as Part)!); if (k == Key.Tab && i >= 0 && i < l.Count - 1) Keyboard.Focus(l[i + 1]); else if (i >= 0) { if (deck.Count > 0) Choose((int)Math.Round(goal)); } else Keyboard.Focus(l[0]); Stir(); break; }
            case Key.Enter: keys = true; if (Keyboard.FocusedElement is Part p) p.Press(); else if (deck.Count > 0 && (words.Length > 0 || deck.Count == 1)) Launch(set.All.Count > 0 ? deck.MaxBy(c => c.Fav.Used)! : deck[0]); break; case Key.Space when words.Length == 0 && Keyboard.FocusedElement is Part q: keys = true; q.Press(); break; default: e.Handled = false; break;
        }
    }
    internal void Choose(int n) { keys = true; mouse = Mouse.GetPosition(this); n = Math.Clamp(n, 0, deck.Count - 1); Keyboard.Focus(deck[n]); if (n < goal - Half) goal = Bound(n + Half); if (n > goal + Half) goal = Bound(n - Half); Stir(); }

    // ---- window
    internal void Launch(FanCard c) { if (closing) return; if (!set.Open(c.Fav)) { say = $"Не удалось открыть: {c.Fav.Name}"; said = 4; Stir(); return; } chosen = c; Launched = true; Close(false); }
    internal void Show()
    {
        var p = new HwndSourceParameters("Любимое") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 8, PositionX = (int)Math.Round(Origin.X * dpi), PositionY = (int)Math.Round(Origin.Y * dpi), Width = (int)Math.Ceiling(Width * dpi), Height = (int)Math.Ceiling(Height * dpi), UsesPerPixelOpacity = true, TreatAncestorsAsNonClientArea = false };
        source = new HwndSource(p) { SizeToContent = SizeToContent.Manual }; source.CompositionTarget!.BackgroundColor = Colors.Transparent; Shape(); source.RootVisual = this; source.AddHook(Hook); Native.SetWindowPos(source.Handle, -1, p.PositionX, p.PositionY, p.Width, p.Height, 0x0040); LayeredWindow.SetForegroundWindow(source.Handle); Keyboard.Focus(this); Stir();
    }
    private nint Hook(nint w, int m, nint a, nint b, ref bool done) { if (m == 0x0006 && (a & 0xFFFF) == 0) Close(false); return 0; }
    /// <summary>byHand: the person closed it, so the program that was in front before gets the keyboard back.</summary>
    internal bool ByHand { get; private set; } internal void Close(bool byHand = true) { if (closing) return; closing = true; ByHand = byHand; if (source is null) { End(); return; } Stir(); }
    private void End() { ticking = false; CompositionTarget.Rendering -= Frame; var s = source; source = null; Closed?.Invoke(); s?.Dispose(); }
    /// <summary>For pictures: as it is when everything has come to rest.</summary>
    internal void Ready(double k = 1) { open = k; pos = goal; foreach (var c in cards.Values) { c.On = c.Index >= 0 ? 1 : 0; if (c.Index >= 0) c.At = c.Index; } Shape(); InvalidateVisual(); }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer(Fan m) : FrameworkElementAutomationPeer(m) { protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Menu; protected override bool IsControlElementCore() => true; }
}

/// <summary>One card of the fan: the picture of the site or program and its name.</summary>
internal sealed class FanCard : Part
{
    private readonly Fan fan; public Fav Fav { get; } public int Index; public double At, On; public double Rise => Hover; /* the middle of its picture */ internal double Eye => fan.Balls ? Ball.Middle : fan.Down ? 36 : 65; internal int Seed { get; } protected override double Round => 13; private bool shown;
    public FanCard(Fan f, Fav x) : base(f, x.Name) { fan = f; Fav = x; foreach (char c in x.Target) Seed = (Seed * 31 + c) % 97; Width = Fan.CardW; Height = Fan.CardH; }
    protected internal override string Spoken => Fav.Site ? Title + ", сайт" : Title; protected override AutomationControlType Kind => AutomationControlType.MenuItem;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { fan.Grab(e.GetPosition(fan)); base.OnMouseLeftButtonDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (Held) fan.Pull(e.GetPosition(fan)); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (fan.Let()) { Held = false; ReleaseMouseCapture(); e.Handled = true; return; } base.OnMouseLeftButtonUp(e); }
    internal void Hovered(double k) { Hover = k; InvalidateVisual(); }
    protected override void Paint(DrawingContext d)
    {
        if (fan.Balls) { Globe(d); return; }
        double w = ActualWidth, h = ActualHeight, side = 40; fan.Glass(d, All, Round, Hover); bool low = fan.Down; /* the name stands at the outer edge, where the cards are spread most */ var r = new Rect((w - side) / 2, low ? 16 : 45, side, side); Picture(d, Fav, r, S, M, () => { shown = true; InvalidateVisual(); M.Stir(); }); _ = shown;
        var t = M.Text(Title, 12, Hover > .5, Skin.Mix(Skin.Mix(S.Soft, S.Ink, .7), S.Ink, Hover)); t.MaxTextWidth = w - 10; t.MaxLineCount = 2; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center; d.DrawText(t, new(5, (low ? 65 : 8) + (34 - t.Height) / 2)); if (Fav.Site) { var c = new Point(r.Right - 1, r.Bottom - 1); d.DrawEllipse(Skin.Fill(S.Panel), Skin.Line(S.Contrast ? S.Ink : S.Accent, 1, .7), c, 8, 8); Sign(d, Signs.Link, c.X - 5.5, c.Y - 5.5, 11, S.Ink, 1.2); }
    }
    private void Globe(DrawingContext d)
    {
        double w = ActualWidth; Ball.Paint(d, S, M, Fav, w, Hover, S.Motion ? fan.Clock : 0, Seed, fan.Dpi, () => { InvalidateVisual(); M.Stir(); }); if (Fav.Site) { var c = new Point(w / 2 + 22, Ball.Middle + 23); d.DrawEllipse(Skin.Fill(S.Panel), Skin.Line(S.Contrast ? S.Ink : S.Accent, 1, .8), c, 8, 8); Sign(d, Signs.Link, c.X - 5.5, c.Y - 5.5, 11, S.Ink, 1.2); }
        var t = M.Text(Title, 12, Hover > .5, S.Ink); t.MaxTextWidth = w - 10; t.MaxLineCount = Hover > .5 ? 3 : 2; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center; double tw = Math.Min(w, t.Width + 12); d.DrawRoundedRectangle(Skin.Fill(S.Contrast ? S.Panel : Skin.Mix(S.Panel, S.Accent, .16 * Hover), .84), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : Skin.Line(S.Accent, 1, .16 + .5 * Hover), new((w - tw) / 2 + .5, Ball.Name + .5, tw - 1, t.Height + 1), 7, 7); d.DrawText(t, new(5, Ball.Name + 1));
    }
    /// <summary>The picture of a favourite, or its first letter on a plate of its own colour.</summary>
    internal static void Picture(DrawingContext d, Fav f, Rect r, Skin s, IDesk m, Action came)
    {
        if (Apps.Icon(f, came) is { } b) { d.DrawImage(b, r); return; } uint h = 2166136261; foreach (char c in f.Name) h = (h ^ c) * 16777619; Color[] all = [Color.FromRgb(0x2E, 0x7D, 0x9B), Color.FromRgb(0x8A, 0x55, 0xA8), Color.FromRgb(0xB0, 0x5A, 0x3C), Color.FromRgb(0x3E, 0x86, 0x5A), Color.FromRgb(0xA8, 0x44, 0x66), Color.FromRgb(0x4F, 0x66, 0xB5)]; double q = r.Width * .26; d.DrawRoundedRectangle(Skin.Fill(s.Contrast ? s.Panel : all[h % 6]), s.Contrast ? Skin.Line(s.Ink, 1.5) : null, r, q, q);
        var t = m.Text(f.Name.Length > 0 ? char.ToUpper(f.Name[0]).ToString() : "?", r.Width * .52, true, s.Contrast ? s.Ink : Colors.White); d.DrawText(t, new(r.X + (r.Width - t.Width) / 2, r.Y + (r.Height - t.Height) / 2));
    }
}

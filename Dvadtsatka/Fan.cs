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
    internal const double CardW = 78, CardH = 108, Inner = 146, Lift = 15, Pitch = 17.4; private readonly double Half = 3; /* so many to each side of the middle one */ private readonly Ring? ring; /* the balls stand on it */ private readonly Rings? rings; /* many balls: two circles and pages; then pos is a page */ private double wheel; private double gap = 1, gapTo = 1; private const double Row = 30, Edge = 8;
    private readonly FavSettings set; private readonly Canvas view = new(); private readonly Dictionary<Fav, FanCard> cards = []; private readonly List<FanCard> deck = []; private readonly List<Pill> themes = []; private readonly SignButton more, seek; private readonly Skin skin; private readonly Rect area; private readonly Point pivot; private Point light; private Rect lit; /* the light may move in there */ private readonly double tilt, dpi; private readonly bool down, balls; internal Ring? Circle => ring; internal bool Balls => balls; internal double Reach => Half; internal int Turns => rings is null ? Math.Max(1, deck.Count - 2 * (int)Half) : Pages; internal double Dpi => dpi; internal double Clock { get; private set; }
    private HwndSource? source; private double pos, goal, open, said; private bool closing, ticking, keys, dragged; private string theme = "", words = "", say = ""; private TimeSpan last; private FanCard? chosen; private double from; private Point pull; private Point mouse;
    public Skin Skin => skin; public bool Keys => keys; public event Action? Closed; public Action? Settings; internal nint Handle => source?.Handle ?? 0; internal IReadOnlyList<FanCard> Deck => deck; internal IEnumerable<FanCard> All => cards.Values; internal double Pos => pos; internal double Goal => goal; internal Point Origin { get; } internal bool Launched { get; private set; } internal string Words => words; internal string Theme => theme; internal bool Down => down; internal Point Pivot => pivot;

    /// <summary>area and pet are in units of 1/96 inch; lamp is where the light comes from.</summary>
    internal Fan(FavSettings s, Skin k, Rect screen, Rect pet, Point? lamp, double scale)
    {
        set = s; skin = k; area = screen; dpi = scale; balls = s.Spheres; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, "Любимое"); TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); InputMethod.SetIsInputMethodEnabled(this, true);
        // above the pet; below it when there is no room; near an edge of the screen the fan leans away from the edge
        const double tall = Inner + CardH + Lift, wide = 236; double x = pet.X + pet.Width / 2, y = pet.Y + pet.Height * .5; double above = y - screen.Top, under = screen.Bottom - y; down = above < tall + Row + 2 * Edge && under > above; double left = x - screen.Left, right = screen.Right - x; tilt = Math.Clamp(left < wide ? (wide - left) * .26 : right < wide ? -(wide - right) * .26 : 0, -36, 36);
        double far = tall + Row + 2 * Edge; y = down ? Math.Clamp(y, screen.Top + 40, Math.Max(screen.Top + 40, screen.Bottom - far)) : Math.Clamp(y, Math.Min(screen.Bottom - 40, screen.Top + far), screen.Bottom - 40); // the outermost cards of a leaning fan still have to be on the screen
        double lo = 0, hi = 0; if (!balls) for (double u = -Half; u <= Half; u += .5) foreach (var c in Corners(u, new(0, 0))) { lo = Math.Min(lo, c.X); hi = Math.Max(hi, c.X); } x = Math.Clamp(x, screen.Left - lo + Edge, Math.Max(screen.Left - lo + Edge, screen.Right - hi - Edge)); pivot = new(x, y); light = lamp ?? new(pet.X + pet.Width / 2, y);
        double l = Math.Floor((x - 330) * dpi) / dpi, t = Math.Floor((down ? y - 150 : y - far - 14) * dpi) / dpi; Origin = new(l, t); Width = 660; Height = far + 164; lit = pet; lit.Inflate(30, 34); lit.Intersect(area); if (lit.IsEmpty) lit = new(light, new Size(1, 1));
        if (balls)
        {   // a circle around the pet, or the part of it that is on the screen
            rings = set.All.Count >= Rings.Many ? Rings.Fit(area, pet) : null; ring = rings?.Inner ?? Ring.Fit(area, pet, set.All.Count); Half = ring.Half; tilt = 0; down = false; pivot = ring.C; light = lamp ?? pivot; var b = Around; double line = Math.Min(area.Width - 2 * Edge, 640), at = Math.Clamp(pivot.X - line / 2, area.Left + Edge, Math.Max(area.Left + Edge, area.Right - line - Edge)); b.Union(new Rect(at, rings?.Below ?? ring.Below ? b.Bottom : b.Top - Ring.Strip, line, Ring.Strip)); b.Union(new Rect(light.X - 8, light.Y - 8, 16, 16)); b.Union(lit); b.Inflate(6, 6);
            Origin = new(Math.Floor(b.X * dpi) / dpi, Math.Floor(b.Y * dpi) / dpi); Width = Math.Ceiling(b.Right - Origin.X); Height = Math.Ceiling(b.Bottom - Origin.Y);
        }
        AddVisualChild(view); AddLogicalChild(view); view.Width = Width; view.Height = Height;
        more = new(this, "Добавить или убрать", Signs.Plus, size: 17) { Solid = true, Do = () => { Close(true); Settings?.Invoke(); } }; seek = new(this, "Показать все", Signs.Cross, size: 14) { Solid = true, Do = () => Look("") }; view.Children.Add(more); view.Children.Add(seek); seek.Visibility = Visibility.Collapsed;
        var there = FavSettings.Themes.Where(n => set.All.Any(f => f.Theme == n)).ToArray(); if (there.Length > 0) foreach (var n in new[] { "" }.Concat(there)) { var p = new Pill(this, n.Length == 0 ? "Все" : n, on: () => theme == n, size: 12.5) { Do = () => { theme = n; Deal(true); } }; themes.Add(p); view.Children.Add(p); }
        Deal(true); pos = goal; gap = gapTo;
    }

    // ---- many balls
    private Rect Around => rings?.Bounds ?? ring!.Bounds; private int Page => rings!.Page; internal int Pages => rings is null ? 1 : Math.Max(1, (deck.Count + Page - 1) / Page); internal Rings? Two => rings; /* is there more than one sees? */ private bool More => rings is null ? deck.Count > 2 * Half + 1 : Pages > 1; private double Stand(FanCard c) => rings is null ? c.Index : c.Index / Page;
    /// <summary>The card in the middle of what is seen.</summary>
    private int Front => rings is null ? (int)Math.Round(goal) : Math.Min(deck.Count - 1, (int)Math.Round(goal) * Page + Math.Min(rings.First, deck.Count - (int)Math.Round(goal) * Page) / 2);
    private (Point Foot, double Turn, double Size, double Seen) Lie(FanCard card, double lift, double spread, Point c)
    {
        if (rings is null) return Lie(card.At - pos, lift, spread, c); // the page that goes sinks back into the light and turns a little, the next one comes out of it
        double d = card.At - pos, off = Math.Min(1, Math.Abs(d)), a = d * .35, near = spread * (1 - .42 * off); var v = card.Spot - ring!.C; var way = v; if (way.Length > 1) way.Normalize(); v += way * lift * .5; v = new(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a)); var from = c + (light - pivot); return (from + (c + v - from) * near, 0, (1 - .3 * off) * (.2 + .8 * spread), Math.Clamp(1 - off * 1.7, 0, 1));
    }

    // ---- where a card lies: u counts cards from the middle of the fan
    private double Squeeze(double u) { double a = Math.Abs(u), k = a <= Half ? a : Half + (1 - Math.Exp(-(a - Half) * .8)) * .62; return Math.Sign(u) * k; }
    private (Point Foot, double Turn, double Size, double Seen) Lie(double u, double lift, double spread, Point c)
    {
        if (balls)
        {   // they come out of the light of the pet and grow on the way
            double far = Math.Max(0, Math.Abs(u) - Half); var to = ring!.At(Squeeze(u), gap, lift * .5) + (c - pivot); var from = c + (light - pivot); return (from + (to - from) * spread, 0, (1 - .22 * Math.Min(1, far)) * (.2 + .8 * spread), Math.Clamp(1.15 - far * .85, 0, 1));
        }
        double q = Squeeze(u) * Pitch * spread, a = (tilt * (down ? -1 : 1) + q) * Math.PI / 180, r = Inner * (.55 + .45 * spread) + lift, over = Math.Max(0, Math.Abs(u) - Half), up = down ? 1 : -1; double seen = Math.Clamp(1.15 - over * .75, 0, 1); return (new(c.X + Math.Sin(a) * r, c.Y + up * Math.Cos(a) * r), (q * .84 + tilt * .4 * (down ? -1 : 1)) * (down ? -1 : 1), (1 - .16 * Math.Min(1, over)) * (.6 + .4 * spread), seen);
    }
    private IEnumerable<Point> Corners(double u, Point c, FanCard? card = null)
    {
        var (f, turn, size, _) = card is null ? Lie(u, Lift, 1, c) : Lie(card, Lift, 1, c); if (balls) { foreach (var (x, y) in new[] { (-CardW / 2, -Ball.Middle), (CardW / 2, -Ball.Middle), (-CardW / 2, CardH - Ball.Middle), (CardW / 2, CardH - Ball.Middle) }) yield return new(f.X + x * size, f.Y + y * size); yield break; } double t = turn * Math.PI / 180, cos = Math.Cos(t), sin = Math.Sin(t); foreach (var (x, y) in new[] { (-CardW / 2, 0.0), (CardW / 2, 0), (-CardW / 2, -CardH), (CardW / 2, -CardH) }) { double v = down ? y + CardH : y; yield return new(f.X + (x * cos - v * sin) * size, f.Y + (x * sin + v * cos) * size); }
    }
    /// <summary>The four corners of a card at rest, on the screen; for the self-test.</summary>
    internal Point[] Place(FanCard c) => [.. Corners(c.At - pos, pivot, c)]; internal double Seen(FanCard c) => Lie(c, 0, 1, pivot).Seen;

    /// <summary>Puts the cards that fit into the hand.</summary>
    private void Deal(bool middle)
    {
        deck.Clear(); var found = set.Deck(theme, words); foreach (var f in rings is null ? found : rings.Order(found.OrderByDescending(x => x.Used))) { if (!cards.TryGetValue(f, out var c)) { cards[f] = c = new FanCard(this, f) { At = 0 }; c.Do = () => Launch(c); view.Children.Add(c); } deck.Add(c); } foreach (var c in cards.Values) { int i = deck.IndexOf(c); if (i >= 0) { c.Index = i; if (c.On <= 0) { c.At = Stand(c); if (rings is not null) c.Spot = rings.Slot(i, deck.Count); } } else c.Index = -1; }
        if (ring is not null) gapTo = ring.Gap(deck.Count); goal = Bound(rings is not null ? middle ? 0 : goal : middle ? (deck.Count - 1) / 2.0 : goal); if (More) goal = Math.Round(goal); Bar(); Lines(); InvalidateVisual(); Stir(true);
    }
    /// <summary>One thing at a time in the line beyond the cards: a message, what is searched, or the themes.</summary>
    private void Bar() { static Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed; bool told = say.Length > 0; more.Visibility = V(!told); seek.Visibility = V(!told && words.Length > 0); foreach (var p in themes) p.Visibility = V(!told && words.Length == 0); }
    internal bool BarShown => more.Visibility == Visibility.Visible;
    /// <summary>All in sight: the fan stands still. Otherwise its end comes to the end of the hand and no further.</summary>
    private double Bound(double v) => rings is not null ? Math.Clamp(v, 0, Pages - 1) : deck.Count <= 2 * Half + 1 ? (deck.Count - 1) / 2.0 : Math.Clamp(v, Half, deck.Count - 1 - Half);
    internal void Turn(double by) { goal = Bound(goal + by); Stir(); }
    internal void Look(string s) { words = s; say = ""; Deal(true); if (!closing) Keyboard.Focus(this); }
    /// <summary>The line of themes beyond the cards.</summary>
    private void Lines()
    {
        double y = (ring is not null ? rings?.Below ?? ring.Below ? Around.Bottom + 14 : Around.Top - Row - 12 : down ? pivot.Y + Inner + CardH + Lift + Edge : pivot.Y - Inner - CardH - Lift - Edge - Row) - Origin.Y, all = 34; var w = themes.Select(p => Math.Ceiling(Text(p.Title, 12.5, false, skin.Ink).Width) + 22).ToArray(); if (words.Length == 0) all += w.Sum() + 6 * w.Length; else all += Math.Clamp(Text(words, 13.5, true, skin.Ink).Width + 46, 90, 240) + 46;
        double x = pivot.X + Math.Sin(tilt * Math.PI / 180) * 210 - all / 2; x = Math.Clamp(x, area.Left + Edge, Math.Max(area.Left + Edge, area.Right - all - Edge)) - Origin.X; row = new(x, y, all, Row); void Set(FrameworkElement e, double at, double wide) { e.Width = wide; e.Height = Row - 2; Canvas.SetLeft(e, Math.Round(at)); Canvas.SetTop(e, Math.Round(y)); } double q = x; if (words.Length == 0) for (int i = 0; i < w.Length; i++) { Set(themes[i], q, w[i]); q += w[i] + 6; } else { q = x + all - 74; Set(seek, q, 30); q += 40; } Set(more, q, 34);
    }
    /// <summary>Where the last message stood, for the self-test.</summary>
    internal Rect Told { get; private set; } internal Rect Themes_ => row; private Rect row; /* the corners of that line on the screen, for the self-test */ internal Point[] Bars => [new(row.X + Origin.X, row.Y + Origin.Y), new(row.Right + Origin.X, row.Bottom + Origin.Y)]; internal void Shape_() => Shape();

    // ---- the hand of the pet
    /// <summary>Where the light comes from now; the pet lifts its hand and moves it a little.</summary>
    internal Func<Point?>? Lamp; /// <summary>The hand goes up first, then the light and what stands in it.</summary>
    internal double Wait; private double age; internal Point Light => light;
    /// <summary>The middle of the fan on the screen: the pet holds its hand to that side.</summary>
    internal Point Aim => ring is { } g ? g.Full ? new(pivot.X, pivot.Y - g.R) : g.At(0, gap) : Lie(0, 0, 1, pivot).Foot;
    private bool Follow(double dt) { age += dt; if (Lamp?.Invoke() is not { } p || !double.IsFinite(p.X + p.Y)) return false; p = new(Math.Clamp(p.X, lit.Left, lit.Right), Math.Clamp(p.Y, lit.Top, lit.Bottom)); light = Wait > 0 || !skin.Motion ? p : light + (p - light) * (1 - Math.Exp(-dt * 24)); return !skin.Contrast && (age < .8 || (p - light).Length > 3); }

    // ---- motion
    public void Stir(bool redraw = false) { if (redraw) { foreach (var c in deck) c.InvalidateVisual(); foreach (var p in themes) p.InvalidateVisual(); } if (ticking || source is null) return; ticking = true; last = default; CompositionTarget.Rendering += Frame; }
    private void Frame(object? o, EventArgs e) { var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == default ? 1 / 60.0 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!Step(dt)) { ticking = false; CompositionTarget.Rendering -= Frame; } }
    /// <summary>How bright the light still is from the opening: 1 at first, 0 when it has calmed down.</summary>
    private double glow = 1;
    private double rest; private int turn; internal bool Step(double dt)
    {
        bool m = false, move = skin.Motion; bool Go(ref double x, double to, double speed) { if (x == to) return false; x = move ? x + (to - x) * (1 - Math.Exp(-dt * speed)) : to; if (Math.Abs(to - x) < .002) x = to; return true; }
        Clock += dt; m |= Follow(dt); if (Wait > 0 && !closing) { Wait = move ? Wait - dt : 0; if (Wait > 0) return true; }
        if (open >= 1 && !closing) glow *= Math.Exp(-dt * 2.4); if (closing) { open = move ? open - dt / .17 : 0; if (open <= 0) { open = 0; End(); return false; } m = true; } else if (open < 1) { open = move ? Math.Min(1, open + dt / .34) : 1; m = true; } m |= Go(ref pos, goal, 13) | Go(ref gap, gapTo, 13);
        foreach (var c in cards.Values) { m |= c.Tick(dt); if (c.Index >= 0) { m |= Go(ref c.At, Stand(c), 14); if (rings is not null) { var to = rings.Slot(c.Index, deck.Count) - c.Spot; if (to.Length > .3) { c.Spot += move ? to * (1 - Math.Exp(-dt * 13)) : to; m = true; } } } m |= Go(ref c.On, c.Index >= 0 ? 1 : 0, 17); } foreach (var p in themes) m |= p.Tick(dt); m |= more.Tick(dt) | seek.Tick(dt); if (said > 0) { said -= dt; m = true; if (said <= 0) { say = ""; Bar(); } }
        if ((balls || !skin.Contrast) && move && !closing)
        {   // while nothing else happens the light runs and the balls float at a lower rate: a window that lets the desktop shine through is dear to paint
            rest += dt; if (!m && rest < (deck.Any(c => c.Rise > .02) ? 1 / 60.0 : 1 / 30.0) - .003) return true; rest = 0; turn++; if (balls) foreach (var c in deck) if (c.Visibility == Visibility.Visible && (rings is null || c.Rise > .02 || (c.Index + turn) % 3 == 0)) c.InvalidateVisual(); /* many balls turn by turns, they float all the time */ if (balls || m) Shape(); if (m || !skin.Contrast) InvalidateVisual(); return true;
        }
        Shape(); InvalidateVisual(); return m;
    }
    /// <summary>Lays all cards as the numbers say.</summary>
    private void Shape()
    {
        var c0 = new Point(pivot.X - Origin.X, pivot.Y - Origin.Y); double k = closing ? open : 1 - Math.Pow(1 - open, 3); view.Opacity = Math.Clamp(open * 1.8, 0, 1); foreach (var c in cards.Values)
        {
            double u = c.At - pos, late = closing ? k : Math.Clamp(k * 1.25 - Math.Min(3, rings is null ? Math.Abs(u) : c.Index % Page * .18) * .06, 0, 1); var (f, turn, size, seen) = Lie(c, Lift * c.Rise, late, c0); double see = seen * c.On * (closing && chosen is not null && c != chosen ? open * .6 : 1); if (see < .01) { c.Visibility = Visibility.Collapsed; continue; } c.Visibility = Visibility.Visible; c.Opacity = see; c.IsHitTestVisible = seen > .55 && c.Index >= 0 && !closing; if (closing && c == chosen) size *= 1 + .25 * (1 - open); size *= 1 + .05 * c.Rise;
            if (balls && skin.Motion && !closing) f.Y += Math.Sin(Clock * 1.5 + c.Seed * 2.1) * 2.2 * k;
            var t = new TransformGroup { Children = { new TranslateTransform(-CardW / 2, balls ? -Ball.Middle : down ? 0 : -CardH), new ScaleTransform(size, size), new RotateTransform(turn), new TranslateTransform(f.X, f.Y) } }; t.Freeze(); c.RenderTransform = t; Panel.SetZIndex(c, c == chosen ? 900 : (int)(100 - Math.Abs(u) * 10) + (int)(c.Rise * 300));
        }
    }

    // ---- painting: the light from the hand of the pet, and how far the deck is turned
    protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => view; protected override Size MeasureOverride(Size s) { view.Measure(new(Width, Height)); return new(Width, Height); } protected override Size ArrangeOverride(Size s) { view.Arrange(new(0, 0, Width, Height)); return s; } protected override HitTestResult? HitTestCore(PointHitTestParameters p) => null;
    protected override void OnRender(DrawingContext d)
    {
        double k = Math.Clamp(open, 0, 1); var c0 = new Point(pivot.X - Origin.X, pivot.Y - Origin.Y); var l = new Point(light.X - Origin.X, light.Y - Origin.Y);
        if (!skin.Contrast) Beam(d, l, c0, k);
        if (More)
        {   // a thin arc below the cards: the bright part is what is in the hand
            if (ring is { } g) { double w = 132, part = rings is null ? (2 * Half + 1) / deck.Count : 1.0 / Pages, x0 = row.X + (row.Width - w) / 2, y0 = rings?.Below ?? g.Below ? row.Y - 8 : row.Y + Row + 5, x1 = x0 + w * (1 - part) * (rings is null ? (pos - Half) / (deck.Count - 1 - 2 * Half) : pos / (Pages - 1)); var ink = skin.Contrast ? skin.Ink : skin.Accent; d.DrawLine(Skin.Line(ink, 3, (skin.Contrast ? .4 : .22) * k), new(x0, y0), new(x0 + w, y0)); d.DrawLine(Skin.Line(ink, 3, .95 * k), new(x1, y0), new(x1 + w * part, y0)); }
            else {
            double r = Inner - 13, whole = 34, share = (2 * Half + 1) / deck.Count, at = (pos - Half) / (deck.Count - 1 - 2 * Half), b = -whole + 2 * whole * (1 - share) * at; Arc(d, c0, r, -whole, whole, skin.Contrast ? skin.Ink : skin.Accent, skin.Contrast ? .4 : .22, k); Arc(d, c0, r, b, b + 2 * whole * share, skin.Contrast ? skin.Ink : skin.Accent, .95, k); }
        }
        string t = say.Length > 0 ? say : deck.Count == 0 ? words.Length > 0 ? "Ничего не нашлось" : theme.Length > 0 ? "Здесь пока пусто" : "Перетащите на питомца ссылку или значок. Или нажмите на плюс" : ""; if (t.Length > 0) { var q = Text(t, 13, false, skin.Ink, 420); double a = (tilt * (down ? -1 : 1)) * Math.PI / 180, w = q.Width + 26, x = Math.Clamp((say.Length > 0 ? row.X + row.Width / 2 : c0.X + Math.Sin(a) * 190) - w / 2, area.Left + Edge - Origin.X, Math.Max(area.Left + Edge - Origin.X, area.Right - w - Edge - Origin.X)), y = say.Length > 0 ? row.Y - 1 : ring is { } g1 ? rings?.Below ?? g1.Below ? row.Y - 40 : row.Y + Row + 8 : c0.Y + (down ? 1 : -1) * 190 - 16; y = Math.Clamp(y, area.Top - Origin.Y + 2, area.Bottom - Origin.Y - 34); Told = new(x, y, w, 32); d.PushOpacity(k); Glass(d, Told, 11, 0); d.DrawText(q, new(x + 13, y + (32 - q.Height) / 2)); d.Pop(); }
        if (words.Length > 0 && say.Length == 0) { double w = row.Width - 80; d.PushOpacity(k); Glass(d, new(row.X, row.Y, w, Row - 2), 9, .3); d.PushTransform(new MatrixTransform(15 / 24.0, 0, 0, 15 / 24.0, row.X + 9, row.Y + 6.5)); d.DrawGeometry(null, Skin.Line(skin.Soft, 2.6), Signs.Search); d.Pop(); var q = Text(words, 13.5, true, skin.Ink, w - 36); d.DrawText(q, new(row.X + 30, row.Y + (Row - 2 - q.Height) / 2)); d.Pop(); }
    }
    /// <summary>The light of the projector, as at the notes: a soft cone from the pet to the whole fan with thin sheets that run in it. Bright while the fan opens, then faint, so that the pictures stand out.</summary>
    private void Beam(DrawingContext d, Point f, Point c0, double k)
    {
        double lo = 9, hi = -9; foreach (var c in deck) { double u = c.At - pos; if (Math.Abs(u) > Half + .3) continue; lo = Math.Min(lo, u); hi = Math.Max(hi, u); } if (hi < lo && rings is null || k <= 0 || deck.Count == 0) return; var ring = this.ring; double gap = this.gap; if (rings is not null) { int there = Math.Min(Page, deck.Count - (int)Math.Round(pos) * Page); ring = there > rings.First && rings.Outer is { } o ? o : rings.Inner; int m = Math.Min(there, ring.Most); gap = ring.Gap(m); hi = (m - 1) / 2.0; lo = -hi; } bool closed = ring is { Full: true } && (rings is not null || deck.Count <= 2 * Half + 1); lo -= balls ? .5 : .45; hi += balls ? .5 : .45; Point End(double u) { var v = (ring is { } g ? g.At(u, gap) + (c0 - pivot) : Lie(u, 0, 1, c0).Foot) - f; if (balls && v.Length > 40) v *= 1 - 24 / v.Length; return f + v * k; } double wide = 24, tall = 24, power = k * (.40 + .60 * glow); int n = balls ? 32 : 14; bool around = ring is not null && (End(lo) - f).Length > 0 && ring.Full; for (int i = 0; i <= n; i++) { var v = End(lo + (hi - lo) * i / n) - f; wide = Math.Max(wide, Math.Abs(v.X)); tall = Math.Max(tall, Math.Abs(v.Y)); }
        Color A(double a) => Color.FromArgb((byte)Math.Round(255 * Math.Clamp(a, 0, 1)), skin.Accent.R, skin.Accent.G, skin.Accent.B); Brush Round_(double a) { var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = f, GradientOrigin = f, RadiusX = wide, RadiusY = tall }; if (ring is not null) { b.Center = f + (c0 - f) * k; b.RadiusX = b.RadiusY = Math.Max(30, (ring.R - 24) * k); } /* round the pet, so it fades evenly wherever the hand is */ if (around) { b.GradientStops.Add(new(A(a * .12), 0)); b.GradientStops.Add(new(A(a * .5), .42)); b.GradientStops.Add(new(A(a * .4), .7)); } /* the pet inside the circle stays clear */ else { b.GradientStops.Add(new(A(a), 0)); b.GradientStops.Add(new(A(a * .60), .4)); b.GradientStops.Add(new(A(a * .26), .78)); } b.GradientStops.Add(new(A(0), 1)); /* it is gone where the fan begins: no edge between the names */ b.Freeze(); return b; }
        void Cone(Brush b, double from, double to) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(f, true, true); for (int i = 0; i <= n; i++) x.LineTo(End(from + (to - from) * i / n), false, false); } g.Freeze(); d.DrawGeometry(b, null, g); }
        double mid = (lo + hi) / 2, half = (hi - lo) / 2; var soft = Round_((closed ? .5 : .105) * power); if (closed) Cone(soft, lo, hi); else for (int i = 0; i < 7; i++) Cone(soft, mid - half * (1 - i * .125), mid + half * (1 - i * .125)); // cones in one another: the light has no hard edge
        foreach (var c in deck) if (c.Rise > .01 && rings is not null && Math.Abs(c.At - pos) < .5) { var to = c0 + (c.Spot - pivot) - f; var side = new Vector(-to.Y, to.X); if (to.Length < 40) continue; side.Normalize(); double far = to.Length; to *= 1 - 24 / far; for (int i = 0; i < 3; i++) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(f, true, true); x.LineTo(f + to * k + side * (30 - i * 8), false, false); x.LineTo(f + to * k - side * (30 - i * 8), false, false); } g.Freeze(); var ray = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = f, GradientOrigin = f, RadiusX = far, RadiusY = far }; ray.GradientStops.Add(new(A(.12 * k * c.Rise), 0)); ray.GradientStops.Add(new(A(.07 * k * c.Rise), .6)); ray.GradientStops.Add(new(A(0), 1)); ray.Freeze(); d.DrawGeometry(ray, null, g); } }
            else if (c.Rise > .01 && rings is null && Math.Abs(c.At - pos) <= Half + .3) { var b = Round_(.085 * k * c.Rise); for (int i = 0; i < 3; i++) Cone(b, c.At - pos - .42 + i * .11, c.At - pos + .42 - i * .11); } // a little more light for what is under the mouse
        if (glow > .02) { d.DrawEllipse(Skin.Fill(skin.Accent, .30 * k * glow), null, f, 5, 5); d.DrawEllipse(Skin.Fill(Colors.White, .55 * k * glow), null, f, 2.4, 2.4); } { double beat = skin.Motion ? .85 + .15 * Math.Sin(Clock * 3.1) : 1; var spot = new RadialGradientBrush(A(.62 * k * beat), A(0)); spot.GradientStops.Insert(1, new(A(.20 * k * beat), .4)); spot.Freeze(); d.DrawEllipse(spot, null, f, 17, 17); d.DrawEllipse(Skin.Fill(Colors.White, .5 * k * beat), null, f, 2.2, 2.2); } /* a small light in the palm */ if (!skin.Motion) return; var thin = Round_(.17 * power); int rays = around ? 12 : 6; for (int i = 0; i < rays; i++) { double u = lo + (hi - lo) * ((i + .5) / rays + .03 * Math.Sin(Clock * 1.1 + i * 1.7)); d.DrawLine(new Pen(thin, 1), f, End(u)); }
        for (int i = 0; i < 4; i++)
        {   // sheets of light run from the pet to the fan
            double at = (Clock * .42 + i / 4.0) % 1, a = .42 * power * Math.Sin(at * Math.PI) * (1 - .45 * at); Point P(double u) => f + (End(u) - f) * at; Point p = P(lo), q = P(hi); if (closed ? at < .05 : (q - p).Length < 4 || a < .01) continue; if (closed) { var o = new StreamGeometry(); using (var x = o.Open()) { x.BeginFigure(p, false, true); for (int j = 1; j < n; j++) x.LineTo(P(lo + (hi - lo) * j / n), true, true); } o.Freeze(); d.DrawGeometry(null, new Pen(Skin.Fill(skin.Accent, a * .6), 1.2), o); continue; } var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = p, EndPoint = q }; b.GradientStops.Add(new(A(0), 0)); b.GradientStops.Add(new(A(a), .5)); b.GradientStops.Add(new(A(0), 1)); b.Freeze(); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(p, false, false); for (int j = 1; j <= n; j++) x.LineTo(P(lo + (hi - lo) * j / n), true, true); } g.Freeze(); d.DrawGeometry(null, new Pen(b, 1.2), g);
        }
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
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { e.Handled = true; if (wheel * e.Delta < 0) wheel = 0; wheel += e.Delta; int by = (int)(wheel / 120); wheel -= by * 120; if (by != 0) Turn(rings is null ? -by : -Math.Sign(by)); } /* a touchpad sends many small steps */
    protected override void OnPreviewMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); if (keys && (p - mouse).Length > 3) { keys = false; Stir(); } if (!keys) mouse = p; }
    /// <summary>A card is held and the mouse goes: the whole deck is pulled along.</summary>
    internal void Grab(Point p) { pull = p; from = goal; dragged = false; } internal bool Pull(Point p) { double by = p.X - pull.X, one = 58; if (rings is not null) one = 170; else if (ring is { } g) { var w = g.Way(gap); one = w.Length; by = (p - pull) * w / one; } if (!dragged && Math.Abs(by) < 7) return false; if (!More) return dragged; dragged = true; goal = Bound(from - by / one); Stir(); return true; } internal bool Let() { bool was = dragged; if (was) { goal = Bound(Math.Round(goal)); Stir(); } dragged = false; return was; }

    // ---- keyboard: arrows turn the fan, letters search, Enter opens
    protected override void OnTextInput(TextCompositionEventArgs e) { var s = new string([.. e.Text.Where(c => !char.IsControl(c))]); if (s.Length == 0 || words.Length == 0 && s == " ") return; e.Handled = true; if (words.Length < 40) Look(words + s); }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; var here = Keyboard.FocusedElement as FanCard; e.Handled = true; switch (k)
        {
            case Key.Escape: if (words.Length > 0) Look(""); else Close(true); break; case Key.F4 when (Keyboard.Modifiers & ModifierKeys.Alt) != 0: Close(true); break; case Key.Back: if (words.Length > 0) Look(words[..^1]); break;
            case Key.Left or Key.Right or Key.Home or Key.End: { if (deck.Count == 0) break; int at = here is null ? -1 : deck.IndexOf(here), n = k == Key.Home ? 0 : k == Key.End ? deck.Count - 1 : at < 0 ? Front : Math.Clamp(at + (k == Key.Right ? 1 : -1), 0, deck.Count - 1); Choose(n); break; }
            case Key.Up or Key.Down or Key.Tab: { var l = themes.Where(p => p.Visibility == Visibility.Visible).Cast<Part>().Append(more).ToList(); keys = true; int i = l.IndexOf((Keyboard.FocusedElement as Part)!); if (k == Key.Tab && i >= 0 && i < l.Count - 1) Keyboard.Focus(l[i + 1]); else if (i >= 0) { if (deck.Count > 0) Choose(Front); } else Keyboard.Focus(l[0]); Stir(); break; }
            case Key.Enter: keys = true; if (Keyboard.FocusedElement is Part p) p.Press(); else if (deck.Count > 0 && (words.Length > 0 || deck.Count == 1)) Launch(set.All.Count > 0 ? deck.MaxBy(c => c.Fav.Used)! : deck[0]); break; case Key.Space when words.Length == 0 && Keyboard.FocusedElement is Part q: keys = true; q.Press(); break; default: e.Handled = false; break;
        }
    }
    internal void Choose(int n) { keys = true; mouse = Mouse.GetPosition(this); n = Math.Clamp(n, 0, deck.Count - 1); Keyboard.Focus(deck[n]); if (rings is not null) goal = Bound(n / Page); else if (n < goal - Half) goal = Bound(n + Half); if (rings is null && n > goal + Half) goal = Bound(n - Half); Stir(); }

    // ---- window
    internal void Launch(FanCard c) { if (closing) return; if (!set.Open(c.Fav)) { say = $"Не удалось открыть: {c.Fav.Name}"; said = 4; Bar(); InvalidateVisual(); Stir(); return; } chosen = c; Launched = true; Sounds.Touch("star", .3f); Close(false); }
    internal void Show()
    {
        Sounds.Touch("holo", .36f);
        var p = new HwndSourceParameters("Любимое") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 8, PositionX = (int)Math.Round(Origin.X * dpi), PositionY = (int)Math.Round(Origin.Y * dpi), Width = (int)Math.Ceiling(Width * dpi), Height = (int)Math.Ceiling(Height * dpi), UsesPerPixelOpacity = true, TreatAncestorsAsNonClientArea = false };
        source = new HwndSource(p) { SizeToContent = SizeToContent.Manual }; source.CompositionTarget!.BackgroundColor = Colors.Transparent; Shape(); source.RootVisual = this; source.AddHook(Hook); Native.SetWindowPos(source.Handle, -1, p.PositionX, p.PositionY, p.Width, p.Height, 0x0040); LayeredWindow.SetForegroundWindow(source.Handle); Keyboard.Focus(this); Stir();
    }
    private nint Hook(nint w, int m, nint a, nint b, ref bool done) { if (m is 0x0201 or 0x0204 && VisualTreeHelper.HitTest(this, new((short)(b & 0xFFFF) / dpi, (short)(b >> 16 & 0xFFFF) / dpi)) is null) { done = true; Close(true); return 0; } /* a click into the light, past all balls */ if (m == 0x0006 && (a & 0xFFFF) == 0) Close(false); return 0; }
    /// <summary>byHand: the person closed it, so the program that was in front before gets the keyboard back.</summary>
    internal bool ByHand { get; private set; } internal void Close(bool byHand = true) { if (closing) return; closing = true; ByHand = byHand; if (source is null) { End(); return; } if (!Launched) Sounds.Touch("whoosh", .12f, 1.3f); Stir(); }
    private void End() { ticking = false; CompositionTarget.Rendering -= Frame; var s = source; source = null; Closed?.Invoke(); s?.Dispose(); }
    /// <summary>For pictures: as it is when everything has come to rest.</summary>
    internal void Ready(double k = 1) { open = k; gap = gapTo; glow = k < 1 ? 1 : 0; pos = goal; foreach (var c in cards.Values) { c.On = c.Index >= 0 ? 1 : 0; if (c.Index >= 0) { c.At = Stand(c); if (rings is not null) c.Spot = rings.Slot(c.Index, deck.Count); } } Shape(); InvalidateVisual(); }
    internal void Again() { open = 0; glow = 1; Clock = 3; }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this); private sealed class Peer(Fan m) : FrameworkElementAutomationPeer(m) { protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Menu; protected override bool IsControlElementCore() => true; }
}

/// <summary>One card of the fan: the picture of the site or program and its name.</summary>
internal sealed class FanCard : Part
{
    private readonly Fan fan; public Fav Fav { get; } public int Index; public double At, On; internal Point Spot; /* where it stands on the two circles */ public double Rise => Hover; /* the middle of its picture */ internal double Eye => fan.Balls ? Ball.Middle : fan.Down ? 36 : 65; internal int Seed { get; } protected override double Round => 13; private bool shown;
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
    private FormattedText Named(double w) { var t = M.Text(Title, 12, Hover > .5, S.Ink); t.MaxTextWidth = w - 10; t.MaxLineCount = Hover > .5 ? 3 : 2; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center; return t; }
    /// <summary>Where the name under a ball stands, for the self-test.</summary>
    internal Rect Label { get { var t = Named(Fan.CardW); return new(0, Ball.Name, Fan.CardW, t.Height + 2); } }
    private void Globe(DrawingContext d)
    {
        double w = ActualWidth; Ball.Paint(d, S, M, Fav, w, Hover, S.Motion ? fan.Clock : 0, Seed, fan.Dpi, () => { InvalidateVisual(); M.Stir(); }); if (Fav.Site) { var c = new Point(w / 2 + 22, Ball.Middle + 23); d.DrawEllipse(Skin.Fill(S.Panel), Skin.Line(S.Contrast ? S.Ink : S.Accent, 1, .8), c, 8, 8); Sign(d, Signs.Link, c.X - 5.5, c.Y - 5.5, 11, S.Ink, 1.2); }
        var t = Named(w); double tw = Math.Min(w, t.Width + 12); d.DrawRoundedRectangle(Skin.Fill(S.Contrast ? S.Panel : Skin.Mix(S.Panel, S.Accent, .16 * Hover), .84), S.Contrast ? Skin.Line(S.Ink, 1 + Hover) : Skin.Line(S.Accent, 1, .16 + .5 * Hover), new((w - tw) / 2 + .5, Ball.Name + .5, tw - 1, t.Height + 1), 7, 7); d.DrawText(t, new(5, Ball.Name + 1));
    }
    /// <summary>The picture of a favourite, or its first letter on a plate of its own colour.</summary>
    internal static void Picture(DrawingContext d, Fav f, Rect r, Skin s, IDesk m, Action came)
    {
        if (Apps.Icon(f, came) is { } b) { d.DrawImage(b, r); return; } uint h = 2166136261; foreach (char c in f.Name) h = (h ^ c) * 16777619; Color[] all = [Color.FromRgb(0x2E, 0x7D, 0x9B), Color.FromRgb(0x8A, 0x55, 0xA8), Color.FromRgb(0xB0, 0x5A, 0x3C), Color.FromRgb(0x3E, 0x86, 0x5A), Color.FromRgb(0xA8, 0x44, 0x66), Color.FromRgb(0x4F, 0x66, 0xB5)]; double q = r.Width * .26; d.DrawRoundedRectangle(Skin.Fill(s.Contrast ? s.Panel : all[h % 6]), s.Contrast ? Skin.Line(s.Ink, 1.5) : null, r, q, q);
        var t = m.Text(f.Name.Length > 0 ? char.ToUpper(f.Name[0]).ToString() : "?", r.Width * .52, true, s.Contrast ? s.Ink : Colors.White); d.DrawText(t, new(r.X + (r.Width - t.Width) / 2, r.Y + (r.Height - t.Height) / 2));
    }
}

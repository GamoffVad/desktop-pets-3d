using System.Windows;
namespace Dvadtsatka;

/// <summary>
/// Where the balls of the favourites stand: on a circle around the pet. In the middle of the screen it is the whole circle, at an edge the half that is on the screen, in a corner a quarter.
/// The circle is as small as it can be without the balls and their names touching one another or the pet. Angles are in degrees, 0 is up, clockwise; u counts balls from the middle one.
/// </summary>
internal sealed class Ring
{
    private const double Side = 39, Up = 38, Low = 70, Ball_ = 34; /* the ball and a name of two lines, from the middle of the ball */ internal const double Strip = 52; /* the line of themes */
    public Point C { get; private init; } public double R { get; private init; } public bool Full { get; private init; } public double Half { get; private init; } /* so many balls to each side of the middle one */ public bool Below { get; private init; } /* the themes stand below the balls */
    // ---- the parts of Rings
    internal static Point Middle(Rect area, Rect pet) => new(Math.Clamp(pet.X + pet.Width / 2, area.Left + 10, area.Right - 10), Math.Clamp(pet.Y + pet.Height / 2, area.Top + 10, area.Bottom - 10));
    /// <summary>The least circle on which no ball touches the pet.</summary>
    internal static double Near(Point c, Rect pet) { var body = pet; body.Inflate(-pet.Width * .08, -pet.Height * .08); double near = 120; while (near < 700 && Enumerable.Range(0, 180).Any(i => Touches(On(c, near, i * 2), body))) near += 6; return near; }
    /// <summary>The arcs of a circle on which a ball is wholly on the screen: the first degree and the length.</summary>
    internal static List<(int From, int Long)> Runs(Rect area, Point c, double r, bool below)
    {
        var room = below ? new Rect(area.X, area.Y, area.Width, Math.Max(1, area.Height - Strip)) : new Rect(area.X, area.Y + Strip, area.Width, Math.Max(1, area.Height - Strip)); var ok = new bool[360]; for (int i = 0; i < 360; i++) { var p = On(c, r, i); ok[i] = p.X - 48 >= room.Left && p.X + 48 <= room.Right && p.Y - 47 >= room.Top && p.Y + 96 <= room.Bottom; }
        if (ok.All(x => x)) return [(180, 360)]; var o = new List<(int, int)>(); for (int i = 0; i < 360; i++) if (ok[i] && !ok[(i + 359) % 360]) { int l = 0; while (ok[(i + l) % 360]) l++; o.Add((i, l - 1)); } return o;
    }
    internal static double[] Dense(Point c, double r) => [.. Enumerable.Range(0, 360).Select(i => 1 / Need(c, r, i + .5))];
    /// <summary>One arc with as many balls as it takes, but not more than most.</summary>
    internal static Ring Of(Point c, double r, int from, int @long, bool below, double[] dense, int most)
    {
        double at = from + @long / 2.0, sin = Math.Sin(at * Math.PI / 180), cos = Math.Cos(at * Math.PI / 180); bool full = @long == 360; var s = new double[@long + 1]; for (int i = 1; i <= @long; i++) s[i] = s[i - 1] + dense[(from + i - 1) % 360]; int m = Math.Min(most, full ? (int)(s[^1] / 1.03) : (int)(s[^1] / 1.03) + 1);
        return new Ring { C = c, R = r, Full = full, Half = (m - 1) / 2.0, Most = m, Below = below, start = from, dir = !full && (cos < -.05 || sin < -.95) ? -1 : 1, steps = s, middle = s[^1] / 2, count = m };
    }
    internal int Most { get; private init; } internal Point[] Points(int m) => [.. Enumerable.Range(0, m).Select(i => At(i - (m - 1) / 2.0, Gap(m)))];

    private double[] steps = []; private double start, middle, dir = 1; private int count; private double All => steps[^1];

    public static Ring Fit(Rect area, Rect pet, int n)
    {
        var c = Middle(area, pet); n = Math.Max(1, n); double near = Near(c, pet); Ring? last = null;
        foreach (int half in new[] { 3, 2, 1 })
        {
            if (half < 3 && n <= 2 * half - 1) break; int m = Math.Min(n, 2 * half + 1); bool more = n > m; double most = Math.Max(half < 3 ? 420 : more ? 300 : 410 /* all of them in sight are worth a wider arc */, near + 60);
            for (double r = near; r <= most; r += 6)
            {
                (int From, int Long, bool Below) best = (0, -1, false); foreach (bool below in new[] { false, true }) foreach (var (from, l) in Runs(area, c, r, below)) if (l > best.Long) best = (from, l, below);
                if (best.Long < 0) continue; bool full = best.Long == 360; double at = best.From + best.Long / 2.0, sin = Math.Sin(at * Math.PI / 180), cos = Math.Cos(at * Math.PI / 180);
                var g = new Ring { C = c, R = r, Full = full, Half = half, Below = best.Below, start = best.From, dir = !full && (cos < -.05 || sin < -.95) ? -1 : 1 /* always from the left to the right, or from the top to the bottom */, steps = new double[best.Long + 1] };
                for (int i = 1; i <= best.Long; i++) g.steps[i] = g.steps[i - 1] + 1 / Need(c, r, best.From + i - .5); g.middle = g.All / 2; g.count = n; last ??= g; double need = full ? more ? m + .9 : m : more ? m - 1 + .3 : m - 1; if (g.All < need * 1.01) continue;
                double gap = g.Gap(n); bool clear = true; for (int i = 0; i < m && clear; i++) for (int j = i + 1; j < m && clear; j++) clear = !Hit(g.At(i - (m - 1) / 2.0, gap), g.At(j - (m - 1) / 2.0, gap)); if (clear) return g;
            }
        }
        return last ?? new Ring { C = c, R = near, Half = 1, steps = [0, 1], middle = .5, count = n };
    }
    /// <summary>How far apart n balls stand, as a share of the least distance.</summary>
    public double Gap(int n) { int m = (int)Math.Min(Math.Max(1, n), 2 * Half + 1); bool more = n > m; return Full ? All / (more ? m + .9 : m) : m == 1 ? 1 : Math.Min(1.45, All / (m - 1 + (more ? .3 : 0))); }
    /// <summary>The middle of the ball u. With out it stands a little further from the pet.</summary>
    public Point At(double u, double gap, double @out = 0) => On(C, R + @out, Angle(middle + dir * u * gap));
    /// <summary>Which way the balls go in the middle of the arc, for the hand that pulls them.</summary>
    public Vector Way(double gap) { var v = At(.5, gap) - At(-.5, gap); return v.Length < 1 ? new(80, 0) : v; }
    private double Angle(double x)
    {
        if (Full) { double turns = Math.Floor(x / All); x -= turns * All; return start + 360 * turns + Find(x); } if (x <= 0) return start + x * (steps.Length > 1 ? 1 / Math.Max(.001, steps[1]) : 1); if (x >= All) { double l = steps.Length > 1 ? steps[^1] - steps[^2] : 1; return start + steps.Length - 1 + (x - All) / Math.Max(.001, l); } return start + Find(x);
    }
    private double Find(double x) { int i = Array.BinarySearch(steps, x); if (i >= 0) return i; i = Math.Clamp(~i, 1, steps.Length - 1); return i - 1 + (x - steps[i - 1]) / Math.Max(1e-9, steps[i] - steps[i - 1]); }
    private static Point On(Point c, double r, double a) => new(c.X + Math.Sin(a * Math.PI / 180) * r, c.Y - Math.Cos(a * Math.PI / 180) * r);
    /// <summary>How many degrees lie between two balls around this place that do not touch.</summary>
    private static double Need(Point c, double r, double a) { double d = 3; while (d < 170 && Hit(On(c, r, a - d / 2), On(c, r, a + d / 2))) d += 1; return d; }
    /// <summary>Do two balls with their names touch? A name stands below its ball.</summary>
    internal static bool Hit(Point p, Point q)
    {
        if (p.Y > q.Y) (p, q) = (q, p); double x = Math.Abs(p.X - q.X), y = q.Y - p.Y; if (x * x + y * y < 70 * 70 || x < 2 * Side + 2 && y < Low - Ball_) return true; double u = Math.Max(0, x - Side), v = y < 36 ? 36 - y : Math.Max(0, y - Low); return u * u + v * v < Ball_ * Ball_;
    }
    internal static bool Touches(Point p, Rect r) => new Rect(p.X - Ball_, p.Y - Ball_, 2 * Ball_, 2 * Ball_).IntersectsWith(r) || new Rect(p.X - Side, p.Y, 2 * Side, Low).IntersectsWith(r);
    /// <summary>The place of all balls, with the folded ones at the ends.</summary>
    public Rect Bounds { get { var r = Rect.Empty; double g = Gap(count), e = (Math.Min(count, 2 * Half + 1) - 1) / 2 + (count > 2 * Half + 1 ? .62 : 0); if (Full) for (int i = 0; i < 360; i += 5) r.Union(On(C, R, i)); else for (int i = 0; i <= 60; i++) r.Union(At(-e + 2 * e * i / 60, g)); return new(r.X - 50, r.Y - 48, r.Width + 100, r.Height + 48 + 96); } }
}

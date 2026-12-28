using System.Windows;
namespace Dvadtsatka;

/// <summary>
/// Two circles around the pet, for many favourites: the inner one holds what is used most, the outer one the rest of the page. What does not fit there comes with the next page.
/// Near an edge both circles are cut by the screen, as the single one is.
/// </summary>
internal sealed class Rings
{
    /// <summary>With so many the second circle comes.</summary>
    internal const int Many = 15;
    public Ring Inner { get; private init; } = null!; /* the outer circle for the light, if it is in one piece */ public Ring? Outer { get; private init; } public Point[] Slots { get; private init; } = []; public int First { get; private init; } public bool Below { get; private init; }
    public int Page => Slots.Length; public Rect Bounds { get { var r = Rect.Empty; foreach (var p in Slots) r.Union(p); return new(r.X - 50, r.Y - 48, r.Width + 100, r.Height + 48 + 96); } }

    public static Rings? Fit(Rect area, Rect pet)
    {
        var c = Ring.Middle(area, pet); double near = Ring.Near(c, pet), top = 0; Rings? best = null; var dense = new Dictionary<int, double[]>(); double[] Dense(double r) => dense.TryGetValue((int)r, out var d) ? d : dense[(int)r] = Ring.Dense(c, (int)r);
        foreach (bool below in new[] { false, true }) for (double r = near; r <= near + 96; r += 12)
        {
            var a = Ring.Runs(area, c, r, below).OrderByDescending(x => x.Long).Select(x => Ring.Of(c, (int)r, x.From, x.Long, below, Dense(r), 9)).FirstOrDefault(); if (a is null || a.Most < 4) continue; var one = a.Points(a.Most);
            for (double q = r + 72; q <= Math.Min(r + 132, 460); q += 6)
            {
                var rest = Ring.Runs(area, c, q, below).Where(x => x.Long > 12).Select(x => Ring.Of(c, (int)q, x.From, x.Long, below, Dense(q), 12)).OrderBy(g => g.At(0, 1).X).ToArray(); var two = rest.SelectMany(g => g.Points(g.Most)).ToArray(); if (two.Length < 4 || two.Any(p => one.Any(o => Ring.Hit(o, p)))) continue;
                for (int i = 0; i < two.Length; i++) for (int j = i + 1; j < two.Length; j++) if (Ring.Hit(two[i], two[j])) goto next;
                double worth = Math.Min(20, one.Length + two.Length) - q / 45 - (a.Full ? 0 : .01); if (one.Length + two.Length >= 10 && (best is null || worth > top)) { top = worth; best = new() { Inner = a, Outer = rest.Length == 1 ? rest[0] : null, First = one.Length, Below = below, Slots = [.. one, .. two] }; } break; next:;
            }
        }
        return best;
    }
    /// <summary>The place of the ball i of n.</summary>
    public Point Slot(int i, int n)
    {
        int page = i / Page, m = Math.Min(Page, n - page * Page), j = i % Page; if (m <= First) return Inner.At(j - (m - 1) / 2.0, Inner.Gap(m)); return j < First ? Slots[j] : Slots[j + (Page - m) / 2];
    }
    /// <summary>The most used one in the middle of the inner circle, the others to both sides of it, then the outer circle in the same way, page by page.</summary>
    public List<T> Order<T>(IEnumerable<T> used)
    {
        var o = new List<T>(); foreach (var page in used.Chunk(Page)) foreach (var part in new[] { page.Take(First), page.Skip(First) }) { var l = new List<T>(); bool right = true; foreach (var x in part) { if (right) l.Add(x); else l.Insert(0, x); right = !right; } o.AddRange(l); } return o;
    }
}

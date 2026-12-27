using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.TextFormatting;
namespace Dvadtsatka;

/// <summary>How a text is set: size of the letters, width of the column, colours.</summary>
internal readonly record struct Hand(double Size, double Wide, double Dpi, Color Ink, Color Soft, Color Accent, Color OnAccent, bool Headed, bool Contrast) { public double High => Math.Round(Size * 1.42); /* room for the box of a thing to do */ public double Indent => Math.Round(Size * 1.62); }

/// <summary>A text set into lines, with boxes before the things to do. Knows where every letter stands. Lines that did not change are kept from one setting to the next.</summary>
internal sealed partial class Ink
{
    private static readonly FontFamily Family = new("Segoe UI Variable Text, Segoe UI"); private static readonly Typeface Plain = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Dictionary<TextFormattingMode, TextFormatter> makers = []; [GeneratedRegex(@"https?://[^\s<>""]+", RegexOptions.IgnoreCase)] internal static partial Regex Web();
    /// <summary>Small letters on a plain screen are set onto whole pixels, so they stay sharp.</summary>
    internal static TextFormattingMode Mode(double dpi) => dpi < 1.3 ? TextFormattingMode.Display : TextFormattingMode.Ideal;

    private sealed class Look(Typeface face, double size, Brush brush, TextDecorationCollection? line) : TextRunProperties
    {
        public override Typeface Typeface => face; public override double FontRenderingEmSize => size; public override double FontHintingEmSize => size; public override TextDecorationCollection? TextDecorations => line; public override Brush ForegroundBrush => brush; public override Brush? BackgroundBrush => null; public override CultureInfo CultureInfo => NoteDates.Ru; public override TextEffectCollection? TextEffects => null;
    }
    private sealed class Column(TextRunProperties look, double high) : TextParagraphProperties
    {
        public override FlowDirection FlowDirection => FlowDirection.LeftToRight; public override TextAlignment TextAlignment => TextAlignment.Left; public override double LineHeight => high; public override bool FirstLineInParagraph => false; public override TextRunProperties DefaultTextRunProperties => look; public override TextWrapping TextWrapping => TextWrapping.Wrap; public override TextMarkerProperties? TextMarkerProperties => null; public override double Indent => 0;
    }
    private sealed class Words : TextSource
    {
        private readonly string s; private readonly List<(int End, Look Look)> runs; public Words(string text, List<(int, Look)> r, double dpi) { s = text; runs = r; PixelsPerDip = dpi; }
        public override TextRun GetTextRun(int i) { if (i >= s.Length) return new TextEndOfParagraph(1); foreach (var (end, look) in runs) if (i < end) return new TextCharacters(s, i, end - i, look); return new TextEndOfParagraph(1); }
        public override TextSpan<CultureSpecificCharacterBufferRange> GetPrecedingText(int i) => new(0, new(null, CharacterBufferRange.Empty)); public override int GetTextEffectCharacterIndexFromTextSourceCharacterIndex(int i) => i;
    }
    /// <summary>One line as the person wrote it; on the glass it may take several.</summary>
    internal sealed class Row { public string S = ""; public int At, Skip; public char Mark; public bool Head; public double X, Y, High; public List<TextLine> Lines = []; public int Start => At + Skip; public int End => At + Skip + S.Length; public double Each => High / Lines.Count; }

    public string Text { get; private set; } = ""; public Hand Hand { get; private set; } public double High { get; private set; } public IReadOnlyList<Row> Rows => rows; private List<Row> rows = [];

    public void Set(string text, Hand h)
    {
        if (text == Text && h == Hand && rows.Count > 0) return; bool same = h == Hand; var old = new Dictionary<(string, char, bool), Row>(); if (same) foreach (var r in rows) old[(r.S, r.Mark, r.Head)] = r; var was = rows; rows = []; Text = text; Hand = h; int at = 0; double y = 0; bool first = true;
        foreach (var line in text.Split('\n'))
        {
            bool item = Note.IsItem(line); int skip = !item ? 0 : line.Length > 1 && line[1] == ' ' ? 2 : 1; char mark = item ? line[0] : '\0'; string s = line[skip..]; bool head = first && h.Headed && !item; first = false; Row r;
            if (old.TryGetValue((s, mark, head), out var o)) r = new() { S = s, Mark = mark, Head = head, X = o.X, High = o.High, Lines = o.Lines }; else { r = new() { S = s, Mark = mark, Head = head, X = item ? h.Indent : 0 }; Shape(r, h); }
            r.At = at; r.Skip = skip; r.Y = y; y += r.High; rows.Add(r); at += line.Length + 1;
        }
        High = y; var used = rows.Select(r => r.Lines).ToHashSet(); foreach (var r in was) if (!used.Contains(r.Lines)) foreach (var l in r.Lines) l.Dispose();
    }
    private static void Shape(Row r, Hand h)
    {
        var mode = Mode(h.Dpi); if (!makers.TryGetValue(mode, out var maker)) makers[mode] = maker = TextFormatter.Create(mode); bool done = r.Mark == Note.Ticked; double size = r.Head ? h.Size + 1 : h.Size; var ink = new Look(r.Head ? Bold : Plain, size, Skin.Fill(done ? h.Soft : h.Ink, done ? .8 : 1), done ? System.Windows.TextDecorations.Strikethrough : null); var link = new Look(r.Head ? Bold : Plain, size, Skin.Fill(h.Contrast ? h.Ink : h.Accent), System.Windows.TextDecorations.Underline);
        var runs = new List<(int, Look)>(); int p = 0; foreach (Match m in Web().Matches(r.S)) { if (m.Index > p) runs.Add((m.Index, ink)); runs.Add((m.Index + m.Length, link)); p = m.Index + m.Length; } if (p < r.S.Length) runs.Add((r.S.Length, ink));
        var src = new Words(r.S, runs, h.Dpi); var col = new Column(ink, h.High); int i = 0; TextLineBreak? brk = null; do { var l = maker.FormatLine(src, i, Math.Max(20, h.Wide - r.X), col, brk); brk = l.GetTextLineBreak(); r.Lines.Add(l); i += l.Length; if (l.Length == 0) break; } while (i <= r.S.Length); r.High = r.Lines.Count * h.High;
    }

    // ---- where things are
    public Row RowAt(int i) { int a = 0, z = rows.Count - 1; while (a < z) { int m = (a + z + 1) / 2; if (rows[m].At <= i) a = m; else z = m - 1; } return rows[a]; }
    private static (int Line, int First) LineAt(Row r, int i, bool tail) { int first = 0; for (int k = 0; ; k++) { int end = first + r.Lines[k].Length; if (k == r.Lines.Count - 1 || i < end || i == end && tail) return (k, first); first = end; } }
    /// <summary>The place before a letter. tail: at the end of a line that goes on below, not at the start of the next.</summary>
    public Rect Place(int i, bool tail = false) { var r = RowAt(i); int q = Math.Clamp(i - r.Start, 0, r.S.Length); var (k, _) = LineAt(r, q, tail); return new(r.X + r.Lines[k].GetDistanceFromCharacterHit(new CharacterHit(q, 0)), r.Y + k * r.Each, 1, r.Each); }
    /// <summary>The letter nearest to a point.</summary>
    public int Hit(Point p, out bool tail)
    {
        tail = false; var r = rows[^1]; foreach (var x in rows) if (p.Y < x.Y + x.High) { r = x; break; } int k = Math.Clamp((int)((p.Y - r.Y) / r.Each), 0, r.Lines.Count - 1), first = 0; for (int j = 0; j < k; j++) first += r.Lines[j].Length;
        var h = r.Lines[k].GetCharacterHitFromDistance(p.X - r.X); int i = Math.Clamp(h.FirstCharacterIndex + h.TrailingLength, first, r.S.Length); int end = first + r.Lines[k].Length; if (k < r.Lines.Count - 1 && i >= end) { i = end; tail = true; } return r.Start + i;
    }
    /// <summary>The start and the end of the line on the glass that holds this place.</summary>
    public (int From, int To, bool Soft) Edge(int i, bool tail) { var r = RowAt(i); var (k, first) = LineAt(r, Math.Clamp(i - r.Start, 0, r.S.Length), tail); bool last = k == r.Lines.Count - 1; return (r.Start + first, r.Start + (last ? r.S.Length : first + r.Lines[k].Length), !last); }
    /// <summary>The thing to do whose box is under the point.</summary>
    public int Box(Point p) { for (int n = 0; n < rows.Count; n++) { var r = rows[n]; if (r.Mark != 0 && p.Y >= r.Y && p.Y < r.Y + r.High && p.X >= -4 && p.X < r.X - 1) return n; } return -1; }
    /// <summary>The address under the point.</summary>
    public string? Link(Point p) { foreach (var r in rows) { if (p.Y < r.Y || p.Y >= r.Y + r.High) continue; foreach (Match m in Web().Matches(r.S)) foreach (var q in Areas(r.Start + m.Index, r.Start + m.Index + m.Length)) if (q.Contains(p)) return m.Value.TrimEnd('.', ',', ')', ';', '!', '?'); } return null; }
    public IEnumerable<Rect> Areas(int a, int b)
    {
        foreach (var r in rows)
        {
            if (r.End < a || r.Start > b) continue; int x = Math.Max(a - r.Start, 0), z = Math.Min(b - r.Start, r.S.Length), first = 0; for (int k = 0; k < r.Lines.Count; k++) { var l = r.Lines[k]; int p = Math.Max(x, first), q = Math.Min(z, first + l.Length); if (q > p) foreach (var t in l.GetTextBounds(p, q - p)) { var c = t.Rectangle; yield return new(r.X + c.X, r.Y + k * r.Each, c.Width, r.Each); } first += l.Length; }
            if (b > r.End && a <= r.End) { var e = Place(r.End, true); yield return new(e.X, e.Y, 5, e.Height); } // the end of the line belongs to the selection too
        }
    }

    /// <summary>pop: how far the box of a line has jumped after a tick, 0 at rest.</summary>
    public void Paint(DrawingContext d, Point at, double from, double to, (int A, int B) sel = default, bool lit = false, int hot = -1, Func<int, double>? pop = null)
    {
        var h = Hand; if (sel.A < sel.B) foreach (var r in Areas(sel.A, sel.B)) if (r.Bottom > from && r.Top < to) d.DrawRectangle(Skin.Fill(h.Accent, h.Contrast ? .45 : lit ? .34 : .18), null, new(at.X + r.X, at.Y + r.Y, r.Width, r.Height));
        for (int n = 0; n < rows.Count; n++)
        {
            var r = rows[n]; if (r.Y + r.High < from || r.Y > to) continue; for (int k = 0; k < r.Lines.Count; k++) r.Lines[k].Draw(d, new(at.X + r.X, at.Y + r.Y + k * r.Each), InvertAxes.None); if (r.Mark == 0) continue;
            double s = Math.Round(h.Size * 1.08), p = pop?.Invoke(n) ?? 0, g = p * 2.5; var b = new Rect(at.X + .5 - g / 2, at.Y + r.Y + Math.Round((r.Each - s) / 2) + .5 - g / 2, s + g, s + g); bool on = r.Mark == Note.Ticked; d.DrawRoundedRectangle(on ? Skin.Fill(h.Accent) : Skin.Fill(h.Accent, n == hot ? .18 : .0), on ? null : Skin.Line(n == hot ? h.Accent : h.Soft, 1.3), b, 4, 4);
            if (on) { double u = b.Width / 24; d.PushTransform(new MatrixTransform(u, 0, 0, u, b.X, b.Y)); d.DrawGeometry(null, Skin.Line(h.OnAccent, 3), Signs.Tick); d.Pop(); }
        }
    }
}

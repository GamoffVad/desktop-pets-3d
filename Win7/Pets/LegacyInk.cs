namespace Dvadtsatka;

internal sealed partial class Ink
{
    // WPF 3.5 reflows a single long paragraph very slowly. Reuse earlier
    // visual lines only for edits near the end of one plain, LTR paragraph.
    private static void KeepPrefix(Row row, Row old)
    {
        if (row.S.Length < 1024 || old.Lines.Count < 6 || old.Mark != row.Mark || old.Head != row.Head ||
            Math.Abs(old.S.Length - row.S.Length) > 256 || old.S.IndexOf(':') >= 0 || row.S.IndexOf(':') >= 0 ||
            old.S.Any(c => c >= 0x590) || row.S.Any(c => c >= 0x590)) return;
        int unchanged = Math.Min(old.S.Length, row.S.Length) - 256;
        if (string.CompareOrdinal(row.S, 0, old.S, 0, unchanged) != 0) return;
        int keep = 0, at = 0;
        while (keep + 3 < old.Lines.Count && at + old.Lines[keep].Length < unchanged)
            at += old.Lines[keep++].Length;
        if (keep == 0) return;
        row.Lines = old.Lines;
        while (row.Lines.Count > keep)
        {
            int last = row.Lines.Count - 1;
            row.Lines[last].Dispose();
            row.Lines.RemoveAt(last);
        }
    }
}

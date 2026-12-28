using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>Where series of pets are added from a file and taken away again.</summary>
internal sealed class PackBox : Pane
{
    public const double Wide = 372, High = 430; private readonly PackList list; private readonly SignButton close; private readonly Pill other; private string said = "", busy = ""; private bool bad; private double turn; /// <summary>A series was read and its pictures are ready; a series is to go.</summary>
    public Action<Pack>? Came, Went; internal PackList List => list; internal string Said => said; internal bool Busy => busy.Length > 0; protected override Part? First => list;
    public PackBox(double dpi, bool contrast, bool motion, Func<IEnumerable<string>>? look = null) : base("Серии питомцев", Glow.Ice, dpi, contrast, motion)
    {
        list = Own(new PackList(this, look ?? Found)); close = Own(new SignButton(this, "Закрыть", Signs.Cross, size: 13, key: "Esc") { Do = Close }); other = Own(new Pill(this, "Выбрать другой файл…", size: 12.5) { Do = Choose }); list.Take = Take; list.Away = p => { Went?.Invoke(p); said = "Убрано: " + p.Name; bad = false; list.Again(); InvalidateVisual(); }; if (Pack.Broken.Count > 0) { said = Pack.Broken[0]; bad = true; }
    }
    private void Choose() { if (Busy) return; var d = new Microsoft.Win32.OpenFileDialog { Title = "Серия питомцев", Filter = "Серии питомцев (*.pets)|*.pets" }; if (d.ShowDialog() == true) Take(d.FileName); }
    /// <summary>Reads a file aside: the window stays alive, the pets go on.</summary>
    public void Take(string file)
    {
        if (Busy) return; busy = "Читаю модели и рисую картинки для меню…"; said = ""; InvalidateVisual(); Stir(); var ui = Dispatcher; var t = new Thread(() =>
        {
            Pack? p = null; string why = ""; try { p = Pack.Bring(file); } catch (PackException e) { why = e.Message; } catch (Exception e) { why = "Не получилось: " + e.Message; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            ui.BeginInvoke(() => { busy = ""; bad = p is null; said = p is null ? why : "Добавлено: " + p.Name; if (p is not null) Came?.Invoke(p); if (!Closing) { list.Again(); InvalidateVisual(); Stir(); } });
        }) { IsBackground = true, Name = "series", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    protected override bool Alive(double dt) { if (!Busy) return false; turn += dt; InvalidateVisual(); return true; }
    protected override double Lay(double w) { Put(close, w - 28, 9, 20, 20); Put(list, 6, 40, w - 12, High - 40 - 100); Put(other, 10, High - 38, w - 20, 28); return High; }
    protected override void Face(DrawingContext d)
    {
        var s = Skin; double w = Place.Width; d.DrawText(Text("Серии питомцев", 14, true, s.Ink), new(13, 10)); d.DrawLine(Skin.Line(s.Contrast ? s.Ink : s.Accent, 1, .14), new(12, High - 97.5), new(w - 12, High - 97.5)); string line = Busy ? busy : said.Length > 0 ? said : "Файл серии (.pets) можно бросить и прямо на питомца.";
        double x = 13; if (Busy) { x = 34; double a = turn * 5; for (int i = 0; i < 8; i++) { double q = a + i * Math.PI / 4; d.DrawEllipse(Skin.Fill(s.Accent, .15 + .1 * i), null, new(21 + 6 * Math.Cos(q), High - 78 + 6 * Math.Sin(q)), 1.7, 1.7); } }
        double y = High - 88; foreach (var l in Break(line, w - x - 13, 3)) { d.DrawText(Text(l, 12, false, bad && !Busy ? s.Danger : said.Length > 0 && !Busy ? s.Ink : s.Soft, w - x - 13), new(x, y)); y += 16; }
    }
    private List<string> Break(string t, double wide, int most) { var o = new List<string>(); string now = ""; foreach (var word in t.Split(' ')) { string more = now.Length == 0 ? word : now + " " + word; if (now.Length > 0 && o.Count < most - 1 && Text(more, 12, false, Skin.Ink).Width > wide) { o.Add(now); now = word; } else now = more; } o.Add(now); return o; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)] private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
    /// <summary>Files of series in the places where a browser or a person puts them, one folder deep.</summary>
    private static IEnumerable<string> Found()
    {
        var at = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }; if (SHGetKnownFolderPath(new("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out nint p) == 0) at.Insert(0, Marshal.PtrToStringUni(p)!); Marshal.FreeCoTaskMem(p);
        var how = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.Offline | FileAttributes.ReparsePoint }; return at.Where(Directory.Exists).SelectMany(a => Directory.EnumerateFiles(a, "*" + Pack.Ending, how)).Take(60);
    }
}

/// <summary>The rows of the window: what is here, and the files that were found.</summary>
internal sealed class PackList : Part, IHint
{
    private const double Line = 50, Head = 26; internal enum What { Head, Own, Here, File, Bad } internal sealed record Row(What Kind, string Name, string Under, Pack? Pack, string File, double Y); private readonly Func<IEnumerable<string>> look; private List<Row> rows = []; private List<Row> found = []; private bool looking = true, keys; private double top, goal, tall; private int at = -1; private Pack? sure; protected override double Round => 9;
    public Action<string>? Take; public Action<Pack>? Away; internal IReadOnlyList<Row> Rows => rows; internal int At { get => at; set => at = value; } protected override AutomationControlType Kind => AutomationControlType.List; public string? Hint => at >= 0 && at < rows.Count ? rows[at].Kind switch { What.Here => sure == rows[at].Pack ? "Нажмите ещё раз" : "Убрать серию", What.File => "Добавить", _ => null } : null;
    public PackList(IDesk m, Func<IEnumerable<string>> look) : base(m, "Серии питомцев") { this.look = look; Again(); }
    private static string Many(int n, string a, string b, string c) => $"{n} {(n % 100 is > 10 and < 15 ? c : (n % 10) switch { 1 => a, 2 or 3 or 4 => b, _ => c })}"; private static string About(Pack p) => string.Join(", ", new[] { Many(p.Pets.Count, "питомец", "питомца", "питомцев"), p.Author }.Where(x => x.Length > 0));
    /// <summary>Looks again; the reading goes on aside.</summary>
    public void Again()
    {
        sure = null; Build(); var ui = Dispatcher; Task.Run(() => { var l = new List<Row>(); try { foreach (var f in look()) try { var p = Pack.Read(f, false); l.Add(new(What.File, p.Name, About(p), p, f, 0)); } catch (PackException e) { l.Add(new(What.Bad, Path.GetFileName(f), e.Message, null, f, 0)); } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } ui.BeginInvoke(() => { found = l; looking = false; Build(); M.Stir(); }); });
    }
    private void Build()
    {
        var o = new List<Row>(); double y = 0; void Add(Row r) { o.Add(r with { Y = y }); y += r.Kind == What.Head ? Head : Line; } Add(new(What.Head, "Уже здесь", "", null, "", 0)); Add(new(What.Own, Series.All[0].Name, "3 питомца, есть всегда", null, "", 0)); foreach (var p in Pack.All) Add(new(What.Here, p.Name, About(p), p, p.File, 0));
        var rest = found.Where(f => f.Pack is null || Pack.All.All(p => p.Id != f.Pack.Id)).ToList(); Add(new(What.Head, looking ? "Ищу файлы серий…" : rest.Count > 0 ? "Найдены на компьютере" : "Других файлов серий не нашлось", "", null, "", 0)); foreach (var r in rest) Add(r); rows = o; tall = y + 4; at = Math.Min(at, rows.Count - 1); goal = Math.Clamp(goal, 0, Math.Max(0, tall - ActualHeight)); AutomationProperties.SetName(this, $"Серии питомцев: {Pack.All.Count + 1}"); InvalidateVisual();
    }
    private int RowAt(double y) => rows.FindIndex(r => y + top >= r.Y && y + top < r.Y + (r.Kind == What.Head ? Head : Line));
    protected override void OnMouseMove(MouseEventArgs e) { int i = RowAt(e.GetPosition(this).Y); if (i >= 0 && rows[i].Kind == What.Head) i = -1; keys = false; if (i != at) { at = i; sure = null; InvalidateVisual(); M.Stir(); } } protected override void OnMouseLeave(MouseEventArgs e) { if (!keys) { at = -1; sure = null; InvalidateVisual(); } base.OnMouseLeave(e); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { goal = Math.Clamp(goal - Math.Sign(e.Delta) * Line, 0, Math.Max(0, tall - ActualHeight)); M.Stir(); e.Handled = true; } public override bool Tick(double dt) { bool b = Go(ref top, goal, 18, dt); if (b) InvalidateVisual(); return base.Tick(dt) | b; }
    public override void Press() { if (at < 0 || at >= rows.Count) return; var r = rows[at]; if (r.Kind == What.File) Take?.Invoke(r.File); else if (r is { Kind: What.Here, Pack: { } p }) { if (sure == p) { sure = null; Away?.Invoke(p); } else { sure = p; InvalidateVisual(); } } M.Stir(); }
    public override bool Key(Key k)
    {
        if (k is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space) { Press(); return true; } int n = k switch { System.Windows.Input.Key.Down => 1, System.Windows.Input.Key.Up => -1, _ => 0 }; if (n == 0) return false; int i = at < 0 && n < 0 ? rows.Count : at; do i += n; while (i >= 0 && i < rows.Count && rows[i].Kind == What.Head); if (i < 0 || i >= rows.Count) return false; keys = true; at = i; sure = null; if (rows[i].Y - Head < goal) goal = Math.Max(0, rows[i].Y - Head); if (rows[i].Y + Line > goal + ActualHeight) goal = rows[i].Y + Line - ActualHeight; InvalidateVisual(); M.Stir(); return true;
    }
    protected override void Paint(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; d.PushClip(new RectangleGeometry(new(0, 0, w, h))); for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; double y = Math.Round(r.Y - top); if (y > h || y < -Line) continue; if (r.Kind == What.Head) { d.DrawText(M.Text(r.Name, 11.5, true, S.Contrast ? S.Ink : S.Accent), new(8, y + 8)); continue; } bool on = i == at; if (on) d.DrawRoundedRectangle(Skin.Fill(S.Card, .95), S.Contrast ? Skin.Line(S.Ink, 1.5) : null, new(1, y + 1, w - 2, Line - 2), Round, Round);
            // three dots in the colours of the series tell its dress
            var c = r.Pack?.Look is { } k ? new[] { k.Night[0], k.Night[8], k.Day[0] } : [Color.FromRgb(0x17, 0x22, 0x2D), S.Accent, Color.FromRgb(0xE8, 0xF1, 0xF6)]; if (r.Kind == What.Bad) Sign(d, Signs.Cross, 13, y + 16, 18, S.Danger, 1.7); else for (int j = 0; j < 3; j++) d.DrawEllipse(Skin.Fill(c[j]), Skin.Line(S.Soft, .8, .7), new(15 + j * 7, y + Line / 2), 6.5, 6.5);
            bool ask = sure is not null && sure == r.Pack && r.Kind == What.Here; double room = w - 48 - 38; d.DrawText(M.Text(r.Name, 13, true, S.Ink, room), new(44, y + 7)); d.DrawText(M.Text(ask ? "Нажмите ещё раз, чтобы убрать" : r.Under, 11.5, false, ask || r.Kind == What.Bad ? S.Danger : S.Soft, room), new(44, y + 26)); if (r.Kind == What.File) Sign(d, Signs.Plus, w - 30, y + 16, 18, on ? S.Accent : S.Soft, 1.7); else if (r.Kind == What.Here) Sign(d, Signs.Bin, w - 29, y + 17, 16, ask ? S.Danger : on ? S.Ink : S.Soft, 1.5);
        }
        d.Pop(); if (tall > h + 1) { double z = Math.Max(20, h * h / tall), t = top / (tall - h) * (h - z); d.DrawRoundedRectangle(Skin.Fill(S.Soft, .5), null, new(w - 3, t, 3, z), 1.5, 1.5); }
    }
}

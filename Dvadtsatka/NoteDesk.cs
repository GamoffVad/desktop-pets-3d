using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Dvadtsatka;

/// <summary>What the notes ask of the pets.</summary>
internal enum Chore { Take, Bring, Soon, Wave, Point, Hold, Cheer, Choose, Found, Open, /* something is dragged over the box; it is over */ Offer, Release, /* the fan of favourites is open */ Fan, /* what was dropped is a favourite now; it was one already; it cannot be one */ Got, Had, Miss }
internal interface IPetHands
{
    /// <summary>Nobody is on the screen.</summary>
    bool Hidden { get; } /// <summary>The body of a pet on the screen, in pixels; null when it is not there.</summary>
    Rect? Where(string kind); /// <summary>Where its light comes from: the box of the rover, the hand of Navigator, the face of the robot.</summary>
    Point? Lamp(string kind); /// <summary>Does it, if the one who can is here. ready is called when the moment for the card has come, with the place of the light. False: nobody can do it now.</summary>
    bool Do(Chore c, Point? at = null, Action<Point>? ready = null); /// <summary>The pets give a party for somebody: a cake, balloons, the name in lights. over is called when it is over. False: it cannot be given now.</summary>
    bool Party(string name, int age, Action? over); bool Autostart { get; set; }
}

/// <summary>Everything about notes that is on the screen: the card one writes on, the pinned cards, the reminder, the box of the rover. Lives on the main thread.</summary>
internal sealed class NoteDesk : IDisposable
{
    public NoteStore Store { get; } public NoteSettings Set { get; } private readonly IPetHands pets; private readonly bool live; public bool Contrast { get; init; } = SystemParameters.HighContrast; public bool Motion { get; init; } = SystemParameters.ClientAreaAnimation; public DateTime Now => Store.Now; public Ringer Ringer { get; }
    private readonly List<NoteCard> pinned = []; public IReadOnlyList<NoteCard> Pinned_ => pinned; public NoteCard? Writing_ { get; private set; } public NoteCard? Due { get; private set; } public NoteBox? Box { get; private set; } public AskPane? Asking { get; private set; } private readonly DispatcherTimer? clock; private nint before; private int beats; private DateTime awake; private bool lowUp;
    /// <summary>The cards on the screen in pixels: the pets do not stand under them.</summary>
    public static volatile Rect[] Taken_ = []; internal Func<string>? Documents; internal Func<string, bool>? Opener;

    public NoteDesk(NoteSettings set, IPetHands hands, NoteStore? store = null, bool live = true)
    {
        Set = set; pets = hands; Store = store ?? new NoteStore(); this.live = live; Ringer = new(Store, set); Ringer.Say += Say; Ringer.Soon += _ => pets.Do(Chore.Soon); Ringer.Over += () => { if (Due is { Closing: false } d) d.Close(); }; Store.Changed += Sync; Store.Early = () => set.BirthEarly; awake = Store.Now; if (!live) return;
        clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(.5) }; clock.Tick += (_, _) => Beat(); clock.Start();
    }
    /// <summary>At the start: the pinned cards take their places again.</summary>
    public void Begin() { foreach (var n in Store.Notes.Where(n => n.Live && n.Pinned).ToArray()) Pin(n, false); }
    public void Dispose() { clock?.Stop(); foreach (var p in All.ToArray()) { if (p is NoteCard c && c.Mode != CardMode.Due) c.Commit(); } }
    /// <summary>Before the program ends: what is being written is put down.</summary>
    public void Quit() { foreach (var p in All.ToArray()) p.Close(); clock?.Stop(); } internal IEnumerable<Pane> All { get { foreach (var c in pinned) yield return c; if (Writing_ is not null) yield return Writing_; if (Due is not null) yield return Due; if (Box is not null) yield return Box; if (Asking is not null) yield return Asking; } }

    // ---------------------------------------------------------------- twice a second
    private void Beat()
    {
        foreach (var p in All.ToArray()) if (p.Handle != 0) p.Aside(Native.FullScreen(p.Handle) && p.Handle != Native.Foreground); bool busy = Native.FullScreen(Handle()); Store.Tend(); Ringer.Tick(busy); Store.SweepDaily(); Taken_ = [.. All.Where(p => p.Handle != 0 && !p.Away).Select(p => p.Pixels)];
        // cards that lie on the desktop: when the desktop itself comes to the front (Win + D), they come with it
        var low = pinned.Where(c => c.Note.Low && c.Handle != 0).ToArray(); if (low.Length > 0) { bool up = Native.DesktopInFront; if (up != lowUp) { lowUp = up; foreach (var c in low) if (!c.IsKeyboardFocusWithin) c.Level(up); } }
        if (++beats % 120 == 0 && !busy && !Set.Hush(Now) && Now - awake > TimeSpan.FromMinutes(20) && Due is null && Asking is null && Writing_ is null && Store.Forgotten() is { } old) Forgotten(old);
    }
    private nint Handle() => Due?.Handle is { } h and not 0 ? h : Native.WindowAtCursor;

    // ---------------------------------------------------------------- where a card appears
    private (Rect Area, double Scale) Screen_(Point px) { if (!live) return (new(0, 0, 1920, 1040), TestScale); var a = Native.WorkArea((int)px.X, (int)px.Y); double k = Native.Scale((int)px.X, (int)px.Y); return (new(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k), k); } internal double TestScale = 1; private Point Cursor => live ? new(Native.Cursor.X, Native.Cursor.Y) : new(900, 500);
    /// <summary>Above a pet, or in the upper third of the screen when nobody is here.</summary>
    private (Rect Card, Rect Area, double Scale, Point? Light) Above(string? kind, double w, double h) => kind is not null && pets.Where(kind) is { } b ? Above(b, pets.Lamp(kind), w, h) : Middle(w, h);
    private (Rect, Rect, double, Point?) Middle(double w, double h) { var (a, k) = Screen_(Cursor); return (new(a.X + (a.Width - w) / 2, a.Y + a.Height * .34 - h, w, h), a, k, null); }
    internal (Rect, Rect, double, Point?) Above(Rect body, Point? lamp, double w, double h)
    {
        var mid = new Point(body.X + body.Width / 2, body.Y + body.Height / 2); var (a, k) = Screen_(mid); double cx = mid.X / k, top = body.Top / k - 12; var r = new Rect(cx - w / 2, top - h, w, h); if (top - 210 < a.Top) { bool right = a.Right - body.Right / k > body.Left / k - a.Left; r = new(right ? body.Right / k + 14 : body.Left / k - 14 - w, Math.Max(a.Top + 8, mid.Y / k - h / 2), w, h); } return (r, a, k, lamp is { } l ? new(l.X / k, l.Y / k) : null);
    }
    private string? Helper() { var (area, k) = Screen_(Cursor); string? best = null; double least = double.MaxValue; foreach (var kind in new[] { "navigator", "robot", "rover" }) if (pets.Where(kind) is { } b) { var m = new Point((b.X + b.Width / 2) / k, (b.Y + b.Height / 2) / k); double far = area.Contains(m) ? kind == "navigator" ? 0 : 1 + (m - new Point(Cursor.X / k, Cursor.Y / k)).Length : 1e6; if (far < least) { least = far; best = kind; } } return best; }
    private T Put<T>(T c, (Rect Card, Rect Area, double Scale, Point? Light) at, bool active) where T : Pane { c.Area = at.Area; c.Gone += p => { if (p == Writing_ || p == Due || p == Box || Writing_ is null && Due is null && Box is null) pets.Do(Chore.Release); if (p == Writing_) Writing_ = null; if (p == Due) Due = null; if (p == Box) Box = null; if (p == Asking) Asking = null; if (p is NoteCard k) pinned.Remove(k); }; c.Magnet = Magnet; c.Dropped = p => { if (p is NoteCard { Mode: CardMode.Pinned } k) k.Place_(); }; c.Stand(at.Card); if (live) c.Show(active, at.Light); else c.Ready(); return c; }

    // ---------------------------------------------------------------- writing
    /// <summary>A new note. What was not finished last time is still there.</summary>
    public NoteCard New(string? words = null, IReadOnlyList<NoteLink>? links = null, bool birth = false)
    {
        if (Writing_ is { Closing: false, Mode: CardMode.New } w && !birth && words is null && links is null) { w.Activate(); return w; } Remember(); Writing_?.Close(); var h = Helper(); var at = Above(h, NoteCard.Wide, 80); var c = new NoteCard(this, new Note { Text = words ?? (links is null && !birth ? Store.Draft : ""), Links = [.. links ?? []], Birth = birth, Glow = birth ? Glow.Rose : Glow.Ice }, CardMode.New, at.Item3); Put(c, at, true); Writing_ = c; if (h is not null) pets.Do(Chore.Hold, Middle_(c)); return c;
    }
    private static Point Middle_(Pane c) { var p = c.Pixels; return new(p.X + p.Width / 2, p.Bottom); }
    /// <summary>From what lies in the clipboard: words, an address, files.</summary>
    public NoteCard FromClipboard() { var (t, f) = live ? Board.Things() : (Board.Text(), null); var (text, links) = Sort(t, f); return text.Length > 0 || links.Count > 0 ? New(text, links) : New(); }
    /// <summary>Dropped on the rover: into the box at once.</summary>
    public Note? Drop(string? text, IReadOnlyList<string>? files) { var (t, l) = Sort(text, files); if (t.Length == 0 && l.Count == 0) return null; var n = new Note { Text = t, Links = l }; if (l.Count == 0 && Birthdays.Read(t, Now) is { } f) { (n.Text, n.Due, n.Repeat, n.Birth, n.Born, n.Glow) = (Birthdays.Full(Note.Tidy(NoteDates.Without(t, f))), f.At, f.Repeat, true, f.Born, Glow.Rose); } Store.Add(n); pets.Do(Chore.Take); return n; }
    /// <summary>Only an address: a link. Files: links with their names. The rest is text.</summary>
    internal static (string Text, List<NoteLink> Links) Sort(string? text, IReadOnlyList<string>? files)
    {
        var l = new List<NoteLink>(); foreach (var f in files ?? []) { string n = Path.GetFileName(f.TrimEnd('\\', '/')); l.Add(new() { Name = n.Length > 0 ? n : f, Target = f }); } if (l.Count > 0) return ("", l); var t = Note.Tidy(text ?? ""); if (t.Length > Editor.Most) t = t[..Editor.Most]; if (!t.Contains('\n') && !t.Contains(' ') && Uri.TryCreate(t, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && !t.Contains(' ')) { string name = u.Host.StartsWith("www.") ? u.Host[4..] : u.Host, last = Uri.UnescapeDataString(u.AbsolutePath.TrimEnd('/')); if (last.Length > 1) name += last.Length > 34 ? last[..33] + "…" : last; l.Add(new() { Name = name, Target = t }); return ("", l); } return (t, l);
    }
    public void Writing(NoteCard _) { }
    /// <summary>Written and saved: the card folds up and goes into the box of the rover.</summary>
    public void Taken(NoteCard c, Note n)
    {
        var way = pets.Lamp("rover") ?? pets.Lamp("navigator") ?? pets.Lamp("robot"); if (c == Writing_) Writing_ = null; pinned.Remove(c); if (way is { } p && live) { pets.Do(Chore.Take, p); c.FlyTo(new(p.X / c.Dpi, p.Y / c.Dpi)); } else c.Close(); Return(); Box?.Fresh();
        if (n.Due is not null && !Set.Offered && !pets.Autostart) { Set.Offered = true; Ask("Запускать питомцев вместе с Windows?", "Напоминания приходят, только пока питомцы запущены.", "Да", "Не надо", Glow.Ice, () => pets.Autostart = true, null); }
    }
    public void Settled(NoteCard _) { } public void Pinned(NoteCard c) { if (c == Writing_) Writing_ = null; if (!pinned.Contains(c)) pinned.Add(c); Box?.Fresh(); }
    /// <summary>The program that was in front before the menu of the pets came.</summary>
    public nint Behind; private void Remember() { if (!live) return; var f = Native.Foreground; if (All.Any(p => p.Handle == f)) return; before = Native.ForegroundIsMine ? Behind : f; } /// <summary>The keyboard goes back to the program the person worked in.</summary>
    public void Return() { if (live && before != 0 && All.Any(p => p.Handle == Native.Foreground) || live && before != 0 && Native.ForegroundIsMine) LayeredWindow.SetForegroundWindow(before); before = 0; }

    // ---------------------------------------------------------------- on the desktop
    private NoteCard Pin(Note n, bool shine, (Rect Card, Rect Area, double Scale, Point? Light)? near = null)
    {
        if (pinned.FirstOrDefault(c => c.Note == n && !c.Closing) is { } was) { if (shine) was.Ring(1.6); return was; } n.Pinned = true; double w = n.Wide > 0 ? n.Wide : NoteCard.PinWide; (Rect Card, Rect Area, double Scale, Point? Light) at; if (n.X > -1e6) { var (a, k) = Screen_(new(n.X + 40, n.Y + 20)); at = (new(n.X / k, n.Y / k, w, 60), a, k, null); } else { at = near ?? Free(w); }
        var c = new NoteCard(this, n, CardMode.Pinned, at.Scale); pinned.Add(c); Put(c, at, false); if (n.X < -1e6) c.Place_(); if (shine) c.Ring(1.6); return c;
    }
    /// <summary>A free place for a new card: from the upper right corner down, then the next column.</summary>
    private (Rect, Rect, double, Point?) Free(double w) { var (a, k) = Screen_(Cursor); var taken = pinned.Select(p => p.Place).ToArray(); for (double x = a.Right - w - 16; x > a.Left; x -= w + 8) for (double y = a.Top + 16; y < a.Bottom - 120; y += 24) { var r = new Rect(x, y, w, 110); if (!taken.Any(t => t.IntersectsWith(r))) return (r, a, k, null); } return (new(a.Right - w - 40, a.Top + 40, w, 110), a, k, null); }
    public void PinFromBox(Note n) { if (n.Pinned) { n.Pinned = false; if (pinned.FirstOrDefault(c => c.Note == n) is { } c) c.Close(); Store.Mark(n); return; } if (n.Done is not null) Store.Reopen(n); n.Folded = false; Pin(n, true); Store.Mark(n); }
    private static readonly double Pull = 9, Gap = 8;
    private Rect Magnet(Pane p, Rect r) { var mid = new Point((r.X + r.Width / 2) * p.Dpi, (r.Y + r.Height / 2) * p.Dpi); if (!live) return Stick(r, p.Area, pinned.Where(c => c != p).Select(c => c.Place)); var a = Native.WorkArea((int)mid.X, (int)mid.Y); double k = p.Dpi; return Stick(r, new(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k), pinned.Where(c => c != p && !c.Closing).Select(c => { var q = c.Pixels; return new Rect(q.X / k, q.Y / k, q.Width / k, q.Height / k); })); }
    /// <summary>Near an edge of the screen or of another card it is drawn to it, so that cards stand in line.</summary>
    internal static Rect Stick(Rect r, Rect area, IEnumerable<Rect> others)
    {
        double bx = Pull, by = Pull, x = r.X, y = r.Y; void X(double v) { double d = Math.Abs(v - r.X); if (d < bx) { bx = d; x = v; } } void Y(double v) { double d = Math.Abs(v - r.Y); if (d < by) { by = d; y = v; } } X(area.Left + Gap); X(area.Right - Gap - r.Width); Y(area.Top + Gap); Y(area.Bottom - Gap - r.Height);
        foreach (var o in others) { bool beside = r.Top < o.Bottom + 24 && r.Bottom > o.Top - 24, above = r.Left < o.Right + 24 && r.Right > o.Left - 24; if (beside) { X(o.Right + Gap); X(o.Left - Gap - r.Width); Y(o.Top); Y(o.Bottom - r.Height); } if (above) { Y(o.Bottom + Gap); Y(o.Top - Gap - r.Height); X(o.Left); X(o.Right - r.Width); } } return new(x, y, r.Width, r.Height);
    }

    // ---------------------------------------------------------------- the time has come
    private void Say(Note n, Call how)
    {
        switch (how)
        {
            case Call.Bring when Set.BirthFeast && n.Feasted != Now.Year && Birthdays.Today(n, Now): n.Feasted = Now.Year; Store.Mark(n); if (!Party(n, () => { if (Ringer.Current == n && Due?.Note != n) Say(n, Call.Bring); })) goto case Call.Bring; break; // first the party, then the card
            case Call.Bring: if (Set.Sound) Chime.Ring(); if (Due is { Closing: false } d && d.Note == n) { d.Ring(10); break; } bool came = false; void Come(Point light) { if (came || Ringer.Current != n) return; came = true; Bring(n, light); } if (!pets.Do(Chore.Bring, Cursor, Come)) Come(new(double.NaN, 0)); break;
            case Call.Wave: Due?.Ring(6); pets.Do(Chore.Wave, Due is { } w ? Middle_(w) : null); break; case Call.Point: Due?.Ring(6); pets.Do(Chore.Point, Due is { } q ? Middle_(q) : null); break;
            case Call.Rest: if (Due is null || Due.Note != n) Bring(n, null); break;
        }
        foreach (var c in pinned) if (c.Note == n) c.Ring(8);
    }
    /// <summary>The party for the one this note is about.</summary>
    public bool Party(Note n, Action? over) => pets.Party(Birthdays.Person(n.Text), Birthdays.Age(n), over);
    /// <summary>Whose birthday is today.</summary>
    public Note? Feast => Store.Notes.FirstOrDefault(n => n.Live && Birthdays.Today(n, Now)) ?? Store.Notes.FirstOrDefault(n => n.Binned is null && n.Birth && n.Feasted == Now.Year && n.Due is { } d && d.AddYears(-1).Date == Now.Date);
    private void Bring(Note n, Point? light)
    {
        if (Due is { Closing: false } old) { if (old.Note == n) { old.Ring(10); return; } old.Close(); } string? who = pets.Where("rover") is not null ? "rover" : Helper(); bool loud = light is not null; var at = who is not null && Near(who) ? Above(who, NoteCard.DueWide, 100) : Corner(NoteCard.DueWide, 100); if (light is { } l && !double.IsNaN(l.X)) at.Light = new(l.X / at.Scale, l.Y / at.Scale); if (!loud) at.Light = null;
        var c = new NoteCard(this, n, CardMode.Due, at.Scale) { Counter = () => Ringer.Behind > 0 ? $"ещё {Ringer.Behind}" : "" }; if (n.Glow == Glow.Ice) c.Tint(Glow.Amber); Put(c, at, false); Due = c; if (loud) c.Ring(12);
    }
    /// <summary>On the screen where the person works now.</summary>
    private bool Near(string who) { var (a, k) = Screen_(Cursor); return pets.Where(who) is { } b && a.Contains(new Point((b.X + b.Width / 2) / k, (b.Y + b.Height / 2) / k)); }
    /// <summary>Beside the clock, when the pets are away.</summary>
    private (Rect Card, Rect Area, double Scale, Point? Light) Corner(double w, double h) { var (a, k) = Screen_(Cursor); return (new(a.Right - w - 12, a.Bottom - h - 12, w, h), a, k, null); }
    public void Finish(NoteCard c) { var n = c.Note; Store.Finish(n); if (c == Due) { Due = null; c.Close(); Ringer.Tick(false); } else { if (c == Writing_) Writing_ = null; if (!n.Pinned) c.Close(); Return(); } if (!n.Pinned) foreach (var p in pinned.Where(p => p.Note == n).ToArray()) p.Close(); Box?.Fresh(); }
    public void PutOff(NoteCard c, DateTime until) { Store.PutOff(c.Note, until); if (c == Due) { Due = null; var way = pets.Lamp("rover"); if (way is { } p && live) { pets.Do(Chore.Take, p); c.FlyTo(new(p.X / c.Dpi, p.Y / c.Dpi)); } else c.Close(); } Ringer.Tick(false); }
    public void Bin(NoteCard c) { Store.Bin(c.Note); if (c == Writing_) Writing_ = null; c.Close(); Return(); Box?.Fresh(); } public void Bin(Note n) { Store.Bin(n); foreach (var p in pinned.Where(p => p.Note == n).ToArray()) p.Close(); Box?.Fresh(); }
    public void Cheer(NoteCard _) => pets.Do(Chore.Cheer);
    /// <summary>The store has changed: cards of notes that are gone go too, the box shows what is there now.</summary>
    private void Sync() { Box?.Fresh(); foreach (var p in pinned.ToArray()) if (!p.Closing && !(p.Note.Live && p.Note.Pinned) && Store.Notes.Contains(p.Note) && p != Writing_) { if (!p.IsKeyboardFocusWithin || !p.Note.Live) p.Dispatcher.BeginInvoke(() => { if (!p.Closing && !(p.Note.Live && p.Note.Pinned)) p.Close(); }); } }

    // ---------------------------------------------------------------- the box
    public void OpenBox()
    {
        if (Box is { Closing: false } b) { b.Activate(); return; } Remember(); string? who = pets.Where("rover") is not null ? "rover" : null; var at = Above(who, NoteBox.Wide, NoteBox.High); var box = new NoteBox(this, at.Item3); Put(box, at, true); Box = box; box.Gone += _ => Return(); if (who is not null) pets.Do(Chore.Open);
    }
    /// <summary>Taken out of the box to be read or changed.</summary>
    public void Take(Note n) { if (n.Pinned && pinned.FirstOrDefault(c => c.Note == n && !c.Closing) is { } p) { p.Ring(1.6); p.Activate(); return; } Writing_?.Close(); if (n.Done is not null) Store.Reopen(n); var b = Box; (Rect, Rect, double, Point?) at = b is null ? Middle(NoteCard.Wide, 90) : (new(b.Place.X + (b.Place.Width - NoteCard.Wide) / 2 + 26, b.Place.Y + 60, NoteCard.Wide, 90), b.Area, b.Dpi, null); var c = new NoteCard(this, n, CardMode.Open, at.Item3); Put(c, at, true); Writing_ = c; }
    /// <summary>Too many things to do: the die decides.</summary>
    public void Choose()
    {
        var can = Store.Notes.Where(n => n.Live && !(n.List && n.Count is var c && c.Done == c.All) && (n.Rings is not { } r || r.Date <= Now.Date)).ToArray(); if (can.Length == 0) { Box?.Say("Все дела сделаны"); return; } var pick = can[Random.Shared.Next(can.Length)]; bool shown = false; void Show(Point _) { if (shown || !pick.Live) return; shown = true; Take(pick); (Writing_?.Note == pick ? Writing_ : null)?.Ring(2.4); } if (!pets.Do(Chore.Choose, null, Show)) Show(default);
    }
    private void Forgotten(Note n) { n.Asked = Now; Store.Mark(n); bool came = false; void Come(Point l) { if (came) return; came = true; Ask("Ещё нужно?", n.Title, "Оставить", "В корзину", n.Glow, () => Store.Keep(n), () => Bin(n), 60, "rover"); } if (!pets.Do(Chore.Found, null, Come)) Come(default); }
    /// <summary>A question with two answers.</summary>
    public void Ask(string title, string words, string yes, string no, Glow glow, Action? onYes, Action? onNo, double leave = 0, string? who = null) { Asking?.Close(); who = who is not null && pets.Where(who) is not null ? who : Helper(); var at = who is null ? Corner(AskPane.Wide, 96) : Above(who, AskPane.Wide, 96); var a = new AskPane(this, title, words, yes, no, glow, at.Scale, onYes, onNo, leave); Put(a, at, false); Asking = a; }

    /// <summary>Opens a page, a file or a folder. Nothing else can be started from a note.</summary>
    public void Follow(string target)
    {
        bool web = Uri.TryCreate(target, UriKind.Absolute, out var u) && u.Scheme is "http" or "https"; if (!web && !File.Exists(target) && !Directory.Exists(target)) { Ask("Файл не нашёлся", target, "Понятно", "", Glow.Amber, null, null, 20); return; } if (Opener is not null) { Opener(target); return; } try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Ask("Не открылось", e.Message, "Понятно", "", Glow.Amber, null, null, 20); }
    }
    /// <summary>All notes into a text file among the documents of the person.</summary>
    public string? Export() { try { string dir = Documents?.Invoke() ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), name = $"Заметки {Now:yyyy-MM-dd}", path = Path.Combine(dir, name + ".txt"); for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, $"{name} ({i}).txt"); File.WriteAllText(path, Store.Export(), new System.Text.UTF8Encoding(true)); return Path.GetFileName(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } }
}

/// <summary>A question with one or two answers on a small sheet of glass.</summary>
internal sealed class AskPane : Pane
{
    public const double Wide = 272; private readonly Pill yes; private readonly Pill? no; private readonly string title, words; private double left; public AskPane(NoteDesk d, string title, string words, string yes, string no, Glow glow, double dpi, Action? onYes, Action? onNo, double leave) : base(title, glow, dpi, d.Contrast, d.Motion)
    { this.title = title; this.words = words; left = leave; Upwards = true; this.yes = Own(new Pill(this, yes, true) { Do = () => { Close(); onYes?.Invoke(); } }); if (no.Length > 0) this.no = Own(new Pill(this, no) { Do = () => { Close(); onNo?.Invoke(); } }); }
    internal Pill Yes => yes; internal Pill? No => no; protected override Part? First => yes; private FormattedText Body(double w) { var t = Text(words, 12.5, false, Skin.Soft); t.MaxTextWidth = w; t.MaxLineCount = 3; t.Trimming = TextTrimming.CharacterEllipsis; return t; } private FormattedText Top(double w) { var t = Text(title, 13.5, true, Skin.Ink); t.MaxTextWidth = w; t.MaxLineCount = 2; t.Trimming = TextTrimming.WordEllipsis; return t; }
    protected override double Lay(double w) { double y = 10 + Top(w - 24).Height + 3 + Body(w - 24).Height + 9, half = (w - 24 - 6) / 2; Put(yes, 12, y, no is null ? w - 24 : half, 25); if (no is not null) Put(no, 12 + half + 6, y, half, 25); return y + 25 + 11; } protected override void Face(DrawingContext d) { double w = Place.Width - 24; var t = Top(w); d.DrawText(t, new(12, 10)); d.DrawText(Body(w), new(12, 10 + t.Height + 3)); }
    protected override bool Alive(double dt) { if (left <= 0) return false; if (!IsMouseOver && (left -= dt) <= 0) Close(); return true; } protected override double Steady => .3;
}

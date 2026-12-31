using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Dvadtsatka;

/// <summary>New: being written. Open: taken out of the box. Pinned: lives on the desktop. Due: its time has come.</summary>
internal enum CardMode { New, Open, Pinned, Due }
internal enum Flap { None, Dates, Menu, Later }

/// <summary>One note on its sheet of glass. The text is always the text itself: a click into it and one writes.</summary>
internal sealed class NoteCard : Pane
{
    public const double Wide = 300, PinWide = 224, DueWide = 264, Least = 150, Most = 640; private readonly NoteDesk desk; public Note Note { get; private set; } public CardMode Mode { get; private set; } public Flap Flap { get; private set; } private readonly Editor text; private readonly Dictionary<string, Part> named = []; private readonly List<Chip> links = [];
    private DateTime? due; private Repeat row; private bool birth; private int born; private bool byHand, deaf, dirty, saved; private Found? found; private readonly DispatcherTimer quiet; private double narrow; public Func<string>? Counter; private readonly SignButton clock, list, colour, pin, dots, close; private readonly Pill save; private readonly Chip when; private readonly Month month; private readonly Hours hours;

    public NoteCard(NoteDesk d, Note n, CardMode mode, double dpi) : base(mode == CardMode.Due ? "Напоминание" : mode == CardMode.New ? n.Birth ? "День рождения" : "Новая заметка" : "Заметка", n.Glow, dpi, d.Contrast, d.Motion)
    {
        desk = d; Note = n; Mode = mode; due = n.Due; row = n.Repeat; Upwards = mode is not CardMode.Pinned; CanSize = mode == CardMode.Pinned;
        text = Own(new Editor(this, "Текст заметки") { Ghost = n.Birth && n.Text.Length == 0 ? "Маша, 14 марта 1990" : "Что запомнить?", Size = 14, Headed = mode is not CardMode.New, Fixed = mode == CardMode.Due }); text.Text = n.Text; text.Edited = Edited; text.Submit = mode is CardMode.New or CardMode.Open ? Save : null; text.Ticked = Ticked; text.Open = d.Follow; if (mode is CardMode.Pinned or CardMode.Due) text.Take = Take; if (mode == CardMode.Pinned) text.Escape = () => Keyboard.Focus(this);
        clock = Own(new SignButton(this, "Напомнить", Signs.Clock, () => Flap == Flap.Dates) { Do = () => Turn(Flap.Dates) }); when = Own(new Chip(this, "Напоминание", () => At is not { } a ? "" : !Birth ? NoteDates.Say(a, d.Now, Row) : Mode is CardMode.New or CardMode.Open ? Birthdays.Sign(found is null ? text.Text : NoteDates.Without(text.Text, found), a, Born) : Birthdays.Sign("", a, Born), Signs.Clock, NoDate, () => Flap == Flap.Dates || found is not null && !byHand) { Do = () => Turn(Flap.Dates), Slim = mode is CardMode.Pinned or CardMode.Due, Tip = "Изменить время", Other = () => Birth ? Signs.Cake : null });
        list = Own(new SignButton(this, "Список дел", Signs.List, () => text.Text.Split('\n').Any(Note.IsItem), key: "- ") { Do = () => { text.ToggleList(); Keyboard.Focus(text); } }); colour = Own(new SignButton(this, "Цвет", Signs.Dots, () => Flap == Flap.Menu) { Do = () => Turn(Flap.Menu) }); pin = Own(new SignButton(this, "Приколоть на стол", Signs.Pin) { Do = PinIt });
        save = Own(new Pill(this, "Сохранить", true, Signs.Tick, hint: "Сохранить  Enter") { Bare = true, Do = Save }); dots = Own(new SignButton(this, "Ещё", Signs.Dots, () => Flap == Flap.Menu, size: 15) { Do = () => Turn(Flap.Menu), Solid = true }); close = Own(new SignButton(this, mode == CardMode.Pinned ? "Убрать в ящик" : "Закрыть", Signs.Cross, size: 13, key: mode == CardMode.Pinned ? null : "Esc") { Do = mode == CardMode.Pinned ? Unpin : Close, Solid = mode == CardMode.Pinned });
        month = Own(new Month(this, () => At, SetDay, () => d.Now)); hours = Own(new Hours(this, "Время", () => At?.TimeOfDay ?? new(9, 0, 0), SetTime)); foreach (var (t, g) in new[] { ("9:00", 9), ("13:00", 13), ("19:00", 19) }) Keep_("t" + g, new Pill(this, t, on: () => At is { } a && a.Hour == g && a.Minute == 0, size: 12) { Do = () => SetTime(new(g, 0, 0)) });
        foreach (var (t, r) in Rows) Keep_("r" + t, new Pill(this, t, on: () => At is null ? false : r.Unit == Row.Unit && (r.Unit != Every.Week || (r.Days == Repeat.Work) == (Row.Days == Repeat.Work)), size: 12) { Do = () => SetRow(r) }); Keep_("nodate", new Pill(this, "Без напоминания", size: 12) { Do = () => { NoDate(); Turn(Flap.None); } });
        foreach (var g in Enum.GetValues<Glow>()) Keep_("c" + g, new Dot(this, g, () => Note.Glow == g) { Do = () => { Note.Glow = g; Tint(g); Touch(); } });
        Keep_("mclock", new MenuLine(this, "Напоминание", Signs.Clock, () => At is not null) { Do = () => Turn(Flap.Dates) }); Keep_("mlist", new MenuLine(this, "Список дел", Signs.List, () => text.Text.Split('\n').Any(Note.IsItem)) { Do = () => { text.ToggleList(); if (!text.IsKeyboardFocused) Commit(); } }); Keep_("mtop", new MenuLine(this, "Поверх всех окон", Signs.Layers, () => !Note.Low) { Do = () => { Note.Low = !Note.Low; Level(); desk.Store.Mark(Note); } }); Keep_("mfold", new MenuLine(this, "Свернуть", Signs.Fold, () => Note.Folded) { Do = Fold }); Keep_("mcopy", new MenuLine(this, "Скопировать текст", Signs.Copy) { Do = () => { Board.Put(text.Text); Turn(Flap.None); } }); Keep_("mdone", new MenuLine(this, "Готово", Signs.Tick) { Do = Done }); Keep_("mbin", new MenuLine(this, "В корзину", Signs.Bin, danger: true) { Do = Bin });
        Keep_("done", new Pill(this, "Готово", true) { Do = Done }); Keep_("later", new Pill(this, "Позже") { Do = () => Turn(Flap.Later) }); Keep_("l10", new Pill(this, "10 мин", size: 12) { Do = () => PutOff(0) }); Keep_("l60", new Pill(this, "Час", size: 12) { Do = () => PutOff(1) }); Keep_("levening", new Pill(this, "Вечером", size: 12) { Do = () => PutOff(2) }); Keep_("lmorning", new Pill(this, "Завтра", size: 12) { Do = () => PutOff(3) });
        Keep_("party", new SignButton(this, "Праздник ещё раз", Signs.Cake, size: 17) { Do = () => desk.Party(Note, null) }); foreach (var l in n.Links) Attach(l); quiet = new DispatcherTimer { Interval = TimeSpan.FromSeconds(.8) }; quiet.Tick += (_, _) => { quiet.Stop(); Rough(); }; Shine(0);
    }
    private static readonly (string, Repeat)[] Rows = [("Один раз", new(Every.Once)), ("Каждый день", new(Every.Day)), ("По будням", new(Every.Week, 1, Repeat.Work)), ("Раз в неделю", new(Every.Week)), ("Раз в месяц", new(Every.Month)), ("Раз в год", new(Every.Year))];
    private void Keep_(string key, Part p) => named[key] = Own(p); internal Part this[string key] => named[key]; internal Editor Text_ => text; protected override Part? First => Mode == CardMode.Due ? named["done"] : text; protected override bool OnTop => Mode != CardMode.Pinned || !Note.Low; protected override double Steady => Mode == CardMode.Due ? .55 : 0;
    private void Attach(NoteLink l) { var c = Own(new Chip(this, l.Web ? "Ссылка" : "Файл", () => l.Name, l.Web ? Signs.Link : Signs.Page, Mode == CardMode.Due ? null : () => { Note.Links.Remove(l); links.RemoveAll(x => x.Title == "" || x.Tag == l); if (Mode != CardMode.New) desk.Store.Keep(Note); Relay(); }) { Do = () => desk.Follow(l.Target), Tip = l.Web ? "Открыть страницу" : "Открыть файл", Tag = l }); links.Add(c); }

    /// <summary>The time the note has now: set by hand, or read from the words.</summary>
    internal DateTime? At => byHand || Note.Due is not null && found is null ? due : deaf ? null : found?.At ?? due; internal Repeat Row => byHand || found is null ? row : found.Repeat; /* a birthday, and the year of birth: */ internal bool Birth => byHand ? birth && row.Unit == Every.Year : found?.Birth ?? Note.Birth && At is not null; internal int Born => byHand ? born : found is { Born: > 0 } f ? f.Born : Note.Born;

    // ---- layout
    protected override double Grows => Mode == CardMode.Pinned ? 0 : 430; private double Pad => 12;
    protected override double Lay(double w)
    {
        double x = Pad, inner = w - 2 * Pad, y; if (Mode == CardMode.Due) return LayDue(w);
        if (Mode == CardMode.Pinned)
        {
            if (Note.Folded && Flap == Flap.None) { Put(text, x, 8, inner, text.LineHigh); Tools(w); return 8 + text.LineHigh + 8; }
            double foot = 0; if (At is not null) foot += 22; foot += links.Count * 22; double need = text.Need(inner), room = Note.Tall > 0 ? Math.Max(text.LineHigh, Note.Tall - 9 - 9 - foot) : Math.Min(need, 420); double under = Flap switch { Flap.Dates => Month.Tall + 130, Flap.Menu => 230, _ => 0 }; room = Math.Min(room, Math.Max(text.LineHigh * 2, Area.Height - 8 - 18 - foot - under)); Put(text, x, 9, inner, room); y = 9 + room; foreach (var l in links) { Put(l, x, y + 3, Math.Min(inner, l.Need), 19); y += 22; } if (At is not null) { Put(when, x, y + 3, Math.Min(inner, when.Need), 19); y += 22; } y += 9; Tools(w); return y + Panel(w, y - 3);
        }
        double tall = Math.Clamp(text.Need(inner - 20), text.LineHigh, text.LineHigh * (Flap == Flap.Dates ? 5 : 9)); Put(text, x + 2, 11, inner - 22, tall); Put(close, w - 28, 8, 20, 20); y = 11 + tall + 8; foreach (var l in links) { Put(l, x, y, Math.Min(inner, l.Need), 24); y += 28; }
        double right = w - Pad - 36; Put(save, right, y + 1, 36, 24); double left = x; if (At is not null) { double n = Math.Min(when.Need, right - left - 3 * 27 - 6); Put(when, left, y, n, 26); left += n + 4; } else { Put(clock, left - 3, y, 26, 26); left += 24; } Put(list, left, y, 26, 26); Put(colour, left + 27, y, 26, 26); Put(pin, left + 54, y, 26, 26); y += 26 + 10; return y + Panel(w, y - 4);
    }
    private void Tools(double w) { Put(dots, w - 50, 7, 22, 22); Put(close, w - 27, 7, 22, 22); }
    private double LayDue(double w)
    {
        double inner = w - 2 * Pad, y = 32, tall = Math.Clamp(text.Need(inner), text.LineHigh, text.LineHigh * 6); Put(text, Pad, y, inner, tall); y += tall + 4; foreach (var l in links) { Put(l, Pad, y, Math.Min(inner, l.Need), 24); y += 28; } y += 5;
        if (Flap == Flap.Later) { string[] k = ["l10", "l60", "levening", "lmorning"]; double[] part = [.23, .19, .30, .28]; double x = Pad, all = inner - 3 * 5; for (int i = 0; i < 4; i++) { double q = Math.Round(all * part[i]); Put(named[k[i]], x, y, i == 3 ? w - Pad - x : q, 25); x += q + 5; } } else { bool feast = Birthdays.Today(Note, desk.Now); double room = inner - (feast ? 31 : 0), half = (room - 6) / 2; if (feast) Put(named["party"], w - Pad - 25, y, 25, 25); Put(named["done"], Pad, y, half, 25); Put(named["later"], Pad + half + 6, y, half, 25); } return y + 25 + 11;
    }
    /// <summary>What comes out from under the card: the calendar or the small menu.</summary>
    private double Panel(double w, double y0)
    {
        double y = y0 + 6, inner = w - 2 * Pad; if (Flap == Flap.Dates)
        {
            Put(month, Pad - 2, y, inner + 4, Month.Tall); y += Month.Tall + 7; double a = 74, b = (inner - a - 3 * 4) / 3; Put(hours, Pad, y, a, 25); int i = 0; foreach (var g in new[] { "t9", "t13", "t19" }) { Put(named[g], Pad + a + 4 + i * (b + 4), y, b, 25); i++; } y += 25 + 5; double c = (inner - 8) / 3; i = 0; foreach (var (t, _) in Rows) { Put(named["r" + t], Pad + i % 3 * (c + 4), y + i / 3 * 27, c, 23); i++; } y += 54; if (At is not null) { Put(named["nodate"], Pad, y, inner, 23); y += 27; } return y + 6 - y0;
        }
        if (Flap == Flap.Menu)
        {
            var all = Enum.GetValues<Glow>(); double s = Math.Min(32, inner / 6); for (int i = 0; i < 6; i++) Put(named["c" + all[i]], Pad - 4 + i * s, y, 26, 26); y += 30; string[] keys = Mode == CardMode.Pinned ? ["mclock", "mlist", "mtop", "mfold", "mcopy", "mdone", "mbin"] : Mode == CardMode.Open ? ["mcopy", "mdone", "mbin"] : []; foreach (var k in keys) { Put(named[k], Pad - 5, y, inner + 10, 27); y += 27; } return y + 5 - y0;
        }
        return 0;
    }
    protected override void Face(DrawingContext d)
    {
        double w = Place.Width; if (Mode == CardMode.Due)
        {
            var s = Skin; bool cake = Note.Birth && Note.Due is not null; d.PushTransform(new MatrixTransform(17 / 24.0, 0, 0, 17 / 24.0, Pad - 1, 9)); d.DrawGeometry(null, Skin.Line(s.Contrast ? s.Ink : s.Accent, 2.2), cake ? Signs.Cake : Signs.Bell); d.Pop(); var t = Text(cake ? Birthdays.Left(Note.Due!.Value, desk.Now) : "Пора!", 14, true, s.Contrast ? s.Ink : s.Accent); d.DrawText(t, new(Pad + 21, 8)); string c = Counter?.Invoke() ?? ""; var a = Text((cake ? Birthdays.Sign("", Note.Due!.Value, Note.Born) : Note.Due is { } q ? NoteDates.Say(q, desk.Now) : "") + (c.Length > 0 ? "  ·  " + c : ""), 12, false, s.Soft, cake ? w - 2 * Pad - 30 - t.Width : w - 100); d.DrawText(a, new(w - Pad - a.Width, 9.5));
        }
        else if (Flap != Flap.None) { double y = Mode == CardMode.Pinned ? items0() : items0(); d.DrawLine(Skin.Line(Skin.Contrast ? Skin.Ink : Skin.Accent, 1, .16), new(Pad, y), new(w - Pad, y)); }
        double items0() => Items.Where(i => i.P == month || i.P == named["cIce"]).Select(i => i.R.Top).DefaultIfEmpty(0).Min() - 5;
    }
    protected override void Shine(double k) { if (Mode != CardMode.Pinned) return; dots.Opacity = close.Opacity = k; dots.IsHitTestVisible = close.IsHitTestVisible = k > .3; }
    protected override bool Awake => Flap != Flap.None || Mode == CardMode.Pinned && IsKeyboardFocusWithin && Keys;

    /// <summary>Opens the calendar or the menu, or shuts it.</summary>
    public void Turn(Flap f)
    {
        f = f == Flap ? Flap.None : f; if (f == Flap.Dates && Flap != Flap.Dates) { if (At is null) { byHand = true; due = Soon(desk.Now); row = new(Every.Once); Touch(); } month.Look(); } bool was = Flap != Flap.None; Flap = f; double need = f switch { Flap.Dates => 252, Flap.Menu => 210, _ => 0 }; if (Mode == CardMode.Pinned) { if (!was) narrow = Place.Width; double w = f == Flap.None ? narrow : Math.Max(narrow, need); if (Math.Abs(w - Place.Width) > .5) { Widen(w); Sweep(); return; } } Sweep(); Relay(); if (f == Flap.None && Mode != CardMode.Due && Mode != CardMode.Pinned && !Keys) Keyboard.Focus(text);
    }
    /// <summary>What the calendar proposes at first: the next full hour, or tomorrow morning when it is late.</summary>
    internal static DateTime Soon(DateTime now) => now.Hour < 20 ? now.Date.AddHours(now.Hour + 1 + (now.Minute > 40 ? 1 : 0)) : now.Date.AddDays(1).AddHours(9);

    // ---- the text and its time
    private void Edited()
    {
        dirty = true; quiet.Stop(); quiet.Start(); if (!byHand && !deaf && (Mode == CardMode.New || Note.Due is null || Note.Birth)) { var f = NoteDates.Read(text.Text, desk.Now, Note.Birth); bool changed = f?.At != found?.At || (f is null) != (found is null) || f?.Repeat != found?.Repeat; found = f; if (changed && f is not null) Sweep(); if (Flap == Flap.Dates) month.Look(); } desk.Writing(this); Relay();
    }
    private void Ticked(int line) { dirty = true; Rough(); if (text.Text.Split('\n').Where(Note.IsItem).ToArray() is { Length: > 1 } l && l.All(x => x[0] == Note.Ticked)) { Sweep(); desk.Cheer(this); } }
    /// <summary>Written down as it stands, while the person thinks: nothing is lost when the power goes.</summary>
    private void Rough() { if (!dirty) return; if (Mode == CardMode.New) { desk.Store.Draft = Draft; return; } if (text.Text.Trim().Length == 0 && Note.Links.Count == 0) return; dirty = false; Note.Text = text.Text; desk.Store.Keep(Note); }
    /// <summary>What is kept of a card that is not finished: from a card for a birthday the words must tell it.</summary>
    private string Draft => Note.Birth ? Birthdays.Full(text.Text) : text.Text;
    /// <summary>A change of the time or the colour.</summary>
    private void Touch() { if (Mode is CardMode.New) return; if (byHand) { (Note.Due, Note.Repeat, Note.Later) = (due, row, null); Feast(Birth, born); } desk.Store.Keep(Note); }
    private void Feast(bool is_, int year) { Note.Birth = is_; Note.Born = is_ ? year : 0; if (!is_) Note.Ahead = null; else if (Note.Glow == Glow.Ice) { Note.Glow = Glow.Rose; Tint(Glow.Rose); } }
    /// <summary>The person has finished writing: the words about time leave the text, the note gets its time.</summary>
    internal void Commit()
    {
        quiet.Stop(); var t = Note.Tidy(text.Text); if (!byHand && !deaf && found is not null && NoteDates.Read(t, desk.Now, Note.Birth) is { } f) { due = f.At; row = f.Repeat; t = Note.Tidy(NoteDates.Without(t, f)); Feast(f.Birth, f.Born > 0 ? f.Born : Note.Born); if (f.Birth) t = Birthdays.Full(t); Note.Due = due; Note.Repeat = row; Note.Later = null; found = null; } else if (byHand) { bool b = Birth; if (b && NoteDates.Read(t, desk.Now, true) is { Birth: true } q) t = Note.Tidy(NoteDates.Without(t, q)); Feast(b, born); if (b) t = Birthdays.Full(t); Note.Due = due; Note.Repeat = row; Note.Later = null; found = null; } if (Note.Due is null) Feast(false, 0); bool changed = t != Note.Text || dirty; Note.Text = t; dirty = false; if (t != text.Text) text.Text = t; if (Mode != CardMode.New && changed) desk.Store.Keep(Note); Relay();
    }
    private bool Empty => text.Text.Trim().Length == 0 && Note.Links.Count == 0;
    private void NoDate() { if (found is not null && !byHand) deaf = true; byHand = true; due = null; row = new(Every.Once); found = null; if (Mode != CardMode.New) { (Note.Due, Note.Repeat, Note.Later) = (null, row, null); Feast(false, 0); desk.Store.Keep(Note); } Relay(); } // from now on its time is only what the hand sets
    private void Take_() { if (!byHand) { (birth, born, due, row) = (Birth, Born, At, Row); byHand = true; } }
    private void SetDay(DateTime d) { Take_(); var t = due?.TimeOfDay ?? new(9, 0, 0); var x = d.Date + t; if (Birth) { if (x.Date < desk.Now.Date) x = x.AddYears(1); } else if (x <= desk.Now) x = Soon(desk.Now).Date == d.Date ? Soon(desk.Now) : desk.Now.AddMinutes(10); due = x; if (row.Unit == Every.Week && row.Days != Repeat.Work) row = row with { Days = Repeat.Bit(x.DayOfWeek) }; if (row.Unit is Every.Month or Every.Year) row = row with { Day = x.Day }; Touch(); Relay(); }
    private void SetTime(TimeSpan t) { Take_(); var x = (due ?? desk.Now).Date + t; if (x <= desk.Now && !Birth) x = x.AddDays(1); due = x; month.Look(); Touch(); Relay(); }
    private void SetRow(Repeat r) { Take_(); due ??= Soon(desk.Now); row = r.Unit switch { Every.Week when r.Days == 0 => r with { Days = Repeat.Bit(due.Value.DayOfWeek) }, Every.Month or Every.Year => r with { Day = due.Value.Day }, _ => r }; if (row.Days == Repeat.Work && (Repeat.Bit(due.Value.DayOfWeek) & Repeat.Work) == 0) { while ((Repeat.Bit(due.Value.DayOfWeek) & Repeat.Work) == 0) due = due.Value.AddDays(1); month.Look(); } Touch(); Relay(); }

    // ---- what one does with it
    public void Save() { if (Closing) return; if (Mode == CardMode.New) { if (Empty) { Close(); return; } Commit(); saved = true; desk.Store.Draft = ""; desk.Taken(this, desk.Store.Add(Note)); } else if (Empty) Bin(); else { Commit(); desk.Taken(this, Note); } }
    private void PinIt()
    {
        if (Mode == CardMode.New && Empty) { Keyboard.Focus(text); return; } bool fresh = Mode == CardMode.New; Commit(); if (fresh) { Note.Pinned = true; desk.Store.Draft = ""; desk.Store.Add(Note); } Become(); desk.Settled(this);
    }
    private void Become()
    {
        Mode = CardMode.Pinned; Call("Заметка"); Note.Pinned = true; Upwards = false; CanSize = true; Flap = Flap.None; text.Headed = true; text.Submit = null; text.Take = Take; text.Escape = () => Keyboard.Focus(this); close.Title = "Убрать в ящик"; close.Do = Unpin; desk.Pinned(this); var r = Place; double w = Note.Wide > 0 ? Note.Wide : PinWide; Keyboard.Focus(this); Stand(new(r.X + (r.Width - w) / 2, r.Y, w, 10)); Sweep(); Place_();
    }
    /// <summary>Where it stands is remembered in points of the screen.</summary>
    internal void Place_() { var p = Pixels; Note.X = Math.Round(p.X); Note.Y = Math.Round(p.Y); desk.Store.Mark(Note); }
    private void Unpin() { if (Empty) { Bin(); return; } Commit(); Note.Pinned = false; desk.Store.Mark(Note); desk.Taken(this, Note); }
    private void Fold() { Note.Folded = !Note.Folded; Flap = Flap.None; desk.Store.Mark(Note); if (narrow > 0) Widen(narrow); Relay(); } protected override void Twice() { if (Mode == CardMode.Pinned) Fold(); }
    protected override void Sized(double w, double? h) { if (Flap != Flap.None) return; w = Math.Round(Math.Clamp(w, Least, Most)); Note.Wide = narrow = w; if (h is { } t) Note.Tall = t < 46 ? 0 : Math.Min(t, 900); if (Math.Abs(w - Place.Width) > .5) Widen(w); else Relay(); }
    private void Done() { Sounds.Touch("star", .26f, 1.2f); if (Mode is not CardMode.Due) Commit(); desk.Finish(this); } private void Bin() { Sounds.Touch("page", .28f, .8f); if (Mode == CardMode.New) { desk.Store.Draft = ""; Note.Text = ""; text.Text = ""; Close(); return; } quiet.Stop(); if (text.Text.Trim().Length > 0) Note.Text = Note.Tidy(text.Text); desk.Bin(this); }
    private void PutOff(int how) { var n = desk.Now; desk.PutOff(this, Until(how, n)); }
    /// <summary>"Later": ten minutes, an hour, this evening, tomorrow morning.</summary>
    internal static DateTime Until(int how, DateTime n) => how switch { 0 => n.AddMinutes(10), 1 => n.AddHours(1), 2 => n.TimeOfDay < new TimeSpan(18, 30, 0) ? n.Date.AddHours(19) : n.Date.AddDays(1).AddHours(19), _ => n.Date.AddDays(1).AddHours(9) };
    public override void Close() { if (Closing) return; quiet.Stop(); if (saved) { } else if (Mode == CardMode.New) { if (!Note.Birth || !Empty) desk.Store.Draft = Draft; } else if (Mode != CardMode.Due && !Empty) Commit(); base.Close(); }
    protected override void Back() { if (Flap != Flap.None) { Turn(Flap.None); return; } if (Mode == CardMode.Pinned) { Commit(); desk.Return(); } else if (Mode == CardMode.Due) { Turn(Flap.Later); } else Close(); }
    protected override void Left() { if (Mode == CardMode.Pinned && !Empty) Commit(); if (Mode == CardMode.Pinned && Flap != Flap.None) Turn(Flap.None); }
    protected override bool Extra(Key k, ModifierKeys m) { if (m == ModifierKeys.Control && k == Key.D && Mode != CardMode.Due) { Turn(Flap.Dates); return true; } if (m == ModifierKeys.Control && k == Key.L && Mode != CardMode.Due) { text.ToggleList(); return true; } if (m == ModifierKeys.Control && k == Key.S && Mode != CardMode.Due) { if (Mode == CardMode.Pinned) Commit(); else Save(); return true; } return false; }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { if (Mode is CardMode.Pinned or CardMode.Open or CardMode.New) Turn(Flap.Menu); e.Handled = true; }
}

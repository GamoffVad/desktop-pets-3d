using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Dvadtsatka;

/// <summary>The colour in which the letters of a note shine.</summary>
internal enum Glow { Ice, Mint, Amber, Rose, Violet, White }
internal enum Every { Once, Minute, Hour, Day, Week, Month, Year }

/// <summary>How a reminder comes back: every Step units; a weekly one on the marked days (bit 0 is Monday), a monthly one on the day the person asked for, even after a short month.</summary>
internal readonly record struct Repeat(Every Unit, int Step = 1, int Days = 0, int Day = 0)
{
    public const int Work = 0b0011111, Rest = 0b1100000, All = 0b1111111;
    public static int Bit(DayOfWeek d) => 1 << (((int)d + 6) % 7);

    /// <summary>The first time after "now" that belongs to the row which "from" stands in.</summary>
    public DateTime Next(DateTime from, DateTime now)
    {
        int n = Math.Max(1, Step);
        switch (Unit)
        {
            case Every.Minute or Every.Hour:
                var span = Unit == Every.Minute ? TimeSpan.FromMinutes(n) : TimeSpan.FromHours(n);
                return from > now ? from : from + span * (Math.Floor((now - from) / span) + 1);
            case Every.Day:
                if (from > now) return from;
                var d = from.AddDays(Math.Floor((now - from).TotalDays / n) * n);
                while (d <= now) d = d.AddDays(n);
                return d;
            case Every.Week:
                int mask = Days == 0 ? Bit(from.DayOfWeek) : Days; var monday = from.Date.AddDays(-(((int)from.DayOfWeek + 6) % 7));
                for (var w = from; ; w = w.AddDays(1))
                {
                    if (w < now.AddDays(-7 * n - 7)) { double skip = Math.Floor((now - w).TotalDays / (7 * n)) - 1; if (skip > 0) { w = w.AddDays(skip * 7 * n - 1); continue; } }
                    if (w > now && (mask & Bit(w.DayOfWeek)) != 0 && (int)Math.Floor((w.Date - monday).TotalDays / 7) % n == 0) return w;
                }
            case Every.Month or Every.Year:
                int day = Day == 0 ? from.Day : Day, months = Unit == Every.Year ? 12 * n : n; var first = new DateTime(from.Year, from.Month, 1);
                int k = Math.Max(0, ((now.Year - from.Year) * 12 + now.Month - from.Month) / months - 1);
                for (; ; k++) { var m = first.AddMonths(k * months); var t = m.AddDays(Math.Min(day, DateTime.DaysInMonth(m.Year, m.Month)) - 1) + from.TimeOfDay; if (t > now && t >= from) return t; }
            default: return from;
        }
    }
}

/// <summary>A file, a folder or a page that lies with a note. The file itself stays where it is.</summary>
internal sealed class NoteLink
{
    public string Name { get; set; } = ""; public string Target { get; set; } = "";
    [JsonIgnore] public bool Web => Target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || Target.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

/// <summary>One note. Times are the times on the wall clock, without a zone: ten in the morning stays ten in the morning.</summary>
internal sealed class Note
{
    /// <summary>A line that begins with one of these is a thing to do.</summary>
    public const char Open = '☐', Ticked = '☑';
    public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Text { get; set; } = ""; public Glow Glow { get; set; } public DateTime Made { get; set; } public DateTime Changed { get; set; }
    public DateTime? Due { get; set; } public Every Every { get; set; } public int Step { get; set; } = 1; public int Days { get; set; } public int Day { get; set; } /* put off until: */ public DateTime? Later { get; set; } public DateTime? Done { get; set; } public DateTime? Binned { get; set; } /* the rover has already asked whether it is still needed: */ public DateTime? Asked { get; set; }
    /* a birthday; the year of birth, 0 when nobody has said it; the next time before the day when the rover reminds; the year the party was given last: */ public bool Birth { get; set; } public int Born { get; set; } public DateTime? Ahead { get; set; } public int Feasted { get; set; }
    public bool Pinned { get; set; } public bool Low { get; set; } /* lies under the windows, on the desktop itself */ public bool Folded { get; set; } public double X { get; set; } = double.MinValue; public double Y { get; set; } public double Wide { get; set; } public double Tall { get; set; } public List<NoteLink> Links { get; set; } = [];

    [JsonIgnore] public Repeat Repeat { get => new(Every, Step, Days, Day); set => (Every, Step, Days, Day) = (value.Unit, value.Step, value.Days, value.Day); }
    /// <summary>When it wants to be heard next.</summary>
    [JsonIgnore] public DateTime? Rings => Done is not null || Binned is not null ? null : Later ?? Ahead ?? Due;
    [JsonIgnore] public bool Live => Done is null && Binned is null;
    [JsonIgnore] public string[] Lines => Text.Split('\n');
    [JsonIgnore] public bool List => Lines.Any(IsItem);
    [JsonIgnore] public (int Done, int All) Count { get { var l = Lines.Where(IsItem).ToArray(); return (l.Count(x => x[0] == Ticked), l.Length); } }
    public static bool IsItem(string line) => line.Length > 0 && line[0] is Open or Ticked && line[0] != 0; public static string Plain(string line) => IsItem(line) ? line[1..].TrimStart() : line;
    /// <summary>The first words of the note, for lists and for the reminder.</summary>
    [JsonIgnore] public string Title { get { foreach (var l in Lines) if (Plain(l).Trim() is { Length: > 0 } t) return t; return Links.Count > 0 ? Links[0].Name : "Без названия"; } }
    /// <summary>A heading of its own: the first line, when more follows and it is not a thing to do.</summary>
    [JsonIgnore] public bool Headed { get { var l = Lines; return l.Length > 1 && !IsItem(l[0]) && l[0].Trim().Length is > 0 and <= 60 && l.Skip(1).Any(x => x.Trim().Length > 0); } }
    /// <summary>Ticks a thing to do, or takes the tick away. True when that was the last one open.</summary>
    public bool Tick(int line) { var l = Lines; if (line < 0 || line >= l.Length || !IsItem(l[line])) return false; bool on = l[line][0] == Open; l[line] = (on ? Ticked : Open) + l[line][1..]; Text = string.Join('\n', l); return on && Count is var c && c.Done == c.All; }

    /// <summary>What the person types becomes a clean note: "- milk" is a thing to do, empty lines at the ends go.</summary>
    public static string Tidy(string s)
    {
        var l = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(x => x.TrimEnd()).ToList(); while (l.Count > 0 && l[0].Trim().Length == 0) l.RemoveAt(0); while (l.Count > 0 && Plain(l[^1]).Trim().Length == 0) l.RemoveAt(l.Count - 1);
        for (int i = 0; i < l.Count; i++) { var x = l[i]; if (x.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase)) l[i] = Ticked + " " + x[6..].TrimStart(); else if (x.StartsWith("- [ ] ")) l[i] = Open + " " + x[6..].TrimStart(); else if (x.StartsWith("- ") || x.StartsWith("* ")) l[i] = Open + " " + x[2..].TrimStart(); else if (IsItem(x)) l[i] = x[0] + " " + x[1..].TrimStart(); }
        return string.Join('\n', l);
    }
}

/// <summary>
/// All notes, in one file beside the settings; nothing leaves the computer. Every change is written at once: first a whole new file, then it takes the place of the old one,
/// so a power cut leaves either the old or the new. The old one stays as a spare, and once a day a copy is put aside.
/// </summary>
internal sealed class NoteStore
{
    private sealed class Sheet { public int Version { get; set; } = 1; public string? Draft { get; set; } public List<Note> Notes { get; set; } = []; }
    private static readonly JsonSerializerOptions Tidy = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Converters = { new JsonStringEnumConverter() } };
    public const int BinDays = 30, Copies = 7; public string Folder { get; } private Sheet sheet = new(); private readonly Func<DateTime> now; private DateTime copied; private bool locked; private readonly Dictionary<string, (string Text, int Links, string Key)> keys = [];
    public event Action? Changed; /// <summary>Why the last writing failed; null when all is well.</summary>
    public string? Trouble { get; private set; } /// <summary>The file was damaged and the notes came from this copy.</summary>
    public string? Rescued { get; private set; }
    public DateTime Now { get { var t = now(); return new(t.Ticks - t.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Unspecified); } }
    public IReadOnlyList<Note> Notes => sheet.Notes; public string Draft { get => sheet.Draft ?? ""; set { if (value == Draft) return; sheet.Draft = value.Length == 0 ? null : value; Save(false); } }
    private string File_ => Path.Combine(Folder, "notes.json"); private string Spare => Path.Combine(Folder, "notes.old.json"); private string Aside => Path.Combine(Folder, "notes_copies");

    /// <summary>Notes live beside the settings of the pets.</summary>
    public static string Home => Environment.GetEnvironmentVariable("PET_NOTES") ?? (Environment.GetEnvironmentVariable("PET_SETTINGS") is { } s ? Path.GetDirectoryName(Path.GetFullPath(s))! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dvadtsatka"));
    public NoteStore(string? folder = null, Func<DateTime>? clock = null) { Folder = folder ?? Home; now = clock ?? (() => DateTime.Now); Load(); Sweep(); }

    private void Load()
    {
        string[] places; try { places = [File_, Spare, .. Directory.Exists(Aside) ? Directory.GetFiles(Aside, "notes-*.json").OrderByDescending(x => x, StringComparer.Ordinal).ToArray() : []]; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { places = [File_, Spare]; }
        bool hurt = false; foreach (var p in places)
        {
            try { if (!File.Exists(p)) continue; if (Read(p) is { } s) { sheet = s; if (hurt || p != File_) Rescued = Path.GetFileName(p); break; } hurt = true; }
            catch (UnauthorizedAccessException e) { Trouble = e.Message; locked |= p == File_; } catch (IOException e) { Trouble = e.Message; locked |= p == File_; } // it is there but cannot be read now: never write over it
        }
        if (hurt && !locked) try { if (File.Exists(File_) && Read(File_) is null) File.Move(File_, Path.Combine(Folder, $"notes.damaged-{Now:yyyyMMdd-HHmmss}.json"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trouble = e.Message; }
    }
    private static Sheet? Read(string p) { try { var s = JsonSerializer.Deserialize<Sheet>(File.ReadAllText(p), Tidy); if (s?.Notes is null) return null; s.Notes.RemoveAll(n => n is null); foreach (var n in s.Notes) { n.Text ??= ""; n.Links ??= []; if (string.IsNullOrEmpty(n.Id)) n.Id = Guid.NewGuid().ToString("N"); if (!Enum.IsDefined(n.Glow)) n.Glow = Glow.Ice; if (!Enum.IsDefined(n.Every)) n.Every = Every.Once; } return s; } catch (JsonException) { return null; } catch (NotSupportedException) { return null; } }

    /// <summary>For the tests: what happens between writing the new file and putting it in place.</summary>
    internal Action? Between;
    public bool Save(bool tell = true)
    {
        bool ok = false;
        if (!locked) try
        {
            Directory.CreateDirectory(Folder); string fresh = File_ + ".new"; using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16)) { JsonSerializer.Serialize(f, sheet, Tidy); f.Flush(true); }
            Between?.Invoke(); if (File.Exists(File_)) File.Replace(fresh, File_, Spare, true); else File.Move(fresh, File_); Trouble = null; ok = true; Copy();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trouble = e.Message; Trace.WriteLine(e.Message); }
        if (tell) Changed?.Invoke(); return ok;
    }
    private void Copy()
    {
        var today = Now.Date; if (copied == today) return; copied = today;
        try { Directory.CreateDirectory(Aside); string to = Path.Combine(Aside, $"notes-{today:yyyy-MM-dd}.json"); if (!File.Exists(to)) File.Copy(File_, to); foreach (var old in Directory.GetFiles(Aside, "notes-????-??-??.json").OrderByDescending(x => x, StringComparer.Ordinal).Skip(Copies)) File.Delete(old); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e.Message); }
    }

    // ---- changes
    /// <summary>Do birthdays announce themselves a week and a day before?</summary>
    public Func<bool> Early = () => true;
    public Note Add(Note n) { n.Made = n.Changed = Now; Birthdays.Plan(n, Now, Early()); sheet.Notes.Add(n); Save(); return n; }
    public void Keep(Note n) { n.Changed = Now; if (n.Birth) Birthdays.Plan(n, Now, Early()); Save(); } /// <summary>Written down without counting as a change of the text: moved, folded, put off.</summary>
    public void Mark(Note _) => Save();
    public void Bin(Note n) { n.Binned = Now; n.Pinned = false; Save(); } public void Restore(Note n) { n.Binned = null; Save(); } public void Erase(Note n) { if (sheet.Notes.Remove(n)) { keys.Remove(n.Id); Save(); } } public void EmptyBin() { if (sheet.Notes.RemoveAll(n => n.Binned is not null) > 0) Save(); }
    /// <summary>Done. One that repeats moves on to its next time instead.</summary>
    public void Finish(Note n)
    {
        n.Later = null; if (n.Birth && n.Due is { } day && Now < day.Date) { Birthdays.Plan(n, Now, Early()); n.Changed = Now; Save(); return; } /* only a reminder before the day was answered */ if (n.Every != Every.Once && n.Due is { } d) { n.Due = n.Repeat.Next(d, Now > d ? Now : d); if (n.List) n.Text = n.Text.Replace(Note.Ticked, Note.Open); } else { n.Done = Now; n.Pinned = false; } Birthdays.Plan(n, Now, Early()); n.Changed = Now; Save();
    }
    /// <summary>The day of a birthday has come: what was to be said before it is over. Two weeks after it nobody wants to hear of it any more. replan: the person has changed the setting.</summary>
    public void Tend(bool replan = false)
    {
        bool changed = false; foreach (var n in sheet.Notes) { if (!n.Birth || !n.Live || n.Due is not { } d) continue; if (Now > d.Date.AddDays(15) && n.Every != Every.Once) { n.Later = null; n.Due = n.Repeat.Next(d, Now); Birthdays.Plan(n, Now, Early()); changed = true; } else if (replan) { Birthdays.Plan(n, Now, Early()); changed = true; } else if (n.Ahead is not null && Now >= d) { n.Ahead = null; if (n.Later <= Now) n.Later = null; changed = true; } } if (changed) Save();
    }
    public void Reopen(Note n) { n.Done = null; if (n.Due < Now) n.Due = n.Birth ? n.Repeat.Next(n.Due.Value, Now) : null; Birthdays.Plan(n, Now, Early()); n.Changed = Now; Save(); }
    public void PutOff(Note n, DateTime until) { n.Later = until; Save(); }
    /// <summary>What has lain in the bin for a month goes for good.</summary>
    public void Sweep() { var edge = Now.AddDays(-BinDays); if (sheet.Notes.RemoveAll(n => n.Binned < edge) > 0) Save(); }

    private DateTime swept; public void SweepDaily() { if (swept == Now.Date) return; swept = Now.Date; Sweep(); }

    // ---- looking for a note
    internal static string Key(string s) => s.ToLowerInvariant().Replace('ё', 'е');
    private string KeyOf(Note n) { if (keys.TryGetValue(n.Id, out var k) && ReferenceEquals(k.Text, n.Text) && k.Links == n.Links.Count) return k.Key; var s = Key(n.Text + "\n" + string.Join('\n', n.Links.Select(l => l.Name))); keys[n.Id] = (n.Text, n.Links.Count, s); return s; }
    /// <summary>Every word must be somewhere in the note.</summary>
    public bool Fits(Note n, string words) { if (words.Length == 0) return true; var k = KeyOf(n); foreach (var w in Key(words).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) if (!k.Contains(w, StringComparison.Ordinal)) return false; return true; }
    public static readonly string[] Shelves = ["Сегодня", "Скоро", "Приколотые", "Без даты", "Готово", "Дни рождения"]; private static double Order(int shelf) => shelf == 5 ? 1.5 : shelf;
    /// <summary>On which shelf of the box it lies: what is overdue belongs to today.</summary>
    public int Shelf(Note n) => n.Done is not null ? 4 : n.Rings is { } r ? r.Date <= Now.Date ? 0 : n.Birth ? 5 : 1 : n.Pinned ? 2 : 3;
    public List<(Note Note, int Shelf)> Find(string words, bool bin = false) => bin ? [.. sheet.Notes.Where(n => n.Binned is not null && Fits(n, words)).OrderByDescending(n => n.Binned).Select(n => (n, -1))]
        : [.. sheet.Notes.Where(n => n.Binned is null && Fits(n, words)).Select(n => (Note: n, Shelf: Shelf(n))).OrderBy(x => Order(x.Shelf)).ThenBy(x => x.Shelf < 2 ? x.Note.Rings!.Value.Ticks : x.Shelf == 5 ? x.Note.Due!.Value.Ticks : x.Shelf == 4 ? -x.Note.Done!.Value.Ticks : -x.Note.Changed.Ticks)];
    /// <summary>A note without a date that nobody has touched for two weeks: the rover finds it at the bottom of the box.</summary>
    public Note? Forgotten() { var edge = Now.AddDays(-14); return sheet.Notes.Where(n => n.Live && n.Due is null && !n.Pinned && n.Changed < edge && (n.Asked is null || n.Asked < edge)).MinBy(n => n.Changed); }

    /// <summary>All notes as plain text.</summary>
    public string Export()
    {
        var s = new StringBuilder(); int shelf = -1; var t = Now; s.Append("Заметки питомцев, ").Append(t.ToString("d MMMM yyyy", NoteDates.Ru)).Append("\n");
        foreach (var (n, on) in Find("")) { if (on != shelf) s.Append("\n=== ").Append(Shelves[shelf = on]).Append(" ===\n"); s.Append('\n'); if (n.Due is { } d) s.Append('[').Append(NoteDates.Say(d, t, n.Repeat, true)).Append(n.Born > 0 ? $", год рождения {n.Born}" : "").Append("]\n"); s.Append(string.Join('\n', n.Lines.Select(l => Note.IsItem(l) ? (l[0] == Note.Ticked ? "[x] " : "[ ] ") + Note.Plain(l) : l))).Append('\n'); foreach (var l in n.Links) s.Append(l.Name).Append(": ").Append(l.Target).Append('\n'); }
        return s.ToString().Replace("\n", Environment.NewLine);
    }
}

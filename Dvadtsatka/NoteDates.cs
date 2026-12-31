using System.Globalization;
using System.Text.RegularExpressions;
namespace Dvadtsatka;

/// <summary>What was found in the words of the person: when, how often, and where in the text it stands.</summary>
internal sealed record Found(DateTime At, Repeat Repeat, IReadOnlyList<(int Start, int Length)> Spans, /* a birthday: the year of birth if it was said */ int Born = 0, bool Birth = false);

/// <summary>Understands dates and times written in Russian the way people write them: "завтра в 10", "в пятницу вечером", "через полчаса", "по будням в 18:00", "15 января".</summary>
internal static partial class NoteDates
{
    public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    private const int Morning = 9, Noon = 14, Evening = 19, Night = 23;
    private readonly record struct Word(string S, int At, int Len) { public int End => At + Len; }
    [GeneratedRegex(@"\d{1,2}[./]\d{1,2}[./]\d{2,4}(?!\d)|\d{1,2}[:.]\d{2}(?![\d:]|\.\d)|\d+(?:-(?:го|е|ое|ого|му|ому))?|[а-яa-z]+|\S")] private static partial Regex Words();

    /// <summary>One phrase about time: what it says about the day, the hour and the row.</summary>
    private sealed class Phrase
    {
        public int From, To; public DateTime? Day; public bool Near, Exact; /* Exact: the moment itself, "in twenty minutes" */ public int? Hour; public int Minute, Part; /* 1 morning, 2 day, 3 evening, 4 night, 5 lunch */ public bool Clock; /* minutes were written: 3:00 is three at night */ public Repeat? Row; public DateTime? Moment; public DayOfWeek? Week; public bool Loose; /* "in 5": may be a number of something else */
        public bool HasDay => Day is not null || Week is not null || Moment is not null; public bool HasTime => Hour is not null || Part > 0 || Exact;
    }

    /// <summary>birthday: the card was opened for one, so a name and a day are enough.</summary>
    public static Found? Read(string text, DateTime now, bool birthday = false) => Birthdays.Read(text, now, birthday) ?? Moment(text, now);
    internal static Found? Moment(string text, DateTime now)
    {
        if (text.Length > 4000) text = text[..4000]; string low = text.ToLowerInvariant().Replace('ё', 'е'); if (low.Length != text.Length) return null;
        var w = Words().Matches(low).Select(m => new Word(m.Value, m.Index, m.Length)).ToArray(); var all = new List<Phrase>();
        for (int i = 0; i < w.Length; i++) if (Try(w, i, now) is { } p) { all.Add(p); i = p.To - 1; }
        all.RemoveAll(p => p.Loose && !p.HasDay && p.Row is null && !Lonely(w, p) && !all.Any(q => q != p && (q.HasDay || q.Row is not null) && !q.HasTime && Quantity(w, p) == 0)); if (all.Count == 0) return null;
        // "завтра позвонить в 10": the day here, the hour there
        var a = all[0]; Phrase? b = null; if (!a.Exact) b = all.Skip(1).FirstOrDefault(q => !q.Exact && (a.HasTime ? !q.HasTime && (q.HasDay && !a.HasDay || q.Row is not null && a.Row is null) : q.HasTime && !(q.HasDay && a.HasDay) && !(q.Row is not null && a.Row is not null)));
        if (Settle(a, b, now) is not { } r) return null; (int, int) Span(Phrase p) => (w[p.From].At, w[p.To - 1].End - w[p.From].At); return new(r.At, r.Row, b is null ? [Span(a)] : [Span(a), Span(b)]);
    }

    // ---------------------------------------------------------------- reading a phrase
    private static Phrase? Try(Word[] w, int i, DateTime now)
    {
        var p = new Phrase { From = i, To = i }; int n = i; bool any = false;
        while (n < w.Length)
        {
            int was = n; if (any && w[n].S == "," && n + 1 < w.Length) n++; if (Row(w, ref n, p, now) || Ahead(w, ref n, p, now) || Date(w, ref n, p, now) || Hour(w, ref n, p)) { any = true; p.To = n; if (p.Exact) break; continue; } n = was; break;
        }
        return any ? p : null;
    }
    private static string S(Word[] w, int i) => i < w.Length ? w[i].S : "";
    private static readonly Dictionary<string, int> Counts = new() { ["один"] = 1, ["одну"] = 1, ["одна"] = 1, ["два"] = 2, ["две"] = 2, ["пару"] = 2, ["три"] = 3, ["четыре"] = 4, ["пять"] = 5, ["шесть"] = 6, ["семь"] = 7, ["восемь"] = 8, ["девять"] = 9, ["десять"] = 10, ["одиннадцать"] = 11, ["двенадцать"] = 12, ["пятнадцать"] = 15, ["двадцать"] = 20, ["тридцать"] = 30, ["сорок"] = 40, ["пятьдесят"] = 50 };
    private static int? Count(string s) => int.TryParse(s, out int n) ? n : Counts.TryGetValue(s, out n) ? n : null;
    private static readonly string[] Months = ["январ", "феврал", "март", "апрел", "ма", "июн", "июл", "август", "сентябр", "октябр", "ноябр", "декабр"];
    private static int Month(string s) { for (int i = 0; i < 12; i++) if (s.StartsWith(Months[i]) && s.Length > Months[i].Length && s[Months[i].Length..] is "я" or "ь" or "а" or "е" or "й" && (i != 4 || s is "мая" or "май" or "мае")) return i + 1; return s is "март" or "август" ? s == "март" ? 3 : 8 : s switch { "янв" => 1, "фев" => 2, "мар" => 3, "апр" => 4, "июн" => 6, "июл" => 7, "авг" => 8, "сен" or "сент" => 9, "окт" => 10, "ноя" or "нояб" => 11, "дек" => 12, _ => 0 }; }
    /// <summary>A day of the week in any case. Short ones and the plain form are weak: they need company.</summary>
    private static DayOfWeek? Week(string s, out bool weak)
    {
        weak = false; switch (s) { case "пн": weak = true; return DayOfWeek.Monday; case "вт": weak = true; return DayOfWeek.Tuesday; case "ср": weak = true; return DayOfWeek.Wednesday; case "чт": weak = true; return DayOfWeek.Thursday; case "пт": weak = true; return DayOfWeek.Friday; case "сб": weak = true; return DayOfWeek.Saturday; case "вс": weak = true; return DayOfWeek.Sunday; }
        if (s is "понедельник" or "понедельника" or "понедельнику") return DayOfWeek.Monday; if (s is "вторник" or "вторника" or "вторнику") return DayOfWeek.Tuesday; if (s is "среда" or "среду" or "среды" or "среде") { weak = s != "среду"; return DayOfWeek.Wednesday; } if (s is "четверг" or "четверга" or "четвергу") return DayOfWeek.Thursday; if (s is "пятница" or "пятницу" or "пятницы" or "пятнице") return DayOfWeek.Friday; if (s is "суббота" or "субботу" or "субботы" or "субботе") return DayOfWeek.Saturday; if (s is "воскресенье" or "воскресенья" or "воскресенью") return DayOfWeek.Sunday; return null;
    }
    /// <summary>"По средам".</summary>
    private static int Weekly(string s) => s switch { "понедельникам" => 1, "вторникам" => 2, "средам" => 4, "четвергам" => 8, "пятницам" => 16, "субботам" => 32, "воскресеньям" => 64, "будням" or "будни" => Repeat.Work, "выходным" => Repeat.Rest, _ => 0 };
    private static Every Kind(string s) => s switch { "минуту" or "минуты" or "минут" or "мин" => Every.Minute, "час" or "часа" or "часов" or "ч" => Every.Hour, "день" or "дня" or "дней" or "дн" or "сутки" or "суток" => Every.Day, "неделю" or "недели" or "недель" or "нед" => Every.Week, "месяц" or "месяца" or "месяцев" or "мес" => Every.Month, "год" or "года" or "лет" => Every.Year, _ => Every.Once };

    /// <summary>How often: "каждый день", "по будням", "по вторникам и пятницам", "каждые 2 часа", "раз в месяц".</summary>
    private static bool Row(Word[] w, ref int i, Phrase p, DateTime now)
    {
        if (p.Row is not null) return false; string a = S(w, i), b = S(w, i + 1);
        switch (a) { case "ежедневно": p.Row = new(Every.Day); i++; return true; case "еженедельно": p.Row = new(Every.Week); i++; return true; case "ежемесячно": p.Row = new(Every.Month); i++; return true; case "ежегодно": p.Row = new(Every.Year); i++; return true; case "ежечасно": p.Row = new(Every.Hour); i++; return true; }
        if (a == "по" && b is "утрам" or "вечерам" or "ночам" && a == "по") { p.Row = new(Every.Day); p.Part = b[0] switch { 'у' => 1, 'в' => 3, _ => 4 }; i += 2; return true; }
        if (a == "по" && b == "рабочим" && S(w, i + 2) == "дням") { p.Row = new(Every.Week, 1, Repeat.Work); i += 3; return true; } if (a == "в" && b == "будни") { p.Row = new(Every.Week, 1, Repeat.Work); i += 2; return true; }
        if (a == "по" && Weekly(b) is > 0 and var m) { int n = i + 2; if (b == "выходным" && S(w, n) == "дням") n++; while (S(w, n) is "и" or "," && Weekly(S(w, n + 1)) is > 0 and var more) { m |= more; n += 2; } p.Row = new(Every.Week, 1, m); i = n; return true; }
        if (a == "раз" && b == "в" && Kind(S(w, i + 2)) is not Every.Once and var u) { p.Row = new(u); i += 3; return true; } if (a == "раз" && b == "в" && Count(S(w, i + 2)) is { } c && Kind(S(w, i + 3)) is not Every.Once and var u2 && c is > 0 and < 400) { p.Row = new(u2, c); i += 4; return true; }
        if (a is not ("каждый" or "каждую" or "каждое" or "каждые")) return false;
        if (b is "утро" or "вечер" or "ночь") { p.Row = new(Every.Day); p.Part = b[0] switch { 'у' => 1, 'в' => 3, _ => 4 }; i += 2; return true; } if (b is "будний" or "рабочий" && S(w, i + 2) == "день") { p.Row = new(Every.Week, 1, Repeat.Work); i += 3; return true; } if (b == "выходные") { p.Row = new(Every.Week, 1, Repeat.Rest); i += 2; return true; }
        if (Week(b, out _) is { } d) { int n = i + 2, mask = Repeat.Bit(d); while (S(w, n) is "и" or "," && Week(S(w, n + 1), out _) is { } more) { mask |= Repeat.Bit(more); n += 2; } p.Row = new(Every.Week, 1, mask); i = n; return true; }
        if (Kind(b) is not Every.Once and var k) { p.Row = new(k); i += 2; if (k == Every.Month && DayOfMonth(S(w, i)) is { } q && S(w, i + 1) is "числа" or "число") { p.Row = new(k, 1, 0, q); p.Day = Later(now, q); i += 2; } return true; }
        if (DayOfMonth(b) is { } dm && S(w, i + 2) is "число" or "числа") { p.Row = new(Every.Month, 1, 0, dm); p.Day = Later(now, dm); i += 3; return true; } if (Count(b) is { } c2 && c2 is > 0 and < 400 && Kind(S(w, i + 2)) is not Every.Once and var k2) { p.Row = new(k2, c2); i += 3; return true; }
        return false;
    }
    private static int? DayOfMonth(string s) => int.TryParse(s.Split('-')[0], out int n) && n is >= 1 and <= 31 ? n : null;
    private static DateTime Later(DateTime now, int day) { for (int k = 0; ; k++) { var m = new DateTime(now.Year, now.Month, 1).AddMonths(k); var d = m.AddDays(Math.Min(day, DateTime.DaysInMonth(m.Year, m.Month)) - 1); if (d >= now.Date) return d; } }

    /// <summary>"Через 20 минут", "через полтора часа", "через неделю", "через 1 час 30 минут".</summary>
    private static bool Ahead(Word[] w, ref int i, Phrase p, DateTime now)
    {
        if (S(w, i) != "через" || p.HasDay || p.Hour is not null) return false; int n = i + 1; string a = S(w, n);
        if (a == "полчаса") { p.Moment = now.AddMinutes(30); p.Exact = true; i = n + 1; return true; } if (a == "полгода") { p.Moment = now.AddMonths(6); i = n + 1; return true; } if (a == "полтора" && S(w, n + 1) == "часа") { p.Moment = now.AddMinutes(90); p.Exact = true; i = n + 2; return true; }
        int c = 1; if (Kind(a) == Every.Once) { if (Count(a) is not { } k || k is < 1 or > 1000) return false; c = k; n++; if (S(w, n) is "-" or "–" && Count(S(w, n + 1)) is { }) return false; } var u = Kind(S(w, n)); if (u == Every.Once) return false; n++; bool half = u == Every.Hour && S(w, n) == "с" && S(w, n + 1) == "половиной"; if (half) n += 2;
        try { p.Moment = u switch { Every.Minute => now.AddMinutes(c), Every.Hour => now.AddHours(c + (half ? .5 : 0)), Every.Day => now.AddDays(c), Every.Week => now.AddDays(7 * c), Every.Month => now.AddMonths(c), _ => now.AddYears(c) }; } catch (ArgumentOutOfRangeException) { return false; }
        if (u == Every.Hour) { int m = n; if (S(w, m) == "и") m++; if (Count(S(w, m)) is { } min && min is > 0 and < 60 && Kind(S(w, m + 1)) == Every.Minute) { p.Moment = p.Moment.Value.AddMinutes(min); n = m + 2; } } p.Exact = u is Every.Minute or Every.Hour; i = n; return true;
    }

    /// <summary>The day: "завтра", "в эту пятницу", "15 января", "31.12", "15 числа", "на выходных".</summary>
    private static bool Date(Word[] w, ref int i, Phrase p, DateTime now)
    {
        if (p.HasDay && !(p.Row is not null && p.Day is null)) return false; int n = i; string a = S(w, n); bool lead = a is "в" or "во" or "на" or "к" or "ко" or "до" or "с" or "со"; string pre = a; if (lead) a = S(w, ++n); var today = now.Date;
        switch (a) { case "сегодня": p.Day = today; p.Near = true; i = n + 1; return true; case "завтра": p.Day = today.AddDays(1); i = n + 1; return true; case "послезавтра": p.Day = today.AddDays(2); i = n + 1; return true; }
        if (a is "выходных" or "выходные" && pre is "в" or "на") { if (a is not ("выходных" or "выходные")) return false; int sat = ((int)DayOfWeek.Saturday - (int)today.DayOfWeek + 7) % 7; p.Day = today.DayOfWeek == DayOfWeek.Sunday ? today.AddDays(6) : today.AddDays(sat); i = n + 1; return true; }
        int step = a is "следующий" or "следующую" or "следующее" or "следующей" or "следующем" ? 1 : a is "этот" or "эту" or "это" or "этой" or "ближайший" or "ближайшую" or "ближайшее" ? 0 : -1; string b = step >= 0 ? S(w, n + 1) : a; int m = step >= 0 ? n + 1 : n; var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        if (step == 1 && b == "неделе") { p.Day = monday.AddDays(7); i = m + 1; return true; } if (step == 1 && b is "месяце") { p.Day = new DateTime(today.Year, today.Month, 1).AddMonths(1); i = m + 1; return true; }
        if (Week(b, out bool weak) is { } d)
        {
            bool company = Clocky(S(w, m + 1)) || S(w, m + 1) is "в" && Clocky(S(w, m + 2)) || S(w, m + 1) is "утром" or "вечером" or "днем"; if (step < 0 && !lead && !company || weak && step < 0 && !(pre is "в" or "во" or "к" or "до" or "на" && lead) && !company) return false;
            if (step == 1) { p.Day = monday.AddDays(7 + ((int)d + 6) % 7); if (S(w, m + 1) == "" || true) i = m + 1; return true; }
            p.Week = d; i = m + 1; if (S(w, i) == "на" && S(w, i + 1) == "следующей" && S(w, i + 2) == "неделе") { p.Week = null; p.Day = monday.AddDays(7 + ((int)d + 6) % 7); i += 3; } return true;
        }
        if (step >= 0) return false; if (a == "конце" && S(w, n + 1) is "месяца" && pre == "в") { p.Day = new DateTime(today.Year, today.Month, 1).AddMonths(1).AddDays(-1); i = n + 2; return true; }
        // ---- by the calendar
        var parts = a.Split('.', '/'); if (parts.Length is 2 or 3 && parts.All(x => x.Length > 0 && x.All(char.IsDigit)))
        {
            int dd = int.Parse(parts[0]), mm = int.Parse(parts[1]); if (mm is < 1 or > 12 || parts[1].Length != 2 && parts.Length == 2) return false; if (parts.Length == 2 && (pre == "в" && lead || Unity(S(w, n + 1)) || dd < 10 && parts[0].Length == 1 && !Clocky(S(w, n + 1)) && S(w, n + 1) != "в" && !lead || a.Contains('/'))) return false;
            int? yy = parts.Length == 3 ? int.Parse(parts[2]) : null; if (yy < 100) yy += 2000; if (Make(now, dd, mm, yy) is not { } day) return false; p.Day = day; i = n + 1; return true;
        }
        if (DayOfMonth(a) is { } q)
        {
            if (Month(S(w, n + 1)) is > 0 and var mon) { int e = n + 2; int? year = null; if (int.TryParse(S(w, e), out int y) && y is >= 2000 and < 2200) { year = y; e++; if (S(w, e) is "года" or "г") { e++; if (S(w, e) == ".") e++; } } if (Make(now, q, mon, year) is not { } day) return false; p.Day = day; i = e; return true; }
            if (S(w, n + 1) == "числа") { p.Day = Later(now, q); i = n + 2; return true; }
        }
        return false;
    }
    private static DateTime? Make(DateTime now, int d, int m, int? y) { if (y is { } yy) return yy is >= 1 and < 9000 && d >= 1 && d <= DateTime.DaysInMonth(yy, m) ? new DateTime(yy, m, d) : null; for (int k = 0; k < 9; k++) { int q = now.Year + k; if (d >= 1 && d <= DateTime.DaysInMonth(q, m) && new DateTime(q, m, d) >= now.Date) return new DateTime(q, m, d); } return null; }
    private static bool Clocky(string s) => s.Length > 0 && char.IsDigit(s[0]) && (s.Contains(':') || s.Contains('.')) && Time(s) is not null; private static bool Unity(string s) => s is "кг" or "г" or "гр" or "л" or "мл" or "м" or "см" or "мм" or "км" or "руб" or "рублей" or "р" or "₽" or "$" or "€" or "%" or "шт" or "гб" or "мб" or "дюйма" or "дюймов" or "литра" or "метра";
    private static (int H, int M)? Time(string s) { var x = s.Split(':', '.'); return x.Length == 2 && int.TryParse(x[0], out int h) && int.TryParse(x[1], out int m) && h < 24 && m < 60 && x[1].Length == 2 ? (h, m) : null; }

    /// <summary>The hour: "в 10", "в 18:30", "в 7 вечера", "утром", "в полдень", "в половине восьмого", "без пятнадцати девять".</summary>
    private static bool Hour(Word[] w, ref int i, Phrase p)
    {
        int n = i; string a = S(w, n);
        if (p.Part == 0) { int part = a switch { "утром" or "утречком" => 1, "днем" => 2, "вечером" or "вечерком" => 3, "ночью" => 4, _ => 0 }, e = n + 1; if (part == 0 && a == "с" && S(w, n + 1) == "утра") (part, e) = (1, n + 2); if (part == 0 && a is "в" or "на" && S(w, n + 1) == "обед") { if (a is "в" or "на") (part, e) = (5, n + 2); } if (part == 0 && a == "после" && S(w, n + 1) == "обеда") (part, e) = (2, n + 2); if (part > 0) { p.Part = part; i = e; if (p.Hour is { } h0 && !p.Clock) p.Hour = Turn(h0, part); return true; } }
        if (p.Hour is not null) return false; bool to = a is "в" or "к" or "до" or "с" or "на"; string pre = a; if (to) a = S(w, ++n); else if (a == "ровно" && S(w, n + 1) == "в") { pre = "в"; to = true; n += 2; a = S(w, n); }
        if (pre is "в" or "к" or "до" && a is "полдень" or "полудню" or "полудня") { p.Hour = 12; p.Clock = true; i = n + 1; return true; } if (pre is "в" or "к" or "до" && a is "полночь" or "полуночи") { p.Hour = 0; p.Clock = true; p.Loose = false; i = n + 1; return true; }
        int[] none = []; string[] order = ["первого", "второго", "третьего", "четвертого", "пятого", "шестого", "седьмого", "восьмого", "девятого", "десятого", "одиннадцатого", "двенадцатого"]; if (a == "половине" && Array.IndexOf(order, S(w, n + 1)) is >= 0 and var o) { p.Hour = (o + 11) % 12 is 0 && o == 0 ? 12 : o; if (o == 0) p.Hour = 12; p.Minute = 30; i = n + 2; AfterHour(w, ref i, p); return true; } if (a.StartsWith("пол") && Array.IndexOf(order, a[3..]) is >= 0 and var o2) { p.Hour = o2 == 0 ? 12 : o2; p.Minute = 30; i = n + 1; AfterHour(w, ref i, p); return true; }
        if (!to && a == "без") { int min = S(w, n + 1) switch { "четверти" => 15, "пятнадцати" => 15, "десяти" => 10, "пяти" => 5, "двадцати" => 20, var x => int.TryParse(x, out int q) && q is > 0 and < 30 ? q : 0 }; int e = n + 2; if (S(w, e) == "минут") e++; if (min > 0 && Count(S(w, e)) is { } h1 && h1 is >= 1 and <= 24) { p.Hour = h1 - 1; p.Minute = 60 - min; i = e + 1; AfterHour(w, ref i, p); return true; } return false; }
        if (a.Contains(':') || a.Contains('.') && pre is "в" or "к" or "до" && to) { if (Time(a) is not { } t || Unity(S(w, n + 1))) return false; p.Hour = t.H; p.Minute = t.M; p.Clock = true; i = n + 1; AfterHour(w, ref i, p); return true; }
        if (a.Contains('.') && p.HasDay && Time(a) is { } t2 && !Unity(S(w, n + 1))) { p.Hour = t2.H; p.Minute = t2.M; p.Clock = true; i = n + 1; return true; }
        if (pre == "в" && a == "час") { p.Hour = 1; i = n + 1; AfterHour(w, ref i, p); if (p.Part == 0) p.Hour = 13; return true; }
        if (!to) { if (Count(a) is { } h2 && h2 is >= 0 and <= 24 && S(w, n + 1) is "утра" or "вечера" or "ночи") { if (Count(a) is not { } h3 || h3 > 24) return false; p.Hour = h3 % 24; i = n + 1; AfterHour(w, ref i, p); return true; } return false; }
        if (Count(a) is not { } h || h is < 0 or > 24 || pre is "на" or "с" && S(w, n + 1) is not ("утра" or "вечера" or "часов" or "дня" or "ночи")) return false; if (a.Contains('-')) return false; string after = S(w, n + 1); if (pre is "до" or "к" && after is not ("утра" or "вечера" or "часам" or "часов" or "дня" or "ночи")) return false;
        if (Month(after) > 0 || after == "числа" || Unity(after)) return false; p.Hour = h % 24; i = n + 1; bool sure = after is "часов" or "часа" or "час" or "часам" or "ч" or "утра" or "вечера" or "дня" or "ночи"; if (sure) AfterHour(w, ref i, p); else if (!p.HasDay && p.Row is null && p.Part == 0) p.Loose = true; return true;
    }
    /// <summary>"... часов утра", "... вечера"; "в 10 часов 30 минут".</summary>
    private static void AfterHour(Word[] w, ref int i, Phrase p)
    {
        if (S(w, i) is "часов" or "часа" or "час" or "часам" or "ч") { i++; if (S(w, i) == "." && S(w, i + 1) is "утра" or "вечера") i++; if (p.Minute == 0 && Count(S(w, i)) is { } m && m is > 0 and < 60 && S(w, i + 1) is "минут" or "минуты" or "мин") { if (Count(S(w, i)) is { } mm) p.Minute = mm; i += 2; } }
        int part = S(w, i) switch { "утра" => 1, "дня" => 2, "вечера" => 3, "ночи" => 4, _ => 0 }; if (part == 0) { if (p.Part > 0 && !p.Clock && p.Hour is { } h0) p.Hour = Turn(h0, p.Part); return; } i++; p.Part = part; if (p.Hour is { } h) p.Hour = Turn(h, part);
    }
    private static int Turn(int h, int part) => part switch { 1 => h == 12 ? 0 : h, 2 or 5 => h is >= 1 and <= 6 ? h + 12 : h, 3 => h is >= 1 and <= 11 ? h + 12 : h, 4 => h == 12 ? 0 : h is >= 9 and <= 11 ? h + 12 : h, _ => h };
    /// <summary>"В 5 магазинах", "в 3 раза": the number belongs to the next word.</summary>
    private static int Quantity(Word[] w, Phrase p) { string s = S(w, p.To); return s.Length > 0 && char.IsLetter(s[0]) && (s is "раз" or "раза" or "дома" or "лет" || s.EndsWith("ах") || s.EndsWith("ях") || s.EndsWith("ом") && s.Length > 3 || s.EndsWith("ой") || s.EndsWith("ей") || s.EndsWith("классе") || s.EndsWith("доме") || s.EndsWith("школе") || s.EndsWith("этаже") || s.EndsWith("кабинете") || s.EndsWith("подъезде") || s.EndsWith("комнате") || s.EndsWith("квартире") || s.EndsWith("палате") || s.EndsWith("аудитории") || Unity(s) || Kind(s) != Every.Once) ? 1 : 0; }
    private static bool Lonely(Word[] w, Phrase p) => Quantity(w, p) == 0;

    // ---------------------------------------------------------------- from words to a moment
    private static (DateTime At, Repeat Row)? Settle(Phrase a, Phrase? b, DateTime now)
    {
        if (a.Exact) return (Round(a.Moment!.Value), new(Every.Once)); DateTime? day = a.Day ?? b?.Day ?? (a.Moment ?? b?.Moment)?.Date; var week = a.Week ?? b?.Week; var row = a.Row ?? b?.Row; int part = a.Part > 0 ? a.Part : b?.Part ?? 0; var t = a.Hour is not null ? a : b?.Hour is not null ? b : null; int? hour = t?.Hour; int minute = t?.Minute ?? 0; bool clock = t?.Clock ?? false;
        if (hour is { } h0 && !clock && part > 0) hour = Turn(h0, part); bool said = hour is not null || part > 0; if (!said && row is { Unit: Every.Minute or Every.Hour }) return (Round(row.Value.Unit == Every.Minute ? now.AddMinutes(row.Value.Step) : now.AddHours(row.Value.Step)), row.Value);
        int H() => hour ?? part switch { 1 => Morning, 2 => Noon, 3 => Evening, 4 => Night, 5 => 13, _ => Morning }; DateTime On(DateTime d) => d.Date.AddHours(H()).AddMinutes(minute); bool vague = hour is >= 1 and <= 11 && !clock && part == 0; if (vague && (day is not null || week is not null || row is not null) && hour <= 5) hour += 12; // "завтра в 3" is the afternoon
        if (row is { } r)
        {
            var from = day ?? now.Date; if (week is { } wd && r.Unit == Every.Week && r.Days == 0) r = r with { Days = Repeat.Bit(wd) }; var first = On(from); if (r.Unit is Every.Month or Every.Year && r.Day == 0) r = r with { Day = from.Day }; if (r.Unit == Every.Week && r.Days == 0) r = r with { Days = Repeat.Bit(from.DayOfWeek) };
            if (r.Unit == Every.Week) { for (int k = 0; k < 8 && ((r.Days & Repeat.Bit(first.DayOfWeek)) == 0 || first <= now); k++) first = first.AddDays(1); } else if (first <= now) first = (r with { Step = r.Unit is Every.Day ? 1 : r.Step }).Next(first, now); return (first, r);
        }
        if (day is null && week is { } w) { int d = ((int)w - (int)now.DayOfWeek + 7) % 7; var x = On(now.Date.AddDays(d)); if (x <= now) x = x.AddDays(7); return (x, new(Every.Once)); }
        if (day is { } dd)
        {
            var x = On(dd); if (x > now) return (x, new(Every.Once)); if (dd.Date > now.Date) return (x, new(Every.Once)); if (vague && hour <= 11 && On(dd).AddHours(12) > now) return (On(dd).AddHours(12), new(Every.Once)); if (dd.Date < now.Date) return null; // "сегодня" without an hour, or with one that is over: in an hour, but still today
            if (said && hour is not null) return null; var soon = now.AddHours(1); soon = new DateTime(soon.Year, soon.Month, soon.Day, soon.Hour, 0, 0); return (soon.Date == now.Date && soon > now ? soon : now.Date.AddHours(23).AddMinutes(30) > now ? now.Date.AddHours(23).AddMinutes(30) : now.AddMinutes(10), new(Every.Once));
        }
        if (!said) return null; var at = On(now); if (at <= now && vague && at.AddHours(12) > now) at = at.AddHours(12); while (at <= now) at = at.AddDays(1); return (at, new(Every.Once));
    }
    /// <summary>"In a minute" is a minute, to the second.</summary>
    private static DateTime Round(DateTime t) => new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, t.Second).AddSeconds(t.Ticks % TimeSpan.TicksPerSecond > 0 ? 1 : 0);

    /// <summary>The text without the words about time: "завтра в 10 позвонить в банк" is "Позвонить в банк".</summary>
    public static string Without(string text, Found f)
    {
        string s = text; foreach (var (start, length) in f.Spans.OrderByDescending(x => x.Start))
        {
            int a = start, z = start + length; while (a > 0 && s[a - 1] is ' ' or ',' or '—' or '-' or ':' && a > 0) { if (s[a - 1] == '-' && (a == 1 || s[a - 2] == '\n')) break; a--; } while (z < s.Length && s[z] is ' ' or ',' or ':' or '—' or '–' or '-' && z < s.Length) z++; bool begin = a == 0 || s[a - 1] == '\n' || s[a - 1] is Note.Open or Note.Ticked, end = z >= s.Length || s[z] is '\n' or '.' or '!' or '?' or ';' or ')'; string glue = begin && a > 0 && s[a - 1] is Note.Open or Note.Ticked ? " " : begin || end ? "" : " "; s = s[..a] + glue + s[z..];
        }
        s = Remind().Replace(s, ""); s = s.Trim(' '); if (!s.Any(char.IsLetterOrDigit)) return text.Trim(); if (s[0] is >= 'а' and <= 'я' or 'ё') s = char.ToUpper(s[0], Ru) + s[1..]; return s;
    }
    [GeneratedRegex(@"^\s*(?:напомни(?:те|ть)?(?:\s+мне)?|напоминание)(?=\s|:|,|$)\s*[:,]?\s*", RegexOptions.IgnoreCase)] private static partial Regex Remind();

    // ---------------------------------------------------------------- from a moment to words
    /// <summary>Short and in human words: "завтра, 10:00", "по будням, 18:00".</summary>
    public static string Say(DateTime at, DateTime now, Repeat r = default, bool full = false)
    {
        string t = at.ToString("H:mm", Ru); if (r.Unit != Every.Once) return Often(r, at) + (r.Unit is Every.Minute or Every.Hour ? "" : ", " + t); int d = (int)(at.Date - now.Date).TotalDays; string day = full ? at.ToString("d MMMM yyyy", Ru) : d switch { 0 => "сегодня", 1 => "завтра", -1 => "вчера", > 1 and < 7 => at.ToString("ddd", Ru) + ", " + at.ToString("d MMMM", Ru), _ => at.ToString(at.Year == now.Year || d is > 0 and < 120 ? "d MMMM" : "d MMMM yyyy", Ru) }; return day + ", " + t;
    }
    public static string Often(Repeat r, DateTime at)
    {
        string N(string one, string few, string many) => r.Step + " " + Plural(r.Step, one, few, many); switch (r.Unit)
        {
            case Every.Minute: return r.Step == 1 ? "каждую минуту" : Plural(r.Step, "каждую ", "каждые ", "каждые ") + N("минуту", "минуты", "минут"); case Every.Hour: return r.Step == 1 ? "каждый час" : Plural(r.Step, "каждый ", "каждые ", "каждые ") + N("час", "часа", "часов"); case Every.Day: return r.Step == 1 ? "каждый день" : Plural(r.Step, "каждый ", "каждые ", "каждые ") + N("день", "дня", "дней");
            case Every.Week: int m = r.Days == 0 ? Repeat.Bit(at.DayOfWeek) : r.Days; if (r.Step > 1) return Plural(r.Step, "каждую ", "каждые ", "каждые ") + N("неделю", "недели", "недель"); if (m == Repeat.All) return "каждый день"; if (m == Repeat.Work) return "по будням"; if (m == Repeat.Rest) return "по выходным"; string[] full = ["понедельникам", "вторникам", "средам", "четвергам", "пятницам", "субботам", "воскресеньям"], few = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"]; var on = Enumerable.Range(0, 7).Where(i => (m & 1 << i) != 0).ToArray(); return on.Length == 1 ? "по " + full[on[0]] : string.Join(", ", on.Select(i => few[i]));
            case Every.Month: return r.Step == 1 ? $"каждый месяц, {(r.Day == 0 ? at.Day : r.Day)}-го" : Plural(r.Step, "каждый ", "каждые ", "каждые ") + N("месяц", "месяца", "месяцев"); case Every.Year: return r.Step == 1 ? "каждый год, " + at.ToString("d MMMM", Ru) : Plural(r.Step, "каждый ", "каждые ", "каждые ") + N("год", "года", "лет"); default: return "";
        }
    }
    public static string Plural(int n, string one, string few, string many) { int d = n % 10, h = n % 100; return d == 1 && h != 11 ? one : d is >= 2 and <= 4 && h is < 12 or > 14 ? d is >= 2 and <= 4 ? few : many : many; }
}

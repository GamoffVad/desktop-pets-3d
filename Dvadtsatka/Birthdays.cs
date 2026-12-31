using System.Text.RegularExpressions;
namespace Dvadtsatka;

/// <summary>
/// Birthdays are notes that come back every year. The words of the person tell whose it is, the day and, if it is there, the year of birth: "у Маши день рождения 14 марта 1990".
/// A week and a day before the rover reminds, so that there is time for a present; on the day itself the pets give a little party.
/// </summary>
internal static partial class Birthdays
{
    private const string Named = "января|февраля|марта|апреля|мая|июня|июля|августа|сентября|октября|ноября|декабря"; private static readonly string[] Months = Named.Split('|');
    [GeneratedRegex(@"(?<![а-яa-z])(?:день\s*рожд[её]н(?:ия|ья|ие|ье)|днюха|др(?![а-яa-z.])|д\.\s?р\.?(?![а-яa-z])|родил(?:ся|ась|ись)(?![а-яa-z]))", RegexOptions.IgnoreCase)] private static partial Regex Word();
    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})(?:-?го)?\s+(?<m>" + Named + @")(?:\s+(?<y>\d{4})(?!\d)(?:\s*(?:года|год|г\.\s?р\.|г\.|г(?![а-я])))?)?|(?<![\d.])(?<d>\d{1,2})[./](?<n>\d{1,2})(?:[./](?<y>\d{4}|\d{2}))?(?![\d]|[./]\d)", RegexOptions.IgnoreCase)] private static partial Regex Day();
    [GeneratedRegex(@"(?:(?:исполн\w*|будет|стукнет|уже)\s+)?(?<!\d)(?<a>\d{1,3})\s*(?:лет|год|года|годик|годика)(?![а-я])|(?:исполн\w*|стукнет)\s+(?<a>\d{1,3})(?!\d)", RegexOptions.IgnoreCase)] private static partial Regex Years();
    [GeneratedRegex(@"(?<![\d.:])(?:в\s+)(?<h>\d{1,2}):(?<q>\d{2})(?!\d)", RegexOptions.IgnoreCase)] private static partial Regex Clock();
    [GeneratedRegex(@"^\s*(?:запомни(?:те|ть)?|запиши(?:те)?|напомни(?:те|ть)?(?:\s+мне)?|напоминание)(?:\s*,?\s*что)?(?=[\s:,])[\s:,]*", RegexOptions.IgnoreCase)] private static partial Regex Remind();

    /// <summary>What the words say about a birthday; null when they are about something else. sure: the person has opened a card for a birthday, so a name and a day are enough.</summary>
    public static Found? Read(string text, DateTime now, bool sure = false)
    {
        if (text.Length > 600) return null; var word = Word().Match(text); if (!word.Success && !sure) return null; if (word.Success && !sure && !Stands(text, word)) return null;
        var spans = new List<(int, int)>(); DateTime? at = null; int born = 0, day = 0; bool birth = word.Success && word.Value.StartsWith("родил", StringComparison.OrdinalIgnoreCase);
        foreach (Match m in Day().Matches(text))
        {
            int d = int.Parse(m.Groups["d"].Value), n = m.Groups["n"].Success ? int.Parse(m.Groups["n"].Value) : Array.FindIndex(Months, x => x == m.Groups["m"].Value.ToLowerInvariant()) + 1; if (n is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(2000, n)) continue;
            if (m.Groups["y"].Success) { int y = int.Parse(m.Groups["y"].Value); if (y < 100) y += y > now.Year % 100 ? 1900 : 2000; if (y < now.Year - 130 || y > now.Year + 1 || d > DateTime.DaysInMonth(y, n)) continue; if (new DateTime(y, n, d) <= now.Date && (y < now.Year || birth)) born = y; }
            at = Next(now, n, d); day = d; spans.Add((m.Index, m.Length)); break;
        }
        if (at is null)
        {   // "завтра", "в субботу", "через неделю"
            if (birth && !sure || NoteDates.Moment(text, now) is not { } f || f.Repeat.Unit is Every.Minute or Every.Hour or Every.Day or Every.Week or Every.Month) return null; at = f.At.Date; day = f.At.Day; spans.AddRange(f.Spans);
        }
        var hour = Clock().Match(text); var time = new TimeSpan(9, 0, 0); if (hour.Success && int.Parse(hour.Groups["h"].Value) < 24 && int.Parse(hour.Groups["q"].Value) < 60) { time = new(int.Parse(hour.Groups["h"].Value), int.Parse(hour.Groups["q"].Value), 0); if (!spans.Any(s => s.Item1 < hour.Index + hour.Length && hour.Index < s.Item1 + s.Item2)) spans.Add((hour.Index, hour.Length)); }
        var old = Years().Match(text); if (old.Success && int.Parse(old.Groups["a"].Value) is > 0 and <= 130 and var age && !spans.Any(s => s.Item1 < old.Index + old.Length && old.Index < s.Item1 + s.Item2)) { if (born == 0) born = at.Value.Year - age; spans.Add((old.Index, old.Length)); }
        return new(at.Value + time, new(Every.Year, 1, 0, day), spans, born, true);
    }
    /// <summary>Is the birthday itself meant? "Купить торт на день рождения" and "отметить день рождения" are things to do.</summary>
    private static bool Stands(string text, Match w)
    {
        string before = text[..w.Index].ToLowerInvariant().Replace('ё', 'е').TrimEnd(); var l = Split(before); if (l.Length == 0) return true; string last = l[^1]; if (last is "на" or "к" or "ко" or "в" or "до" or "после" or "перед" or "про" or "под" or "с" or "о" or "об" or "для" or "и" or "от") return false;
        if (Array.IndexOf(l, "у") >= 0) return true; return !l.Any(x => x.Length > 3 && (x.EndsWith("ть") || x.EndsWith("ться") || x.EndsWith("ти") || x.EndsWith("чь")) && x is not ("мать" or "зять" or "тесть" or "гость") || x is "купи" or "поздравь" or "отметь");
    }
    private static string[] Split(string s) => s.Split(new[] { ' ', '\n', '\t', ',', ':', ';', '(', ')', '—', '–', '!', '?', '.', '"', '«', '»' }, StringSplitOptions.RemoveEmptyEntries);
    /// <summary>The next one, today counts. Whoever was born on the 29th of February has it on the 28th in a common year.</summary>
    private static DateTime Next(DateTime now, int month, int day) { for (int y = now.Year; ; y++) { var d = new DateTime(y, month, Math.Min(day, DateTime.DaysInMonth(y, month))); if (d >= now.Date) return d; } }

    // ---------------------------------------------------------------- whose it is
    /// <summary>Only the name, as one would call the person: "У Маши день рождения" gives "Маша". Empty: nobody is named, or it is the one who writes.</summary>
    public static string Person(string text)
    {
        text = Note.Plain(text.Split('\n')[0]); var w = Word().Match(text); string side = w.Success ? text[..w.Index] : text, rest = w.Success ? text[(w.Index + w.Length)..] : ""; side = Remind().Replace(side, ""); var l = Words(side); bool had = false, of = false;
        int u = Array.FindIndex(l, x => x is "у" or "У"); if (u >= 0) { l = [.. l.Skip(u + 1)]; had = of = true; } if (l.Length == 0) { l = Words(rest); of = rest.TrimStart() is not [':' or '-' or '—' or '–', ..]; had = false; if (l.Length > 1 && (l[0] == "у" || l[0] == "У")) { l = [.. l.Skip(1)]; had = of = true; } } if (l.Length > 0 && l[0].ToLowerInvariant() is "мой" or "моё" or "мое" or "меня" or "я" or "себя" && l.Length == 1) return "";
        l = [.. l.Where(x => x.ToLowerInvariant() is not ("моей" or "моего" or "моих" or "нашей" or "нашего" or "мой" or "моя" or "наш" or "наша" or "сегодня" or "завтра" or "это" or "будет" or "скоро"))]; if (l.Length is 0 or > 5) return "";
        string s = string.Join(" ", l.Select((x, i) => of ? Called(x, had, l.Length > 1 && i > 0 && char.IsUpper(x[0])) : x)); return s.Length > 28 ? "" : char.ToUpper(s[0], NoteDates.Ru) + s[1..];
    }
    private static string[] Words(string s) => [.. s.Split(new[] { ' ', '\n', '\t', ',', ':', ';', '(', ')', '—', '–', '!', '?', '.', '"', '«', '»' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Any(char.IsLetterOrDigit))];
    /// <summary>Is it the birthday of the one who writes?</summary>
    public static bool Mine(string text) { var l = Split(text.Split('\n')[0].ToLowerInvariant().Replace('ё', 'е')); int u = Array.IndexOf(l, "у"); return u >= 0 && u + 1 < l.Length && l[u + 1] == "меня" || l.Length > 1 && l[0] == "мой" && l[1] is "день" or "др" || l.Length > 0 && l[0] == "я"; }

    private static readonly Dictionary<string, string> Known = new()
    {
        ["мамы"] = "мама", ["папы"] = "папа", ["отца"] = "отец", ["матери"] = "мать", ["дочери"] = "дочь", ["дочки"] = "дочка", ["сына"] = "сын", ["брата"] = "брат", ["сестры"] = "сестра", ["мужа"] = "муж", ["жены"] = "жена", ["друга"] = "друг", ["подруги"] = "подруга", ["бабушки"] = "бабушка", ["дедушки"] = "дедушка", ["деда"] = "дед", ["тёти"] = "тётя", ["тети"] = "тётя", ["дяди"] = "дядя", ["племянника"] = "племянник", ["племянницы"] = "племянница", ["внука"] = "внук", ["внучки"] = "внучка", ["тёщи"] = "тёща", ["тещи"] = "тёща", ["тестя"] = "тесть", ["зятя"] = "зять", ["свекрови"] = "свекровь", ["свёкра"] = "свёкор", ["крестницы"] = "крестница", ["крестника"] = "крестник", ["начальника"] = "начальник", ["шефа"] = "шеф", ["коллеги"] = "коллега", ["ребёнка"] = "ребёнок", ["ребенка"] = "ребёнок", ["кота"] = "кот", ["кошки"] = "кошка", ["собаки"] = "собака", ["пса"] = "пёс",
        ["павла"] = "павел", ["петра"] = "пётр", ["льва"] = "лев", ["любови"] = "любовь", ["ильи"] = "илья", ["софьи"] = "софья", ["натальи"] = "наталья", ["дарьи"] = "дарья", ["марьи"] = "марья", ["марины"] = "марина", ["нинели"] = "нинель", ["адели"] = "адель", ["рашели"] = "рашель", ["эсфири"] = "эсфирь", ["юдифи"] = "юдифь",
    };
    /// <summary>Men whose names end in a consonant: "Ивана" may be nobody but Ivan, "Саша" is Sasha already.</summary>
    private static readonly HashSet<string> Men = [.. ("александр алексей альберт анатолий андрей антон арсен арсений артём артем артур аркадий богдан борис вадим валентин валерий василий виктор виталий владимир владислав влад вячеслав геннадий георгий герман глеб григорий давид даниил данил данила демьян денис дмитрий евгений егор ефим захар иван игнат игорь илья кирилл константин лев леонид макар максим марат марк матвей мирон мирослав михаил назар олег павел пётр петр платон прохор радик рамиль ренат ринат роберт родион роман рустам руслан савелий святослав семён семен сергей станислав стас степан тимофей тимур тихон фёдор федор филипп эдуард эльдар эмиль эрик юрий яков ян ярослав").Split(' ')];
    /// <summary>From "у Маши", "день рождения Ивана" to the name itself. sure: these words stand in the genitive without a doubt.</summary>
    private static string Called(string s, bool sure, bool family)
    {
        string low = s.ToLowerInvariant(); string As(string x) => char.IsUpper(s[0]) ? char.ToUpper(x[0], NoteDates.Ru) + x[1..] : x; if (Known.TryGetValue(low, out var k)) return As(k); if (s.Length < 3 || !Regex.IsMatch(low, "^[а-яё-]+$")) return s; string stem = s[..^1], one = low[..^1]; char last = low[^1], prev = low[^2];
        if (family)
        {   // surnames and fathers' names: "Ивановой", "Иванова", "Петровны", "Петровича", "Чеховской"
            if (low.EndsWith("овой") || low.EndsWith("евой") || low.EndsWith("ёвой") || low.EndsWith("иной") || low.EndsWith("ыной")) return s[..^2] + "а"; if (low.EndsWith("ской") || low.EndsWith("цкой")) return s[..^2] + "ая"; if (low.EndsWith("ского") || low.EndsWith("цкого")) return s[..^3] + "ий"; if (low.EndsWith("ича") || (low.EndsWith("ова") || low.EndsWith("ева") || low.EndsWith("ёва") || low.EndsWith("ина")) && sure) return stem;
        }
        switch (last)
        {
            case 'ы': return stem + "а";
            case 'и': return prev is 'ш' or 'ж' or 'ч' or 'щ' or 'г' or 'к' or 'х' ? stem + "а" : stem + "я"; // Маши, Ольги; Пети, Марии, Софьи
            case 'а': return Men.Contains(one) || sure ? stem : s;
            case 'я': if (Men.Contains(one + "й")) return stem + "й"; if (Men.Contains(one + "ь")) return stem + "ь"; return !sure ? s : prev is 'а' or 'е' or 'и' or 'о' or 'у' or 'э' ? stem + "й" : stem + "ь";
            case 'й' when low.EndsWith("ой") && low.Length > 5: return s[..^2] + "а";
        }
        return s;
    }

    // ---------------------------------------------------------------- when to remind
    /// <summary>The next time before the day itself when the rover reminds: a week and a day before.</summary>
    public static void Plan(Note n, DateTime now, bool early) { n.Ahead = null; if (!early || !n.Birth || n.Due is not { } d) return; foreach (int k in new[] { 7, 1 }) if (d.AddDays(-k) > now) { n.Ahead = d.AddDays(-k); return; } }
    /// <summary>Is it today?</summary>
    public static bool Today(Note n, DateTime now) => n.Birth && n.Due is { } d && d.Date == now.Date;
    /// <summary>How old one becomes that day; 0: the year is not known.</summary>
    public static int Age(int born, DateTime day) => born > 0 && day.Year > born ? day.Year - born : 0; public static int Age(Note n) => n.Due is { } d ? Age(n.Born, d) : 0;
    public static string Say(int age) => $"{age} {NoteDates.Plural(age, "год", "года", "лет")}";
    /// <summary>"Сегодня", "Завтра", "Через неделю", "Через 3 дня", "Был вчера".</summary>
    public static string Left(DateTime day, DateTime now) { int d = (int)(day.Date - now.Date).TotalDays; return d switch { 0 => "Сегодня", 1 => "Завтра", 2 => "Послезавтра", 7 => "Через неделю", 14 => "Через две недели", > 0 => $"Через {d} {NoteDates.Plural(d, "день", "дня", "дней")}", -1 => "Был вчера", -2 => "Был позавчера", _ => $"Был {-d} {NoteDates.Plural(-d, "день", "дня", "дней")} назад" }; }
    /// <summary>For the box: "14 марта, через 5 дней  ·  37 лет".</summary>
    public static string Line(Note n, DateTime now) { if (n.Due is not { } d) return ""; string s = d.ToString("d MMMM", NoteDates.Ru) + ", " + char.ToLower(Left(d, now)[0], NoteDates.Ru) + Left(d, now)[1..]; int a = Age(n); return a > 0 ? s + "  ·  " + Say(a) : s; }
    /// <summary>The words of the person; when they do not say that it is a birthday, this is put before them.</summary>
    public static string Full(string text) => text.Trim().Length == 0 || Word().IsMatch(text) ? text : "День рождения: " + text;
    /// <summary>For the small sign of a card: with the words being written it stays short, "Маша, 14 марта" or "14 марта, 37 лет", so that one sees what was understood; without them the day and the age, or that it comes every year.</summary>
    public static string Sign(string text, DateTime day, int born)
    {
        string on = day.ToString("d MMMM", NoteDates.Ru); int a = Age(born, day); if (text.Length == 0) return on + (a > 0 ? ", " + Say(a) : ", каждый год"); if (a > 0) return (on.Length > 8 ? $"{day.Day} {Months[day.Month - 1][..3]}" : on) + ", " + Say(a);
        string who = Mine(text) ? "ваш" : Person(text); return who.Length is > 0 and <= 7 && who.Length + on.Length <= 16 ? who + ", " + on : on;
    }
}

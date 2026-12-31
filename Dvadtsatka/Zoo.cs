using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

internal sealed class PetSettings { public bool On { get; set; } public double Size { get; set; } = 300; public Mood Mood { get; set; } = Mood.Bored; public double X { get; set; } = -1; public double Y { get; set; } = -1; }
internal sealed class Settings
{
    public bool Follow { get; set; } = true; public bool Wander { get; set; } = true; public bool Top { get; set; } = true; public bool Typing { get; set; } = true; public bool Together { get; set; } = true; public Dictionary<string, PetSettings> Pets { get; set; } = []; public bool Sounds { get; set; } = true; public int Volume { get; set; } = 60; /* 0 none, 1 a little, 2 much; not chosen yet: a little about the New Year */ public int? Snow { get; set; } public int Feast { get; set; } /* the year that was met last */ public NoteSettings Notes { get; set; } = new(); public FavSettings Favourites { get; set; } = new();
    // the first version knew one pet and kept these on the outside
    public double? Size { get; set; } public Mood? Mood { get; set; } public double? X { get; set; } public double? Y { get; set; }
    private static string File_ => Environment.GetEnvironmentVariable("PET_SETTINGS") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dvadtsatka", "settings.json");
    private static readonly JsonSerializerOptions Tidy = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, WriteIndented = true };
    public static Settings Load()
    {
        Settings s; try { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? new(); } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { s = new(); }
        if (!s.Pets.ContainsKey("robot")) s.Pets["robot"] = new() { On = true, Size = s.Size ?? 300, Mood = s.Mood ?? Dvadtsatka.Mood.Bored, X = s.X ?? -1, Y = s.Y ?? -1 }; s.Size = s.X = s.Y = null; s.Mood = null;
        s.Pets.Remove("trio"); if (!s.Pets.ContainsKey("navigator")) s.Pets["navigator"] = new() { On = true, Size = 330 }; if (!s.Pets.ContainsKey("rover")) s.Pets["rover"] = new() { On = true, Size = 330, Mood = Dvadtsatka.Mood.Calm }; return s; // the three of the first version are gone; whoever is new comes by himself at the first start
    }
    public void Save() { try { Directory.CreateDirectory(Path.GetDirectoryName(File_)!); File.WriteAllText(File_, JsonSerializer.Serialize(this, Tidy)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e.Message); } }
}

/// <summary>A family of pets with a look of its own; Pets are ids of Kind.All. The robots are always here, the others come from files.</summary>
internal sealed record Series(string Id, string Name, bool Own, IReadOnlyList<string> Pets)
{
    public static IReadOnlyList<Series> All { get; private set; } = [new("robots", "Роботы", true, ["robot", "navigator", "rover"])];
    /// <summary>The files have changed: the lists of series and of pets are made again.</summary>
    public static void Again() { All = [All[0], .. Pack.All.Select(p => new Series(p.Id, p.Name, false, [.. p.Pets.Select(g => g.Id)]))]; Kind.Again(); }
}

/// <summary>A kind of pet: its name, what the main button does, how it thinks and how it is drawn.</summary>
internal sealed record Kind(string Id, string Name, string MainTitle, Geometry MainSign, float Aspect, double Air, Func<Mind> Mind, Func<Mind, Drawer> Drawer, IReadOnlyList<(string Id, string Name)> Scenes)
{
    public static IReadOnlyList<Kind> All { get; private set; } = Robots(); public static void Again() => All = [.. All.Take(3), .. Pack.All.SelectMany(p => p.Pets).Select(g => new Kind(g.Id, g.Name, g.MainName, Signs.Star, GuestRenderer.Aspect, GuestRenderer.Air, () => new GuestBrain(g), m => new GuestDrawer((GuestBrain)m), [.. g.Acts.Select(a => (a.Id, a.Name))]))];
    private static Kind[] Robots() =>
    [
        new("robot", "Двадцатка", "Бросить кубик", Signs.Die, Renderer.Aspect, Renderer.Air, () => new Brain(), m => new RobotDrawer((Brain)m), [.. Brain.Book.Where(b => b.Name.Length > 0).Select(b => (b.Scene.ToString(), b.Name))]),
        new("navigator", "Навигатор", "В путь!", Signs.Compass, NavRenderer.Aspect, NavRenderer.Air, () => new NavBrain(), m => new NavDrawer((NavBrain)m), [.. NavBrain.Book.Where(b => b.Name.Length > 0).Select(b => (b.Scene.ToString(), b.Name))]),
        new("rover", "Ровер", "Доставка", Signs.Parcel, RoverRenderer.Aspect, RoverRenderer.Air, () => new RoverBrain(), m => new RoverDrawer((RoverBrain)m), [.. RoverBrain.Book.Where(b => b.Name.Length > 0).Select(b => (b.Scene.ToString(), b.Name))]),
    ];
}

/// <summary>All pets together, the menu and the sign beside the clock. Lives on the main thread.</summary>
internal sealed class Zoo : IDisposable
{
    public readonly Settings Set = Settings.Load(); private readonly Dictionary<string, Pet> pets = []; private readonly HwndSource ear; private readonly KeyRhythm rhythm = new(); private readonly string? stats; private Tray? tray; private bool leaving; private Exception? bad;
    public PetMenu? Menu { get; private set; } public bool Hidden { get; private set; } public event Action<Exception?>? Ended; public IReadOnlyDictionary<string, Pet> Pets => pets; private string last = "robot"; public readonly Company Crew = new(); public NoteDesk Notes { get; }

    public Zoo(string? statsFile = null)
    {
        stats = statsFile; Crew.Together = Set.Together; Pack.Begin(); ear = new HwndSource(new HwndSourceParameters("Двадцатка: значок") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 0x08000000, Width = 1, Height = 1 }); ear.AddHook(Hear); tray = new Tray(ear.Handle, "Питомцы"); if (Set.Typing) Native.ListenKeys(ear.Handle, true);
        Sounds.On = Set.Sounds; Sounds.Volume = Set.Volume; Sounds.Quiet = () => Set.Notes.Hush(DateTime.Now); foreach (var k in Kind.All) if (Of(k.Id).On) Call(k.Id, true); if (pets.Count == 0) Call("robot", true); Dress();
        Sky = new(Crew) { Noise = (n, x, l) => Sounds.Play(n, x, l), Winter = SnowNow, Stats = stats is null ? null : stats + ".snow" }; year.Tick += (_, _) => Year(); year.Start();
        Notes = new NoteDesk(Set.Notes, new Hands(this)); Notes.Begin(); Keys(true);
    }
    // ---- snow and the New Year
    internal SnowLayer Sky { get; } private readonly System.Windows.Threading.DispatcherTimer year = new() { Interval = TimeSpan.FromSeconds(2) }; private List<string> guests = []; private (Duo Kind, string Cast, double Since)? wish; internal static bool Festive(DateTime t) => t.Month == 12 && t.Day >= 15 || t.Month == 1 && t.Day <= 15;
    private int SnowNow => Set.Snow ?? (Festive(DateTime.Now) ? 1 : 0); private void Snowing() { Sky.Winter = SnowNow; Crew.Winter = SnowNow > 0; }
    /// <summary>A common scene is asked for. Whoever is missing comes for it, and leaves again after it.</summary>
    public void Play(string id, bool asked = true)
    {
        if (asked) { Sounds.Asked(); if (id == nameof(Duo.Party)) Crew.Guest = Notes.Feast is { } f ? (Birthdays.Person(f.Text), Birthdays.Age(f.Born, DateTime.Now)) : ("", 0); } if (Hidden) HideAll(false); var kind = Enum.Parse<Duo>(id); var cast = Company.Book.First(b => b.Kind == kind).Cast; if (wish is null) { foreach (string g in guests) if (Of(g).On) Call(g, false); guests = []; }
        foreach (char c in cast) { string k = c switch { 'A' => "robot", 'B' => "navigator", _ => "rover" }; if (!pets.ContainsKey(k)) { guests.Add(k); Call(k, true); } } wish = (kind, cast, Crew.Clock()); year.Interval = TimeSpan.FromMilliseconds(200); Year();
    }
    /// <summary>The first rocket bursts when the clock strikes twelve.</summary>
    internal static bool Midnight(DateTime t, int met) { var y = new DateTime(t.Month == 12 ? t.Year + 1 : t.Year, 1, 1); return met != y.Year && t >= y.AddSeconds(-(Story.Show + Story.Climb)) && t < y.AddMinutes(20); }
    private void Year()
    {
        var t = DateTime.Now; Snowing(); Sky.Hidden = Hidden; if (leaving) return;
        if (wish is null && guests.Count == 0 && !Hidden && Company.Layer && Midnight(t, Set.Feast) && Set.Together && pets.Values.FirstOrDefault() is { } any && !Native.FullScreen(any.Handle)) { Set.Feast = t.Month == 12 ? t.Year + 1 : t.Year; Set.Save(); Play(nameof(Duo.Feast)); return; }
        if (wish is { } w)
        {
            var (now, all, clock) = Crew.Look();
            bool winter = w.Kind is Duo.Feast or Duo.Snow or Duo.Party;
            double waited = clock - w.Since;
            if (now?.Kind == w.Kind || waited > (winter ? 45 : 12) || winter && !Company.Layer) wish = null;
            else if (waited >= (guests.Count > 0 ? 1.6 : 0) && w.Cast.All(c => all.Any(s =>
                s.Id == (c switch { 'A' => "robot", 'B' => "navigator", _ => "rover" }) &&
                (!winter || !s.Dragged && s.Stands && !s.Leaps))))
            {
                foreach (var p in pets.Values) { p.Listen(false); p.Do(m => m.Calm()); }
                // An accepted request is already in progress, even while the cast walks into place.
                if (Crew.Ask(w.Kind)) wish = null;
            }
        }
        else if (guests.Count > 0 && Crew.Now is null) { foreach (string g in guests) if (Of(g).On) Call(g, false); guests = []; Set.Save(); } year.Interval = TimeSpan.FromMilliseconds(wish is not null ? 200 : guests.Count > 0 ? 500 : 2000);
    }
    // ---- the shortcuts work in every program
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint w, int id, uint mods, uint key); [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint w, int id); private readonly bool[] taken = new bool[2]; /// <summary>Another program has this one already.</summary>
    public bool Taken(int n) => taken[n];
    public void Keys(bool on) { for (int i = 0; i < 2; i++) { UnregisterHotKey(ear.Handle, 71 + i); int k = i == 0 ? Set.Notes.KeyNew : Set.Notes.KeyClip; taken[i] = on && k != 0 && !RegisterHotKey(ear.Handle, 71 + i, (uint)(k >> 16) | 0x4000, (uint)(k & 0xFFFF)); } }
    public void Free() { foreach (var p in pets.Values) p.Listen(false); } internal Pet? Find(string kind) => pets.GetValueOrDefault(kind);
    public PetSettings Of(string kind) => Set.Pets.TryGetValue(kind, out var s) ? s : Set.Pets[kind] = new();
    public void Call(string kind, bool here)
    {
        Of(kind).On = here; if (!here) { if (pets.Remove(kind, out var p)) p.Close(); Dress(); return; } if (pets.ContainsKey(kind)) return; if (Hidden) HideAll(false);
        if (Kind.All.FirstOrDefault(k => k.Id == kind) is not { } sort) return; /* its series was taken away */ var n = new Pet(this, sort, Of(kind), kind == "robot" || stats is null ? stats : stats + "." + kind); pets[kind] = n; Dress(); n.Closed += (_, e) => { bad ??= e; if (pets.TryGetValue(kind, out var cur) && cur == n) pets.Remove(kind); Set.Save(); if (e is not null || leaving && pets.Count == 0) Finish(); };
    }
    public void HideAll(bool hide) { Hidden = hide; foreach (var p in pets.Values) p.Hidden = hide; if (Sky is not null) Sky.Hidden = hide; if (!hide && pets.Count == 0) Call(Kind.All.Any(k => k.Id == last) ? last : "robot", true); tray?.Tip(hide ? "Питомцы спрятаны. Щёлкните, чтобы вернуть" : "Питомцы"); }
    public void Quit() { if (leaving) return; leaving = true; year.Stop(); Menu?.Close(); Fan?.Close(); Favs?.Close(); Packs?.Close(); Gift?.Close(); Notes.Quit(); Keys(false); if (pets.Count == 0) { Finish(); return; } foreach (var p in pets.Values.ToArray()) p.Close(); }
    private void Finish() { year.Stop(); Sky.Dispose(); foreach (string g in guests) Of(g).On = false; Set.Save(); tray?.Dispose(); tray = null; Ended?.Invoke(bad); } public void Dispose() { tray?.Dispose(); tray = null; ear.Dispose(); }

    /// <summary>Opens beside a pet, or beside the mouse when called from the sign near the clock.</summary>
    public PetMenu OpenMenu(string kind, Pet? pet)
    {
        Menu?.Close(); last = kind; Dress(); if (!Native.ForegroundIsMine) Notes.Behind = Native.Foreground; var c = Native.Cursor; var box = pet?.Box() ?? new Rect(c.X - 4, c.Y - 4, 8, 8); int cx = (int)(box.X + box.Width / 2), cy = (int)(box.Y + box.Height / 2); var a = Native.WorkArea(cx, cy); double k = Native.Scale(cx, cy);
        Rect Unit(double l, double t, double w, double h) => new(l / k, t / k, w / k, h / k); var m = new PetMenu(new Host(this, kind), Skin.For(kind, Light, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation), Unit(a.L, a.T, a.R - a.L, a.B - a.T), Unit(box.X, box.Y, box.Width, box.Height), k);
        Menu = m; pet?.Listen(true); m.Closed += () => { if (Menu == m) Menu = null; pet?.Listen(false); }; m.Show(); return m;
    }
    // ---- series from files
    /// <summary>Notes and fan are dressed as the series one had to do with last; when none of its pets is here, as the first one that is.</summary>
    private void Dress() => Look.Now = Pack.LookOf(pets.ContainsKey(last) || pets.Count == 0 ? last : pets.Keys.First());
    public PackBox? Packs { get; private set; } /// <summary>Where a series is added, in the middle of the screen where the mouse is.</summary>
    public PackBox OpenPacks()
    {
        if (Packs is { Closing: false } was) { was.Activate(); return was; } var c = Native.Cursor; var a = Native.WorkArea(c.X, c.Y); double k = Native.Scale(c.X, c.Y); var area = new Rect(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k); var b = new PackBox(k, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation) { Area = area, Came = Came, Went = Gone }; Packs = b; b.Gone += _ => { if (Packs == b) Packs = null; };
        b.Stand(new(area.X + (area.Width - PackBox.Wide) / 2, area.Y + (area.Height - PackBox.High) / 2, PackBox.Wide, PackBox.High)); b.Show(true); return b;
    }
    /// <summary>A new series is here: its pets come at once, two at most, the others wait in the menu.</summary>
    private void Came(Pack p) { foreach (var g in p.Pets) if (pets.Remove(g.Id, out var old)) old.Close(); Pack.Accept(p); if (Hidden) HideAll(false); foreach (var g in p.Pets.Take(2)) { if (!Set.Pets.ContainsKey(g.Id)) Set.Pets[g.Id] = new() { Mood = Mood.Calm }; Call(g.Id, true); } last = p.Pets[0].Id; Dress(); Set.Save(); }
    private void Gone(Pack p) { foreach (var g in p.Pets) { if (pets.Remove(g.Id, out var old)) old.Close(); Set.Pets.Remove(g.Id); } if (last.StartsWith(p.Id + ".")) last = "robot"; Pack.Remove(p); if (pets.Count == 0) Call("robot", true); Dress(); Set.Save(); }

    // ---- the favourites
    public Fan? Fan { get; private set; } public FavBox? Favs { get; private set; }
    /// <summary>A click on a pet: does it open the fan? The empty one is shown once, so that one knows it is there.</summary>
    public bool Clicked(string kind, Pet pet) { var f = Set.Favourites; if (!f.Click || f.All.Count == 0 && f.Offered) return false; f.Offered = true; OpenFan(kind, pet); return true; }
    public void OpenFan(string kind, Pet? pet)
    {
        Menu?.Close(); Fan?.Close(); Set.Favourites.Offered = true; last = kind; Dress(); nint front = Native.ForegroundIsMine ? 0 : Native.Foreground; var c = Native.Cursor; var box = pet?.Box() ?? new Rect(c.X - 60, c.Y - 60, 120, 120); int cx = (int)(box.X + box.Width / 2), cy = (int)(box.Y + box.Height / 2); var a = Native.WorkArea(cx, cy); double k = Native.Scale(cx, cy); var l = pet?.Lamp();
        var f = new Fan(Set.Favourites, (Look.Now is { } own && !SystemParameters.HighContrast ? own.Sheet(Glow.Ice, SystemParameters.ClientAreaAnimation) : Skin.For(kind, false, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation)), new(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k), new(box.X / k, box.Y / k, box.Width / k, box.Height / k), l is { } p ? new(p.X / k, p.Y / k) : null, k) { Settings = () => OpenFavs(kind) };
        Fan = f; pet?.Listen(true); if (pet is not null) { var aim = new System.Numerics.Vector2((float)(f.Aim.X * k), (float)(f.Aim.Y * k)); f.Lamp = () => { var q = pet.Lamp(); return new(q.X / k, q.Y / k); }; f.Wait = .24; pet.Do(m => m.Work(Chore.Fan, aim, null)); } f.Closed += () => { if (Fan == f) Fan = null; pet?.Listen(false); pet?.Do(m => m.Work(Chore.Release, null, null)); Set.Save(); if (f.ByHand && front != 0 && Favs is null && Native.ForegroundIsMine) LayeredWindow.SetForegroundWindow(front); }; f.Show();
    }
    public GiftCard? Gift { get; private set; }
    /// <summary>Something was dropped on a pet: links, programs and icons become favourites at once. The rover, and the guests like it, still make a note of plain words and papers.</summary>
    public void Receive(string kind, Pet pet, Haul h)
    {
        if (leaving) return; if (h.Files is { Length: 1 } one && one[0].EndsWith(Pack.Ending, StringComparison.OrdinalIgnoreCase)) { OpenPacks().Take(one[0]); return; } bool keeper = kind is not ("robot" or "navigator");
        Apps.Ask(l => { var f = h.Favs(!keeper, l, out var rest, out string why); return (f, rest, why); }, r =>
        {
            if (leaving) return; if (keeper && r.rest.Length > 0) Notes.Drop(null, r.rest); else if (keeper && r.f.Count == 0 && h.Files.Length == 0 && h.Things.Length == 0 && string.IsNullOrEmpty(h.Url) && Notes.Drop(h.Text, null) is not null) return; if (r.f.Count == 0 && keeper && r.rest.Length > 0) return;
            if (r.f.Count == 0) { pet.Do(m => m.Work(Chore.Miss, null, null)); Tell(pet, r.why, "", null, true, null); return; }
            bool full = Set.Favourites.Put(r.f, out var came, out var had); if (came.Count == 0) { pet.Do(m => m.Work(full ? Chore.Miss : Chore.Had, null, null)); Tell(pet, full ? $"В любимом уже {FavSettings.Most}" : "Уже в любимом", full ? "Сначала уберите лишнее" : had[0].Name, full ? null : had[0], full, null); return; }
            foreach (var f in came) if (f.Site) _ = Sites.Fetch(f.Target, () => Dispatch(() => { Gift?.InvalidateVisual(); Favs?.List.InvalidateVisual(); })); Set.Save(); Favs?.Fresh(); Sounds.Asked(); Sounds.Play("star", 0, .3f); pet.Do(m => m.Work(Chore.Got, null, null));
            Tell(pet, came.Count == 1 ? "Добавлено в любимое" : $"Добавлено в любимое: {came.Count}", (full ? "Остальное не поместилось. " : "") + string.Join(", ", came.Select(f => f.Name)), came[0], full, () => { foreach (var f in came) { Set.Favourites.All.Remove(f); Haul.Tidy(Set.Favourites, f); Apps.Forget(f.Target); } Set.Save(); Favs?.Fresh(); });
        });
    }
    private readonly System.Windows.Threading.Dispatcher thread = System.Windows.Threading.Dispatcher.CurrentDispatcher; private void Dispatch(Action a) => thread.BeginInvoke(a);
    /// <summary>The small card above the pet; it flies into its light when it has been read.</summary>
    private void Tell(Pet pet, string head, string name, Fav? f, bool sad, Action? undo)
    {
        Gift?.Close(); double wide = GiftCard.Wide; var (card, area, k, light) = Notes.Above(pet.Box(), pet.Lamp(), wide, GiftCard.High); var g = new GiftCard(head, name, f, sad, undo, k, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation) { Area = area }; Gift = g; g.Gone += _ => { if (Gift == g) Gift = null; }; g.Over_ = c => { var p = pet.Lamp(); c.FlyTo(new(p.X / c.Dpi, p.Y / c.Dpi)); }; g.Stand(card); g.Show(false, light);
    }
    /// <summary>Where the favourites are chosen, in the middle of the screen where the mouse is.</summary>
    public void OpenFavs(string kind)
    {
        if (Favs is { Closing: false } was) { was.Activate(); return; } var c = Native.Cursor; var a = Native.WorkArea(c.X, c.Y); double k = Native.Scale(c.X, c.Y); var area = new Rect(a.L / k, a.T / k, (a.R - a.L) / k, (a.B - a.T) / k); var b = new FavBox(Set.Favourites, k, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation) { Area = area, Changed = Set.Save }; b.List.Web(); Favs = b; b.Gone += _ => { if (Favs == b) Favs = null; Set.Save(); };
        b.Stand(new(area.X + (area.Width - FavBox.Wide) / 2, area.Y + (area.Height - FavBox.High) / 2, FavBox.Wide, FavBox.High)); b.Show(true);
    }
    private static bool Light { get { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"); return k?.GetValue("AppsUseLightTheme") is not 0; } }

    private nint Hear(nint w, int m, nint a, nint b, ref bool done)
    {
        if (m == 0x00FF) { if (Native.FromKeyboard(b) && rhythm.Stroke(Native.GetMessageTime()) && Menu is null) foreach (var p in pets.Values) p.Stroke(); return 0; }
        if (m == 0x0312 && Menu is null) { if (a == 71) { Free(); Notes.New(); } else if (a == 72) { Free(); Notes.FromClipboard(); } done = true; return 0; }
        if (m == Tray.Message)
        {
            switch ((int)(b & 0xFFFF)) { case 0x0400 or 0x0401: if (Menu is not null) Menu.Close(); else HideAll(!Hidden && pets.Count > 0); break; case 0x007B: OpenMenu(pets.ContainsKey(last) || pets.Count == 0 ? last : pets.Keys.First(), null); break; } done = true;
        }
        else if (m == Tray.Reborn) tray?.Add(); return 0; // Explorer was restarted
    }

    /// <summary>The menu's view of one pet.</summary>
    private sealed class Host(Zoo z, string kind) : IMenuHost
    {
        public void AddSeries() => z.OpenPacks(); private readonly Kind k = Dvadtsatka.Kind.All.First(x => x.Id == kind); private Pet? P => z.pets.GetValueOrDefault(kind); private Settings S => z.Set;
        public string Kind => kind; public string MainTitle => k.MainTitle; public Geometry MainSign => k.MainSign; public IReadOnlyList<(string Id, string Name)> Scenes => k.Scenes; public IReadOnlyList<(string Kind, string Name)> Pets => [.. Dvadtsatka.Kind.All.Select(x => (x.Id, x.Name))]; public IReadOnlyList<Series> Families => Series.All;
        public int FavCount => S.Favourites.All.Count; public void OpenFavs() { z.Free(); if (S.Favourites.All.Count > 0) z.OpenFan(kind, z.Hidden ? null : P); else z.OpenFavs(kind); }
        private void Do(Action<Mind> a) { Sounds.Asked(); if (z.Hidden) z.HideAll(false); if (P is null) z.Call(kind, true); P!.Listen(false); P.Do(a); } // the menu is still fading out: the pet need not wait for it
        public IReadOnlyList<(string Id, string Name)> Duets => Company.Menu(kind, z.pets.ContainsKey);
        public void PlayDuet(string id) => z.Play(id); public int Volume { get => S.Volume; set { bool heard = value != S.Volume; S.Volume = Sounds.Volume = value; Sounds.Asked(); if (heard) Sounds.Play("beep_happy", 0, .6f); } } public int Snow { get => z.SnowNow; set { S.Snow = value; z.Snowing(); } } public bool Festive => Company.Layer && Zoo.Festive(DateTime.Now);
        public int NoteCount => z.Notes.Store.Notes.Count(n => n.Live); public NoteSettings Notes => S.Notes; public void NewNote() { z.Free(); z.Notes.New(); } public void OpenNotes() { z.Free(); z.Notes.OpenBox(); } public void NewBirthday() { z.Free(); z.Notes.New(birth: true); } public string? Birthday => Company.Layer && z.Notes.Feast is { } n ? Birthdays.Person(n.Text) : null; public bool Taken(int n) => z.Taken(n); public void HoldKeys(bool hold) => z.Keys(!hold); public void SetKey(int n, int k) { if (n == 0) S.Notes.KeyNew = k; else S.Notes.KeyClip = k; }
        public Mood Mood { get => z.Of(kind).Mood; set { z.Of(kind).Mood = value; P?.Do(m => m.SetMood(value)); } } public void Main() => Do(m => m.Main()); public void Come() { var c = Native.Cursor; Do(m => m.Come(new(c.X, c.Y))); } public void Play(string id) => Do(m => m.Demo(id));
        public double Size { get => z.Of(kind).Size; set { z.Of(kind).Size = value; P?.Grow(z.Menu?.Panel); } } public bool Here(string x) => z.pets.ContainsKey(x); public void Call(string x, bool here) { z.guests.Remove(x); z.Call(x, here); } public bool Hidden => z.Hidden; public void HideAll(bool hide) => z.HideAll(hide); public void Quit() => z.Quit(); public void Kept() => z.Set.Save();
        public bool this[Option o]
        {
            get => o switch { Option.Follow => S.Follow, Option.Typing => S.Typing, Option.Together => S.Together, Option.Wander => S.Wander, Option.Top => S.Top, Option.NoteSound => S.Notes.Sound, Option.NoteEarly => S.Notes.Early, Option.NoteQuiet => S.Notes.Quiet, Option.Spheres => S.Favourites.Spheres, Option.Sounds => S.Sounds, Option.BirthEarly => S.Notes.BirthEarly, Option.BirthFeast => S.Notes.BirthFeast, _ => Autostart };
            set
            {
                switch (o) { case Option.Follow: S.Follow = value; break; case Option.Typing: S.Typing = value; Native.ListenKeys(z.ear.Handle, value); break; case Option.Wander: S.Wander = value; break; case Option.Together: S.Together = z.Crew.Together = value; break; case Option.Top: S.Top = value; break; case Option.Sounds: S.Sounds = Sounds.On = value; if (value) { Sounds.Asked(); Sounds.Play("beep_happy"); } break; case Option.Autostart: Autostart = value; break; case Option.NoteSound: S.Notes.Sound = value; if (value) Chime.Ring(); break; case Option.NoteEarly: S.Notes.Early = value; break; case Option.NoteQuiet: S.Notes.Quiet = value; break; case Option.Spheres: S.Favourites.Spheres = value; break; case Option.BirthEarly: S.Notes.BirthEarly = value; z.Notes.Store.Tend(true); break; case Option.BirthFeast: S.Notes.BirthFeast = value; break; }
                foreach (var p in z.pets.Values) p.Obey();
            }
        }
    }
    /// <summary>What the notes can ask of the pets that are here.</summary>
    private sealed class Hands(Zoo z) : IPetHands
    {
        private readonly System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; public bool Hidden => z.Hidden || z.pets.Count == 0; private Pet? P(string k) => z.Hidden ? null : z.pets.GetValueOrDefault(k) ?? (z.pets.Keys.Any(Series.All[0].Pets.Contains) ? null : z.pets.OrderBy(p => p.Key).ElementAtOrDefault((k switch { "rover" => 0, "navigator" => 1, _ => 2 }) % Math.Max(1, z.pets.Count)).Value); /* without the robots the guests do their work */ public Rect? Where(string k) => P(k)?.Box(); public Point? Lamp(string k) => P(k)?.Lamp(); public bool Autostart { get => Zoo.Autostart; set { Zoo.Autostart = value; z.Set.Save(); } }
        public bool Do(Chore c, Point? at, Action<Point>? ready)
        {
            string[] who = c switch { Chore.Take or Chore.Bring or Chore.Soon or Chore.Found or Chore.Open or Chore.Offer => ["rover"], Chore.Wave or Chore.Choose => ["robot"], Chore.Hold or Chore.Point => ["navigator"], _ => ["robot", "navigator", "rover"] }; var l = who.Select(P).OfType<Pet>().Distinct().ToArray(); if (l.Length == 0) return false; Action? moment = null;
            if (ready is not null) { var p = l[0]; moment = () => ui.BeginInvoke(() => ready(p.Lamp())); var late = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; late.Tick += (_, _) => { late.Stop(); ready(p.Lamp()); }; late.Start(); } // whatever happens to the scene, the card comes
            foreach (var p in l) p.Do(m => m.Work(c, at is { } a ? new Vector2((float)a.X, (float)a.Y) : null, moment)); return true;
        }
        public bool Party(string name, int age, Action? over) => z.Party(name, age, over);
    }
    // ---- the party for a birthday
    private System.Windows.Threading.DispatcherTimer? party;
    private bool Party(string name, int age, Action? over)
    {
        if (leaving || Hidden || !Company.Layer || wish is not null || Crew.Now is { Kind: Duo.Feast or Duo.Party }) return false; Crew.Guest = (name, age); Play(nameof(Duo.Party), false); party?.Stop(); double since = Crew.Clock();
        party = new() { Interval = TimeSpan.FromSeconds(.5) }; party.Tick += (o, _) => { if (leaving) { ((System.Windows.Threading.DispatcherTimer)o!).Stop(); return; } if ((wish is not null || Crew.Now is { Kind: Duo.Party }) && Crew.Clock() - since < 150) return; ((System.Windows.Threading.DispatcherTimer)o!).Stop(); over?.Invoke(); }; party.Start(); return true;
    }
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    /// <summary>Off until the person turns it on in the menu.</summary>
    private static bool Autostart
    {
        get { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Dvadtsatka") is string s && s.Contains(Environment.ProcessPath ?? "?", StringComparison.OrdinalIgnoreCase); }
        set { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey); if (value) k.SetValue("Dvadtsatka", "\"" + Environment.ProcessPath + "\""); else k.DeleteValue("Dvadtsatka", false); }
    }
}

/// <summary>The sign beside the clock.</summary>
internal sealed class Tray : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct DATA { public int Size; public nint Window; public uint Id, Flags, Callback; public nint Icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip; public uint State, Mask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info; public uint Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title; public uint InfoFlags; public Guid Guid; public nint Balloon; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint what, ref DATA d); [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] private static extern nint CreateIconFromResourceEx(byte[] bits, int size, bool icon, uint version, int w, int h, uint flags); [DllImport("user32.dll")] private static extern bool DestroyIcon(nint i); [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    internal const int Message = 0x8000 + 20; internal static readonly int Reborn = RegisterWindowMessage("TaskbarCreated"); private DATA d; public bool Shown { get; private set; }
    public Tray(nint window, string tip) { d = new() { Size = Marshal.SizeOf<DATA>(), Window = window, Id = 20, Flags = 1 | 2 | 4 | 0x80, Callback = Message, Icon = Picture(), Tip = tip, Info = "", Title = "" }; Add(); }
    public void Add() { Shown = Shell_NotifyIcon(0, ref d); d.Version = 4; Shell_NotifyIcon(4, ref d); } public void Tip(string s) { d.Tip = s; Shell_NotifyIcon(1, ref d); } public void Dispose() { Shell_NotifyIcon(2, ref d); if (d.Icon != 0) DestroyIcon(d.Icon); d.Icon = 0; }
    private static nint Picture()
    {
        try { int n = Math.Max(16, GetSystemMetrics(49)); var b = BitmapFrame.Create(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "menu", "robot", "sign.png")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var c = v.RenderOpen()) c.DrawImage(b, new(0, 0, n, n)); var t = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); t.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using var m = new MemoryStream(); e.Save(m); var p = m.ToArray(); return CreateIconFromResourceEx(p, p.Length, true, 0x00030000, n, n, 0); }
        catch (Exception e) when (e is IOException or NotSupportedException) { return 0; }
    }
}

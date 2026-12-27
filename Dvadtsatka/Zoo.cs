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
    public bool Follow { get; set; } = true; public bool Wander { get; set; } = true; public bool Top { get; set; } = true; public bool Typing { get; set; } = true; public bool Together { get; set; } = true; public bool Cap { get; set; } public Dictionary<string, PetSettings> Pets { get; set; } = []; public NoteSettings Notes { get; set; } = new();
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

/// <summary>A kind of pet: its name, what the main button does, how it thinks and how it is drawn.</summary>
internal sealed record Kind(string Id, string Name, string MainTitle, Geometry MainSign, float Aspect, double Air, Func<Mind> Mind, Func<Mind, Drawer> Drawer, IReadOnlyList<(string Id, string Name)> Scenes)
{
    public static readonly IReadOnlyList<Kind> All =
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
        stats = statsFile; Crew.Together = Set.Together; ear = new HwndSource(new HwndSourceParameters("Двадцатка: значок") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 0x08000000, Width = 1, Height = 1 }); ear.AddHook(Hear); tray = new Tray(ear.Handle, "Питомцы"); if (Set.Typing) Native.ListenKeys(ear.Handle, true);
        foreach (var k in Kind.All) if (Of(k.Id).On) Call(k.Id, true); if (pets.Count == 0) Call("robot", true);
        Notes = new NoteDesk(Set.Notes, new Hands(this)); Notes.Begin(); Keys(true);
    }
    // ---- the shortcuts work in every program
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint w, int id, uint mods, uint key); [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint w, int id); private readonly bool[] taken = new bool[2]; /// <summary>Another program has this one already.</summary>
    public bool Taken(int n) => taken[n];
    public void Keys(bool on) { for (int i = 0; i < 2; i++) { UnregisterHotKey(ear.Handle, 71 + i); int k = i == 0 ? Set.Notes.KeyNew : Set.Notes.KeyClip; taken[i] = on && k != 0 && !RegisterHotKey(ear.Handle, 71 + i, (uint)(k >> 16) | 0x4000, (uint)(k & 0xFFFF)); } }
    public void Free() { foreach (var p in pets.Values) p.Listen(false); } internal Pet? Find(string kind) => pets.GetValueOrDefault(kind);
    public PetSettings Of(string kind) => Set.Pets.TryGetValue(kind, out var s) ? s : Set.Pets[kind] = new();
    public void Call(string kind, bool here)
    {
        Of(kind).On = here; if (!here) { if (pets.Remove(kind, out var p)) p.Close(); return; } if (pets.ContainsKey(kind)) return; if (Hidden) HideAll(false);
        var n = new Pet(this, Kind.All.First(k => k.Id == kind), Of(kind), kind == "robot" || stats is null ? stats : stats + "." + kind); pets[kind] = n; n.Closed += (_, e) => { bad ??= e; if (pets.TryGetValue(kind, out var cur) && cur == n) pets.Remove(kind); Set.Save(); if (e is not null || leaving && pets.Count == 0) Finish(); };
    }
    public void HideAll(bool hide) { Hidden = hide; foreach (var p in pets.Values) p.Hidden = hide; if (!hide && pets.Count == 0) Call(last, true); tray?.Tip(hide ? "Питомцы спрятаны. Щёлкните, чтобы вернуть" : "Питомцы"); }
    public void Quit() { if (leaving) return; leaving = true; Menu?.Close(); Notes.Quit(); Keys(false); if (pets.Count == 0) { Finish(); return; } foreach (var p in pets.Values.ToArray()) p.Close(); }
    private void Finish() { Set.Save(); tray?.Dispose(); tray = null; Ended?.Invoke(bad); } public void Dispose() { tray?.Dispose(); tray = null; ear.Dispose(); }

    /// <summary>Opens beside a pet, or beside the mouse when called from the sign near the clock.</summary>
    public PetMenu OpenMenu(string kind, Pet? pet)
    {
        Menu?.Close(); last = kind; if (!Native.ForegroundIsMine) Notes.Behind = Native.Foreground; var c = Native.Cursor; var box = pet?.Box() ?? new Rect(c.X - 4, c.Y - 4, 8, 8); int cx = (int)(box.X + box.Width / 2), cy = (int)(box.Y + box.Height / 2); var a = Native.WorkArea(cx, cy); double k = Native.Scale(cx, cy);
        Rect Unit(double l, double t, double w, double h) => new(l / k, t / k, w / k, h / k); var m = new PetMenu(new Host(this, kind), Skin.For(kind, Light, SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation), Unit(a.L, a.T, a.R - a.L, a.B - a.T), Unit(box.X, box.Y, box.Width, box.Height), k);
        Menu = m; pet?.Listen(true); m.Closed += () => { if (Menu == m) Menu = null; pet?.Listen(false); }; m.Show(); return m;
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
        private readonly Kind k = Dvadtsatka.Kind.All.First(x => x.Id == kind); private Pet? P => z.pets.GetValueOrDefault(kind); private Settings S => z.Set;
        public string Kind => kind; public string MainTitle => k.MainTitle; public Geometry MainSign => k.MainSign; public IReadOnlyList<(string Id, string Name)> Scenes => k.Scenes; public IReadOnlyList<(string Kind, string Name)> Pets => [.. Dvadtsatka.Kind.All.Select(x => (x.Id, x.Name))];
        private void Do(Action<Mind> a) { if (z.Hidden) z.HideAll(false); if (P is null) z.Call(kind, true); P!.Listen(false); P.Do(a); } // the menu is still fading out: the pet need not wait for it
        public IReadOnlyList<(string Id, string Name)> Duets => Company.Menu(kind, z.pets.ContainsKey);
        public void PlayDuet(string id) { if (z.Hidden) z.HideAll(false); foreach (var p in z.pets.Values) { p.Listen(false); p.Do(m => m.Calm()); } z.Crew.Ask(Enum.Parse<Duo>(id)); }
        public int NoteCount => z.Notes.Store.Notes.Count(n => n.Live); public NoteSettings Notes => S.Notes; public void NewNote() { z.Free(); z.Notes.New(); } public void OpenNotes() { z.Free(); z.Notes.OpenBox(); } public bool Taken(int n) => z.Taken(n); public void HoldKeys(bool hold) => z.Keys(!hold); public void SetKey(int n, int k) { if (n == 0) S.Notes.KeyNew = k; else S.Notes.KeyClip = k; }
        public Mood Mood { get => z.Of(kind).Mood; set { z.Of(kind).Mood = value; P?.Do(m => m.SetMood(value)); } } public void Main() => Do(m => m.Main()); public void Come() { var c = Native.Cursor; Do(m => m.Come(new(c.X, c.Y))); } public void Play(string id) => Do(m => m.Demo(id));
        public double Size { get => z.Of(kind).Size; set { z.Of(kind).Size = value; P?.Grow(z.Menu?.Panel); } } public bool Here(string x) => z.pets.ContainsKey(x); public void Call(string x, bool here) => z.Call(x, here); public bool Hidden => z.Hidden; public void HideAll(bool hide) => z.HideAll(hide); public void Quit() => z.Quit(); public void Kept() => z.Set.Save();
        public bool this[Option o]
        {
            get => o switch { Option.Follow => S.Follow, Option.Typing => S.Typing, Option.Together => S.Together, Option.Wander => S.Wander, Option.Cap => S.Cap, Option.Top => S.Top, Option.NoteSound => S.Notes.Sound, Option.NoteEarly => S.Notes.Early, Option.NoteQuiet => S.Notes.Quiet, _ => Autostart };
            set
            {
                switch (o) { case Option.Follow: S.Follow = value; break; case Option.Typing: S.Typing = value; Native.ListenKeys(z.ear.Handle, value); break; case Option.Wander: S.Wander = value; break; case Option.Together: S.Together = z.Crew.Together = value; break; case Option.Cap: S.Cap = value; break; case Option.Top: S.Top = value; break; case Option.Autostart: Autostart = value; break; case Option.NoteSound: S.Notes.Sound = value; if (value) Chime.Ring(); break; case Option.NoteEarly: S.Notes.Early = value; break; case Option.NoteQuiet: S.Notes.Quiet = value; break; }
                foreach (var p in z.pets.Values) p.Obey();
            }
        }
    }
    /// <summary>What the notes can ask of the pets that are here.</summary>
    private sealed class Hands(Zoo z) : IPetHands
    {
        private readonly System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; public bool Hidden => z.Hidden || z.pets.Count == 0; private Pet? P(string k) => z.Hidden ? null : z.pets.GetValueOrDefault(k); public Rect? Where(string k) => P(k)?.Box(); public Point? Lamp(string k) => P(k)?.Lamp(); public bool Autostart { get => Zoo.Autostart; set { Zoo.Autostart = value; z.Set.Save(); } }
        public bool Do(Chore c, Point? at, Action<Point>? ready)
        {
            string[] who = c switch { Chore.Take or Chore.Bring or Chore.Soon or Chore.Found or Chore.Open or Chore.Offer => ["rover"], Chore.Wave or Chore.Choose => ["robot"], Chore.Hold or Chore.Point => ["navigator"], _ => ["robot", "navigator", "rover"] }; var l = who.Select(P).OfType<Pet>().ToArray(); if (l.Length == 0) return false; Action? moment = null;
            if (ready is not null) { var p = l[0]; moment = () => ui.BeginInvoke(() => ready(p.Lamp())); var late = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; late.Tick += (_, _) => { late.Stop(); ready(p.Lamp()); }; late.Start(); } // whatever happens to the scene, the card comes
            foreach (var p in l) p.Do(m => m.Work(c, at is { } a ? new Vector2((float)a.X, (float)a.Y) : null, moment)); return true;
        }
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

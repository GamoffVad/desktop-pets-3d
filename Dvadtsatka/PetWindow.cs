using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Threading;

namespace Dvadtsatka;

/// <summary>What every pet can do, free of windows: positions in screen pixels, one step per frame.</summary>
internal abstract class Mind
{
    public Vector2 Position, Velocity; private float size = 480;
    internal float? SceneSize;
    public float Size { get => SceneSize ?? size; set => size = value; }             // middle of the picture; picture height in pixels
    public (float L, float T, float R, float B) Area = (0, 0, 1920, 1040);  // where the pet may go
    public bool Follow = true, Wander = true, Dragged; public Vector2 DragTo; public Mood UserMood = Mood.Bored; public Func<(float L, float T, float R, float B)?>? Window;
    public Mood Mood { get; protected set; } public bool Asleep { get; protected set; }
    /// <summary>Its menu is open: it stays where it is and pays attention.</summary>
    public bool Attend { get; protected set; }
    /// <summary>Something moves fast enough to deserve every refresh of the screen.</summary>
    public abstract bool Lively { get; } public abstract string State { get; } public abstract Vector2 Half { get; } // half of the visible body in pixels
    /// <summary>The visible body on the screen.</summary>
    public virtual (float L, float T, float R, float B) Body { get { var p = Clamp(Position); var h = Half; return (p.X - h.X, p.Y - h.Y, p.X + h.X, p.Y + h.Y); } }
    public abstract void Step(float dt, Vector2 cursor); public abstract void Poke(); public abstract void Main(); public abstract void Wake(); public abstract void SetMood(Mood m); public abstract void Come(Vector2 cursor); public abstract void Typed(int strokes); public abstract void Demo(string id); public abstract Vector2 Clamp(Vector2 p);
    public virtual void Listen(bool on) => Attend = on;

    // ---- the others
    public Company? Crew; /// <summary>The nearest other pet as it was at its last step.</summary>
    public Seen? Mate; /// <summary>The others by their part: robot, Navigator, rover.</summary>
    public readonly Seen?[] Crowd = new Seen?[3]; /* everybody else, the guests too */ public readonly List<Seen> Others = []; /* a number of its own, given by the company */ public int Seat; public nint Handle; public abstract Seen Show(double now); public abstract void Nudge(Vector2 shift); public abstract void Hit(Knock h); public abstract void Notice(string what, Seen who); /// <summary>Leaves whatever it is doing and is ready for something new.</summary>
    public abstract void Calm();
    /// <summary>What the notes ask for. at: where the card is on the screen; ready: called when the moment for the card has come (on the thread of the pet).</summary>
    public abstract void Work(Chore c, Vector2? at, Action? ready); /// <summary>Where the light for a card comes from, on the screen.</summary>
    public abstract Vector2 Source { get; } /// <summary>Would it stand behind a note there?</summary>
    protected bool Covered(Vector2 p) { var h = Half; foreach (var r in NoteDesk.Taken_) if (p.X + h.X * .6f > r.Left && p.X - h.X * .6f < r.Right && p.Y + h.Y * .5f > r.Top && p.Y - h.Y * .7f < r.Bottom) return true; return false; }
}
/// <summary>Draws a mind on the video card.</summary>
internal abstract class Drawer : IDisposable
{
    internal abstract Stage Surface { get; }
    public void Resize(int w, int h) => Surface.Resize(w, h);
    public abstract void Render();
    public int Read(nint to, int stride, bool wait) => Surface.Read(to, stride, wait);
    public void Dispose() => Surface.Dispose();
}
internal sealed class RobotDrawer : Drawer
{
    private readonly Renderer r; private readonly Brain b; public RobotDrawer(Brain brain) { b = brain; var m = RobotModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "robot.bin")); r = new Renderer(m, new RobotRig(m)); b.HasThings = r.HasThings; }
    internal override Stage Surface => r; public override void Render() => r.Render(b.Pose, Glow(b));
    /// <summary>The colour of the light under him.</summary>
    internal static Vector3 Glow(Brain b) => b.Pose.Tint.W > 0 ? new Vector3(b.Pose.Tint.X, b.Pose.Tint.Y, b.Pose.Tint.Z) * .9f : b.DieValue == 20 ? new(1.5f, .85f, .22f) : new(.12f, .85f, 1.4f);
}

/// <summary>A pet on the desktop. Messages come on the main thread; the picture is drawn on its own thread in step with the screen.</summary>
internal sealed class Pet
{
    private readonly Zoo zoo; private readonly Kind kind; private readonly PetSettings set; private readonly Mind mind; private readonly LayeredWindow win; private readonly Thread thread; private readonly string? stats;
    private volatile bool stop, listening; internal volatile bool Hidden; private int strokes; private double scale = 1; private Native.POINT pressed; private Vector2 grab; private bool down, moved, hush; private DropDoor? door;
    public event Action<Pet, Exception?>? Closed; internal double Fps, DrawMs; internal Mind Mind => mind; internal nint Handle => win.Handle;

    public Pet(Zoo z, Kind k, PetSettings s, string? statsFile)
    {
        zoo = z; kind = k; set = s; stats = statsFile; mind = k.Mind(); win = new(k.Name); mind.Handle = win.Handle; Obey(); mind.SetMood(set.Mood); mind.Window = () => Native.ActiveWindow(win.Handle) is { } r ? (r.L, r.T, r.R, r.B) : null; Hidden = z.Hidden;
        { var ui0 = Dispatcher.CurrentDispatcher; door = new DropDoor(win.Handle, on => { if (on) Apps.All(); /* the list of programs is ready when it is needed */ if (zoo.Menu is null && zoo.Fan is null) Listen(on); var c = Native.Cursor; Do(m => m.Work(on ? Chore.Offer : Chore.Release, on ? new Vector2(c.X, c.Y) : null, null)); }, h => ui0.BeginInvoke(() => zoo.Receive(kind.Id, this, h))); } win.On = Message; bool fresh = set.X == -1 && set.Y == -1; /* screens to the left of the main one have negative places */ var a = Native.WorkArea(fresh ? 0 : (int)set.X, fresh ? 0 : (int)set.Y); scale = Native.Scale((a.L + a.R) / 2, (a.T + a.B) / 2); Measure(); mind.Area = (a.L, a.T, a.R, a.B);
        int n = Kind.All.TakeWhile(q => q != k).Count(); mind.Position = mind.Clamp(fresh ? new Vector2(a.R - mind.Size * (1 + .9f * n), a.B) : new((float)set.X, (float)set.Y));
        zoo.Crew.Join(mind); var ui = Dispatcher.CurrentDispatcher; thread = new Thread(() => { Exception? bad = null; try { Loop(); } catch (Exception e) { bad = e; } zoo.Crew.Leave(mind); ui.BeginInvoke(() => { door?.Dispose(); win.Free(); win.Destroy(); Keep(); Closed?.Invoke(this, bad); }); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Рисование: " + k.Id }; thread.SetApartmentState(ApartmentState.STA); thread.Start();
    }

    public void Close() => stop = true;
    public void Do(Action<Mind> a) { lock (mind) a(mind); Keep(); }
    public void Obey() { var s = zoo.Set; lock (mind) { mind.Follow = s.Follow; mind.Wander = s.Wander; } Top(s.Top); }
    public void Stroke() => Interlocked.Increment(ref strokes);
    /// <summary>The body on the screen, in pixels.</summary>
    public Rect Box() { lock (mind) { var b = mind.Body; return new(b.L, b.T, b.R - b.L, b.B - b.T); } }
    public Point Lamp() { lock (mind) { var p = mind.Source; return new(p.X, p.Y); } }
    public void Listen(bool on) { listening = on; lock (mind) mind.Listen(on); }
    /// <summary>A new size. Beside an open menu the pet keeps its distance from the edge of the menu.</summary>
    public void Grow((double L, double R, bool PetOnLeft)? menu) { lock (mind) { Measure(); if (menu is { } m) mind.Position.X = (float)(m.PetOnLeft ? m.L - 6 * scale - mind.Half.X : m.R + 6 * scale + mind.Half.X); mind.Position = mind.Clamp(mind.Position); } }
    private void Measure() { mind.Size = (float)Math.Round(set.Size * kind.Air * scale); }
    private void Top(bool on) { if (!on) { Native.SetWindowPos(win.Handle, -2, 0, 0, 0, 0, 0x4013); return; } nint page = Native.LowestPage(); if (Free(page)) return; nint sheet = zoo.Crew.Sheets.Front, over = page != 0 ? page : -1; if (sheet != 0) { Native.SetWindowPos(sheet, over, 0, 0, 0, 0, 0x4013); if (page == 0 || Native.Over(page, sheet)) over = sheet; } Native.SetWindowPos(win.Handle, over, 0, 0, 0, 0, 0x4013); }
    /// <summary>From the top: menus, notes and the other windows of the program, the snow in front, the pets. Only the other pets and the snow lie between this one and the lowest of those windows (page): then it stays where it is, otherwise the pets would change places among themselves twice a second.</summary>
    private bool Free(nint page) { if (!Native.IsTop(win.Handle)) return false; var own = zoo.Crew.Windows(); var s = zoo.Crew.Sheets; int i = 0; for (nint x = Native.Above(win.Handle); x != 0 && i < 4000; x = Native.Above(x), i++) if (x == page) return true; else if (Native.Seen(x) && x != s.Front && x != s.Back && x != s.Grip && !own.Contains(x)) return false; return page == 0; }
    private void Keep() { set.X = mind.Position.X; set.Y = mind.Position.Y; }

    private bool Message(uint m, nint a, nint b)
    {
        switch (m)
        {
            case 0x0021: return false;                                  // clicks do not take the keyboard: the window has the "no activate" style
            case 0x0201: hush = zoo.Menu is not null || zoo.Fan is not null; zoo.Menu?.Close(); zoo.Fan?.Close(); LayeredWindow.SetCapture(win.Handle); pressed = Native.Cursor; lock (mind) grab = mind.Position - new Vector2(pressed.X, pressed.Y); down = true; moved = false; return true;
            case 0x0203: { down = false; bool lid; lock (mind) lid = mind is RoverBrain { OnLid: true }; zoo.Fan?.Close(false); if (lid) zoo.Notes.OpenBox(); else lock (mind) mind.Main(); return true; }
            case 0x0200: if (down) { var c = Native.Cursor; lock (mind) { if (!moved && Math.Abs(c.X - pressed.X) + Math.Abs(c.Y - pressed.Y) > 7) { moved = true; mind.Wake(); mind.DragTo = mind.Position; mind.Dragged = true; } } } return true;
            case 0x0202: Drop(true); return true;
            case 0x0215: if (moved) Drop(false); return true;
            case 0x0205: if (zoo.Menu is not null) zoo.Menu.Close(); else zoo.OpenMenu(kind.Id, this); return true;
            case 0x02E0: return true;                                   // the size for another screen is chosen in the loop
            case 0x0010: zoo.Quit(); return true;
        }
        return false;
    }
    private void Drop(bool click) { if (!down) return; down = false; LayeredWindow.ReleaseCapture(); bool tap = click && !moved && !hush; lock (mind) mind.Dragged = false; if (tap && zoo.Clicked(kind.Id, this) && kind.Id != "robot" || !tap) return; lock (mind) mind.Poke(); }

    /// <summary>Development: when each picture came to the screen and where.</summary>
    internal List<(double T, int X, int Y)>? Trace;
    private void Loop()
    {
        bool timer = Native.timeBeginPeriod(1) == 0;
        try { DrawLoop(); }
        finally { if (timer) Native.timeEndPeriod(1); }
    }

    private Drawer CreateDrawer()
    {
        try { return kind.Drawer(mind); }
        catch (SharpGen.Runtime.SharpGenException) when (!GraphicsProfile.Software)
        {
            GraphicsProfile.Software = true;
            return kind.Drawer(mind);
        }
    }

    private void DrawLoop()
    {
        var draw = CreateDrawer();
        var clock = Stopwatch.StartNew(); double last = 0, look = -1, second = 0, spent = 0, tick = 1 / 60.0, lastWake = 0; int skip = 0, frames = 0, fails = 0, lines = 0, damaged = 0;
        bool away = false, shown = false, waiting = false, first = false;
        int picX = 0, picY = 0, picW = 0, picH = 0, spoilt = 0, slow = 0;
        nint lastSheet = 0;
        bool legacyNav = GraphicsProfile.Compatible && mind is NavBrain;
        double lastResize = -1, slidingUntil = -1;
        void Recover()
        {
            waiting = false;
            draw.Dispose();
            if (++fails >= 2 || legacyNav) GraphicsProfile.Software = true;
            Thread.Sleep(Math.Min(500, fails * 100));
            draw = CreateDrawer();
            draw.Surface.Economy = true;
            spoilt = slow = 0;
        }
        try
        {
            while (!stop)
            {
                Native.WaitScreen();
                if (waiting)
                {
                    // This worker submitted the picture a refresh ago. If it is slightly
                    // late, finish reading it here instead of missing another refresh.
                    double r0 = clock.Elapsed.TotalMilliseconds;
                    bool ready = win.TryResize(picW, picH, reuse: true);
                    int got;
                    try { got = ready ? draw.Read(win.Bits, win.Stride, true) : -1; }
                    catch (SharpGen.Runtime.SharpGenException) { got = -1; }
                    waiting = false;
                    double readMs = clock.Elapsed.TotalMilliseconds - r0;
                    if (got == 1 && win.Present(picX, picY))
                    {
                        if (Trace is { } tr) lock (tr) tr.Add((Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, picX, picY));
                        if (!shown) { shown = true; if (zoo.Set.Top) Top(true); win.Show(true); }
                        frames++; spoilt = fails = 0;
                        slow = readMs > 4 ? slow + 1 : Math.Max(0, slow - 1);
                        if (slow >= 12) draw.Surface.Economy = true;
                    }
                    else
                    {
                        // Windows retains its last good picture, including its position.
                        damaged++;
                        // A damaged pose can leave only the floor shadow. Keep
                        // the previous complete picture and recover the device.
                        // Do not permanently stop retrying if the driver stays
                        // unavailable through the first few attempts.
                        if (ready && got != 1 && ++spoilt >= (fails < 3 ? 3 : 120)) Recover();
                    }
                    spent += clock.Elapsed.TotalMilliseconds - r0;
                }
                double now = clock.Elapsed.TotalSeconds; tick += (Math.Clamp(now - lastWake, .003, .04) - tick) * .03; lastWake = now;
                if (now - look > .5)
                {
                    look = now; bool full = Native.FullScreen(win.Handle); full |= Hidden;
                    if (full != away) { away = full; win.Show(!away && shown); last = now; }
                    else if (!away && shown && !Native.Seen(win.Handle)) win.Show(true);
                    nint sheet = zoo.Crew.Sheets.Front;
                    bool changed = sheet != lastSheet; lastSheet = sheet;
                    if (zoo.Set.Top && !away && (zoo.Crew.Front is null || changed)) Top(true);
                    first = false;
                    var a = Native.WorkArea((int)mind.Position.X, (int)mind.Position.Y); double sc = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)
                        ? LayeredWindow.GetDpiForWindow(win.Handle) / 96.0
                        : Native.Scale((a.L + a.R) / 2, (a.T + a.B) / 2); lock (mind) { mind.Area = (a.L, a.T, a.R, a.B); if (sc > 0 && sc != scale) { scale = sc; Measure(); } }
                }
                bool lead = zoo.Crew.Front == mind; if (lead && !first && !away) { if (zoo.Set.Top) Top(true); if (zoo.Crew.Of(mind) is { } d) { nint over = win.Handle; foreach (var m in d.Cast) if (m != mind && m.Handle != 0) { if (Native.Under(over) != m.Handle) Native.SetWindowPos(m.Handle, over, 0, 0, 0, 0, 0x4013); over = m.Handle; } } } first = lead; // in a common scene the right one is in front
                if (away) { waiting = false; Thread.Sleep(300); Interlocked.Exchange(ref strokes, 0); continue; }
                var c = Native.Cursor;

                int keys = Interlocked.Exchange(ref strokes, 0);

                // up to about 120 pictures a second while something moves, 60 at rest, 30 asleep
                double rate = 1 / tick, goal = mind.Asleep ? 30 : mind.Lively ? 120 : 60; int every = Math.Max(1, (int)Math.Round(rate / goal)); if (++skip < every || waiting) { if (keys > 0) lock (mind) mind.Typed(keys); continue; } skip = 0;
                double dt = now - last; last = now; float x, y; int size;
                lock (mind) { if (mind.Dragged && Trace is null) mind.DragTo = new Vector2(c.X, c.Y) + grab; mind.Typed(keys); zoo.Crew.Before(mind); mind.Step((float)dt, new(c.X, c.Y)); zoo.Crew.After(mind); size = (int)mind.Size; x = mind.Position.X; y = mind.Position.Y; }
                double t0 = clock.Elapsed.TotalMilliseconds;
                if (size != picH)
                {
                    if (now - lastResize < .25) slidingUntil = now + .25;
                    lastResize = now;
                }
                picW = (int)(size * kind.Aspect); picH = size;
                float left = x - picW / 2f, top = y - picH / 2f;
                picX = (int)MathF.Round(left); picY = (int)MathF.Round(top);
                try
                {
                    // Avoid allocating oversized antialiasing targets at every
                    // intermediate slider value. Restore full quality at rest.
                    draw.Surface.Resize(picW, picH, now < slidingUntil);
                    draw.Surface.PixelOffset = new(left - picX, top - picY);
                    draw.Render();
                    waiting = true;
                }
                catch (SharpGen.Runtime.SharpGenException) when (fails < 4) { Recover(); continue; }
                spent += clock.Elapsed.TotalMilliseconds - t0; if (now - second >= 1) { Fps = frames / (now - second); DrawMs = spent / Math.Max(1, frames); if (stats is not null && (frames > 0 && lines < 20 || mind.State == "Type" && lines < 60) && lines++ >= 0) File.AppendAllText(stats, $"{Fps:0.0} fps of {rate:0} Hz, picture {DrawMs:0.0} ms, {mind.State}, damaged {damaged}, cpu {Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds:0.0} s\n"); second = now; frames = 0; spent = 0; }
            }
        }
        finally { draw.Dispose(); }
    }
}

/// <summary>Turns moments of keyboard events into strokes. Each press makes two events, down and up; a key that is held repeats evenly and does not count.</summary>
internal sealed class KeyRhythm
{
    private int last = int.MinValue / 2, count, even;
    public bool Stroke(int time)
    {
        int gap = unchecked(time - last); last = time; if (gap is > 450 or < 0) { count = 0; even = 0; } even = gap is >= 22 and <= 48 ? even + 1 : 0; return count++ % 2 == 0 && even < 5;
    }
}

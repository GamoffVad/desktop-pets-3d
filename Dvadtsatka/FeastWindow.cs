using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
namespace Dvadtsatka;

/// <summary>One click-through snow layer. Older drivers use a premultiplied BGRA bitmap instead of a DirectComposition swap chain.</summary>
internal sealed unsafe class SnowSheet : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WNDCLASSEX { public int Size; public uint Style; public nint Proc; public int A, B; public nint Instance, Icon, Cursor, Back; public string? Menu; public string Name; public nint Small; }
    private delegate nint WndProc(nint w, uint m, nint a, nint b); [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX c); [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint w, uint m, nint a, nint b); [DllImport("user32.dll")] private static extern bool DestroyWindow(nint w); [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint w, uint key, byte alpha, uint flags); [DllImport("user32.dll")] private static extern bool ShowWindow(nint w, int c);
    [DllImport("dcomp.dll")] private static extern int DCompositionCreateDevice(nint dxgi, in Guid id, out nint device); private static readonly Guid Id = new("C37EA93A-E7AA-450D-B16F-9746CB0407F3"); private static int made;
    private static int Call(nint o, int slot) => ((delegate* unmanaged<nint, int>)(*(nint**)o)[slot])(o); private static int Call(nint o, int slot, nint a) => ((delegate* unmanaged<nint, nint, int>)(*(nint**)o)[slot])(o, a);
    private LayeredWindow? bitmap;
    private readonly string title;
    public bool UsesBitmap => bitmap != null;
    public void Invalidate() => previous = null;
    private (int X, int Y, int W, int H)? geometry;
    private SnowRect? previous, current, dirty;
    private readonly WndProc? keep; private nint comp, target, visual; private readonly ID3D11Device device; private IDXGISwapChain1? chain; private ID3D11RenderTargetView? view; public nint Handle { get; private set; } public int W { get; private set; } public int H { get; private set; }
    private static void Good(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    public SnowSheet(ID3D11Device d, string title)
    {
        device = d; this.title = title;
        if (GraphicsProfile.Compatible)
        {
            bitmap = new LayeredWindow(title, clickThrough: true);
            Handle = bitmap.Handle;
            return;
        }
        keep = (w, m, a, b) => m == 0x0084 ? -1 : m == 0x0021 ? 3 : DefWindowProc(w, m, a, b); var c = new WNDCLASSEX { Size = Marshal.SizeOf<WNDCLASSEX>(), Proc = Marshal.GetFunctionPointerForDelegate(keep), Name = "DvadtsatkaSnow" + Interlocked.Increment(ref made) }; if (RegisterClassEx(ref c) == 0) throw new InvalidOperationException("снег: " + Marshal.GetLastWin32Error());
        Handle = CreateWindowEx(0x00200000 | 0x00080000 | 0x20 | 0x08000000 | 0x80, c.Name, title, 0x80000000, 0, 0, 1, 1, 0, 0, 0, 0); if (Handle == 0) throw new InvalidOperationException("снег: " + Marshal.GetLastWin32Error()); SetLayeredWindowAttributes(Handle, 0, 255, 2);
        using var g = d.QueryInterface<IDXGIDevice>(); Good(DCompositionCreateDevice(g.NativePointer, Id, out comp)); nint t; Good(((delegate* unmanaged<nint, nint, int, nint*, int>)(*(nint**)comp)[6])(comp, Handle, 1, &t)); target = t; nint v; Good(((delegate* unmanaged<nint, nint*, int>)(*(nint**)comp)[7])(comp, &v)); visual = v; Good(Call(target, 3, visual));
    }
    private ID3D11RenderTargetView Size(int w, int h)
    {
        if (view is not null && w == W && h == H) return view; W = w; H = h; view?.Dispose(); view = null; if (chain is null) { using var g = device.QueryInterface<IDXGIDevice>(); using var a = g.GetAdapter(); using var f = a.GetParent<IDXGIFactory2>(); chain = f.CreateSwapChainForComposition(device, new SwapChainDescription1((uint)w, (uint)h, Format.B8G8R8A8_UNorm, false, Usage.RenderTargetOutput, 2, Scaling.Stretch, SwapEffect.FlipSequential, Vortice.DXGI.AlphaMode.Premultiplied, SwapChainFlags.None)); Good(Call(visual, 15, chain.NativePointer)); Good(Call(comp, 3)); }
        else chain.ResizeBuffers(2, (uint)w, (uint)h, Format.B8G8R8A8_UNorm, SwapChainFlags.None).CheckError(); using var b = chain.GetBuffer<ID3D11Texture2D>(0); return view = device.CreateRenderTargetView(b);
    }
    public void Draw(FeastRenderer renderer, Air air, bool front, int w, int h)
    {
        if (bitmap == null) renderer.Render(air, front, Size(w, h));
        else
        {
            bitmap.Resize(w, h);
            current = air.Active;
            // A full first frame initializes the DIB. Include the old extent
            // thereafter, so a thrown pet cannot leave stale pixels behind.
            dirty = W == w && H == h && current is { } now && previous is { } old ? old.Union(now).Clip(w, h) : null;
            W = w; H = h;
            renderer.QueuePixels(air, front, dirty);
        }
    }

    public bool Read(FeastRenderer renderer, bool front, bool plain)
    {
        if (bitmap == null) return true;
        renderer.ReadPixels(front, bitmap.Bits, bitmap.Stride, dirty);
        var b = dirty ?? new SnowRect(0, 0, W, H);
        return Healthy(bitmap.Bits + b.T * bitmap.Stride + b.L * 4, bitmap.Stride, b.Width, b.Height, plain);
    }

    // Sample the bitmap after the copy, not the driver's mapped GPU memory.
    // Transparent pixels cannot contain colour. A sheet consisting almost
    // entirely of strong green is invalid even with a decorated tree.
    internal static bool Healthy(nint pixels, int stride, int w, int h, bool plain)
    {
        int visible = 0, saturated = 0, green = 0, invalid = 0;
        for (int y = 2; y < h; y += 5)
        {
            byte* row = (byte*)pixels + y * stride;
            for (int x = y / 5 % 5; x < w; x += 5)
            {
                byte* p = row + x * 4;
                int b = p[0], g = p[1], r = p[2], a = p[3];
                int high = Math.Max(b, Math.Max(g, r));
                if (high > a + 1 && ++invalid >= 4) return false;
                if (a < 18) continue;
                visible++;
                if (high - Math.Min(b, Math.Min(g, r)) > a * .55f) saturated++;
                if (g > 3 * Math.Max(r, b) && g > a * .5f) green++;
            }
        }
        return visible < 16 || (green * 4 < visible * 3 && (!plain || saturated * 2 < visible));
    }

    public void Present(int left, int top)
    {
        var rect = (left, top, W, H);
        if (bitmap != null)
        {
            if (!bitmap.Present(left, top, geometry == rect ? dirty : null))
                throw new InvalidOperationException("Windows не вывела слой снега.");
            geometry = rect;
            previous = current;
            return;
        }
        if (geometry != rect && Native.SetWindowPos(Handle, 0, left, top, W, H, 0x0014 | 0x4000)) geometry = rect;
        chain!.Present(0, PresentFlags.None).CheckError();
    }
    public void Show(bool on) => Native.Appear(Handle, on);
    public void SwitchToBitmap()
    {
        if (bitmap != null) return;
        var replacement = new LayeredWindow(title, clickThrough: true);
        ReleaseComposition();
        bitmap = replacement;
        Handle = replacement.Handle;
        geometry = null;
        previous = current = dirty = null;
    }
    public void Dispose()
    {
        if (bitmap != null) { bitmap.Free(); bitmap.Destroy(); }
        else ReleaseComposition();
    }
    private void ReleaseComposition() { view?.Dispose(); if (visual != 0) Call(visual, 15, 0); if (comp != 0) Call(comp, 3); chain?.Dispose(); foreach (nint x in new[] { visual, target, comp }) if (x != 0) Marshal.Release(x); visual = target = comp = 0; DestroyWindow(Handle); GC.KeepAlive(keep); }
}

/// <summary>Snow, the tree and the fire of the New Year story, on a thread of its own: one sheet behind the pets and one before them. Between the stories, in winter, it lets a little snow fall round the pets. When there is nothing to show it holds nothing.</summary>
internal sealed class SnowLayer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct MSG { public nint W; public uint M; public nint A, B; public uint T; public int X, Y; } [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG m, nint w, uint a, uint b, uint how); [DllImport("user32.dll")] private static extern nint DispatchMessage(ref MSG m); [DllImport("user32.dll")] private static extern nint GetWindow(nint w, uint c); [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetLong(nint w, int i);
    private readonly Company crew; private readonly Thread thread; private volatile bool stop; /// <summary>0 no snow between the stories, 1 a little, 2 much; and whether the pets are hidden.</summary>
    public volatile int Winter; public volatile bool Hidden; public Action<string, float, float>? Noise; internal double Ms, Fps; internal int Frames; internal string? Bad; internal string State = "idle"; public string? Stats;
    public SnowLayer(Company c) { crew = c; crew.WinterReady = false; thread = new(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Снег" }; thread.SetApartmentState(ApartmentState.STA); thread.Start(); }
    public void Dispose() { stop = true; thread.Join(3000); }

    private readonly SnowPlay play0 = new(); private SnowHeap heap = new(); /* they outlive a pause: a snowman is still there afterwards */
    private void Loop()
    {
        int fails = 0;
        while (!stop)
        {
            try
            {
                if (!Wanted()) { State = "idle"; Thread.Sleep(120); continue; }
                try { Run(); }
                finally { crew.WinterReady = false; crew.Sheets = default; }
                fails = 0;
            }
            catch (Exception e) when (e is SharpGen.Runtime.SharpGenException or COMException or InvalidOperationException
                or DllNotFoundException or EntryPointNotFoundException or System.IO.IOException)
            {
                Bad = e.Message;
                Trace.WriteLine("снег: " + e);
                if (++fails > 3) { Company.Layer = false; return; }
                if (fails >= 2) GraphicsProfile.Software = true;
                for (int i = 0; i < 15 && !stop; i++) Thread.Sleep(100);
            }
        }
    }
    private bool Wanted() => !Hidden && (crew.Now is { Kind: Duo.Feast or Duo.Snow or Duo.Party } || Winter > 0 && crew.Look().All.Count > 0);

    private void Run()
    {
        bool whole = false, ending = false; var ground = new Air(); // the story lies in the snow of the whole screen; that snow stays when the story goes
        var watch = Stopwatch.StartNew(); using var r = new FeastRenderer(); using var back = new SnowSheet(r.Device, "Снег за питомцами"); using var front = new SnowSheet(r.Device, "Снег перед питомцами"); var story = new Story(r) { Noise = (n, x, l) => Noise?.Invoke(n, x, l) }; var a = new Air(); using var grip = new SnowGrip(); var play_ = play0; play_.Noise = (n, x, l) => Noise?.Invoke(n, x, l); play_.Tell = crew.Snow; SnowBed bed = default; List<Seen> seen = []; grip.Down = p => { Sounds.Asked(); play_.Take(bed, p, clockNow()); }; grip.Up = () => play_.Let(bed, seen, clockNow()); double clockNow() => watch.Elapsed.TotalSeconds; var clock = watch; double last = 0, order = -1, empty = 0, born = clock.Elapsed.TotalSeconds, gone = -1, second = 0, spent = 0, tick = 1 / 60.0, wake = 0; int frames = 0, skip = 0; bool shown = false, away = false; Duet? play = null; (Seen R, Seen V, Seen C)? cast = null; int left = 0, top = 0, w = 0, h = 0; float scale = 1;
        crew.WinterReady = true;
        int badFrames = 0, slowFrames = 0;
        bool queued = false, plain = false;
        void Publish()
        {
            // Complete both copies before showing either one, with their original
            // geometry. This runs before the next change of scene or window size.
            if (!back.Read(r, false, plain) || !front.Read(r, true, plain))
            {
                back.Invalidate(); front.Invalidate();
                if (++badFrames < 3) return;
                GraphicsProfile.Software = true;
                throw new InvalidOperationException("Видеодрайвер вернул повреждённый слой снега.");
            }
            badFrames = 0;
            back.Present(left, top); front.Present(left, top);
            frames++; Frames++;
            if (!shown)
            {
                shown = true; Between(); Tell();
                back.Show(true); front.Show(true); Between();
            }
        }
        while (!stop)
        {
            Native.WaitScreen();
            while (PeekMessage(out var m, 0, 0, 0, 1)) DispatchMessage(ref m);
            if (queued)
            {
                queued = false;
                double start = clock.Elapsed.TotalMilliseconds;
                if (!Hidden && !away) Publish();
                spent += clock.Elapsed.TotalMilliseconds - start;
            }
            double t = clock.Elapsed.TotalSeconds; tick += (Math.Clamp(t - wake, .003, .04) - tick) * .03; wake = t; var (d, all, now) = crew.Look(); if (d is not { Kind: Duo.Feast or Duo.Snow or Duo.Party }) d = null; seen = all;
            if (Hidden) { play_.Rest(); grip.Cover(play_, default, false); if (shown) { back.Show(false); front.Show(false); shown = false; Tell(); } if ((empty += t - last) > 4) return; last = t; Thread.Sleep(100); continue; }
            Seen? Who(string id) => all.FirstOrDefault(s => s.Id == id);
            if (d is { T0: not null } && d != play && Who("robot") is { } r0 && Who("navigator") is { } v0 && Who("rover") is { } c0) { play = d; story.Again(); gone = -1; cast = (r0, v0, c0); var ar = c0.Area; whole = MathF.Abs(c0.At.Y + c0.Feet - ar.B) < 4 * c0.Px; ending = false; float q = c0.Px, mid = d.Meet + d.Side * (Story.HomeX - Story.NavX) / 2 * q; scale = (float)Native.Scale((int)d.Meet, (int)c0.At.Y); w = whole ? (int)(ar.R - ar.L) : (int)Math.Min(ar.R - ar.L, Math.Max(2 * (Story.NavX + Story.HomeX + 170) / 2 * q + 60, 1100 * scale)); h = (int)(ar.B - ar.T); left = (int)Math.Clamp(mid - w / 2f, ar.L, ar.R - w); top = (int)ar.T; }
            float rate = (float)(1 / tick);
            int goal = back.UsesBitmap ? 60 : play is not null || play_.Busy ? 120 : 60;
            int every = Math.Max(1, (int)MathF.Round(rate / goal)); if (Ms > 9 && every < 2 && rate > 70) every = 2; if (++skip < every) continue; skip = 0; double dt = t - last; last = t;
            if (t - order > .25) { order = t; bool full = back.Handle != 0 && Native.FullScreen(front.Handle); if (full != away) { away = full; if (full) { play_.Rest(); grip.Cover(play_, default, false); } back.Show(!away && shown); front.Show(!away && shown); } Tell(); } if (away) { Thread.Sleep(150); if (play is not null && d is null) play = null; continue; }
            if (play is not null)
            {
                State = play.Kind.ToString(); if (d == play) { if (Who("robot") is { } x && Who("navigator") is { } y && Who("rover") is { } z) cast = (x, y, z); } else if (gone < 0) gone = t; var (rr, vv, cc) = cast!.Value; float at = (float)(now - play.T0!.Value); a.Middle = 0; story.Fill(a, play, Math.Max(0, at), rr, vv, cc, now, new(left, top), w, h, scale); bool stays = whole && Winter > 0; var near = stays ? all.Where(s => s.Area == cc.Area).Take(8).ToArray() : []; stays &= near.Length > 0; SnowBed desk = stays ? heap.Step(near, cc.Area, t, true) : default; if (whole) a.Spread(w, desk.High); if (play.Kind == Duo.Party) a.Fall = !stays ? 0 : Winter > 1 ? 1.5f : .55f; if (stays) a.Fade *= Math.Clamp(at / 1.2f, 0, 1); if (gone >= 0) { a.Fade *= Math.Clamp(1 - (float)(t - gone) / .9f, 0, 1); if (t - gone > .9 || at >= play.Length) { play = null; play_.Rest(); grip.Cover(play_, default, false); if (!stays) { heap = new(); born = t; } continue; } } empty = 0; bed = new(left + a.X + a.Middle * a.Q, top + a.Y, a.Q, a.Half, gone >= 0 && !stays ? 0 : a.Drift, cc.Area); if (gone >= 0) play_.Let(bed, all, t); Play(new(Native.Cursor.X, Native.Cursor.Y), all, now, t, true); if (stays && a.Fade < .999f) { if (at > 2 && !ending) { ending = true; born = t; } ground.DesktopSnow(desk, near, play_, scale, (float)(t - born), Winter > 1); ground.Active = null; play_.Fill(ground, new(left, top), near, t, now); a.Under = ground; }
            }
            else if (Winter > 0 && all.Count > 0 && d is null)
            {   // a little snow round the pets only
                State = "snow";
                var ar = all[0].Area;
                var near = all.Where(s => s.Area == ar).Take(8).ToArray();
                // Both transparent windows stay anchored to the desktop.
                // Moving and resizing the swap chains together used to stretch
                // the old heap for one refresh at each 160-pixel boundary.
                left = (int)ar.L; top = (int)ar.T;
                w = Math.Max(1, (int)ar.R - left); h = Math.Max(1, (int)ar.B - top);
                scale = (float)Native.Scale(left + w / 2, top + h / 2);
                bed = heap.Step(near, ar, t);
                a.DesktopSnow(bed, near, play_, scale, (float)(t - born), Winter > 1);
                empty = 0;
                Play(new(Native.Cursor.X, Native.Cursor.Y), near, now, t, false);
            }
            else { a.Clear(); if (d is null && Winter == 0) play_.Clear(); else play_.Rest(); grip.Cover(play_, default, false); if (shown) { back.Show(false); front.Show(false); shown = false; Tell(); } State = "waiting"; if (d is null && (empty += dt) > 5) return; Thread.Sleep(30); continue; }
            double t0 = clock.Elapsed.TotalMilliseconds;
            r.Resize(w, h, desktop: a.Round);
            back.Draw(r, a, false, w, h);
            front.Draw(r, a, true, w, h);
            r.Device.ImmediateContext.Flush();
            plain = !a.Tree && a.Sky == default && a.Things.Count == 0 && a.Shots.Count == 0 && a.Spots.Count == 0;
            // Leave a refresh for the GPU to finish, just like Pet.DrawLoop.
            // There is no blocking readback on DirectComposition.
            if (back.UsesBitmap) queued = true;
            else Publish();
            double drawTime = clock.Elapsed.TotalMilliseconds - t0;
            spent += drawTime;
            if (!back.UsesBitmap)
            {
                // A composition queue can stall, especially on older or hybrid
                // adapters. Only persistent stalls warrant changing the output.
                slowFrames = drawTime > 30 ? slowFrames + 1 : Math.Max(0, slowFrames - 1);
                if (slowFrames >= 6)
                {
                    r.Device.ImmediateContext.ClearState();
                    back.SwitchToBitmap(); front.SwitchToBitmap();
                    r.Simple = true;
                    shown = false; Tell();
                }
            }
            if (shown && t - order < .001) Between();
            if (t - second > 1) { Fps = frames / (t - second); Ms = spent / Math.Max(1, frames); second = t; frames = 0; spent = 0; if (Stats is not null) System.IO.File.AppendAllText(Stats, $"{State} {Fps:0} fps, {Ms:0.0} ms, {w}x{h}, sound {(Sounds.Playing ? "plays" : "-")} {Sounds.Bad} {Bad}\n"); }
        }
        void Play(Vector2 mouse, IReadOnlyList<Seen> pets, double now, double t, bool calm) { play_.Step(bed, mouse, pets, t, now, calm); play_.Fill(a, new(left, top), pets, t, now); grip.Cover(play_, bed, shown && !away); }
        void Tell() => crew.Sheets = shown && !away ? (front.Handle, back.Handle, grip.Handle) : default;
        void Between()
        {   // the pets lie between the two sheets, wherever they are among the other windows
            var pets = crew.Windows(); if (pets.Count == 0) return; var set = pets.ToHashSet(); nint high = 0, low = 0; int seen = 0; for (nint x = GetWindow(pets[0], 0), i = 0; x != 0 && i < 4000 && seen < pets.Count; x = GetWindow(x, 2), i++) if (set.Contains(x)) { if (high == 0) high = x; low = x; seen++; } if (high == 0) return;
            if (GetWindow(low, 2) != grip.Handle) Native.SetWindowPos(grip.Handle, low, 0, 0, 0, 0, 0x4013); if (GetWindow(grip.Handle, 2) != back.Handle) Native.SetWindowPos(back.Handle, grip.Handle, 0, 0, 0, 0, 0x4013); nint over = GetWindow(high, 3); if (over == front.Handle) return; bool topmost = (GetLong(high, -20) & 8) != 0; if (over == 0 || !topmost && (GetLong(over, -20) & 8) != 0) over = topmost ? -1 : -2; Native.SetWindowPos(front.Handle, over, 0, 0, 0, 0, 0x4013);
        }
    }
}

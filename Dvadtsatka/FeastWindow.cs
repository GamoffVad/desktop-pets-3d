using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
namespace Dvadtsatka;

/// <summary>A picture with transparency that Windows lays over the desktop by itself: the mouse goes through it, nothing is read back from the video card.</summary>
internal sealed unsafe class SnowSheet : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WNDCLASSEX { public int Size; public uint Style; public nint Proc; public int A, B; public nint Instance, Icon, Cursor, Back; public string? Menu; public string Name; public nint Small; }
    private delegate nint WndProc(nint w, uint m, nint a, nint b); [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX c); [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint w, uint m, nint a, nint b); [DllImport("user32.dll")] private static extern bool DestroyWindow(nint w); [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint w, uint key, byte alpha, uint flags); [DllImport("user32.dll")] private static extern bool ShowWindow(nint w, int c);
    [DllImport("dcomp.dll")] private static extern int DCompositionCreateDevice(nint dxgi, in Guid id, out nint device); private static readonly Guid Id = new("C37EA93A-E7AA-450D-B16F-9746CB0407F3"); private static int made;
    private static int Call(nint o, int slot) => ((delegate* unmanaged<nint, int>)(*(nint**)o)[slot])(o); private static int Call(nint o, int slot, nint a) => ((delegate* unmanaged<nint, nint, int>)(*(nint**)o)[slot])(o, a);
    private readonly WndProc keep; private nint comp, target, visual; private readonly ID3D11Device device; private IDXGISwapChain1? chain; private ID3D11RenderTargetView? view; public nint Handle { get; } public int W { get; private set; } public int H { get; private set; }
    private static void Good(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    public SnowSheet(ID3D11Device d, string title)
    {
        device = d; keep = (w, m, a, b) => m == 0x0084 ? -1 : m == 0x0021 ? 3 : DefWindowProc(w, m, a, b); var c = new WNDCLASSEX { Size = Marshal.SizeOf<WNDCLASSEX>(), Proc = Marshal.GetFunctionPointerForDelegate(keep), Name = "DvadtsatkaSnow" + Interlocked.Increment(ref made) }; if (RegisterClassEx(ref c) == 0) throw new InvalidOperationException("снег: " + Marshal.GetLastWin32Error());
        Handle = CreateWindowEx(0x00200000 | 0x00080000 | 0x20 | 0x08000000 | 0x80, c.Name, title, 0x80000000, 0, 0, 1, 1, 0, 0, 0, 0); if (Handle == 0) throw new InvalidOperationException("снег: " + Marshal.GetLastWin32Error()); SetLayeredWindowAttributes(Handle, 0, 255, 2);
        using var g = d.QueryInterface<IDXGIDevice>(); Good(DCompositionCreateDevice(g.NativePointer, Id, out comp)); nint t; Good(((delegate* unmanaged<nint, nint, int, nint*, int>)(*(nint**)comp)[6])(comp, Handle, 1, &t)); target = t; nint v; Good(((delegate* unmanaged<nint, nint*, int>)(*(nint**)comp)[7])(comp, &v)); visual = v; Good(Call(target, 3, visual));
    }
    public ID3D11RenderTargetView Size(int w, int h)
    {
        if (view is not null && w == W && h == H) return view; W = w; H = h; view?.Dispose(); view = null; if (chain is null) { using var g = device.QueryInterface<IDXGIDevice>(); using var a = g.GetAdapter(); using var f = a.GetParent<IDXGIFactory2>(); chain = f.CreateSwapChainForComposition(device, new SwapChainDescription1((uint)w, (uint)h, Format.B8G8R8A8_UNorm, false, Usage.RenderTargetOutput, 2, Scaling.Stretch, SwapEffect.FlipSequential, Vortice.DXGI.AlphaMode.Premultiplied, SwapChainFlags.None)); Good(Call(visual, 15, chain.NativePointer)); Good(Call(comp, 3)); }
        else chain.ResizeBuffers(2, (uint)w, (uint)h, Format.B8G8R8A8_UNorm, SwapChainFlags.None).CheckError(); using var b = chain.GetBuffer<ID3D11Texture2D>(0); return view = device.CreateRenderTargetView(b);
    }
    public void Present() => chain!.Present(0, PresentFlags.None).CheckError(); public void Show(bool on) => ShowWindow(Handle, on ? 4 : 0);
    public void Dispose() { view?.Dispose(); if (visual != 0) Call(visual, 15, 0); if (comp != 0) Call(comp, 3); chain?.Dispose(); foreach (nint x in new[] { visual, target, comp }) if (x != 0) Marshal.Release(x); visual = target = comp = 0; DestroyWindow(Handle); GC.KeepAlive(keep); }
}

/// <summary>Snow, the tree and the fire of the New Year story, on a thread of its own: one sheet behind the pets and one before them. Between the stories, in winter, it lets a little snow fall round the pets. When there is nothing to show it holds nothing.</summary>
internal sealed class SnowLayer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct MSG { public nint W; public uint M; public nint A, B; public uint T; public int X, Y; } [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG m, nint w, uint a, uint b, uint how); [DllImport("user32.dll")] private static extern nint DispatchMessage(ref MSG m); [DllImport("user32.dll")] private static extern nint GetWindow(nint w, uint c); [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetLong(nint w, int i);
    private readonly Company crew; private readonly Thread thread; private volatile bool stop; /// <summary>0 no snow between the stories, 1 a little, 2 much; and whether the pets are hidden.</summary>
    public volatile int Winter; public volatile bool Hidden; public Action<string, float, float>? Noise; internal double Ms, Fps; internal int Frames; internal string? Bad; internal string State = "idle"; public string? Stats;
    public SnowLayer(Company c) { crew = c; thread = new(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Снег" }; thread.SetApartmentState(ApartmentState.STA); thread.Start(); }
    public void Dispose() { stop = true; thread.Join(3000); }

    private readonly SnowPlay play0 = new(); private SnowHeap heap = new(); /* they outlive a pause: a snowman is still there afterwards */
    private void Loop() { int fails = 0; while (!stop) { try { if (!Wanted()) { State = "idle"; Thread.Sleep(120); continue; } try { Run(); } finally { crew.Sheets = default; } fails = 0; } catch (Exception e) when (e is SharpGen.Runtime.SharpGenException or COMException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or System.IO.IOException) { Bad = e.Message; Trace.WriteLine("снег: " + e); if (++fails > 3) { Company.Layer = false; return; } for (int i = 0; i < 15 && !stop; i++) Thread.Sleep(100); } } }
    private bool Wanted() => !Hidden && (crew.Now is { Kind: Duo.Feast or Duo.Snow } || Winter > 0 && crew.Look().All.Count > 0);

    private void Run()
    {
        var watch = Stopwatch.StartNew(); using var r = new FeastRenderer(); using var back = new SnowSheet(r.Device, "Снег за питомцами"); using var front = new SnowSheet(r.Device, "Снег перед питомцами"); var story = new Story(r) { Noise = (n, x, l) => Noise?.Invoke(n, x, l) }; var a = new Air(); using var grip = new SnowGrip(); var play_ = play0; play_.Noise = (n, x, l) => Noise?.Invoke(n, x, l); play_.Tell = crew.Snow; SnowBed bed = default; List<Seen> seen = [];  double wide = -9; grip.Down = p => { Sounds.Asked(); play_.Take(bed, p, clockNow()); }; grip.Up = () => play_.Let(bed, seen, clockNow()); double clockNow() => watch.Elapsed.TotalSeconds; var clock = watch; double last = 0, order = -1, empty = 0, born = clock.Elapsed.TotalSeconds, gone = -1, second = 0, spent = 0, tick = 1 / 60.0, wake = 0; int frames = 0, skip = 0; bool shown = false, away = false; Duet? play = null; (Seen R, Seen V, Seen C)? cast = null; int left = 0, top = 0, w = 0, h = 0; float scale = 1;
        while (!stop)
        {
            Native.WaitScreen(); while (PeekMessage(out var m, 0, 0, 0, 1)) DispatchMessage(ref m); double t = clock.Elapsed.TotalSeconds; tick += (Math.Clamp(t - wake, .003, .04) - tick) * .03; wake = t; var (d, all, now) = crew.Look(); if (d is not { Kind: Duo.Feast or Duo.Snow }) d = null; seen = all;
            if (Hidden) { play_.Rest(); grip.Cover(play_, default, false); if (shown) { back.Show(false); front.Show(false); shown = false; Tell(); } if ((empty += t - last) > 4) return; last = t; Thread.Sleep(100); continue; }
            Seen? Who(string id) => all.FirstOrDefault(s => s.Id == id);
            if (d is { T0: not null } && d != play && Who("robot") is { } r0 && Who("navigator") is { } v0 && Who("rover") is { } c0) { play = d; story.Again(); gone = -1; cast = (r0, v0, c0); var ar = c0.Area; float q = c0.Px, mid = d.Meet + d.Side * (Story.HomeX - Story.NavX) / 2 * q; scale = (float)Native.Scale((int)d.Meet, (int)c0.At.Y); w = (int)Math.Min(ar.R - ar.L, Math.Max(2 * (Story.NavX + Story.HomeX + 170) / 2 * q + 60, 1100 * scale)); h = (int)(ar.B - ar.T); left = (int)Math.Clamp(mid - w / 2f, ar.L, ar.R - w); top = (int)ar.T; }
            float rate = (float)(1 / tick); int every = Math.Max(1, (int)MathF.Round(rate / (play is not null || play_.Busy ? 120 : 60))); if (Ms > 9 && every < 2 && rate > 70) every = 2; if (++skip < every) continue; skip = 0; double dt = t - last; last = t;
            if (t - order > .25) { order = t; bool full = back.Handle != 0 && Native.FullScreen(front.Handle); if (full != away) { away = full; if (full) { play_.Rest(); grip.Cover(play_, default, false); } back.Show(!away && shown); front.Show(!away && shown); } Tell(); } if (away) { Thread.Sleep(150); if (play is not null && d is null) play = null; continue; }
            if (play is not null)
            {
                State = play.Kind.ToString(); if (d == play) { if (Who("robot") is { } x && Who("navigator") is { } y && Who("rover") is { } z) cast = (x, y, z); } else if (gone < 0) gone = t; var (rr, vv, cc) = cast!.Value; float at = (float)(now - play.T0!.Value); a.Middle = 0; story.Fill(a, play, Math.Max(0, at), rr, vv, cc, now, new(left, top), w, h, scale); if (gone >= 0) { a.Fade *= Math.Clamp(1 - (float)(t - gone) / .9f, 0, 1); if (t - gone > .9 || at >= play.Length) { play = null; born = t; play_.Rest(); grip.Cover(play_, default, false); heap = new(); continue; } } empty = 0; bed = new(left + a.X + a.Middle * a.Q, top + a.Y, a.Q, a.Half, gone >= 0 ? 0 : a.Drift, cc.Area); if (gone >= 0) play_.Let(bed, all, t); Play(new(Native.Cursor.X, Native.Cursor.Y), all, now, t, true);
            }
            else if (Winter > 0 && all.Count > 0 && d is null)
            {   // a little snow round the pets only
                State = "snow"; var ar = all[0].Area; var near = all.Where(s => s.Area == ar).Take(8).ToArray(); scale = (float)Native.Scale((int)near[0].At.X, (int)near[0].At.Y); float l = float.MaxValue, rt = float.MinValue, tp = float.MaxValue; foreach (var s in near) { float rad = Radius(s); l = Math.Min(l, s.At.X - rad); rt = Math.Max(rt, s.At.X + rad); tp = Math.Min(tp, s.At.Y - rad * 1.15f); } bed = heap.Step(near, ar, t, play_.Held is not null); l = Math.Min(l, bed.X - bed.Half * bed.Q); rt = Math.Max(rt, bed.X + bed.Half * bed.Q); foreach (var b in play_.Balls) { l = Math.Min(l, b.P.X - b.R * bed.Q - 30); rt = Math.Max(rt, b.P.X + b.R * bed.Q + 30); } if (play_.Busy) wide = t; if (t - wide < 4) { l = ar.L; rt = ar.R; tp = ar.T; }
                const int grid = 160; int nl = (int)Math.Max(ar.L, MathF.Floor(l / grid) * grid), nr = (int)Math.Min(ar.R, MathF.Ceiling(rt / grid) * grid), nt = (int)Math.Max(ar.T, MathF.Floor(tp / grid) * grid), nb = (int)ar.B; if (nl < left || nr > left + w || nt < top || nb != top + h || nr - nl < w - 3 * grid || nt > top + 3 * grid && t - wide > 4) { left = nl; top = nt; w = Math.Max(64, nr - nl); h = Math.Max(64, nb - nt); }
                a.Clear(); a.Time = (float)(t - born); a.X = bed.X - left; a.Y = bed.Y - top; a.Q = bed.Q; a.Middle = 0; a.Half = bed.Half; a.Scale = scale; a.Fall = Winter == 1 ? .55f : 1.5f; a.FallFrom = 0; a.FallTo = 1e6f; a.Drift = bed.High; a.Fade = 1; a.Round = true; foreach (var s in near) a.Feet.Add(new(s.At.X - left, s.At.Y - top, Radius(s), 0)); foreach (var s in near) a.Tread(s, s.At.X - left); empty = 0; if (a.Feet.Count > 7) a.Feet.RemoveRange(7, a.Feet.Count - 7); Play(new(Native.Cursor.X, Native.Cursor.Y), near, now, t, false);
            }
            else { a.Clear(); if (d is null && Winter == 0) play_.Clear(); else play_.Rest(); grip.Cover(play_, default, false); if (shown) { back.Show(false); front.Show(false); shown = false; Tell(); } State = "waiting"; if (d is null && (empty += dt) > 5) return; Thread.Sleep(30); continue; }
            double t0 = clock.Elapsed.TotalMilliseconds; r.Resize(w, h); r.Render(a, false, back.Size(w, h)); r.Render(a, true, front.Size(w, h)); r.Device.ImmediateContext.Flush(); Native.SetWindowPos(back.Handle, 0, left, top, w, h, 0x0014 | 0x4000); Native.SetWindowPos(front.Handle, 0, left, top, w, h, 0x0014 | 0x4000); back.Present(); front.Present(); a.Round = false; frames++; Frames++; spent += clock.Elapsed.TotalMilliseconds - t0;
            if (!shown) { shown = true; Between(); Tell(); back.Show(true); front.Show(true); Between(); } else if (t - order < .001) Between(); if (t - second > 1) { Fps = frames / (t - second); Ms = spent / Math.Max(1, frames); second = t; frames = 0; spent = 0; if (Stats is not null) System.IO.File.AppendAllText(Stats, $"{State} {Fps:0} fps, {Ms:0.0} ms, {w}x{h}, sound {(Sounds.Playing ? "plays" : "-")} {Sounds.Bad} {Bad}\n"); }
        }
        void Play(Vector2 mouse, IReadOnlyList<Seen> pets, double now, double t, bool calm) { play_.Step(bed, mouse, pets, t, now, calm); play_.Fill(a, new(left, top), pets, t, now); grip.Cover(play_, bed, shown && !away); }
        static float Radius(Seen s) => Math.Max(s.Wide, 40) * s.Px * 3.1f;
        void Tell() => crew.Sheets = shown && !away ? (front.Handle, back.Handle, grip.Handle) : default;
        void Between()
        {   // the pets lie between the two sheets, wherever they are among the other windows
            var pets = crew.Windows(); if (pets.Count == 0) return; var set = pets.ToHashSet(); nint high = 0, low = 0; int seen = 0; for (nint x = GetWindow(pets[0], 0), i = 0; x != 0 && i < 4000 && seen < pets.Count; x = GetWindow(x, 2), i++) if (set.Contains(x)) { if (high == 0) high = x; low = x; seen++; } if (high == 0) return;
            if (GetWindow(low, 2) != grip.Handle) Native.SetWindowPos(grip.Handle, low, 0, 0, 0, 0, 0x4013); if (GetWindow(grip.Handle, 2) != back.Handle) Native.SetWindowPos(back.Handle, grip.Handle, 0, 0, 0, 0, 0x4013); nint over = GetWindow(high, 3); if (over == front.Handle) return; bool topmost = (GetLong(high, -20) & 8) != 0; if (over == 0 || !topmost && (GetLong(over, -20) & 8) != 0) over = topmost ? -1 : -2; Native.SetWindowPos(front.Handle, over, 0, 0, 0, 0, 0x4013);
        }
    }
}

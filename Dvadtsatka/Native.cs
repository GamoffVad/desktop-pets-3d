using System.Runtime.InteropServices;
namespace Dvadtsatka;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint w, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint w, out RECT r);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint w, char[] text, int max);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint w, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint m, ref MONITORINFO i);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint w, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint w, int i, nint v);

    [StructLayout(LayoutKind.Sequential)] private struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] private struct RAWINPUTHEADER { public uint Type, Size; public nint Device, Param; }
    [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(ref RAWINPUTDEVICE d, uint n, int size);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(nint input, uint what, out RAWINPUTHEADER h, ref uint size, uint header);
    [DllImport("user32.dll")] internal static extern int GetMessageTime();
    /// <summary>Asks Windows to tell the window that something happened on a keyboard. No hook, nothing is held up.</summary>
    internal static bool ListenKeys(nint w, bool on) { var d = new RAWINPUTDEVICE { Page = 1, Usage = 6, Flags = on ? 0x100u : 1u, Target = on ? w : 0 }; return RegisterRawInputDevices(ref d, 1, Marshal.SizeOf<RAWINPUTDEVICE>()); }
    /// <summary>Was it a real keyboard? Only the header of the message is requested (RID_HEADER): the key itself never gets into this program.</summary>
    internal static bool FromKeyboard(nint input) { uint size = (uint)Marshal.SizeOf<RAWINPUTHEADER>(); return GetRawInputData(input, 0x10000005, out var h, ref size, size) != uint.MaxValue && h.Type == 1 && h.Device != 0; }
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("winmm.dll")] internal static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] internal static extern uint timeEndPeriod(uint ms);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint w);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint w);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint w, int a, out RECT r, int size);
    /// <summary>Waits until the screen has been refreshed.</summary>
    internal static void WaitScreen() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); int r = DwmFlush(); if (r != 0 || System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds < .3) Thread.Sleep(4); }
    /// <summary>The window the person works in, to sit on its upper edge. Null when there is nothing suitable.</summary>
    internal static RECT? ActiveWindow(nint pet)
    {
        nint f = GetForegroundWindow(); if (f == 0 || f == pet || f == GetShellWindow() || !IsWindowVisible(f) || IsIconic(f)) return null; GetWindowThreadProcessId(f, out uint p); if (p == Environment.ProcessId) return null;
        return DwmGetWindowAttribute(f, 9, out var r, 16) == 0 && r.R - r.L > 300 && r.B - r.T > 200 ? r : null;
    }
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint w, out uint p);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(POINT p); [DllImport("user32.dll")] private static extern nint GetTopWindow(nint w); [DllImport("user32.dll")] private static extern nint GetWindow(nint w, uint c); [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")] private static extern int TextLength(nint w); [DllImport("user32.dll")] private static extern nint GetAncestor(nint w, uint f);
    internal static nint Above(nint w) => GetWindow(w, 3); internal static bool Seen(nint w) => IsWindowVisible(w); internal static bool IsTop(nint w) => (GetWindowLongPtr(w, -20) & 8) != 0; /// <summary>The next window below that is on the screen.</summary>
    internal static nint Under(nint w) { int i = 0; do w = GetWindow(w, 2); while (w != 0 && !IsWindowVisible(w) && ++i < 4000); return w; }
    /// <summary>A menu, a note, the settings or a dialog of this program: what the person reads and presses. The pets and the snow have window classes of their own.</summary>
    internal static bool Page(nint w)
    {
        if (!IsWindowVisible(w)) return false; GetWindowThreadProcessId(w, out uint p); if (p != Environment.ProcessId) return false;
        var name = new char[64]; int n = GetClassName(w, name, 64); string s = new string(name, 0, n); return s.StartsWith("HwndWrapper[", StringComparison.Ordinal) || s == "#32770" || s == "#32768";
    }
    /// <summary>The lowest of these windows among those that lie above all others, or 0.</summary>
    internal static nint LowestPage() { nint low = 0, w = GetTopWindow(0); for (int i = 0; w != 0 && i < 4000 && IsTop(w); i++, w = GetWindow(w, 2)) if (Page(w)) low = w; return low; }
    /// <summary>Does the first window lie somewhere above the second?</summary>
    internal static bool Over(nint a, nint b) { int i = 0; for (nint x = GetWindow(b, 3); x != 0 && i < 4000; x = GetWindow(x, 3), i++) if (x == a) return true; return false; }
    /// <summary>Shows or hides a window without moving it among the others: ShowWindow would lay it on top.</summary>
    internal static void Appear(nint w, bool on) => SetWindowPos(w, 0, 0, 0, 0, 0, on ? 0x4057u : 0x4097u);
    internal static nint Foreground => GetForegroundWindow(); internal static bool ForegroundIsMine { get { nint f = GetForegroundWindow(); if (f == 0) return false; GetWindowThreadProcessId(f, out uint p); return p == Environment.ProcessId; } } internal static nint WindowAtCursor => GetAncestor(WindowFromPoint(Cursor), 2);
    /// <summary>The person looks at the bare desktop: it has the focus and no window of a program lies above it.</summary>
    internal static bool DesktopInFront
    {
        get
        {
            var name = new char[64]; bool Desk(nint w) { int n = GetClassName(w, name, 64); return new string(name, 0, n) is "WorkerW" or "Progman"; } if (!Desk(GetForegroundWindow())) return false; nint w = GetTopWindow(0);
            for (int i = 0; w != 0 && i < 2000; i++, w = GetWindow(w, 2)) { if (!IsWindowVisible(w) || IsIconic(w)) continue; if (Desk(w)) return true; if (TextLength(w) == 0) continue; GetWindowThreadProcessId(w, out uint p); if (p == Environment.ProcessId || (GetWindowLongPtr(w, -20) & 8) != 0) continue; if (DwmGetWindowAttribute(w, 14, out var cloak, 4) == 0 && cloak.L != 0) continue; return false; } return false;
        }
    }
    internal static POINT Cursor => GetCursorPos(out var p) ? p : default;
    /// <summary>Not in Alt+Tab, never takes the keyboard from the program the person works in.</summary>
    internal static void MakeCompanion(nint w) => SetWindowLongPtr(w, -20, GetWindowLongPtr(w, -20) | 0x08000000 | 0x80);
    internal static bool ResetLayer(nint w)
    {
        const int Layered = 0x00080000;
        nint style = GetWindowLongPtr(w, -20);
        if (style == 0) return false;
        if ((style & Layered) != 0) SetWindowLongPtr(w, -20, style & ~Layered);
        // Keep no-activate, click-through and the window's current z-band.
        SetWindowLongPtr(w, -20, GetWindowLongPtr(w, -20) | Layered);
        return (GetWindowLongPtr(w, -20) & Layered) != 0;
    }
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint m, int kind, out uint x, out uint y);
    /// <summary>How much larger things are drawn on the screen at this point: 1, 1.25, 1.5...</summary>
    internal static double Scale(int x, int y)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(6, 3) &&
            GetDpiForMonitor(MonitorFromPoint(new POINT { X = x, Y = y }, 2), 0, out uint d, out _) == 0 && d > 0)
            return d / 96.0;
        return DesktopScale.Value;
    }
    // Windows 8.0 uses a single DPI for the whole desktop.
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(nint dc, int index);
    private static readonly Lazy<double> DesktopScale = new(() =>
    {
        nint dc = GetDC(0);
        if (dc == 0) return 1;
        try { int dpi = GetDeviceCaps(dc, 88); return dpi > 0 ? dpi / 96.0 : 1; }
        finally { ReleaseDC(0, dc); }
    });
    internal static RECT WorkArea(int x, int y) { var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(MonitorFromPoint(new POINT { X = x, Y = y }, 2), ref i); return i.Work; }

    /// <summary>A game or a film covers the whole screen where the pet lives.</summary>
    internal static bool FullScreen(nint pet)
    {
        if (SHQueryUserNotificationState(out int s) == 0 && s is 3 or 4 && !NavBrain.Parade) return true; // exclusive Direct3D or presentation
        nint f = GetForegroundWindow(); if (f == 0 || f == GetShellWindow() || f == pet) return false;
        GetWindowThreadProcessId(f, out uint pid);
        if (pid == Environment.ProcessId) return false; // our own desktop-sized snow and grip windows
        var name = new char[64]; int n = GetClassName(f, name, 64); if (new string(name, 0, n) is "WorkerW" or "Progman") return false;
        nint m = MonitorFromWindow(f, 2); if (m != MonitorFromWindow(pet, 2)) return false;
        var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; if (!GetMonitorInfo(m, ref i) || !GetWindowRect(f, out var r)) return false;
        return r.L <= i.Monitor.L && r.T <= i.Monitor.T && r.R >= i.Monitor.R && r.B >= i.Monitor.B;
    }
}

/// <summary>A window made of one picture with transparency. Position and picture change together, so nothing trembles.</summary>
internal sealed unsafe class LayeredWindow
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WNDCLASSEX { public int Size; public uint Style; public nint Proc; public int A, B; public nint Instance, Icon, Cursor, Back; public string? Menu; public string Name; public nint Small; }
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFO { public int Size, W, H; public short Planes, Bits; public int Comp, Image, Px, Py, Used, Imp, Colour; }
    private delegate nint WndProc(nint w, uint m, nint a, nint b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint w, uint m, nint a, nint b);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(nint w, nint dst, ref Native.POINT at, ref SIZE size, nint src, ref Native.POINT from, uint key, ref uint blend, uint flags);
    [StructLayout(LayoutKind.Sequential)] private struct LayerInfo
    {
        public uint Size;
        public nint Dest;
        public Native.POINT* At;
        public SIZE* Extent;
        public nint Source;
        public Native.POINT* From;
        public uint Key;
        public uint* Blend;
        public uint Flags;
        public Native.RECT* Dirty;
    }
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindowIndirect(nint w, ref LayerInfo info);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint w);
    [DllImport("user32.dll")] private static extern nint LoadCursor(nint i, nint n);
    [DllImport("user32.dll")] internal static extern nint SetCapture(nint w);
    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint w);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(nint w);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint d);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint d, ref BITMAPINFO i, uint use, out nint bits, nint sec, uint off);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint d, nint o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint o);
    private static int made; private readonly WndProc keep; private readonly nint dc; private nint dib, old; private int w, h;
    private int capacityW, capacityH;
    private bool renew;
    public nint Handle { get; } public nint Bits { get; private set; } public int Stride => capacityW * 4;
    /// <summary>Message handler: returns true when the message is dealt with.</summary>
    public Func<uint, nint, nint, bool>? On;

    public LayeredWindow(string title, bool clickThrough = false)
    {
        keep = (hw, m, a, b) => clickThrough && m == 0x0084 ? -1 : On?.Invoke(m, a, b) == true ? 0 : DefWindowProc(hw, m, a, b);
        var c = new WNDCLASSEX { Size = Marshal.SizeOf<WNDCLASSEX>(), Style = 8, Proc = Marshal.GetFunctionPointerForDelegate(keep), Name = "DvadtsatkaPet" + Interlocked.Increment(ref made), Cursor = LoadCursor(0, 32649) }; /* every window has a class of its own: with a shared one the clicks on one pet would go to another */ if (RegisterClassEx(ref c) == 0) throw new InvalidOperationException("Окно питомца не создано: " + Marshal.GetLastWin32Error());
        Handle = CreateWindowEx(0x00080000 | 0x08000000 | 0x80 | (clickThrough ? 0x20u : 8u), c.Name, title, 0x80000000, 0, 0, 1, 1, 0, 0, 0, 0); if (Handle == 0) throw new InvalidOperationException("Окно питомца не создано: " + Marshal.GetLastWin32Error()); dc = CreateCompatibleDC(0);
        if (dc == 0) { DestroyWindow(Handle); throw new InvalidOperationException("Не удалось создать поверхность окна."); }
    }
    public bool TryResize(int width, int height, bool reuse = false)
    {
        if (width <= 0 || height <= 0) return false;
        // The size slider can produce a new size every frame. Reuse the top left
        // part of the existing bitmap when shrinking, including its original pitch.
        if (!renew && (reuse ? width <= capacityW && height <= capacityH : width == capacityW && height == capacityH))
        {
            w = width; h = height;
            return true;
        }
        var i = new BITMAPINFO { Size = 40, W = width, H = -height, Planes = 1, Bits = 32 };
        nint next = CreateDIBSection(dc, ref i, 0, out nint bits, 0, 0);
        if (next == 0) return false;
        nint previous = bits == 0 ? 0 : SelectObject(dc, next);
        if (previous == 0 || previous == -1) { DeleteObject(next); return false; }
        // Keep the old selection and its pixels intact if the replacement failed.
        if (dib == 0) old = previous;
        else DeleteObject(dib);
        dib = next; Bits = bits; w = capacityW = width; h = capacityH = height; renew = false;
        return true;
    }
    public void Resize(int width, int height)
    {
        if (!TryResize(width, height)) throw new InvalidOperationException($"Не удалось создать изображение {width}×{height}.");
    }
    public bool Present(int x, int y, SnowRect? dirty = null)
    {
        var at = new Native.POINT { X = x, Y = y };
        var size = new SIZE { X = w, Y = h }; var zero = new Native.POINT(); uint blend = 0x01FF0000;
        if (dirty is { } b)
        {
            var rect = new Native.RECT { L = b.L, T = b.T, R = b.R, B = b.B };
            var info = new LayerInfo { Size = (uint)sizeof(LayerInfo), At = &at, Extent = &size,
                Source = dc, From = &zero, Blend = &blend, Flags = 2, Dirty = &rect };
            if (UpdateLayeredWindowIndirect(Handle, ref info)) { renew = false; return true; }
        }
        renew = !UpdateLayeredWindow(Handle, 0, ref at, ref size, dc, ref zero, 0, ref blend, 2);
        // Reallocating the DIB cannot repair a window that no longer accepts
        // per-pixel alpha. Restore that mode and retry the exact same frame.
        if (renew && Native.ResetLayer(Handle))
            renew = !UpdateLayeredWindow(Handle, 0, ref at, ref size, dc, ref zero, 0, ref blend, 2);
        return !renew;
    }
    public void Show(bool on) => Native.Appear(Handle, on);
    public void Free() { if (dib != 0) { SelectObject(dc, old); DeleteObject(dib); } DeleteDC(dc); }
    public void Destroy() => DestroyWindow(Handle);
}

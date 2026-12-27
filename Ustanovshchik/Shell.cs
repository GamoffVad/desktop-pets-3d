using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
namespace Ustanovshchik;

/// <summary>What Windows does for us: shortcuts, the folder dialog, asking the running pets to leave.</summary>
internal static class Shell
{
    public static void Link(string file, string target, string about)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!); var l = (IShellLinkW)new ShellLink(); l.SetPath(target); l.SetWorkingDirectory(Path.GetDirectoryName(target)!); l.SetDescription(about); l.SetIconLocation(target, 0); ((IPersistFile)l).Save(file, true); Marshal.FinalReleaseComObject(l);
    }
    public static string? TargetOf(string file) { try { if (!File.Exists(file)) return null; var l = (IShellLinkW)new ShellLink(); ((IPersistFile)l).Load(file, 0); var s = new StringBuilder(1024); l.GetPath(s, s.Capacity, IntPtr.Zero, 0); Marshal.FinalReleaseComObject(l); return s.ToString(); } catch (COMException) { return null; } }

    public static string? PickFolder(IntPtr owner, string title, string from)
    {
        var d = (IFileOpenDialog)new FileOpenDialog(); d.GetOptions(out uint o); d.SetOptions(o | 0x20 | 0x40 | 0x800); d.SetTitle(title); d.SetOkButtonLabel("Выбрать"); while (from.Length > 3 && !Directory.Exists(from)) from = Path.GetDirectoryName(from) ?? "";
        if (from.Length > 0 && SHCreateItemFromParsingName(from, IntPtr.Zero, typeof(IShellItem).GUID, out var at) == 0) d.SetFolder(at); if (d.Show(owner) != 0) return null; d.GetResult(out var r); r.GetDisplayName(0x80058000, out var p); string s = Marshal.PtrToStringUni(p)!; Marshal.FreeCoTaskMem(p); return s;
    }

    /// <summary>The pets that run now, on this desktop: their windows get the same word as from the menu, "exit". Only a pet that lives in "home" and does not answer is stopped by force.</summary>
    public static void SendPetsAway(string home, string? within)
    {
        var all = new HashSet<int>(); void Ask() => EnumWindows((h, _) => { GetWindowThreadProcessId(h, out int id); if (id != 0 && (all.Contains(id) || Where(id) is { } exe && string.Equals(Path.GetFileName(exe), Job.Exe, StringComparison.OrdinalIgnoreCase) && (within is { Length: 0 } || within is not null && Inside(exe, within) || Inside(exe, home)))) { all.Add(id); var s = new StringBuilder(80); GetWindowText(h, s, s.Capacity); if (s.ToString() is "Двадцатка" or "Навигатор" or "Ровер" or "Троица") PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); } return true; }, IntPtr.Zero);
        Ask(); var t = Stopwatch.StartNew(); while (all.Any(Alive) && t.ElapsedMilliseconds < 8000) { System.Threading.Thread.Sleep(60); if (t.ElapsedMilliseconds is > 3000 and < 3100) Ask(); }
        foreach (int id in all.Where(Alive)) if (Where(id) is { } exe && Inside(exe, home)) try { using var p = Process.GetProcessById(id); p.Kill(); p.WaitForExit(4000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
    public static bool Inside(string file, string folder) => folder.Length > 0 && file.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    private static bool Alive(int id) => Where(id) is not null;
    private static string? Where(int id) { var h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return null; try { if (GetExitCodeProcess(h, out int code) && code != 259) return null; var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : null; } finally { CloseHandle(h); } }

    private delegate bool Each(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr h, out int id); [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int m, IntPtr a, IntPtr b);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int id); [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr h, out int code); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, [MarshalAs(UnmanagedType.LPStruct)] Guid id, out IShellItem item); [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int v, int size);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLink { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")] private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr find, uint flags); void GetIDList(out IntPtr l); void SetIDList(IntPtr l); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s); void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s); void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i); void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] private class FileOpenDialog { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")] private interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr owner); void SetFileTypes(uint n, IntPtr t); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i); void Advise(IntPtr e, out uint c); void Unadvise(uint c); void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i); void GetCurrentSelection(out IShellItem i); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName(out IntPtr s); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void GetResult(out IShellItem i);
    }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")] private interface IShellItem { void BindToHandler(IntPtr c, ref Guid a, ref Guid b, out IntPtr r); void GetParent(out IShellItem i); void GetDisplayName(uint k, out IntPtr s); }
}

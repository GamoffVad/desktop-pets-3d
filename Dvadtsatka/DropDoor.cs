using System.Runtime.InteropServices;
using System.Windows;
using Com = System.Runtime.InteropServices.ComTypes;
namespace Dvadtsatka;

/// <summary>Lets words, links and files be dropped on a pet. Nothing is moved or copied: a file only leaves its address.</summary>
internal sealed class DropDoor : IDisposable
{
    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IDropTarget
    {
        [PreserveSig] int DragEnter(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect); [PreserveSig] int DragOver(uint keys, Native.POINT at, ref uint effect); [PreserveSig] int DragLeave(); [PreserveSig] int Drop(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect);
    }
    [DllImport("ole32.dll")] private static extern int RegisterDragDrop(nint w, IDropTarget t); [DllImport("ole32.dll")] private static extern int RevokeDragDrop(nint w); [DllImport("ole32.dll")] private static extern int OleInitialize(nint p);
    private readonly nint window; private readonly Target target; public bool Open { get; }
    public DropDoor(nint w, Action<bool> over, Action<string?, string[]?> put) { window = w; target = new(over, put); OleInitialize(0); Open = RegisterDragDrop(w, target) == 0; } public void Dispose() { if (Open) RevokeDragDrop(window); }

    internal sealed class Target(Action<bool> over, Action<string?, string[]?> put) : IDropTarget
    {
        private bool good; /* copy, else a link; never "move": the program it comes from would delete its own */ private uint Way(uint offered) => !good ? 0 : (offered & 1) != 0 ? 1u : (offered & 4) != 0 ? 4u : 0;
        public int DragEnter(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect) { try { var d = new DataObject(data); good = d.GetDataPresent(DataFormats.FileDrop) || d.GetDataPresent(DataFormats.UnicodeText) || d.GetDataPresent(DataFormats.Text); } catch (COMException) { good = false; } effect = Way(effect); if (effect != 0) over(true); return 0; }
        public int DragOver(uint keys, Native.POINT at, ref uint effect) { effect = Way(effect); return 0; } public int DragLeave() { if (good) over(false); good = false; return 0; }
        public int Drop(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect)
        {
            effect = Way(effect); if (effect == 0) return 0; over(false); good = false; try { var d = new DataObject(data); var (t, f) = Read(d); put(t, f); } catch (Exception e) when (e is COMException or InvalidOperationException) { effect = 0; } return 0;
        }
        internal static (string?, string[]?) Read(IDataObject d) { if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } f) return (null, f); return (d.GetData(DataFormats.UnicodeText, true) as string ?? d.GetData(DataFormats.Text, true) as string, null); }
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using Com = System.Runtime.InteropServices.ComTypes;
namespace Dvadtsatka;

/// <summary>Lets links, icons, files and words be dropped on a pet. Nothing is moved: the program it comes from keeps its own.</summary>
internal sealed class DropDoor : IDisposable
{
    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] internal interface IDropTarget
    {
        [PreserveSig] int DragEnter(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect); [PreserveSig] int DragOver(uint keys, Native.POINT at, ref uint effect); [PreserveSig] int DragLeave(); [PreserveSig] int Drop(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect);
    }
    [DllImport("ole32.dll")] private static extern int RegisterDragDrop(nint w, IDropTarget t); [DllImport("ole32.dll")] private static extern int RevokeDragDrop(nint w); [DllImport("ole32.dll")] private static extern int OleInitialize(nint p);
    private readonly nint window; private readonly Target target; public bool Open { get; }
    public DropDoor(nint w, Action<bool> over, Action<Haul> put) { window = w; target = new(w, over, put); OleInitialize(0); Open = RegisterDragDrop(w, target) == 0; } public void Dispose() { if (Open) RevokeDragDrop(window); }

    // the picture that hangs at the mouse: without this it would vanish over the pet
    [ComImport, Guid("4657278B-411B-11D2-839A-00C04FD918D0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IDropTargetHelper { [PreserveSig] int DragEnter(nint w, Com.IDataObject data, ref Native.POINT at, uint effect); [PreserveSig] int DragLeave(); [PreserveSig] int DragOver(ref Native.POINT at, uint effect); [PreserveSig] int Drop(Com.IDataObject data, ref Native.POINT at, uint effect); [PreserveSig] int Show(bool on); }
    private static IDropTargetHelper? Helper() { try { return Type.GetTypeFromCLSID(new Guid("4657278A-411B-11D2-839A-00C04FD918D0")) is { } t ? Activator.CreateInstance(t) as IDropTargetHelper : null; } catch (Exception e) when (e is COMException or InvalidCastException) { return null; } }

    internal sealed class Target(nint window, Action<bool> over, Action<Haul> put) : IDropTarget
    {
        private readonly IDropTargetHelper? image = window == 0 ? null : Helper();
        private bool good; /* copy, else a link; never "move": the program it comes from would delete its own */ private uint Way(uint offered) => !good ? 0 : (offered & 1) != 0 ? 1u : (offered & 4) != 0 ? 4u : 0;
        public int DragEnter(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect) { try { var d = new DataObject(data); good = Haul.Fits(d); } catch (COMException) { good = false; } effect = Way(effect); image?.DragEnter(window, data, ref at, effect); if (effect != 0) over(true); else good = false; return 0; }
        public int DragOver(uint keys, Native.POINT at, ref uint effect) { effect = Way(effect); image?.DragOver(ref at, effect); return 0; } public int DragLeave() { image?.DragLeave(); if (good) over(false); good = false; return 0; }
        public int Drop(Com.IDataObject data, uint keys, Native.POINT at, ref uint effect)
        {
            effect = Way(effect); image?.Drop(data, ref at, effect); if (effect == 0) return 0; over(false); good = false; try { put(Haul.Read(new DataObject(data))); } catch (Exception e) when (e is COMException or InvalidOperationException) { effect = 0; } return 0;
        }
    }
}

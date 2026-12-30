using System.Runtime.InteropServices;
namespace Dvadtsatka;

// The rig samples small, overlapping pieces of large animation tracks.
internal readonly struct TrackPart<T>
{
    public readonly T[] Source;
    public readonly int Offset;
    public int Length { get; }
    public TrackPart(T[] source, int offset, int length)
    {
        if (offset < 0 || length < 0 || offset > source.Length - length) throw new ArgumentOutOfRangeException();
        Source = source; Offset = offset; Length = length;
    }
    public T this[int index]
    {
        get => (uint)index < (uint)Length ? Source[Offset + index] : throw new IndexOutOfRangeException();
        set
        {
            if ((uint)index >= (uint)Length) throw new IndexOutOfRangeException();
            Source[Offset + index] = value;
        }
    }
    public TrackPart<T> Slice(int index, int count) => new(Source, Offset + index, count);
    public TrackPart<T> Slice(int index) => Slice(index, Length - index);
    public bool SequenceEqual(TrackPart<T> other)
    {
        if (Length != other.Length) return false;
        for (int i = 0; i < Length; i++)
            if (!EqualityComparer<T>.Default.Equals(this[i], other[i])) return false;
        return true;
    }
    public T[] ToArray()
    {
        var result = new T[Length]; Array.Copy(Source, Offset, result, 0, Length); return result;
    }
}

internal readonly unsafe struct NativeBlock<T> where T : unmanaged
{
    internal readonly T* Data;
    internal readonly int Length;
    public NativeBlock(void* ptr, int length) { Data = (T*)ptr; Length = length; }
    public void Clear() { for (int i = 0; i < Length; i++) Data[i] = default; }
}

internal static class ArrayMemory
{
    public static TrackPart<T> AsSpan<T>(this T[] input) => new(input, 0, input.Length);
    public static TrackPart<T> AsSpan<T>(this T[] input, int at, int n) => new(input, at, n);
    public static TrackPart<T> AsSpan<T>(this T[] input, int at) => new(input, at, input.Length - at);
    public static byte[] AsBytes<T>(T[] input) where T : unmanaged => Cast<T, byte>(input);
    public static TTo[] Cast<TFrom, TTo>(TFrom[] input) where TFrom : unmanaged where TTo : unmanaged =>
        Cast<TFrom, TTo>(input.AsSpan());
    public static unsafe TTo[] Cast<TFrom, TTo>(TrackPart<TFrom> src) where TFrom : unmanaged where TTo : unmanaged
    {
        int n = checked(src.Length * sizeof(TFrom));
        if (n % sizeof(TTo) != 0) throw new System.IO.InvalidDataException("Неверная длина данных.");
        var result = new TTo[n / sizeof(TTo)];
        if (n != 0)
        {
            fixed (TFrom* a = src.Source)
            fixed (TTo* b = result)
                LegacySystem.MemoryCopy(a + src.Offset, b, n, n);
        }
        return result;
    }
    public static TrackPart<T> Slice<T>(this T[] src, int at, int n) => new(src, at, n);
    public static unsafe void CopyTo<T>(this T[] src, NativeBlock<T> dst) where T : unmanaged
    {
        if (src.Length > dst.Length) throw new ArgumentOutOfRangeException(nameof(src));
        for (int i = 0; i < src.Length; i++) dst.Data[i] = src[i];
    }
    public static void Clear<T>(this T[] a) => Array.Clear(a, 0, a.Length);
    public static void Fill<T>(this T[] a, T value) { for (int i = 0; i < a.Length; i++) a[i] = value; }
}

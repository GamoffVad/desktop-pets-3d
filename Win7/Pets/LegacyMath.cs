using System.Runtime.InteropServices;
namespace Dvadtsatka;

internal static class SingleMath
{
    internal const float PI = (float)Math.PI;
    internal static float Sin(float v) => (float)Math.Sin(v);
    internal static float Cos(float v) => (float)Math.Cos(v);
    internal static float Asin(float v) => (float)Math.Asin(v);
    internal static float Acos(float v) => (float)Math.Acos(v);
    internal static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
    internal static float Tan(float v) => (float)Math.Tan(v);
    internal static float Tanh(float v) => (float)Math.Tanh(v);
    internal static float Abs(float v) => Math.Abs(v);
    internal static int Sign(float v) => Math.Sign(v);
    internal static float Min(float a, float b) => Math.Min(a, b);
    internal static float Max(float a, float b) => Math.Max(a, b);
    internal static float Ceiling(float v) => (float)Math.Ceiling(v);
    internal static float Floor(float v) => (float)Math.Floor(v);
    internal static float Round(float v) => (float)Math.Round(v);
    internal static float Pow(float a, float b) => (float)Math.Pow(a, b);
    internal static float Sqrt(float v) => (float)Math.Sqrt(v);
    internal static float Exp(float v) => (float)Math.Exp(v);
    internal static float IEEERemainder(float a, float b) => (float)Math.IEEERemainder(a, b);
}

internal static class LegacyMath
{
    public static double Clamp(double x, double min, double max) => Math.Max(min, Math.Min(max, x));
    public static float Clamp(float x, float min, float max) => Math.Max(min, Math.Min(max, x));
    public static int Clamp(int x, int min, int max) => Math.Max(min, Math.Min(max, x));
    public static long Clamp(long x, long min, long max) => Math.Max(min, Math.Min(max, x));
    public static bool Finite(double x) => !double.IsInfinity(x) && !double.IsNaN(x);
    public static float NextSingle(this Random r) => (float)r.NextDouble();
    public static bool Decompose(Matrix4x4 m, out Vector3 s, out Quaternion q, out Vector3 p) => m.Decompose(out s, out q, out p);
    public static bool Invert(Matrix4x4 m, out Matrix4x4 inverse)
    {
        Matrix4x4.Invert(ref m, out inverse);
        return inverse != default;
    }
    public static Vector3 Transform(Vector3 p, Matrix4x4 m) =>
        new(p.X * m.M11 + p.Y * m.M21 + p.Z * m.M31 + m.M41,
            p.X * m.M12 + p.Y * m.M22 + p.Z * m.M32 + m.M42,
            p.X * m.M13 + p.Y * m.M23 + p.Z * m.M33 + m.M43);
    public static Vector3 Transform(Vector3 p, Quaternion q) => Vector3.Transform(p, q);
}

internal static class LegacySystem
{
    [ThreadStatic] private static Random? rng;
    internal static Random Rng => rng ??= new Random(unchecked((int)DateTime.Now.Ticks ^ Thread.CurrentThread.ManagedThreadId));
    internal static T Parse<T>(string text, bool ignoreCase = false) => (T)Enum.Parse(typeof(T), text, ignoreCase);
    internal static T[] Values<T>() => (T[])Enum.GetValues(typeof(T));
    internal static string[] Names<T>() => Enum.GetNames(typeof(T));
    internal static string Join<T>(object separator, IEnumerable<T> items) =>
        string.Join(separator.ToString(), items.Select(x => x?.ToString() ?? "").ToArray());
    internal static bool Contains(this string text, string value, StringComparison comparison) => text.IndexOf(value, comparison) >= 0;
    internal static void Write(this System.IO.Stream dest, byte[] bytes) => dest.Write(bytes, 0, bytes.Length);
    // Do not call any newer user32 / shcore entry points even when testing this payload on a newer PC.
    public static bool IsWindowsVersionAtLeast(int major, int minor = 0, int build = 0) =>
        major < 6 || (major == 6 && (minor == 0 || (minor == 1 && build <= 7600)));
    [DllImport("kernel32.dll")] internal static extern ulong GetTickCount64();
    internal static long Ticks => (long)GetTickCount64();
    internal static readonly string Exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
    internal static readonly int PID = System.Diagnostics.Process.GetCurrentProcess().Id;
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
    private static extern unsafe void Move(void* target, void* source, UIntPtr count);
    internal static unsafe void MemoryCopy(void* source, void* target, long capacity, long bytes)
    {
        if (bytes < 0 || bytes > capacity) throw new ArgumentOutOfRangeException(nameof(bytes));
        Move(target, source, (UIntPtr)checked((ulong)bytes));
    }
}

internal static class RecordFields<T> where T : class
{
    private static readonly System.Reflection.FieldInfo[] Fields = typeof(T).GetFields(
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    public static bool Equal(T a, T? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (b == null) return false;
        foreach (var f in Fields)
            if (!object.Equals(f.GetValue(a), f.GetValue(b))) return false;
        return true;
    }
    public static int Hash(T a)
    {
        int h = 17;
        foreach (var f in Fields) h = unchecked(h * 31 + (f.GetValue(a)?.GetHashCode() ?? 0));
        return h;
    }
}

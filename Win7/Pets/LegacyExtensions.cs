using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Dvadtsatka;

internal static class LegacyExtensions
{
    internal static string Combine(params string[] parts) => parts.Aggregate(Path.Combine);
    internal static void Restart(this Stopwatch watch) { watch.Reset(); watch.Start(); }
    internal static double ElapsedMs(long started) => (Stopwatch.GetTimestamp() - started) * (1000.0 / Stopwatch.Frequency);
    internal static V GetValueOrDefault<K,V>(this IDictionary<K,V> dict, K key, V alternative = default!) =>
        dict.TryGetValue(key, out var value) ? value : alternative;
    internal static bool TryDequeue<T>(this Queue<T> queue, out T value)
    {
        if (queue.Count == 0) { value = default!; return false; }
        value = queue.Dequeue(); return true;
    }
    internal static T? MinBy<T,K>(this IEnumerable<T> items, Func<T,K> by) => Extreme(items, by, -1);
    internal static T? MaxBy<T,K>(this IEnumerable<T> items, Func<T,K> by) => Extreme(items, by, 1);
    private static T? Extreme<T,K>(IEnumerable<T> items, Func<T,K> by, int sign)
    {
        using var e = items.GetEnumerator();
        if (!e.MoveNext()) return default;
        var item = e.Current;
        var key = by(item);
        while (e.MoveNext())
        {
            var next = by(e.Current);
            if (Math.Sign(Comparer<K>.Default.Compare(next, key)) == sign) { item = e.Current; key = next; }
        }
        return item;
    }
    internal static IEnumerable<T> DistinctBy<T,K>(this IEnumerable<T> items, Func<T,K> key)
    {
        var seen = new HashSet<K>();
        foreach (var item in items) if (seen.Add(key(item))) yield return item;
    }
    internal static IOrderedEnumerable<T> Order<T>(this IEnumerable<T> items) => items.OrderBy(x => x);
    internal static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> items, int size)
    {
        if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        var chunk = new List<T>(size);
        foreach (var item in items)
        {
            chunk.Add(item);
            if (chunk.Count == size) { yield return chunk.ToArray(); chunk.Clear(); }
        }
        if (chunk.Count > 0) yield return chunk.ToArray();
    }
    internal static bool EndsWith(this string s, char c) => s.Length > 0 && s[s.Length - 1] == c;
    internal static bool StartsWith(this string s, char c) => s.Length > 0 && s[0] == c;
    internal static string[] Split(this string s, char c, StringSplitOptions mode) => s.Split(new[] { c }, mode);
    // Framework 3.5 treats the components of a joined emoji as separate
    // characters. Keep joiners, modifiers and variation selectors together.
    internal static int GraphemeLength(string text, int start)
    {
        int i = start;
        int Code(int at) => char.IsSurrogatePair(text, at) ? char.ConvertToUtf32(text, at) : text[at];
        int first = Code(i);
        i += first > 65535 ? 2 : 1;
        if (first == 13 && i < text.Length && text[i] == 10) return 2;
        if (first is >= 0x1F1E6 and <= 0x1F1FF && i < text.Length && Code(i) is >= 0x1F1E6 and <= 0x1F1FF) i += 2;
        while (i < text.Length && text[i] >= 0x300)
        {
            int next = Code(i);
            if (next == 0x200D)
            {
                if (++i == text.Length || text[i] == '\n') break;
                i += Code(i) > 65535 ? 2 : 1;
                continue;
            }
            if (next is not (>= 0x1F3FB and <= 0x1F3FF or >= 0xFE00 and <= 0xFE0F or >= 0xE0020 and <= 0xE007F or >= 0xE0100 and <= 0xE01EF) &&
                CharUnicodeInfo.GetUnicodeCategory(text, i) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark)) break;
            i += next > 65535 ? 2 : 1;
        }
        return i - start;
    }
    internal static int RunLength(string text, int start, int end)
    {
        if (end - start <= 512) return end - start;
        int at = start + 512;
        if (char.IsLowSurrogate(text[at])) at--;
        // Avoid introducing a run boundary in a composed character.
        if (text[at] == '\u200D' || text[at-1] == '\u200D' || char.IsSurrogate(text[at]) ||
            CharUnicodeInfo.GetUnicodeCategory(text, at) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark)
        {
            at = start;
            while (at < start + 512) at += GraphemeLength(text, at);
        }
        return Math.Min(at, end) - start;
    }
    internal static string Hex(byte[] data) => BitConverter.ToString(data).Replace("-", "");
    internal static byte[] HashData(byte[] data)
    {
        using var h = System.Security.Cryptography.SHA256.Create();
        return h.ComputeHash(data);
    }
    internal static unsafe void* AllocZeroed(UIntPtr count)
    {
        int n = checked((int)count.ToUInt64());
        byte* ptr = (byte*)Marshal.AllocHGlobal(n);
        for (int i = 0; i < n; i++) ptr[i] = 0;
        return ptr;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushFileBuffers(SafeFileHandle h);
    internal static void FlushDisk(FileStream f)
    {
        f.Flush();
        if (!FlushFileBuffers(f.SafeFileHandle)) throw new IOException("Не удалось сохранить заметки на диск.");
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string from, string to, int flags);
    internal static void Move(string from, string to, bool overwrite)
    {
        if (!MoveFileEx(from, to, overwrite ? 1 : 0)) throw new IOException(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);
    }
    internal static IEnumerable<string> FindPacks(string dir, string pattern, int depth = 1)
    {
        const FileAttributes skip = FileAttributes.System | FileAttributes.Offline | FileAttributes.ReparsePoint;
        static bool Keep(string path)
        {
            try { return (File.GetAttributes(path) & skip) == 0; }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException) { return false; }
        }
        string[] files, subdirs;
        try
        {
            files = Directory.GetFiles(dir, pattern);
            subdirs = depth > 0 ? Directory.GetDirectories(dir) : new string[0];
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException) { yield break; }
        foreach (var path in files) if (Keep(path)) yield return path;
        foreach (var path in subdirs) if (Keep(path))
            foreach (var file in FindPacks(path, pattern, depth - 1)) yield return file;
    }
}

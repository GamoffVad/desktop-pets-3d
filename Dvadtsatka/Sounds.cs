using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace Dvadtsatka;

/// <summary>
/// Every sound of the pets. One file holds the recordings, squeezed four to one; each is opened when it is heard first. One thread mixes what sounds now and gives it to Windows;
/// when it is quiet the thread sleeps and the sound device is let go. Tests hear nothing: with Mute only the list of what would have sounded is kept.
/// </summary>
internal static unsafe class Sounds
{
    internal const int Rate = 48000, Part = 480, Parts = 5; private sealed record Clip(int Count, bool Loop, int At, int Size) { public short[]? Wave; }
    private sealed class Voice { public required Clip Clip; public required string Name; public object? Owner; public double Pos, Step = 1; public float L, R, ToL, ToR; public long Fresh; public bool Ends; }
    private static readonly object gate = new(); private static readonly Dictionary<string, Clip> clips = []; private static byte[]? all; private static readonly List<Voice> voices = []; private static readonly Dictionary<string, long> before = []; private static readonly AutoResetEvent bell = new(false); private static Thread? thread; private static float now_ = 1;
    public static volatile bool Mute, On = true; /// <summary>0..100; what one hears grows evenly with it.</summary>
    public static volatile int Volume = 60; /// <summary>The quiet hours: only what the person has asked for makes a sound.</summary>
    public static Func<bool>? Quiet; private static long asked = long.MinValue / 2; public static void Asked() => Interlocked.Exchange(ref asked, Environment.TickCount64); internal static List<(string Name, float Pan, float Loud)>? Heard; internal static readonly HashSet<string> Hummed = []; internal static string? Bad; internal static bool Playing { get; private set; }
    private static float Master => On ? MathF.Pow(Math.Clamp(Volume, 0, 100) / 100f, 1.7f) : 0; private static bool Hushed => Quiet?.Invoke() == true && Environment.TickCount64 - Interlocked.Read(ref asked) > 130_000;
    public static IReadOnlyCollection<string> Names { get { lock (gate) { Open(); return [.. clips.Keys]; } } }

    private static void Open()
    {
        if (all is not null) return; try { all = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "sound", "sounds.bin")); int n = BitConverter.ToInt32(all, 4); for (int i = 0; i < n; i++) { int o = 8 + i * 32; string name = Encoding.ASCII.GetString(all, o, 16).TrimEnd('\0'); clips[name] = new(BitConverter.ToInt32(all, o + 16), BitConverter.ToInt32(all, o + 20) != 0, BitConverter.ToInt32(all, o + 24), BitConverter.ToInt32(all, o + 28)); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { all = []; Bad = e.Message; Trace.WriteLine("звуки: " + e.Message); }
    }
    private static ReadOnlySpan<short> Steps => [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767];
    private static ReadOnlySpan<sbyte> Turns => [-1, -1, -1, -1, 2, 4, 6, 8];
    internal static short[] Wave(string name) { lock (gate) { Open(); return clips.TryGetValue(name, out var c) ? Wave(c) : []; } }
    private static short[] Wave(Clip c)
    {
        if (c.Wave is not null) return c.Wave; var o = new short[c.Count]; int p = 0, i = 0; for (int n = 0; n < o.Length; n++) { int b = all![c.At + (n >> 1)] >> (4 * (n & 1)) & 15, s = Steps[i], q = s >> 3; if ((b & 4) != 0) q += s; if ((b & 2) != 0) q += s >> 1; if ((b & 1) != 0) q += s >> 2; p = Math.Clamp((b & 8) != 0 ? p - q : p + q, -32768, 32767); i = Math.Clamp(i + Turns[b & 7], 0, 88); o[n] = (short)p; } return c.Wave = o;
    }

    /// <summary>pan: -1 left, 1 right. pitch: 1 as recorded.</summary>
    public static void Play(string name, float pan = 0, float loud = 1, float pitch = 1)
    {
        if (loud < .01f) return; lock (gate)
        {
            if (Heard is { Count: < 20000 } h) h.Add((name, pan, loud)); if (Mute || !On || Volume <= 0 || Hushed) return; Open(); if (!clips.TryGetValue(name, out var c)) return; long t = Environment.TickCount64; if (before.TryGetValue(name, out long last) && t - last < 45) return; before[name] = t;
            int same = 0; Voice? old = null; foreach (var v in voices) if (v.Name == name && !v.Ends) { same++; old ??= v; } if (same >= 4 && old is not null) old.Ends = true; if (voices.Count > 28) return; var (l, r) = Sides(pan, loud); voices.Add(new() { Clip = c, Name = name, Step = pitch, L = l, R = r, ToL = l, ToR = r, Fresh = long.MaxValue }); Wake();
        }
    }
    /// <summary>A sound that goes on as long as its owner says so again and again: wheels, wind.</summary>
    public static void Hum(object owner, string name, float pan, float loud, float pitch = 1)
    {
        if (Heard is not null && loud > .02f) Hummed.Add(name); if (Mute) return; lock (gate)
        {
            Voice? v = null; foreach (var x in voices) if (x.Owner == owner && x.Name == name) { v = x; break; } if (v is null && (loud < .015f || !On || Volume <= 0 || Hushed)) return; if (v is null) { Open(); if (!clips.TryGetValue(name, out var c)) return; voices.Add(v = new() { Clip = c, Name = name, Owner = owner, Pos = Random.Shared.Next(c.Count) }); }
            (v.ToL, v.ToR) = Hushed ? (0, 0) : Sides(pan, loud); v.Step += (pitch - v.Step) * .2; v.Fresh = Environment.TickCount64; if (loud >= .015f) Wake();
        }
    }
    /// <summary>The person has touched something: this is heard in the quiet hours too.</summary>
    public static void Touch(string name, float loud, float pitch = 1) { Asked(); Play(name, 0, loud, pitch); }
    private static (float, float) Sides(float pan, float loud) { float a = (Math.Clamp(pan, -1, 1) * .8f + 1) * MathF.PI / 4; return (MathF.Cos(a) * loud * 1.3f, MathF.Sin(a) * loud * 1.3f); }
    private static void Wake() { if (thread is null) { thread = new(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Звуки" }; thread.Start(); } bell.Set(); }

    /// <summary>Adds up the next piece. False when nothing is left to be heard.</summary>
    internal static bool Mix(Span<float> o)
    {
        o.Clear(); lock (gate)
        {
            long t = Environment.TickCount64; float goal = Master; for (int i = voices.Count - 1; i >= 0; i--)
            {
                var v = voices[i]; if (v.Owner is not null && t - v.Fresh > 180) v.ToL = v.ToR = 0; if (v.Ends) v.ToL = v.ToR = 0; var w = Wave(v.Clip); float g = v.Owner is null ? .0025f : .00035f, m = now_; int n = 0; for (; n < o.Length; n += 2)
                { int k = (int)v.Pos; if (k >= w.Length - 1) { if (!v.Clip.Loop) break; v.Pos -= w.Length - 1; if (v.Pos < 0) v.Pos = 0; k = (int)v.Pos; } float f = (float)(v.Pos - k), s = (w[k] + (w[k + 1] - w[k]) * f) / 32768f; v.L += (v.ToL - v.L) * g; v.R += (v.ToR - v.R) * g; o[n] += s * v.L; o[n + 1] += s * v.R; v.Pos += v.Step; }
                if (n < o.Length || v.ToL == 0 && v.ToR == 0 && v.L < .0006f && v.R < .0006f) voices.RemoveAt(i);
            }
            for (int n = 0; n < o.Length; n += 2) { now_ += (goal - now_) * .002f; o[n] = Soft(o[n] * now_); o[n + 1] = Soft(o[n + 1] * now_); } return voices.Count > 0;
        }
    }
    /// <summary>Many loud sounds at once are pressed together, not cut.</summary>
    private static float Soft(float x) { float a = MathF.Abs(x); return a < .7f ? x : MathF.Sign(x) * (.7f + .28f * MathF.Tanh((a - .7f) / .28f)); }

    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct WAVEFORMATEX { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; } [StructLayout(LayoutKind.Sequential)] private struct WAVEHDR { public nint Data; public uint Length, Used; public nint User; public uint Flags, Loops; public nint Next, Own; }
    [DllImport("winmm.dll")] private static extern int waveOutOpen(out nint h, uint device, in WAVEFORMATEX f, nint done, nint user, uint flags); [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(nint h, WAVEHDR* w, int size); [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(nint h, WAVEHDR* w, int size); [DllImport("winmm.dll")] private static extern int waveOutWrite(nint h, WAVEHDR* w, int size); [DllImport("winmm.dll")] private static extern int waveOutReset(nint h); [DllImport("winmm.dll")] private static extern int waveOutClose(nint h);
    private static void Run()
    {
        using var ready = new AutoResetEvent(false); var mix = new float[Part * 2]; int size = sizeof(WAVEHDR), bytes = Part * 4; var heads = (WAVEHDR*)NativeMemory.AllocZeroed((nuint)(size * Parts)); var data = (byte*)NativeMemory.AllocZeroed((nuint)(bytes * Parts));
        while (true)
        {
            bell.WaitOne(); var f = new WAVEFORMATEX { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16 }; int e = waveOutOpen(out nint h, uint.MaxValue, f, ready.SafeWaitHandle.DangerousGetHandle(), 0, 0x00050000); if (e != 0) { Bad = "waveOutOpen " + e; lock (gate) voices.Clear(); Thread.Sleep(3000); continue; } // no loudspeakers
            for (int i = 0; i < Parts; i++) { heads[i] = new() { Data = (nint)(data + i * bytes), Length = (uint)bytes }; waveOutPrepareHeader(h, heads + i, size); heads[i].Flags |= 1; } Playing = true; int next = 0, rest = 0; bool fine = true; while (fine)
            {
                bool wrote = false; while ((heads[next].Flags & 1) != 0) { rest = Mix(mix) ? 0 : rest + 1; var o = (short*)(data + next * bytes); for (int i = 0; i < mix.Length; i++) o[i] = (short)(mix[i] * 32767); heads[next].Flags &= ~1u; if (waveOutWrite(h, heads + next, size) is var bad && bad != 0) { Bad = "waveOutWrite " + bad; fine = false; break; } next = (next + 1) % Parts; wrote = true; }
                if (!fine || rest > 150) break; if (!wrote && !ready.WaitOne(400)) { fine = false; Bad = "the device stands still"; }
            }
            waveOutReset(h); for (int i = 0; i < Parts; i++) waveOutUnprepareHeader(h, heads + i, size); waveOutClose(h); Playing = false; lock (gate) { if (!fine) voices.Clear(); else if (voices.Count > 0) bell.Set(); if (voices.Count == 0) foreach (var c in clips.Values) if (c.Count > Rate * 3) c.Wave = null; } if (!fine) Thread.Sleep(800);
        }
    }
}

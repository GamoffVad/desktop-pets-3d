using System.IO;
using System.Media;
namespace Dvadtsatka;

/// <summary>What the person chose for the notes.</summary>
internal sealed class NoteSettings
{
    public bool Sound { get; set; } = true; public bool Early { get; set; } = true; public bool Quiet { get; set; } = true; /* birthdays: a week and a day before; a party of the pets on the day */ public bool BirthEarly { get; set; } = true; public bool BirthFeast { get; set; } = true; public int QuietFrom { get; set; } = 23 * 60; public int QuietTo { get; set; } = 8 * 60; /* Ctrl + Alt + N and Ctrl + Alt + V: the keys Ctrl, Alt, Shift, Win in the upper half, the letter in the lower */ public int KeyNew { get; set; } = 0x3004E; public int KeyClip { get; set; } = 0x30056; public bool Offered { get; set; } /* the question about starting with Windows was asked */
    /// <summary>Is this a time when nobody should make a noise or move about?</summary>
    public bool Hush(DateTime t) { int m = t.Hour * 60 + t.Minute; return Quiet && QuietFrom != QuietTo && (QuietFrom < QuietTo ? m >= QuietFrom && m < QuietTo : m >= QuietFrom || m < QuietTo); }
}

/// <summary>How loudly a note calls: the rover brings it, then the robot waves, then Navigator points at it, then it rests and waits.</summary>
internal enum Call { Bring, Wave, Point, Rest }

/// <summary>Keeps the time of all notes. Knows nothing of windows and pets: it looks at the clock now and then and says what should happen. One note at a time, the others wait behind it.</summary>
internal sealed class Ringer(NoteStore store, NoteSettings set)
{
    public static readonly TimeSpan ToWave = TimeSpan.FromMinutes(2), ToPoint = TimeSpan.FromMinutes(3), ToRest = TimeSpan.FromMinutes(2), Ahead = TimeSpan.FromMinutes(10); private string? id; private DateTime since, rang; private bool held; private readonly HashSet<(string, DateTime)> warned = [];
    public Note? Current { get; private set; } public Call Stage { get; private set; } /// <summary>How many more have come and wait.</summary>
    public int Behind { get; private set; } public event Action<Note, Call>? Say; /// <summary>In ten minutes it will be time.</summary>
    public event Action<Note>? Soon; /// <summary>The one that was called has been answered.</summary>
    public event Action? Over;

    /// <summary>busy: a game or a film fills the screen; nobody is disturbed, what comes meanwhile is kept.</summary>
    public void Tick(bool busy)
    {
        var now = store.Now; var due = store.Notes.Where(n => n.Rings <= now).OrderBy(n => n.Rings).ToList(); if (Current is not null && !due.Any(n => n.Id == id && (n.Rings == rang || !n.Birth))) { Current = null; id = null; Over?.Invoke(); } Behind = Math.Max(0, due.Count - 1);
        if (busy) { held = true; return; } bool hush = set.Hush(now), back = held; held = false;
        if (Current is null) { if (due.Count > 0) { Current = due[0]; id = Current.Id; rang = Current.Rings!.Value; Stage = hush ? Call.Rest : Call.Bring; since = now; Say?.Invoke(Current, Stage); } }
        else if (back) { Stage = hush ? Call.Rest : Call.Bring; since = now; Say?.Invoke(Current, Stage); } // the game is over: from the beginning
        else if (Stage != Call.Rest) { if (now < since) since = now; /* the clock was set back */ if (now - since >= (Stage switch { Call.Bring => ToWave, Call.Wave => ToPoint, _ => ToRest })) { Stage = hush ? Call.Rest : Stage + 1; since = now; Say?.Invoke(Current, Stage); } }
        if (!set.Early || hush) return; foreach (var n in store.Notes) if (n.Rings is { } r && r > now && r - now <= Ahead && r - n.Changed > Ahead + Ahead && n.Later is null && !n.Birth && n.Every is not (Every.Minute or Every.Hour) && warned.Add((n.Id, r))) Soon?.Invoke(n); if (warned.Count > 200) warned.RemoveWhere(w => w.Item2 < now);
    }
}

/// <summary>A short quiet chime of two notes, made here from sines. Tests count it and hear nothing.</summary>
internal static class Chime
{
    public static bool Mute; public static int Played; private static byte[]? wave; private static SoundPlayer? player;
    public static void Ring() { Played++; if (Mute) return; try { player ??= new SoundPlayer(new MemoryStream(Wave)); player.Play(); } catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException) { } }
    internal static byte[] Wave { get { if (wave is not null) return wave; const int rate = 44100; int n = (int)(rate * 1.35); var s = new double[n]; foreach (var (at, f) in new[] { (0.0, 783.99), (.16, 1174.66) }) for (int i = (int)(at * rate); i < n; i++) { double t = i / (double)rate - at, rise = Math.Min(1, t / .006); foreach (var (k, a, d) in new[] { (1.0, 1.0, 3.6), (2.0, .28, 6.0), (3.01, .10, 9.0) }) s[i] += a * rise * Math.Exp(-t * d) * Math.Sin(2 * Math.PI * f * k * t); }
        using var m = new MemoryStream(); using var w = new BinaryWriter(m); w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2); double most = s.Max(Math.Abs); for (int i = 0; i < n; i++) w.Write((short)(s[i] / most * .16 * 32767 * Math.Min(1, (n - i) / 2000.0))); w.Flush(); return wave = m.ToArray(); } }
}

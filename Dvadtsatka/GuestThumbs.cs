using System.Numerics;
namespace Dvadtsatka;

/// <summary>The pictures of the menu for a pet from a file, made here when the series is added: the portrait, four moods and a short film of every scene.</summary>
internal static class GuestThumbs
{
    public static void Make(Guest g, string dir)
    {
        var m = g.Body; using var r = new GuestRenderer(g); GuestBrain b = null!; var c = new Thumbs.Camera(dir, GuestRenderer.Span, GuestRenderer.FocusZ, GuestRenderer.Aspect, (w, h) => r.Resize(w, h), (to, stride) => { b.Pose.TextWeight = 0; r.Draw(b.Pose, to, stride); }); float tall = m.High.Z;
        void New(int seed, Mood mood) { b = new(g, seed) { Size = 360, Wander = false, Area = (0, 0, 1920, 1040) }; b.SetMood(mood); b.Position = new(960, 1040 - GuestRenderer.FocusZ * 360 / GuestRenderer.Span); }
        Vector2 On(float x, float z) => new(b.Position.X + x * b.Size / GuestRenderer.Span, b.Position.Y - (z - GuestRenderer.FocusZ) * b.Size / GuestRenderer.Span);
        // the head fills the round pictures; a pet without a head shows its upper half
        float top = b0(), size = Math.Clamp((tall - top) * 2.3f, tall * .34f, tall * .75f), at = Math.Min(top + (tall - top) * .42f, tall - size * .4f); float b0() { New(5, Mood.Calm); b.Step(1 / 60f, default); return b.HeadAt; }
        float[] Face(Mood mood, int n, float cm, float z, float x) { New(5, mood); for (int i = 0; i < 90; i++) b.Step(1 / 60f, On(x, z + (mood == Mood.Happy ? 14 : mood == Mood.Bored ? -40 : 0))); b.Quiet(); c.Draw(); return c.Cut(cm, z, n); }
        c.Size(1100); var faces = new[] { Mood.Bored, Mood.Calm, Mood.Happy, Mood.Sleepy }.Select(x => Face(x, Thumbs.Face, size, at, x == Mood.Bored ? -90 : 0)).ToList(); c.Save("moods", faces, Thumbs.Face, 4); c.Save("sign", [faces[1]], Thumbs.Face, 1); c.Save("portrait", [Face(Mood.Calm, 256, tall * 1.12f, tall * .52f, 46)], 256, 1);
        c.Size((int)(Thumbs.Cell * 3 * GuestRenderer.Span / 140)); foreach (var a in g.Acts) { New(20 + a.Id.Length, Mood.Calm); for (int i = 0; i < 30; i++) b.Step(1 / 60f, On(30, tall)); b.Demo(a.Id); float len = Math.Clamp(b.Lasts(a), .5f, 12); c.Film(a.Id, len, len * .5f, 140, 62, _ => b.Step(1 / 60f, On(30, tall))); }
        c.SaveStills();
    }
}

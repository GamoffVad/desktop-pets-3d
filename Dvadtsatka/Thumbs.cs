using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--thumbs folder [robot|navigator|rover|duo]": the pets play every scene for the camera and become the pictures of the menu (Assets\menu).</summary>
internal static class Thumbs
{
    internal const int Cell = 128, Frames = 36, Row = 6, Face = 160; private const int Blend = 3, Long = 78;

    public static int Make(string dir, string? only) { if (only is null or "robot") Robot(Path.Combine(dir, "robot")); if (only is null or "navigator") Navigator(Path.Combine(dir, "navigator")); if (only is null or "rover") Rover(Path.Combine(dir, "rover")); if (only is null or "duo") Both(Path.Combine(dir, "duo")); if (only == "ride") Ride(dir); if (only == "party") { var c = new Camera(dir, 1, 0, 1, (_, _) => { }, (_, _) => { }); Winter(c, Duo.Party, Story.PartyLong, 256, 156); c.SaveStills(256, 156, 1); } if (only == "winter") { var c = new Camera(dir, 1, 0, 1, (_, _) => { }, (_, _) => { }); foreach (var k in new[] { Duo.Snow, Duo.Feast, Duo.Party }) Winter(c, k, Company.Book.First(b => b.Kind == k).Length, 256, 156); c.SaveStills(256, 156, 4); } return 0; }

    /// <summary>Takes pictures of one pet. draw paints the present moment of it into memory.</summary>
    internal sealed class Camera
    {
        private readonly string dir; private readonly float span, focus, aspect; private readonly Action<int, int> resize; private readonly Action<nint, int> draw; private int W, H; private byte[] px = []; private readonly List<float[]> stills = [];
        public Camera(string dir, float span, float focus, float aspect, Action<int, int> resize, Action<nint, int> draw) { Directory.CreateDirectory(dir); this.dir = dir; this.span = span; this.focus = focus; this.aspect = aspect; this.resize = resize; this.draw = draw; }
        public void Size(int h) { H = h; W = (int)(h * aspect); px = new byte[W * H * 4]; resize(W, H); }
        public void Draw() { var h = GCHandle.Alloc(px, GCHandleType.Pinned); draw(h.AddrOfPinnedObject(), W * 4); h.Free(); }
        /// <summary>A square of "cm" centimetres around height z, made n pixels wide: every pixel is the mean of what it covers.</summary>
        public float[] Cut(float cm, float z, int n)
        {
            var o = new float[n * n * 4]; float k = H / span * cm / n, x0 = W / 2f - k * n / 2, y0 = H * (.5f - (z - focus) / span) - k * n / 2; int q = Math.Max(1, (int)MathF.Round(k));
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) for (int j = 0; j < q; j++) for (int i = 0; i < q; i++) { int a = (int)(x0 + (x + (i + .5f) / q) * k), b = (int)(y0 + (y + (j + .5f) / q) * k); if (a < 0 || b < 0 || a >= W || b >= H) continue; for (int c = 0; c < 4; c++) o[(y * n + x) * 4 + c] += px[(b * W + a) * 4 + c] / (float)(q * q); }
            return o;
        }
        public void Save(string name, IReadOnlyList<float[]> cells, int n, int row, int high = 0)
        {
            if (high == 0) high = n;             int rows = (cells.Count + row - 1) / row, s = n * row; var o = new byte[s * high * rows * 4]; for (int i = 0; i < cells.Count; i++) for (int y = 0; y < high; y++) for (int x = 0; x < n * 4; x++) o[((i / row * high + y) * s + i % row * n) * 4 + x] = (byte)Math.Clamp(cells[i][y * n * 4 + x] + .5f, 0, 255);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(s, high * rows, 96, 96, PixelFormats.Pbgra32, null, o, s * 4))); using var f = File.Create(Path.Combine(dir, name + ".png")); e.Save(f);
        }
        /// <summary>A still of a scene at its best moment, and two and a half seconds of it that join end to end. step plays one sixtieth of a second.</summary>
        public void Film(string id, float total, float best, float cm, float z, Action<int> step) => Film(id, total, best, step, () => { Draw(); return Cut(cm, z, Cell); }, Draw, Cell, Cell);
        public void Film(string id, float total, float best, Action<int> step, Func<float[]> snap, Action warm, int wide, int high)
        {
            int n = Math.Clamp((int)(total * 15), Frames + Blend, Long); float long_ = n / 15f, from = Math.Clamp(best - long_ / 2, 0, Math.Max(0, total - long_)); int first = (int)(from * 60), still = (int)(best * 60); float[]? keep = null; var film = new List<float[]>();
            for (int i = 0; film.Count < n || keep is null; i++) { step(i); bool shot = i >= first && (i - first) % 4 == 0 && film.Count < n; if (!shot && i != still && i % 4 != 0) continue; if (!shot && i != still) { warm(); continue; } var c = snap(); if (i == still) keep = c; if (shot) film.Add([.. c]); }
            // where does the film come back to the same pose? That is where it is joined
            int at = 0; double least = double.MaxValue; for (int i = 0; i + Frames + Blend <= film.Count; i++) { double d = 0; for (int j = 0; j < film[i].Length; j += 3) d += Math.Abs(film[i][j] - film[i + Frames][j]); if (d < least) { least = d; at = i; } } film = film.GetRange(at, Frames + Blend);
            for (int i = 0; i < Blend; i++) { float k = (i + 1f) / (Blend + 1); var a = film[i]; var c = film[Frames + i]; for (int j = 0; j < a.Length; j++) a[j] = a[j] * k + c[j] * (1 - k); }
            stills.Add(keep); Save("film_" + id, film.GetRange(0, Frames), wide, Row, high);
        }
        public void SaveStills(int wide = Cell, int high = Cell, int row = Row) => Save("scenes", stills, wide, row, high);
    }

    // ---- two or three together
    private static void Both(string dir)
    {
        const int w = 256, h = 156; var c = new Camera(dir, 1, 0, 1, (_, _) => { }, (_, _) => { }); foreach (var (k, name, len, _, cast) in Company.Book)
        {
            if (k is Duo.Snow or Duo.Feast or Duo.Party) { Winter(c, k, len, w, h); continue; } bool rover = cast.Contains('C'); var (wide, up, best) = k switch { Duo.Hello => (330, 6, 1.5f), Duo.Five => (330, 0, 1), Duo.Dance => (380, 18, 5.3f), Duo.Ball => (400, 40, 3.1f), Duo.Chase => (400, 0, 4.3f), Duo.Ride => (440, 0, 4), Duo.Secret => (330, 4, 1.8f), Duo.Die => (400, 44, 3.2f),
                Duo.Stowaway => (400, 0, 9.6f), Duo.Surf => (500, 0, 3.6f), Duo.Flag => (500, 0, 2.5f), Duo.Lights => (700, 0, 2.6f), Duo.Knock => (410, 0, 4), Duo.Taxi => (560, 0, 8.4f), Duo.Hat => (430, 0, 3.4f), Duo.Spot => (410, 0, 7.7f), Duo.Leaf => (430, 0, 4), Duo.Sticker => (410, 0, 3.2f), Duo.Push => (420, 0, 2.6f), Duo.Race => (430, 0, 10.1f), Duo.Banter => (420, 0, 2.6f), Duo.Toss => (520, 0, 4.1f), Duo.Band => (520, 0, 5), Duo.Photo => (460, 0, 4.4f), _ => (560, 0, 4.6f) };
            var s = new Scene2(40 + (int)k, who: cast); if ((int)k % 2 == 1) { s.A.Position = new(480, 700); s.Go(.5f, _ => new(960, 200)); } if (k == Duo.Banter) { s.B.Position.X = s.C.Position.X - 185; s.Go(.5f, _ => new(960, 200)); } var at = new Vector2(960, 260); s.Ask(k, at); s.Zoom(w * 2f / wide);
            Vector2 Middle() => rover ? new(s.All.Average(m => m.Position.X), 1040 + 12 - wide * h / (float)w / 2) : (s.A.Position + s.B.Position) / 2 - new Vector2(0, up); c.Film(k.ToString(), len, best, _ => s.Step(at), () => { s.Draw(); return s.Look(Middle(), w * 2f / wide, w, h, 2); }, s.Draw, w, h);
        }
        c.SaveStills(w, h, 4);
    }

    /// <summary>The winter scenes with their snow, tree and fire: drawn in full size and made small.</summary>
    private static void Winter(Camera c, Duo k, float len, int w, int h)
    {
        const int high = 1040; int fine = k is Duo.Snow or Duo.Party ? 4 : 6, W = w * fine, H = h * fine; var s = new Scene2(3, who: "ABC"); using var r = new FeastRenderer(); r.Resize(W, high); s.Zoom(1); var story = new Story(r); var a = new Air(); var at = new Vector2(960, 200); if (!s.Ask(k, at)) throw new InvalidOperationException(k + " does not begin"); var (best, up) = k == Duo.Snow ? (11f, 0) : k == Duo.Party ? (15.4f, 0) : (FeastShot, 0); int left = 0;
        c.Film(k.ToString(), len, best, _ => { s.Step(at); if (s.Crew.Now is not { T0: { } t0 } d) return; var (x, y, z) = (s.A.Show(s.Time), s.B.Show(s.Time), s.C.Show(s.Time)); left = (int)Math.Clamp((x.At.X + y.At.X) / 2 - W / 2f, 0, 1920 - W); story.Fill(a, d, (float)(s.Time - t0), x, y, z, s.Time, new(left, 0), W, high, 1); }, () =>
        {
            s.Draw(); var back = r.Shoot(a, false); var front = r.Shoot(a, true); var p = s.Look(new(left + W / 2f, high / 2f), 1, W, high); var o = new float[w * h * 4]; int top = high - H - up;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = ((y + top) * W + x) * 4, j = (y / fine * w + x / fine) * 4; float am = 1 - Math.Clamp(p[i + 3], 0, 255) / 255, af = 1 - front[i + 3] / 255f; for (int q = 0; q < 4; q++) o[j + q] += Math.Min(255, (back[i + q] * am + Math.Clamp(p[i + q], 0, 255)) * af + front[i + q]) / (fine * fine); } return o;
        }, () => { }, w, h);
    }
    internal static float FeastShot = 77.5f;

    /// <summary>For the installer: the robot surfs to the right on the lid of the rover, 30 pictures a second that join end to end.</summary>
    private static void Ride(string dir)
    {
        const int w = 212, h = 300, blend = 5; const float zoom = .74f; var c = new Camera(dir, 1, 0, 1, (_, _) => { }, (_, _) => { }); var s = new Scene2(45, who: "AC"); s.C.Position = s.C.Clamp(new(420, 9999)); s.A.Position = new(300, 700); s.Go(.5f, _ => new(960, 200)); var at = new Vector2(1700, 420); s.Ask(Duo.Surf, at); s.Zoom(zoom * 2); s.Go(1.9f, _ => at, _ => { if (s.Time % .066 < .017) s.Draw(); });
        var all = new List<float[]>(); for (int i = 0; i < 112; i++) { s.Step(at); s.Step(at); s.Draw(); all.Add(s.Look(new(s.C.Position.X, 1040 + 14 - h / 2 / zoom), zoom * 2, w, h, 2)); }
        int from = 0, len = 40; double least = double.MaxValue; for (int n = 36; n <= 64; n++) for (int i = 0; i + n + blend <= all.Count; i++) { double d = 0; for (int q = 0; q < 3; q++) for (int j = 0; j < all[0].Length; j += 7) d += Math.Abs(all[i + q][j] - all[i + n + q][j]); if (d < least) { least = d; from = i; len = n; } }
        var film = all.GetRange(from, len + blend); for (int i = 0; i < blend; i++) { float k = (i + 1f) / (blend + 1); var a = film[i]; var b = film[len + i]; for (int j = 0; j < a.Length; j++) a[j] = a[j] * k + b[j] * (1 - k); }
        foreach (var p in film) for (int j = 0; j < p.Length; j++) { int x = j / 4 % w; p[j] *= Math.Min(1, Math.Min(x, w - 1 - x) / 26f); } // the light of the lamps ends softly
        c.Save("ride_" + len, film.GetRange(0, len), w, 8, h);
    }

    // ---- the robot
    /// <summary>The moment that tells the scene best, in seconds.</summary>
    private static float Best(Scene s, float len) => s switch { Scene.Flip or Scene.Barrel => .72f, Scene.Butterfly => 3.1f, Scene.Sneeze => 1.8f, Scene.Lens => 3.2f, Scene.Peek => 3.6f, Scene.Wave => 1.3f, Scene.Type => 3, _ => len * .5f };
    private static void Robot(string dir)
    {
        var model = RobotModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "robot.bin")); using var r = new Renderer(model, new RobotRig(model)); Brain b = null!; var c = new Camera(dir, Renderer.Span, Renderer.FocusZ, Renderer.Aspect, (w, h) => r.Resize(w, h), (to, stride) => r.Draw(b.Pose, new(.12f, .85f, 1.4f), to, stride));
        void New(int seed) => b = new(seed) { Size = 480, Wander = false, HasThings = r.HasThings, Position = new(960, 540), Window = () => (500, 640, 1500, 1000) }; void Step() => b.Step(1 / 60f, b.Head + new Vector2(70, 6));

        // four faces for the moods
        c.Size(1344); var faces = new List<float[]>(); foreach (var m in new[] { Mood.Bored, Mood.Calm, Mood.Happy, Mood.Sleepy })
        {
            New(5); b.UserMood = m; b.Feel(m, 99); for (int i = 0; i < 100; i++) { b.Step(1 / 60f, b.Head); c.Draw(); } if (m != Mood.Sleepy) for (int i = 0; i < 200 && b.Pose.Blink > .01f; i++) b.Step(1 / 60f, b.Head); c.Draw(); faces.Add(c.Cut(122, 112, Face));
        }
        c.Save("moods", faces, Face, 4); c.Save("sign", [faces[1]], Face, 1); New(5); b.UserMood = Mood.Calm; b.Feel(Mood.Calm, 99); for (int i = 0; i < 110 || b.Pose.Blink > .01f; i++) b.Step(1 / 60f, b.Head + new Vector2(60, 10)); c.Draw(); c.Save("portrait", [c.Cut(178, 103, 256)], 256, 1);
        foreach (var (s, name, len, _) in Brain.Book.Where(x => x.Name.Length > 0))
        {
            bool wide = s is Scene.Balloon or Scene.Umbrella or Scene.Juggle or Scene.Butterfly; float cm = wide ? 250 : 196, total = s == Scene.Type ? 7 : len; c.Size((int)(Cell * 2 * Renderer.Span / cm)); New(20 + (int)s); for (int i = 0; i < 30; i++) Step(); b.Demo(s);
            c.Film(s.ToString(), total, Best(s, total), cm, wide ? 112 : 104, i => { Step(); if (s == Scene.Type && i % 9 == 0) b.Typed(1); });
        }
        c.SaveStills();
    }

    // ---- Navigator
    private static float Best(NavScene s, float len) => s switch { NavScene.Hello => 1.5f, NavScene.Type => 3, NavScene.Dance => 5.2f, NavScene.Beacon => 5.4f, NavScene.Stars => 3.6f, NavScene.Radar => 3, NavScene.Twirl => 3.7f, NavScene.Moon => 2.6f, NavScene.Fingers => 2.3f, NavScene.Thumb => 1.2f, NavScene.Reboot => 3.8f, NavScene.Ball => 3.1f, NavScene.Sneeze => 1.7f, NavScene.Race => 1.6f, NavScene.Gym => 6.5f, NavScene.Photo => 4.5f, _ => len * .5f };
    private static void Navigator(string dir)
    {
        using var r = new NavRenderer(NavBrain.Model); NavBrain b = null!; var c = new Camera(dir, NavRenderer.Span, NavRenderer.FocusZ, NavRenderer.Aspect, (w, h) => r.Resize(w, h), (to, stride) => r.Draw(b.Pose, to, stride));
        void New(int seed, Mood m) { b = new(seed) { Size = 360, Wander = false, Area = (0, 0, 1920, 1040) }; b.SetMood(m); b.Position = b.Clamp(new(960, 9999)); }
        Vector2 On(float x, float z) => new(b.Position.X + x * b.Size / NavRenderer.Span, b.Position.Y - (z - NavRenderer.FocusZ) * b.Size / NavRenderer.Span);
        void Face_(Mood m, float x, float z)
        {
            New(5, m); b.Try = h =>
            {
                h.Play = "idle"; h.LookAt = new(x, -330, z); h.Roll = h.Pitch = h.Sink = 0; h.Lid = 1; h.Smile = 0; h.Shape = Eyes.Round; h.Big = 1; Array.Clear(h.Bend); switch (m) { case Mood.Bored: h.Lid = .45f; h.LookAt = new(-190, -330, 40); h.Turn("head", 0, 8); break; case Mood.Happy: h.Smile = 1; h.Turn("head", -3, -6); break; case Mood.Sleepy: h.Lid = 0; h.Turn("head", 11, 7); h.LookAt = new(x, -330, 60); break; }
            };
            for (int i = 0; i < 150 || m != Mood.Sleepy && i < 400 && b.Self.Blinking; i++) b.Step(1 / 60f, On(300, 700)); b.Pose.Sprites.Clear(); c.Draw();
        }
        c.Size(1500); var faces = new List<float[]>(); foreach (var m in new[] { Mood.Bored, Mood.Calm, Mood.Happy, Mood.Sleepy }) { Face_(m, 0, 72); faces.Add(c.Cut(82, 77, Face)); } c.Save("moods", faces, Face, 4); c.Save("sign", [faces[1]], Face, 1); Face_(Mood.Calm, 46, 80); c.Save("portrait", [c.Cut(128, 58, 256)], 256, 1);
        foreach (var (s, name, len, _, _) in NavBrain.Book.Where(x => x.Name.Length > 0))
        {
            bool high = s is NavScene.Ball or NavScene.Beacon or NavScene.Stars, mid = s is NavScene.Dance or NavScene.Music or NavScene.Moon or NavScene.Fingers or NavScene.Race or NavScene.Twirl or NavScene.Photo or NavScene.Radar or NavScene.Sneeze; float cm = high ? 176 : mid ? 162 : 142, total = s == NavScene.Type ? 7 : s == NavScene.Race ? 6 : len; c.Size((int)(Cell * 3 * NavRenderer.Span / cm)); New(20 + (int)s, Mood.Calm); for (int i = 0; i < 40; i++) b.Step(1 / 60f, On(30, 175)); b.Demo(s);
            c.Film(s.ToString(), total, Best(s, total), cm, high ? 79 : mid ? 73 : 64, i => { b.Step(1 / 60f, On(30, 175)); if (s == NavScene.Type && i % 9 == 0) b.Typed(1); });
        }
        c.SaveStills();
    }

    // ---- the rover
    private static float Best(RoverScene s, float len) => s switch { RoverScene.Hello => 1.1f, RoverScene.Type => 3, RoverScene.Sneeze => 3, RoverScene.Flower => 6, RoverScene.Hump => 3.4f, RoverScene.Drift => 3.4f, RoverScene.Wash => 5.3f, RoverScene.Scan => 3.5f, RoverScene.Dance => 6.4f, _ => len * .5f };
    private static void Rover(string dir)
    {
        using var r = new RoverRenderer(RoverBrain.Model); RoverBrain b = null!; var c = new Camera(dir, RoverRenderer.Span, RoverRenderer.FocusZ, RoverRenderer.Aspect, (w, h) => r.Resize(w, h), (to, stride) => r.Draw(b.Pose, to, stride)); void New(int seed, Mood m) { b = new(seed) { Size = 360, Wander = false, Area = (0, 0, 1920, 1040) }; b.SetMood(m); b.Position = b.Clamp(new(960, 9999)); }
        Vector2 On(float x, float z) => new(b.Position.X + x * b.Size / RoverRenderer.Span, b.Position.Y - (z - RoverRenderer.FocusZ) * b.Size / RoverRenderer.Span);
        void Face_(Mood m, float yaw) { New(5, m); b.Try = h => { h.Face = yaw; h.LookAt = new(0, -400, 60); h.Pitch = h.Roll = h.Sway = h.Heave = 0; h.Blinks = false; h.Words = 0; }; for (int i = 0; i < 200; i++) b.Step(1 / 60f, On(300, 700)); b.Pose.Sprites.Clear(); b.Pose.TextWeight = 0; c.Draw(); }
        c.Size(1500); var faces = new List<float[]>(); foreach (var m in new[] { Mood.Bored, Mood.Calm, Mood.Happy, Mood.Sleepy }) { Face_(m, 12); faces.Add(c.Cut(72, 38, Face)); } c.Save("moods", faces, Face, 4); c.Save("sign", [faces[1]], Face, 1); Face_(Mood.Calm, 34); c.Save("portrait", [c.Cut(134, 52, 256)], 256, 1);
        foreach (var (s, name, len, _, _) in RoverBrain.Book.Where(x => x.Name.Length > 0))
        {
            bool high = s is RoverScene.Wash or RoverScene.Sky or RoverScene.Lights or RoverScene.Ball; float cm = high ? 164 : 136, total = s == RoverScene.Type ? 7 : len; c.Size((int)(Cell * 3 * RoverRenderer.Span / cm)); New(20 + (int)s, Mood.Calm); for (int i = 0; i < 40; i++) b.Step(1 / 60f, On(30, 175)); b.Demo(s);
            c.Film(s.ToString(), total, Best(s, total), cm, high ? 75 : 61, i => { b.Step(1 / 60f, On(30, 175)); if (s == RoverScene.Type && i % 9 == 0) b.Typed(1); });
        }
        c.SaveStills();
    }
}

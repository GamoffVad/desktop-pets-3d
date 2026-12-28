using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Dvadtsatka;

/// <summary>Development tool, "--hands folder": the pets hold the fan of favourites. The real pet and the real fan in one picture, and whether the light starts at the hand all the time.</summary>
internal static class HandCheck
{
    public static int Run(string dir)
    {
        FavSettings.Apart = true; Directory.CreateDirectory(dir); int bad = 0; using var log = new StreamWriter(Path.Combine(dir, "hands.txt")); void Say(bool ok, string t) { log.WriteLine((ok ? "ok   " : "FAIL ") + t); log.Flush(); if (!ok) bad++; }
        try
        {
            string[] names = ["Почта", "Браузер", "Музыка", "Редактор", "Карты", "Фото", "Диск", "Погода", "Словарь", "Чат", "Шахматы", "Рецепты", "Радио", "Новости", "Кино", "Книги", "Счета", "Планы", "Рисунки", "Справка", "Часы", "Почерк", "Уроки", "Полка"];
            FavSettings Set(int n, bool balls) { var s = new FavSettings { Offered = true, Spheres = balls }; for (int i = 0; i < n; i++) { s.All.Add(new() { Name = names[i % names.Length], Target = i % 2 == 0 ? $"https://site{i}.example/" : "test." + i, Theme = i % 3 != 2 ? FavSettings.Themes[i % 4] : "", Used = n - i }); Apps.Give(s.All[^1].Target, null); } return s; }
            var full = new Rect(0, 0, 1920, 1040); const double k = 1.25; var o = new List<BitmapSource>();
            foreach (string kind in new[] { "robot", "navigator", "rover" })
            {
                RoverRenderer? a = kind == "rover" ? new(RoverBrain.Model) : null; NavRenderer? n = kind == "navigator" ? new(NavBrain.Model) : null; Renderer? r = null; if (kind == "robot") { var m = RobotModel.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "robot.bin")); r = new(m, new RobotRig(m)); }
                float size = kind == "robot" ? 520 : 420; int H = (int)size, W = (int)(H * (a is not null ? RoverRenderer.Aspect : n is not null ? NavRenderer.Aspect : Renderer.Aspect)); var px = new byte[W * H * 4]; a?.Resize(W, H); n?.Resize(W, H); r?.Resize(W, H);
                foreach (var (x, y, count, balls) in new[] { (.5, .5, 7, true), (1.0, 1.0, 7, true), (0.0, .5, 7, true), (.5, 1.0, 24, true), (.5, 1.0, 7, false) })
                {
                    Mind b = kind switch { "rover" => new RoverBrain(3), "navigator" => new NavBrain(3), _ => new Brain(3) { HasThings = false } }; b.Size = size; b.Wander = false; b.Area = (0, 0, (float)(full.Width * k), (float)(full.Height * k)); b.SetMood(Mood.Calm); b.Position = b.Clamp(new((float)(x * full.Width * k), kind == "robot" ? (float)(y * full.Height * k) : 9999));
                    void Draw() { var g = GCHandle.Alloc(px, GCHandleType.Pinned); nint p = g.AddrOfPinnedObject(); if (b is RoverBrain u) a!.Draw(u.Pose, p, W * 4); else if (b is NavBrain v) n!.Draw(v.Pose, p, W * 4); else if (b is Brain z) r!.Draw(z.Pose, new(.12f, .85f, 1.4f), p, W * 4); g.Free(); }
                    for (int i = 0; i < 60; i++) b.Step(1 / 60f, new(1200, 300)); Draw(); var body = b.Body; Point Lamp() => new(b.Source.X / k, b.Source.Y / k); var f = new Fan(Set(count, balls), Skin.For(kind, false, false, true), full, new(body.L / k, body.T / k, (body.R - body.L) / k, (body.B - body.T) / k), Lamp(), k) { Lamp = () => Lamp(), Wait = .24 }; f.Measure(new(f.Width, f.Height)); f.Arrange(new(0, 0, f.Width, f.Height)); f.Again();
                    double far = 0; b.Work(Chore.Fan, new((float)(f.Aim.X * k), (float)(f.Aim.Y * k)), null); for (int i = 0; i < 150; i++) { b.Step(1 / 60f, new(1200, 300)); if (r is not null) Draw(); f.Step(1 / 60.0); if (i == 20 && count == 7 && balls && x == .5) o.Add(Both()); if (i > 45) far = Math.Max(far, (f.Light - Lamp()).Length); } o.Add(Both()); Say(far < 4, $"{kind} at {x:0.0} {y:0.0}, {count} {(balls ? "balls" : "cards")}: the light is at the hand, at most {far:0.0} away; hand {b.Source - b.Position:0}");
                    BitmapSource Both()
                    {
                        Draw(); f.InvalidateVisual(); f.UpdateLayout(); var pic = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, px, W * 4); var t = new RenderTargetBitmap((int)(f.Width * k), (int)(f.Height * k), 96 * k, 96 * k, PixelFormats.Pbgra32); t.Render(f); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.PushClip(new RectangleGeometry(new(0, 0, f.Width, f.Height))); d.DrawImage(pic, new((b.Position.X - W / 2f) / k - f.Origin.X, (b.Position.Y - H / 2f) / k - f.Origin.Y, W / k, H / k)); d.DrawImage(t, new(0, 0, f.Width, f.Height)); d.Pop(); } var c = new RenderTargetBitmap(t.PixelWidth, t.PixelHeight, 96 * k, 96 * k, PixelFormats.Pbgra32); c.Render(v); return c;
                    }
                }
                NoteCheck.Sheet_(Path.Combine(dir, $"hands_{kind}.png"), false, k, 2700, [.. o]); o.Clear(); a?.Dispose(); n?.Dispose(); r?.Dispose();
            }
        }
        catch (Exception e) { Say(false, e.ToString()); } return bad > 0 ? 1 : 0;
    }
}

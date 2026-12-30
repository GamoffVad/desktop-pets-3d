using System.IO;
using System.Runtime.InteropServices;
namespace Dvadtsatka;

internal static partial class FeastCheck
{
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint handle, uint colour, byte opacity, uint flags);

    // Reproduce adding two desktop sheets to three already rendered pets.
    // Keep every device and transparent window alive through the transition.
    private static unsafe FeastRenderer StartSnowWithPets(string dir, TextWriter log)
    {
        const int W = 1280, H = 720;
        var s = new Scene2(3, area: (0, 0, W, H), who: "ABC");
        var kinds = new[] { "robot", "navigator", "rover" }.Select(id => Kind.All.First(k => k.Id == id)).ToArray();
        using var a = kinds[0].Drawer(s.A);
        using var b = kinds[1].Drawer(s.B);
        using var c = kinds[2].Drawer(s.C);
        Drawer[] draw = [a, b, c];
        var windows = kinds.Select(k => new LayeredWindow("test " + k.Id)).ToArray();
        FeastRenderer? renderer = null;
        int frames = 0, least = int.MaxValue;
        var layers = new (byte[], int, int, int, int)[5];
        void Draw(bool save)
        {
            for (int i = 0; i < draw.Length; ++i)
            {
                var m = s.All[i];
                var win = windows[i];
                int h = (int)m.Size, w = (int)(h * kinds[i].Aspect);
                int left = (int)m.Position.X - w / 2, top = (int)m.Position.Y - h / 2;
                draw[i].Resize(w, h);
                win.Resize(w, h);
                draw[i].Render();
                if (draw[i].Read(win.Bits, win.Stride, true) != 1 || !win.Present(left, top))
                    throw new InvalidOperationException($"Failed to present {kinds[i].Id} on frame {frames}");
                if (i == 1)
                {
                    int pixels = 0;
                    for (int y = Math.Max(0, -top); y < Math.Min(h, H - top); y++)
                    for (int x = Math.Max(0, -left); x < Math.Min(w, W - left); x++)
                        if (((uint*)win.Bits)[y * (win.Stride / 4) + x] >= 0xc0000000u) pixels++;
                    if (pixels < 200) throw new InvalidOperationException($"Missing Navigator on frame {frames}");
                    least = Math.Min(least, pixels);
                }
                if (!save) continue;
                var picture = new byte[w * h * 4];
                Marshal.Copy(win.Bits, picture, 0, picture.Length);
                layers[i + 1] = (picture, w, h, left, top);
            }
            frames++;
        }
        try
        {
            Draw(false);
            renderer = new FeastRenderer();
            using var back = new SnowSheet(renderer.Device, "check back");
            using var front = new SnowSheet(renderer.Device, "check front");
            var snow = new Air { X = W / 2, Y = H, Time = 20, Drift = 7, Fall = 1.5f };
            for (int i = 0; i < 4; i++)
            {
                bool holiday = i == 2;
                if (holiday && !s.Ask(Duo.Feast, new(640, 200))) throw new InvalidOperationException("No holiday");
                s.Step(new(640, 200));
                snow.Tree = holiday; snow.Q = 2.4f; snow.Lit = snow.Burn = snow.Hung = snow.Star = holiday ? 1 : 0;
                renderer.Resize(W, H, desktop: !holiday);
                back.Draw(renderer, snow, false, W, H); front.Draw(renderer, snow, true, W, H);
                renderer.Device.ImmediateContext.Flush();
                if (!back.Read(renderer, false, !holiday) || !front.Read(renderer, true, !holiday))
                    throw new InvalidOperationException("Lost snow in multi-window test");
                back.Present(0, 0); front.Present(0, 0);
                // Force the Win32 failure mode that rejects further per-pixel
                // updates until WS_EX_LAYERED is reset. Test windows stay hidden.
                if (i == 1 && !SetLayeredWindowAttributes(windows[1].Handle, 0, 0, 2))
                    throw new InvalidOperationException("Could not test layered window recovery");
                Draw(i == 1);
                if (i == 1)
                {
                    layers[0] = (renderer.Shoot(snow, false), W, H, 0, 0);
                    layers[4] = (renderer.Shoot(snow, true), W, H, 0, 0);
                    Save(Path.Combine(dir, "navigator-snow.png"), W, H, Wall(W, H, 0), layers);
                }
            }
            log.WriteLine($"Navigator: {frames} complete frames, at least {least} solid pixels on screen, three pets + snow, alpha recovery + New Year OK");
            return renderer;
        }
        catch { renderer?.Dispose(); throw; }
        finally { foreach (var win in windows) { win.Free(); win.Destroy(); } }
    }
}

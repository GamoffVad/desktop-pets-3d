using System.Diagnostics;
using System.IO;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Dvadtsatka;

internal static partial class FeastCheck
{
    // --feast <folder> graphics. Use real GPU surfaces and hidden layered windows,
    // without changing the user's settings or requiring a visible desktop pet.
    private static unsafe void Graphics(string dir)
    {
        using var log = new StreamWriter(Path.Combine(dir, "graphics.txt")) { AutoFlush = true };
        log.WriteLine($"Dvadtsatka {typeof(FeastCheck).Assembly.GetName().Version}, Windows {Environment.OSVersion.Version}, .NET {Environment.Version}");
        log.WriteLine($"Desktop scale {Native.Scale(0, 0):P0}, compatibility={GraphicsProfile.Compatible}");
        log.WriteLine($"Precompiled shaders={ShaderLibrary.Baked}");
        int failures = 0;
        // Include padding at the end of the scanlines. The padding may be arbitrary.
        uint* test = stackalloc uint[8 * 5];
        new Span<uint>(test, 8 * 5).Clear();
        test[7] = 0xffffffff;
        if (Stage.ValidFrame((nint)test, 32, 5, 5, false) || !Stage.ValidFrame((nint)test, 32, 5, 5, true))
            throw new InvalidOperationException("Transparent frame check");
        test[2 * 8 + 2] = 0xff404040;
        if (!Stage.ValidFrame((nint)test, 32, 5, 5, false)) throw new InvalidOperationException("Pitched frame");
        test[4 * 8 + 3] = 0xff00ff00;
        if (Stage.ValidFrame((nint)test, 32, 5, 5, false)) throw new InvalidOperationException("Damaged frame");
        var fill = new uint[64 * 64];
        fixed (uint* p = fill)
        {
            for (int i = 12; i < 52; i++) fill[46 * 64 + i] = 0x66000000;
            if (!Stage.ValidFrame((nint)p, 256, 64, 64, false) || Stage.ValidFrame((nint)p, 256, 64, 64, false, true))
                throw new InvalidOperationException("Navigator shadow mistaken for its body");
            Array.Fill(fill, 0xff00ff00u);
            if (SnowSheet.Healthy((nint)p, 256, 64, 64, false)) throw new InvalidOperationException("Green sheet");
            Array.Fill(fill, 0x0000ff00u);
            if (SnowSheet.Healthy((nint)p, 256, 64, 64, false)) throw new InvalidOperationException("Invalid alpha");
            Array.Fill(fill, 0xfff0f0f8u);
            if (!SnowSheet.Healthy((nint)p, 256, 64, 64, true)) throw new InvalidOperationException("Neutral snow");
        }
        byte[] small = [0, 1, 2, 0, 2, 3, 4, 0, 4, 5, 6, 0, 6, 7, 8, 0];
        Stage.HalfMap(small, 2, 2);
        if (small[0] != 3 || small[1] != 4 || small[2] != 5 || small[3] != 0)
            throw new InvalidOperationException("Lost RGB or alpha when scaling the texture");
        log.WriteLine("Empty, deliberately hidden, shadow-only, padded, green and damaged frames OK");
        var s = new Scene2(7, who: "ABC");
        foreach (var k in Kind.All.Take(3))
        {
            var m = s.All.First(x => x.Show(s.Time).Id == k.Id);
            using var draw = k.Drawer(m);
            var window = new LayeredWindow("resize check");
            try
            {
                int count = 0, least = int.MaxValue;
                foreach (var size in new[] { 330, 640, 405, 325, 280, 215, 200, 195, 190, 185, 180, 175, 170, 165, 160, 300, 160 })
                {
                    int h = (int)Math.Round(size * k.Air), w = (int)(h * k.Aspect);
                    m.Size = h;
                    m.Position = m.Clamp(m.Position);
                    s.Step(new(960, 200));
                    draw.Resize(w, h);
                    var old = window.Bits;
                    int oldPitch = window.Stride;
                    if (!window.TryResize(w, h, reuse: true) || window.Stride < w * 4 ||
                        (oldPitch > w * 4 && old != window.Bits))
                        throw new InvalidOperationException("Bitmap replacement during shrink");
                    draw.Render();
                    int read = draw.Read(window.Bits, window.Stride, true);
                    int visible = 0;
                    var px = (uint*)window.Bits;
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if ((px[y * (window.Stride / 4) + x] >> 24) > 40) visible++;
                    if (read != 1 || visible < w * h / 200)
                    {
                        failures++;
                        log.WriteLine($"FAIL {k.Id} {size} {w}x{h} read={read} visible={visible}");
                    }
                    else if (!window.Present(0, 0)) throw new InvalidOperationException("Present " + k.Id);
                    nint before = window.Bits;
                    if (window.TryResize(0, h) || window.Bits != before || window.Stride < w * 4)
                        throw new InvalidOperationException("Lost surface after a failed resize");
                    least = Math.Min(least, visible);
                    count++;
                }
                log.WriteLine($"{k.Id} frames={count} minimum visible pixels={least}");
                // Hold the pose and move by a quarter pixel, even across a window
                // boundary. Compare the alpha centroid in desktop coordinates.
                double startX = 0, worst = 0;
                for (int step = 0; step <= 4; step++)
                {
                    float x = step / 4f, origin = MathF.Round(x);
                    draw.Surface.PixelOffset = new(x - origin, 0);
                    draw.Render();
                    if (draw.Read(window.Bits, window.Stride, true) != 1)
                        throw new InvalidOperationException("Subpixel frame");
                    double mass = 0, moment = 0;
                    for (int y = 0; y < (int)m.Size; y++)
                    for (int col = 0; col < (int)(m.Size * k.Aspect); col++)
                    {
                        byte alpha = ((byte*)window.Bits)[y * window.Stride + col * 4 + 3];
                        mass += alpha;
                        moment += alpha * col;
                    }
                    double center = origin + moment / mass;
                    if (step == 0) startX = center;
                    worst = Math.Max(worst, Math.Abs(center - startX - x));
                }
                log.WriteLine($"{k.Id} subpixel motion worst error {worst:0.000} px");
                if (!double.IsFinite(worst) || worst >= .24) failures++;
            }
            finally { window.Free(); window.Destroy(); }
        }

        using var r = StartSnowWithPets(dir, log);
        const int W = 1280, H = 720;
        r.Resize(W, H);
        using (var dxgi = r.Device.QueryInterface<IDXGIDevice>())
        using (var gpu = dxgi.GetAdapter())
        using (var adapter = gpu.QueryInterface<IDXGIAdapter1>())
            log.WriteLine($"GPU {adapter.Description1.Description} compatibility={GraphicsProfile.Compatible}, software={GraphicsProfile.Software}");
        var air = new Air { X = W / 2, Y = H, Time = 18, Drift = 7, Fall = 1.5f };
        byte[][] first = [r.Shoot(air, false), r.Shoot(air, true)];
        byte[][] clean = [r.Shoot(air, false), r.Shoot(air, true)];
        air.Tree = true;
        air.Lit = air.Burn = air.StarGlow = 1;
        air.TreeAt = new(0, 10, 0);
        air.Sky = new(1, .1f, 0);
        air.Lamps[1] = 2;
        air.Clear();
        if (air.Tree || air.Lit != 0 || air.Burn != 0 || air.StarGlow != 0 ||
            air.Lamps.Any(x => x != 1) || air.Sky != default || air.TreeAt != default)
            throw new InvalidOperationException("Tree lighting remained active");
        air.X = W / 2; air.Y = H; air.Time = 18; air.Drift = 7; air.Fall = 1.5f;
        byte[][] after = [r.Shoot(air, false), r.Shoot(air, true)];
        Save(Path.Combine(dir, "snow.png"), W, H, Wall(W, H, 0), (after[0], W, H, 0, 0), (after[1], W, H, 0, 0));
        for (int layer = 0; layer < 2; layer++)
        {
            int changed = 0, warmup = 0, delta = 0, tinted = 0, visible = 0, invalid = 0;
            var px = after[layer];
            for (int i = 0; i < px.Length; i += 4)
            {
                int a = px[i + 3], b = px[i], g = px[i + 1], red = px[i + 2];
                int high = Math.Max(red, Math.Max(g, b)), low = Math.Min(red, Math.Min(g, b));
                if (!first[layer].AsSpan(i, 4).SequenceEqual(clean[layer].AsSpan(i, 4))) warmup++;
                if (!px.AsSpan(i, 4).SequenceEqual(clean[layer].AsSpan(i, 4)))
                {
                    if (changed++ < 5) log.WriteLine($"Difference ({i / 4 % W},{i / 4 / W}) {BitConverter.ToUInt32(clean[layer], i):X8} -> {BitConverter.ToUInt32(px, i):X8}");
                    for (int c = 0; c < 4; c++) delta = Math.Max(delta, Math.Abs(px[i + c] - clean[layer][i + c]));
                }
                if (a > 20) visible++;
                if (high - low > a / 4 + 2) tinted++;
                if (high > a) invalid++;
            }
            log.WriteLine($"snow layer={layer} visible={visible} warmup={warmup} changed after lights={changed} max delta={delta} tinted={tinted} invalid={invalid}");
            // Hardware MSAA resolves can round isolated edge samples by one byte value,
            // even between the two identical control frames captured above.
            if (visible < 50 || changed > 32 || delta > 1 || tinted > 0 || invalid > 0) failures++;
        }
        using var target = r.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget));
        using var view = r.Device.CreateRenderTargetView(target);
        for (int run = 0; run < 3; run++)
        {
            const int n = 30;
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                air.Time += 1 / 60f;
                r.Render(air, false, view);
                if (i == n - 1) r.Shoot(air, true); // wait for the GPU at the end of the batch
                else r.Render(air, true, view);
            }
            log.WriteLine($"two snow layers {W}x{H} {clock.Elapsed.TotalMilliseconds / n:0.00} ms/frame");
        }
        // Present real, hidden windows through the same two paths as SnowLayer.
        using var back = new SnowSheet(r.Device, "behind");
        using var front = new SnowSheet(r.Device, "in front");
        foreach (var (w, h) in new[] { (W, H), (853, 503), (421, 357), (W, H) })
        {
            r.Resize(w, h);
            air.X = w / 2f; air.Y = h;
            back.Draw(r, air, false, w, h);
            front.Draw(r, air, true, w, h);
            r.Device.ImmediateContext.Flush();
            if (!back.Read(r, false, true) || !front.Read(r, true, true))
                throw new InvalidOperationException("Healthy layer rejected");
            back.Present(0, 0); front.Present(0, 0);
        }
        log.WriteLine("Two hidden snow windows, resize and present OK");
        // The bright lamps themselves are intentional. The colour guard should
        // accept them and the green needles as part of a mixed-colour picture.
        var holiday = new Air { X = W / 2, Y = H, Q = 3.5f, Time = 72, Drift = 7, Fall = .6f,
            Tree = true, TreeSnow = 1, Star = 1, Lit = 1, Hung = 1, Burn = 1, StarGlow = 1 };
        var tree = r.Shoot(holiday, false);
        var overlay = r.Shoot(holiday, true);
        fixed (byte* p = tree)
        {
            if (!SnowSheet.Healthy((nint)p, W * 4, W, H, false)) throw new InvalidOperationException("Tree rejected");
            int solid = 0, lights = 0;
            for (int y = H / 2; y < H - 80; y++)
            for (int x = W / 2 - 200; x < W / 2 + 200; x++)
            {
                byte* q = p + (y * W + x) * 4;
                if (q[3] < 120) continue;
                solid++;
                if (q[0] > 170 && q[2] > 170) lights++;
            }
            log.WriteLine($"Tree: {solid} dense pixels, {lights} highlights");
            if (solid < 1000 || lights < 20) failures++;
        }
        Save(Path.Combine(dir, "tree.png"), W, H, Wall(W, H, 0), (tree, W, H, 0, 0), (overlay, W, H, 0, 0));
        CheckFlyingPet(r, back, front, log);
        r.Resize(W, H);
        air.Drift = 0;
        air.Round = true;
        air.SnowField = new(0, 0, W, H);
        air.Feet.Add(new(W / 2f, H / 2f, 450, 0));
        var full = r.Shoot(air, false);
        const int crop = 160, width = W - crop * 2;
        r.Resize(width, H - crop);
        air.SnowField = new(-crop, -crop, W, H);
        air.X -= crop; air.Y -= crop;
        air.Feet[0] = new(W / 2f - crop, H / 2f - crop, 450, 0);
        var partial = r.Shoot(air, false);
        int samples = 0, moved = 0;
        for (int y = 80; y < H - crop - 20; y++)
        for (int x = 80; x < width - 80; x++)
        {
            int a = full[((y + crop) * W + x + crop) * 4 + 3];
            int b = partial[(y * width + x) * 4 + 3];
            if (Math.Max(a, b) > 20) samples++;
            if (Math.Abs(a - b) > 16) moved++;
        }
        log.WriteLine($"Snow stayed in place after cropping: {samples} pixels, {moved} changed by over 16/255 alpha");
        if (samples < 100 || moved > samples / 100) failures++;
        if (!back.UsesBitmap)
        {
            r.Device.ImmediateContext.ClearState();
            back.SwitchToBitmap(); front.SwitchToBitmap();
            r.Simple = true;
            r.Resize(width, H - crop);
            back.Draw(r, air, false, width, H - crop);
            front.Draw(r, air, true, width, H - crop);
            if (!back.Read(r, false, true) || !front.Read(r, true, true))
                throw new InvalidOperationException("Fallback read");
            back.Present(0, 0); front.Present(0, 0);
            log.WriteLine("DirectComposition to bitmap at unchanged size OK");
        }
        if (failures != 0) throw new InvalidOperationException($"{failures} graphics checks failed");
        log.WriteLine("OK");
    }

    private static void CheckFlyingPet(FeastRenderer renderer, SnowSheet back, SnowSheet front, TextWriter log)
    {
        const int W = 1280, H = 720;
        // A monitor on the left, with a top taskbar. Move a pet across the
        // previous 160 px boundaries in both directions. Keep the snow clock
        // still for pixel comparisons, then present with snow falling.
        var area = (-1280f, 40f, 0f, 760f);
        var pet = new Seen { Id = "navigator", At = new(-875, 658), Area = area, Feet = 102,
            Wide = 28, Px = 2, Stands = true, Steps = [new(0, 0, 7.6f, 0)] };
        Seen[] pets = [pet];
        var heap = new SnowHeap();
        var play = new SnowPlay(3);
        var air = new Air();
        SnowBed bed = default;
        for (int i = 0; i <= 160; i++) bed = heap.Step(pets, area, i * .1, false);
        if (bed.High != SnowHeap.High) throw new InvalidOperationException("Heap warmup");
        var original = bed;
        renderer.Resize(W, H, desktop: true);
        int frames = 0, moved = 0, visible = 0;
        byte[][]? reference = null;
        var timer = Stopwatch.StartNew();
        foreach (int x in new[] { 95, 159, 161, 345, 640, 919, 1167, 994, 799, 639, 478, 260, 100 })
        {
            pet.At = new(area.Item1 + x, 480 - 320 * MathF.Sin(frames * MathF.PI / 12));
            pet.Dragged = frames < 2;
            pet.Stands = frames == 0 || frames == 7;
            bed = heap.Step(pets, area, 16 + frames / 60.0, false);
            if (bed != original) throw new InvalidOperationException("Heap moved while throwing");
            air.DesktopSnow(bed, pets, play, 1, 17, true);
            if (air.Steps.Count != 0) throw new InvalidOperationException("Footprint in mid-air");
            air.Fall = 0;
            byte[][] pixels = [renderer.Shoot(air, false), renderer.Shoot(air, true)];
            reference ??= pixels;
            for (int layer = 0; layer < 2; layer++)
            for (int i = 3 + (H - 100) * W * 4; i < pixels[layer].Length; i += 4)
            {
                if (frames == 0 && pixels[layer][i] > 16) visible++;
                if (Math.Abs(pixels[layer][i] - reference[layer][i]) > 4) moved++;
            }
            air.Fall = 1.5f; air.Time += frames / 60f;
            back.Draw(renderer, air, false, W, H); front.Draw(renderer, air, true, W, H);
            renderer.Device.ImmediateContext.Flush();
            if (!back.Read(renderer, false, true) || !front.Read(renderer, true, true))
                throw new InvalidOperationException("Invalid layer during throw");
            back.Present(-W, 40); front.Present(-W, 40);
            foreach (var sheet in new[] { back, front })
                if (!Native.GetWindowRect(sheet.Handle, out var rect) || rect.L != -W || rect.T != 40 ||
                    rect.R != 0 || rect.B != H + 40) throw new InvalidOperationException("Snow window moved during throw");
            frames++;
        }
        pet.At = new(bed.X, bed.Y - pet.Feet); pet.Stands = true;
        air.DesktopSnow(bed, pets, play, 1, 18, true);
        if (air.Steps.Count != 1) throw new InvalidOperationException("Missing footprint on landing");
        log.WriteLine($"Throw: {frames} positions, {visible} heap pixels, {moved} changed, windows fixed, landing OK, {timer.ElapsedMilliseconds} ms");
        if (visible < 300 || moved != 0) throw new InvalidOperationException("Unstable heap silhouette");
    }
}

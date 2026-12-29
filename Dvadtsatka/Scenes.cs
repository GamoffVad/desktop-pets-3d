using System.Numerics;
namespace Dvadtsatka;

internal enum Scene { Wave, Dance, Flip, Barrel, Stretch, Sneeze, Look, Juggle, Read, Balloon, Umbrella, Lens, Butterfly, Peek, Perch, Hiccup, Tag, Shiver, Yes, No, Tickle, Purr, Nod, Dizzy, Type, Bumped, Clap, Together, /* an arm up, light in the hand */ Hold, /* a snowball has hit him; he throws one */ Snowed, Throw }

/// <summary>Scenes: short pieces the pet plays by itself. Each adds turns to the bones, so the look, the breathing and the springs go on underneath.</summary>
internal sealed partial class Brain
{
    internal const int BookSlot = 0, BalloonSlot = 1, UmbrellaSlot = 2, LensSlot = 4, FlyerSlot = 5, WingL = 6, WingR = 7;
    internal static readonly (Scene Scene, string Name, float Length, float Weight)[] Book =
    [
        (Scene.Wave, "Привет", 2.8f, 1), (Scene.Dance, "Танец", 8, 1.6f), (Scene.Flip, "Сальто", 1.7f, .8f), (Scene.Barrel, "Бочка", 1.6f, .6f), (Scene.Stretch, "Потянуться", 3.4f, .8f), (Scene.Sneeze, "Чихнуть", 2.9f, .7f),
        (Scene.Look, "Оглядеться", 5.2f, 1.2f), (Scene.Juggle, "Чеканка", 7, 1.4f), (Scene.Read, "Книга", 13, 1.5f), (Scene.Balloon, "Шарик", 10, 1.3f), (Scene.Umbrella, "Зонтик", 10, 1.3f),
        (Scene.Lens, "Лупа", 8.5f, 1.3f), (Scene.Butterfly, "Бабочка", 13, 1.5f), (Scene.Peek, "Прятки", 9.5f, 1.1f), (Scene.Perch, "На окне", 16, 1.2f), (Scene.Hiccup, "Икота", 3.2f, .6f), (Scene.Tag, "Догонялки", 12, .7f), (Scene.Shiver, "Помехи", 1.9f, .4f),
        (Scene.Yes, "", 1.5f, 0), (Scene.No, "", 1.5f, 0), (Scene.Tickle, "", 1.8f, 0), (Scene.Purr, "", 2.6f, 0), (Scene.Nod, "", 6.5f, 0), (Scene.Dizzy, "", 3.6f, 0), (Scene.Type, "Печать", 7, 0), (Scene.Bumped, "", 2.2f, 0), (Scene.Clap, "", 2.4f, 0), (Scene.Together, "", 1, 0), (Scene.Hold, "", 3, 0), (Scene.Snowed, "", 2.9f, 0), (Scene.Throw, "", 2.2f, 0),
    ];
    private static float LengthOf(Scene s) => Book.First(b => b.Scene == s).Length;

    private Scene? scene, leaving; private float at, leftAt, leaveWeight, nextScene = 6, thrustWant = -1, flySpeed = 1, side, dizzy; private (float, float, float)? face; private Vector2? lookAt; private Vector2 whip, home, spot; private bool quiet, demo; private int step; private readonly Queue<Scene> recent = new(); private Vector2 float1, float1V;
    // typing: only the moments of key presses are known, never the keys
    private readonly Queue<float> presses = new(); private float lastKey = -99, tapL, tapR, typedFor; private bool tapSide; private int typedAll, sinceEnter; private int glint; private float glintAt, desk, calm, pressL, pressR, reachL, reachR, aimL, aimR, enter;
    public Scene? Now => scene; public bool HasThings = true;

    public void Begin(Scene s, float from = 0)
    {
        if (scene is not null) EndScene(); scene = s; at = from; step = 0; flySpeed = 1; free = false; home = Position; hasTarget = false; side = rnd.Next(2) == 0 ? -1 : 1; float1 = float1V = default; if (s != Scene.Type) recent.Enqueue(s); if (recent.Count > 6) recent.Dequeue();
    }
    /// <summary>From the menu: play it now, even if the pet slept.</summary>
    public void Demo(Scene s) { if (Asleep) { Asleep = false; still = 0; } Mood = UserMood; DieClock = -1; Pose.Die = 0; DieValue = 0; if (s == Scene.Type) typedFor = LengthOf(s); Begin(s); demo = true; }
    private void EndScene() { if (scene is null) return; leaving = scene; leftAt = at; leaveWeight = 1; scene = null; free = false; flySpeed = 1; demo = false; nextScene = R(7, 17); if (leaving is Scene.Balloon or Scene.Umbrella or Scene.Perch) hasTarget = false; }

    /// <summary>The person pressed n keys since the last call.</summary>
    public override void Typed(int n)
    {
        if (Attend) n = 0;
        float t = Pose.Time; for (int i = 0; i < n; i++) presses.Enqueue(t); while (presses.Count > 0 && t - presses.Peek() > 2) presses.Dequeue(); if (n == 0) return; lastKey = t; still = 0;
        if (scene == Scene.Type) { Tap(); typedAll += n; } else if (presses.Count >= 4 && !Dragged && DieClock < 0 && scene is not (Scene.Together or Scene.Tag or Scene.Flip or Scene.Barrel or Scene.Balloon or Scene.Umbrella)) { if (Asleep) { Asleep = false; } typedFor = 0; typedAll = 0; Begin(Scene.Type); calm = 0; sinceEnter = 0; side = Position.X < (Area.L + Area.R) / 2 ? 1 : -1; }
    }
    private float Pace => presses.Count / 2f; // keys a second
    /// <summary>One stroke in the air: the hands take turns and reach for different places; now and then the right hand strikes a big "Enter".</summary>
    private void Tap()
    {
        if (enter > 0) return; if (++sinceEnter > 13 + rnd.Next(9)) { sinceEnter = 0; enter = 1; F.Key(true); return; }
        F.Key();
        tapSide = rnd.Next(6) == 0 ? tapSide : !tapSide; glint = tapSide ? 1 : 2; glintAt = Pose.Time + .05f; if (tapSide) { tapL = 1; reachL = R(-1, 1); } else { tapR = 1; reachR = R(-1, 1); }
    }

    private void Choose(float dt, float cursorSpeed)
    {
        if (scene is not null || Attend || Asleep || Dragged || DieClock >= 0 || hasTarget || Pose.Emote is not null || spin > 0) return; if ((nextScene -= dt) > 0) return;
        var can = Book.Where(b => b.Weight > 0 && !recent.Contains(b.Scene) && (HasThings || b.Scene is not (Scene.Read or Scene.Balloon or Scene.Umbrella or Scene.Lens or Scene.Butterfly)) && (Wander || b.Scene is not (Scene.Balloon or Scene.Umbrella or Scene.Peek or Scene.Perch or Scene.Tag or Scene.Lens)) && (b.Scene != Scene.Tag || cursorSpeed > 200) && (b.Scene != Scene.Perch || PerchPlace() is not null)).ToArray();
        float sum = can.Sum(b => b.Weight), x = R(0, sum); foreach (var b in can) if ((x -= b.Weight) <= 0) { if (rnd.Next(4) == 0 && UserMood == Mood.Bored) { Play("Bored"); nextScene = R(8, 16); } else Begin(b.Scene); return; }
    }

    private Vector2? PerchPlace()
    {
        if (Window?.Invoke() is not { } w) return null; float y = w.T - 53 * Px; // the nozzle is 53 cm under the middle of the picture... the robot sits a little above the edge
        if (y < Area.T + 74 * Px || w.R - w.L < 200 * Px) return null; float x = Math.Clamp(home.X, w.L + 90 * Px, w.R - 90 * Px); return new(x, y);
    }

    private Vector3 Hand(bool right) => Vector3.Transform(new Vector3(right ? -37 : 37, -4, 27), right ? Pose.ArmRNow : Pose.ArmLNow); // the tip of an arm where it is now; the robot's right is on the viewer's left
    private static float Pop(float t, float length, float quick = .35f) { float a = Math.Clamp(t / quick, 0, 1), b = Math.Clamp((length - t) / quick, 0, 1), s = Math.Min(a, b); return s <= 0 ? 0 : 1 + 2.2f * (s - 1) * (s - 1) * (s - 1) + 1.2f * (s - 1) * (s - 1); } // grows with a small jump past the full size
    private void Hold(int slot, float size, Vector3 where, float nod = 0, float tilt = 0, float turn = 0) { if (size <= .01f) return; const float D = MathF.PI / 180; Pose.Props[slot] = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(tilt * D) * Matrix4x4.CreateRotationX(nod * D) * Matrix4x4.CreateRotationZ(turn * D) * Matrix4x4.CreateTranslation(where); }
    private Vector2 LookTo(Vector3 p) => new(MathF.Atan2(p.X, 95) * 57.3f, MathF.Atan2(98 - p.Z, 95) * 57.3f);

    private void RunScene(float dt)
    {
        desk += ((scene == Scene.Type ? -40 * side : 0) - desk) * (1 - MathF.Exp(-dt * 5)); // at the invisible desk the pet sits half turned, so that the hands are seen
        if (leaving is { } old) { leaveWeight -= dt * 3.6f; leftAt += dt; if (leaveWeight <= 0) leaving = null; else if (scene is null) Act(old, leftAt, leaveWeight * leaveWeight * (3 - 2 * leaveWeight), 0, false); }
        if (scene is not { } s) return; if (Dragged) { EndScene(); return; } if (s == Scene.Together) { Together(dt); return; }
        at += dt; float len = LengthOf(s); if (s == Scene.Hold && fanned) len = Math.Min(600, letAt + .4f); if (s == Scene.Type) { typedFor = Math.Max(typedFor, demo ? 0 : at + 2.2f - (Pose.Time - lastKey)); len = Math.Max(typedFor, 1.2f); }
        if (at >= len) { EndScene(); return; } Act(s, at, Smooth(0, .25f, at) * Smooth(0, .3f, len - at), dt, true, len);
    }
    private bool Once(int n, float t, float when) { if (step != n || t < when) return false; step++; return true; }

    private void Act(Scene s, float t, float w, float dt, bool live, float len = 0)
    {
        var p = Pose; if (len == 0) len = LengthOf(s); float k = K; float Sin(float hz, float phase = 0) => MathF.Sin((t * hz + phase) * 6.2832f);
        void Arm(bool right, float up, float forward = 0, float turn = 0) => p.Add(right ? "arm_R" : "arm_L", -forward * w, (right ? up : -up) * w, (right ? turn : -turn) * w);
        void Head(float nod, float tilt = 0, float turn = 0) => p.Add("head", nod * w, tilt * w, turn * w); void Body(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0) => p.Add("body", nod * w, tilt * w, turn * w, x * w, 0, z * w); void Face(float b, float o, float h) { if (live) face = (b, o, h); }
        switch (s)
        {
            case Scene.Wave: Arm(true, 128 + 24 * Sin(2.4f), 14); Arm(false, 12); Head(-3, 9 + 3 * Sin(1.2f)); Body(0, -5); Face(0, 0, 1); break;

            case Scene.Dance:
            {
                float beat = t * 2.05f, b = MathF.Sin(beat * 3.1416f), hop = MathF.Abs(MathF.Cos(beat * 3.1416f)); int bar = (int)(beat / 4) % 3; Face(0, 0, 1); quiet = true;
                Body(4 * hop, 11 * b, 16 * MathF.Sin(beat * 1.5708f), 7 * b, 7 * (1 - hop) - 3); Head(6 * hop - 2, -13 * b);
                if (bar == 0) { Arm(true, 70 + 45 * b); Arm(false, 70 - 45 * b); } else if (bar == 1) { Arm(true, 120 + 18 * hop); Arm(false, 120 + 18 * hop); } else { Arm(true, 35, 45 + 40 * b); Arm(false, 35, 45 - 40 * b); }
                if (live && (int)(beat) != (int)(beat - dt * 2.05f)) Emit(rnd.Next(2) == 0 ? Sprite.Note : Sprite.Notes, new(R(38, 60) * (rnd.Next(2) * 2 - 1), -20, R(110, 150)), new(R(-8, 8), 0, 26), R(16, 24), 1.5f, rnd.Next(2) == 0 ? new(.4f, 1.3f, 1.8f) : new(1.7f, 1.1f, .35f), 0, R(-.6f, .6f)); if (live && Once(0, t, len - 1.1f)) spin = 360;
                break;
            }
            case Scene.Flip: case Scene.Barrel:
            {
                float crouch = Smooth(0, .28f, t) * (1 - Smooth(.32f, .5f, t)), f = Smooth(.35f, 1.15f, t), land = MathF.Exp(-MathF.Pow((t - 1.3f) * 7, 2)); Body(14 * crouch + 10 * land, 0, 0, 0, -11 * crouch - 7 * land); if (s == Scene.Flip) p.Flip = new(-360 * f, 0, 0); else p.Flip = new(0, 360 * f * side, 0);
                Arm(true, 30 + 80 * (f > 0 && f < 1 ? 1 : 0) - 20 * crouch); Arm(false, 30 + 80 * (f > 0 && f < 1 ? 1 : 0) - 20 * crouch); if (t > .3f && t < 1.1f) thrustWant = 1.35f; Face(0, t < 1.1f ? 1 : 0, t < 1.1f ? 0 : 1); if (live && Once(0, t, .34f)) Velocity += new Vector2(s == Scene.Barrel ? side * 260 : 0, -330) * k; if (live && Once(1, t, 1.2f)) Sparkles(new(0, -20, 40), 6, 60, new(.4f, 1.3f, 1.8f)); quiet = true;
                break;
            }
            case Scene.Stretch:
            {
                float up = Smooth(.1f, 1.1f, t) * (1 - Smooth(2.1f, 2.5f, t)), sh = Smooth(2.4f, 2.5f, t) * (1 - Smooth(2.9f, 3.3f, t)); Arm(true, 142 * up + 6 * Sin(6) * up); Arm(false, 142 * up - 6 * Sin(6) * up); Head(-20 * up, 9 * MathF.Sin(t * 60) * sh, 12 * MathF.Sin(t * 47) * sh); Body(-7 * up, 0, 0, 0, 9 * up + 1.2f * MathF.Sin(t * 70) * sh); Face(up > .5f ? .93f : .1f, sh, 0); if (live && sh > .5f) whip = new(MathF.Sin(t * 50) * 40, 0);
                break;
            }
            case Scene.Sneeze:
            {
                float i1 = Smooth(.2f, .4f, t), i2 = Smooth(.7f, .9f, t), i3 = Smooth(1.2f, 1.5f, t), blow = Smooth(1.7f, 1.76f, t), back = 1 - Smooth(1.95f, 2.5f, t); Head((-8 * i1 - 8 * i2 - 10 * i3) * (1 - blow) + 40 * blow * back, 3 * MathF.Sin(t * 40) * (i3 - blow)); Body((-4 * i3) * (1 - blow) + 16 * blow * back); Arm(true, 20 * i3, 60 * blow * back); Arm(false, 20 * i3, 60 * blow * back); Face(blow > 0 && t < 2.1f ? 1 : .35f * i2, t > 2.1f ? 1 : 0, 0);
                if (live && Once(0, t, 1.72f)) { Velocity += new Vector2(0, -260) * k; whip = new(R(-60, 60), 60); for (int i = 0; i < 9; i++) Emit(i % 3 == 0 ? Sprite.Star : Sprite.Puff, new(R(-10, 10), -60, 78), new(R(-70, 70), 0, R(-50, 20)), R(8, 18), R(.5f, 1), new(.7f, 1.2f, 1.5f)); } if (live && Once(1, t, 2.2f)) Sign(Sprite.Ask, 26, new(.5f, 1.2f, 1.7f));
                break;
            }
            case Scene.Look:
            {
                float x = t < 1.4f ? -46 : t < 2.9f ? 46 : t < 4 ? 8 : 0, y = t < 2.9f ? -4 : t < 4 ? -24 : 0; if (live) lookAt = new(x * side, y); Head(0, (t < 2.9f ? 9 * MathF.Sign(x) : 0) * side); if (t > 1 && t < 4) Arm(side > 0, 8, 78); Face(0, .55f, 0); if (live && Once(0, t, 3)) Sign(Sprite.Ask, 30, new(.5f, 1.2f, 1.7f));
                break;
            }
            case Scene.Juggle:
            {
                float tb = Math.Max(0, t - .5f), per = .92f, u = tb / per % 1; int n = (int)(tb / per); bool last = n >= 6; float hgt = 166 + (last ? 30 : 4 * 46 * u * (1 - u)), x = (last ? 0 : 5 * MathF.Sin(n * 2.1f + u * 2)); p.Die = Math.Max(p.Die, .8f * Pop(t, len, .3f)); p.DieAt = new(x, 0, hgt + (last ? 6 * Sin(.8f) : 0)); p.DieSpin += dt * (last ? 1.2f : 5); if (live) lookAt = new(x * 1.2f, -22);
                float hit = MathF.Exp(-u * 9) * (t > .5f && !last ? 1 : 0); Head(9 * hit - 4, x * .7f); Body(0, 0, 0, x * .3f, -6 * hit); Arm(true, 52 + 12 * hit); Arm(false, 52 + 12 * hit); if (live && t > .5f && !last && step <= n) { step = n + 1; whip = new(R(-25, 25), 20); Emit(Sprite.Star, new(x, -20, 164), new(R(-30, 30), 0, 20), 12, .6f, new(.4f, 1.3f, 1.8f)); } if (live && last && step < 90) { step = 90; Sparkles(p.DieAt, 9, 70, new(1.7f, 1.15f, .35f)); } Face(0, last ? 0 : .5f, last ? 1 : 0);
                break;
            }
            case Scene.Read:
            {
                float line = t * .62f % 1, page = t % 4.4f, flip = Smooth(3.7f, 3.95f, page) * (1 - Smooth(4.05f, 4.4f, page)); if (live) lookAt = new(-9 + 18 * Math.Min(1, line * 1.25f), 23); Head(7 + 2 * flip); Arm(true, -6, 62 + 16 * flip); Arm(false, -6, 62); Hold(BookSlot, Pop(t, len) * w, new(0, -58, 50 + 1.6f * Sin(.45f)), -52, 2 * Sin(.3f) + 5 * flip, 0);
                quiet = true; Face(.12f, .2f, 0); if (live && Once(0, t, 5.3f)) Sign(Sprite.Bang, 24, new(1.6f, 1.3f, .5f)); if (live && Once(1, t, 9)) { Hearts(2); } if (t is > 9 and < 11) Face(0, 0, 1); break;
            }
            case Scene.Balloon:
            {
                // the balloon pulls the hand up and lags behind on its thread
                float rise = Smooth(.5f, 1.6f, t), pop = 7.6f; Vector2 lag = new(-Velocity.X / k * .10f, 0); float1V += ((lag - float1) * 16 - float1V * 2.6f) * dt; float1 += float1V * dt; bool there = t < pop; if (there) { Arm(true, 112, 6); Arm(false, 18 + 10 * Sin(.5f)); Body(0, 7 + 5 * Sin(.35f), 8 * Sin(.2f)); }
                var hand = Hand(true); if (there) Hold(BalloonSlot, Pop(t, 99, .5f) * w, hand, 0, -20 + 5 * Sin(.35f) + float1.X, t * 12); if (live) { if (there) { thrustWant = .12f; Velocity += (new Vector2(70 * Sin(.22f, .1f) * k, -78 * rise * k) - Velocity) * (1 - MathF.Exp(-dt * 2.4f)); lookAt = t < 2.2f || t > 6 ? new(-26, -24) : new(22 * Sin(.13f), 14); }
                    if (Once(0, t, pop)) { Sparkles(Hand(true) + new Vector3(-24, -10, 62), 14, 130, new(1.7f, .4f, .3f)); Emit(Sprite.Bang, new(0, -30, 190), new(0, 0, 8), 34, 1.2f, new(1.6f, 1.3f, .5f)); }
                    if (t > pop && t < pop + .75f) { thrustWant = 0; Velocity.Y += 1500 * k * dt; } else if (t >= pop + .75f) thrustWant = 1.3f; }
                if (!there) { float fl = 1 - Smooth(pop + 1.1f, pop + 1.9f, t); Arm(true, 90 * fl + 35 * MathF.Sin(t * 26) * fl); Arm(false, 90 * fl - 35 * MathF.Sin(t * 26) * fl); } Face(0, there ? (t < 2 ? 1 : .3f) : 1, there && t > 2 ? .7f : 0); break;
            }
            case Scene.Umbrella:
            {
                float open = 1.7f; if (live && t < open) { thrustWant = 1.35f; Velocity += (new Vector2(0, -520 * k * Smooth(.2f, .5f, t)) - Velocity) * (1 - MathF.Exp(-dt * 6)); if (t < .3f) Body(12, 0, 0, 0, -8); }
                float sw = MathF.Sin((t - open) * 1.75f), on = Smooth(open, open + .4f, t); if (t > open) { Hold(UmbrellaSlot, Pop(t - open, len - open, .45f) * w, Hand(true), 0, 9 * sw + 15, 25); Arm(true, 112, 8); Arm(false, 34 + 12 * sw); Body(0, 12 * sw, 10 * sw); Head(-3, -6 * sw); }
                if (live && t > open) { thrustWant = .08f; float slow = 1 - Smooth(len - 1.2f, len - .2f, t); Velocity += (new Vector2(150 * MathF.Cos((t - open) * 1.75f) * k, (62 + 26 * MathF.Abs(sw)) * k * slow) - Velocity) * (1 - MathF.Exp(-dt * 3)); lookAt = new(20 * sw, 16); if (Position.Y >= Area.B - 112 * Px && t < len - 1.3f) at = len - 1.3f; }
                Face(0, 0, on); break;
            }
            case Scene.Lens:
            {
                if (live && t < 6.8f) { Vector2 to = Clamp(cursorNow + new Vector2(side * -125, 26) * k); if ((to - Position).Length() > 26 * k) { hasTarget = true; target = to; flyFor = 0; flySpeed = 1.3f; } var c = ToRobot(cursorNow); var l = LookTo(new(c.X, 0, c.Z)); lookAt = new(Math.Clamp(l.X, -15, 15), Math.Clamp(l.Y, -12, 14)); }
                float big = Smooth(.7f, 1.1f, t) * (1 - Smooth(len - .8f, len - .3f, t)) * w; p.EyeR = 1 + .55f * big; p.EyeL = 1 - .12f * big; var eye = Vector3.Transform(new Vector3(-17.5f, -47, 94), p.HeadNow); Hold(LensSlot, Pop(t, len) * w, eye + new Vector3(0, -9, 1.2f * Sin(.6f)), 0, 4 * Sin(.4f), p.Look.X * .8f); Arm(true, 112, 10); Head(4, -4 + 3 * Sin(.35f)); Face(0, 1, 0); if (live && Once(0, t, 2.6f)) Sign(Sprite.Dots, 30, new(.5f, 1.2f, 1.7f)); if (live && Once(1, t, 5.6f)) Sign(Sprite.Bang, 32, new(1.6f, 1.3f, .5f)); quiet = true;
                break;
            }
            case Scene.Butterfly:
            {
                // comes from the side, circles, rests on the antenna, flies off
                var tip = Vector3.Transform(new Vector3(8, 0, 166), p.AntennaNow); float a = t * 1.5f * side; var round = new Vector3(78 * MathF.Sin(a), -34 * MathF.Cos(a) - 24, 122 + 30 * MathF.Sin(t * 2.3f)); var edge = new Vector3(122 * side, 0, 178); float come = Smooth(0, 1.6f, t), sit = Smooth(5.6f, 6.8f, t) * (1 - Smooth(9.6f, 10.3f, t)), go = Smooth(10, len - .1f, t);
                var pos = Vector3.Lerp(Vector3.Lerp(edge, round, come), tip, sit); pos = Vector3.Lerp(pos, new(-118 * side, 0, 205), go); pos.Z += (1 - sit) * 4 * Sin(2.3f); float flap = sit > .97f ? 34 + 26 * Sin(.5f) : 18 + 52 * MathF.Sin(t * 38), head = 34 * MathF.Sin(a) * (1 - sit) + 14; float size = 1.2f * w * Math.Min(1, Pop(t, len, .8f)); const float D = MathF.PI / 180; var body = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationX(-66 * D) * Matrix4x4.CreateRotationZ(head * D) * Matrix4x4.CreateTranslation(pos);
                p.Props[FlyerSlot] = body; p.Props[WingL] = Matrix4x4.CreateRotationY(flap * D) * body; p.Props[WingR] = Matrix4x4.CreateRotationY(-flap * D) * body; if (live) lookAt = sit > .5f ? new(6, -25) : LookTo(pos); if (sit > .6f) { Head(-4); Arm(true, 26); Arm(false, 26); Face(0, 1, 0); quiet = true; thrustWant = .4f; } else if (go > .1f) { Arm(side < 0, 120 + 22 * Sin(2.3f)); Face(0, 0, 1); } else Face(0, .7f, 0); if (live && Once(0, t, 7.2f)) Hearts(2);
                break;
            }
            case Scene.Peek:
            {
                if (live)
                {
                    if (t < dt * 1.5f || spot == default) { side = home.X - Area.L < Area.R - home.X ? -1 : 1; } float edgeX = side < 0 ? Area.L : Area.R; free = true; flySpeed = 1.7f; bool hidden = t < 2.6f || t is > 4.3f and < 5.6f; float x = edgeX + side * (hidden ? 105 : 6) * Px; target = t > 7.6f ? Clamp(home) : new(x, home.Y); hasTarget = true; flyFor = 0; if (t > 7.6f) { free = Math.Abs(Position.X - edgeX) < 70 * Px; }
                    lookAt = t > 7.6f ? null : new(-side * 38, 4); if (Once(0, t, 5.9f)) Emit(Sprite.Bang, new(-side * 52, -30, 165), new(0, 0, 8), 28, 1.2f, new(1.6f, 1.3f, .5f));
                }
                if (t is > 1.5f and < 7.4f) { Body(0, -side * 17); Head(0, -side * 9); Arm(side < 0, 20, 70); } Face(0, t < 5.6f ? .8f : 0, t < 5.6f ? 0 : 1); quiet = true; break;
            }
            case Scene.Perch:
            {
                if (live) { if (PerchPlace() is { } sp) { spot = sp; } else if (t > .2f) { at = Math.Max(at, len - .5f); } hasTarget = t < len - 1; target = spot; flyFor = 0; flySpeed = 1.5f; if ((Position - spot).Length() < 18 * k) { thrustWant = .15f; if (step == 0) { step = 1; for (int i = 0; i < 6; i++) Emit(Sprite.Puff, new(R(-22, 22), -10, 44), new(R(-40, 40), 0, R(2, 12)), R(10, 18), .8f, new(.6f, .8f, .9f)); } } }
                bool sit = (Position - spot).Length() < 40 * k; if (sit) { Body(3, 5 * Sin(.16f), 0, 0, -3); Arm(true, 18, 16 * Sin(.5f)); Arm(false, 18, -16 * Sin(.5f)); Head(0, 6 * Sin(.16f, .2f)); if (live && rnd.NextDouble() < dt * .3) Emit(Sprite.Note, new(R(34, 50), -20, 140), new(6, 0, 20), 18, 1.6f, new(.4f, 1.3f, 1.8f), 0, .4f); } Face(0, 0, sit && t > 4 && t < 9 ? 1 : 0); break;
            }
            case Scene.Hiccup:
            {
                float[] when = [.5f, 1.2f, 1.75f]; foreach (float h in when) { float x = t - h; if (x is > 0 and < .4f) { float j = MathF.Exp(-x * 8); Head(-13 * j); Body(0, 0, 0, 0, 9 * j); Arm(true, 40 * j); Arm(false, 40 * j); if (live) thrustWant = x < .16f ? 0 : 1.35f; } } if (live && step < 3 && t > when[step]) { step++; Velocity += new Vector2(0, step % 2 == 0 ? -170 : 190) * k; whip = new(R(-30, 30), 35); Emit(Sprite.Puff, new(0, -10, 10), new(R(-20, 20), 0, -30), 20, .7f, new(.6f, .8f, .9f)); }
                Face(0, t < 2.2f ? 1 : 0, 0); if (t > 2.3f) { Head(9); Arm(true, 6, 70); } break;
            }
            case Scene.Tag:
            {
                if (live) { Vector2 to = cursorNow - Position + new Vector2(0, 20 * k); float l = to.Length(); if (l > 95 * k) { hasTarget = true; target = Clamp(cursorNow); flyFor = 0; flySpeed = 2.1f; } else if (step < 3 && at > 1) { step++; hasTarget = false; spin = 360; Hearts(3); Velocity -= Vector2.Normalize(to) * 420 * k; if (step == 3) at = Math.Max(at, len - 1.2f); } lookAt = LookTo(ToRobot(cursorNow)); } Arm(true, 40, 40 + 20 * Sin(3)); Arm(false, 40, 40 - 20 * Sin(3)); Face(0, 0, 1); break;
            }
            case Scene.Shiver: { float g = MathF.Floor(t * 18); float j(float x) => MathF.Sin(g * 91.7f + x) * MathF.Cos(g * 37.3f + x * 2); bool off = t < 1.4f; if (off) { Head(5 * j(1), 8 * j(2), 10 * j(3)); Body(0, 4 * j(4), 0, 2.4f * j(5), 1.5f * j(6)); p.Glow = .45f + .8f * MathF.Abs(j(7)); Face(j(8) > .3f ? .9f : 0, j(9) > 0 ? 1 : 0, 0); } else Face(0, 1, 0); if (live && Once(0, t, 1.45f)) Sign(Sprite.Ask, 28, new(.5f, 1.2f, 1.7f)); break; }
            case Scene.Together: DuoAct(duoKind, t, w, dt, false); break;
            case Scene.Snowed: Snowed(t, live, Arm, Head, Body, Face); break; case Scene.Throw: Throwing(t, live, Arm, Head, Body, Face); break;
            case Scene.Bumped:
            {
                float d = MathF.Exp(-t * 4.5f), way = hitFrom.X >= 0 ? 1 : -1, up = 1 - Smooth(.5f, .9f, t), say = Smooth(.9f, 1.1f, t); if (live && Mate is { } m) lookAt = LookTo(ToRobot(m.Where(Crew!.Clock()) + m.Head)); Body(0, way * 20 * d * MathF.Cos(t * 10), 0, way * 5 * d); Head(-6 * d, way * 10 * d); Arm(true, 74 * up + 12 * MathF.Sin(t * 19) * up); Arm(false, 74 * up - 12 * MathF.Sin(t * 19) * up); if (live && Once(0, t, .02f)) Sign(Sprite.Bang, 30, new(1.6f, 1.3f, .5f));
                if (say > 0) switch (flavour) { case 0: Body(0, 5 * MathF.Sin(t * 32) * say); Head(-6 * say); Arm(true, 26 * say, 30); Arm(false, 26 * say, 30); break; case 1: Head(4, 0, 20 * Sin(1.8f) * say); break; default: Arm(true, (112 + 20 * Sin(2.6f)) * say); break; } Face(t > .8f && flavour == 1 ? .5f : 0, t < .8f ? 1 : 0, t > .8f && flavour != 1 ? 1 : 0); break;
            }
            case Scene.Hold: { Arm(fanRight, fanUp + 2.5f * Sin(.4f), 8); p.Add(fanRight ? "arm_R" : "arm_L", 0, 0, 0, (fanRight ? -1.5f : 1.5f) * w, -2 * w, 0); Arm(!fanRight, 16 + 3 * Sin(.4f, .3f)); Body(0, (fanRight ? -1 : 1) * 4); Head(-3, (fanRight ? 1 : -1) * 5); Face(0, .25f, .6f); if (live) { still = 0; if (t % 6 < 1.1f) { var h = Hand(fanRight); lookAt = LookTo(h); } } break; }
            case Scene.Clap: { float c = MathF.Abs(Sin(2.1f)); if (live && Mate is { } m) lookAt = LookTo(ToRobot(m.Where(Crew!.Clock()) + m.Head)); Arm(true, -4, 66, 16 + 20 * c); Arm(false, -4, 66, 16 + 20 * c); Body(3, 0, 0, 0, 2 * c); Head(0, 6 * Sin(1)); Face(0, 0, 1); if (live && Once(0, t, .5f)) Hearts(2); if (live && Once(1, t, 1.3f)) Hearts(1); break; }
            case Scene.Yes: Head(13 * MathF.Max(0, Sin(1.7f)) - 3); Face(0, 0, 1); break;
            case Scene.No: Head(4, 0, 24 * Sin(1.7f)); Face(.35f, 0, 0); break;
            case Scene.Tickle: { float j = MathF.Sin(t * 34); Body(0, 6 * j, 0, 2 * j, 2 * MathF.Abs(j)); Head(-4, -8 * j); Arm(true, 30 + 14 * j, 40); Arm(false, 30 - 14 * j, 40); Face(0, 0, 1); if (live && Once(0, t, .4f)) Hearts(2); break; }
            case Scene.Purr: Body(0, 5 * Sin(.8f), 0, 0, 1.1f * MathF.Sin(t * 60)); Head(-7, 12 * Sin(.8f, .1f)); Arm(true, 24); Arm(false, 24); Face(0, 0, 1); if (live && Once(0, t, .6f)) Hearts(3); break;
            case Scene.Nod: // falls asleep, starts up, falls asleep again
            { float u = t % 3.2f, down = MathF.Pow(Smooth(.3f, 2.3f, u), 1.6f) * (1 - Smooth(2.4f, 2.5f, u)), jerk = Smooth(2.4f, 2.46f, u) * (1 - Smooth(2.6f, 3, u)); Head(25 * down - 7 * jerk, 9 * down); Body(6 * down, 0, 0, 0, -6 * down + 4 * jerk); Face(jerk > .2f ? 0 : .55f + .4f * down, jerk > .2f ? 1 : 0, 0); if (live) { lookAt = new(0, 10); if (jerk > .4f) whip = new(20, 30); } break; }
            case Scene.Dizzy: { float f = 1 - Smooth(2.6f, 3.5f, t); Head(9 * Sin(.9f) * f, 15 * Sin(.9f, .25f) * f); Body(0, 7 * Sin(.7f) * f, 0, 5 * Sin(.7f) * f); Face(.45f, 0, 0); if (live) { lookAt = new(20 * Sin(1.3f), 14 * Sin(1.3f, .25f)); if ((int)(t * 5) != (int)((t - dt) * 5) && f > .3f) { float a = t * 5; Emit(Sprite.Star, new(38 * MathF.Cos(a), -20 + 30 * MathF.Sin(a), 158 + 4 * MathF.Sin(a)), new(-60 * MathF.Sin(a), 0, 4), 15, .7f, new(1.7f, 1.3f, .4f), 0, 3); } } break; }

            case Scene.Type:
            {
                // plays along in the air, with nothing in the hands: one stroke for every key the person presses
                if (live)
                {
                    if (demo && t > .6f && t < len - 1.6f && rnd.NextDouble() < dt * (t < 3 ? 5 : 11)) { Tap(); typedAll++; } float quick = 1 - MathF.Exp(-dt * 42), slow = 1 - MathF.Exp(-dt * 16);
                    tapL *= MathF.Exp(-dt * 9.5f); tapR *= MathF.Exp(-dt * 9.5f); pressL += (tapL - pressL) * quick; pressR += (tapR - pressR) * quick; aimL += (reachL - aimL) * slow; aimR += (reachR - aimR) * slow; float before = enter; enter = Math.Max(0, enter - dt * 1.9f); if (before > .5f && enter <= .5f) { whip = new(R(-18, 18), 34); Velocity += new Vector2(0, 60) * k; Emit(Sprite.Star, new(34 * side, -44, 46), new(16 * side, 0, 26), 13, .6f, new(.4f, 1.3f, 1.8f)); }
                }
                float since = p.Time - lastKey, pace = demo ? (t < 3 ? 5 : 10) : Pace, u = 1 - enter, swing = enter > 0 ? Smooth(0, .36f, u) * (1 - Smooth(.42f, .5f, u)) : 0, slam = enter > 0 ? Smooth(.44f, .5f, u) * (1 - Smooth(.62f, 1, u)) : 0; bool fast = pace > 6.5f, wait = !demo && since > 1.1f || demo && t > len - 1.6f; float rest = live && wait ? 1 : 0; calm += (rest - calm) * (1 - MathF.Exp(-dt * 7));
                float hover = 5 * Sin(.9f), work = 1 - calm; // the arms hang loosely in front, the strokes go down from there
                if (live && glint > 0 && p.Time >= glintAt) { Emit(Sprite.Puff, Hand(glint == 2) + new Vector3(0, -3, -3), new(0, 0, -6), 9, .32f, new(.5f, 1.5f, 2)); glint = 0; } // a small light where the finger strikes the air
                p.Add("arm_R", 0, 0, 0, 0, -6 * w * work, (5 - 9 * pressR) * w * work); p.Add("arm_L", 0, 0, 0, 0, -6 * w * work, (5 - 9 * pressL) * w * work); Arm(true, 10 * work + 8 * calm, (98 + hover * .5f - 62 * pressR + 70 * swing - 48 * slam) * work + 20 * calm, (10 + 14 * aimR) * work); Arm(false, 10 * work + 8 * calm, (98 - hover * .5f - 62 * pressL) * work + 20 * calm, (10 + 14 * aimL) * work);
                float hit = Math.Max(pressL, pressR); Body((4 + (fast ? 3 : 0) - 9 * swing + 12 * slam) * work, (3 * (pressL - pressR) + 5 * swing) * work, 5 * (pressR - pressL) * work, 0, (-2.2f * hit - 4 * slam) * work); Head((1 + 4 * hit - 16 * swing + 12 * slam) * work - 5 * calm, (4 * (pressR - pressL) + (fast ? 3 * Sin(2.2f) : 0)) * work + 12 * calm, 36 * side * calm); quiet = true;
                if (live)
                {
                    if (!wait) lookAt = enter > 0 ? new(-8, -4) : (int)(t / 2.7f) % 3 == 2 ? new(4, -8) : new(9 * MathF.Sin(t * 2.6f), 13); // the eyes run along the line, then up to the "screen"
                    if (fast && rnd.NextDouble() < dt * 2.2) Emit(Sprite.Drop, new((rnd.Next(2) * 2 - 1) * R(44, 52), -20, R(120, 146)), new(R(-1, 1) * 26, 0, 34), R(9, 13), .8f, new(.5f, 1.2f, 1.7f), -110);
                    if (wait && step == 0 && t > 1.5f) { step = 1; if (typedAll > 40) { Hearts(2); Sparkles(new(0, -60, 70), 7, 70, new(1.7f, 1.15f, .35f)); } else Sign(Sprite.Dots, 28, new(.5f, 1.2f, 1.7f)); } if (!wait) step = 0;
                }
                Face(0, slam > .1f ? 0 : fast ? .9f : .3f, slam > .1f || wait && typedAll > 40 ? 1 : 0); break;
            }
        }
    }
}

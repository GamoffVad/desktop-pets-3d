using System.Numerics;
namespace Dvadtsatka;

internal enum NavScene { Hello, Dance, Beacon, Stars, Radar, Twirl, Moon, Fingers, Thumb, Reboot, Ball, Sneeze, Race, Gym, Photo, Music, Type, Course, Poked, Wake, Startle, Dizzy, Fell, Bumped, Cheer, Together, Hold, Point, Snowed, Throw }

/// <summary>Scenes of Navigator. A scene only writes wishes; skating, springs, breathing and blinking go on underneath.</summary>
internal sealed partial class NavBrain
{
    /// <summary>Name in the menu (empty: not in the menu), length in seconds, how often it comes by itself, how much noise it makes (0 quiet .. 1 wild).</summary>
    internal static readonly (NavScene Scene, string Name, float Length, float Weight, float Noise)[] Book =
    [
        (NavScene.Hello, "Привет", 3.4f, .6f, .4f), (NavScene.Dance, "Танец", 12.6f, 1.2f, .9f), (NavScene.Beacon, "Маяк", 7.4f, 1.3f, .4f), (NavScene.Stars, "Звёзды", 8, 1.2f, .1f), (NavScene.Radar, "Радар", 6.4f, 1.2f, .3f), (NavScene.Twirl, "Пируэт", 4.8f, 1, .9f),
        (NavScene.Moon, "Лунный шаг", 6.6f, 1, .7f), (NavScene.Fingers, "Пальчики", 6.4f, 1, .1f), (NavScene.Thumb, "Класс", 3.6f, .8f, .3f), (NavScene.Reboot, "Перезапуск", 7.2f, .8f, .4f), (NavScene.Ball, "Мячик", 9.4f, 1.3f, .8f), (NavScene.Sneeze, "Апчхи", 5, .8f, .3f),
        (NavScene.Race, "Гонка", 9, 1, 1), (NavScene.Gym, "Зарядка", 8.8f, 1, .8f), (NavScene.Photo, "Снимок", 6.4f, 1.1f, .3f), (NavScene.Music, "Музыка", 8.4f, 1.2f, .6f), (NavScene.Type, "Печать", 7, 0, 0),
        (NavScene.Course, "", 12, 0, 0), (NavScene.Poked, "", 2.8f, 0, 0), (NavScene.Wake, "", 2.6f, 0, 0), (NavScene.Startle, "", 2.1f, 0, 0), (NavScene.Dizzy, "", 4, 0, 0), (NavScene.Fell, "", 2.6f, 0, 0), (NavScene.Bumped, "", 2.4f, 0, 0), (NavScene.Cheer, "", 2.4f, 0, 0), (NavScene.Together, "", 1, 0, 0), (NavScene.Hold, "", 240, 0, 0), (NavScene.Point, "", 9, 0, 0), (NavScene.Snowed, "", 3, 0, 0), (NavScene.Throw, "", 2.3f, 0, 0),
    ];
    private static float LengthOf(NavScene s) => Book.First(x => x.Scene == s).Length;

    private NavScene? scene; private float at, was, nextScene = 5, goal, arrived; private bool demo; private int pokeKind, lastPoke = -1, pokeHand, flavour, way; private readonly Queue<NavScene> recent = new(); private Matrix4x4 ballTurn = Matrix4x4.Identity; private Vector3 ballWas;
    private readonly Queue<float> presses = new(); private float lastKey = -99, typedFor, nextTap, glanceAt; private int typedAll, taps; private readonly float[] press = new float[8];

    private void Begin(NavScene s)
    {
        if (Dragged || !standing && s is not (NavScene.Dizzy or NavScene.Fell)) return; scene = s; at = was = 0; arrived = -1; demo = false; fidget = null; shakeAt = -1; hopFor = nose = around = 0; walking = false; flavour = rnd.Next(100); glanceAt = 2; ballWas = default; Array.Clear(press);
        bool right = Right - Position.X > Position.X - Left; way = MathF.Abs((Right + Left) / 2 - Position.X) < 40 * Px ? rnd.Next(2) * 2 - 1 : right ? 1 : -1; goal = way > 0 ? Math.Min(Right, Position.X + R(420, 760) * Px) : Math.Max(Left, Position.X - R(420, 760) * Px);
        if (Book.First(x => x.Scene == s).Weight > 0) { recent.Enqueue(s); while (recent.Count > 8) recent.Dequeue(); }
    }
    private void EndScene() { serving = false; if (scene is not null && sayLeft > .3f) sayLeft = .3f; scene = null; nextScene = Mood switch { Mood.Happy => R(4, 10), Mood.Sleepy => R(22, 45), Mood.Calm => R(14, 28), _ => R(8, 18) }; }
    private void Choose(float dt)
    {
        if (scene is not null || Attend || walking || !standing || Dragged || petted || shakeAt >= 0 || hopFor > .7f || nose > .5f) return; if ((nextScene -= dt * (busy > 0 ? .55f : 1)) > 0) return;
        float Want((NavScene Scene, string Name, float Length, float Weight, float Noise) x) => recent.Contains(x.Scene) || x.Scene is NavScene.Race or NavScene.Moon && !Wander ? 0 : x.Weight * Mood switch { Mood.Happy => .2f + 1.6f * x.Noise, Mood.Sleepy => x.Noise > .55f ? 0 : 1.2f - x.Noise, Mood.Calm => 1.15f - .8f * x.Noise, _ => 1 };
        float all = Book.Sum(Want), r = R(0, all); foreach (var x in Book) if ((r -= Want(x)) < 0 && Want(x) > 0) { Begin(x.Scene); return; } nextScene = 6;
    }

    // ---- small words the scenes are written in
    private bool At(float t) => was < t && at >= t; private bool Each(float p, float from = 0, float to = 99) => at >= from && at < to && (int)((at - from) / p) != (int)(Math.Max(was - from, -.0001f) / p) | At(from);
    private float In(float a, float z, float soft = .3f) => Smooth(a, a + soft, at) * (1 - Smooth(z - soft, z, at));
    private Vector3 You => Follow && still < 25 ? cur : new(b.X * .5f, -330, 76); private static float G(int s) => s == 0 ? 1 : -1;
    /// <summary>A hand held up beside the head (1) or hanging in front (0), in the space of the body.</summary>
    internal static Vector3 Up(int s, float k = 1, float wide = 0) { var p = Vector3.Lerp(new(24, -15, 30), new(36, -9, 63), k); return new((p.X + wide) * G(s) - 1.7f, p.Y, p.Z); }
    /// <summary>A hand before the chest: x from the middle outwards, y forward, z up.</summary>
    private static Vector3 Fore(int s, float x, float y, float z) => new(G(s) * x - 1.7f, -y, z);
    private void Hands(float k, float wide = 0, float hard = 16) { for (int s = 0; s < 2; s++) { b.Hand[s] = Up(s, k, wide); b.HandHard[s] = hard; } b.Wrist[1] = new(0, 0, -70 * k); } // the palms look at the user
    private void Wave(int s, float speed = 11, float wide = 24) { b.Fist(s, 0); b.Wrist[s] = new(0, wide * MathF.Sin(at * speed), s == 1 ? -70 : 0); }
    /// <summary>A human motion inside of a scene: which one, from what second, how much of the body and of the legs, how fast. A motion that ends lets go by itself.</summary>
    private void Human(string clip, float from, float on = 1, float legs = 1, float rate = 1) => Human(clip, at - from, on, legs, rate, 0);
    private void Human(string clip, float t, float on, float legs, float rate, int _) { var c = b.M.Clips[clip]; t *= rate; if (t < 0 || !c.Loop && t > c.Length) return; b.Act = clip; b.ActTime = t; b.ActOn = on; b.ActLegs = legs; }
    private void Fists(float k) { b.Fist(0, k); b.Fist(1, k); }
    private void Joy() { b.Smile = 1; b.Lamp = 1.25f; } private static Vector3 Arc(Vector3 a, Vector3 z, float k, float high) => Vector3.Lerp(a, z, k) + new Vector3(0, 0, 4 * high * k * (1 - k));
    private void Laugh(float k = 1) { b.Smile = 1; b.Sink = .9f * k * MathF.Sin(time * 24); b.Turn("head", -5 * k, 4 * MathF.Sin(time * 8) * k); b.Lamp = 1.2f + .4f * MathF.Sin(time * 24); }

    private void RunScene(float dt)
    {
        if (scene is not { } s || Dragged) return; if (Attend && s != NavScene.Wake && !serving) { EndScene(); return; } /* he attends to the fan while he holds it */ if (s == NavScene.Together) { Together(dt); return; } was = at; at += dt; float len = LengthOf(s); if (s == NavScene.Type) { typedFor = Math.Max(typedFor, demo ? 0 : at + 2 - (time - lastKey)); len = typedFor + 1.6f; }
        if (s is NavScene.Course or NavScene.Race) len = arrived >= 0 ? arrived + 2.6f : 14; if (Lasts(s) is >= 0 and var until) len = until; if (at >= len) { EndScene(); if (s == NavScene.Type) typedAll = 0; return; }
        switch (s)
        {
            case NavScene.Hello: Hello(); break; case NavScene.Dance: Dance(); break; case NavScene.Beacon: Beacon(); break; case NavScene.Stars: Starry(); break; case NavScene.Radar: Radar(); break; case NavScene.Twirl: Twirl(); break; case NavScene.Moon: Moon(); break; case NavScene.Fingers: Fingers(); break;
            case NavScene.Thumb: Thumb(); break; case NavScene.Reboot: Reboot(); break; case NavScene.Ball: Ball(dt); break; case NavScene.Sneeze: Sneeze(); break; case NavScene.Race: Race(); break; case NavScene.Gym: Gym(); break; case NavScene.Photo: Photo(); break; case NavScene.Music: Music(); break; case NavScene.Type: Type(dt); break;
            case NavScene.Course: Course(); break; case NavScene.Poked: Poked(); break; case NavScene.Wake: Waking(); break; case NavScene.Startle: Startle(); break; case NavScene.Dizzy: Dizzy(); break; case NavScene.Fell: Fell(); break; case NavScene.Bumped: Bumped(); break; case NavScene.Cheer: Cheering(); break; case NavScene.Hold: Holding(); break; case NavScene.Point: Pointing(); break; case NavScene.Snowed: Snowed(); break; case NavScene.Throw: Throwing(); break;
        }
    }

    // ================================================================ the scenes
    private void Hello()
    {
        float k = In(.1f, 3.1f); int s = flavour < 50 ? 1 : 0; b.LookAt = You; Joy(); b.Roll = -G(s) * 5 * k; if (k > .05f) { b.Hand[s] = Up(s) + new Vector3(3 * MathF.Sin(at * 11), 0, 0); b.HandHard[s] = 20; Wave(s); }
        if (At(.1f)) Say(DateTime.Now.Hour is < 5 or > 21 ? "ДОБРОЙ НОЧИ" : "ПРИВЕТ!", 2.6f); if (At(.3f)) b.Hop(240); if (At(1.9f)) Hearts(3);
    }

    /// <summary>The dance that came with the model.</summary>
    private void Dance()
    {
        b.Play = "dance"; b.Fade = .5f; b.LookShare = -1; b.Rooted = true; float beat = at * 2 * MathF.PI * 1.875f; bool smile = (int)(at / 1.6f) % 3 != 1; b.Smile = smile ? 1 : 0; if (!smile) { b.Shape = Eyes.Music; b.Tint = NavBody.Ice; } b.Lamp = 1 + .7f * MathF.Pow(.5f + .5f * MathF.Sin(beat), 3); b.LampTint = ((int)(at * 1.875f) % 4) switch { 0 => NavBody.Amber, 1 => NavBody.Pink, 2 => NavBody.Ice, _ => NavBody.Mint };
        if (at is > 6.4f and < 9.6f) { b.Play = "groove"; b.Fade = .35f; b.Rate = .94f; b.LookShare = .4f; b.LookAt = You; } if (At(.1f)) Say("ТАНЦУЕМ!", 3); if (Each(.5f, .3f, 11.4f)) Notes(); if (at > 11.7f) { b.Play = "idle"; b.Shape = Eyes.Round; b.Tint = NavBody.Warm; b.LookShare = 1; b.LookAt = You; Hands(1); Fists(0); Joy(); } if (At(11.75f)) b.Hop(270); if (At(12)) Stars(b.TopNow, 8, 80, Gold);
    }

    /// <summary>A lighthouse: the room gets dark in his eyes, then two beams go round.</summary>
    private void Beacon()
    {
        float on = In(.9f, 6.5f, .35f), spin = at is > 1.1f and < 6.05f ? 1 : 0; b.LookShare = -1; if (at < .9f) { b.Light = 1 - .95f * Smooth(.1f, .5f, at); b.Sink = 1.6f; } else { b.Light = 1 + .6f * on; b.Sink = -1; } if (at > .8f && at < 6.6f) { b.Shape = Eyes.Lens; b.Aim = 1; } b.Rooted = true;
        if (spin > 0) { b.Spin = 74; for (int s = 0; s < 2; s++) b.Swing(s, 6); } else if (at >= 6.05f) { b.LookShare = 1; b.LookAt = You; } b.Lamp = .5f + 1.2f * on * MathF.Pow(.5f + .5f * MathF.Sin(at * 4.2f), 2); Shine(1.25f * on, 74, 22); if (At(.9f)) { Say("МАЯК 17", 5); b.Whip(0, 60); }
        if (at > 6.6f) { Joy(); b.Sink = 0; b.Hand[1] = Up(1); Wave(1, 12); }
    }

    /// <summary>A globe of stars grows over his hand.</summary>
    private void Starry()
    {
        int s = flavour < 50 ? 0 : 1; float g = G(s), k = Smooth(.5f, 1.6f, at) * (1 - Smooth(6.3f, 6.45f, at)), hold = In(.1f, 6.9f, .4f); var c = b.Common(new(g * 45 - 1.7f, -20, 82)) + new Vector3(0, 0, 1.6f * MathF.Sin(at * 1.7f)); if (hold > .05f) { b.Hand[s] = new(g * 32 - 1.7f, -14, 51); b.Fist(s, .28f); b.Wrist[s] = new(-20, 0, 0); }
        b.LookAt = at < 6.4f ? c with { Y = -40 } : You; b.LookShare = .9f; b.Big = 1 + .12f * k; b.Roll = -g * 3 * hold; if (at is > 2.6f and < 4.4f) { b.Shape = Eyes.Star; b.Tint = NavBody.Amber; } float built = Smooth(.7f, 2.1f, at) * (1 - Smooth(6.1f, 6.45f, at)); Flat_(Ray.Globe, c, 27 * (.72f + .28f * Smooth(.5f, 1.5f, at)), 1.05f * Smooth(.5f, .8f, at) * (1 - Smooth(6.35f, 6.5f, at)), built, NavBody.Ice); { var palm = b.HandNow[s] + new Vector3(0, -3, 5); var up = c - palm; Beam(palm, Vector3.Normalize(up), up.Length() * 1.15f, 22 * hold, .95f * hold * Smooth(.4f, .8f, at), NavBody.Ice, .10f, true); } /* the projector lies in his palm */ var to = c - b.LampNow; Beam(b.LampNow, Vector3.Normalize(to), to.Length(), 16 * k, .42f * k, NavBody.Ice, .06f); b.LampTint = NavBody.Ice; b.Lamp = 1 + .7f * k;
        if (at is > 3.2f and < 5.6f) { b.Hand[1 - s] = Fore(1 - s, 5, 29, 47 + 3 * MathF.Sin(at * 3)); b.Point(1 - s); } if (Each(.55f, 1.6f, 6)) { float a = R(0, 6.28f); Emit(Sprite.Star, c + new Vector3(MathF.Cos(a) * 21, -10, MathF.Sin(a) * 21), new(R(-5, 5), 0, R(3, 9)), R(6, 11), R(.9f, 1.5f), Sky, 0, R(-2, 2), a); }
        if (At(.4f)) Say("КАРТА ЗВЁЗД", 5.6f); if (At(6.3f)) { Stars(c, 12, 42, Sky); b.Bump(-1.4f); b.Whip(-g * 90); } if (at > 6.4f) Joy();
    }

    private void Radar()
    {
        float k = In(.3f, 4.4f, .4f); int s = cur.X > b.X ? 0 : 1; b.Sway = 20 * k * MathF.Sin(at * 26); if (at < 4.3f) { b.LookAt = new(210 * MathF.Sin(at * 1.75f), -140, 74 + 24 * MathF.Sin(at * 1.1f)); b.Shape = Eyes.Lens; b.Aim = .5f + .5f * MathF.Sin(at * 5); b.Tint = NavBody.Mint; b.LampTint = NavBody.Mint; b.Lamp = 1 + .8f * MathF.Pow(1 - at * .9f % 1, 2); b.Hand[1] = new(-31.7f, -8, 66); b.Fist(1, .1f); }
        rays.Add(new() { Kind = Ray.Radar, M = new(84, 0, 0, 0, 0, 0, 1, 0, 0, 84, 0, 0, b.X - 1.7f, b.Y, .3f, 1), Power = 1.15f * k, A = at * .9f % 1.6f, B = 1, Colour = NavBody.Mint }); if (At(.3f)) Say("ПОИСК...", 3.8f); if (Each(1.1f, .5f, 4.2f)) Emit(Sprite.Dots, b.TipNow + new Vector3(8, -30, 4), new(5, 0, 6), 18, .9f, NavBody.Mint);
        if (at >= 4.3f) { b.LookAt = You; if (at < 5) { b.Big = 1.25f; b.Sink = -1; } else Joy(); b.Reach(s, new Vector3(Math.Clamp(cur.X, b.X - 60, b.X + 60), -60, Math.Clamp(cur.Z, 30, 90)), 18); b.Point(s); } if (At(4.35f)) { Sign(Sprite.Bang, Gold, 34); b.Hop(210); Say("НАШЁЛ!", 2); }
    }

    private void Twirl()
    {
        float wind = In(0, .65f, .25f), fast = at is > .55f and < 3.05f ? 1 : 0; b.Rooted = true; b.LookAt = You; if (at < .55f) { b.Face = -way * 42; b.Sink = 3 * wind; b.Pitch = 5; Fists(.6f); } if (At(.3f)) Say("ПИРУЭТ", 3.2f);
        if (fast > 0) { float pull = In(1.3f, 2.8f, .4f); b.Spin = way * (560 + 520 * pull); b.Sink = -1.6f; b.LookShare = -1; for (int s = 0; s < 2; s++) if (pull > .4f) b.Hand[s] = Fore(s, 9, 20, 40); int up = way > 0 ? 0 : 1; b.Foot[up] = new(2, -3, 5); b.FootTilt[up] = new(22, 0, 0); b.Roll = way * 3; b.Shape = pull > .4f ? Eyes.Star : Eyes.Round; b.Lamp = 1.5f; if (Each(.16f, .7f, 2.6f)) Emit(Sprite.Star, new(b.X + R(-30, 30), -40, R(20, 100)), new(way * R(20, 45), 0, R(-4, 12)), R(6, 11), R(.4f, .8f), rnd.Next(2) == 0 ? Gold : Sky, 0, 3); if (Each(.4f, .6f, 2.8f)) Puffs(34, 2); }
        if (at >= 3.05f) { b.Face = 0; Hands(1); Fists(0); Joy(); float o = MathF.Exp(-(at - 3.05f) * 1.7f); b.Roll = 9 * o * MathF.Sin(at * 9); b.Foot[0] = new(5, 0, 0); b.Foot[1] = new(5, 0, 0); } if (At(3.2f)) { Stars(b.TopNow, 10, 90, Gold); b.Bump(-2); }
    }

    /// <summary>He rolls backwards while his feet pretend to walk forwards.</summary>
    private void Moon()
    {
        float go = In(.5f, 4.5f, .35f); b.Rooted = true; int hat = way > 0 ? 1 : 0; float side = way > 0 ? -1 : 1; b.Face = at < 4.5f ? side * 66 : 0; b.LookShare = .55f; b.LookAt = at < 4.5f ? new(b.X + side * 160, -190, 60) : You; glide = way * 40 * go;
        if (go > .02f) { float ph = at * 5.2f; for (int s = 0; s < 2; s++) { float p = MathF.Sin(ph + s * MathF.PI); b.Foot[s] = new Vector3(0, 6.5f * MathF.Cos(ph + s * MathF.PI), 0) * go; b.FootTilt[s] = new Vector3(26 * Math.Max(0, p), 0, 0) * go; } b.Pitch = 7 * go; b.Sink = (1.2f + .8f * MathF.Sin(ph * 2)) * go; b.Lid = .62f; b.Hand[hat] = new(G(hat) * 20 - 1.7f, -27, 60); b.Fist(hat, .5f); b.Grip[hat, 0] = .1f; b.Swing(1 - hat, 8, 22 * MathF.Sin(ph)); }
        if (At(.3f)) Say("ЛУННЫЙ ШАГ", 4); if (Each(.62f, .6f, 4.3f)) Notes(); if (at is > 4.5f and < 5.05f) { b.Face = null; b.Spin = way * 760; } if (at >= 5.05f) { b.Face = 0; b.Hand[hat] = Up(hat, 1.05f); b.Point(hat); b.Hand[1 - hat] = Fore(1 - hat, 19, 18, 33); b.Foot[1 - hat] = new(7, 0, 0); b.FootTilt[1 - hat] = new(20, 0, 0); b.Roll = -G(hat) * 7; b.Smile = 1; } if (At(5.15f)) { Stars(b.HandNow[hat], 8, 80, Gold); b.Bump(-1.5f); }
    }

    /// <summary>He finds out that he has fingers and counts them.</summary>
    private void Fingers()
    {
        int s = flavour < 50 ? 0 : 1; float k = In(.1f, 6.1f, .35f); if (k > .05f) { b.Hand[s] = Fore(s, 19, 27, 49); b.Wrist[s] = new(-18, 0, G(s) * 20); } b.LookAt = b.HandNow[s] + new Vector3(0, -12, 4); b.Turn("head", 4, G(s) * -7); b.Fist(s, 0);
        int n = Math.Clamp((int)((at - .9f) / .55f), -1, 3); if (at < 3.2f) for (int f = 0; f < 4; f++) b.Grip[s, f] = f <= n ? 1 : 0; else if (at < 4.6f) for (int f = 0; f < 4; f++) b.Grip[s, f] = .5f + .5f * MathF.Sin(at * 14 - f * 1.1f);
        if (at is > .9f and < 3.2f) { b.Hand[1 - s] = Fore(1 - s, 4, 30, 44 + 1.5f * MathF.Sin(at * 11)); b.Point(1 - s); } for (int i = 0; i < 4; i++) if (At(.9f + .55f * i)) { Say((i + 1).ToString(), .6f); Emit(i, b.TopNow + new Vector3((i - 1.5f) * 19, -30, 11 + 4 * (i % 3 == 0 ? 0 : 1)), new((i - 1.5f) * 3, 0, 5), 24, 3.9f - .55f * i, i == 3 ? Gold : White); }
        if (At(3.25f)) Say("4 ПАЛЬЦА!", 1.9f); if (at is > 3.2f and < 4.6f) b.Big = 1.2f; if (at > 4.6f) { b.LookAt = You; Joy(); b.Hand[s] = Up(s, .8f); Wave(s, 11, 16); } if (At(4.7f)) Stars(b.HandNow[s], 6, 60, Gold);
    }

    private void Thumb()
    {
        const int s = 0; float k = In(.1f, 3.2f, .3f); b.LookAt = You; if (k > .05f) { b.Hand[s] = Fore(s, 23, 24, 44 + 3 * Smooth(.45f, .6f, at)); b.HandHard[s] = 22; b.Thumb(s); b.Wrist[s] = new(0, 0, -14); } b.Roll = -G(s) * 6 * k; b.Pitch = 4 * k; b.Wink = In(.7f, 1.7f, .12f); b.Smile = at > 1.7f ? 1 : 0; b.Lamp = 1.4f; if (At(.5f)) { Stars(b.HandNow[s] + new Vector3(0, 0, 8), 7, 70, Gold); b.Bump(-1.5f); Say("КЛАСС!", 2.4f); }
    }

    /// <summary>Something goes wrong, the light goes out, he starts again.</summary>
    private void Reboot()
    {
        float bad = In(.2f, 1.6f, .15f), off = Smooth(1.6f, 1.95f, at) * (1 - Smooth(5, 5.2f, at)); b.LookShare = off > .5f ? -1 : .4f;
        if (bad > .05f) { float j = MathF.Sin(at * 47) * MathF.Sin(at * 19); b.Turn("head", 5 * j, 9 * j, 12 * MathF.Sin(at * 31) * bad); b.Shape = Eyes.Cross; b.Tint = NavBody.Red; b.LampTint = NavBody.Red; b.Light = .5f + .7f * MathF.Abs(MathF.Sin(at * 37)); b.Lamp = 1.3f * MathF.Abs(MathF.Sin(at * 23)); b.Sway = 22 * j; b.Swing(0, 14 * MathF.Abs(j)); b.Swing(1, 14 * MathF.Abs(MathF.Sin(at * 41))); if (Each(.2f, .3f, 1.5f)) Stars(b.TipNow, 3, 70, White); }
        if (At(.25f)) Say("ОШИБКА 17", 1.35f); if (off > .01f) { b.Sink = 4 * off; b.Turn("head", 17 * off, 5 * off); b.Pitch = 6 * off; b.Lamp = 1 - off; b.Turn("aerial", 0, 16 * off); Fists(.3f); } if (at is > 1.6f and < 2.6f) { b.Shape = Eyes.Round; b.Light = 1 - Smooth(1.6f, 1.9f, at); }
        if (At(1.7f)) Emit(Sprite.Puff, b.TopNow + new Vector3(-6, -20, 4), new(-5, 0, 13), 19, 1.3f, Dust); if (at is > 2.6f and < 5) { float load = Smooth(2.7f, 3.5f, at) * .43f + Smooth(3.9f, 4.7f, at) * .57f; b.Shape = Eyes.Bar; b.Aim = load; b.Tint = NavBody.Ice; b.Light = .9f; b.Lamp = .3f * load; b.LampTint = NavBody.Ice; if (Each(.12f, 2.65f, 4.95f)) Say($"ЗАГРУЗКА {(int)(load * 100)}%", .5f); }
        if (at >= 5) { b.LookShare = 1; b.LookAt = at < 5.9f ? new Vector3(MathF.Sin((at - 5) * 7) * 160, -160, 80) : You; b.Sink = -1.2f * In(5, 6.2f); b.Big = 1 + .2f * In(5, 5.8f, .2f); if (at > 6) Joy(); } if (At(5.05f)) { b.Hop(200); Say("ГОТОВ!", 1.8f); b.Whip(50); }
    }

    private const float BallR = 11; private void PutBall(Vector3 p, float dt, float size = 1)
    {
        var v = ballWas == default ? default : (p - ballWas) / Math.Max(dt, .001f); ballWas = p; if (v.Length() > 600) v = default; var axis = new Vector3(-.35f, v.X > 0 ? 1 : -1, .2f); ballTurn *= Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), Math.Min(MathF.Abs(v.X) + MathF.Abs(v.Z) * .3f, 260) / 26 * dt); Pose.Ball = Matrix4x4.CreateScale(BallR * size) * ballTurn * Matrix4x4.CreateTranslation(p);
    }
    /// <summary>Keeps a ball up with his helmet, catches it, throws it away.</summary>
    private void Ball(float dt)
    {
        const float first = 1.75f, lap = .86f; const int hits = 6; float last = first + lap * (hits - 1); Vector3 hold = b.Common(new(-1.7f, -32, 38)); float headZ = b.TopNow.Z + BallR * .8f; float size = Smooth(0, .3f, at) * (1 - Smooth(9, 9.3f, at)); b.Pace = 70; float Spot(int i) => i is 0 or hits ? 0 : 15 * MathF.Sin(i * 2.3f + flavour); if (At(.2f)) Say("МЯЧИК", 2);
        if (at < 1.05f) { b.LookAt = hold; for (int s = 0; s < 2; s++) { b.Reach(s, hold + new Vector3(G(s) * 11, 6, -4 - 6 * In(.6f, 1.05f, .2f)), 20); b.Fist(s, .3f); } b.Sink = 2.4f * In(.6f, 1.05f, .2f); PutBall(hold - new Vector3(0, 0, 6 * In(.6f, 1.05f, .2f)), dt, size); return; }
        if (at < first) { float q = (at - 1.05f) / (first - 1.05f); var p = Arc(hold, new(Spot(0), -8, headZ), q, 30); PutBall(p, dt); b.LookAt = p; Hands(.8f * (1 - q) + .2f); return; }
        if (at < last + lap)
        {
            int i = (int)((at - first) / lap); float q = (at - first) / lap - i, x0 = Spot(i), x1 = i == hits - 1 ? 0 : Spot(i + 1); bool end = i == hits - 1; var a = new Vector3(x0, -8, headZ); var z = end ? b.Common(new(-1.7f, -32, 42)) : new Vector3(x1, -8, headZ); var p = Arc(a, z, q, end ? 24 : 27); PutBall(p, dt); b.LookAt = p with { Y = -26 }; b.GoX = x1; for (int s = 0; s < 2; s++) b.Swing(s, 24 + 12 * MathF.Sin(at * 7 + s)); b.Sink = q > .72f ? 2.2f : -1; b.Big = 1.1f; b.Shape = Eyes.Round;
            for (int j = 0; j < hits; j++) if (At(first + j * lap)) { b.Bump(-1.9f); b.Whip(R(-80, 80), 60); Say((j + 1).ToString(), .8f); Emit(Sprite.Star, b.TopNow + new Vector3(R(-10, 10), -40, 4), new(R(-40, 40), 0, 20), 9, .5f, Gold, -60, 3); } if (end && q > .3f) for (int s = 0; s < 2; s++) b.Reach(s, z + new Vector3(G(s) * 11, 4, -3), 20); return;
        }
        { var p = hold + new Vector3(0, 0, 2 + (at < 8.6f ? 0 : 0)); float fly = Smooth(8.2f, 9.1f, at); if (at < 8.2f) { for (int s = 0; s < 2; s++) { b.Reach(s, p + new Vector3(G(s) * 11, 3, -3), 20); b.Fist(s, .3f); } b.LookAt = at < 7.4f ? p : You; b.Smile = 1; b.Roll = 5 * MathF.Sin(at * 5); } else { Hands(1); Fists(0); b.LookAt = p + new Vector3(0, 0, 60 * fly); Joy(); if (At(8.25f)) b.Hop(190); } PutBall(p + new Vector3(fly * way * 30, 0, 95 * fly * (2 - fly) * .75f), dt, size); if (At(9.05f)) Stars(p + new Vector3(way * 28, 0, 70), 9, 80, Gold); }
    }

    private void Sneeze()
    {
        float a = Smooth(.3f, 2, at) * (at < 2.1f ? 1 : 0), after = at > 2.1f ? MathF.Exp(-(at - 2.1f) * 2.4f) : 0; b.LookAt = at < 2.1f ? new(b.X + 20, -150, 90 + 70 * a) : at > 3.6f ? You : new Vector3(b.X, -200, 40); b.Turn("head", -13 * a + 22 * after, 6 * a); b.Pitch = -7 * a + 11 * after; b.Lid = 1 - .8f * a * (.7f + .3f * MathF.Sin(at * 13)); b.Sink = -1.5f * a + 3 * after; b.Big = 1 + .1f * a; if (a > .3f) { b.Hand[1] = Fore(1, 12, 31, 57); b.Fist(1, .3f); b.Sway = 10 * a * MathF.Sin(at * 40); }
        if (At(.4f)) Say("А... А...", 1.6f); if (At(2.1f)) { Say("АПЧХИ!", 1.4f); Velocity.X = way * 190 * Px; b.Hop(170, .01f); b.Bump(-3); b.Whip(170, -200); for (int i = 0; i < 12; i++) Emit(i % 3 == 0 ? Sprite.Drop : Sprite.Puff, b.EyeNow + new Vector3(R(-12, 12), -30, -8), new(R(-70, 70), 0, R(-30, 30)), i % 3 == 0 ? 8 : R(9, 17), R(.5f, 1), i % 3 == 0 ? Oil : White, -30); }
        if (at is > 2.1f and < 3) { b.Lid = 0; b.Rooted = true; b.Face = 0; } if (at is > 3 and < 4.2f) { b.Hand[0] = Fore(0, 8 + 9 * MathF.Sin(at * 9), 31, 60); b.Fist(0, .2f); b.Lid = .5f; } if (At(3.7f)) Say("ОЙ", 1); if (at > 4.1f) { b.Smile = 1; b.Turn("head", 0, 8); }
    }

    private void Race()
    {
        if (at < 1.9f)
        {
            float k = Smooth(0, .4f, at); b.Face = way * 64 * k; b.LookAt = new(b.X + way * 200, -110, 60); b.Pitch = 13 * k; b.Sink = 3 * k; b.Rooted = true; Fists(1); b.Foot[0] = new Vector3(0, 6, 0) * k; b.Foot[1] = new Vector3(0, -6, 0) * k; b.FootTilt[1] = new(16 * k, 0, 0); b.Swing(0, 8, -36 * k); b.Swing(1, 8, 36 * k); b.LidTilt = 16; b.GoX = -way * 3 * MathF.Abs(MathF.Sin(at * 9)) * k;
            for (int i = 0; i < 3; i++) if (At(.35f + i * .5f)) { Say((3 - i).ToString(), .5f); Emit(2 - i, b.TopNow + new Vector3(way * 6, -40, 10), new(0, 0, 9), 28, .5f, i == 2 ? Gold : White); b.Lamp = 1.8f; } if (Each(.18f, 1.2f, 1.9f)) Emit(Sprite.Puff, new(b.X - way * 18, -10, 5), new(-way * R(30, 60), 0, R(3, 12)), R(9, 15), .5f, Dust); return;
        }
        if (At(1.9f)) { Walk(goal, 250); Say("СТАРТ!", 1.4f); Stars(new(b.X - way * 20, 0, 8), 6, 80, Gold); }
        if (arrived < 0) { b.LidTilt = 14; b.Shape = Eyes.Arrow; b.Aim = way; b.Tint = NavBody.Amber; b.LookAt = new(b.X + way * 260, -90, 62); if (Each(.12f, 1.9f)) Emit(Sprite.Puff, new(b.X - way * 16, -10, 5), new(-way * R(20, 50), 0, R(3, 10)), R(8, 14), .45f, Dust); if (!walking) { arrived = at; Puffs(60, 6); Say("ФИНИШ!", 2.2f); } return; }
        float t = at - arrived; b.LookAt = You; Joy(); if (t < 1.6f) { Hands(1); Fists(1); if (Each(.45f, arrived + .1f, arrived + 1.4f)) b.Hop(200); } else { b.Hand[1] = Fore(1, 6 + 10 * MathF.Sin(t * 7), 31, 71); b.Fist(1, .4f); } if (At(arrived + .3f)) Stars(b.TopNow, 10, 90, Gold);
    }

    private void Gym()
    {
        b.LookAt = You; string[] n = ["РАЗ", "ДВА", "ТРИ", "ЧЕТЫРЕ"];
        if (at < 3.2f) { float p = (at - .2f) / 1, q = MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(p, 0, 3)), 2); b.Sink = 5 * q - .8f; b.Pitch = 8 * q; for (int s = 0; s < 2; s++) { b.Hand[s] = Vector3.Lerp(Fore(s, 27, 4, 24), Fore(s, 17, 29, 42), q); b.Fist(s, 1); b.Foot[s] = new(3, 0, 0); } b.Lid = 1 - .4f * q; for (int i = 0; i < 3; i++) if (At(.5f + i)) Say(n[i], .8f); }
        else if (at < 5.6f) { float p = MathF.Sin((at - 3.2f) / 2.4f * 2 * MathF.PI); int up = p > 0 ? 1 : 0; b.Roll = 16 * p; b.Hand[up] = Up(up, 1.05f, -4); b.Hand[1 - up] = Fore(1 - up, 24, 8, 29); Fists(.4f); for (int s = 0; s < 2; s++) b.Foot[s] = new(5, 0, 0); if (At(3.5f)) Say("ВЛЕВО", 1); if (At(4.7f)) Say("ВПРАВО", 1); }
        else if (at < 7.7f) { float p = (at - 5.6f) / .52f; bool open = (int)p % 2 == 0; Hands(open ? 1 : .05f, 0, 22); for (int s = 0; s < 2; s++) b.Foot[s] = new(open ? 7 : 0, 0, 0); for (int i = 0; i < 4; i++) if (At(5.62f + i * .52f)) { b.Hop(155, .05f); Say(n[i], .5f); } b.Big = 1.08f; Fists(0); }
        else { Joy(); b.Hand[0] = Up(0, .8f); b.Thumb(0); b.Hand[1] = Fore(1, 25, 8, 30); b.Fist(1, 1); if (At(7.8f)) { Say("ЗАРЯЖЕН!", 1.4f); Stars(b.TopNow, 8, 80, Gold); } b.LampTint = NavBody.Mint; b.Lamp = 1.9f; }
    }

    /// <summary>He takes a picture of the mouse pointer and shows it.</summary>
    private void Photo()
    {
        float aim = In(.2f, 2.35f, .3f), flash = at > 2.2f ? MathF.Exp(-(at - 2.2f) * 7) : 0; int s = flavour < 50 ? 0 : 1; float g = G(s); b.LookAt = You; if (at < 2.4f) { b.Shape = Eyes.Lens; b.Aim = at < 1.6f ? .5f + .5f * MathF.Sin(at * 9) : 0; b.Turn("head", 0, g * 6); b.Pitch = 5 * aim; for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 22, 24, 62); b.Fist(i, 1); b.Grip[i, 0] = .1f; b.Grip[i, 3] = 0; b.Wrist[i] = new(0, G(i) * -24, 0); } }
        if (At(.3f)) Say("УЛЫБОЧКУ!", 1.8f); if (At(2.2f)) { Say("ЩЁЛК!", 1); b.Bump(-1.5f); } if (flash > .02f) { b.Light = 1 + 3 * flash; for (int i = 0; i < 2; i++) Flat_(Ray.Glare, b.EyeOut[i] with { Y = -40 }, 34, 2.6f * flash, 0, new(1.3f, 1.3f, 1.4f)); }
        float show = Smooth(2.9f, 3.9f, at), hold = In(2.7f, 6.1f, .3f), gone = 1 - Smooth(5.9f, 6.15f, at); if (hold > .05f) { b.Hand[s] = Fore(s, 33, 20, 46); b.Fist(s, .6f); b.LookAt = at < 4.6f ? b.HandNow[s] + new Vector3(g * 6, 0, 24) : You; if (at > 4.6f) { b.Hand[1 - s] = Fore(1 - s, 4, 30, 49); b.Point(1 - s); } var c = b.HandNow[s] + new Vector3(g * 5, -8, 21); Flat_(Ray.Photo, c, 17, gone * hold * 1.05f, show, NavBody.Ice, 0, 0); if (at > 3.9f) b.Smile = 1; if (At(3)) Say("ФОТО 17", 2.6f); if (At(4.1f)) Stars(c, 6, 55, Gold); }
    }

    private void Music()
    {
        float k = In(.2f, 7.9f, .4f), beat = at * 2 * MathF.PI * 1.6f, slow = MathF.Sin(beat / 2); int s = slow > 0 ? 0 : 1; b.LookShare = .5f; b.LookAt = You; b.Shape = at is > .4f and < 7.6f ? Eyes.Music : Eyes.Round; b.Tint = Vector3.Lerp(NavBody.Ice, NavBody.Pink, .5f + .5f * MathF.Sin(at * 1.3f)); b.LampTint = b.Tint; b.Lamp = 1 + .9f * MathF.Pow(.5f + .5f * MathF.Cos(beat), 4); b.Roll = 7 * slow * k; b.GoX = 7 * slow * k; b.Rooted = true; b.Sink = (.8f + 1.1f * MathF.Cos(beat)) * k; b.Turn("head", 5 * MathF.Cos(beat) * k, 6 * slow * k); b.FootTilt[s] = new(-13 * Math.Max(0, MathF.Sin(beat)) * k, 0, 0);
        bool ear = at % 5.2f < 2.6f; b.Hand[1] = ear ? new(-35, -4, 69) : Fore(1, 22, 22, 44 + 8 * MathF.Cos(beat)); b.Hand[0] = ear ? Fore(0, 23, 22, 44 + 8 * MathF.Cos(beat)) : new(31.5f, -4, 69); b.Fist(ear ? 0 : 1, .5f); b.Grip[ear ? 0 : 1, 0] = .05f; b.Fist(ear ? 1 : 0, .15f); if (at > 7.6f) Joy(); if (At(.2f)) Say("♪ ♫ ♪", 7.4f); if (Each(.42f, .4f, 7.6f)) Notes();
    }

    // ---------------------------------------------------------------- typing along: no keyboard, only the motion
    public override void Typed(int strokes)
    {
        if (strokes <= 0) return; if (Asleep || Attend || Dragged || !standing || petted) return; idleFor = 0; for (int i = 0; i < Math.Min(strokes, 3); i++) presses.Enqueue(time); lastKey = time; typedAll += strokes; if (scene is null or NavScene.Type) { if (scene is null) { if (walking) walking = false; Begin(NavScene.Type); typedFor = 0; } }
    }
    private void Type(float dt)
    {
        bool done = at > typedFor; if (demo && !done && (nextTap -= dt) < 0) { nextTap = R(.07f, .2f); presses.Enqueue(time); typedAll++; } while (presses.Count > 8) presses.Dequeue(); if (presses.Count > 0) { presses.Dequeue(); int f = (taps++ % 2) * 4 + rnd.Next(3) + (rnd.Next(7) == 0 ? 1 : 0); press[Math.Min(f, 7)] = 1; F.Key(typedAll % 24 == 23); b.Bump(-.13f); if (taps % 6 == 0) Emit(Sprite.Star, b.HandNow[taps / 6 % 2] + new Vector3(0, -30, 6), new(R(-14, 14), 0, R(16, 26)), 6, .6f, Sky, 0, 2); }
        for (int i = 0; i < 8; i++) press[i] *= MathF.Exp(-dt * 13); float k = Smooth(0, .3f, at);
        if (!done)
        {
            float rush = Math.Clamp(typedAll / 60f, 0, 1); for (int s = 0; s < 2; s++) { float p = 0, d = 0; for (int f = 0; f < 4; f++) { float q = press[s * 4 + f]; p += q; d += q * (f - 1.2f); b.Grip[s, f] = .30f + .42f * q; } b.Hand[s] = Fore(s, 13.5f + 2.2f * MathF.Sin(time * 1.9f + s * 2) - d * 1.6f * 1, 27, 39.5f - 5.5f * Math.Min(p, 1.1f)); b.HandHard[s] = 27; b.Wrist[s] = new(26, 0, 0); }
            b.Pitch = 5 + 2 * rush; b.Sink = .8f; b.LookAt = new(5 * MathF.Sin(time * 2.3f), -62, 22); if ((glanceAt -= dt) < 0) { b.LookAt = You; if (glanceAt < -.9f) glanceAt = R(2.4f, 4.5f); } b.Turn("head", 0, 2.5f * MathF.Sin(time * 3.1f)); b.LidTilt = 9 * rush; b.Lid = .9f; b.Lamp = 1 + .5f * press.Max(); if (Each(.12f)) Say(new string('•', 1 + typedAll % 9).PadRight(9, ' '), .5f); return;
        }
        float t = at - typedFor; b.LookAt = You; Joy(); if (At(typedFor + .05f)) { Say("ОТПРАВЛЕНО", 1.5f); b.Bump(-1.5f); Stars(b.EyeNow - new Vector3(0, 0, 30), 5, 60, Gold); } b.Hand[0] = Fore(0, 23, 24, 46); b.Thumb(0); b.Wrist[0] = new(0, 0, -14); b.Wink = In(typedFor + .3f, typedFor + 1.1f, .12f);
    }

    // ---------------------------------------------------------------- the main button: lay a course
    /// <summary>A compass of light over the hand finds a direction, he points there, goes there and marks the place.</summary>
    private void Course()
    {
        int s = way > 0 ? 1 : 0; float g = G(s); if (at < 2.5f)
        {
            float k = Smooth(.25f, .7f, at) * (1 - Smooth(2.25f, 2.45f, at)), hold = In(.05f, 2.5f, .25f), t = Math.Max(0, at - .4f), want = way * MathF.PI / 2, needle = want + MathF.Exp(-t * 2.3f) * 9 * MathF.Cos(t * 7); var c = b.HandNow[s] + new Vector3(g * 14, -20, 26); if (hold > .05f) { b.Hand[s] = new(g * 31 - 1.7f, -16, 50); b.Fist(s, .25f); b.Wrist[s] = new(-18, 0, 0); } b.LookAt = at < 1.75f ? c : new Vector3(b.X + way * 200, -110, 76); b.Roll = -g * 3 * hold;
            Flat_(Ray.Compass, c, 21 * (.3f + .7f * k), 1.15f * k, needle, NavBody.Ice, .5f); var to = c - b.LampNow; Beam(b.LampNow, Vector3.Normalize(to), to.Length(), 17 * k, .45f * k, NavBody.Ice, .06f); b.LampTint = NavBody.Ice; b.Lamp = 1 + .7f * k; if (At(.15f)) Say("ИЩУ КУРС", 1.5f); if (At(1.75f)) { Sign(Sprite.Bang, Gold, 32); Say(way > 0 ? "КУРС 090°" : "КУРС 270°", 2.4f); b.Bump(1.6f); } if (at > 1.8f) { b.Hand[1 - s] = new(way * 36 - 1.7f, -10, 46); b.Point(1 - s); b.Big = 1.12f; } return;
        }
        if (At(2.5f)) { Walk(goal, 185); Puffs(50, 4); }
        if (arrived < 0) { b.Shape = Eyes.Arrow; b.Aim = way; b.Tint = NavBody.Ice; b.LookAt = new(b.X + way * 240, -100, 70); if (Each(.2f, 2.5f)) Emit(Sprite.Puff, new(b.X - way * 16, -10, 5), new(-way * R(15, 40), 0, R(3, 9)), R(7, 13), .45f, Dust); float px = (goal - Position.X) / Px + way * 44, near = 1 - Smooth(48, 66, MathF.Abs(px)); if (near > .02f) Flat_(Ray.Pin, new(px, -10, 34 + 2 * MathF.Sin(time * 5)), 15, 1.1f * near, 0, NavBody.Amber); if (!walking && at > 2.8f) { arrived = at; Say("НА МЕСТЕ", 2.4f); Puffs(54, 5); } return; }
        float u = at - arrived; float pin = 1 - Smooth(2, 2.4f, u); Flat_(Ray.Pin, new(b.X + way * 44, -10, 34 + 4 * MathF.Abs(MathF.Sin(u * 5)) * MathF.Exp(-u)), 15, 1.1f * pin, 0, NavBody.Amber); b.LookAt = u < .9f ? new Vector3(b.X + way * 44, -60, 34) : You; int near_ = way > 0 ? 0 : 1; Joy(); if (u < 1.2f) { b.Hand[near_] = new(way * 35 - 1.7f, -14, 34); b.Point(near_); } else { b.Hand[1 - near_] = new(G(1 - near_) * 31 - 1.7f, -18, 71); b.Fist(1 - near_, 0); b.Roll = -G(1 - near_) * 3; } if (At(arrived + .25f)) Stars(new(b.X + way * 44, 0, 40), 8, 70, Gold); if (At(arrived + 1.2f)) b.Bump(-1);
    }

    // ---------------------------------------------------------------- answers
    private void Poked()
    {
        int s = pokeHand; float g = G(s); b.LookAt = cur; b.Rooted = true; switch (pokeKind)
        {
            case Antenna: if (At(.02f)) { b.Whip(300, 180); Stars(b.TipNow, 6, 80, White); Say("ДЗЫНЬ!", 1.6f); b.Hop(130, .02f); } if (at < 1.1f) { b.Big = 1.22f; b.Turn("head", 0, 9 * MathF.Exp(-at * 3) * MathF.Sin(at * 24)); } else { b.LookAt = b.TipNow; b.Hand[1] = new(-34, 2, 72); b.Lid = .6f; } if (at > 2) { b.LookAt = cur; b.Smile = 1; } break;
            case Lamp: Laugh(In(.05f, 2.5f)); b.Pitch = 9 * In(.05f, 2.4f); b.LampTint = ((int)(at * 5) % 3) switch { 0 => NavBody.Pink, 1 => NavBody.Mint, _ => NavBody.Ice }; b.Lamp = 1.8f; for (int i = 0; i < 2; i++) { b.Hand[i] = Fore(i, 9, 25, 32 + 1.5f * MathF.Sin(at * 22 + i * 3)); b.Fist(i, .3f); } if (At(.1f)) Say("ЩЕКОТНО!", 2); if (Each(.5f, .2f, 2.2f)) b.Hop(R(90, 150), .03f); break;
            case Helmet: if (At(.02f)) { b.Bump(-2.4f); b.Whip(70, 120); Say("ТУК-ТУК?", 1.2f); Stars(b.TopNow, 5, 60, Gold); } b.Turn("head", 13 * MathF.Exp(-at * 5)); if (at < .4f) b.Lid = 0; else if (at < 1.2f) { b.LookAt = new(b.X + g * 14, -60, 150); b.Hand[s] = new(g * 32, -4, 74); b.Lid = .7f; } else { b.Hand[s] = Up(s, .85f); b.Point(s); b.Wrist[s] = new(0, 22 * MathF.Sin(at * 15), 0); b.LidTilt = 9; b.Turn("head", 0, 0, 9 * MathF.Sin(at * 9)); } if (At(1.25f)) Say("НИКОГО НЕТ", 1.4f); break;
            case Five: { float hit = Smooth(.55f, .7f, at) * (1 - Smooth(.85f, 1.1f, at)); Joy(); if (at < 1.5f) { b.Reach(s, Vector3.Lerp(b.Common(Up(s, .9f, -4)), new(Math.Clamp(cur.X, b.X - 50, b.X + 50), -46, Math.Clamp(cur.Z, 30, 84)), hit), 24); b.Fist(s, 0); } if (At(.68f)) { F.Do("clap", .6f); Stars(b.HandNow[s], 10, 95, Gold); b.Bump(-1.5f); Say("ДАЙ ПЯТЬ!", 1.6f); } if (at > 1.5f) { b.Hand[0] = Fore(0, 23, 24, 46); b.Thumb(0); b.Wrist[0] = new(0, 0, -14); b.Wink = In(1.6f, 2.3f, .12f); } break; }
            case Boots: b.Big = at < 1.5f ? 1.2f : 1; b.LookAt = at < 1.6f ? new Vector3(b.X, -70, 0) : cur; if (at < 1.6f) { for (int i = 0; i < 2; i++) { float p = Math.Max(0, MathF.Sin(at * 15 + i * MathF.PI)); b.Foot[i] = new(1, 2 * p, 6 * p); b.FootTilt[i] = new(-10 * p, 0, 0); b.Swing(i, 30 + 14 * MathF.Sin(at * 15 + i * 3)); } if (Each(.42f, .05f, 1.5f)) Puffs(30, 2); } else b.Smile = 1; if (At(.05f)) { b.Hop(210, .02f); Say("ОЙ-ОЙ!", 1.4f); } break;
            case Spin: if (at < .8f) { b.Spin = g * 820; b.LookShare = -1; b.Sink = -1; } else { b.Face = 0; b.Smile = 1; Hands(In(.8f, 2.4f, .25f)); Fists(0); b.Roll = 7 * MathF.Exp(-(at - .8f) * 2) * MathF.Sin(at * 10); } if (At(.02f)) { Say("УИ-И-И!", 1.4f); Puffs(50, 4); } if (At(.95f)) Stars(b.TopNow, 7, 75, Gold); break;
            default: b.Hand[1] = new(-31, -18, 73); b.Fist(1, 0); b.HandHard[1] = 22; b.Sink = -1.4f; b.Turn("head", -3); b.Lid = 1; if (At(.1f)) Say("ТАК ТОЧНО!", 1.8f); if (At(.35f)) { b.Bump(-1.4f); b.Whip(30); } if (at > 1.7f) { b.Hand[1] = null; b.Smile = 1; } break;
        }
    }

    private void Waking()
    {
        float up = In(.5f, 1.8f, .35f); b.LookAt = at < 1.4f ? new(b.X, -200, 120) : You; b.Light = at < .5f ? .3f + .7f * MathF.Abs(MathF.Sin(at * 26)) : 1; b.Lid = at < .5f ? .3f : 1 - .75f * up; b.Sink = at < .5f ? 2.5f : -1.8f * up; Hands(Math.Max(.1f, up), 2 * up, 12); Fists(1 - up); b.Turn("head", -9 * up, 7 * up); b.Pitch = -5 * up; int h = DateTime.Now.Hour; if (At(.4f)) Say(h is >= 5 and < 12 ? "ДОБРОЕ УТРО" : h is >= 12 and < 18 ? "ДОБРЫЙ ДЕНЬ" : h is >= 18 and < 23 ? "ДОБРЫЙ ВЕЧЕР" : "НЕ СПИТСЯ?", 2.2f); if (At(1.7f)) Hearts(1); if (at > 1.8f) b.Smile = 1;
    }
    private void Startle()
    {
        float k = In(0, 1.4f, .15f); int side = cur.X > b.X ? -1 : 1; b.LookAt = cur; b.Big = 1 + .3f * k; b.Pitch = -9 * k; b.Roll = side * 6 * k; b.Tint = NavBody.Ice; for (int s = 0; s < 2; s++) { b.Hand[s] = Up(s, .9f * k); b.HandHard[s] = 24; } Fists(0); if (At(.01f)) { b.Hop(280, .01f); Sign(Sprite.Bang, Gold, 34); Say("!!!", 1); Velocity.X += side * 90 * Px; b.Whip(side * 160); } if (at > 1.4f) { b.Lid = .7f; b.LidTilt = 7; Human("talk", 1.4f, .7f); }
    }
    private void Dizzy()
    {
        float k = 1 - Smooth(2.8f, 3.8f, at); b.LookShare = -1; b.Shape = at < 3.1f ? Eyes.Spiral : Eyes.Round; b.Tint = NavBody.Mint; b.Roll = 10 * k * MathF.Sin(at * 3.4f); b.Pitch = 6 * k * MathF.Cos(at * 3.4f); b.Turn("head", 8 * k * MathF.Cos(at * 4.1f), 9 * k * MathF.Sin(at * 4.1f)); b.GoX = 8 * k * MathF.Sin(at * 2.6f); b.Rooted = true; for (int s = 0; s < 2; s++) { b.Swing(s, 34 * k + 12 * MathF.Sin(at * 5 + s * 2)); b.Foot[s] = new(4 * k, 0, 1.6f * k * Math.Max(0, MathF.Sin(at * 5 + s * MathF.PI))); }
        if (At(.05f)) Say("ГДЕ СЕВЕР?", 2.6f); if (Each(.3f, 0, 2.7f)) { float a = at * 5; Emit(Sprite.Star, b.TopNow + new Vector3(30 * MathF.Cos(a), -40 * MathF.Sin(a) - 10, 9), new(26 * -MathF.Sin(a), 0, 3), 11, .8f, Gold, 0, 3); } if (at > 3.3f) { b.LookShare = 1; b.LookAt = You; b.Turn("head", 0, 0, 14 * MathF.Sin(at * 20) * In(3.3f, 3.8f, .1f)); }
    }
    private void Fell()
    {
        float d = 1 - Smooth(.9f, 1.3f, at); b.Sink = 5 * d; b.LookShare = at < 1.3f ? -1 : 1; b.LookAt = You; b.Turn("head", 9 * d); Human("land", .55f, 1, .8f, .85f); if (at < 1) { b.Shape = Eyes.Cross; b.Tint = NavBody.Amber; } for (int s = 0; s < 2; s++) { b.Foot[s] = new(7 * d, 0, 0); b.Swing(s, 40 * d); } if (At(.05f)) { Stars(b.TopNow, 7, 60, Gold); Say("БУМ!", 1.2f); } if (at > 1.2f) { b.Turn("head", 0, 0, 16 * MathF.Sin(at * 26) * In(1.2f, 1.9f, .15f)); if (At(1.25f)) { Puffs(26, 4); b.Hop(120); } } if (at > 1.9f) { b.Smile = 1; } if (At(1.9f)) Say("ЦЕЛ!", .7f);
    }
}

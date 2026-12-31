using System.Numerics;
namespace Dvadtsatka;

internal enum RoverScene { Hello, Scan, Parking, Cone, Hump, Dance, Wash, Flower, Charge, Sneeze, Sky, Drift, Lights, Ball, Stretch, Music, Type, Delivery, Poked, Wake, Startle, Dizzy, Fell, Bumped, Cheer, Together, Take, Bring, Soon, Found, Chest, Offer, Snowed, Throw }

/// <summary>Scenes of the rover. It does everything with the same calm face: a scene only writes wishes; wheels, suspension, blinking and the whip of the mast go on underneath.</summary>
internal sealed partial class RoverBrain
{
    /// <summary>Name in the menu (empty: not in the menu), length in seconds, how often it comes by itself, how much noise it makes (0 quiet .. 1 wild).</summary>
    internal static readonly (RoverScene Scene, string Name, float Length, float Weight, float Noise)[] Book =
    [
        (RoverScene.Hello, "Привет", 4.4f, .6f, .2f), (RoverScene.Scan, "Лидар", 7, 1.2f, .3f), (RoverScene.Parking, "Парковка", 12.4f, 1.2f, .4f), (RoverScene.Cone, "Конус", 10.4f, 1.2f, .3f), (RoverScene.Hump, "Кочка", 7.4f, 1.1f, .5f), (RoverScene.Dance, "Танец", 11, 1, .8f),
        (RoverScene.Wash, "Дождик", 10.4f, 1.1f, .4f), (RoverScene.Flower, "Цветок", 9, 1.1f, .1f), (RoverScene.Charge, "Зарядка", 9.6f, 1, .2f), (RoverScene.Sneeze, "Апчхи", 6, .8f, .4f), (RoverScene.Sky, "Планетарий", 9.4f, 1.1f, .1f), (RoverScene.Drift, "Дрифт", 8.4f, .7f, 1),
        (RoverScene.Lights, "Светофор", 9.6f, 1.1f, .3f), (RoverScene.Ball, "Мячик", 9.6f, 1.1f, .7f), (RoverScene.Stretch, "Разминка", 9, 1, .5f), (RoverScene.Music, "Гудок", 8.4f, 1, .7f), (RoverScene.Type, "Печать", 7, 0, 0),
        (RoverScene.Delivery, "", 24, 0, 0), (RoverScene.Poked, "", 3, 0, 0), (RoverScene.Wake, "", 3.2f, 0, 0), (RoverScene.Startle, "", 2.6f, 0, 0), (RoverScene.Dizzy, "", 4.4f, 0, 0), (RoverScene.Fell, "", 3.4f, 0, 0), (RoverScene.Bumped, "", 2.6f, 0, 0), (RoverScene.Cheer, "", 2.6f, 0, 0), (RoverScene.Together, "", 1, 0, 0),
        (RoverScene.Take, "", 3.4f, 0, 0), (RoverScene.Bring, "", 18, 0, 0), (RoverScene.Soon, "", 4, 0, 0), (RoverScene.Found, "", 5.4f, 0, 0), (RoverScene.Chest, "", 60, 0, 0), (RoverScene.Offer, "", 40, 0, 0), (RoverScene.Snowed, "", 3, 0, 0), (RoverScene.Throw, "", 2.7f, 0, 0),
    ];
    private static float LengthOf(RoverScene s) => Book.First(x => x.Scene == s).Length;

    private RoverScene? scene; private float at, was, nextScene = 7, goal, arrived; private bool demo; private int pokeKind, lastPoke = -1, flavour, way = -1; private readonly Queue<RoverScene> recent = new(); private Vector3 held; private float turnWas;
    private readonly Queue<float> presses = new(); private float lastKey = -99, typedFor, nextTap, carriage; private int typedAll, taps, line; private readonly float[] press = new float[6];

    private void Begin(RoverScene s)
    {
        if (Dragged || !standing && s is not (RoverScene.Dizzy or RoverScene.Fell)) return; scene = s; at = was = 0; arrived = -1; demo = false; fidget = null; lidFor = noseFor = aboveFor = around = carriage = 0; walking = false; flavour = rnd.Next(100); Array.Clear(press); b.Unwind(0); turnWas = b.Yaw;
        bool right = Right - Position.X > Position.X - Left; way = MathF.Abs((Right + Left) / 2 - Position.X) < 60 * Px ? rnd.Next(2) * 2 - 1 : right ? 1 : -1; bool chosen = Book.First(x => x.Scene == s).Weight > 0;
        if (s is not (RoverScene.Parking or RoverScene.Cone or RoverScene.Hump or RoverScene.Lights or RoverScene.Delivery) && MathF.Abs(MathF.Sin(b.Yaw * .01745f)) > .1f) way = MathF.Sign(MathF.Sin(b.Yaw * .01745f)) * (chosen && rnd.Next(3) == 0 ? -1 : 1); // what needs no road begins on the side it looks to anyway
        if (chosen) { recent.Enqueue(s); while (recent.Count > 8) recent.Dequeue(); }
    }
    private void EndScene() { if (scene is null) return; if (moment is not null) Tell_(); serving = false; if (sayLeft > .3f) sayLeft = .3f; scene = null; walking = false; b.Unwind(0); idleYaw = MathF.Abs(b.Yaw) < 8 ? way * R(36, 76) : MathF.Sign(b.Yaw) * Math.Clamp(MathF.Abs(b.Yaw), 18, 84); yawIn = R(1.2f, 4.5f); nextScene = Mood switch { Mood.Happy => R(6, 14), Mood.Sleepy => R(26, 50), Mood.Bored => R(10, 22), _ => R(13, 28) }; }
    private void Choose(float dt)
    {
        if (scene is not null || Attend || walking || !standing || Dragged || petted || lidFor > .7f || noseFor > .5f || aboveFor > .6f) return; if (watchFor > 0) { nextScene = Math.Max(nextScene, 1.5f); return; } /* it looks on politely */ if ((nextScene -= dt * (busy > 0 ? .55f : 1)) > 0) return;
        float Want((RoverScene Scene, string Name, float Length, float Weight, float Noise) x) => recent.Contains(x.Scene) || x.Scene is RoverScene.Hump or RoverScene.Parking or RoverScene.Lights && (!Wander || Right - Left < 320 * Px) || x.Scene == RoverScene.Drift && Mate is not null && rnd.Next(3) > 0 ? 0 : x.Weight * Mood switch { Mood.Happy => .3f + 1.4f * x.Noise, Mood.Sleepy => x.Noise > .45f ? 0 : 1.2f - x.Noise, Mood.Calm => 1.2f - .6f * x.Noise, _ => 1 };
        float all = Book.Sum(Want), r = R(0, all); foreach (var x in Book) if ((r -= Want(x)) < 0 && Want(x) > 0) { Begin(x.Scene); return; } nextScene = 6;
    }

    // ---- small words the scenes are written in
    private bool At(float t) => was < t && at >= t; private bool Each(float p, float from = 0, float to = 99) => at >= from && at < to && (int)((at - from) / p) != (int)(Math.Max(was - from, -.0001f) / p) | At(from);
    private float In(float a, float z, float soft = .3f) => Smooth(a, a + soft, at) * (1 - Smooth(z - soft, z, at)); private float Hit(float a, float fade = 6) => at < a ? 0 : MathF.Exp(-(at - a) * fade);
    private Vector3 You => Follow && still < 25 ? cur : new(b.X * .5f, -330, 70);
    /// <summary>The signature of this pet: it looks at you and closes its lights slowly, once.</summary>
    private void Slow(float t) { if (at > t - .1f && at < t + 1.35f) { b.Blinks = false; b.Open = Math.Min(b.Open, 1 - .97f * Smooth(t, t + .4f, at) * (1 - Smooth(t + .75f, t + 1.25f, at))); } }
    private void Front(float yaw = 18, float pace = 120) { b.Face = way * yaw; b.TurnPace = pace; } /// <summary>Side view: the box with the lid is open to the viewer.</summary>
    private void Profile(float yaw = 74, float pace = 120) { b.Face = way * yaw; b.TurnPace = pace; }
    /// <summary>A whole turn on the spot between two moments, from one yaw back to the same.</summary>
    private void Circle(float yaw, float t0, float t1) { if (at > t0 && at < t1 + .35f) { b.Face = way * (yaw + 360 * Smooth(t0, t1, at)); b.TurnPace = 230; } else { b.Unwind(0); Front(yaw); } }
    private static Vector3 Arc(Vector3 a, Vector3 z, float k, float high) => Vector3.Lerp(a, z, k) + new Vector3(0, 0, 4 * high * k * (1 - k)); private Vector3 In(Vector3 hull) => Vector3.Transform(hull, b.Hull);

    private void RunScene(float dt)
    {
        if (scene is not { } s || Dragged) return; if (Attend && s != RoverScene.Wake && !serving) { EndScene(); return; } /* it attends to the fan while it holds the lid */ if (s == RoverScene.Together) { Together(dt); return; } was = at; at += dt; float len = LengthOf(s); if (s == RoverScene.Type) { typedFor = Math.Max(typedFor, demo ? 0 : at + 2 - (time - lastKey)); len = typedFor + 2.2f; }
        if (s == RoverScene.Delivery) len = arrived >= 0 ? arrived + 10.6f : 24; if (Lasts(s) is >= 0 and var until) len = until; if (at >= len) { EndScene(); if (s == RoverScene.Type) typedAll = 0; return; }
        b.Smile = .10f; b.Open = .95f; b.LookAt = You;
        switch (s)
        {
            case RoverScene.Hello: Hello(); break; case RoverScene.Scan: Scan(); break; case RoverScene.Parking: Parking(); break; case RoverScene.Cone: Cone(); break; case RoverScene.Hump: Hump(); break; case RoverScene.Dance: Dance(); break; case RoverScene.Wash: Wash(); break; case RoverScene.Flower: Flower(); break;
            case RoverScene.Charge: Charge(); break; case RoverScene.Sneeze: Sneeze(); break; case RoverScene.Sky: Planets(); break; case RoverScene.Drift: Drift(); break; case RoverScene.Lights: Lights(); break; case RoverScene.Ball: Ball(); break; case RoverScene.Stretch: Stretch(); break; case RoverScene.Music: Music(); break; case RoverScene.Type: Type(dt); break;
            case RoverScene.Delivery: Delivery(); break; case RoverScene.Poked: Poked(); break; case RoverScene.Wake: Waking(); break; case RoverScene.Startle: Startle(); break; case RoverScene.Dizzy: Dizzy(); break; case RoverScene.Fell: Fell(); break; case RoverScene.Bumped: Bumped(); break; case RoverScene.Cheer: Cheering(); break;
            case RoverScene.Take: Taking(); break; case RoverScene.Bring: Bringing(); break; case RoverScene.Soon: Sooning(); break; case RoverScene.Found: Finding(); break; case RoverScene.Chest: Opening(); break; case RoverScene.Offer: Offering(); break; case RoverScene.Snowed: Snowed(); break; case RoverScene.Throw: Throwing(); break;
        }
    }

    // ================================================================ the scenes
    /// <summary>It lifts the lid like a hat.</summary>
    private void Hello()
    {
        b.Face = way * (at < .4f ? 74 : at < 3.1f ? 20 : -40); b.TurnPace = 190; int h = DateTime.Now.Hour; if (At(.45f)) Say(h is < 5 or > 21 ? "ДОБРОЙ НОЧИ" : h < 11 ? "ДОБРОЕ УТРО" : h < 17 ? "ДОБРЫЙ ДЕНЬ" : "ДОБРЫЙ ВЕЧЕР", 2.6f); b.Lid = .30f * In(.8f, 1.8f, .35f) + .16f * In(2, 2.6f, .25f); b.LidSpeed = 13; b.Pitch = -3.4f * In(.8f, 1.8f, .35f); b.Sway = 30 * In(.6f, 3, .3f) * MathF.Sin(at * 10.5f); b.Smile = .7f; b.StripMode = Strip.Waves; b.StripPhase = -at * 5; Slow(3);
    }

    /// <summary>The lidar measures the room.</summary>
    private void Scan()
    {
        float k = In(.3f, 5.4f, .6f); Circle(28, .4f, 5); b.Rev = .45f + 6 * k; b.LookShare = 1 - k; b.Nod = 4 * k; b.StripTint = RoverBody.Sky; b.StripMode = Strip.Dot; b.StripPhase = at * .8f; b.StripLight = .9f; b.Shape = at < 5.2f ? Mouth.Dots : Mouth.Check; b.MouthTint = at < 5.2f ? RoverBody.Sky : RoverBody.Mint; Rings(at * .62f % 1.45f, 92, .95f * k, 1);
        float a = at * 3.6f; var from = b.HeadNow + new Vector3(0, 6, 5); for (int i = 0; i < 3; i++) { var d = new Vector3(MathF.Sin(a + i * 2.09f), -MathF.Cos(a + i * 2.09f) * .5f, -.22f); Beam(from, Vector3.Normalize(d), 74, 11, .55f * k * MathF.Abs(MathF.Sin(a + i * 2.09f)), RoverBody.Sky, .12f); }
        if (Each(.16f, .7f, 5)) Emit(Sprite.Puff, new(R(-88, 88), R(-60, 40), R(6, 96)), default, R(3, 6), R(.5f, 1.1f), new(.2f, 1.3f, 1.7f)); if (At(5.3f)) { Say(MathF.Abs(cur.X) < 230 && Follow ? "ВИЖУ ВАС" : "ВСЁ НА МЕСТЕ", 1.6f); b.Bump(.5f); }
    }

    /// <summary>Parallel parking to the centimetre.</summary>
    private void Parking()
    {
        if (At(.1f)) Say("ПАРКУЮСЬ", 1.3f); if (at < 1.3f) { Front(18); b.Signal = way; return; } float t = at; Profile(t < 8.9f ? 78 + 24 * MathF.Sin((t - 3.6f) * 2.2f) * In(3.6f, 6.6f) : 30, 110); if (t < 8.9f) b.LookAt = new(b.X + (t is > 3.3f and < 6.4f or > 7.9f and < 8.5f ? -1 : 1) * way * 200, -120, 34);
        void Go(float from, float to, float cm) { if (t > from && t < to) { glide = way * cm / (to - from) * 1.5708f * MathF.Sin((t - from) / (to - from) * MathF.PI); if (cm < 0) { b.Reverse = 1; if (Each(.5f, from, to)) Emit(Sprite.Note, b.TailNow + new Vector3(-way * 6, -30, 14), new(-way * 8, 0, 14), 13, .8f, White); } } }
        Go(2, 3.3f, 46); Go(3.6f, 6.2f, -72); Go(6.5f, 7.5f, 22); Go(7.9f, 8.5f, -4); b.Signal = t is > 1.3f and < 3.3f or > 6.4f and < 7.6f ? way : t is > 3.3f and < 6.4f ? 2 : 0; if (t is > 3.3f and < 3.6f or > 6.2f and < 6.5f or > 7.5f and < 8.9f) b.Stop = 1; b.Rev = 2;
        if (t > 8.9f) { b.Shape = Mouth.Park; b.MouthTint = RoverBody.Sky; b.Heave = -1.6f * Smooth(9.7f, 10.2f, t); if (At(9.5f)) Say("ИДЕАЛЬНО", 1.5f); Slow(11); if (At(9.8f)) for (int s = -1; s < 2; s += 2) Emit(Sprite.Puff, new(b.X + s * 24, -34, 9), new(s * 14, 0, 3), 12, .8f, White); }
    }

    /// <summary>A cone stands in the way. It asks politely, the cone steps aside by itself.</summary>
    private void Cone()
    {
        float x = way * 74, drop = Smooth(.2f, .75f, at), z = 60 * MathF.Pow(1 - Math.Clamp((at - .2f) / .5f, 0, 1), 2), hop = 0, shrink = 1 - Smooth(9.4f, 9.9f, at), roll = 0, y = -4; if (At(.7f)) { Puffs(0, 0); for (int i = 0; i < 4; i++) Emit(Sprite.Puff, new(x + (i - 1.5f) * 7, -20, 4), new((i - 1.5f) * 18, 0, 4), 10, .5f, Dust); }
        Profile(70, 110); b.LookAt = new(x, -20, 24); if (at is > .8f and < 1.5f) b.Shape = Mouth.Bang; if (at is > 1.6f and < 3) { glide = way * 11; b.StripMode = Strip.Waves; b.StripPhase = -at * 4; } if (at is > 2.9f and < 3.3f) b.Stop = 1; if (at is > 3.2f and < 4.4f) { b.Shape = Mouth.Ask; b.Pan = 0; }
        if (At(4.4f)) Say("ПОЗВОЛЬТЕ", 1.7f); if (at is > 4.3f and < 5.9f) Profile(34); Slow(4.9f); x -= MathF.Min(Math.Max(0, at - 1.6f), 1.4f) * way * 11; // the cone stands on the ground: it stays where it is while the rover comes nearer
        if (at > 5.9f) { float q = Math.Clamp((at - 5.9f) / 1.5f, 0, .999f) * 3, u = q % 1; hop = 13 * 4 * u * (1 - u); y = -4 - 15 * q * 1.2f; x += way * q * 5; roll = -way * 10 * MathF.Sin(u * 6.28f); if (at >= 7.4f) { hop = 0; y = -58; x = x * 1; roll = 0; } for (int i = 0; i < 3; i++) if (At(5.9f + (i + 1) * .5f)) Emit(Sprite.Puff, new(x, y - 10, 4), new(R(-10, 10), 0, 3), 9, .4f, Dust); }
        float bow = In(7.5f, 8.6f, .3f); Put("cone", new(x, y, z + hop), drop * shrink, 0, roll, 26 * bow); if (at > 7.5f) { Profile(at < 9.3f ? 36 : 74); b.Smile = .6f; if (At(7.7f)) Say("БЛАГОДАРЮ", 1.8f); b.Lid = .2f * In(7.8f, 8.7f, .3f); b.LidSpeed = 13; } }

    /// <summary>A bump in the road shows what six wheels are good for.</summary>
    private void Hump()
    {
        const float a = 1.1f, z = 6.2f; float q = Math.Clamp((at - a) / (z - a), 0, 1), x = way * (88 - 176 * q), size = Smooth(.5f, 1, at) * (1 - Smooth(6.2f, 6.6f, at)); Profile(at < .8f ? 36 : 77, 170); b.LookAt = new(b.X + way * 200, -90, 20); if (At(.2f)) Say("КОЧКА", .9f); if (at > a && at < z) { glide = way * 176 / (z - a); b.Rev = 1.2f; b.Smile = .5f; b.Sway = 10 * MathF.Sin(at * 9); }
        if (size > .02f) { Put("bump", new(x, 0, 0), size, 0); b.Ground = px => 4.7f * size * MathF.Sqrt(Math.Max(0, 1 - (px - x) * (px - x) / 210)); } if (at > 6.2f) { b.Smile = .8f; b.LookAt = You; Front(26); if (At(6.4f)) Say("ПРОШЁЛ", .9f); }
    }

    /// <summary>It dances with a poker face; at the end it is half a beat late.</summary>
    private void Dance()
    {
        float beat = at * 1.8f, s = MathF.Sin(beat * MathF.PI), hop = MathF.Abs(MathF.Cos(beat * MathF.PI)), k = In(.3f, 8.6f, .3f); int bar = (int)(beat / 4) % 4; if (At(.1f)) Say("ТАНЕЦ №3", 1.8f); b.StripMode = Strip.Rainbow; b.StripPhase = at * .5f; b.StripLight = 1; b.LookShare = .4f; b.Smile = 0; b.Face = way * (at < 2.2f ? 24 : at < 4.45f ? 64 * MathF.Sin((beat - 4) * MathF.PI / 2) : at < 5.6f ? 78 : 152); b.TurnPace = 260; if (at is > 5.9f and < 7.3f) { b.Stop = s > 0 ? 1.2f : 0; b.Hatch = .3f * hop; } /* swings, profile, and a wag of the tail */ b.Pan = 26 * s * k; b.Sway = 30 * k * MathF.Sin(beat * 6.28f);
        b.Heave = (2.4f * hop - 1.4f) * k; b.Roll = (bar is 0 or 3 ? 7 : 3) * s * k; b.Pitch = bar == 2 ? 6 * MathF.Sin(beat * MathF.PI * 2) * k : 0; if (bar is 1 or 3) { b.Lid = .34f * MathF.Pow(MathF.Max(0, MathF.Cos(beat * MathF.PI * 2)), 2) * k; b.LidSpeed = 24; } if (bar == 2) for (int i = 0; i < 6; i++) b.Up[i] = 4 * k * MathF.Max(0, MathF.Sin(beat * 6.28f - i % 3 * 1.5f + i / 3 * 3.14f)); if (Each(.55f, .5f, 8.4f)) Note(); b.Shape = at is > 2.2f and < 8.4f && bar % 2 == 0 ? Mouth.Music : Mouth.Line;
        if (at > 7.2f && at < 8.7f) { b.Face = way * (152 + 224 * Smooth(7.2f, 8.5f, at)); b.TurnPace = 460; } if (at >= 8.7f) { b.Face = way * 376; if (at > 8.9f && b.Yaw > 200 | b.Yaw < -200) { b.SetYaw(b.Yaw - way * 360); } if (MathF.Abs(b.Yaw) < 200) b.Face = way * 16; b.LookShare = 1; if (At(9.5f)) { b.Bump(-3); Stars(b.HeadNow, 6, 70, Gold); Say("КОНЕЦ", 1.3f); } }
    }

    /// <summary>A small cloud with private rain; then it shakes itself like a dog.</summary>
    private void Wash()
    {
        float come = Smooth(.2f, 1.6f, at), go = Smooth(6, 7.2f, at), size = Smooth(.2f, 1, at) * (1 - Smooth(6.4f, 7.2f, at)); var c = new Vector3(b.X + way * (-46 * (1 - come) + 40 * go) + 3 * MathF.Sin(at * 1.7f), 6, 138 + 2 * MathF.Sin(at * 2.3f)); Put("cloud", c, .98f * size, 0, 0); Circle(30, 2.6f, 6); if (at is < 1.3f or > 10) Profile(74); b.LookAt = at < 6 ? c : You; b.StripTint = RoverBody.Sky; b.StripMode = Strip.Waves; b.StripPhase = at * 5; bool rain = at is > 1.5f and < 6.1f;
        if (rain && Each(.045f)) { float x = c.X + R(-22, 22), end = MathF.Abs(x - b.X) < Wide * .8f ? 60 : 4; Emit(Sprite.Drop, new(x, -30, 128), new(0, 0, -95), R(5, 8), (128 - end) / 118, Rain, -45, 0, 0); } if (rain && Each(.13f, 1.9f)) { float x = b.X + R(-.8f, .8f) * Wide; Emit(Sprite.Puff, new(x, -40, 62), new(R(-16, 16), 0, R(8, 20)), R(3, 6), .35f, Rain, -60); }
        if (rain) { b.Lid = 0; b.Open = .75f; b.Heave = -.8f; if (at is > 2.8f and < 5.8f) { b.Blinks = false; float w = MathF.Sin(at * 5); b.Wink = w > .35f ? .8f : 0; b.Open = w < -.35f ? .3f : .9f; } } if (At(1.7f)) Say("ДОЖДЬ", 1.5f); if (At(6.2f)) Say("ОСВЕЖАЕТ", 1.1f);
        float shake = In(7.2f, 8.5f, .2f); if (shake > .02f) { b.Roll = 9 * shake * MathF.Sin(at * 42); b.Pan = 30 * shake * MathF.Sin(at * 42 + 1); b.Sway = 60 * shake * MathF.Sin(at * 40); b.Blinks = false; b.Open = .1f; if (Each(.035f, 7.2f, 8.3f)) { float s = rnd.Next(2) * 2 - 1; Emit(Sprite.Drop, new(b.X + s * Wide * .7f, -40, R(26, 66)), new(s * R(60, 130), 0, R(20, 70)), R(4, 8), R(.3f, .5f), Rain, -190); } } if (At(8.7f)) { Say("СВЕЖО", 1.4f); } if (at > 8.6f) b.Smile = .7f;
    }

    /// <summary>Something grows in the box.</summary>
    private void Flower()
    {
        float open = In(.7f, 7.9f, .5f), grow = Smooth(1.5f, 3.2f, at) * (1 - Smooth(7.2f, 7.8f, at)); Profile(at < .8f ? 36 : 72); b.Lid = open; b.LidSpeed = 6; b.StripTint = Vector3.Lerp(RoverBody.Cool, RoverBody.Mint, open); b.StripLight = .8f; if (At(.1f)) Say("МИНУТКУ", 1); var root = In(new Vector3(0, 17, 26)); Put("flower", root with { Y = -4 }, 2.05f * grow, 0, 6 * MathF.Sin(at * 1.6f) * grow - way * 3); var top = root + new Vector3(0, 0, 58 * grow);
        b.LookAt = at < 4.6f ? top with { Y = -60 } : You; if (at > 2.8f) b.Smile = .8f; if (Each(.42f, 2.6f, 6.8f)) Emit(Sprite.Star, top + new Vector3(R(-14, 14), -30, R(-8, 12)), new(R(-8, 8), 0, R(6, 16)), R(5, 9), .9f, rnd.Next(2) == 0 ? Gold : Leaf, 0, R(-2, 2)); if (at > 7.9f) { Front(18); if (At(8)) Say("ДЛЯ ВАС", 1); }
    }

    /// <summary>The hatch at the back opens and a spark goes in; the battery fills up.</summary>
    private void Charge()
    {
        float open = In(.9f, 5.6f, .4f), k = In(1.6f, 5.2f, .3f), full = Smooth(1.8f, 5.2f, at); bool back = at < 5.7f; if (back) Profile(at < .7f ? 38 : 128, 150); else Front(-22, 170); b.Hatch = open; b.LookAt = back ? new Vector3(b.X, -200, 60) : You; b.LookShare = back ? .8f : 1; b.StripMode = Strip.Fill; b.StripPhase = 1.05f * full; b.StripTint = Vector3.Lerp(RoverBody.Amber, RoverBody.Mint, full); b.StripLight = 1.1f;
        var port = In(new Vector3(0, 47, 38)); if (Each(.09f, 1.7f, 5)) { var from = port + new Vector3(-way * R(-10, 46), R(-60, 0), R(-10, 44)); if (from.Z > 4) Emit(Sprite.Star, from, (port - from) * 2.1f, R(6, 11), .45f, rnd.Next(2) == 0 ? Gold : Leaf, 0, 5); } Disc(Ray.Glare, port with { Y = -46 }, 22, 1.1f * k * (.7f + .3f * MathF.Sin(at * 31)), 0, RoverBody.Mint); b.Heave = .5f * k * MathF.Sin(at * 24); if (At(.15f)) Say("ОБЕД", 1);
        if (!back) { b.Shape = Mouth.Battery; b.Aim = Math.Clamp((at - 6) / 1.1f, .05f, 1); b.MouthTint = Vector3.Lerp(RoverBody.Amber, RoverBody.Mint, b.Aim); b.Smile = .7f; if (At(7.7f)) { Say("100 %", 1.5f); b.Bump(1.2f); Stars(b.HeadNow, 6, 70, Leaf); } }
    }

    private void Sneeze()
    {
        float a = Smooth(.4f, 2.1f, at) * (at < 2.2f ? 1 : 0), after = Hit(2.2f, 2.6f); b.Face = way * (at < 2.15f ? 68 : at < 3.4f ? 40 : -24); b.TurnPace = 190; b.GoX = -way * 9 * after; b.Pitch = 7 * a - 12 * after; b.Heave = 1.8f * a - 2.5f * after; b.Gape = a; b.Open = 1 - .75f * a * (.8f + .2f * MathF.Sin(at * 15)); b.Blinks = false; b.Sway = 14 * a * MathF.Sin(at * 38); b.LookShare = 1 - a; b.Nod = 14 * a - 14 * after; if (At(.5f)) b.Shape = Mouth.Line; b.Lid = at is > 2.1f and < 3.36f ? 1 : 0; b.LidSpeed = at < 3 ? 34 : 17;
        if (at > 2.12f && b.LidNow > .02f) Toss(at - 2.26f, 1.02f, 74, -4 * way);
        if (At(2.2f)) { b.Tilt(-160, 0); b.Bump(-3); Say("АПЧХИ", 1.2f); for (int i = 0; i < 12; i++) Emit(i % 3 == 0 ? Sprite.Drop : Sprite.Puff, b.NoseNow + new Vector3(R(-10, 10), -20, R(-4, 10)), new(way * R(-15, 55), 0, R(-20, 34)), i % 3 == 0 ? 7 : R(9, 15), R(.4f, .7f), i % 3 == 0 ? Rain : White, -30); } if (At(3.28f)) { b.Bump(-2.4f); Puffs(26, 4); } if (at > 3.4f) { b.Open = .95f; if (At(3.7f)) Say("ИЗВИНИТЕ", 1.9f); }
    }

    /// <summary>A planetarium in the box.</summary>
    private void Planets()
    {
        float open = In(.7f, 8.3f, .5f), k = In(1.6f, 7.9f, .7f); Profile(at < .7f ? 36 : 74); b.Lid = open; b.LidSpeed = 5; b.BayLight = 1 - k; b.StripTint = new(.55f, .45f, 1.6f); b.StripLight = .55f; b.Light = 1 - .55f * k; if (At(.1f)) Say("ТИХО", 1); var c = In(new Vector3(0, 20, 88)) with { Y = -10 }; Disc(Ray.Globe, c, 40 * (.8f + .2f * Smooth(1.4f, 2.4f, at)), 1.05f * Smooth(1.3f, 1.6f, at) * (1 - Smooth(8, 8.2f, at)), Smooth(1.5f, 3.1f, at) * (1 - Smooth(7.4f, 8.1f, at)), new(.42f, 1.0f, 1.6f), 1); var from = In(new Vector3(0, 17, 40)); Beam(from, Vector3.UnitZ, 62, 32, .95f * k, new(.42f, 1.0f, 1.6f), .30f, true);
        b.LookAt = at < 6.4f ? c with { Y = -50, Z = 110 } : You; b.Smile = .6f; b.Open = .8f; if (Each(.28f, 2.2f, 7.4f)) { float a = R(0, 6.28f); Emit(Sprite.Star, c + new Vector3(MathF.Cos(a) * 36, -10, MathF.Sin(a) * 30), new(MathF.Cos(a) * 9, 0, MathF.Sin(a) * 6 + 3), R(4, 9), R(1, 1.7f), rnd.Next(3) == 0 ? Gold : new(.8f, .95f, 1.6f), 0, R(-1, 1)); } if (at is > 4.6f and < 5.3f) { float q = (at - 4.6f) / .7f; Emit(Sprite.Puff, c + new Vector3(way * (40 - 84 * q), -20, 34 - 26 * q), default, 7, .3f, White); }
        if (at > 8.4f) Front(20);
    }

    /// <summary>It looks left, it looks right: nobody is watching. Then it drifts. Then nothing ever happened.</summary>
    private void Drift()
    {
        b.LookShare = 0; if (at < 1.9f) { b.Face = at < 1 ? -40 : 40; b.TurnPace = 150; b.Pan = at < 1 ? -46 * Smooth(.1f, .4f, at) : 46; b.Open = .7f; if (At(.2f)) Say("...", 1.4f); return; } float k = In(1.9f, 5.2f, .2f), u = Smooth(2.1f, 5.1f, at); if (At(1.9f)) turnWas = b.Yaw;
        if (at < 5.35f) { b.Face = turnWas + way * 1080 * u; b.TurnPace = 720; b.SlipTurn = -way * 260 * k; b.Slip = 120 * k; b.Roll = -way * 9 * k; b.Heave = 1; b.StripMode = Strip.Rainbow; b.StripPhase = at * 1.6f; b.StripLight = 1.3f; b.Smile = 1; b.Tint = RoverBody.Warm; b.GoX = 26 * MathF.Sin(u * 6.28f * 1.5f) * k; b.GoY = -14 * k; b.Wheelie = 9 * In(2.6f, 4.6f, .5f); if (Each(.05f, 2, 5)) { float a = R(0, 6.28f); Emit(Sprite.Puff, new(b.X + MathF.Cos(a) * 40, -20, 5), new(MathF.Cos(a) * R(20, 60), 0, R(4, 20)), R(10, 19), R(.5f, .95f), Dust); } return; }
        if (At(5.35f) || MathF.Abs(b.Yaw) > 200) b.SetYaw(b.Yaw - MathF.Round((b.Yaw - way * 14) / 360) * 360); Front(at < 7.7f ? 14 : 72, 200); b.LookShare = 1; b.Smile = 0; b.Open = .92f; if (At(5.4f)) { b.Bump(-2); b.Stop = 1; } if (At(6.1f)) Say("Я СТОЯЛ", 1.6f); Slow(7);
    }

    /// <summary>It waits for green, even here.</summary>
    private void Lights()
    {
        var p = new Vector3(way * 62, -10, 108); float k = In(.2f, 7.4f, .3f), x = arrived; if (x < 0) { arrived = Position.X / Px; x = arrived; } p.X -= Position.X / Px - x; k *= 1 - Smooth(70, 96, MathF.Abs(p.X)); int on = at < 3.4f ? 0 : at < 4.5f ? 1 : 2; Profile(at < 1.4f ? 38 : 70); b.LookAt = on < 2 ? p with { Y = -60 } : new Vector3(b.X + way * 240, -120, 50);
        Pose.Burning = on; Put("light", p, k * .92f, way * -26 + 3 * MathF.Sin(at * 1.4f), 2 * MathF.Sin(at * 1.7f)); Vector3[] c = [new(1.6f, .12f, .06f), new(1.6f, .9f, .08f), new(.15f, 1.5f, .45f)]; if (k > .5f) Disc(Ray.Glare, p + new Vector3(-way * 2, -9, 12 - 12 * on), 15, .55f * k, 0, c[on]);
        if (on == 0) { b.Stop = 1; if (at > 1.4f) b.Shape = Mouth.Dots; if (At(.2f)) Say("КРАСНЫЙ", 1.1f); Slow(2.1f); } if (on == 1) { b.StripMode = Strip.Fill; b.StripPhase = (at - 3.4f) * 1.1f; b.StripTint = RoverBody.Amber; b.Heave = .9f; b.Rev = 2.5f; } if (on == 2) { b.StripTint = RoverBody.Mint; b.StripMode = Strip.Waves; b.StripPhase = -at * 7; if (at < 7.6f) glide = way * 44 * In(4.7f, 7.6f, .5f); if (At(4.55f)) b.Bump(1); } if (at > 7.7f) { Front(18); b.Smile = .7f; if (At(7.9f)) Say("МОЖНО", 1.4f); }
    }

    /// <summary>The lid keeps a ball up and then swallows it.</summary>
    private void Ball()
    {
        const float first = 1.3f, lap = .92f; const int hits = 6; Profile(at < 1.1f ? 34 : 74); var roof = In(new Vector3(0, 19, 60)); float r = 11, top = roof.Z + r; Vector3 p; float size = Smooth(0, .3f, at); bool inside = false; float T(int i) => first + lap * i; if (At(.1f)) Say("МЯЧ", 1.1f);
        if (at < first) { float u = at / first; p = new(roof.X + way * 20 * (1 - u), roof.Y, top + 78 * (1 - u * u)); }
        else if (at < T(hits - 1)) { int i = (int)((at - first) / lap); float u = (at - first) / lap - i, x0 = 9 * MathF.Sin(i * 2.4f + flavour) * (i > 0 ? 1 : 0), x1 = 9 * MathF.Sin((i + 1) * 2.4f + flavour) * (i < hits - 2 ? 1 : 0); p = new(roof.X + x0 + (x1 - x0) * u, roof.Y, top + 4 * 42 * u * (1 - u)); }
        else { float u = (at - T(hits - 1)) / 1.05f; p = new(roof.X, roof.Y, top + 4 * 64 * u * (1 - u) - 34 * u * u * u); inside = u >= 1; b.Lid = u > .3f && at < T(hits - 1) + 1.15f ? 1 : 0; b.LidSpeed = u < .9f ? 26 : 13; } // the last kick is a high one: while the ball is up there the lid swings open under it
        for (int i = 0; i < hits; i++) if (at > T(i) - .10f && at < T(i) + .16f && i < hits) { b.Lid = Math.Max(b.Lid, i < hits - 1 ? .16f : .24f); b.LidSpeed = 34; } for (int i = 0; i < hits; i++) if (At(T(i))) { b.Bump(-1.4f); b.Whip(R(-50, 50), 30); Emit(Sprite.Star, p with { Y = -40, Z = roof.Z + 4 }, new(R(-40, 40), 0, 18), 9, .5f, Gold, -60, 3); }
        if (b.LidNow < .5f) { var flat = b.Palette[b.M.Bone("lid")]; var n = Vector3.TransformNormal(Vector3.UnitZ, flat); float d = Vector3.Dot(p - Vector3.Transform(new Vector3(0, 19, 60.4f), flat), n); float need = r * size + 20 * Math.Max(0, b.Lid - b.LidNow); if (d < need) p.Z += (need - d) / Math.Max(n.Z, .4f); } // it lies on the lid and is lifted by it, it never sinks in
        float end = T(hits - 1) + 1.05f; if (!inside) { Put("ball", p, r * size, at * 90, at * 160 * way); b.LookAt = p with { Y = -40 }; } else { if (At(end)) { b.Bump(-3); } if (At(end + .45f)) { Puffs(20, 4); b.Bump(-1.5f); } b.LookAt = You; Front(-26); b.Smile = .8f; if (At(end + .9f)) { Say("ГОЛ", 1.5f); Stars(b.HeadNow, 7, 80, Gold); } }
    }

    private void Stretch()
    {
        b.Face = way * (at < 1.1f ? 36 : at < 2.8f ? 78 : at < 5 ? 46 : at < 6.8f ? -8 : at < 8 ? -72 : -28); b.TurnPace = 170; if (At(.1f)) Say("РАЗМИНКА", 1.1f);
        if (at < 3) { for (int i = 0; i < 6; i++) b.Up[i] = 4.4f * In(.5f, 3, .3f) * MathF.Max(0, MathF.Sin(at * 6.4f - i % 3 * 1.5f + i / 3 * 3.14f)); b.Heave = .8f; }
        else if (at < 5) { float p = MathF.Sin((at - 3) * MathF.PI); b.Pitch = 9 * p; b.Heave = 1.5f; b.Nod = 9 * p; } else if (at < 6.8f) { float p = MathF.Sin((at - 5) / 1.8f * 2 * MathF.PI); b.Roll = 11 * p; b.Pan = -26 * p; for (int i = 0; i < 6; i++) b.Up[i] = MathF.Max(0, (i < 3 ? -1 : 1) * p) * 2; } else if (at < 8) { b.Lid = MathF.Abs(MathF.Sin((at - 6.8f) / .6f * MathF.PI)) * .7f; b.LidSpeed = 20; b.Hatch = b.Lid; b.Rev = 4; } else { b.Smile = .7f; if (At(8.05f)) { Say("В ФОРМЕ", 1); b.Hop(95); } }
        for (int i = 0; i < 2; i++) if (At(3.05f + i * 2)) Say(i == 0 ? "ВПЕРЁД" : "В СТОРОНЫ", 1.3f);
    }

    /// <summary>A small melody for horn and lid.</summary>
    private void Music()
    {
        float[] beats = [.6f, 1.0f, 1.4f, 2.2f, 2.6f, 3.4f, 3.8f, 4.2f, 5.0f, 5.4f, 5.8f, 6.2f]; b.Face = way * (at < 1.9f ? 36 : at < 3.1f ? 74 : at < 4.8f ? -38 : at < 6.6f ? -74 : -20); b.TurnPace = 180; b.Shape = Mouth.Music; b.MouthTint = Vector3.Lerp(RoverBody.Amber, RoverBody.Pink, .5f + .5f * MathF.Sin(at * 1.7f)); b.StripMode = Strip.Waves; b.StripPhase = -at * 8; b.StripTint = b.MouthTint; b.StripLight = 1; float hit = 0; for (int i = 0; i < beats.Length; i++) { if (At(beats[i])) { Note(); b.Bump(i % 3 == 0 ? -2.2f : -1.3f); b.Whip(R(-60, 60), 30); } hit = Math.Max(hit, Hit(beats[i], 9)); if (i % 3 == 2) b.Lid = Math.Max(b.Lid, .34f * Hit(beats[i], 6)); } b.LidSpeed = 26; b.Pitch = 3 * hit; b.Pan = 14 * MathF.Sin(at * 3.9f); Shine(.8f * hit, RoverBody.Warm, 50);
        if (at > 6.8f) { b.Shape = Mouth.Line; b.Smile = .6f; if (At(7)) Say("БИ-БИП", 1.2f); }
    }

    // ---------------------------------------------------------------- the main button: a delivery to the mouse
    private void Delivery()
    {
        if (At(.02f)) { goal = MathF.Abs(cursorNow.X - Position.X) > 130 * Px ? cursorNow.X - MathF.Sign(cursorNow.X - Position.X) * 70 * Px : Position.X; goal = Math.Clamp(goal, Left, Right); Say("ВЕЗУ", 1.3f); b.Bump(1); if (MathF.Abs(goal - Position.X) > 60 * Px) { way = MathF.Sign(goal - Position.X); Walk(goal, 105); } }
        if (arrived < 0) { if (!walking && at > 1.1f || at > 13) { walking = false; arrived = at; if (!Attend) way = Follow && MathF.Abs(cur.X) > 40 ? MathF.Sign(cur.X) : MathF.Abs(b.Yaw) > 20 ? MathF.Sign(b.Yaw) : way; } else if (at < 1.1f && !walking) Front(16); return; }
        float t = at - arrived; float A(float x) => arrived + x; if (t < 1.8f) { Front(14, 170); if (At(A(.25f))) Say("ДОСТАВКА", 1.4f); b.Shape = Mouth.Parcel; b.MouthTint = RoverBody.Amber; return; }
        float open = In(A(2.4f), A(7), .4f), up = Smooth(A(3), A(4.3f), at), pop = Smooth(A(6.1f), A(6.3f), at); if (t < 7.4f) Profile(74, 170); else Front(16, 170); b.Lid = open; b.LidSpeed = 9; b.StripTint = Vector3.Lerp(RoverBody.Cool, RoverBody.Warm, open); b.StripLight = 1;
        var from = In(new Vector3(0, 17, 34)); var to = MathF.Abs(cur.X) < 210 && Follow ? new Vector3(Math.Clamp(cur.X, -60, 60), -38, Math.Clamp(cur.Z + 6, 84, 138)) : new Vector3(from.X - way * 22, -38, 122); if (up > 0 && t < 6.6f) held = held == default || t < 3.1f ? to : Vector3.Lerp(held, to, .06f); var goal_ = held == default ? to : held; float out_ = Smooth(.3f, .66f, up), away = Smooth(.5f, 1, up); /* straight up out of the box, then to the viewer, and only then to the side: past the open lid */ var p = new Vector3(from.X + (goal_.X - from.X) * away, from.Y + (goal_.Y - from.Y) * out_, 0) { Z = from.Z + (78 - from.Z) * Smooth(0, .45f, up) + (goal_.Z - 78) * away + 2.4f * MathF.Sin(at * 2.6f) * up };
        if (t < 6.3f) { float s = .92f * (1 - pop) * (1 + .35f * Smooth(A(5.7f), A(6.1f), at)); PutBox(p, s, up); } if (t is > 3 and < 6.2f) { Beam(from, Vector3.Normalize(p - from + new Vector3(0, 0, .1f)), Math.Min(Vector3.Distance(p, from), 80), 17, .5f * up, RoverBody.Warm, .5f); b.LookAt = p with { Y = -60 }; } if (Each(.14f, A(3.4f), A(6))) Emit(Sprite.Star, p + new Vector3(R(-14, 14), -20, R(-12, 12)), new(R(-14, 14), 0, R(-10, 14)), R(4, 8), .7f, Gold, 0, 2);
        if (At(A(6.15f))) { Stars(p, 16, 105, Gold); Hearts(2); for (int i = 0; i < 6; i++) Emit(Sprite.Puff, p + new Vector3(R(-8, 8), -30, R(-8, 8)), new(R(-40, 40), 0, R(-20, 40)), R(10, 18), .6f, White); }
        float g = Smooth(A(6.1f), A(6.6f), at) * (1 - Smooth(A(9.4f), A(9.9f), at)); if (g > .02f) { var q = held + new Vector3(0, 0, -20 + 2 * MathF.Sin(at * 2.6f)); switch (flavour % 3) { case 0: Put("flower", q, 1.25f * g, 0, 9 * MathF.Sin(at * 3)); break; case 1: Put("ball", q + new Vector3(0, 0, 16 + 7 * MathF.Abs(MathF.Sin(at * 5))), 13 * g, at * 80, at * 100); break; default: for (int i = 0; i < 3; i++) Put("flower", q + new Vector3((i - 1) * 11, -i * 2, i == 1 ? 6 : 0), .95f * g, 0, (i - 1) * 22 + 5 * MathF.Sin(at * 3 + i)); break; } }
        if (t > 7.6f) { b.Smile = .8f; b.LookAt = You; b.Shape = t < 8.4f ? Mouth.Check : Mouth.Line; b.MouthTint = RoverBody.Mint; if (At(A(8.2f))) Say((flavour % 4) switch { 0 => "ХОРОШЕГО ДНЯ", 1 => "РАСПИШИТЕСЬ", 2 => "ДОСТАВЛЕНО", _ => "БЕРЕГИТЕ СЕБЯ" }, 2); } Slow(A(9.2f));
    }
    /// <summary>The parcel jumps out of the open box and falls back into it. It moves with the hull, turns over once while it is above the rim and comes down the way it left.</summary>
    private void Toss(float t, float fall, float high, float drift)
    {
        float u = Math.Clamp(t / fall, 0, 1), top = MathF.Sin(u * MathF.PI), turn = 2 * MathF.PI * Smooth(.17f, .83f, u); things.Add(("box", Matrix4x4.CreateRotationZ(turn) * Matrix4x4.CreateRotationY(turn * MathF.Sign(drift == 0 ? 1 : drift)) * Matrix4x4.CreateTranslation(drift * top, 17 + 4 * top, 34.2f + 4 * high * u * (1 - u)) * b.Hull));
    }
    private void PutBox(Vector3 p, float size, float loose) { if (size < .02f) return; if (loose <= .001f) { PutIn("box", new Vector3(0, 17, 33), size); return; } Put("box", p, size, b.Yaw * (1 - loose) + 24 * MathF.Sin(at * 1.4f) * loose - 18 * loose, 0, 6 * loose); }

    // ---------------------------------------------------------------- typing along: six wheels are six fingers
    public override void Typed(int strokes)
    {
        if (strokes <= 0) return; if (Asleep || Attend || Dragged || !standing || petted) return; idleFor = 0; for (int i = 0; i < Math.Min(strokes, 3); i++) presses.Enqueue(time); lastKey = time; typedAll += strokes; if (scene is null or RoverScene.Type) { if (scene is null) { walking = false; Begin(RoverScene.Type); typedFor = 0; } }
    }
    private void Type(float dt)
    {
        bool done = at > typedFor; if (demo && !done && (nextTap -= dt) < 0) { nextTap = R(.07f, .2f); presses.Enqueue(time); typedAll++; } while (presses.Count > 8) presses.Dequeue(); if (presses.Count > 0) { presses.Dequeue(); int side = taps % 2, n = rnd.Next(3); press[side * 3 + n] = 1; F.Key(); taps++; b.Bump(-.28f); carriage += 1.7f; if (taps % 5 == 0) Emit(Sprite.Star, b.WheelNow[side * 3 + n] + new Vector3(0, -30, 12), new(R(-14, 14), 0, R(14, 24)), 6, .6f, Blue, 0, 2); }
        for (int i = 0; i < 6; i++) press[i] *= MathF.Exp(-dt * 12); if (carriage > 24) { carriage = -20; line++; F.Do("bells", .22f, 1.4f); b.Bump(-1.4f); b.Whip(0, 60); Emit(Sprite.Note, b.HeadNow + new Vector3(8, -40, 12), new(6, 0, 20), 18, 1, Gold); } b.Face = way * ((line % 4) switch { 0 => 54, 1 => -40, 2 => 76, _ => -68 }); b.TurnPace = 170; // a new line, a new side
        if (!done)
        {   // it travels like the carriage of an old typewriter and rings at the end of the line
            for (int i = 0; i < 6; i++) b.Up[i] = 4.4f * MathF.Sin(Math.Min(press[i], 1) * MathF.PI * .5f); b.GoX = carriage * .55f; b.Heave = 1.1f; b.Lid = .05f * press.Max(); b.LidSpeed = 28; b.LookAt = new(b.X + 60 * MathF.Sin(b.Yaw * .01745f), -120, 16); if (MathF.Sin(time * .9f) > .75f) b.LookAt = You; b.Shape = Mouth.Dots; b.MouthTint = RoverBody.Cool; b.StripMode = Strip.Fill; b.StripPhase = (carriage + 20) / 44; b.StripLight = .95f; b.Smile = 0; return;
        }
        float t = at - typedFor; b.Smile = .7f; Front(16, 130); b.Lid = .34f * In(typedFor + .15f, typedFor + 1, .2f); b.LidSpeed = 14; if (At(typedFor + .1f)) { Say("ПРИНЯТО", 1.7f); b.Bump(-1.5f); } float u = Math.Clamp((t - .2f) / .8f, 0, 1); if (u is > 0 and < 1) Put("box", new Vector3(b.X, 0, 60) + new Vector3(way * 0, 0, 4 * 44 * u * (1 - u)), .55f * Smooth(0, .2f, u) * (1 - Smooth(.8f, 1, u)), 40 + 90 * u);
    }

    // ---------------------------------------------------------------- answers
    private void Poked()
    {
        Front(pokeKind switch { Wall => 36, Wheels => 46, Lid => 44, Flag => 34, Lidar => 26, Tail => at < 1.7f ? 122 : 30, _ => 14 }, 190); float k = In(.05f, 2.7f, .25f), hit = Hit(.02f, 5); if (At(.02f)) { b.Bump(-1.2f); Stars(cur with { Y = -50, Z = Math.Clamp(cur.Z, 8, 140), X = Math.Clamp(cur.X, -80, 80) }, 4, 50, Gold); }
        switch (pokeKind)
        {
            case Lidar: b.Rev = 9 * k; b.LookShare = 1 - k; b.Open = 1.05f; if (At(.2f)) Say("ЩЕКОТНО", 1.8f); b.Smile = .5f; b.Pan = 8 * MathF.Sin(at * 26) * k; break;
            case Flag: b.LookAt = b.FlagNow; if (At(.02f)) b.Whip(flavour % 2 == 0 ? 520 : -520, 60); if (At(.9f)) Say("ЭТО АНТЕННА", 1.6f); break;
            case Lid: b.Lid = flavour % 2 == 0 ? .8f * In(.15f, 2, .2f) : .28f * MathF.Abs(MathF.Sin(at * 7)) * In(.1f, 1.9f, .2f); b.LidSpeed = 15; if (At(.3f)) Say(flavour % 2 == 0 ? "ПУСТО" : "ТУК-ТУК", 1.8f); break;
            case Glass: Slow(.35f); b.LookAt = cur with { Y = -60 }; b.Pitch = 2.5f * hit; if (At(1.5f)) { Say((flavour % 4) switch { 0 => "УГУ", 1 => "СЛУШАЮ", 2 => "НЕ СМЕШНО", _ => "ДА?" }, 1.2f); } if (flavour % 4 == 2) b.Smile = -.3f; break;
            case Wheels: for (int i = 0; i < 6; i++) b.Up[i] = 4.4f * MathF.Max(0, MathF.Sin(at * 8 - i % 3 * 1.4f)) * k; b.Heave = 1.4f * k; if (At(.2f)) Say("ВСЕ ШЕСТЬ", 2); break;
            case Tail: b.Hatch = .9f * In(.3f, 1.9f, .25f); b.Stop = MathF.Sin(at * 12) > 0 ? 1.2f : 0; b.Wheelie = -5 * In(.1f, 1, .2f); b.LookAt = new(b.X - way * 200, -160, 50); if (At(1.9f)) Say("ДИСТАНЦИЯ", .9f); break;
            default: b.StripMode = Strip.Dot; b.StripPhase = at * 1.2f; b.StripLight = 1.2f; b.Roll = way * 5 * hit * MathF.Cos(at * 11); if (At(.25f)) Say((flavour % 3) switch { 0 => "НА ЛИНИИ", 1 => "ДА, Я ТУТ", _ => "РАБОТАЮ" }, 1.8f); b.Smile = .4f; break;
        }
    }
    private void Waking()
    {
        b.Face = at < 1.2f ? Math.Clamp(turnWas, -84, 84) : way * 26; b.TurnPace = 120; float k = Smooth(.2f, 1.6f, at); b.Heave = -2.2f * (1 - k) + 1.2f * In(1.4f, 2.2f); b.Blinks = false; b.Open = at < 1.7f ? .1f + .5f * k * (.5f + .5f * MathF.Sin(at * 7)) : .95f; b.Rev = 4 * In(1.2f, 2.6f, .4f); b.StripMode = Strip.Fill; b.StripPhase = k * 1.05f; b.StripLight = .9f; b.Gape = In(.4f, 1.5f); b.Lid = .12f * In(.4f, 1.5f); if (At(1.9f)) Say("НА СВЯЗИ", 1.2f);
    }
    /// <summary>Nothing frightens it. It only switches the hazard lights on.</summary>
    private void Startle() { Front(30, 110); b.Open = at < .7f ? 1.1f : .9f; b.Heave = 1.4f * Hit(.02f, 3); b.Signal = 2; b.Rev = 4 * In(0, 1.4f, .2f); b.Smile = 0; if (At(.35f)) Say("ОСТОРОЖНО", 1.4f); Slow(1.6f); }
    private void Dizzy()
    {
        float k = 1 - Smooth(2.6f, 3.6f, at); b.Face = way * (18 + 80 * MathF.Sin(at * 2.7f) * (1 - Smooth(2, 2.8f, at))); b.TurnPace = 260; b.Roll = 6 * k * MathF.Sin(at * 5); b.Pitch = 3 * k * MathF.Cos(at * 4.1f); b.LookShare = 0; b.Pan = 30 * k * MathF.Sin(at * 5 + 1); b.Rev = 7 * k; b.Shape = at < 2.8f ? Mouth.Spiral : Mouth.Line; b.Open = .6f + .3f * MathF.Sin(at * 6) * k; b.StripMode = Strip.Rainbow; b.StripPhase = at * 1.5f; for (int i = 0; i < 3; i++) if (Each(.45f, .1f + i * .15f, 2.6f)) { float a = at * 5 + i * 2.1f; Emit(Sprite.Star, b.HeadNow + new Vector3(MathF.Cos(a) * 20, -40, 14 + MathF.Sin(a) * 4), new(-MathF.Sin(a) * 40, 0, 4), 10, .6f, Gold, 0, 3); } if (At(2.9f)) Say("Я В НОРМЕ", 1.4f);
    }
    private void Fell()
    {
        Front(at < 1.1f ? 62 : 28); float d = Hit(.01f, 2.2f); b.Lid = at < 1.15f ? 1 : 0; b.LidSpeed = at < .8f ? 36 : 17; b.Heave = -2.5f * d; b.Roll = 5 * d * MathF.Sin(at * 13); b.Signal = at < 2.4f ? 2 : 0; b.Open = at < .5f ? .06f : .92f; if (b.LidNow > .02f) Toss(at - .11f, .96f, 66, -5 * way); if (At(1.07f)) b.Bump(-2); if (At(1.3f)) Say("ДОЕХАЛ", 1.9f); Slow(2.1f);
    }
}

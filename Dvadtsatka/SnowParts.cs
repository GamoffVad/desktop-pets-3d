using System.Numerics;
namespace Dvadtsatka;

// How the pets take the snowballs of the person: they look out, step aside, shake the snow off and throw one back. The moments are shared with SnowPlay.cs: it paints the snow on the heads and the ball in the hand.

internal sealed partial class Brain
{
    private Vector2 snowAt; private int snowSide = 1;
    private void Snowy(string what, Seen who)
    {
        snowAt = who.At; bool busy = Attend || Asleep || Dragged || DieClock >= 0; if (what == "man") { watchFor = 0; if (busy || scene == Scene.Together) return; EndScene(); Begin(Scene.Clap); Feel(Mood.Happy, 6); Hearts(2); return; } if (what == "look") { watchFor = 0; if (!busy && scene is null && rnd.Next(2) == 0) Sign(Sprite.Bang, 28, new(1.6f, 1.3f, .5f)); return; }
        if (what == "dodge") { if (busy || scene == Scene.Together) return; EndScene(); int to = who.V.X == 0 ? (rnd.Next(2) * 2 - 1) : MathF.Sign(who.V.X); if (Position.X + to * 260 * Px > Area.R || Position.X + to * 260 * Px < Area.L) to = -to; Velocity = new Vector2(to * 330, -470) * K; whip = new(-to * 60, 30); Feel(Mood.Happy, 3); Sign(Sprite.Star, 26, new(1.7f, 1.15f, .35f)); return; }
        if (what.StartsWith("hit"))
        {
            snowSide = who.V.X >= 0 ? 1 : -1; hitFrom = new(snowSide, 0); whip = new(snowSide * 70, 28); if (!Dragged) Velocity += Vector2.Normalize(who.V + new Vector2(.01f, 0)) * Math.Min(150 * K, who.V.Length() * .12f); if (Asleep) { Wake(); return; } Feel(Mood.Surprised, 1.4f); if (busy || scene == Scene.Together) return; Begin(Scene.Snowed); return;
        }
        if (what == "throw" && !busy && scene is null or Scene.Snowed) { snowSide = snowAt.X >= Position.X ? 1 : -1; Begin(Scene.Throw); }
    }
    private delegate void Turn3(float a, float b = 0, float c = 0); private delegate void ArmTo(bool right, float up, float forward = 0, float turn = 0); private delegate void BodyTo(float nod, float tilt = 0, float turn = 0, float x = 0, float z = 0);
    private void Snowed(float t, bool live, ArmTo Arm, Turn3 Head, BodyTo Body, Action<float, float, float> Face)
    {
        float d = MathF.Exp(-t * 4.2f), up = Smooth(.45f, .7f, t) * (1 - Smooth(.95f, 1.1f, t)), laugh = Smooth(1.45f, 1.7f, t) * (1 - Smooth(2.5f, 2.8f, t)), j = MathF.Sin(t * 30); Body(-7 * d, snowSide * 17 * d * MathF.Cos(t * 9), 0, snowSide * 5 * d); Head(-11 * d - 5 * up, snowSide * 13 * d); Arm(true, 60 * d + 26 * up, 30 * up); Arm(false, 60 * d + 26 * up, 30 * up);
        Face(t < .55f ? 1 : t < 1 ? .2f : 0, t is > .55f and < 1 ? .6f : 0, t > 1.3f ? 1 : 0); if (live && t is > .5f and < 1) lookAt = new(0, -15); if (live && Once(0, t, SnowPlay.Shaken - .08f)) { spin = 360; whip = new(snowSide * 50, 24); } if (laugh > .01f) { Body(0, 4 * j * laugh, 0, 0, 2 * MathF.Abs(j) * laugh); Head(-7 * laugh, -6 * j * laugh); Arm(true, (28 + 10 * j) * laugh, 30 * laugh); Arm(false, (28 - 10 * j) * laugh, 30 * laugh); if (live && Once(1, t, 1.7f)) Feel(Mood.Happy, 5); }
        if (live && t > 1.2f) lookAt = Kind_(LookTo(ToRobot(snowAt)));
    }
    private void Throwing(float t, bool live, ArmTo Arm, Turn3 Head, BodyTo Body, Action<float, float, float> Face)
    {
        const float T = SnowPlay.Swing; int s = snowSide; bool near = s < 0; float make = Smooth(0, .25f, t) * (1 - Smooth(T - .45f, T - .28f, t)), wind = Smooth(T - .5f, T - .1f, t) * (1 - Smooth(T - .06f, T + .03f, t)), go = Smooth(T - .04f, T + .06f, t) * (1 - Smooth(T + .25f, T + .65f, t)), win = Smooth(T + .6f, T + .8f, t);
        Arm(near, 34 * make + 140 * wind + 84 * go + 116 * win, 66 * make - 34 * wind + 48 * go); Arm(!near, 34 * make, 66 * make); Body(6 * go - 7 * wind, -s * (9 * wind - 11 * go)); Head(6 * make, 0); Face(t < T ? .4f : 0, 0, .6f + .4f * win); if (live) lookAt = make > .3f ? new(0, 16) : Kind_(LookTo(ToRobot(snowAt))); if (live && Once(0, t, T + .7f)) { Feel(Mood.Happy, 4); Hearts(1); }
    }
}

internal sealed partial class NavBrain
{
    private Vector2 snowAt; private int snowSide = 1;
    private void Snowy(string what, Seen who)
    {
        snowAt = who.At; bool busy = Attend || Asleep || Dragged || !standing; if (what == "man") { if (busy || scene == NavScene.Together) return; EndScene(); Begin(NavScene.Cheer); Say("СНЕГОВИК!", 2); return; } if (what == "look") return;
        if (what == "dodge") { if (busy || scene == NavScene.Together) return; EndScene(); int to = who.V.X == 0 ? (rnd.Next(2) * 2 - 1) : MathF.Sign(who.V.X); if (Position.X + to * 90 * Px > Right || Position.X + to * 90 * Px < Left) to = -to; Walk(Position.X + to * 105 * Px, 330); clumsy = false; b.Whip(-to * 120, 40); Say("МИМО!", 1.4f); return; }
        if (what.StartsWith("hit"))
        {
            snowSide = who.V.X >= 0 ? 1 : -1; hitFrom = new(snowSide, 0); b.Bump(-2.4f); b.Whip(snowSide * 220, 90); if (Asleep) { Wake(); return; } if (busy || scene == NavScene.Together) return; EndScene(); Begin(NavScene.Snowed); return;
        }
        if (what == "throw" && !busy && scene is null or NavScene.Snowed) { snowSide = snowAt.X >= Position.X ? 1 : -1; EndScene(); Begin(NavScene.Throw); }
    }
    private Vector3 SnowTo => new((snowAt.X - Position.X) / Px, -70, Middle - (snowAt.Y - Position.Y) / Px);
    private void Snowed()
    {
        float d = MathF.Exp(-at * 3.8f), shake = In(.72f, 1.35f, .15f); b.Rooted = at < 1.4f; Human(flavour % 2 == 0 ? "hithead" : "hitchest", 0, 1, 1, .6f); b.LookAt = at < .7f ? You : at < 1.3f ? new Vector3(b.X, -60, 150) : SnowTo; b.Roll = snowSide * 16 * d * MathF.Cos(at * 8) + 9 * shake * MathF.Sin(at * 34); b.Pitch = -6 * d; b.Lid = at < .5f ? .15f : 1; for (int i = 0; i < 2; i++) if (at < .7f) b.Swing(i, 55 * d + 10 * MathF.Sin(at * 17 + i * 2)); if (shake > .02f) { Hands(.35f * shake); b.Lid = .25f; }
        if (At(.12f)) Say((flavour % 5) switch { 0 => "ОЙ!", 1 => "ХОЛОДНО!", 2 => "ЭЙ!", 3 => "БР-Р-Р!", _ => "ПОПАЛ!" }, 1.2f); if (at > 1.45f) { b.Smile = 1; Laugh(.8f * In(1.45f, 2.7f)); int s = snowSide > 0 ? 0 : 1; b.Hand[s] = Up(s, .8f); b.Point(s); b.Wrist[s] = new(0, 20 * MathF.Sin(at * 14), 0); } if (At(1.75f)) Say((flavour / 5 % 4) switch { 0 => "НУ ДЕРЖИСЬ!", 1 => "МЕТКО!", 2 => "АХ ТАК?!", _ => "ХА-ХА!" }, 1.3f);
    }
    private void Throwing()
    {
        const float T = SnowPlay.Swing; int s = snowSide, near = s > 0 ? 0 : 1; b.Rooted = true; float make = In(0, T - .3f, .16f); b.LookAt = SnowTo; b.Smile = 1;
        if (make > .05f) { bool low = at < .45f; for (int h = 0; h < 2; h++) { b.Hand[h] = Vector3.Lerp(Fore(h, 14, 20, 30), low ? Fore(h, 7, 25, 17) : Fore(h, 5, 25, 42 + 2 * MathF.Sin(at * 22 + h * 3)), make); b.Fist(h, .45f); } b.Sink = low ? 6 * make : 1.5f * make; b.Pitch = low ? 9 * make : 0; b.LookAt = b.Common(new(-1.7f, -40, 34)); }
        { Human(s > 0 ? "swing" : "swingm", T - .42f); if (at > T - .75f) b.Face = s * 50; if (at > T - .42f) { b.LidTilt = at < T ? 5 : 0; b.Fist(1 - near, at < T ? .5f : 0); } } /* the arm of a person: back behind the head, then all the body goes after it */ if (At(T)) { b.Bump(-1.2f); b.Whip(s * 90, 60); }
        if (at > T + .75f) { b.Face = s * 14; Joy(); Hands(.85f); Fists(.8f); } if (At(T + .6f)) Say((flavour % 3) switch { 0 => "ВОТ ТАК!", 1 => "ЛОВИ!", _ => "ЕСТЬ!" }, 1.2f);
    }
}

internal sealed partial class RoverBrain
{
    private Vector2 snowAt; private int snowSide = 1;
    private void Snowy(string what, Seen who)
    {
        snowAt = who.At; bool busy = Attend || Asleep || Dragged || !standing || serving; if (what == "man") { if (busy || scene is not null) return; Say((flavour++ % 3) switch { 0 => "СНЕГОВИК", 1 => "КОЛЛЕГА?", _ => "ПРИВЕТ" }, 2.2f); return; } if (what == "look") return;
        if (what == "dodge") { if (busy || scene is not null) return; int to = who.V.X == 0 ? (rnd.Next(2) * 2 - 1) : MathF.Sign(who.V.X); if (Position.X + to * 90 * Px > Right || Position.X + to * 90 * Px < Left) to = -to; Walk(Position.X + to * 110 * Px, 300); Say("МИМО", 1.4f); return; }
        if (what.StartsWith("hit"))
        {
            snowSide = who.V.X >= 0 ? 1 : -1; hitFrom = new(snowSide, 0); b.Bump(1.4f); b.Tilt(-30, snowSide * 60); b.Whip(-snowSide * 160, 90); if (Asleep) { Wake(); return; } if (busy || scene is RoverScene.Together or RoverScene.Bring or RoverScene.Delivery or RoverScene.Chest or RoverScene.Offer or RoverScene.Take) return; EndScene(); Begin(RoverScene.Snowed); return;
        }
        if (what == "throw" && !busy && scene is null or RoverScene.Snowed) { EndScene(); Begin(RoverScene.Throw); }
    }
    private void Snowed()
    {   // calm as ever: it closes its lights, tips the snow off and says a word about it
        float tip = In(.75f, 1.5f, .25f); b.Face = -snowSide * 34; b.LookAt = You; if (at < .55f) { b.Open = .12f; b.Smile = 0; } b.Pitch = -5 * tip; b.Heave = 1.1f * tip * MathF.Sin(at * 26); if (At(SnowPlay.Shaken)) { b.Bump(-2); b.Whip(0, 160); } if (At(1.35f)) Say((flavour % 6) switch { 0 => "ОСАДКИ", 1 => "ПОНЯТНО", 2 => "СНЕГ. УЧТУ", 3 => "БОДРИТ", 4 => "ЗИМА", _ => "ЗАПИШУ" }, 1.6f); if (at > 1.7f) b.Smile = .6f; Slow(1.7f);
    }
    private void Throwing()
    {   // no hands: the box throws
        const float T = SnowPlay.Swing; b.Face = (snowAt.X >= Position.X ? 1 : -1) * 74; b.TurnPace = 200; b.LookAt = You; b.BayLight = 1.2f; b.Lid = at is > .55f and < 1.95f ? 1 : 0; b.LidSpeed = 16; if (at is > .8f and < T) b.Heave = -3 * In(.8f, T, .12f); if (At(T)) { b.Bump(-3.2f); b.Whip(0, 200); } if (At(.15f)) Say("ОТВЕТ", 1.1f); if (At(T + .5f)) Say((flavour % 3) switch { 0 => "1:1", 1 => "ДОСТАВЛЕНО", _ => "МИР" }, 1.3f); if (at > T + .4f) b.Smile = .7f;
    }
}

using System.Numerics;
namespace Dvadtsatka;

/// <summary>Development, "--parade file": Navigator on the desktop shows everything he can do, one after another, and says on his glass what comes.</summary>
internal sealed partial class NavBrain
{
    internal static bool Parade; private int turnNo = -1; private float turnLeft = 1.5f, turnAt; private string turnClip = "";
    private static readonly (string Name, string Clip, float Long)[] Raw = [("ОЖИДАНИЕ", "calm", 3), ("РАЗГОВОР", "talk", 4.5f), ("ФАКЕЛ", "torch", 3), ("ПРОГУЛКА", "stroll", 3.4f), ("БРОСОК", "swing", 0), ("ДРУГОЙ РУКОЙ", "swingm", 0), ("ТОЛКАЕТ", "push", 3.2f), ("УДАР РУКОЙ", "jab", 0), ("ПРЯМОЙ", "cross", 0), ("ПОПАЛИ В ГРУДЬ", "hitchest", 0), ("ПОПАЛИ В ШЛЕМ", "hithead", 0), ("НАЧАЛО ЧАР", "spellin", 0), ("ЧАРЫ", "spell", 0), ("ПРИЦЕЛ", "shoot", 0), ("ПЛЫВЁТ", "swim", 3.6f), ("РАЗБЕГ", "leap", 0), ("ПОЛЁТ", "fly", 2.4f), ("ПРИЗЕМЛЕНИЕ", "land", 0), ("САДИТСЯ", "sit", 3), ("СИДЯ ГОВОРИТ", "sittalk", 3.4f), ("ЗА РУЛЁМ", "drive", 3)];
    private static readonly NavScene[] Rest = [NavScene.Wake, NavScene.Startle, NavScene.Dizzy, NavScene.Fell, NavScene.Cheer];
    private void March(float dt)
    {
        nextScene = wanderIn = 99; still = 0; if (Dragged || !standing || Attend || leapAt >= 0) return; turnAt += dt;
        if (turnClip.Length > 0) { if (turnAt < turnLeft) { var c = b.M.Clips[turnClip]; float k = Smooth(0, .3f, turnAt) * (1 - Smooth(turnLeft - .35f, turnLeft, turnAt)); b.Act = turnClip; b.ActTime = c.Loop ? turnAt : Math.Min(turnAt, c.Length); b.ActOn = k; b.ActLegs = k; b.Rooted = true; b.Face = 24 * k; b.LookShare = .35f; return; } turnClip = ""; turnLeft = turnAt + .5f; }
        if (scene is not null || fidget is not null || walking) { fidgetIn = 99; turnLeft = turnAt + .7f; return; } fidgetIn = 99; if (turnAt < turnLeft) return;
        turnNo++; turnAt = 0; turnLeft = .7f; int n = turnNo; var named = Book.Where(x => x.Name.Length > 0 && x.Scene != NavScene.Type).ToArray();
        if (n < 3) { float to = Position.X < (Area.L + Area.R) / 2 ? 1 : -1; Say(n switch { 0 => "ШАГОМ", 1 => "БЕГОМ", _ => "ИЗО ВСЕХ СИЛ" }, 2); Walk(Position.X + to * Math.Min(620 * Px, (Area.R - Area.L) * .55f), n switch { 0 => 70, 1 => 150, _ => 250 }); return; } n -= 3;
        if (n < Human_.Length) { fidget = (10 + n, 0, Human_[n].Long); return; } n -= Human_.Length;
        if (n < Raw.Length) { var r = Raw[n]; turnClip = r.Clip; turnLeft = r.Long > 0 ? r.Long : b.M.Clips[r.Clip].Length + .35f; Say(r.Name, turnLeft); return; } n -= Raw.Length;
        if (n == 0) { Say("ПРЫЖОК", 1.4f); standing = false; Velocity = new(0, -900 * Px); return; } n--;
        if (n < named.Length) { Demo(named[n].Scene); return; } n -= named.Length; if (n < Rest.Length) { Demo(Rest[n]); return; } n -= Rest.Length; if (n < 5) { fidget = (n is 0 ? 0 : n + 2, 0, 3.2f); return; } turnNo = -1;
    }
}

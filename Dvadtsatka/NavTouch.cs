using System.Numerics;
namespace Dvadtsatka;

/// <summary>
/// The parts of Navigator are solid: after the pose is made, arms, hands, fingers and the head are turned out of whatever they went into, by the smallest turn that does it.
/// The turn is remembered and goes back softly, so an arm slides along the helmet instead of jumping.
/// </summary>
internal sealed partial class NavBody
{
    private readonly Dictionary<int, float[]> seats = []; private readonly Quaternion[,] heldAt = new Quaternion[2, 3], goalNow = new Quaternion[2, 3], goalWas = new Quaternion[2, 3]; private bool met; private readonly float[] rub = new float[2]; internal static float Ease = 3, Gap = .7f; private Quaternion nodded = Quaternion.Identity; private int[][] limb = []; /* upper arm, forearm, hand, fingers of each side */
    internal static bool Solid = true; internal int Turns; internal double Spent; private const float Seat = 1.1f;
    private Vector3 Put(int part, Vector3 rest) => place[part] + Vector3.Transform(rest - M.At[part], turn[part]);
    private float[] SeatOf(int a, int b) { if (seats.TryGetValue(a * 64 + b, out var r)) return r; var s = M.Solid_!; return seats[a * 64 + b] = [.. s.Of[a]!.Skin.Select(p => Math.Max(0, -NavSolid.Depth(s.Of[b]!, p)) + Socket(M, a, b, p))]; }
    /// <summary>Close to a joint the parts sit in one another by design, no turn can part them.</summary>
    internal static float Socket(NavModel m, int a, int b, Vector3 p) { int j = m.Parent[a] == b ? a : m.Parent[b] == a ? b : -1; if (j < 0) return 0; float r = Vector3.Distance(p, m.At[j]); return 2.2f * Math.Clamp((6.5f - r) / 2, 0, 1); }
    /// <summary>The deepest place of part a in part b, counted beyond what lies in it at rest; the way out is in the space of the body.</summary>
    private bool Touch(int a, int b, int points, float free, out Vector3 at, out Vector3 way, out float deep)
    {
        at = way = default; deep = 0; var pa = M.Solid_!.Of[a]; var pb = M.Solid_.Of[b]; if (pa is null || pb is null) return false; if (Vector3.Distance(Put(a, pa.Mid), Put(b, pb.Mid)) > pa.Reach + pb.Reach) return false;
        var back_ = Quaternion.Conjugate(turn[b]); var q = Quaternion.Normalize(back_ * turn[a]); var o = M.At[b] + Vector3.Transform(place[a] - place[b], back_); var rows = Matrix4x4.CreateFromQuaternion(q); var c = M.At[a]; var seat = SeatOf(a, b); int n = Math.Min(points, pa.Skin.Length); float sum = 0; Vector3 mid = default, dir = default; for (int i = 0; i < n; i++) { var x = o + Vector3.TransformNormal(pa.Skin[i] - c, rows); float d = -NavSolid.Depth(pb, x) - seat[i] - free; if (d <= 0) continue; deep = Math.Max(deep, d); d *= d; sum += d; mid += x * d; dir += NavSolid.Out(pb, x) * d; } // everything that is inside has a say, so the way out turns smoothly
        if (sum <= 0) return false; float l = dir.Length(); if (l < sum * .05f) return false; way = Vector3.Transform(dir / l, turn[b]); at = Put(b, mid / sum); return true;
    }
    private void Lead(int s) { foreach (int i in limb[s]) if (i != arm[s, 0]) { int p = M.Parent[i]; place[i] = place[p] + Vector3.Transform(M.At[i] - M.At[p], turn[p]); } }
    private void TurnArm(int s, int from_, Vector3 w) { float a = w.Length(); if (a < 1e-5f) return; TurnArm(s, from_, Quaternion.CreateFromAxisAngle(w / a, Math.Min(a, .4f))); }
    private void TurnArm(int s, int from_, Quaternion q) { foreach (int i in limb[s]) if (from_ == 0 || i != arm[s, 0] && (from_ == 1 || i != arm[s, 1])) turn[i] = Quaternion.Normalize(q * turn[i]); Lead(s); }
    private static float Angle(Quaternion a, Quaternion b) => 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(a, b)))); /// <summary>Gives a joint of the arm its turn, the rest of the arm follows stiffly.</summary>
    private void Bend_(int s, int j, Quaternion to) => TurnArm(s, j, Quaternion.Normalize(to * Quaternion.Conjugate(turn[arm[s, j]])));
    /// <summary>Turns shoulder and elbow so that a point of the arm goes its way.</summary>
    private void Shove(int s, Vector3 at, Vector3 way, float by, bool shoulder, bool elbow)
    {
        var j1 = shoulder ? Vector3.Cross(at - place[arm[s, 0]], way) : default; var j2 = elbow ? Vector3.Cross(at - place[arm[s, 1]], way) : default; float sum = j1.LengthSquared() + j2.LengthSquared() + 6; var w1 = j1 * (by / sum); var w2 = j2 * (by / sum); if (shoulder) TurnArm(s, 0, w1); if (elbow) TurnArm(s, 1, w2);
    }
    /// <summary>Turns the wrist so that a point of the hand goes its way.</summary>
    private void Flex(int s, Vector3 at, Vector3 way, float by) { var j = Vector3.Cross(at - place[arm[s, 2]], way); TurnArm(s, 2, j * (by / (j.LengthSquared() + 2))); }
    /// <summary>A hand on its way goes round the helmet and the body: there must be room for the thick forearm behind it.</summary>
    private Vector3 Around(Vector3 to)
    {
        if (!Solid || M.Solid_ is null) return to; for (int n = 0; n < 2; n++) foreach (var (part, room) in new[] { (head, 5f), (body, 3.6f) })
        {
            var p = M.Solid_.Of[part]!; var back_ = Quaternion.Conjugate(turn[part]); var x = M.At[part] + Vector3.Transform(to - place[part], back_); float d = NavSolid.Depth(p, x); if (d >= room) continue; to += Vector3.Transform(NavSolid.Out(p, x), turn[part]) * (room - d);
        }
        return to;
    }
    /// <summary>The boots stand beside one another and the body does not sit on them. Before the ankles are aimed at the boots.</summary>
    private void Stand()
    {
        if (!Solid || M.Solid_ is null) return; for (int n = 0; n < 4; n++) { if (!Touch(boot[0], boot[1], 420, -.6f, out _, out var way, out float deep)) { if (!Touch(boot[1], boot[0], 420, -.6f, out _, out way, out deep)) break; way = -way; } way.Z = 0; if (MathF.Abs(way.X) < .3f) way = Vector3.UnitX; way = Vector3.Normalize(way); if (way.X < 0) way = -way; place[boot[0]] += way * (deep / 2 + .05f); place[boot[1]] -= way * (deep / 2 + .05f); }
        for (int n = 0; n < 6; n++) { bool any = false; for (int s = 0; s < 2; s++) if (Touch(boot[s], body, 420, .1f, out _, out var way, out float deep)) { any = true; place[body].Z += deep * .8f + .05f; } if (!any) break; }
        // the short legs have no knees: he settles until the ankles rest in the boots, and the boots go a little apart
        for (int n = 0; n < 4; n++)
        {
            float most = 0; for (int s = 0; s < 2; s++)
            {
                int a = ankle[s], b = boot[s]; var local = turn[a]; place[a] = place[body] + Vector3.Transform(M.At[a] - M.At[body], turn[body]); turn[a] = Quaternion.Normalize(turn[body] * local); var to = place[b] - place[a]; to.Z = Math.Min(to.Z, -3); turn[a] = Quaternion.Normalize(Between(Vector3.Transform(M.At[b] - M.At[a], turn[a]), to) * turn[a]);
                if (Touch(a, b, 164, .9f, out _, out var way, out float deep)) most = Math.Max(most, deep / Math.Max(.5f, MathF.Abs(way.Z))); turn[a] = local;
            }
            if (most < .05f) break; most = Math.Min(most, 3); place[body].Z += most * .85f; if (n == 0) for (int s = 0; s < 2; s++) place[boot[s]] += Vector3.Transform(new Vector3((s == 0 ? 1 : -1) * Math.Min(1.8f, most * .6f), 0, 0), Quaternion.Identity);
        }
    }
    private void Apart(float dt)
    {
        if (!Solid || M.Solid_ is null) return; if (limb.Length == 0) { limb = [.. Enumerable.Range(0, 2).Select(s => new[] { arm[s, 0], arm[s, 1], arm[s, 2] }.Concat(Enumerable.Range(0, 4).SelectMany(f => new[] { finger[s, f, 0], finger[s, f, 1] })).ToArray())]; }
        long begun = System.Diagnostics.Stopwatch.GetTimestamp(); Turns = 0; float keep = MathF.Exp(-dt * 7);
        // ---- the head on its collar
        { var want = turn[head]; var q = Quaternion.Slerp(Quaternion.Identity, nodded, keep); void Nod(Quaternion r) { turn[head] = Quaternion.Normalize(r * turn[head]); foreach (int i in new[] { aerial, eye[0], eye[1] }) { turn[i] = Quaternion.Normalize(r * turn[i]); place[i] = place[head] + Vector3.Transform(M.At[i] - M.At[head], turn[head]); } } Nod(q); for (int n = 0; n < 8; n++) { if (Touch(body, head, 420, Seat, out var at, out var way, out float deep)) way = -way; else if (!Touch(head, body, 420, Seat, out at, out way, out deep)) break; Turns++; var j = Vector3.Cross(at - place[head], way); float l = j.Length(); if (l < .5f) break; Nod(Quaternion.CreateFromAxisAngle(j / l, Math.Min(.25f, deep / l))); } var now = Quaternion.Normalize(turn[head] * Quaternion.Conjugate(want)); if (now.W < 0) now = -now; float far = Angle(nodded, now); if (met && far > 6 * dt) { now = Quaternion.Slerp(nodded, now, 6 * dt / far); turn[head] = want; Nod(now); } nodded = now; }
        // ---- the arms
        for (int s = 0; s < 2; s++) for (int f = 0; f < 4; f++) for (int n = 0; n < 4; n++)
        {
            int a = finger[s, f, 1], b = finger[s, f, 0]; bool all = Touch(a, arm[s, 2], 40, .2f, out var at, out var way, out float deep); if (!all) for (int g = 0; g < f && !all; g++) all = Touch(a, finger[s, g, 1], 40, .1f, out at, out way, out deep) || Touch(a, finger[s, g, 0], 40, .1f, out at, out way, out deep); if (!all) break;
            var j = Vector3.Cross(at - place[b], way); float l = j.LengthSquared() + .5f; var q = j * (deep + .05f) / l; float r = q.Length(); if (r < 1e-4f) break; var turn_ = Quaternion.CreateFromAxisAngle(q / r, Math.Min(r, .4f)); turn[b] = Quaternion.Normalize(turn_ * turn[b]); turn[a] = Quaternion.Normalize(turn_ * turn[a]); place[a] = place[b] + Vector3.Transform(M.At[a] - M.At[b], turn[b]);
        }
        // where the arms were is where they go on from: they follow the pose as fast as it moves and catch up softly, so nothing jumps from one side of the body to the other
        for (int s = 0; s < 2; s++)
        {
            var up_ = Quaternion.Conjugate(turn[body]); for (int j = 0; j < 3; j++)
            {
                int i = arm[s, j]; var want = Quaternion.Normalize(j == 0 ? up_ * turn[i] : Quaternion.Conjugate(turn[arm[s, j - 1]]) * turn[i]); goalWas[s, j] = goalNow[s, j]; goalNow[s, j] = want;
            }
            for (int j = 0; j < 3; j++) { var want = goalNow[s, j]; if (!met) { heldAt[s, j] = want; continue; } float off_ = Angle(heldAt[s, j], want), own_ = Angle(goalWas[s, j], want); if (off_ < 1e-4f) { heldAt[s, j] = want; continue; } float step = own_ * (1 - .5f * rub[s]) + Math.Min((9 - 5 * rub[s]) * dt, off_ * (1 - MathF.Exp(-dt * (11 + (Ease - 11) * rub[s])))); heldAt[s, j] = Quaternion.Slerp(heldAt[s, j], want, Math.Min(1, step / off_)); }
            Bend_(s, 0, Quaternion.Normalize(turn[body] * heldAt[s, 0])); Bend_(s, 1, Quaternion.Normalize(turn[arm[s, 0]] * heldAt[s, 1])); Bend_(s, 2, Quaternion.Normalize(turn[arm[s, 1]] * heldAt[s, 2]));
        }
        met = true; bool hit0 = false, hit1 = false;
        for (int n = 0; n < 20; n++)
        {
            bool any = false, was = false; for (int s = 0; s < 2; s++)
            {
                int o = 1 - s; was = any; any = false; foreach (int a in limb[s])
                {
                    bool up = a == arm[s, 0], fore = a == arm[s, 1], small = !up && !fore && a != arm[s, 2]; int pts = up ? 420 : fore ? 300 : small ? 24 : 120;
                    if (Touch(a, body, pts, up ? Seat : 0, out var at, out var way, out float deep)) { any = true; Shove(s, at, way, deep * Gap + .03f, true, !up); } if (Touch(a, head, pts, 0, out at, out way, out deep)) { any = true; Shove(s, at, way, deep * Gap + .03f, true, !up); }
                    if (!up && Touch(a, arm[s, 0], pts, fore ? Seat : 0, out at, out way, out deep)) { any = true; Shove(s, at, way, deep * Gap + .03f, false, true); } if (up && Touch(a, arm[s, 1], 260, Seat, out at, out way, out deep)) { any = true; Shove(s, at, -way, deep * Gap + .03f, false, true); }
                    if (!up && !fore && Touch(a, arm[s, 1], pts, small ? 0 : Seat, out at, out way, out deep)) { any = true; Flex(s, at, way, deep * Gap + .03f); }
                    if (!up) for (int l = 0; l < 2; l++) { if (Touch(a, boot[l], pts, 0, out at, out way, out deep)) { any = true; Shove(s, at, way, deep * Gap + .03f, true, true); } if (Touch(a, ankle[l], pts, 0, out at, out way, out deep)) { any = true; Shove(s, at, way, deep * Gap + .03f, true, true); } }
                    if (!up) foreach (int b in limb[o]) { if (M.Solid_!.Of[b] is null || small && b != arm[o, 0] && b != arm[o, 1] && b != arm[o, 2] && s == 1) continue; if (!Touch(a, b, pts, 0, out at, out way, out deep)) continue; any = true; Shove(s, at, way, deep / 2 * Gap + .03f, true, true); Shove(o, at, -way, deep / 2 * Gap + .03f, true, b != arm[o, 0]); }
                }
                if (any) { if (s == 0) hit0 = true; else hit1 = true; } any |= was;
            }
            if (!any) break; Turns++;
        }
        rub[0] += ((hit0 ? 1 : 0) - rub[0]) * (1 - MathF.Exp(-dt * 20)); rub[1] += ((hit1 ? 1 : 0) - rub[1]) * (1 - MathF.Exp(-dt * 20));
        for (int s = 0; s < 2; s++) { heldAt[s, 0] = Quaternion.Normalize(Quaternion.Conjugate(turn[body]) * turn[arm[s, 0]]); for (int j = 1; j < 3; j++) heldAt[s, j] = Quaternion.Normalize(Quaternion.Conjugate(turn[arm[s, j - 1]]) * turn[arm[s, j]]); } Spent = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds;
    }
}

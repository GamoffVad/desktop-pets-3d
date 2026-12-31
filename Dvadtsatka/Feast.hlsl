// The New Year story: snow, a tree, fire in the sky. Everything is counted in centimetres of the rover (x right, y away from the viewer, z up), tracks of the sparks in metres.
cbuffer Frame : register(b0)
{
    float4 Size; /* w, h, 1/w, 1/h */ float4 Cam; /* x of the middle, y of the front edge of the snow, pixels in a cm, time */ float4 Look; /* sin, cos of the view, cm in front of the pets, 0 behind them 1 before them */
    float4 Snow; /* how thick it falls, when it began, when it ends, height of the drift */ float4 Tree; /* place, folded 0..1 */ float4 Tree2; /* size, lean, snow on it, how far up it is lit */ float4 Tree3; /* star, twinkle, part of the garland that hangs, lamps burn at all */
    float4 Sky; /* colour of the burst that lights the scene, 0 */ float4 SkyAt; /* where it is, w: veil of the night */ float4 Wide; /* half width of the drift, scale of the screen, first row where something may be, middle of the drift */ float4 Blob[8]; /* who stands in the snow: x, y, half width, depth */ float4 Bulb[5]; float4 Cut; /* the near edge of the box: what is below it is hidden */ float4 Cast[8]; /* the shadow of the one who stands there: from this height, up to that, how dark, 0 */ float4 Night; float4 Step[16]; /* soles and wheels: x, y, half width, how firmly */ float4 Crowd; /* how many of them, the line where the pets stand */ float4 Grow; /* how much wider and higher the tree has become, 0..1 of the way, its star */ /* Night: how far the tree stands open, share of the lamps, paper on the snow, 0 */
};
struct Vert { float3 P; float3 N; float4 T; float2 UV; }; struct Inst { float4 A, B, C; /* rows: where x, y, z come from */ float4 E; /* own light, see-through, kind, 0 */ }; struct Card { float3 P; float Branch; float3 D; float Wide; float Seed; float A[9], B[9]; /* light at both ends, counted in Houdini: sky, key lamp, rim lamp, star, five colours of the garland */ }; struct Spark { float Birth, Life, Size, Seed; };
StructuredBuffer<Vert> Verts : register(t0); StructuredBuffer<Inst> Insts : register(t1); struct Branch { float3 P; float Az, El, L, U, V; }; StructuredBuffer<Branch> Branches : register(t2); StructuredBuffer<Card> Cards : register(t3); struct Lump { float3 P; float Branch, Size, Turn, Seed, Z; float A[9]; float3 Rest; }; StructuredBuffer<Lump> Lumps : register(t4); StructuredBuffer<float4> Lamps : register(t5); StructuredBuffer<Spark> Sparks : register(t6); Buffer<float4> Keys : register(t7);
Texture2D BC : register(t8); Texture2D NT : register(t9); Texture2D ORM : register(t10); Texture2D Pic : register(t11); Texture2D Ground : register(t12); Texture2D Src : register(t13); Texture2D Halo : register(t14); Texture2D Halo2 : register(t15); StructuredBuffer<float4> Carpet : register(t16); Texture2D PicN : register(t17); Texture2D GroundN : register(t18);
SamplerState Smp : register(s0); SamplerState Lin : register(s1);
cbuffer Own : register(b1) { float4 F0, F1, F2, F3, F4, F5, F6; }; cbuffer Many : register(b2) { float4 M0[64], M1[64], M2[64]; };
static const float PI = 3.14159265, LAMPS = 190;

float4 Clip(float2 px, float d) { return float4(px.x * Size.z * 2 - 1, 1 - px.y * Size.w * 2, d, 1); }
float2 Px(float3 p) { return float2(Cam.x + p.x * Cam.z, Cam.y - (p.z * Look.y + (p.y + Look.z) * Look.x) * Cam.z); }
float4 Project(float3 p) { return Clip(Px(p), saturate(.5 + (p.y * Look.y - p.z * Look.x) / 1600)); }
float Hash1(float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); } float Hash(float2 p) { uint2 q = asuint(int2(round(p))); uint n = q.x * 1597334677u ^ q.y * 3812015801u; n = (n ^ (n >> 15)) * 2246822519u; n ^= n >> 13; n *= 3266489917u; n ^= n >> 16; return (n >> 8) / 16777216.0; } /* whole numbers: the same on every card */ float HashF(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }

// the same photo studio as round the pets
float Lamp(float3 d, float3 to, float half_, float a) { float c = saturate(dot(d, to)); float e = lerp(half_, .0, a * .55); float w = lerp(.035, .62, a); return smoothstep(e - w, e + w * .35, c) * lerp(1, .42, a); }
float3 Studio(float3 d, float a)
{
    float3 c = lerp(float3(.050, .060, .075), float3(.38, .43, .50), smoothstep(-.7 - a, 1.1, d.z)); c += float3(6.2, 5.1, 3.9) * Lamp(d, normalize(float3(-.62, -.62, .66)), .955, a);
    c += float3(1.5, 2.4, 3.6) * Lamp(d, normalize(float3(.86, .42, .38)), .93, a); c += float3(1.5, 1.45, 1.4) * Lamp(d, normalize(float3(.55, -.80, .12)), .97, a); return c;
}
float3 Sun(float3 N, float3 V, float3 L, float3 c, float3 base, float3 F0_, float a, float metal)
{
    float3 H = normalize(V + L); float nl = saturate(dot(N, L)), nv = max(dot(N, V), .02), nh = saturate(dot(N, H)), vh = saturate(dot(V, H)); float a2 = a * a * a * a; float d = nh * nh * (a2 - 1) + 1; float D = a2 / max(PI * d * d, 1e-5); float k = (a + 1) * (a + 1) / 8; float G = 1 / ((nl * (1 - k) + k) * (nv * (1 - k) + k) * 4);
    float3 F = F0_ + (1 - F0_) * pow(1 - vh, 5); return ((1 - F) * (1 - metal) * base / PI + min(D * G, 40) * F) * nl * c;
}
static const float3 Key = float3(-.51, -.575, .64);
float Day() { return (1 - .50 * SkyAt.w) * (1 - .34 * Tree2.w * Tree3.w); } /* the studio is dimmed while the sky is on fire */
float3 Burst(float3 p, float3 N, float wrap) { float3 d = SkyAt.xyz - p; float l = length(d); return Sky.rgb * saturate((dot(N, d / l) + wrap) / (1 + wrap)) * 26000 / (l * l + 26000); }
/// all lamps of one colour together
float3 Bunch(float g[5]) { return Bulb[0].rgb * Bulb[0].w * g[0] + Bulb[1].rgb * Bulb[1].w * g[1] + Bulb[2].rgb * Bulb[2].w * g[2] + Bulb[3].rgb * Bulb[3].w * g[3] + Bulb[4].rgb * Bulb[4].w * g[4]; }
float3 Mean() { return Bulb[0].rgb * Bulb[0].w * .5 + (Bulb[1].rgb * Bulb[1].w + Bulb[2].rgb * Bulb[2].w + Bulb[3].rgb * Bulb[3].w + Bulb[4].rgb * Bulb[4].w) * .125; }
/// light of the garland on things beside the tree
float3 Glow(float3 p, float3 N) { float3 c = Tree.xyz + float3(0, -14 * Grow.x, 44 * Grow.y); float3 d = c - p; float l2 = dot(d, d); return Mean() * Tree2.w * Tree3.w * saturate(dot(N, d / sqrt(l2)) * .7 + .3) * 1300 / (l2 + 600); }
float LitAt(float z) { return Tree3.w * saturate((Tree2.w * 1.16 - z / 116 + .02) * 9); }
/// every lamp of the garland by itself: what falls on this place (a) and what is mirrored in it (b)
void Near(float3 W, float3 N, float3 R, float rough, out float3 a, out float3 b)
{
    a = 0; b = 0; if (Tree2.w * Tree3.w < .004) return; float w = lerp(.0012, .22, rough * rough);
    // Keep every lamp on the garland. For small reflections on toys, the
    // compatibility path samples fewer neighbours and preserves their mean energy.
    uint stride = Night.w == 1 ? 6 : 2;
    [loop] for (uint i = 0; i < (uint)LAMPS; i += stride) { float4 l = Lamps[i]; float3 d = Tree.xyz + l.xyz * Tree2.x * Grow.xxy - W; float l2 = dot(d, d); if (l2 > 2600) continue; float r = sqrt(l2) + .01; d /= r; float3 c = Bulb[(uint)l.w].rgb * Bulb[(uint)l.w].w * LitAt(l.z) * (.5 * stride); a += c * saturate(dot(d, N) * .8 + .2) * 26 / (l2 + 9); float size = 1.0 / (l2 + 1), m = 1 - saturate(dot(R, d)); b += c * exp(-m / (w + size)) * (size / (w + size) * 3.2 + .10) * 1.5; }
}
/// what a shiny thing sees round itself: the studio above, white ground below, the lit tree beside it
float3 Around(float3 W, float3 d, float a)
{
    float3 c = Studio(d, a) * lerp(1, .55, SkyAt.w); float down = smoothstep(.10 + a * .5, -.25 - a * .5, d.z); float3 snow = float3(.62, .70, .86) * Day() * .9 + Mean() * Tree2.w * Tree3.w * .5 + Sky.rgb * .35; c = lerp(c, snow, down * saturate(Snow.w * .2) * .85);
    float3 t = Tree.xyz + float3(0, 0, 55 * Grow.y) - W; float n2 = dot(t, t) / (Grow.x * Grow.y); float hid = saturate(dot(normalize(t), d) * 1.6 - .5) * Night.x * saturate(1 - n2 / 9000); c = lerp(c, float3(.012, .026, .018) + Mean() * Tree2.w * Tree3.w * .06, hid * .9); return c;
}
/// the shadows of those who stand here fall to the right and away from us; the farther from the feet the softer
float Shadow(float3 p)
{
    float s = 1; [unroll] for (int i = 0; i < 8; ++i) { if (Cast[i].z <= 0) continue; float2 d = float2(.797, .898), q = p.xy - Blob[i].xy; float k = clamp(dot(q, d) / dot(d, d), Cast[i].x, Cast[i].y); float r = length((q - d * k) * float2(1, 1.25)), e = 2.5 + .17 * k; s *= 1 - Cast[i].z * smoothstep(Blob[i].z + e, Blob[i].z * .82 - e, r) * saturate(1.15 - k / 170); } return s;
}
struct Floor { float Sky, Key, Rim, Star; float3 G; };
Floor OnFloor(float2 p)   // the light on the snow round the tree, counted in Houdini
{
    if (Night.x <= 0) { Floor unlit; unlit.Sky = unlit.Key = unlit.Rim = 1; unlit.Star = 0; unlit.G = 0; return unlit; }
    float2 u = clamp(((p - Tree.xy) / Grow.x - float2(-100, -34)) / float2(200, 90), 0, 1) * float2(80, 36); float2 i = min(floor(u), float2(79, 35)), f = u - i; uint at = (uint)(i.y * 81 + i.x); float4 v[3]; [unroll] for (int k = 0; k < 3; ++k) { uint o = at + k * 2997; v[k] = lerp(lerp(Carpet[o], Carpet[o + 1], f.x), lerp(Carpet[o + 81], Carpet[o + 82], f.x), f.y); }
    float g[5] = { v[1].x, v[1].y, v[1].z, v[1].w, v[2].x }; Floor r; float2 e = (p - Tree.xy) / Grow.x / float2(100, 80); float in_ = Night.x * smoothstep(1, .7, length(e)); r.Sky = lerp(1, v[0].x, in_); r.Key = lerp(1, v[0].y, in_); r.Rim = lerp(1, v[0].z, in_); r.Star = v[0].w * in_; r.G = Bunch(g) * Tree2.w * Tree3.w * Night.x; return r;
}

// ---------------------------------------------------------------- things
struct IOut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD1; nointerpolation float4 E : TEXCOORD2; float3 O : TEXCOORD3; };
IOut VSItem(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    Vert i = Verts[v]; Inst m = Insts[n + (uint)F0.x]; IOut o; if (m.E.z == 1 && m.E.x > 0) { float3 round_ = normalize(i.P); i.P = lerp(i.P, round_ * 5.1, .62 * m.E.x); i.N = normalize(lerp(i.N, round_, .5 * m.E.x)); } /* rolled for long it gets round */ float4 p = float4(i.P, 1); o.W = float3(dot(m.A, p), dot(m.B, p), dot(m.C, p)); o.N = float3(dot(m.A.xyz, i.N), dot(m.B.xyz, i.N), dot(m.C.xyz, i.N)); o.T = float4(dot(m.A.xyz, i.T.xyz), dot(m.B.xyz, i.T.xyz), dot(m.C.xyz, i.T.xyz), i.T.w); o.UV = float2(i.UV.x, 1 - i.UV.y); o.E = m.E; o.O = i.P; o.Pos = Project(o.W); return o;
}
float3 Shade(float3 W, float3 N, float3 base, float a, float metal, float ao, float clear)
{
    float3 V = float3(0, -Look.y, Look.x), F = lerp(.04, base, metal), R = reflect(-V, N), c = 0; float nv = saturate(dot(N, V)), day = Day(); float under = saturate(N.z * .5 + .75);
    c += Sun(N, V, Key, float3(3.9, 3.25, 2.55) * day, base, F, a, metal) * lerp(.45, 1, ao) + Sun(N, V, normalize(float3(.86, .55, .45)), float3(1.5, 2.5, 3.9) * day, base, F, a, metal);
    float3 Fr = F + (max(1 - a, F) - F) * pow(1 - nv, 5), near, spark; Near(W, N, R, a, near, spark); c += base * (1 - metal) * Around(W, N, 1) * ao * under * .85 + Around(W, R, a) * Fr * ao; c += base * (1 - metal * .6) * (Burst(W, N, .35) + Glow(W, N) + near) + spark * Fr * 1.6;
    float3 to = normalize(SkyAt.xyz - W); if (any(Sky.rgb)) c += Sky.rgb * Fr * pow(saturate(dot(R, to)), lerp(90, 3, a)) * 3.5; if (clear > 0) { /* a coat of lacquer or glass over it: sharp mirrored lamps */ float f = (.045 + .955 * pow(1 - nv, 5)) * clear; Near(W, N, R, .05, near, spark); c = c * (1 - f) + (Around(W, R, .05) + spark * 2.5 + Sky.rgb * pow(saturate(dot(R, to)), 140) * 6) * f; }
    return c;
}
float3 White(float3 W, float3 N, float rough, float ao, float3 albedo, float key, float3 lamps) /* snow: light goes in and comes out again beside, shadows are blue */
{
    float w = saturate((dot(N, Key) + .16) / 1.16), day = Day(); float3 c = albedo * (float3(1.95, 1.72, 1.42) * w * w * key + lerp(float3(.10, .17, .33), float3(.42, .56, .84), saturate(N.z * .5 + .5)) * lerp(.22, 1, ao) * .56 + float3(.16, .28, .42) * pow(saturate(dot(N, normalize(float3(.86, .55, .45)))), 1.5) * ao) * day;
    c += albedo * float3(.07, .125, .25) * (1 - day) * 1.7 * lerp(.3, 1, ao) * saturate(N.z * .6 + .5); /* the blue of the night */
    return c + albedo * (Burst(W, N, .6) * 1.1 + lamps * float3(.92, .96, 1.12));
}
float Glitter(float3 p, float3 N, float t) { float2 q = float2(p.x + p.z * .4, p.y * 1.4 + p.z) * 1.15; float2 c = floor(q); float h = Hash(c), a = frac(h * 91.7 + t * (.05 + .05 * h)); float2 f = frac(q) - .5; return step(.90, h) * smoothstep(.10, .0, abs(a - .5)) * smoothstep(.42, .1, length(f)); }
void Box(float2 px, float in_) { if (in_ > .5 && Cut.w > 0 && dot(Cut.xy, px) + Cut.z < 0) discard; }
static const float3 Glass[8] = { float3(.93, .045, .06), float3(1.0, .60, .13), float3(.93, .95, 1.0), float3(.05, .20, .92), float3(.04, .58, .20), float3(.48, .10, .78), float3(1.0, .42, .30), float3(.05, .62, .72) };
/// what a ball of silvered glass sees, sharply: lamps of the studio, the snow to the horizon with the shadow of the tree and the light of the garland, the needles behind it, the three pets, the star, the fire in the sky
float3 Mirror(float3 W, float3 R)
{
    float lit = Tree2.w * Tree3.w, day = Day(); float3 c = Studio(R, .03) * lerp(1, .5, SkyAt.w) * (.55 + .45 * day);
    if (R.z < 0) { float t = max(W.z - 6, 1) / max(-R.z, .004); float3 p = W + R * t; float2 e = p.xy - Tree.xy; float r = length(e) / (54 * Grow.x); float3 snow = float3(.74, .84, 1.02) * day * lerp(.30, 1, smoothstep(.35, 1.3, r)) + Mean() * lit * 1.1 / (1 + r * r * .8) + Sky.rgb * .5; snow *= .86 + .28 * Noise(p.xy * .11); c = lerp(c, lerp(snow, float3(.20, .25, .36) * day, saturate(t / 900)), smoothstep(0, .05, -R.z) * saturate(Snow.w * .3)); }
    { float3 q = Tree.xyz + float3(0, 0, W.z - Tree.z + 6) - W; q.z *= .4; float hid = smoothstep(.18, .52, dot(normalize(q), R)) * Night.x; float n = Noise(float2(atan2(R.x, R.y) * 13, R.z * 17) + W.xz * .3); c = lerp(c, (float3(.012, .040, .020) * (.4 + 1.5 * n) * (.5 + day)) + Mean() * lit * .10 * n, hid); }
    [unroll] for (int k = 0; k < 3; ++k)
    {   // rover, Navigator, robot: a rounded body each, enough for a picture of a few pixels
        if (Cast[k].y <= Cast[k].x) continue; float3 r = float3(Blob[k].z * .92, Blob[k].z * .8, (Cast[k].y - Cast[k].x) * .5), o = (W - float3(Blob[k].xy, 4 + (Cast[k].x + Cast[k].y) * .5)) / r, d = R / r; float A = dot(d, d), B = dot(o, d), D = B * B - A * (dot(o, o) - 1); if (B >= 0 || D <= 0) continue; float3 N = o + d * (-B - sqrt(D)) / A; float soft = saturate(D / A * 5);
        float3 body = k == 0 ? (N.z > .25 || N.x * -Tree.x > .1 ? float3(.80, .82, .85) : float3(.05, .055, .07)) : k == 1 ? lerp(float3(.36, .19, .09), float3(.75, .72, .66), step(.1, N.z)) : lerp(float3(.82, .85, .90), float3(.03, .05, .08), step(abs(N.z - .15), .30) * step(N.y, 0)); N = normalize(N / r); float3 s = body * (.28 + 1.5 * saturate(dot(N, Key)) * day + Mean() * lit * .5 * saturate(.6 - N.x * sign(Blob[k].x - Tree.x)));
        if (k == 2) s += float3(.10, 1.3, 1.9) * step(abs(N.z - .15), .12) * step(N.y, -.5); c = lerp(c, s, soft);
    }
    float3 star = normalize(Tree.xyz + float3(0, -6, 124 * Grow.y) - W), fire = normalize(SkyAt.xyz - W); c += float3(3.6, 2.2, .8) * Grow.w * pow(saturate(dot(R, star)), 220) + Sky.rgb * (pow(saturate(dot(R, fire)), 90) * 9 + pow(saturate(dot(R, fire)), 9) * .8); return c;
}
float4 GlassShade(IOut i)
{   // E.x: colour + 16 * finish; the metal cap begins at z = .98, where the glass ends
    float3 Ng = normalize(i.N), N = Ng, V = float3(0, -Look.y, Look.x), a, b; uint kind = (uint)(i.E.x + .5), fin = kind / 16; float3 tint = Glass[kind % 8]; float rough = .03, frost = 0; if (dot(N, V) < 0) N = -N;
    if (i.O.z > .97) { tint = float3(1.0, .72, .28); rough = .16; N = normalize(N + float3(sin(atan2(i.O.y, i.O.x) * 22) * .25, 0, 0)); }
    else if (fin == 1) { float band = abs(frac(i.O.z * 1.9 + .25) - .5), wave = sin(atan2(i.O.y, i.O.x) * 12) * .045; float g = smoothstep(.115, .085, abs(band - .25 + wave)); tint = lerp(tint, float3(1.0, .66, .20), g); rough = lerp(rough, .34, g); }
    else if (fin == 2) { float2 u = float2(atan2(i.O.y, i.O.x) * 6, i.O.z * 7); frost = smoothstep(-.05, .75, i.O.z + (Noise(u) - .5) * .9) * .9; }
    float3 R = reflect(-V, N); float nv = saturate(dot(N, V)), f = pow(1 - nv, 5); Near(i.W, N, R, rough, a, b); float under = .62 + .38 * saturate(.7 - Ng.z * .5 + (Ng.y < 0 ? .3 : 0));
    float3 see = Mirror(i.W, R) + b * 2.6; if (rough > .1) see = lerp(see, Around(i.W, R, rough), saturate(rough * 3)); float3 c = see * lerp(tint, 1, f * .7) * .92 + tint * (a * .10 + Glow(i.W, N) * .06); /* silver behind coloured glass */
    c += (Studio(R, .02) * .5 + b) * (.04 + .5 * f); c *= under; if (i.E.z > 7.5) { float w = Hash(floor(N.xz * 23) + floor(Cam.w * 2.5)); c = c * (.75 + .5 * w) + tint * step(.93, w) * (1.2 + 2.5 * Tree2.w * Tree3.w); } /* cut glass: now one face flashes, now another */
    if (frost > 0) { float g = saturate(frost); c = lerp(c, White(i.W, normalize(N + float3(0, 0, .3)), .8, .9, .95, .8, a * .6), g * .85) + Glitter(i.O * 9, N, Cam.w) * g * 2; } float m = max(c.r, max(c.g, c.b)); return float4(c * min(1, 3.0 / max(m, .01)), 1) * i.E.y;
}
static const float3 Taste[10] = { float3(.90, .82, .70), float3(.90, .40, .46), float3(.070, .026, .013), float3(.56, .010, .022), float3(1, .72, .30), float3(.9, .9, .9), float3(.93, .90, .84), float3(.02, .018, .016), float3(.46, .62, .80), float3(.92, .20, .30) };
static const float3 Pearl[4] = { float3(.95, .72, .16), float3(.20, .62, .86), float3(.93, .90, .86), float3(.48, .30, .80) };
/// the birthday cake: cream, glaze, berries, gold and wax; UV.x tells which. E.x: how strongly its candles burn
float4 Sweet(IOut i)
{
    float3 N = normalize(i.N), V = float3(0, -Look.y, Look.x); int m = (int)(i.UV.x + .5); float3 base = Taste[m], o = i.O; float rough = .55, metal = 0, clear = .06, soft = .45, ao = 1, a = atan2(o.y, o.x);
    if (m <= 1) { float g = Noise(float2(a * 26, o.z * 5)), g2 = Noise(float2(a * 70, o.z * 13)); N = normalize(N + float3((g - .5) * .14, 0, (g2 - .5) * .16)); base *= .94 + .10 * g; }
    if (m == 2) { rough = .20; clear = .85; soft = 0; base *= .8 + .5 * Noise(float2(a * 9, o.z)); }
    if (m == 3) { rough = .24; clear = .9; soft = .5; }
    if (m == 4) { rough = .20; metal = 1; clear = 0; soft = 0; }
    if (m == 5) { base = Pearl[(uint)(saturate(1 - i.UV.y) * 3.99)]; rough = .22; clear = .8; soft = .2; }
    if (m == 6) { float s = abs(frac(a / 6.2832 + o.z * .21) - .5); base = lerp(base, float3(.90, .16, .30), smoothstep(.27, .24, s)); rough = .36; clear = .25; soft = .8; }
    if (m == 7) { rough = .9; soft = 0; clear = 0; }
    if (m == 8) { rough = .10; clear = .9; soft = .1; }
    if (m == 9) { float s = Noise(o.xz * 7); base = lerp(base, float3(1, .62, .22), smoothstep(.70, .74, s)); rough = .30; clear = .6; soft = .8; }
    if (m <= 5) { ao = lerp(.55, 1, smoothstep(11, 15, o.z)); if (o.z > 25.4 && length(o.xy) > 14) ao *= lerp(.62, 1, smoothstep(14.4, 20.5, length(o.xy))); }
    float nv = saturate(dot(N, V)); float3 c = Shade(i.W, N, base, rough, metal, ao, clear) + base * soft * (.10 + .16 * (1 - nv)) * Day() * ao;
    if (i.E.x > 0) { float3 flame = float3(2.6, 1.30, .46) * i.E.x;
        if (m == 6 || m == 9) { float top = m == 6 ? 8.9 : 12.6; c += base * flame * (.25 + 1.6 * exp((o.z - top) * .42)); }
        else if (m == 7) c += flame * smoothstep(.5, 1.0, Noise(float2(Cam.w * 3, o.z)) * .4 + .8) * step(8.8, o.z) * .8;
        else { float3 d = float3(0, 0, 55) - o; float l2 = dot(d, d); d /= sqrt(l2); float3 h = normalize(d + V); c += (base * (saturate(dot(d, N) * .75 + .25)) + (metal > 0 ? base : .10) * pow(saturate(dot(h, N)), lerp(120, 12, rough)) * 1.6) * flame * 620 / (l2 + 260) * ao; } }
    float l = max(c.r, max(c.g, c.b)); return float4(c * min(1, 2.4 / max(l, .01)), 1) * i.E.y;
}
static const float3 Rubber[6] = { float3(.92, .09, .10), float3(.98, .55, .05), float3(.05, .56, .74), float3(.50, .16, .80), float3(.96, .24, .48), float3(.10, .40, .92) };
/// a balloon: thin rubber, light goes through it at the edge; E.x is the colour
float4 Latex(IOut i)
{
    float3 N = normalize(i.N), V = float3(0, -Look.y, Look.x); if (i.UV.x > 11.5) return float4(float3(.72, .70, .74) * Day(), 1) * i.E.y; float3 base = Rubber[(uint)(i.E.x + .5) % 6]; float nv = saturate(abs(dot(N, V))), rim = pow(1 - nv, 1.7);
    float3 c = Shade(i.W, N, base * .75, .09, 0, 1, 1) + base * (.20 + .75 * rim) * lerp(.55, 1, Day()) + base * Sky.rgb * .5; if (i.UV.x > 10.5) c *= .6; float3 R = reflect(-V, N), w = normalize(float3(-.42, -.62, .66)); c += .9 * smoothstep(.955, .985, dot(R, w)) * Day(); 
    float l = max(c.r, max(c.g, c.b)); return float4(c * min(1, 2.0 / max(l, .01)), 1) * i.E.y * lerp(.90, 1, rim);
}
float4 PSItem(IOut i) : SV_Target
{
    Box(i.Pos.xy, i.E.w);
    float3 Ng = normalize(i.N), base = BC.Sample(Smp, i.UV).rgb, orm = ORM.Sample(Smp, i.UV).rgb, n = NT.Sample(Smp, i.UV).xyz * 2 - 1; n.y = -n.y; float3 T = normalize(i.T.xyz - Ng * dot(Ng, i.T.xyz)), B = cross(Ng, T) * i.T.w, N = normalize(T * n.x + B * n.y + Ng * n.z); int k = (int)(i.E.z + .5); float al = i.E.y; if (k == 9) return Sweet(i); if (k == 10) return Latex(i); if (k >= 7) return GlassShade(i);
    if (k == 1) { float big = saturate(i.E.x); float2 u = float2(i.O.x + i.O.y, i.O.z) * lerp(.06, .15, big); float3 s = Ground.Sample(Smp, u).rgb; float4 g4 = GroundN.Sample(Smp, u); N = normalize(lerp(N + Ng * .8, normalize(i.O) * .001 + N * .55 + Ng * .9, big) + float3(g4.x * 2 - 1, 0, 1 - g4.y * 2) * .55 * big); return float4(White(i.W, N, .8, orm.r, lerp(.84, 1, s), 1, Glow(i.W, N) * 1.1) + Glitter(i.O * 1.5, N, Cam.w) * 1.6, 1) * al; } // snow
    if (k == 2) { float2 u = float2(atan2(i.O.y, i.O.x) / PI * 1.0, i.O.z * .05); base = Pic.Sample(Smp, u).rgb; float4 r = PicN.Sample(Smp, u); r.xy = r.xy * 2 - 1; float3 side = normalize(cross(float3(0, 0, 1), Ng)); N = normalize(Ng * r.z + side * r.x * 1.3 - float3(0, 0, 1) * r.y * 1.3); return float4(Shade(i.W, N, base, .82, 0, saturate(r.a * 1.4) * .55, 0), 1) * al; } // bark
    if (k == 4) { float a = atan2(i.O.x, i.O.z), y = -i.O.y; float ring = Noise(float2(y * 34, a * 1.3 + 5)), fine = Noise(float2(y * 90, a * 5)); base = lerp(float3(.80, .20, .025), float3(.95, .36, .05), ring) * lerp(.72, 1.05, fine) * lerp(.75, 1, smoothstep(0, .12, y)); base = lerp(base, float3(.30, .10, .03), step(.80, ring) * step(.5, fine) * .7); N = normalize(Ng + float3(0, (ring - .5) * .35, 0)); return float4(Shade(i.W, N, base, .50, 0, 1, .10), 1) * al; } // the carrot
    if (k == 5) { float g = Noise(i.O.xy * 5 + i.O.z * 3); return float4(Shade(i.W, normalize(Ng + (g - .5) * .25), float3(.020, .021, .025) * (1 + g), lerp(.28, .62, g), 0, 1, .12), 1) * al; } // coal
    if (k == 6) { float g = Noise(float2(i.O.x * 60, i.O.y * 190 + i.O.z * 150)), up = saturate(Ng.z * 1.6 - .55 + (Noise(i.O.xz * 24) - .5) * .8); base = lerp(float3(.085, .050, .030), float3(.23, .15, .095), g); return float4(lerp(Shade(i.W, normalize(Ng + (g - .5) * .5), base, .85, 0, 1, 0), White(i.W, Ng, .8, 1, .95, 1, 0), smoothstep(.3, .6, up)), 1) * al; } // a dry branch, snow on top of it
    float3 c = Shade(i.W, N, base, clamp(orm.g, .05, 1), orm.b, orm.r, k == 0 ? saturate(1.15 - orm.g * 1.6) : 0); if (k == 3) { float f = saturate(-N.y * .6 + .5); c += float3(2.6, 1.45, .42) * i.E.x * (.30 + f) * (base + .18) * (1 + 1.4 * step(.93, Hash(floor(i.O.xz * 1.4 + floor(Cam.w * 6))))); } else c += base * i.E.x; return float4(c * min(1, 1.74 / max(max(c.r, max(c.g, c.b)), .01)), 1) * al; /* a body never shines through its edge: the light round it is painted apart */
}

// ---------------------------------------------------------------- the tree: the branches lie along the trunk while it is folded
float3 Turn(float3 v, float3 ax, float a) { float s = sin(a), c = cos(a); return v * c + cross(ax, v) * s + ax * dot(ax, v) * (1 - c); }
float3 Fold(float3 v, Branch b) { if (b.El > 1.4) return v; float3 ax = float3(-sin(b.Az), cos(b.Az), 0); float up = (1.42 - b.El) * Tree.w; return Turn(v, -ax, up) * lerp(1, .82, Tree.w); }
float3 Spin(float3 p, float a) { float s = sin(a), c = cos(a); return float3(p.x * c - p.y * s, p.x * s + p.y * c, p.z); }
float3 Stand(float3 p) { p *= Tree2.x * Grow.xxy; float s = sin(Tree2.y), c = cos(Tree2.y); return Tree.xyz + float3(p.x * c + p.z * s, p.y, p.z * c - p.x * s); }
struct TOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; float3 W : TEXCOORD1; float3 N : NORMAL; float3 L : COLOR0; float4 X : COLOR1; /* sky, key, rim, star */ float3 D : TANGENT; nointerpolation float Seed : TEXCOORD2; };
TOut VSTwig(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    static const float2 Q[6] = { float2(0, -1), float2(1, -1), float2(0, 1), float2(0, 1), float2(1, -1), float2(1, 1) }; uint own = (uint)F0.w, layer = n < own ? 0 : 1; n -= layer * own; Card c = Cards[n / 2]; Branch b = Branches[(uint)c.Branch]; float2 q = Q[v]; float3 d = normalize(c.D), a = normalize(cross(d, float3(.13, .21, .97))), e = cross(a, d); float t = c.Seed * 1.2 + (n & 1) * PI / 2 + .35; float3 s = a * cos(t) + e * sin(t);
    float sway = sin(Cam.w * 1.3 + c.Branch) * .006 * length(c.P + c.D); float3 l = c.P + c.D * q.x * 1.06 - d * .3 + s * q.y * c.Wide * .5 * lerp(1, .6, Tree.w); l.z += sway; TOut o; if (layer && ((uint)c.Branch % 2 || Grow.z < .02 || b.El > 1.4)) { o = (TOut)0; o.Pos = float4(2, 2, 2, 1); return o; } float turn_ = layer ? .31 : 0, out1 = layer ? .97 * (.35 + .65 * Grow.z) : 1; float3 at = b.P + Fold(l, b) * out1 + float3(0, 0, layer * 2.6); o.W = Stand(Spin(at, turn_)); o.Pos = Project(o.W); o.UV = float2(.012 + q.x * .976, .5 + q.y * .5);
    float3 out_ = normalize(float3(b.P.xy + l.xy, 9)); o.N = normalize(Fold(cross(d, s), b)); if (o.N.y > 0) o.N = -o.N; o.N = normalize(o.N * .75 + out_ * .65 + float3(0, -.12, .1)); float h = LitAt(b.P.z + l.z); float g[5]; [unroll] for (int i = 0; i < 5; ++i) g[i] = lerp(c.A[4 + i], c.B[4 + i], q.x);
    o.L = Bunch(g) * h * step(.98, Tree3.z); o.X = lerp(float4(c.A[0], c.A[1], c.A[2], c.A[3]), float4(c.B[0], c.B[1], c.B[2], c.B[3]), q.x); o.X = lerp(o.X, float4(.45, .7, .7, 0), Tree.w); o.D = Fold(d, b); if (layer) { o.D = Spin(o.D, turn_); o.N = Spin(o.N, turn_); o.X.xy *= .9; } o.Seed = c.Seed; return o;
}
struct Cov { float4 C : SV_Target; uint M : SV_Coverage; };
Cov PSTwig(TOut i)
{
    Box(i.Pos.xy, F0.y);
    float4 t = Pic.Sample(Smp, i.UV); float w = max(fwidth(i.UV.x) * 1024, 1), a = saturate(t.a * (1 + .18 * log2(w)) * 1.25 - .06); float dither = HashF(floor(i.Pos.xy) + floor(i.Seed * 97)); uint m = (uint)floor(a * Night.w + dither * .98); Cov o; o.M = (1u << m) - 1u; if (m == 0) discard;
    float3 V = float3(0, -Look.y, Look.x), D = normalize(i.D), Ng = normalize(i.N), S = normalize(cross(Ng, D)); float4 r = PicN.Sample(Smp, i.UV); r.xy = r.xy * 2 - 1; float3 N = normalize(Ng * max(r.z, .35) + D * r.x * 1.1 - S * r.y * 1.1); float deep = saturate(r.a * 2 - .45);
    // Deep green needles with cooler shadows and slightly lighter new growth.
    // These are linear albedo values. Snow, glass ornaments and bulbs have their own materials.
    float3 base = max(t.rgb, 0) * float3(.105, .285, .36) * lerp(.72, 1.21, frac(i.Seed * 7.3));
    base *= lerp(1, float3(1.21, 1.18, .94), smoothstep(.55, 1, i.UV.x) * .6);
    float sky = i.X.x * i.X.x * lerp(.45, 1.1, deep), key = i.X.y * lerp(.55, 1.1, deep), day = Day();
    float3 Kc = float3(3.9, 3.25, 2.55) * day, Rl = normalize(float3(.86, .55, .45)), Rc = float3(1.5, 2.5, 3.9) * day; float3 c = Sun(N, V, Key, Kc * 1.55 * key, base, .021, .60, 0) + base * Kc * key * .12 + base * Studio(N, 1) * .70 * sky;
    c += base * Rc * i.X.z * (.10 + .55 * pow(saturate(dot(N, Rl)), 2)); c += base * float3(.95, 1.17, .92) * (Kc * .22 * i.X.y * pow(saturate(dot(-V, Key) * .5 + .5), 2) + Rc * .85 * i.X.z * pow(saturate(dot(-V, Rl)), 1.5)); /* light that comes through the needles */
    c += base * Burst(i.W, N, .5) * (.25 + i.X.x) * 1.5; float3 g = i.L * lerp(.6, 1.35, deep); c += (base * 21 + .012) * g + base * float3(2.6, 1.7, .7) * min(i.X.w, 2.5) * F0.z * .9;
    float snow = Tree2.z * smoothstep(.80, 1.05, N.z * .5 + .5 + .30 * Noise(i.W.xz * .6)) * .30 * smoothstep(.55, .95, i.X.x); c = lerp(c, White(i.W, normalize(N + float3(0, -.2, .9)), .8, i.X.x, .92, i.X.y, g * 7), snow); o.C = float4(c, 1); return o;
}
struct LOut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; float3 L : COLOR0; float A : TEXCOORD1; float2 X : TEXCOORD2; };
LOut VSLump(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    Vert i = Verts[v]; Lump m = Lumps[n]; Branch b = Branches[(uint)m.Branch]; float g = saturate(Tree2.z * 1.5 - m.Seed * .5);
    if (g < .02 || m.A[0] + .25 * m.Seed <= .45) { LOut empty = (LOut)0; empty.Pos = float4(2, 2, 2, 1); return empty; }
    float s = sin(m.Turn), c = cos(m.Turn); float3 q = float3(i.P.x * c - i.P.y * s, i.P.x * s + i.P.y * c, i.P.z), k = float3(1.20, 1.05, .66) * m.Size * (.30 + .50 * g) * smoothstep(.45, .75, m.A[0] + .25 * m.Seed) * step(.02, g); LOut o; float3 l = m.P + q * k + float3(0, 0, k.z * .4); o.W = Stand(b.P + Fold(l, b)); o.Pos = Project(o.W); o.N = normalize(float3(i.N.x * c - i.N.y * s, i.N.x * s + i.N.y * c, i.N.z) / float3(1.55, 1.25, .62)); float r = length(b.P.xy + l.xy); o.A = saturate(r / 30 + .15); float h = LitAt(b.P.z + l.z); float e[5]; [unroll] for (int j = 0; j < 5; ++j) e[j] = m.A[4 + j]; o.L = Bunch(e) * h * (4 + 7 * saturate(.5 - o.N.z)); o.X = float2(lerp(m.A[0], .7, Tree.w), lerp(m.A[1], .8, Tree.w)); return o;
}
float4 PSLump(LOut i) : SV_Target { float3 N = normalize(i.N), n = GroundN.Sample(Smp, i.W.xz * .07).xyz * 2 - 1; N = normalize(N + float3(n.x, 0, -n.y) * .5); return float4(White(i.W, N, .8, i.X.x * saturate(N.z * .5 + .75), .95, i.X.y, i.L) + Glitter(i.W * 1.4, N, Cam.w) * .8, 1); }

// wire, bulbs and the light round them
float3 LampAt(uint i) { float4 l = Lamps[i % (uint)LAMPS]; return Stand(i < (uint)LAMPS ? l.xyz : Spin(l.xyz * float3(.96, .96, 1), 2.1) + float3(0, 0, 3.1)); } /* the second garland, warm white, wakes up as the tree grows */
struct WOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float4 C : COLOR0; };
WOut VSWire(uint v : SV_VertexID, uint n : SV_InstanceID) { float s = (v >> 1) / 6.0; float3 a = LampAt(n), b = LampAt(n + 1); float3 m = (a + b) / 2; float2 r = normalize(m.xy - Tree.xy); float3 c = lerp(a, b, s); c.z -= 5 * s * (1 - s) * 2.2; c.xy += r * 6 * s * (1 - s) * 1.6; float2 p = Px(c), d = normalize(Px(b) - Px(a) + 1e-4); p += float2(-d.y, d.x) * ((v & 1) - .5) * max(.8, .28 * Cam.z); WOut o; o.UV = float2(v & 1, s); o.C = float4(.02, .05, .03, step((n + 1) / (LAMPS - 1), Tree3.z)); o.Pos = Project(c); o.Pos.xy = Clip(p, 0).xy; if (o.C.a < .5) o.Pos = float4(2, 2, 2, 1); return o; }
float4 PSWire(WOut i) : SV_Target { return float4(i.C.rgb, 1); }
WOut VSBulb(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    float2 q = float2(v & 1, v >> 1) * 2 - 1; float4 l = Lamps[n % (uint)LAMPS]; float3 w = LampAt(n); bool more = n >= (uint)LAMPS; uint k = more ? 0 : (uint)l.w; float on = LitAt(l.z) * Bulb[k].w * (.82 + .18 * sin(Cam.w * (5 + 3 * Hash1(n)) + n)) * (more ? Grow.z * (.30 + .9 * step(.45, Hash(float2(n, floor(Cam.w * 1.7 + Hash1(n) * 9))))) : 1); float r = F0.x > .5 ? (1.6 + 5.2 * on) * F0.y * (.75 + .5 * Hash1(n * 1.7)) : more ? .72 * Grow.z : 1.08; float2 p = Px(w) + q * r * Cam.z; WOut o; o.Pos = Project(w + float3(0, -2.2, 0)); o.Pos.xy = Clip(p, 0).xy; o.UV = q; o.C = float4(Bulb[k].rgb, on); if (!more && n / LAMPS > Tree3.z || more && Grow.z < .02 || F0.x > .5 && on < .02) o.Pos = float4(2, 2, 2, 1); return o;
}
float4 PSBulb(WOut i) : SV_Target
{
    float r = length(i.UV); if (F0.x > .5) { float g = exp(-r * r * 5.5) - .004; return float4(i.C.rgb * max(g, 0) * i.C.a * F0.z, 0); }
    if (r > 1) discard; float3 N = float3(i.UV.x, -sqrt(saturate(1 - r * r)), -i.UV.y); float3 b = i.C.rgb * .16 + .01, c = b * (1.2 + 2.2 * saturate(dot(N, Key))) + pow(saturate(dot(N, normalize(Key + float3(0, -1, 0)))), 60) * 1.5; c += (i.C.rgb * 2.2 + (i.C.rgb * .6 + 2.6) * saturate(1.05 - r * 1.15)) * i.C.a; return float4(c, 1);
}

// ---------------------------------------------------------------- the drift
static const float FAR = 30; /* so many centimetres behind the pets the snow ends */
float Drift(float2 at)
{   // first specks where the wind lays it, then they join, then it heaps up; the far edge goes back slowly, so the snow rises from the feet
    float2 p = at + float2(Crowd.z, 0); float g = Snow.w, n = Noise(p * float2(.021, .05) + 7) * .62 + Noise(p * float2(.058, .09) + 31) * .28 + Noise(p * .17) * .10, wide = Noise(float2(p.x * .013 + 3, 5.5)), lip = Noise(float2(p.x * .047 + 11, 2.5)) * .65 + Noise(float2(p.x * .13, 8.5)) * .35, ripple = Noise(p * float2(.22, .75) + 17) - .5; p = at;
    float side = saturate((Wide.x - abs(p.x - Wide.w) + (n - .5) * min(60, Wide.x * .3)) / min(95, Wide.x * .72)); side = side * side * (3 - 2 * side) * smoothstep(0, 34, Wide.x - abs(p.x - Wide.w)); float hill = (p.x - Wide.w) / (Wide.x * .52), heap = Wide.x < 100 ? .5 + 1.1 * exp(-hill * hill) : .50 + 2.1 * wide * wide; /* a little heap or a long drift */ float far = lerp(3, FAR, saturate(g / 5)) + (lip - .5) * 13, back = saturate((far - p.y) / 22), fr = saturate((p.y + Look.z + 1) / 10), front = sqrt(saturate(fr * (2 - fr))), keep = .15 + .85 * saturate((p.y + Look.z) / 8); back = back * back * (3 - 2 * back);
    float cover = saturate(g * .95 + .35 - 1.7 * (1 - n) - (1 - side) * (1.5 + .25 * g)); cover = cover * cover * (3 - 2 * cover); float h = g * side * (.4 + .6 * front) * back * cover * (.30 + 1.05 * n) * heap; h += cover * min(g, 4) * .055 * ripple * side * back; /* ripples of the wind */
    [unroll] for (int i = 0; i < 8; ++i) { float2 d = (p - Blob[i].xy) / max(Blob[i].z, 1); float r2 = dot(d, d * float2(1, 7)), rimDistance = sqrt(r2) - 1.35; h += keep * cover * side * g * Blob[i].w * (.50 * exp(-rimDistance * rimDistance * 7) - .60 * exp(-r2 * 1.3)); } float low = 0, rim = 0; [loop] for (int j = 0; j < (int)Crowd.x; ++j) { float2 d = (p - Step[j].xy) / Step[j].z; d.y *= .8; float r = length(d) + (n - .5) * .5; low = max(low, Step[j].w * smoothstep(1.30, .75, r)); rim = max(rim, Step[j].w * exp(-(r - 1.55) * (r - 1.55) * 9)); }
    h = h * (1 - .72 * low) + rim * (1 - low) * cover * sqrt(side) * min(.24 * g, 1.7) * keep; return max(h, 0);
}
struct GOut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; };
GOut VSDrift(uint v : SV_VertexID, uint piece : SV_InstanceID)
{
    uint2 a = uint2(v % 261, v / 261); float2 y = Look.w > .5 ? float2(-Look.z, Crowd.y) : float2(Crowd.y - 5, FAR + 7); float2 p = float2(Wide.w + ((piece * 260 + a.x) / (260.0 * F0.x) * 2 - 1) * Wide.x, lerp(y.x, y.y, a.y / 18.0)); float h = Drift(p); GOut o; o.W = float3(p, h); if (Look.w > .5 && a.y == 0) o.W.z = -6; float e = 1.6; o.N = normalize(float3((h - Drift(p + float2(e, 0))) * 1.9, (h - Drift(p + float2(0, e))) * 1.5, e)); o.Pos = Project(o.W); return o;
}
float4 PSDrift(GOut i) : SV_Target
{
    float2 u = float2(i.W.x + Crowd.z, i.W.y * 1.6 + i.W.z * 1.3) * .018; float3 s = Ground.Sample(Smp, u).rgb, s2 = Ground.Sample(Smp, u * 3.7 + .3).rgb; float4 n1 = GroundN.Sample(Smp, u), n2 = GroundN.Sample(Smp, u * 3.7 + .3); float h = dot(s, .33) * .6 + dot(s2, .33) * .4; float2 t = (n1.xy * 2 - 1) * .75 + (n2.xy * 2 - 1) * .55; float3 N = normalize(i.N + float3(t.x, -t.y * .7, 0));
    float dark = 0; [unroll] for (int k = 0; k < 8; ++k) { float2 d = (i.W.xy - Blob[k].xy) / max(Blob[k].z * 1.12, 1); dark = max(dark, saturate(Blob[k].w) * exp(-dot(d, d * float2(1, 2.2)) * 1.1)); } [loop] for (int j = 0; j < (int)Crowd.x; ++j) { float2 d = (i.W.xy - Step[j].xy) / Step[j].z; d.y *= .8; float r = length(d - float2(.25, .1)); dark = max(dark, Step[j].w * .95 * smoothstep(1.65, .5, r)); } /* close to the feet it is dark */
    Floor f = OnFloor(i.W.xy); float key = Shadow(i.W) * f.Key, hollow = saturate(.55 + (n1.a * .6 + n2.a * .4 - .5) * 2.4 + .3); float3 g = f.G * 34 * saturate(.6 + .6 * N.z); float2 away = i.W.xy - Tree.xy; g += Mean() * Tree2.w * Tree3.w * .30 * exp(-dot(away, away) / (7200 * Grow.x * Grow.y)) * saturate(.55 - dot(N.xy, normalize(away + .01)) * .9);
    g += float3(2.6, 1.7, .7) * F0.z * min(f.Star, .6) * .5; float3 c = White(i.W, N, .8, (1 - .72 * dark) * f.Sky * hollow, lerp(.80, 1.0, saturate(h * 1.5 - .4)), key * (1 - .6 * dark), g) * lerp(1, float3(.60, .68, .84), dark * .7); float gl = Glitter(i.W, N, Cam.w); c += gl * (2.4 * key * Day() + g * 5 + Sky.rgb * 2) * (1 - dark);
    float thick = Drift(float2(i.W.x, Look.w > .5 ? max(i.W.y, -Look.z + 5) : i.W.y)); if (Look.w > .5) thick = max(thick, i.W.z); float a = smoothstep(.10, .62, thick + (h - .6) * .9) * saturate(thick * 5 - .2); return float4(c * a, a);
}

// ---------------------------------------------------------------- flakes in the air: every flake has its own way, computed from the time alone
struct FOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float4 A : TEXCOORD1; /* alpha, cell, size, softness */ };
FOut VSFlake(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    float id = n + (Look.w > .5 ? 7001 : 0); float h0 = Hash1(id), h1 = Hash1(id + .37), h2 = Hash1(id + .71), h3 = Hash1(id + 1.13), h4 = Hash1(id + 1.77); bool front = Look.w > .5; float big = pow(h0, front ? 2.0 : 2.6), k = Wide.y; float s = (front ? lerp(1.8, 9.5, big) : lerp(1.0, 5.4, big)) * k; float near0 = front && frac(h4 * 37.7) < .02 ? 1 : 0; if (near0 > 0) s = lerp(13, 24, h0) * k; float v_ = (30 + min(s / k, 14) * 15 + near0 * 90) * k * lerp(.72, 1.3, h1); float top = Wide.z - 20, span = max(1, Cam.y - top); float T = span / v_, ph = h2 * T, cyc = floor((Cam.w + ph) / T), age = Cam.w + ph - cyc * T, born = cyc * T - ph;
    float r = Hash1(id + cyc * 17.3 + 5), gust = sin(Cam.w * .23) + .55 * sin(Cam.w * .61 + 1.7) + .3 * sin(Cam.w * 1.37 + .4), wind = (20 * gust + 12) * k * lerp(.55, 1.35, saturate(s / k / 9)); float x = F0.z + (r * 1.16 - .08) * F0.w + (sin(age * (.7 + h3) + h1 * 6.3) * (6 + 14 * h4) + sin(age * 2.1 + h2 * 6.3 + s) * 3.5) * k + wind * (age / T - .5) * (1.4 - big * .6); float y = top + age * v_ + sin(age * 1.7 + h4 * 6) * 3 * k; bool on = born > Snow.y - 1.5 + 1.2 * h3 && born < Snow.z && n < Snow.x * F0.x;
    float2 q = float2(v & 1, v >> 1) * 2 - 1; float a = age * (.4 + 1.6 * h1) * (h2 > .5 ? 1 : -1) * (1 - .8 * near0) + h3 * 6, sq = lerp(1, .35 + .65 * abs(cos(age * (1 + h4) + h1 * 9)), .8 * (1 - near0)); float2 p = q * float2(1, sq) * s * .5 * 1.25; p = float2(p.x * cos(a) - p.y * sin(a), p.x * sin(a) + p.y * cos(a)); FOut o; o.Pos = Clip(float2(x, y) + p, .0); if (!on) o.Pos = float4(2, 2, 2, 1); o.UV = q; float land = saturate((Cam.y - (Look.z * Look.x + Snow.w * .6) * Cam.z * (front ? h4 * .9 : 1) - y) / (10 * k)); float near_ = 1; if (F0.y > .5) { near_ = 0; [unroll] for (int i = 0; i < 8; ++i) if (Blob[i].z > 0 && Blob[i].w <= 0) near_ = max(near_, smoothstep(1, .5, length((float2(x, y) - Blob[i].xy) * float2(1, .87)) / Blob[i].z)); if (near_ < .01) o.Pos = float4(2, 2, 2, 1); } o.A = float4(near_ * land * saturate(age * 2.5) * lerp(.75, 1, h4), floor(h3 * 9), s / k, h2); if (near0 > 0) o.A.x *= .24; return o;
}
float4 PSFlake(FOut i) : SV_Target
{
    float r = length(i.UV), cr = i.A.z > 5.6 && i.A.z < 12 && i.A.w > .45 ? 1 : 0; float soft = exp(-r * r * 3.2) - .04, a; if (i.A.z > 12) a = pow(saturate(1 - r * r), 2.2); /* close to the eye, out of focus */ else if (cr == 0 && i.A.z > 2.8)
    {   // a clump of crystals: uneven, with a loose edge
        float an = atan2(i.UV.y, i.UV.x), e = .62 + .13 * sin(an * 3 + i.A.w * 40) + .09 * sin(an * 5 + i.A.w * 91) + .06 * sin(an * 11 + i.A.w * 17); a = smoothstep(e + .26, e - .30, r) * (.62 + .38 * Noise(i.UV * 4.5 + i.A.w * 77)); } else if (cr > 0) { float2 u = (i.UV * .46 + .5 + float2(fmod(i.A.y, 3), floor(i.A.y / 3))) / 3; float f = Pic.Sample(Lin, u).r; a = saturate(f * 1.7 + soft * .20); } else a = saturate(soft * 1.5); a *= i.A.x; float3 c = lerp(float3(.72, .80, .95), float3(1.55, 1.6, 1.7), saturate(a * 1.3)) * Day() + Sky.rgb * .12; return float4(c * a, a * .96);
}

// ---------------------------------------------------------------- tracks counted in Houdini
float3 Track(uint row, float k) { float n = F3.z; k = clamp(k, 0, n - 1.001); uint i = (uint)k; float f = k - i; uint at = (uint)F3.w + row * (uint)n; float3 a = Keys[at + max((int)i - 1, 0)].xyz, b = Keys[at + i].xyz, c = Keys[at + min(i + 1, (uint)n - 1)].xyz, d = Keys[at + min(i + 2, (uint)n - 1)].xyz; return b + .5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a))); }
float2 Air(float3 p) { return F0.xy + float2(p.x + p.z * F5.x, -p.z - p.y * .06) * F0.z; }
struct POut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float4 C : COLOR0; nointerpolation float2 K : TEXCOORD1; };
POut VSFire(uint v : SV_VertexID, uint n : SV_InstanceID)
{   // F0: x, y, pixels in a metre, time; F1: first colour, how it ends; F2: second colour, seconds of the trail; F3: first spark, count, keys, first key; F4: keys in a second, size, brightness, shutter; F5: slant, gold of the trail
    static const float SEG = 13; Spark s = Sparks[(uint)F3.x + n]; float age = F0.w - s.Birth, life = max(s.Life, .01), u = age / life; POut o; o.UV = 0; o.C = 0; o.K = 0; o.Pos = float4(2, 2, 2, 1); if (F6.x != 0 && Track(n, F0.w * F4.x).y * F6.x < 0) return o; float tail = max(F4.w, F2.w * (.55 + .9 * s.Seed)); if (F0.w < 0 || age < 0 || age > life + tail) return o;
    float k = (v >> 1) / SEG, back = min(tail, age) * k * k * .35 + min(tail, age) * k * .65; float t = F0.w - back, born = saturate((t - s.Birth) / life); float e = min(tail, age) / SEG * .5 + .002; float2 p = Air(Track(n, t * F4.x)), a = Air(Track(n, min(t + e, F0.w) * F4.x)), b = Air(Track(n, max(t - e, s.Birth) * F4.x)), d = a - b; float l = length(d); d = l > .02 ? d / l : float2(0, 1);
    float w = max(s.Size * F4.y * lerp(1, .42, k), .85 * Wide.y); float side = (v & 1) * 2.0 - 1; if (k == 0) p += d * w * .5; o.Pos = Clip(p + float2(-d.y, d.x) * side * w, 0); o.UV = float2(k, side);
    float3 head = lerp(F1.rgb, F2.rgb, smoothstep(.36, .64, born + (s.Seed - .5) * .25)); head = lerp(float3(3.6, 3.2, 2.6), head, saturate(born * 9)); float3 gold = float3(1.9, .95, .30), c = lerp(head, lerp(head, gold, F5.y), smoothstep(.04, .55, k)); c = lerp(c, float3(1.5, .5, .10), saturate((born - .70) * 3) * F1.w);
    float power = pow(saturate(1 - max(u, born)), .6) * (u > 1 ? 0 : 1); if (born > .55) power *= lerp(1, .15 + 1.25 * HashF(float2(floor(Cam.w * 26 + s.Seed * 40), n)), saturate((born - .55) * 3) * F1.w); float cool = exp(-back * 1.25 / max(tail, .05)) * (1 - k * k); power = (u > 1 ? pow(saturate(1 - born), .6) * saturate(1 - (age - life) / tail) : power); o.C = float4(c * power * cool * F4.z * (.6 + .8 * s.Seed), 1); return o;
}
float4 PSFire(POut i) : SV_Target { float y = abs(i.UV.y); float g = exp(-y * y * 3.6) - .027, core = exp(-y * y * 22); float m = max(i.C.r, max(i.C.g, i.C.b)); return float4((i.C.rgb * max(g, 0) + core * m * .35 * saturate(1 - i.UV.x * 2.2)) , 0); }
/// embers that a star has lost on its way: they hang, sink and glimmer
POut VSEmber(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    uint count = (uint)F3.y, id = n % count, k = n / count; Spark s = Sparks[(uint)F3.x + id]; float h = HashF(float2(id * 1.37, k * 3.1)), h2 = HashF(float2(id * 2.9 + 7, k * 1.7)), h3 = HashF(float2(id + 31, k * 5.3)); float at = s.Birth + (k + h) * F5.z, age = F0.w - at, life = lerp(.35, 1.25, h2 * h2) * F5.w; POut o; o.UV = 0; o.C = 0; o.K = 0; o.Pos = float4(2, 2, 2, 1); if (age < 0 || age > life || at > s.Birth + s.Life * .92) return o;
    float3 p = Track(id, at * F4.x), v0 = (Track(id, (at + .04) * F4.x) - p) / .04; float slow = (1 - exp(-age * 3.5)) / 3.5; p += v0 * .22 * slow + (float3(h, h2, h3) - .5) * float3(3, 3, 3) * slow; p.z -= 1.1 * age * age / (1 + .5 * age); float u = age / life, blink = HashF(float2(floor(Cam.w * 24 + h * 9), n)); float b = pow(1 - u, .8) * (.12 + 1.5 * blink * blink); float2 q = float2(v & 1, v >> 1) * 2 - 1; float w = max(F4.y * (.35 + .5 * h3), .8 * Wide.y);
    o.Pos = Clip(Air(p) + q * w, 0); o.UV = q; o.K = float2(1, 0); o.C = float4(lerp(float3(2.8, 2.1, 1.2), float3(1.8, .75, .18), saturate(u * 1.6)) * b * F4.z * .55, 1); return o;
}
float4 PSEmber(POut i) : SV_Target { float g = exp(-dot(i.UV, i.UV) * 3.6) - .027; return float4(i.C.rgb * max(g, 0), 0); }
/// powder: soft white grains that do not shine
POut VSPowder(uint v : SV_VertexID, uint n : SV_InstanceID) { Spark s = Sparks[(uint)F3.x + n]; float t = F0.w, u = (t - s.Birth) / max(s.Life, .01); POut o; o.UV = 0; o.C = 0; o.K = 0; o.Pos = float4(2, 2, 2, 1); if (u < 0 || u > 1) return o; float3 w = Track(n, t * F4.x); w.x *= F1.w; if (F6.x != 0 && w.y * F6.x < 0) return o; float2 p = Air(w), q = float2(v & 1, v >> 1) * 2 - 1; float r = s.Size * F4.y * (1 + 1.6 * u); r = max(r, .8 * Wide.y); o.Pos = Clip(p + q * r, 0); o.UV = q; o.C = float4(F1.rgb, F4.z * pow(1 - u, 1.4)); return o; }
float4 PSPowder(POut i) : SV_Target { float g = saturate(exp(-dot(i.UV, i.UV) * 3) * 1.15 - .06) * i.C.a; return float4(i.C.rgb * g * Day() + Sky.rgb * g * .15, g); }
struct COut { float4 Pos : SV_Position; float3 N : NORMAL; nointerpolation float4 C : COLOR0; float3 W : TEXCOORD0; nointerpolation float2 K : TEXCOORD1; /* foil, how blurred */ float2 UV : TEXCOORD2; };
static const float3 Tone[8] = { float3(.80, .035, .05), float3(.92, .50, .06), float3(.05, .20, .78), float3(.04, .46, .16), float3(.86, .12, .36), float3(.86, .86, .88), float3(.36, .10, .66), float3(.94, .62, .20) };
COut Flake(uint v, uint n, float3 at, float2 px, float unit, float a, float b, float2 size, float bend, float alpha, bool world)
{   // a small piece of paper, bent like a real one: a strip of four parts
    COut o; float x = (v >> 1) / 4.0 * 2 - 1, y = (v & 1) * 2.0 - 1; float th = x * bend; float3 l = float3(sin(th) / max(bend, .05) * size.x, y * size.y, (1 - cos(th)) / max(bend, .05) * size.x), m = float3(-sin(th), 0, cos(th)); float sa = sin(a), ca = cos(a), sb = sin(b), cb = cos(b);
    l = float3(l.x, l.y * ca - l.z * sa, l.y * sa + l.z * ca); m = float3(m.x, m.y * ca - m.z * sa, m.y * sa + m.z * ca); l = float3(l.x * cb - l.y * sb, l.x * sb + l.y * cb, l.z); m = float3(m.x * cb - m.y * sb, m.x * sb + m.y * cb, m.z); if (world) { o.W = at + l; o.Pos = Project(o.W); } else { o.W = at; o.Pos = Clip(px + float2(l.x, -l.z * Look.y - l.y * Look.x) * unit, 0); }
    o.N = m; o.C = float4(Tone[(uint)(Hash1(n * 3.1) * 7.99)], alpha); o.K = float2(Hash1(n * 5.3) > .45, 0); o.UV = float2(x, y); return o;
}
COut VSPaper(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    Spark s = Sparks[(uint)F3.x + n]; float t = F0.w, u = (t - s.Birth) / max(s.Life, .01); COut o = (COut)0; o.Pos = float4(2, 2, 2, 1); if (u < 0 || u > 1) return o; float3 w = Track(n, t * F4.x); float r = Hash1(s.Seed * 99), a = t * (6 + 10 * s.Seed) + s.Seed * 40 + sin(t * 3 + r * 9), b = t * (2 + 6 * r) + s.Seed * 13, near = Hash1(n * 7.7 + 3); float big = near > .94 ? 2.1 : lerp(.55, 1.05, near); float2 z = float2(lerp(.75, 1.25, r), lerp(.34, .62, Hash1(n * 2.3))) * s.Size * big;
    o = Flake(v, n, float3((Air(w) - Cam.xy) / Cam.z * float2(1, -1), 0).xzy, Air(w), F4.y, a, b, z, .5 + 1.1 * Hash1(n * 9.1), saturate((1 - u) * 5), false); o.K.y = near > .94 ? 1 : 0; return o;
}
/// pieces that lie on the snow
COut VSLitter(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    float h = Hash1(n * 1.31 + 5), g = Hash1(n * 2.17 + 9), front = Look.w; COut o = (COut)0; o.Pos = float4(2, 2, 2, 1); if (Hash1(n * 4.7) > Night.z) return o; float spot = h < .5 ? h * 2 : h * 2 - 1; float2 c = h < .42 ? float2(Tree.x * 1.15, 0) : h < .78 ? float2(-Tree.x * .75, 0) : float2(0, 0); float2 p = float2(c.x + (Hash1(n * 3.3) + Hash1(n * 6.1) + Hash1(n * 8.9) - 1.5) * 105, front > .5 ? lerp(-Look.z + 2, Crowd.y, g) : lerp(Crowd.y + 1, FAR - 4, g)); float z = Drift(p); if (z < .7) return o; float2 e = float2(1.5, 0); float a = (Hash1(n * 5.9) - .5) * 1.1 + .15, b = Hash1(n * 7.1) * 6.28;
    return Flake(v, n, float3(p, z + .25), 0, 1, a, b, float2(1.05, .58) * lerp(.7, 1.15, spot), .4 + .9 * g, 1, true);
}
float3 PaperLight(float3 W, float3 N, float3 b, bool foil, float shade)
{
    float3 V = float3(0, -Look.y, Look.x); if (dot(N, V) < 0) N = -N; float day = Day(), nl = dot(N, Key); if (foil) { float3 R = reflect(-V, N), F = b * 1.05; float gl = pow(saturate(dot(R, normalize(float3(-.62, -.62, .66)))), 24); return (Around(W, R, .16) * F * 1.25 + b * .10) * shade + gl * float3(6, 5, 4) * F * day + F * (Sky.rgb * 1.6 + Glow(W, N) * 2); }
    float through = saturate(-nl) * .45; return b * ((float3(3.9, 3.25, 2.55) * (saturate(nl) + through) * .34 * shade + Studio(N, 1) * .85) * day + Burst(W, N, .5) + Glow(W, N) * 1.3); /* thin paper lets light through */
}
float4 PSPaper(COut i, bool face : SV_IsFrontFace) : SV_Target { float3 c = PaperLight(i.W, normalize(i.N), i.C.rgb, i.K.x > .5, 1); float a = i.C.a; if (i.K.y > .5) { float2 e = 1 - abs(i.UV); a *= smoothstep(0, .8, min(e.x, e.y)) * .75; } return float4(min(c, 7), 1) * a; }
float4 PSLitter(COut i) : SV_Target { float sh = Shadow(i.W); Floor f = OnFloor(i.W.xy); return float4(min(PaperLight(i.W, normalize(i.N + float3(0, 0, .2)), i.C.rgb, i.K.x > .5, sh * lerp(.4, 1, f.Key)) + i.C.rgb * f.G * 26, 7), 1); }
/// serpentine: the middle line was counted in Houdini (F3: first point, points in a ribbon, keys, first key), the curls are wound round it here. F0: x to the side, shift now, time; F1: shift x, y, z; F2.w: way of the curl
struct ROut { float4 Pos : SV_Position; float3 N : NORMAL; float3 W : TEXCOORD0; nointerpolation float3 C : COLOR0; float2 UV : TEXCOORD1; };
float3 Line(uint first, float k) { uint n = (uint)F3.y; k = clamp(k, 0, n - 1.001); uint i = (uint)k; float f = k - i, t = F0.w * F4.x; float3 a = Track(first + (uint)max((int)i - 1, 0), t), b = Track(first + i, t), c = Track(first + i + 1, t), d = Track(first + min(i + 2, n - 1), t); float3 p = b + .5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a))); p = lerp(p, (a + b + c + d) * .25, .55); return float3(p.x * F0.x, p.y, p.z) * 100 + F1.xyz; }
ROut VSRibbon(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    float k = (v >> 1) / 230.0, m = (uint)F3.y - 1; uint first = n * (uint)F3.y; if (F1.w > .5) { ROut no = (ROut)0; no.Pos = float4(2, 2, 2, 1); if ((Track(first + 13, F2.y * F4.x).y * 100 + F1.y < 0) != (Look.w > .5)) return no; } float3 p = Line(first, k * m), q = Line(first, min(k + .012, 1) * m), o_ = Line(first, max(k - .012, 0) * m), d = normalize(q - o_ + float3(0, 0, 1e-3)); float3 s = normalize(cross(d, float3(.31, .84, .22))), u = cross(d, s); float open = smoothstep(.0, .7, F0.w), rest = smoothstep(2.2, 3.6, F0.w); float seed = Hash1(n * 3.7 + F2.w), turns = lerp(13, 19, seed), ph = k * turns * 2 * PI * (seed > .5 ? 1 : -1) + seed * 20 + F0.w * 1.7 * (1 - rest), r = lerp(1.0, lerp(1.7, 2.3, seed) * (.75 + .35 * sin(k * 9 + seed * 30)), open);
    float3 out_ = s * cos(ph) + u * sin(ph); ROut o; float3 w = p + out_ * r + d * ((v & 1) - .5) * 1.25; if (w.z < Snow.w * .9 + 3) { float g = Drift(w.xy) + .35; w.z = max(w.z, g + max(0, out_.z) * r * .35); } o.W = w; o.Pos = Project(w); o.N = out_; o.C = Tone[(uint)(Hash1(n * 5.1 + F2.w * 3) * 6.99)]; o.UV = float2((v & 1) * 2.0 - 1, k); return o;
}
float4 PSRibbon(ROut i) : SV_Target
{
    float3 N = normalize(i.N), V = float3(0, -Look.y, Look.x); bool inner = dot(N, V) < 0; float3 b = i.C * (inner ? .62 : 1); b = lerp(b, float3(.86, .84, .80), step(.78, abs(i.UV.x)) * .55); float3 a, c, M = inner ? -N : N; Near(i.W, M, reflect(-V, M), .45, a, c); Floor f = OnFloor(i.W.xy); float low = saturate(1 - i.W.z / 10); float3 l = PaperLight(i.W, N, b, false, lerp(1, Shadow(i.W) * f.Key, low)); return float4(min(l + b * a * 1.4 + c * .05 + b * f.G * 20 * low, 7), 1) * F2.x;
}

// ---------------------------------------------------------------- smoke, light, sparks of electricity
struct SOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float4 A : TEXCOORD1; nointerpolation float4 C : COLOR0; };
SOut VSPuff(uint v : SV_VertexID, uint n : SV_InstanceID) { float2 q = float2(v & 1, v >> 1) * 2 - 1, u_ = q; float a = M1[n].x; if (M1[n].w > 0) q.y *= M1[n].w; SOut o; o.Pos = Clip(M0[n].xy + float2(q.x * cos(a) - q.y * sin(a), q.x * sin(a) + q.y * cos(a)) * M0[n].z, 0); o.UV = u_ * .5 + .5; o.A = float4(M0[n].w, M1[n].y, a, 0); o.C = M2[n]; return o; }
float4 PSPuff(SOut i) : SV_Target { float f = clamp(i.A.x, 1, 14.99); int k = (int)f; float2 u0 = (i.UV * .984 + .008 + float2(k % 4, k / 4)) / 4; k = min(k + 1, 15); float2 u1 = (i.UV * .984 + .008 + float2(k % 4, k / 4)) / 4; float4 s = lerp(Pic.Sample(Lin, u0), Pic.Sample(Lin, u1), frac(f)); float2 e = i.UV * 2 - 1; float a = saturate(s.a * i.A.y) * smoothstep(1, .25, dot(e, e)); float up = lerp(s.r, max(s.g, s.b), .35); float3 c = float3(.20, .23, .30) * (.30 + up) * Day() + i.C.rgb * (.12 + 1.5 * up * up); return float4(c * a, a); }
/// a soft light: M0 place, radius, kind; M2 colour. Kinds of the lens: 1 a lamp out of focus, as the blades of the iris draw it, 2 a reflex between the glasses, 3 a streak
float Iris(float2 q) { return max(abs(q.x), max(abs(q.x * .5 + q.y * .866), abs(q.x * .5 - q.y * .866))); }
float4 PSSpot(SOut i) : SV_Target { float2 q = i.UV * 2 - 1; float r2 = dot(q, q);
    if (i.A.x > 2.5) { float s = pow(saturate(1 - abs(q.x)), 2.6) * exp(-q.y * q.y * 26); return float4(i.C.rgb * s, 0); }
    if (i.A.x > 1.5) { float3 r = Iris(q) * float3(1.07, 1.0, .94); float3 g = smoothstep(.93, .84, r) * (.22 + .78 * smoothstep(.45, .86, r)); return float4(i.C.rgb * g, 0); }
    if (i.A.x > .5) { float r = lerp(Iris(q), sqrt(r2), .45); float3 e = r * float3(1.03, 1.0, .97); float3 g = smoothstep(.93, .80, e) * (.62 + .38 * smoothstep(.40, .86, e)) * (.9 + .1 * Noise(q * 9)); return float4(i.C.rgb * g, 0); }
    float g = exp(-r2 * 7) - .0009; float star = i.A.y * (exp(-abs(q.x) * 26 - abs(q.y) * 4.5) + exp(-abs(q.y) * 26 - abs(q.x) * 4.5)) * saturate(1 - r2); return float4(i.C.rgb * (max(g, 0) + star), 0); }
SOut VSArc(uint v : SV_VertexID, uint n : SV_InstanceID)
{   // M0: from, to in pixels; M1: seed, power, thickness, branch; M2: colour
    float s = (v >> 1) / 40.0; float2 a = M0[n].xy, b = M0[n].zw, d = b - a; float l = length(d); float2 dir = d / max(l, 1), nrm = float2(-dir.y, dir.x); float tick = floor(Cam.w * 22 + M1[n].x * 7), sd = M1[n].x * 31 + tick * 13.7; float amp = l * .115 * M1[n].w; float2 at[2]; [unroll] for (int k = 0; k < 2; ++k) { float x = s + k * .02; float w = (Noise(float2(x * 5, sd)) - .5) * 1.0 + (Noise(float2(x * 13, sd + 3)) - .5) * .55 + (Noise(float2(x * 34, sd + 9)) - .5) * .25; at[k] = a + d * x + nrm * w * amp * 2 * sin(saturate(x) * PI) + nrm * sin(x * PI) * l * .10 * (Hash1(M1[n].x) - .5) * 2; } float2 e = normalize(at[1] - at[0]); float t = M1[n].z * Wide.y * (.7 + .5 * Noise(float2(s * 9, sd))); SOut o; o.Pos = Clip(at[0] + float2(-e.y, e.x) * ((v & 1) * 2.0 - 1) * t * 5, 0); o.UV = float2((v & 1) * 2.0 - 1, s); o.A = float4(M1[n].y * (.55 + .45 * Hash1(sd)), 0, 0, 0); o.C = M2[n]; return o;
}
float4 PSArc(SOut i) : SV_Target { float x = abs(i.UV.x); float core = exp(-x * x * 90), g = exp(-x * x * 9) - .0002; float end = smoothstep(0, .03, i.UV.y) * smoothstep(1, .97, i.UV.y); return float4((core * (i.C.rgb * 1.5 + 3.0) + max(g, 0) * i.C.rgb * .55) * i.A.x * end, 0); }

// ---------------------------------------------------------------- picture
struct QOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; };
QOut VSFull(uint id : SV_VertexID) { QOut o; o.UV = float2((id << 1) & 2, id & 2); o.Pos = float4(o.UV * float2(2, -2) + float2(-1, 1), 0, 1); return o; }
float4 PSVeil(QOut i) : SV_Target { float2 e = min(i.UV, 1 - i.UV) * Size.xy; float2 z = (i.UV - float2(.5, .42)) / float2(.52, .62); float a = saturate(1 - dot(z, z)) * smoothstep(0, .16 * Size.y, i.UV.y * Size.y); a = a * (2 - a) * SkyAt.w; a += (HashF(i.Pos.xy) - .5) / 200 * step(.01, a); return float4(float3(.004, .007, .020), 1) * a * .55; }
Texture2DMS<float4> Many8 : register(t19);
/// multiple samples to one; the very bright ones count less, so that the edge of a lamp is as smooth as any other
float4 PSResolve(QOut i) : SV_Target { float4 c = 0; float s = 0; [loop] for (int k = 0; k < (int)Night.w; ++k) { float4 q = Many8.Load(int2(i.Pos.xy), k); float w = 1 / (1 + .22 * max(q.r, max(q.g, q.b))); c += q * w; s += w; } return c / s; }
float4 PSBright(QOut i) : SV_Target { float4 c = 0; [unroll] for (int y = 0; y < 2; ++y) [unroll] for (int x = 0; x < 2; ++x) c += min(max(Src.Sample(Lin, i.UV + (float2(x, y) - .5) * Size.zw * 2), 0), 14); c /= 4; float l = max(c.r, max(c.g, c.b)); return float4(c.rgb * smoothstep(1.75, 3.0, l), 1); }
float4 PSDown(QOut i) : SV_Target { float4 c = 0; [unroll] for (int y = 0; y < 2; ++y) [unroll] for (int x = 0; x < 2; ++x) c += Src.Sample(Lin, i.UV + (float2(x, y) - .5) * F0.xy); return c / 4; }
float4 PSBlur(QOut i) : SV_Target { float4 c = 0; float s = 0; [unroll] for (int k = -12; k <= 12; ++k) { float w = exp(-k * k / 26.0); c += Src.Sample(Lin, i.UV + F0.xy * k) * w; s += w; } return c / s; }
float3 Curve(float3 x) { x *= .60; return saturate((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14)); }
float4 PSFinal(QOut i) : SV_Target
{
    float4 c = Src.Sample(Lin, i.UV); float blur = F1.x * smoothstep(-4, 5, i.UV.y * Size.y / Cam.z - Cam.y / Cam.z + 6);
    if (blur > .25) { [unroll] for (int k = 0; k < 10; ++k) { float t = k * 2.4, r = sqrt((k + .5) / 10) * blur; c += Src.SampleLevel(Lin, i.UV + float2(cos(t), sin(t)) * r * Size.zw, 0); } c /= 11; }
    c.rgb = max(c.rgb, 0) * F0.w; float a = saturate(c.a); float m = max(c.r, max(c.g, c.b)), extra = max(0, m - 1.75 * a); /* fire has no body: what is brighter than its cover is light, and it covers as much as it shines */
    float ae = a + (1 - a) * pow(1 - exp(-extra * .95), 1 / 1.45); float3 rgb = ae > .003 ? pow(Curve(c.rgb / ae), 1 / 2.2) * ae : 0;
    float2 fr = (i.UV - .5) * .0022; float3 g = F0.y > .5 ? float3(Halo.Sample(Lin, i.UV - fr).r, Halo.Sample(Lin, i.UV).g, Halo.Sample(Lin, i.UV + fr).b) * .20 + float3(Halo2.Sample(Lin, i.UV - fr * 2).r, Halo2.Sample(Lin, i.UV).g, Halo2.Sample(Lin, i.UV + fr * 2).b) * .17 : 0; float gm = max(g.r, max(g.g, g.b)); g *= pow(1 - exp(-gm), 1 / 1.7) / max(gm, 1e-4); rgb = rgb + g * (1 - rgb); float al = max(ae, max(rgb.r, max(rgb.g, rgb.b))); /* premultiplied: the light may not be brighter than its cover */
    float2 e = min(i.UV, 1 - i.UV) * Size.xy; float edge = smoothstep(0, 46 * Wide.y, e.x) * smoothstep(0, 60 * Wide.y, i.UV.y * Size.y) * smoothstep(0, 3, (1 - i.UV.y) * Size.y); if (F0.z > .5) edge = 1; /* the window ends where the screen ends */ return float4(rgb, al) * edge * F0.x;
}

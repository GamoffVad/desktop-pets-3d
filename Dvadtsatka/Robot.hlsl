cbuffer Frame : register(b0) { float4x4 ViewProj, LightProj; float4 Eye, Morph, Fx; /* time, glow, thrust, die */ float4 Die0; float4x4 DieWorld; float4 Size; float4 Tint; /* another colour of the lamps, w: how much */ float4 CutA, CutB; /* straight cuts of the finished picture: only the side where dot(xy, pixel) + z > 0 stays */ float4 FarC, FarAt, NearC, NearAt; /* the evening scene: flash in the sky (w: how much darker the studio is), from where; the lit tree, its middle */ };
cbuffer Bones : register(b1) { float4x4 Bone[32]; };
cbuffer Part : register(b2) { float4 Kind; };
cbuffer Sprites : register(b3) { float4 SA[48], SB[48], SC[48]; };
Texture2D Glyphs : register(t6);  // x: 0 textured shell, 1 textured metal, 2 glass, 3 eye, 4 glow, 5 recess
Texture2D BC : register(t0); Texture2D NT : register(t1); Texture2D ORM : register(t2); Texture2D Shade : register(t3); Texture2D Src : register(t4);
SamplerState Smp : register(s0); SamplerComparisonState Cmp : register(s1); SamplerState Lin : register(s2);
static const float PI = 3.14159265;

struct VIn { float3 P : POSITION; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD0; uint4 I : BLENDINDICES; float4 W : BLENDWEIGHT; float3 K0 : TEXCOORD1; float3 K1 : TEXCOORD2; float3 K2 : TEXCOORD3; };
struct VOut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD1; float4 L : TEXCOORD2; };
VOut VS(VIn i)
{
    float3 p = i.P + i.K0 * Morph.x + i.K1 * Morph.y + i.K2 * Morph.z;
    float4x4 m = Bone[i.I.x] * i.W.x + Bone[i.I.y] * i.W.y + Bone[i.I.z] * i.W.z + Bone[i.I.w] * i.W.w;
    VOut o; float4 w = mul(float4(p, 1), m); o.W = w.xyz; o.Pos = mul(w, ViewProj); o.N = mul(i.N, (float3x3)m); o.T = float4(mul(i.T.xyz, (float3x3)m), i.T.w); o.UV = float2(i.UV.x, 1 - i.UV.y); o.L = mul(w, LightProj); if (Kind.x == 3) o.Pos.z -= .014 * o.Pos.w; /* the eyes glide over curved glass and must not sink into it */ return o;
}
float4 VSShadow(VIn i) : SV_Position { return VS(i).L; }

// a photo studio around the robot: warm window at the upper left, cold strip at the back right, soft sky, dark floor. a = roughness widens every lamp
float Lamp(float3 d, float3 to, float half_, float a) { float c = saturate(dot(d, to)); float e = lerp(half_, .0, a * .55); float w = lerp(.035, .62, a); return smoothstep(e - w, e + w * .35, c) * lerp(1, .42, a); }
float3 Studio(float3 d, float a)
{
    float3 c = lerp(float3(.050, .060, .075), float3(.38, .43, .50), smoothstep(-.7 - a, 1.1, d.z));
    c += float3(6.2, 5.1, 3.9) * Lamp(d, normalize(float3(-.62, -.62, .66)), .955, a);
    c += float3(1.5, 2.4, 3.6) * Lamp(d, normalize(float3(.86, .42, .38)), .93, a);
    c += float3(1.5, 1.45, 1.4) * Lamp(d, normalize(float3(.55, -.80, .12)), .97, a);
    c += float3(.05, .42, .75) * saturate(-d.z) * .55 * Fx.z;
    return c;
}
float3 Sun(float3 N, float3 V, float3 L, float3 c, float3 base, float3 F0, float a, float metal)
{
    float3 H = normalize(V + L); float nl = saturate(dot(N, L)), nv = max(dot(N, V), .02), nh = saturate(dot(N, H)), vh = saturate(dot(V, H)); float a2 = a * a * a * a;
    float d = nh * nh * (a2 - 1) + 1; float D = a2 / max(PI * d * d, 1e-5); float k = (a + 1) * (a + 1) / 8; float G = 1 / ((nl * (1 - k) + k) * (nv * (1 - k) + k) * 4);
    float3 F = F0 + (1 - F0) * pow(1 - vh, 5); return ((1 - F) * (1 - metal) * base / PI + min(D * G, 40) * F) * nl * c;
}
float Shadow(float4 l)
{
    float3 p = l.xyz / l.w; float2 uv = p.xy * float2(.5, -.5) + .5; float s = 0;
    [unroll] for (int y = -2; y <= 2; ++y) [unroll] for (int x = -2; x <= 2; ++x) s += Shade.SampleCmpLevelZero(Cmp, uv + float2(x, y) * .0022, p.z - .006);
    return s / 25;
}
float Pixels(float2 u) // the grid of the screen
{
    float2 uv = float2(u.x, 1 - u.y); float2 q = float2((uv.x - .5) / .4, uv.y / .25) / .0155; float2 g = abs(frac(q) - .5); float px = 1 - smoothstep(.34, .47, max(g.x, g.y)); float2 f = fwidth(q); return lerp(px, .80, saturate(max(f.x, f.y) * 2.2 - .4));
}
/// the studio gets darker, the tree and the bursts throw their colours on the body
float3 Evening(float3 c, float3 W, float3 N, float3 V, float3 base, float3 F0, float a, float metal, float ao)
{
    c *= 1 - FarC.w; if (any(FarC.rgb)) { c += Sun(N, V, FarAt.xyz, FarC.rgb * 2.6, base, F0, max(a, .12), metal) + base * (1 - metal) * FarC.rgb * .22 * (.6 + .4 * N.z) * ao; }
    if (any(NearC.rgb)) { float3 d = NearAt.xyz - W; float l2 = dot(d, d); float3 L = d / sqrt(l2), e = NearC.rgb * 3600 / (l2 + 700); float wrap = saturate(dot(N, L) * .75 + .25); c += Sun(N, V, L, e * 2.0, base, F0, max(a, .30), metal) * lerp(.4, 1, ao) + base * (1 - metal) * e * wrap * wrap * .34 * ao; float rim = pow(1 - saturate(dot(N, V)), 3) * saturate(dot(N, L) + .2); c += e * rim * .30 * ao; float3 snow = e * .10 * saturate(-N.z * .8 + .2); c += base * snow; }
    return c;
}
float4 PS(VOut i) : SV_Target
{
    float3 V = normalize(Eye.xyz - i.W), Ng = normalize(i.N), N = Ng; int k = (int)Kind.x;
    if (k == 3) { float t = Fx.x; float3 c = lerp(float3(0, .30, 1.1), float3(.10, 1.05, 1.75), Pixels(i.UV)) * (3.6 + .2 * sin(t * 40) * step(.985, frac(sin(floor(t * 9)) * 43.7))) * Fx.y; c = lerp(c, Tint.rgb * dot(c, float3(.15, .35, .5)), Tint.w); return float4(c, 1); }
    if (k == 4) { float f = saturate(dot(N, V)); float3 c = lerp(float3(.01, .30, 1.2), float3(.18, 1.05, 1.7), f) * (3.4 + .5 * sin(Fx.x * 2.4)) * Fx.y; return float4(lerp(c, Tint.rgb * dot(c, float3(.15, .35, .5)), Tint.w), 1); }
    float3 base = float3(.0025, .003, .005), orm = float3(1, .06, 0); float coat = 0;
    if (k <= 1)
    {
        base = BC.Sample(Smp, i.UV).rgb; if (Kind.w > 0) { base = lerp(dot(base, float3(.3, .6, .1)), base, 1.15) * Kind.w; base = max(base, 0); } orm = ORM.Sample(Smp, i.UV).rgb; float3 n = NT.Sample(Smp, i.UV).xyz * 2 - 1; n.y = -n.y;
        float3 T = normalize(i.T.xyz - Ng * dot(Ng, i.T.xyz)), B = cross(Ng, T) * i.T.w; N = normalize(T * n.x + B * n.y + Ng * n.z); coat = k == 0 ? .30 * (1 - orm.b) : 0;
    }
    else if (k == 5) { base = .010; orm = float3(1, .55, .3); }
    float a = clamp(orm.g, .05, 1), metal = orm.b, ao = orm.r; float3 F0 = lerp(.04, base, metal), R = reflect(-V, N); float nv = saturate(dot(N, V)), sh = Shadow(i.L);
    float3 c = 0;
    c += Sun(N, V, normalize(float3(-.55, -.62, .72)), float3(3.9, 3.25, 2.55) * sh, base, F0, a, metal);
    c += Sun(N, V, normalize(float3(.86, .55, .45)), float3(1.5, 2.5, 3.9), base, F0, a, metal);
    c += Sun(N, V, normalize(float3(.62, -.75, .10)), float3(.42, .44, .50), base, F0, a, metal);
    float3 jet = float3(0, 0, 2) - i.W; float jd = dot(jet, jet); c += Sun(N, V, jet / sqrt(jd), float3(.05, .75, 1.5) * 900 * Fx.z / (jd + 300), base, F0, max(a, .3), metal);
    float3 F = F0 + (max(1 - a, F0) - F0) * pow(1 - nv, 5); float so = saturate(pow(nv + ao, exp2(-16 * a - 1)) - 1 + ao);
    c += base * (1 - metal) * Studio(N, 1) * ao * .95 * lerp(.72, 1, sh) + Studio(R, a) * F * so * (k == 2 ? .85 : 1) * float3(1, 1, 1);
    if (coat > 0) { float fc = .04 + .96 * pow(1 - saturate(dot(Ng, V)), 5); c = c * (1 - coat * fc) + Studio(reflect(-V, Ng), .14) * fc * coat * ao; }
    c = Evening(c, i.W, N, V, base, F0, a, metal, ao);
    if (k == 2) c += Pixels(i.UV) * float3(.0018, .006, .015) * Fx.y;
    return float4(min(c, 2.1), 1);
}

// ---------------------------------------------------------------- hologram of the die, drawn over the head
struct HOut { float4 Pos : SV_Position; float3 B : TEXCOORD0; float3 N : NORMAL; float3 W : TEXCOORD1; };
HOut VSDie(float3 P : POSITION, float3 N : NORMAL, float3 B : TEXCOORD0) { HOut o; float4 w = mul(float4(P, 1), DieWorld); o.W = w.xyz; o.Pos = mul(w, ViewProj); o.N = mul(N, (float3x3)DieWorld); o.B = B; return o; }
float4 PSDie(HOut i) : SV_Target { // edges as bright as lamps
    float3 f = fwidth(i.B); float3 e3 = smoothstep(0, f * 1.8 + .03, i.B); float e = 1 - min(e3.x, min(e3.y, e3.z)); float fr = pow(1 - abs(dot(normalize(i.N), normalize(Eye.xyz - i.W))), 2); float s = .8 + .2 * sin(i.W.z * 2.4 - Fx.x * 9); float a = saturate(e * .95 + fr * .35 + .16) * s * Fx.w; return float4(Die0.rgb * (e * 2.6 + fr * .5 + .18) * s * Fx.w, a); }

// ---------------------------------------------------------------- jet under the body
struct QOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; };
float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
QOut VSJet(uint id : SV_VertexID) { float2 q = float2(id & 1, id >> 1); QOut o; o.UV = q; float len = 34 * (.55 + .6 * Fx.z); float4 p = mul(float4((q.x - .5) * 34, 0, 3 - q.y * len, 1), Bone[(int)Kind.y]); /* thruster bone */ o.Pos = mul(p, ViewProj); return o; }
float4 PSJet(QOut i) : SV_Target
{
    float x = abs(i.UV.x - .5) * 2, y = saturate(i.UV.y); // the edge samples lie a little outside: pow of a negative number would burn a hole into the light
    float w = lerp(.62, .10, pow(y, .8)); float n = Noise(float2(i.UV.x * 7, y * 5 - Fx.x * 9)) * .6 + Noise(float2(i.UV.x * 15, y * 9 - Fx.x * 15)) * .4;
    float f = saturate(1 - x / w); f = pow(f, 1.4) * pow(1 - y, 2.6) * 1.35 * (.55 + .8 * n); float core = saturate(1 - x / (w * .45)) * pow(1 - y, 4);
    float3 c = float3(.05, .55, 1.4) * f * 1.5 + float3(.8, 1.1, 1.3) * core * .9; return float4(c * Fx.z * 1.3, saturate(f * .55 + core * .5) * saturate(Fx.z * 1.3));
}

// ---------------------------------------------------------------- signs and sparks
struct SOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float4 C : COLOR0; };
SOut VSSprite(uint v : SV_VertexID, uint n : SV_InstanceID)
{
    float2 q = float2(v & 1, v >> 1) - .5; float s = sin(SC[n].y), c = cos(SC[n].y); float2 r = float2(q.x * c - q.y * s, q.x * s + q.y * c) * SA[n].w; SOut o;
    o.Pos = mul(float4(SA[n].xyz + float3(r.x, 0, -r.y), 1), ViewProj); float cell = SC[n].x; o.UV = (float2(fmod(cell, 8), floor(cell / 8)) + q * .94 + .5) / 8; o.C = SB[n]; return o;
}
float4 PSSprite(SOut i) : SV_Target { float3 g = Glyphs.Sample(Lin, i.UV).rgb; float a = saturate(max(max(g.r, g.b), g.g * .55)) * i.C.a; return float4(i.C.rgb * g.r * i.C.a, a); }

// ---------------------------------------------------------------- picture: glow, tone curve, premultiplied alpha
QOut VSFull(uint id : SV_VertexID) { QOut o; o.UV = float2((id << 1) & 2, id & 2); o.Pos = float4(o.UV * float2(2, -2) + float2(-1, 1), 0, 1); return o; }
float4 PSBright(QOut i) : SV_Target { float4 c = 0; [unroll] for (int y = 0; y < 2; ++y) [unroll] for (int x = 0; x < 2; ++x) c += min(max(Src.Sample(Lin, i.UV + (float2(x, y) - .5) * Size.zw * 2), 0), 12); c /= 4; float l = max(c.r, max(c.g, c.b)); return float4(c.rgb * smoothstep(2.15, 3.4, l), 1); }
float4 Blur(float2 uv, float2 d) { float4 c = 0; float s = 0; [unroll] for (int k = -16; k <= 16; ++k) { float w = exp(-k * k / 30.0); /* four sigmas: the light fades to nothing, no box around it */ c += Src.Sample(Lin, uv + d * k) * w; s += w; } return c / s; }
float4 PSBlurX(QOut i) : SV_Target { return Blur(i.UV, float2(Size.z * Kind.z, 0)); }
float4 PSBlurY(QOut i) : SV_Target { return Blur(i.UV, float2(0, Size.w * Kind.z)); }
Texture2D Halo : register(t5);
float3 Curve(float3 x) { x *= .60; return saturate((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14)); }
float4 PSFinal(QOut i) : SV_Target
{
    float4 c;
    if (Kind.w > .5) c = Src.Sample(Lin, i.UV);
    else { c = 0; [unroll] for (int y = 0; y < 2; ++y) [unroll] for (int x = 0; x < 2; ++x) c += Src.Sample(Lin, i.UV + (float2(x, y) - .5) * Size.xy); c /= 4; }
    float3 body = pow(Curve(c.rgb / max(c.a, .002)), 1 / 2.2) * c.a;                                       // premultiplied, as WPF wants it
    float3 g = pow(1 - exp(-Halo.Sample(Lin, i.UV).rgb * .36), 1 / 1.7);                                    // light around the lamps, screen blended
    float3 rgb = body + g * (1 - body); float a = saturate(c.a + max(g.r, max(g.g, g.b)) * (1 - c.a) * .9); 
    float2 e = min(i.UV, 1 - i.UV) - Size.zw * .25; /* the outermost pixels are exactly empty in every size: the program takes anything there for a damaged picture */ float edge = smoothstep(0, .05, min(e.x, e.y)); float2 at = i.UV * 2 / Size.zw; if (CutA.w > 0) edge *= saturate(dot(CutA.xy, at) + CutA.z + .5); if (CutB.w > 0) edge *= saturate(dot(CutB.xy, at) + CutB.z + .5); return float4(min(rgb, a), a) * edge; // nothing ends at the border of the window
}

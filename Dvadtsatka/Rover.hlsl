// Rover A-122. Comes after Robot.hlsl and Navigator.hlsl and uses their lamps, shadow, signs, light in the air and picture passes.
cbuffer Rover : register(b7)
{
    float4 RS[9];       // soft shadows on the ground: x, y, radius, strength
    float4 BarA[2];     // the two light bars: middle of the lit part (z), half its height, brightness, 1 = a bent happy bar
    float4 BarC[2];     // their colour
    float4 MouthA, MouthB; // what the dots between the bars show: kind, smile, open, aim; B is the next one
    float4 MouthC;      // colour, how far A has become B
    float4 StripC;      // the light strip under the lid: colour, brightness
    float4 StripM;      // mode, phase, extra light on the +X side, extra light on the -X side
    float4 Back;        // stop light, white light for driving back, lamp in the box, glow of the flag
    float4 BayAt;       // where the lamp in the box is
    float4 WordsR;      // weight of the words, burning lamp of the traffic light
};
struct ROut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD1; float4 L : TEXCOORD2; float3 R : TEXCOORD3; nointerpolation uint M : TEXCOORD4; float3 RN : TEXCOORD5; nointerpolation uint B : TEXCOORD6; };
ROut VSRover(NIn i)
{
    float4x4 m = NB[i.I.x] * i.W.x + NB[i.I.y] * i.W.y; if (Kind.x == 1) m = NB[0]; ROut o; float4 w = mul(float4(i.P, 1), m); o.W = w.xyz; o.Pos = mul(w, ViewProj); o.N = mul(i.N, (float3x3)m); o.T = float4(mul(i.T.xyz, (float3x3)m), i.T.w); o.UV = float2(i.UV.x, 1 - i.UV.y); o.L = mul(w, LightProj); o.R = i.P; o.M = i.I.w; o.RN = i.N; o.B = i.I.x; return o;
}
float4 VSRoverShadow(NIn i) : SV_Position { return VSRover(i).L; }

// ---------------------------------------------------------------- the face: distance to the edge in cm, below zero inside
float Mouth(float4 m, float2 p)
{
    float t = Fx.x; int k = (int)m.x;
    if (k == 1) { float w = 4.3 - 1.7 * m.z, x = clamp(p.x, -w, w), u = x / w, y = m.y * 2.1 * (u * u - .45); return length(float2(p.x - x, max(abs(p.y - y) - m.z * 2.2 * sqrt(saturate(1 - u * u)), 0))) - .58; }   // a line that can smile, sulk and open
    if (k == 2) return Heart(p / (.98 + .10 * sin(t * 7)));
    if (k == 3) return min(Seg(p, float2(-3.2, .1), float2(-1, -2.3)), Seg(p, float2(-1, -2.3), float2(3.5, 2.7))) - .68;
    if (k == 4) { float2 q = p - float2(0, 1.25); float ring = max(abs(length(q) - 1.75) - .52, (q.x < 0 && q.y < 0) ? .6 : -9); return min(ring, min(Seg(p, float2(0, -.5), float2(0, -1.4)) - .52, length(p + float2(0, 3.2)) - .66)); }
    if (k == 5) { float d = 99; [unroll] for (int i = -1; i <= 1; ++i) d = min(d, length(p - float2(i * 2.9, .7 * max(0, sin(t * 4.2 - i * .9 - 1)))) - .82); return d; }
    if (k == 6) { float x = p.x * (m.w < 0 ? -1 : 1) - 1.1 * sin(t * 6); return min(Seg(float2(x, p.y), float2(-3.4, 0), float2(2.6, 0)), Seg(float2(x, abs(p.y)), float2(3, 0), float2(.6, 2.5))) - .66; }
    if (k == 7) { float ring = max(abs(length(p - float2(.5, 1.35)) - 1.65) - .6, .5 - p.x); return min(min(Seg(p, float2(-1.6, -3.4), float2(-1.6, 3)), min(Seg(p, float2(-1.6, 3), float2(.5, 3)), Seg(p, float2(-1.6, -.3), float2(.5, -.3)))) - .6, ring); } // P: parked
    if (k == 8) { float2 q = abs(p) - float2(4.6, 2.5); float box = max(q.x, q.y), at = (p.x + 4.2) / 8.4; return min(min(abs(box) - .3, max(abs(p.x - 5.5) - .5, abs(p.y) - 1.1)), max(box + 1, (at - m.w) * 12)); }             // a battery, m.w is the charge
    if (k == 9) { float d = 99; [unroll] for (int i = -3; i <= 3; ++i) { float h = .6 + 3 * abs(sin(t * (5.1 + i * i * .7) + i * 2.1)); float2 q = abs(p - float2(i * 1.75, 0)) - float2(.5, h); d = min(d, max(q.x, q.y)); } return d; }
    if (k == 10) return min(Seg(p, float2(0, 3.4), float2(0, -.9)) - .72, length(p + float2(0, 3.1)) - .76);
    if (k == 11) { float r = length(p), a = atan2(p.y, p.x) / (2 * PI) - t * 1.2; return max(abs(frac(r / 2.1 + a) - .5) * 2.1 - .52, r - 4.6); }
    if (k == 12) return min(min(Seg(p, float2(-2.2, 2.4), float2(2.2, 2.4)), Seg(p, float2(2.2, 2.4), float2(-2.2, -2.4))), Seg(p, float2(-2.2, -2.4), float2(2.2, -2.4))) - .6;
    if (k == 13) return min(Seg(p, float2(-2.4, -2.4), float2(2.4, 2.4)), Seg(p, float2(-2.4, 2.4), float2(2.4, -2.4))) - .68;
    if (k == 14) { float2 q = abs(p) - float2(3.7, 3.1); float box = abs(max(q.x, q.y)) - .32; return min(box, max(abs(p.x) - .75, abs(p.y - 1.6) - 1.5)); }                                                                                  // a parcel
    if (k == 15) return Star(p);
    return 99;
}
float3 FaceLight(float2 e, int m, out float bar)
{
    float3 g = 0; bar = 0; float t = Fx.x;
    if (m == 1)
    {
        int s = e.x > 0 ? 0 : 1; float4 a = BarA[s]; float2 p = float2(abs(e.x) - 9, e.y - a.x); float h = max(a.y - 1.7, 0); float d = length(float2(p.x, max(abs(p.y) - h, 0))) - 1.72; float w = max(fwidth(d), .05) * .8; bar = smoothstep(w, -w, d) * a.z; float core = saturate(1 - abs(p.x) / 1.9);
        g += BarC[s].rgb * bar * lerp(2.2, 3.6, core * core);
    }
    if (m != 1 && abs(e.x) < 6.9 && abs(e.y - 40.6) < 5.6)
    {
        const float pitch = .62; float2 p = e - float2(0, 40.6), q = p / pitch, f = fwidth(q); float far = saturate(max(f.x, f.y) * 2.4 - .35); float2 c = lerp((floor(q) + .5) * pitch, p, far); float w = lerp(.18, .10 + max(f.x, f.y) * pitch * .7, far); float on = lerp(smoothstep(w, -w, Mouth(MouthA, c)), smoothstep(w, -w, Mouth(MouthB, c)), MouthC.w); float2 b = abs(frac(q) - .5);
        g += MouthC.rgb * on * lerp(lerp(.28, 1.1, 1 - smoothstep(.34, .47, max(b.x, b.y))), .85, far) * (1 - WordsR.x) * 3;
    }
    float2 u = float2((e.x + 15.6) / 31.2, (38.6 - e.y) / 7.3); if (WordsR.x > .01 && all(u > 0) && all(u < 1)) g += float3(.95, 1.02, 1.1) * Words.Sample(Lin, u).r * WordsR.x * 3;
    return g;
}

float4 PSRover(ROut i) : SV_Target
{
    float3 V = normalize(Eye.xyz - i.W), Ng = normalize(i.N), N = Ng, base, glow = 0; float rough = .5, metal = 0, ao = 1, coat = 0, soft = 0; int m = (int)i.M; float t = Fx.x;
    if (m < 10)
    {
        base = BC.Sample(Smp, i.UV).rgb; float3 orm = ORM.Sample(Smp, i.UV).rgb, n = NT.Sample(Smp, i.UV).xyz * 2 - 1; ao = pow(orm.r, .85); rough = clamp(orm.g, .07, 1); metal = orm.b; float3 T = normalize(i.T.xyz - Ng * dot(Ng, i.T.xyz)), B = cross(Ng, T) * i.T.w; N = normalize(T * n.x + B * n.y + Ng * n.z);
        coat = .30 * (1 - metal) * saturate(1.2 - rough) * (i.B > 13 && i.B < 20 ? .2 : 1); float bar;
        if (m == 1 || m == 2 || m == 7) { if (abs(i.R.x) < 17.4 && i.R.y < -37.5) { glow = FaceLight(i.R.xz, m, bar); if (m == 1) base *= .16; } }
        else if (m == 3)
        {   // the strip runs round the box; q goes from the front to the back
            float q = saturate((i.R.y + 12.5) / 56.6), v = 1; int k = (int)StripM.x; if (k == 1) v = .25 + 1.5 * pow(.5 + .5 * sin(q * 9 - StripM.y), 6); else if (k == 2) v = .15 + 1.6 * smoothstep(.16, 0, abs(q - frac(StripM.y))); else if (k == 3) v = step(q, StripM.y) * 1.2 + .1; float3 c = StripC.rgb; if (k == 4) c = saturate(abs(frac(q * .8 - StripM.y + float3(0, .667, .333)) * 6 - 3) - 1) * 1.6 + .08;
            glow = c * v * StripC.w * 1.7 + float3(1.7, .62, .05) * (i.R.x > 0 ? StripM.z : StripM.w) * (.6 + .4 * step(.1, q)) * 2.2; base *= .4;
        }
        else if (m == 4) { float red = saturate((base.r - .25) * 2.5); glow = float3(2.4, .10, .05) * red * (.25 + Back.x * 1.6); }
        else if (m == 5) { float2 c = float2(abs(i.R.x) - 7.95, i.R.z - 46.45); if (dot(c, c) < 2.2) glow = float3(1.1, 1.08, 1) * Back.y * 2.6; }
        else if (m == 8) { float2 c = float2(i.R.x, i.R.z); if (i.R.z < 55.4 && base.r > .5 && base.g > .4) glow = float3(1.5, 1.32, 1.05) * Back.z * 1.8; }
        if (i.R.z > 100) glow += base * float3(1.6, .8, .7) * (.10 + Back.w);   // the flag is made of glowing cloth
    }
    else
    {
        base = .5; float3 r = i.R, n = i.RN;
        if (m == 10)
        {   // a cardboard box with tape and a label
            float g = Noise(float2(r.x + r.y * .7, r.z * 6)) * .5 + Noise(r.xz * 1.3 + r.y) * .5; base = float3(.50, .30, .145) * (.86 + .22 * g); float tape = 1 - smoothstep(2.1, 2.2, abs(r.x)); if (abs(n.z) > .5 || r.z > 3.2 || r.z < -3.2) base = lerp(base, float3(.70, .53, .30), tape * .85); rough = .72;
            if (n.y < -.7) { float2 q = r.xz - float2(5.6, -1.6); float2 b = abs(q) - float2(4, 3.6); float lab = 1 - smoothstep(-.05, .05, max(b.x, b.y)); float line_ = step(frac(q.y * .62 + .2), .42) * step(abs(q.x + .4), 2.9 - frac(floor(q.y * .62 + .2) * .37) * 1.6) * step(q.y, 1.4); float mark = step(length(q - float2(-2.3, 2.4)), .72); base = lerp(base, lerp(float3(.92, .92, .90), float3(.10, .10, .12), line_ * .8), lab); base = lerp(base, float3(.85, .06, .03), mark * lab); }
            if (abs(n.x) > .7) { float2 q = r.yz * float2(1, 1) - float2(-3, 0); float up = min(Seg(q, float2(-1.3, -2.6), float2(-1.3, 2)), Seg(float2(abs(q.x + 1.3), q.y), float2(0, 2.4), float2(1.2, 1))); up = min(up, min(Seg(q, float2(1.9, -2.6), float2(1.9, 2)), Seg(float2(abs(q.x - 1.9), q.y), float2(0, 2.4), float2(1.2, 1)))); base = lerp(base, float3(.12, .08, .05), 1 - smoothstep(.28, .38, up)); }
        }
        else if (m == 12) { base = float3(.92, .15, .015); float w = step(abs(r.z - 11), 2.1) + step(abs(r.z - 18.4), 1.5); base = lerp(base, float3(.9, .9, .88), saturate(w)); if (r.z < 2.6) base = float3(.70, .10, .012); rough = .48; coat = .15; }
        else if (m == 13) { base = float3(.07, .32, .05) * (.8 + .4 * Noise(r.xz * 1.7)); rough = .5; soft = .25; }
        else if (m == 14) { float d = length(r.xz - float2(1.29, 27)); base = lerp(float3(.95, .30, .10), float3(1, .80, .16), smoothstep(3, 9, d)); rough = .55; soft = .35; }
        else if (m == 15) { base = float3(.30, .12, .03) * (.7 + .6 * Noise(r.xz * 5)); rough = .8; }
        else if (m == 16) { base = lerp(float3(.03, .03, .032), float3(.95, .62, .03), smoothstep(-.03, .03, sin(r.y * .36 + r.x * .12))); rough = .7; }
        else if (m == 17)
        {
            float3 q = normalize(r); float a = atan2(q.y, q.x) / (2 * PI) * 6 + 6, s = frac(a), e = fwidth(a); int j = (int)floor(a) % 6; base = j % 2 ? float3(.93, .90, .82) : j % 4 ? float3(.95, .60, .06) : float3(.80, .07, .04); base = lerp(base, float3(.93, .90, .82), smoothstep(.955, .965, abs(q.z))); base *= lerp(.72, 1, smoothstep(0, .02 + min(e, .4), min(s, 1 - s))); rough = .32;
        }
        else if (m == 19) { base = float3(.022, .024, .028); rough = .42; coat = .2; }
        else if (m >= 20) { float3 c = m == 20 ? float3(1.7, .10, .05) : m == 21 ? float3(1.7, .85, .06) : float3(.10, 1.5, .42); float on = step(abs(WordsR.y - (m - 20)), .1); base = c * .10; rough = .2; coat = .4; glow = c * on * (1.6 + 1.6 * saturate(-n.y)) + c * .05; }
        else { base = lerp(float3(.42, .47, .56), float3(.86, .89, .94), smoothstep(-8, 9, r.z)); rough = 1; soft = .75; }
    }
    if (dot(Ng, V) < -.15) { N = -N; Ng = -Ng; }
    base = max(base, .003); float a = rough; float3 F0 = lerp(.04, base, metal), R = reflect(-V, N); float nv = saturate(dot(N, V)), sh = lerp(Shadow(i.L), 1, soft * .6), low = saturate(.62 + i.W.z / 55);
    float3 c = Sun(N, V, normalize(float3(-.55, -.62, .72)), float3(2.6, 2.33, 2.0) * sh, base, F0, max(a, .1), metal) + Sun(N, V, normalize(float3(.86, .55, .45)), float3(1.5, 2.3, 3.4), base, F0, max(a, .1), metal) * lerp(.2, 1, ao) + Sun(N, V, normalize(float3(.62, -.75, .10)), float3(.42, .43, .47), base, F0, max(a, .1), metal);
    float3 la = BayAt.xyz - i.W; float ld = dot(la, la); c += Sun(N, V, la / sqrt(ld), float3(1.25, 1.05, .8) * Back.z * 900 / (ld + 160), base, F0, max(a, .4), metal) * ao;                  // the lamp in the box
    float3 F = F0 + (max(1 - a, F0) - F0) * pow(1 - nv, 5); float so = saturate(pow(nv + ao, exp2(-16 * a - 1)) - 1 + ao); float3 bounce = float3(.16, .145, .125) * saturate(-N.z * .6 + .4);
    c += base * (1 - metal) * (Studio(N, 1) + bounce) * ao * .56 * lerp(.74, 1, sh) * low + Studio(R, a) * F * so * low; if (coat > 0) { float fc = .04 + .96 * pow(1 - saturate(dot(Ng, V)), 5); c = c * (1 - coat * fc) + Studio(reflect(-V, Ng), .14) * fc * coat * ao * low; } c = lerp(c, base * 1.05, soft * .5);
    c = max(lerp(dot(c, float3(.2126, .7152, .0722)), c, 1.08), 0); return float4(min(c, 2.1) + glow, 1);
}
GOut VSRoverGround(uint v : SV_VertexID, uint n : SV_InstanceID) { float2 q = float2(v & 1, v >> 1) * 2 - 1; GOut o; o.Q = q; o.A = RS[n].w; o.Pos = mul(float4(RS[n].x + q.x * RS[n].z, RS[n].y + q.y * RS[n].z * 1.3, 0, 1), ViewProj); return o; }

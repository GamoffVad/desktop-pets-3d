// Navigator T17. Comes after Robot.hlsl and uses its lamps, shadow, signs and picture passes.
cbuffer Nav : register(b4) { float4x4 NB[40]; };
cbuffer Face : register(b5)
{
    float4 Shade_[4];     // soft shadows on the ground: x, y, radius, strength
    float4 EyeA[2];     // middle of the eye on the resting head (x, z), where it looks, cm
    float4 EyeB[2];     // lid, smile, tilt of the lid, size
    float4 EyeC;        // sign before, sign now, mix, direction or filling
    float4 EyeD;        // colour, brightness
    float4 Belly;        // colour of the lamp on the belly, brightness
    float4 Words0;        // weight of the words on the glass
};
cbuffer Light3 : register(b6) { float4x4 HM[12]; float4 HA[12]; /* kind, strength, a, b */ float4 HC[12]; };
Texture2D Lit : register(t7); Texture2D Words : register(t8);

struct NIn { float3 P : POSITION; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD0; uint4 I : BLENDINDICES; float4 W : BLENDWEIGHT; };
struct NOut { float4 Pos : SV_Position; float3 W : TEXCOORD0; float3 N : NORMAL; float4 T : TANGENT; float2 UV : TEXCOORD1; float4 L : TEXCOORD2; float3 R : TEXCOORD3; nointerpolation uint B : TEXCOORD4; };
NOut VSNav(NIn i)
{
    float4x4 m = NB[i.I.x] * i.W.x + NB[i.I.y] * i.W.y + NB[i.I.z] * i.W.z + NB[i.I.w] * i.W.w; NOut o; float4 w = mul(float4(i.P, 1), m); o.W = w.xyz; o.Pos = mul(w, ViewProj); o.N = mul(i.N, (float3x3)m); o.T = float4(Kind.x == 2 ? i.T.xyz : mul(i.T.xyz, (float3x3)m), i.T.w); o.UV = float2(i.UV.x, 1 - i.UV.y); o.L = mul(w, LightProj); o.R = i.P; o.B = i.I.x; return o;
}
float4 VSNavShadow(NIn i) : SV_Position { return VSNav(i).L; }

// ---------------------------------------------------------------- signs the eyes can show; distance to the edge in cm, below zero inside
float Seg(float2 p, float2 a, float2 b) { float2 q = p - a, d = b - a; return length(q - d * saturate(dot(q, d) / dot(d, d))); }
float RoundEye(float2 p, float4 b)
{
    float r = 3.05, lid = b.x; p.y += p.x * tan(b.z * .0175) * saturate(1.3 - lid * .3); float top = lerp(.30, r + .3, saturate(lid)), low = lerp(.30, r + .3, saturate(lid * 1.7)); float shut = max(length(p) - r, max(p.y - top, -p.y - low));
    float2 q = p + float2(0, 1.9); float arc = max(abs(length(q) - 3.3) - .78, -(p.y + .35)); return lerp(shut, arc, smoothstep(0, 1, b.y)); // a smile bends the lamp into an arc
}
float Heart(float2 p) { p = p / 5.2 + float2(0, .54); p.x = abs(p.x); float d = p.x + p.y > 1 ? length(p - float2(.25, .75)) - .35355 : sqrt(min(dot(p - float2(0, 1), p - float2(0, 1)), dot(p - .5 * max(p.x + p.y, 0), p - .5 * max(p.x + p.y, 0)))) * sign(p.x - p.y); return d * 5.2; }
float Star(float2 p) { const float2 u = float2(.80902, -.58779), v = float2(-.80902, -.58779); const float r = 3.7; p.x = abs(p.x); p -= 2 * max(dot(u, p), 0) * u; p -= 2 * max(dot(v, p), 0) * v; p.x = abs(p.x); p.y -= r; float2 e = .48 * float2(.58779, .80902) - float2(0, 1); return length(p - e * clamp(dot(p, e) / dot(e, e), 0, r)) * sign(p.y * e.x - p.x * e.y); }
float Sign2(int k, float2 p, float4 b, float side)
{
    float t = Fx.x, aim = EyeC.w;
    if (k == 1) return Heart(p / (1 + .10 * sin(t * 9)));
    if (k == 2) { float s = sin(t * 1.5), c = cos(t * 1.5); return Star(float2(p.x * c - p.y * s, p.x * s + p.y * c)); }
    if (k == 3) return min(Seg(p, float2(-2.1, -2.1), float2(2.1, 2.1)), Seg(p, float2(-2.1, 2.1), float2(2.1, -2.1))) - .62;
    if (k == 4) { float r = length(p), a = atan2(p.y, p.x) * side / (2 * PI) - t * 1.4; float f = abs(frac(r / 1.75 + a) - .5) * 1.75; return max(f - .42, r - 3.6); }
    if (k == 5) { float x = p.x * (aim < 0 ? -1 : 1); x = x - frac(t * 1.7) * 2.6 + 2.6; float d = 99; [unroll] for (int i = 0; i < 3; ++i) { float2 q = float2(x - i * 2.6 + 1.2, abs(p.y)); d = min(d, Seg(q, float2(.9, 0), float2(-.8, 1.9)) - .48); } return max(d, length(p) - 4); }
    if (k == 6) { float x = side < 0 ? p.x + 4 : p.x - 4 + 0, w = 3.6; float2 q = abs(p) - float2(w, 1.5); float box = max(q.x, q.y), at = (p.x + w) / (2 * w) * .5 + (side < 0 ? 0 : .5); return min(abs(box) - .2, max(box + .75, (at - aim) * 14)); }
    if (k == 7) { float r = length(p); return min(abs(r - 3) - .38, r - lerp(.7, 1.7, saturate(aim))); }
    if (k == 8) { float d = 99; [unroll] for (int i = -2; i <= 2; ++i) { float h = 1 + 2 * abs(sin(t * (6.1 + i * 1.3) + i * 2 + side)); float2 q = abs(p - float2(i * 1.5, 0)) - float2(.42, h); d = min(d, max(q.x, q.y)); } return d; }
    if (k == 9) { float2 q = p - float2(0, 1.15); float ring = max(abs(length(q) - 1.65) - .48, (q.x < 0 && q.y < 0) ? .6 : -9); return min(ring, min(Seg(p, float2(0, -.45), float2(0, -1.3)) - .48, length(p + float2(0, 2.9)) - .6)); }
    return RoundEye(p, b);
}
// the lamps are grids of small diodes: x how bright, y the grid
float2 Diodes(float2 r)
{
    float s = r.x > -1.7 ? 1 : -1; float4 A = EyeA[s > 0 ? 0 : 1], B = EyeB[s > 0 ? 0 : 1]; float2 p = (r - A.xy - A.zw) / B.w; const float pitch = .47; float2 q = p / pitch, f = fwidth(r / pitch); float far = saturate(max(f.x, f.y) * 2.4 - .35); float2 c = lerp((floor(q) + .5) * pitch, p, far); float e = lerp(.16, .10 + max(f.x, f.y) * pitch * .7, far);
    float d0 = Sign2((int)EyeC.x, c, B, s), d1 = Sign2((int)EyeC.y, c, B, s); float on = lerp(smoothstep(e, -e, d0), smoothstep(e, -e, d1), EyeC.z); float2 g = abs(frac(q) - .5); float dot_ = 1 - smoothstep(.36, .47, max(g.x, g.y)); return float2(on * (1.06 - .05 * length(p)), lerp(lerp(.30, 1.08, dot_), .86, far));
}

// a beach ball of thin vinyl: six stripes, welded seams, small folds towards the two caps; q is the place on the ball that turns with it
float3 BeachBall(float3 q, inout float3 N, out float rough)
{
    float a = atan2(q.y, q.x) / (2 * PI) * 6 + 6, s = frac(a), e = max(fwidth(a), .004), z = abs(q.z); if (e > 1) e = .02; int n = (int)floor(a) % 6; float3 c = n % 2 ? float3(.90, .88, .83) : n % 4 ? float3(.012, .19, .64) : float3(.78, .028, .020); if (n == 4) c = float3(.93, .52, .02);
    float cap = smoothstep(.950, .956, z), d = min(s, 1 - s), ring = 1 - smoothstep(.0, .010, abs(z - .953)); c = lerp(c, float3(.90, .88, .83), cap); float seam = (1 - smoothstep(.012, .012 + e * 1.5, d)) * (1 - cap); c *= 1 - .30 * max(seam, ring);
    float near = smoothstep(.45, .93, z) * (1 - cap), w = sin(a * 25 + 3 * sin(q.z * 9)) * near; N = normalize(N + ddx(w) * 0 + float3(cos(a * 25), sin(a * 19), 0) * near * .10 + (d < .05 ? (s < .5 ? 1 : -1) * (1 - d / .05) * .16 * (1 - cap) * normalize(float3(-q.y, q.x, .001)) : 0));
    c *= 1 - .10 * near * (.5 + .5 * w); rough = .13 + .07 * Noise(q.xy * 6 + q.z * 5) + .1 * seam; return c;
}
float4 PSNav(NOut i) : SV_Target
{
    float3 V = normalize(Eye.xyz - i.W), Ng = normalize(i.N), N = Ng, base, glow = 0; float rough, metal = 0, ao = 1; int k = (int)Kind.x;
    if (k == 2)
    {   // a beach ball: six stripes and two caps, painted from the turn of the sphere
base = BeachBall(normalize(i.T.xyz), N, rough);
    }
    else
    {
        base = BC.Sample(Smp, i.UV).rgb; float3 orm = ORM.Sample(Smp, i.UV).rgb, n = NT.Sample(Smp, i.UV).xyz * 2 - 1; n.y = -n.y; ao = pow(orm.r, 1.5); rough = clamp(orm.g, .07, 1); metal = orm.b;
        float3 T = normalize(i.T.xyz - Ng * dot(Ng, i.T.xyz)), B = cross(Ng, T) * i.T.w; N = normalize(T * n.x + B * n.y + Ng * n.z); glow = Lit.Sample(Smp, i.UV).rgb;
        bool head = i.B == 2, eye = i.B == 4 || i.B == 5; if (!eye && !head) { float hot = smoothstep(.45, .95, max(glow.r, glow.g)); glow = lerp(glow, max(glow.r, glow.g) * float3(1, .93, .80), hot * .8); glow *= lerp(Belly.rgb, 1.2, hot * .6) * Belly.w * lerp(3.0, 1.7, hot); }
        if ((head || eye) && i.R.y < -15.5 && i.R.z > 55)
        {   // the screen: two lamps and a line of words
            float2 e = i.R.xz; float2 d = Diodes(e); float near = 1 - smoothstep(4.6, 5.4, min(length(e - EyeA[0].xy), length(e - EyeA[1].xy))); if (eye) base *= .22;
            glow = eye ? 0 : glow * float3(1.2, 1.9, 2.6) * (1 - Words0.x); glow += EyeD.rgb * d.x * d.y * near * 3.5 * EyeD.w;
            float2 w = float2((e.x + 14.3) / 25.2, (64.9 - e.y) / 5.6); if (!eye && all(w > 0) && all(w < 1)) glow += float3(.18, .85, 1.45) * Words.Sample(Lin, w).r * Words0.x * 2.3;
        }
    }
    if (dot(Ng, V) < -.15) { N = -N; Ng = -Ng; }
    base = max(base, .003); float a = rough; float3 F0 = lerp(.04, base, metal), R = reflect(-V, N); float nv = saturate(dot(N, V)), sh = Shadow(i.L), low = saturate(.58 + i.W.z / 60), coat = k == 2 ? .55 : .32 * (1 - metal) * saturate(1.2 - a);
    float3 c = Sun(N, V, normalize(float3(-.55, -.62, .72)), float3(2.6, 2.33, 2.0) * sh, base, F0, max(a, .1), metal) + Sun(N, V, normalize(float3(.86, .55, .45)), float3(1.5, 2.3, 3.4), base, F0, max(a, .1), metal) * lerp(.2, 1, ao) + Sun(N, V, normalize(float3(.62, -.75, .10)), float3(.34, .35, .40), base, F0, max(a, .1), metal);
    float3 la = NB[1]._41_42_43 + mul(float3(-1.4, -24, 33), (float3x3)NB[1]) - i.W; float ld = dot(la, la); c += Sun(N, V, la / sqrt(ld), Belly.rgb * Belly.w * 95 / (ld + 60), base, F0, max(a, .35), metal) * ao;  // the lamp on the belly lights what is before it
    float3 F = F0 + (max(1 - a, F0) - F0) * pow(1 - nv, 5); float so = saturate(pow(nv + ao, exp2(-16 * a - 1)) - 1 + ao); float3 bounce = float3(.16, .13, .10) * saturate(-N.z * .6 + .4);
    c += base * (1 - metal) * (Studio(N, 1) + bounce) * ao * .54 * lerp(.74, 1, sh) * low + Studio(R, a) * F * so * low; if (coat > 0) { float fc = .04 + .96 * pow(1 - saturate(dot(Ng, V)), 5); c = c * (1 - coat * fc) + Studio(reflect(-V, Ng), .14) * fc * coat * ao * low; }
    c = Evening(c, i.W, N, V, base, F0, a, metal, ao); c = max(lerp(dot(c, float3(.2126, .7152, .0722)), c, 1.08), 0); return float4(min(c, 2.1) + glow, 1);
}
// the glass over the face and the lamp: almost clear from the front, a mirror along the edge
float4 PSGlass(NOut i) : SV_Target
{
    float3 V = normalize(Eye.xyz - i.W), N = normalize(i.N); if (dot(N, V) < 0) discard; float nv = saturate(dot(N, V)), f = .04 + .96 * pow(1 - nv, 5), sh = Shadow(i.L); float3 c = Studio(reflect(-V, N), .07) * float3(.62, .58, .55) * f * .62 + Sun(N, V, normalize(float3(-.55, -.62, .72)), float3(3.8, 3.2, 2.55) * sh, 0, .04, .12, 0); c = Evening(c, i.W, N, V, 0, .04, .12, 0, 1); float a = saturate(.03 + f * .55); return float4(min(c, 1.3), a);
}

// ---------------------------------------------------------------- light in the air: beams, the map over the hand, rings on the floor
struct LOut { float4 Pos : SV_Position; float2 Q : TEXCOORD0; nointerpolation float4 A : TEXCOORD1; nointerpolation float4 C : TEXCOORD2; };
LOut VSLight(uint v : SV_VertexID, uint n : SV_InstanceID) { float2 q = float2(v & 1, v >> 1) * 2 - 1; LOut o; o.Q = q; o.A = HA[n]; o.C = HC[n]; o.Pos = mul(mul(float4(q.x, 0, q.y, 1), HM[n]), ViewProj); return o; }
float Line(float d, float w) { float f = fwidth(d); return 1 - smoothstep(w, w + max(f * 1.4, .008), abs(d)); }
// the drawing on the globe: its net and what lies on it, near side and far side. px: how much one pixel is, so that no line is thinner than that
float Globe(float2 q, float t, float planet, float px)
{
    float r2 = dot(q, q), v = 0; if (r2 >= 1) return 0; float z = sqrt(1 - r2), thin = px * 1.15 / max(z, .28);
    [unroll] for (int side = 0; side < 2; ++side)
    {
        float3 p = float3(q.x, side ? z : -z, q.y); p = float3(p.x, p.y * .94 - p.z * .34, p.y * .34 + p.z * .94); float lon = atan2(p.y, p.x) + t * .55, lat = asin(clamp(p.z, -1, 1)), cl = max(cos(lat), .2), fr = side ? .24 : 1;
        float2 n = float2(lon / (2 * PI) * 12, lat / PI * 6), w = float2(max(.014, thin) / cl * 12 / (2 * PI), max(.014, thin) * 6 / PI); float2 l = 1 - smoothstep(w * .5, w * 1.25, abs(frac(n + .5) - .5)); v += max(l.x * step(abs(lat), 1.30), l.y) * .62 * fr;
        if (planet > .5)
        {   // land as a field of light points
            float2 c = float2(lon / (2 * PI) * 44, lat / PI * 22), id = floor(c); float2 m = (id + .5) / float2(44, 22) * float2(2 * PI, PI); float3 d = float3(cos(m.x) * cos(m.y), sin(m.x) * cos(m.y), sin(m.y)) * 1.9 + 5.3; float land = Noise(d.xy + d.z * .7) * .62 + Noise(d.yz * 2.1 + d.x) * .38; float2 o = frac(c) - .5; o.x *= cl;
            v += smoothstep(.49, .54, land) * (1 - smoothstep(.24, .42, length(o))) * fr * 1.35 * (.8 + .2 * sin(id.x * 1.7 + t * 3));
        }
        else
        { float2 c = float2(lon / (2 * PI) * 22, lat / PI * 11), id = floor(c); float h = Hash(id + 3.7); if (h > .66) { float2 o = frac(c) - .5 - (float2(Hash(id + 1.3), Hash(id + 9.1)) - .5) * .4; o.x *= cl; float d = length(o); v += ((1 - smoothstep(.07, .19, d)) * 1.9 + .7 * (1 - smoothstep(0, .07, min(abs(o.x), abs(o.y)))) * (1 - smoothstep(.12, .42, d))) * (1.05 + .75 * sin(t * 5 + h * 40)) * fr; } }
    }
    return v + pow(r2, 5) * .85;
}
float4 PSLight(LOut i) : SV_Target
{
    float2 q = i.Q; float t = Fx.x, r = length(q), a = atan2(q.x, q.y), v = 0, body = 0; int k = (int)i.A.x; float edge = max(fwidth(r), .001);
    if (k == 0 && i.A.w > .5)
    {   // the light of a projector: a cone of thin sheets that run upwards
        float y = saturate((q.y + 1) / 2), w = lerp(i.A.z, 1, y), x = abs(q.x) / w, px = max(fwidth(y), .0005); float side = pow(saturate(1 - x * x), .8), fall = pow(1 - y, 1.1) * smoothstep(0, .03, y), sheet = .5 + .5 * sin(y * min(60, 2 * PI / (px * 4)) - t * 9), wisp = .7 + .5 * Noise(float2(q.x / w * 7 + 3, t * 1.7));
        float d = saturate(side * fall * (.34 + .30 * sheet) * wisp * i.A.y + .5 * pow(saturate(1 - x * 1.6), 2) * pow(1 - y, 5) * i.A.y); float3 hue = i.C.rgb / max(i.C.r, max(i.C.g, i.C.b)); return float4(hue * lerp(1.15, 2.0, d) * d, d);
    }
    if (k == 0) { float y = saturate((q.y + 1) / 2), w = lerp(i.A.z, 1, y), x = abs(q.x) / w; v = pow(saturate(1 - x * x), 1.6) * pow(1 - y, 1.5) * smoothstep(0, .03, y) * lerp(1, .85 + .3 * Noise(float2(q.x * 5 + t, y * 9 - t * 2)), .7); body = min(v * .34, .5); v *= 1.05; }    // a beam: Q.y runs along it
    else if (k == 1)
    {   // the compass: two rings, marks and a needle, A.z is its direction
        float m = a / (2 * PI) * 36, big = a / (2 * PI) * 4; float ring = Line(r - .93, .012) + Line(r - .60, .008) * .6, mark = step(.80, r) * step(r, .90) * (1 - smoothstep(.10, .10 + fwidth(m) * 1.2, abs(frac(m + .5) - .5))) * step(fwidth(m), .5), four = step(.68, r) * step(r, .90) * (1 - smoothstep(.035, .035 + fwidth(big) * 1.2, abs(frac(big + .5) - .5))) * step(fwidth(big), .4);
        float s = sin(-i.A.z), c = cos(-i.A.z); float2 p = float2(q.x * c + q.y * s, -q.x * s + q.y * c); float nd = abs(p.x) - .115 * (1 - abs(p.y) / .74); float needle = (1 - smoothstep(0, edge * 1.5, nd)) * step(abs(p.y), .74) * (p.y > 0 ? 1.35 : .4);
        v = ring + mark * .7 + four + needle; body = .16 * (1 - smoothstep(.93, .97, r)) + .5 * needle; v *= (.86 + .14 * sin(q.y * 60 - t * 9)); v += .10 * (1 - smoothstep(.9, .95, r));
    }
    else if (k == 2)
    {   // a globe as a hologram: three colours that do not quite meet, lines of the sweep, a slice that slips now and then. A.z: how much of it is built, from the bottom up; A.w: 0 stars, 1 a planet.
        // What is seen follows the light: where a line is bright the picture is dense, between the lines the desktop shows through. Bright light in a thin layer would turn milky
        const float shell = .82; float px = max(fwidth(i.Q.y), .0005) / shell; q /= shell; r /= shell;
        float slot = floor(t * 2.3), row = floor(q.y * 9 + slot * 3), slip = step(.80, Hash(float2(slot, 4.1))) * step(.72, Hash(float2(row, slot))) * (Hash(float2(row, slot + 9)) - .5) * .20 * step(frac(t * 2.3), .34);
        float2 h = float2(q.x + slip, q.y); float split = max(.010, px * .55) + abs(slip) * .25; float3 g = float3(Globe(h + float2(split, 0), t, i.A.w, px), Globe(h, t, i.A.w, px), Globe(h - float2(split, 0), t, i.A.w, px));
        float pace = min(80, 2 * PI / (px * 3.6)), lines = .5 + .5 * sin(q.y * pace + t * 7), sweep = exp(-pow((frac(t * .23) * 2.8 - 1.4 - q.y) * 8, 2)), hum = .92 + .08 * Noise(float2(t * 17, 2)) - .25 * step(.965, Hash(float2(floor(t * 22), 7)));
        float in_ = 1 - smoothstep(1 - px * 1.5, 1, length(h)), made = lerp(-1.15, 1.15, i.A.z), there = smoothstep(made + .015, made - .015, q.y), front = exp(-pow((q.y - made) * 20, 2)) * step(i.A.z, .995) * step(.005, i.A.z) * in_;
        g = (g * (.62 + .38 * lines) * (1 + .7 * sweep) + in_ * (.05 + .10 * lines + .30 * sweep)) * there * hum + front * 1.6 * (.6 + .4 * Noise(float2(q.x * 26, t * 19)));
        float on = saturate(i.A.y), most = max(g.r, max(g.g, g.b)), dense = saturate(most * .78) * on, veil = (.20 + .05 * r * r) * in_ * there * on * (1 - dense), air = saturate((1 / shell - r) / (1 / shell - 1)); air = air * air * step(1, r) * smoothstep(made - .05, made - .5, q.y) * .34 * on * hum;
        float3 hue = i.C.rgb / max(i.C.r, max(i.C.g, i.C.b)), ray = hue * g / max(most, .001) * lerp(1.0, 1.75, saturate(most * .6)) + .55 * smoothstep(.95, 2.1, most);
        return float4(ray * dense + hue * float3(.05, .10, .17) * veil + hue * 1.1 * air, saturate(dense + veil + air));
    }
    else if (k == 3) { float ph = i.A.z; [unroll] for (int j = 0; j < 3; ++j) { float x = ph - j * .28; float c = saturate(x); v += exp(-pow((r - c) / (.018 + .04 * c), 2)) * step(0, x) * pow(1 - c, 1.2) * 1.5; } float sw = frac((a + t * 3.4) / (2 * PI)); v += pow(sw, 7) * .55 * (1 - smoothstep(.75, 1, r)) * i.A.w; body = min(v * .5, .6); v *= 2.4; }        // rings of the radar on the floor
    else if (k == 4)
    {   // a card with the picture he took: the mouse pointer
        float2 b = abs(q) - float2(.80, .90); float box = max(b.x, b.y); float2 p = (q - float2(-.24, .52)) * 1.5; float tri_ = max(-p.x, max(p.x + p.y, -1.42 + .42 * p.x - p.y)); float arrow = 1 - smoothstep(0, edge * 2, tri_), tail = 1 - smoothstep(.10, .10 + edge * 2, Seg(p, float2(.36, -1.05), float2(.62, -1.62)));
        float in_ = 1 - smoothstep(0, edge * 1.5, box); v = Line(box, .022) * 1.3 + in_ * (.13 + .05 * sin(q.y * 40)) + max(arrow, tail) * in_ * 1.5 + Line(q.y + .66, .012) * in_ * .7; v += (1 - smoothstep(.03, .05, abs(q.y + .78))) * step(abs(q.x), .4) * .5; body = in_ * .35;
        float shine = i.A.z; v *= smoothstep(-.1, .1, (shine * 2.4 - 1.2) - q.y); body *= smoothstep(-.1, .1, (shine * 2.4 - 1.2) - q.y);
    }
    else if (k == 5)
    {   // a pin that marks the goal
        float2 p = q * float2(1, 1.25) - float2(0, .35); float d = length(p) - .52; float2 u = float2(abs(q.x), q.y); float tip = max(u.x * .92 - (u.y + .92) * .52, u.y - .12); float s = min(d, tip); float hole = length(p) - .20; v = Line(max(s, -hole), .03) * 1.4 + (1 - smoothstep(0, edge * 1.5, max(s, -hole))) * .55; body = .3 * (1 - smoothstep(0, edge * 1.5, s));
    }
    else if (k == 7)
    {   // a small note made of light: A.z is how much of it is written
        float2 b = abs(q) - float2(.60, .82); float box = length(max(b, 0)) + min(max(b.x, b.y), 0) - .10, in_ = 1 - smoothstep(0, edge * 1.5, box); v = Line(box, .022) * 1.25 + in_ * (.10 + .05 * sin(q.y * 46 - t * 6)) + in_ * .22 * exp(-pow((frac(t * .31) * 2.6 - 1.3 - q.y) * 9, 2)); body = in_ * .30;
        float row = (.66 - q.y) / .27, n = floor(row), u = (q.x + .50) / (n > 3.5 ? .62 : n == 2 ? .82 : 1.0), full = saturate(i.A.z * 5 - n), ink = step(0, n) * step(n, 4.5) * (1 - smoothstep(.13, .13 + fwidth(row) * 1.5, abs(frac(row) - .5))) * smoothstep(0, .02, u) * (1 - smoothstep(full - .02, full, u)); v += ink * 1.25 * in_; body += ink * .3 * in_;
        float2 c = q - float2(-.50 + full * (n > 3.5 ? .62 : n == 2 ? .82 : 1.0) + .03, 0); v += step(0, n) * step(n, 4.5) * step(.001, full) * step(full, .999) * (1 - smoothstep(.018, .018 + edge * 1.5, abs(c.x))) * step(abs(frac(row) - .5), .36) * (.6 + .4 * sin(t * 7)) * 1.8 * in_;
    }
    else { float d = r; v = pow(saturate(1 - d), 2.2); body = v * .3; }                                                                                                         // a soft spot of light: glare of an eye
    if (k == 1 || k == 2 || k == 4 || k == 5 || k == 7) { v *= k == 5 ? 3.2 : 2.3; body = min(body * (k == 5 ? 2.6 : 2.2), .8); } v *= i.A.y; body *= saturate(i.A.y); return float4(i.C.rgb * v, saturate(body));
}

// soft shadow under the feet, on whatever the pet stands on
struct GOut { float4 Pos : SV_Position; float2 Q : TEXCOORD0; nointerpolation float A : TEXCOORD1; };
GOut VSGround(uint v : SV_VertexID, uint n : SV_InstanceID) { float2 q = float2(v & 1, v >> 1) * 2 - 1; GOut o; o.Q = q; o.A = Shade_[n].w; o.Pos = mul(float4(Shade_[n].x + q.x * Shade_[n].z, Shade_[n].y + q.y * Shade_[n].z * 1.5, 0, 1), ViewProj); return o; }
float4 PSGround(GOut i) : SV_Target { float d = saturate(1 - length(i.Q)); return float4(0, 0, 0, d * d * (3 - 2 * d) * i.A); }

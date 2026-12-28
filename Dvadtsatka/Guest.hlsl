// A pet from a file of its own. Comes after Robot.hlsl and Navigator.hlsl and uses their lamps, shadow, ground, signs and picture passes.
cbuffer GuestBones : register(b7) { float4x4 GB[200]; };
cbuffer GuestCloth : register(b8) { float4 GColour; float4 GRough; /* roughness, metal, cut, blend */ float4 GLight; float4 GHas; /* base, orm, normal, ao */ float4 GHas2; /* glow, painted */ };
Texture2D GAo : register(t9); Texture2D GGlow : register(t10); Texture2D Talk : register(t11);
NOut VSGuest(NIn i)
{
    float4x4 m = GB[i.I.x] * i.W.x + GB[i.I.y] * i.W.y + GB[i.I.z] * i.W.z + GB[i.I.w] * i.W.w; NOut o; float4 w = mul(float4(i.P, 1), m); o.W = w.xyz; o.Pos = mul(w, ViewProj); o.N = mul(i.N, (float3x3)m); o.T = float4(mul(i.T.xyz, (float3x3)m), i.T.w); o.UV = i.UV; o.L = mul(w, LightProj); o.R = i.P; o.B = 0; return o;
}
struct ShadowOut { float4 Pos : SV_Position; float2 UV : TEXCOORD0; };
ShadowOut VSGuestShadow(NIn i) { NOut o = VSGuest(i); ShadowOut s; s.Pos = o.L; s.UV = i.UV; return s; }
void PSGuestShadow(ShadowOut i) { if (GRough.z > 0 && GHas.x > 0) clip(BC.Sample(Smp, i.UV).a * GColour.a - GRough.z); }
float4 PSGuest(NOut i, bool front : SV_IsFrontFace) : SV_Target
{
    float4 c0 = GColour; if (GHas.x > 0) c0 *= BC.Sample(Smp, i.UV); if (GRough.z > 0) clip(c0.a - GRough.z); float3 base = max(c0.rgb, .003), V = normalize(Eye.xyz - i.W), Ng = normalize(i.N), N = Ng; float rough = GRough.x, metal = GRough.y, ao = 1;
    if (GHas.y > 0) { float3 o = ORM.Sample(Smp, i.UV).rgb; rough *= o.g; metal *= o.b; } if (GHas.w > 0) ao = GAo.Sample(Smp, i.UV).r; if (GHas.z > 0) { float3 n = NT.Sample(Smp, i.UV).xyz * 2 - 1, T = normalize(i.T.xyz - Ng * dot(Ng, i.T.xyz)), B = cross(Ng, T) * i.T.w; N = normalize(T * n.x + B * n.y + Ng * n.z); }
    if (dot(Ng, V) < 0) { N = -N; Ng = -Ng; } float3 glow = GLight.rgb; if (GHas2.x > 0) glow *= GGlow.Sample(Smp, i.UV).rgb; glow *= 1.6;
    float a = clamp(rough, .08, 1), nv = saturate(dot(N, V)), sh = Shadow(i.L), low = saturate(.62 + i.W.z / 60); float3 F0 = lerp(.04, base, metal), R = reflect(-V, N), key = normalize(float3(-.55, -.62, .72)), c;
    if (GHas2.y > 0)
    {   // a painted world: the light comes in broad strokes, the shade is coloured and never black
        float lit = dot(N, key) * .5 + .5; float band = lerp(smoothstep(.40, .62, lit), saturate(lit * 1.25 - .2), .45) * lerp(.35, 1, sh); float3 warm = float3(1.02, .94, .82), cool = float3(.30, .33, .47); c = base * lerp(cool, warm, band) * lerp(.72, 1, ao) * (1 - .55 * metal);
        c += Sun(N, V, key, float3(1.1, 1.0, .82) * sh, 0, F0, max(a, .28), metal) + Studio(R, max(a, .3)) * F0 * (.3 + 1.6 * metal) * ao; float rim = pow(1 - nv, 3) * saturate(dot(N, normalize(float3(.8, .45, .5))) + .25); c += lerp(base, 1, .35) * float3(.55, .75, 1) * rim * .5; c *= lerp(.8, 1, low);
    }
    else
    {
        c = Sun(N, V, key, float3(2.6, 2.33, 2.0) * sh, base, F0, max(a, .1), metal) + Sun(N, V, normalize(float3(.86, .55, .45)), float3(1.5, 2.3, 3.4), base, F0, max(a, .1), metal) * lerp(.2, 1, ao) + Sun(N, V, normalize(float3(.62, -.75, .10)), float3(.34, .35, .40), base, F0, max(a, .1), metal);
        float3 F = F0 + (max(1 - a, F0) - F0) * pow(1 - nv, 5); float so = saturate(pow(nv + ao, exp2(-16 * a - 1)) - 1 + ao); float3 bounce = float3(.16, .13, .10) * saturate(-N.z * .6 + .4); c += base * (1 - metal) * (Studio(N, 1) + bounce) * ao * .6 * lerp(.74, 1, sh) * low + Studio(R, a) * F * so * low;
    }
    c = min(c, 2.1) + glow; float al = GRough.w > 0 ? saturate(c0.a) : 1; return float4(c * al, al);
}
// what it says: a small cloud over the head; Q.y up
float4 PSTalk(LOut i) : SV_Target { float4 t = Talk.Sample(Lin, float2(i.Q.x, -i.Q.y) * .5 + .5); return float4(pow(t.rgb / max(t.a, .003), 2.2) * 1.15 * t.a, t.a) * i.A.y; }

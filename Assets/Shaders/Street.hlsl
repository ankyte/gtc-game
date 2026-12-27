// The ground of the city, laid in layers from photo scans. A map of all streets says how far each spot is from the edge of the road and what the road is made of; the relief of every layer decides where the next one settles:
// sand first fills the hollows, gravel lies on top, grass grows where nobody treads.
TEXTURE2D_ARRAY(_GtcSoil); TEXTURE2D_ARRAY(_GtcSoilN); SAMPLER(sampler_GtcSoil); SAMPLER(sampler_GtcSoilN); TEXTURE2D(_GtcStreet); SAMPLER(sampler_GtcStreet); float4 _GtcStreetAt;
#define SAND 0
#define GRASS 1
#define GRAVEL 2
#define ROUGH 3
#define SLABS 4
#define TARMAC 5
static const float SoilSize[6] = { 2.3, 2.6, 1.7, 3.9, 5.0, 3.6 };
struct Soil { half3 a; half h; half2 n; half shine, seen; };   // seen: how much of the lowest layer still shows
struct Spot { float2 p, dx, dy; half far; };

void Look(int i, float2 uv, float2 dx, float2 dy, half far, out half4 c, out half2 n)
{
    float k = 1 / SoilSize[i]; c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GtcSoil, sampler_GtcSoil, uv * k, i, dx * k, dy * k); n = 0; if (far < .55) { half3 q = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GtcSoilN, sampler_GtcSoilN, uv * k, i, dx * k, dy * k).rgb * 2 - 1; n = q.xy * saturate(2.2 - far * 4); } if (i == TARMAC) c.a = saturate((c.g - .22) * 3.2 + .35);
}
half far_(Spot q) { return q.far; }
// Lays a layer over what is there. cover 0..1. Far away only sand is worth the trouble
void Over(inout Soil s, Spot q, int i, half cover, half shine)
{
    cover *= saturate(9 - far_(q) * 9 + step(i, SAND) * 9); UNITY_BRANCH if (cover > .03) { half4 c; half2 n; Look(i, q.p, q.dx, q.dy, q.far, c, n); half open = 1 - abs(cover * 2 - 1), t = smoothstep(-.17, .17, cover * 2 - 1 + (c.a - s.h * .8 - .06) * 1.15 * open); s.a = lerp(s.a, c.rgb, t); s.n = lerp(s.n, n, t); s.h = lerp(s.h, max(c.a, s.h * .5), t); s.shine = lerp(s.shine, shine, t); s.seen *= 1 - t; }
}
float2 Turned(float2 p, float a) { float s = sin(a), c = cos(a); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }

// paved: the paving stones of the promenade and the raised footpaths keep their own picture, with sand in the joints. lot: open ground without houses.
Soil Street(float3 p, float2 uv, half3 own, bool paved, bool lot, half3 up, half far, half crack, half tar, half a, half b, half c, out half hole)
{
    float4 m = SAMPLE_TEXTURE2D(_GtcStreet, sampler_GtcStreet, p.xz * _GtcStreetAt.xy + _GtcStreetAt.zw); float d = m.r * 8 - 4; half good = m.g, slab = m.b, mid = m.a;
    // the ground is bent a little, so that nobody sees it repeat
    Spot q; q.p = p.xz + float2(sin(p.z * .21 + sin(p.x * .13) * 1.7), sin(p.x * .19 + sin(p.z * .11) * 1.9)) * 1.1; q.dx = ddx(q.p); q.dy = ddy(q.p); q.far = far; Spot t = q; t.p = Turned(q.p, 1.13) * .83; t.dx = Turned(q.dx, 1.13) * .83; t.dy = Turned(q.dy, 1.13) * .83;
    half v = SAMPLE_TEXTURE2D_GRAD(_GtcGrain, sampler_GtcGrain, q.p.yx / 3.7, q.dy / 3.7, q.dx / 3.7).r, w = SAMPLE_TEXTURE2D_GRAD(_GtcGrain, sampler_GtcGrain, q.p / 14.3 + .37, q.dx / 14.3, q.dy / 14.3).g; half patch = saturate((a * .42 + w * .36 + b * .22 - .5) * 3.1 + .5), fine = saturate((v * .6 + b * .4 - .5) * 2.2 + .5), stretch = saturate((c * .5 + a * .5 - .5) * 3 + .5);   // all round one half
    float in_ = d + ((fine - .5) * .8 + (patch - .5) * .9) * lerp(1, .42, good); Soil s; s.seen = 1; hole = 0; half tarmac = step(.12, good + (patch - .5) * .12) * step(slab, .5), cast = step(.5, slab + (patch - .5) * .2) * (1 - tarmac), earth = (1 - tarmac) * (1 - cast); float2 sx = ddx(uv), sy = ddy(uv); half4 z; half2 n;
    if (paved) { s.a = own; s.h = .62; s.n = 0; s.shine = .16; Over(s, q, SAND, saturate(.10 + (patch - .5) * 1.1 + (fine - .5) * .5 + saturate(.6 - abs(d + .6)) * .3) * .85, .06); Over(s, q, GRASS, saturate((stretch - .62) * 1.4 + (fine - .6) * .8) * .5, .1); return s; }
    bool road = d > -.35;
    if (road && tarmac > .5)
    {
        Look(TARMAC, q.p, q.dx, q.dy, far, z, n); half lane = exp(-pow((mid - .52) / .2, 2)); s.a = z.rgb * lerp(1.10 - .1 * lane, .92 - .16 * lane, good); s.h = z.a; s.n = n; s.shine = lerp(.16, .27, good) + lane * .07;   // wheels polish two dark bands
        s.a = lerp(s.a, s.a * .45 + half3(.012, .012, .013), tar * lerp(.75, .45, good)); s.a *= 1 - crack * lerp(1.0, .30, good); s.h -= crack * .5;
        half bad = lerp(.40, 1.05, saturate(good * 1.05)); hole = smoothstep(bad, bad + .10, patch * .72 + fine * .28 + (1 - good) * saturate(.7 - d) * .24); half rim = smoothstep(bad - .06, bad, patch * .72 + fine * .28) * (1 - hole); s.a *= 1 - rim * .45; s.h -= hole * .35; Over(s, t, ROUGH, hole, .07); Over(s, t, GRAVEL, hole * saturate(fine * 1.6 - .45), .1);
        Over(s, q, SAND, saturate((patch - .5) * .9 + (stretch - .5) * .5 + lerp(.16, .02, good)) * lerp(1, .26, good) * (1 - lane * .55), .05);
        half reach = lerp(.95, .50, good); Over(s, q, SAND, smoothstep(reach, -.06, in_) * lerp(1, .94, good), .05); Over(s, t, GRAVEL, saturate(1 - abs(in_ - reach * .45) / lerp(.42, .24, good)) * saturate(fine * 1.8 - .42) * lerp(.85, .55, good), .1);
    }
    else if (road && cast > .5)
    {
        float k = 1 / SoilSize[SLABS]; z = SAMPLE_TEXTURE2D_ARRAY_GRAD(_GtcSoil, sampler_GtcSoil, uv * k, SLABS, sx * k, sy * k); n = 0; UNITY_BRANCH if (far < .55) n = (SAMPLE_TEXTURE2D_ARRAY_GRAD(_GtcSoilN, sampler_GtcSoilN, uv * k, SLABS, sx * k, sy * k).rg * 2 - 1) * saturate(2.2 - far * 4); float2 id = floor(uv / 2.5); half tone = Hash1(id + 3.7); s.a = z.rgb * lerp(.92, 1.14, tone); s.h = .35 + z.a * .5; s.n = n; s.shine = .15; s.a = lerp(s.a, s.a * .55, tar * .5); s.a *= 1 - crack * .6; s.h -= crack * .5;
        hole = smoothstep(.70, .78, patch * .7 + fine * .3 + (tone > .9 ? .12 : 0)); Over(s, t, ROUGH, hole, .07); Over(s, q, SAND, saturate(.10 + (patch - .5) * 1.0 + (stretch - .5) * .5) * .8, .05); Over(s, q, SAND, smoothstep(.72, -.10, in_), .05); Over(s, t, GRAVEL, saturate(1 - abs(in_ - .25) / .35) * saturate(fine * 1.8 - .5) * .7, .1);
    }
    else
    {   // beaten earth in the lanes, and everything beside the roads: rough concrete and rubble with sand trodden over it
        Look(ROUGH, t.p, t.dx, t.dy, far, z, n); s.a = z.rgb * half3(1.06, 1.0, .92); s.h = z.a; s.n = n; s.shine = .07; half track = road ? exp(-pow((mid - .48) / .19, 2)) : 0; hole = road ? smoothstep(.72, .84, patch) * track : 0; half yard = road ? 0 : saturate(-d * .5);
        Over(s, q, SAND, saturate((lot ? .72 : lerp(.74, .50, yard)) - track * .34 + (patch - .5) * 1.15 + (fine - .5) * .35), .05); Over(s, t, GRAVEL, saturate((w - .5) * 2.2 + (fine - .62) * 1.2 - .1) * .8, .1);
        if (road) Over(s, q, GRASS, smoothstep(.74, 1, mid) * saturate(stretch * 1.5 - .45) * .85 * step(.5, earth), .1);
    }
    // the strip nobody walks on, between road and houses, and open lots
    half strip = smoothstep(.42, -.12, in_) * lerp(1, .22, smoothstep(-.9, -2.2, d)); half green = lot ? saturate(stretch * .9 + patch * .7 - .38) : saturate(strip * (stretch * 1.1 + patch * .7 - .42)) * lerp(1, .55, good * step(d, .2)); Over(s, q, GRASS, green, .1); s.a *= lerp(half3(1, 1, 1), half3(1.0, .93, .82), .35); return s;
}

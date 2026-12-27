// URP's lit surface plus what the city needs: grain and dirt laid over the walls in world space, lit windows at night, rain on everything.
#include "Gtc.hlsl"
#include "Street.hlsl"
#define KIND _ClearCoatMask   // 0 a model, 1 walls and kit pieces on the big atlas, 2 streets, 3 a model that stays dry-looking (skin, cloth), 4 a signboard with lamps over it
float4 _GtcSkin[8], _GtcCloth[16], _GtcLegs[16], _GtcShoe[4], _GtcHair[8]; float _GtcShade;   // palettes from Resources/NpcLooks.json

// Gives a person their own skin, clothes, shoes and hair. The mask says which part a texel belongs to, the brightness of the model's own picture keeps folds, seams, prints and stubble.
half3 Dress(float2 uv, half3 a)
{
    uint v = unity_RendererUserValue; if (!(v & 1u)) return a; half4 m = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv); half shoe = min(m.g, m.b), top = m.g - shoe, low = m.b - shoe; half l = dot(a, half3(.3, .59, .11));
    #define SHADE(k) (1 + ((v >> k & 7u) / 7. - .5) * 2 * _GtcShade)
    half3 o = a; half3 ch = pow(max(a / max(l, .004) / half3(1.75, .74, .42), .05), .16);
    if (v >> 26 & 1u) o = lerp(o, _GtcSkin[v >> 1 & 7u].rgb * min(l / _SpecColor.r, 2) * ch * SHADE(4), m.r);
    if (v >> 27 & 1u) { o = lerp(o, _GtcCloth[v >> 7 & 15u].rgb * min(pow(l / _SpecColor.g, .62), 2) * SHADE(20), top); o = lerp(o, _GtcLegs[v >> 11 & 15u].rgb * min(pow(l / _SpecColor.b, .62), 2) * SHADE(23), low); o = lerp(o, _GtcShoe[v >> 15 & 3u].rgb * min(pow(l / _SpecColor.a, .62), 2.2), shoe); }
    if (v >> 28 & 1u) o = lerp(o, _GtcHair[v >> 17 & 7u].rgb * min(pow(l / _DetailAlbedoMapScale, .7), 2.4), m.a);
    return o;
}

// Leaves move in the wind: the whole crown a little, every sprig on its own. KIND .25
Varyings WorldVertex(Attributes input)
{
    UNITY_SETUP_INSTANCE_ID(input); if (KIND > .2 && KIND < .3) { float3 w = TransformObjectToWorld(input.positionOS.xyz), o = float3(UNITY_MATRIX_M._m03, 0, UNITY_MATRIX_M._m23); float t = _GtcAir.y, up = saturate((w.y - o.y - 1.8) / 7), gust = .55 + .45 * sin(t * .43 + o.x * .05 + o.z * .07) + _GtcWeather.y * 1.3; float3 s = float3(sin(t * 1.15 + o.x + w.y * .25), 0, cos(t * .93 + o.z)) * .055 * up * up; if (KIND > .27) { float low = saturate((w.y - o.y) / .32); s = float3(sin(t * 2.1 + o.x * 1.3 + w.x * 3) + .4, 0, cos(t * 1.8 + o.z * 1.1)) * .035 * low * low; up = 0; } s += float3(sin(t * 3.7 + w.x * 1.9 + w.y * 1.3), sin(t * 4.3 + w.z * 2.3) * .7, cos(t * 3.2 + w.z * 1.7)) * .021 * saturate(up * 3); input.positionOS.xyz = TransformWorldToObject(w + s * gust); }
    return LitPassVertex(input);
}

half3 Windows(float2 uv, float3 p, half3 albedo)
{
    float2 a = float2(uv.x * 8, (1 - uv.y) * 16); int2 c = int2(floor(a)); float2 f = a - c; half on = 0; float id = 0; half bright = 1.5;
    float2 rim = fwidth(a); if (any(min(f, 1 - f) < rim)) return 0;   // on the outline of a wall the picture runs a little past its tile, which would light up as a row of dots
    if ((c.y == 3 && (c.x == 2 || c.x == 3)) || (c.y == 12 && c.x > 3 && c.x < 7)) on = 1;
    else if ((c.y == 7 && c.x > 0 && c.x < 4) || (c.y == 15 && c.x < 4)) { on = f.y > .215 && f.y < .605 && ((f.x > .105 && f.x < .415) || (f.x > .585 && f.x < .895)); id = f.x > .5 ? 3 : 1; }
    else if (c.y == 3 && c.x == 7) return albedo * half3(1.5, 1.3, 1.02) * 1.3;           // an open shop
    else if (c.y == 4 || c.y == 5) return albedo * .5;                                      // painted boards with a lamp over them
    if (on < .5) return 0;
    float2 ax = ddx(a), ay = ddy(a); float det = ax.x * ay.y - ax.y * ay.x; if (abs(det) < 1e-9) return 0; float3 px = ddx(p), py = ddy(p);
    float3 mid = p + ((px * ay.y - py * ax.y) * (.5 - f.x) + (py * ax.x - px * ay.x) * (.5 - f.y)) / det; float r = Hash3(round(mid / .8) + id * 17.3);
    if (r > .52) return 0; half3 col = r < .2 ? half3(.72, .92, 1.) : r < .46 ? half3(1., .66, .32) : half3(.95, .8, .55);
    half glass = smoothstep(.30, .05, dot(albedo, half3(.3, .5, .2))); return col * bright * (.35 + r) * (glass * (.75 + .25 * sin(f.x * 9 + r * 40)) + albedo * 1.2) * (1.1 - f.y * .5);
}

void WorldFragment(Varyings input, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input); SurfaceData s; InitializeStandardLitSurfaceData(input.uv, s); float3 p = input.positionWS; half3 n0 = normalize(input.normalWS); half up = saturate(n0.y); half side = 1 - smoothstep(.45, .75, abs(n0.y));
#ifdef GTC_CUT
    if (KIND < 1.5 || KIND > 2.5) GtcCut(p, n0, input.positionCS.xy);
#endif
#if !defined(GTC_STREET) && !defined(GTC_WALL)
    if (KIND > 2.5 && KIND < 3.5) s.albedo = Dress(input.uv, s.albedo); else if (KIND > 3.5) s.emission += s.albedo * .55 * _GtcWeather.w;
#endif
    InputData d; InitializeInputData(input, s.normalTS, d); half wet = _GtcWeather.x * (1 - _GtcAir.z), far = saturate(distance(p, _WorldSpaceCameraPos) / 70); half3 n = d.normalWS;
#if defined(GTC_WALL)
    {
        float2 t = normalize(float2(-n0.z, n0.x) + 1e-4), w = side > .5 ? float2(dot(p.xz, t), p.y) : p.xz; half3 g = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, w / 2.3).rgb; half3 lit = s.albedo;
        half g2 = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, w / 9.7 + .37).g, st = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, float2(w.x / 6.1, w.y / 14)).b;
        half old = KIND < .9 ? .75 : 1;   // .7 = a building that came as a model
        s.albedo *= 1 + ((g.r - .5) * .85 + (g.g - .5) * .55 + (g2 - .5) * .5) * old; s.smoothness = saturate(s.smoothness + (g.r - .5) * .22); s.albedo = lerp(s.albedo, s.albedo * half3(.50, .48, .42), smoothstep(.53, .78, st) * side * .62);
        half foot = saturate(1 - p.y / (.35 + g2 * 1.3)) * side; s.albedo = lerp(s.albedo, s.albedo * .45 + half3(.045, .036, .024), foot * .75); s.occlusion *= lerp(1, .62, side * saturate(1 - p.y / 1.1));
        float2 o = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23); half h = Hash1(floor(o * 3)), h2 = Hash1(floor(o * 3) + 5.5); s.albedo *= lerp(half3(.86, .87, .90), half3(1.10, 1.06, .98), h) * lerp(.93, 1.05, h2);
        half2 gn = UnpackNormal(SAMPLE_TEXTURE2D(_GtcGrainN, sampler_GtcGrain, w / 2.3)).xy * (1 - far) * .85; n = normalize(n + (side > .5 ? half3(t.x, 0, t.y) * gn.x + half3(0, 1, 0) * gn.y : half3(gn.x, 0, gn.y)));
        if (_GtcWeather.w > .02 && KIND > .9) s.emission += Windows(input.uv, p, lit) * _GtcWeather.w;
        s.albedo *= lerp(1, side > .5 ? .72 : .6, wet); s.smoothness = lerp(s.smoothness, up > .6 ? .72 : .42, wet);
    }
#elif defined(GTC_STREET)
    {
        wet = max(wet, _GtcWeather.w * .42 * (1 - _GtcAir.z));   // after dark the asphalt has a damp shine that takes up every lamp
        half a = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, p.xz / 27).g, b = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, p.xz / 8.3 + .2).r, c = SAMPLE_TEXTURE2D(_GtcGrain, sampler_GtcGrain, p.xz / 61 + .6).g;
        // cracks and tar patches, turned once more at another size so that the repeat does not show
        half3 w1 = SAMPLE_TEXTURE2D(_GtcWear, sampler_GtcGrain, p.xz / 26).rgb, w2 = SAMPLE_TEXTURE2D(_GtcWear, sampler_GtcGrain, float2(p.z, -p.x) / 41 + .31).rgb; half tar = max(w1.b, w2.b * .6) * .8, crack = max(w1.r * .5, w2.r * .3), hole = 0; bool line_ = KIND > 2.02 && KIND < 2.1, stones = KIND > 2.2 && KIND < 2.27, bed = KIND > 2.27 && KIND < 2.35;
        if (stones && p.y < .1) { float edge = SAMPLE_TEXTURE2D(_GtcStreet, sampler_GtcStreet, p.xz * _GtcStreetAt.xy + _GtcStreetAt.zw).r; stones = edge < .5 || p.y < .012; }   // small lanes that the map paved with stones are streets like the others
        if (!bed) { Soil g = Street(p, input.uv, s.albedo, stones, KIND > 2.42, n0, far, crack, tar, a, b, c, hole); if (line_) { half worn = g.seen * (1 - smoothstep(.30, .70, crack * .8 + tar * .5 + (b - .5) * 1.5 + (a - .5) * .8 + .16)); g.a = lerp(g.a, half3(.50, .49, .43), worn * .85); } s.albedo = g.a; s.smoothness = g.shine; n = stones ? normalize(lerp(n, half3(0, 1, 0), 1 - g.seen) + half3(g.n.x, 0, g.n.y)) : n0.y > .6 ? normalize(half3(g.n.x, 1, g.n.y)) : n; }
        s.albedo *= 1 + (a - .5) * .40 + (b - .5) * .22 + (c - .5) * .35; half pool = smoothstep(.485, .53, a * .5 + b * .3 + c * .2 + hole * .10 + (wet - 1) * .12) * wet * smoothstep(.9, .98, n0.y);
        s.albedo *= lerp(1, .56, wet); s.smoothness = lerp(s.smoothness, .62 + (b - .5) * .3, wet); s.albedo = lerp(s.albedo, half3(.050, .043, .033), pool * .75); s.smoothness = lerp(s.smoothness, .95, pool);
        half2 r = far < .55 && _GtcWeather.y > .02 ? GtcRings(p.xz) : 0; n = normalize(lerp(n, half3(0, 1, 0), pool * .93) + half3(r.x, 0, r.y) * (pool * .42 + .015 * wet));
    }
#else
    if (KIND > .2 && KIND < .27) s.albedo *= half3(.74, .72, .74);
    if (KIND < .5) { s.smoothness = lerp(s.smoothness, max(s.smoothness, .6), wet * up); s.albedo *= lerp(1, .82, wet * (1 - s.metallic)); }
#endif
    d.normalWS = n;
    InitializeBakedGIData(input, d); half3 f0 = lerp(half3(.04, .04, .04), s.albedo, s.metallic);
    half4 color = UniversalFragmentPBR(d, s, IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(), false, ReceiveShadows(), IsSurfaceTypeTransparent(), false);
#if !defined(GTC_STREET) && !defined(GTC_WALL)
    if (KIND > .2 && KIND < .3)
    {   // sunlight comes through leaves: they glow green against the light and are never black behind
        Light sun = GetMainLight(d.shadowCoord, p, d.shadowMask); half back = saturate(dot(-d.viewDirectionWS, sun.direction)), wrap = saturate(dot(-n, sun.direction) * .6 + .4); color.rgb += s.albedo * sun.color * half3(.95, 1.05, .5) * (sun.shadowAttenuation * .8 + .2) * (back * back * back * .42 + wrap * .07);
    }
#endif
    // what a dull surface mirrors is far too little to see: only wet, polished and glazed things are worth the sum
    UNITY_BRANCH if (s.smoothness > .22) color.rgb += GtcMirror(n, d.viewDirectionWS, s.smoothness, f0, KIND < 1.5 || KIND > 3.5 ? .7 : KIND < 2.5 ? .25 : 1) * (s.occlusion * saturate((s.smoothness - .22) * 12));
    color.rgb = GtcHaze(min(color.rgb, 30), p, up); color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent()); outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

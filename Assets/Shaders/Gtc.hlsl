// Sky, haze and weather shared by everything in the game, so that puddles, sea, fog and sky always agree. Values come from DayNight.cs.
#ifndef GTC_INCLUDED
#define GTC_INCLUDED
float4 _GtcTop, _GtcMid, _GtcLow, _GtcGlow, _GtcSunCol, _GtcAmb, _GtcCloudLit, _GtcCloudDark;
float4 _GtcSun, _GtcMoon;      // direction towards it, w = brightness
float4 _GtcWeather;            // x wet ground, y falling rain, z overcast, w night
float4 _GtcAir;                // x haze per metre, y seconds, z indoors, w lightning
float4 _GtcFocus;              // whom the camera follows, w = how far along the line of sight things may vanish
void GtcCut(float3 p, half3 n, float2 pixel)
{
    if (_GtcFocus.w < .02) return; float3 a = _GtcFocus.xyz - _WorldSpaceCameraPos, q = p - _WorldSpaceCameraPos; float L = length(a), t = dot(q, a) / max(L * L, .01); if (t < -.15 || t > _GtcFocus.w) return;
#ifdef GTC_WALL
    if (abs(n.y) < .5 && abs(dot(n, a / max(L, .1))) < .28) return;   // a wall beside the way stays
#endif
    float ts = saturate(t); float r = length(q - a * ts), R = lerp(.72, 1.05, ts); float k = smoothstep(R * .72, R, r); clip(k - .04 - .94 * frac(52.9829189 * frac(dot(floor(pixel), float2(.06711056, .00583715)))));
}
TEXTURE2D(_GtcGrain); TEXTURE2D(_GtcGrainN); TEXTURE2D(_GtcClouds); TEXTURE2D(_GtcSea); TEXTURE2D(_GtcSeaN); TEXTURE2D(_GtcWear);
SAMPLER(sampler_GtcGrain); SAMPLER(sampler_GtcClouds); SAMPLER(sampler_GtcSea);

float Hash1(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Hash3(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }

// the sky without clouds or discs: also the colour of the haze and of blurred reflections
half3 GtcSky(float3 d)
{
    float h = saturate(d.y); half3 c = lerp(_GtcLow.rgb, _GtcMid.rgb, smoothstep(0., .2, pow(h, .82))); c = lerp(c, _GtcTop.rgb, smoothstep(.06, .8, h));
    float s = saturate(dot(d, _GtcSun.xyz) * .5 + .5), k = (1 - _GtcWeather.z * .92); half3 g = _GtcGlow.rgb * k; float low = 1 - saturate(h * 2.4);
    c += g * (pow(s, 5) * .16 * low + pow(s, 22) * .30 + pow(s, 160) * .55);
    return c + _GtcAir.w * half3(.55, .6, .75);
}
float _GtcUnder, _GtcUnderDepth;   // 1 while the camera is under water
half3 GtcDeep(float3 d) { half depthK = saturate(_GtcUnderDepth / 8.0); half3 l = _GtcAmb.rgb * .9 + _GtcSunCol.rgb * saturate(_GtcSun.w) * saturate(_GtcSun.y + .25) * .35; half3 col = lerp(half3(.010, .095, .115), half3(.045, .32, .34), saturate(d.y * .55 + .45)); return l * col * lerp(1.0, .58, depthK); }
half3 GtcHaze(half3 c, float3 p, half up = 1)
{
    if (_GtcUnder > .5)
    {
        float3 u = p - _WorldSpaceCameraPos; float m = length(u); u /= max(m, .001);
        float2 p1 = p.xz * .21 + float2(_GtcAir.y * .035, -_GtcAir.y * .022);
        float2 p2 = float2(p.x * .16 - p.z * .19, p.x * .19 + p.z * .16) + float2(-_GtcAir.y * .028, _GtcAir.y * .031);
        half r1 = SAMPLE_TEXTURE2D(_GtcSea, sampler_GtcSea, p1).g;
        half r2 = SAMPLE_TEXTURE2D(_GtcSea, sampler_GtcSea, p2).b;
        half c1 = pow(saturate(1 - abs(r1 - .5) * 4.8), 2.5);
        half c2 = pow(saturate(1 - abs(r2 - .5) * 4.8), 2.5);
        half net = saturate(c1 * .7 + c2 * .7 + c1 * c2 * 1.4) * saturate(up * 1.4 - .2) * saturate(1 + p.y * .10) * saturate(_GtcSun.w);
        half dens = lerp(.078, .12, saturate(_GtcUnderDepth / 8.0));
        half3 tint = lerp(half3(.38, .78, .78), half3(.22, .56, .62), saturate(_GtcUnderDepth / 10.0));
        return lerp(c * tint * (1 + net * 1.15), GtcDeep(u), 1 - exp(-m * dens));
    }
    float3 v = p - _WorldSpaceCameraPos; float d = length(v); if (_GtcAir.z > .5) return c; v /= max(d, .001); float f = 1 - exp(-pow(d * _GtcAir.x, 1.25)); f *= lerp(1, .55, saturate(v.y * 2)); UNITY_BRANCH if (f < .004) return c;   // a few steps away the air is clear
    half3 air = GtcSky(float3(v.x, max(v.y, 0) * .6 + .01, v.z)); half t = saturate(dot(v, _GtcSun.xyz)); air += _GtcGlow.rgb * (t * t * t * t) * .22 * saturate(_GtcSun.w) * (1 - _GtcWeather.z);   // smoke between here and there lights up against a low sun
    return lerp(c, air, f);
}
// what a shiny surface sees: open sky above, darker walls towards the horizon
half3 GtcMirror(half3 n, half3 v, half smooth, half3 f0, half walls)
{
    half3 r = reflect(-v, n); half blur = 1 - smooth; float az = atan2(r.x, r.z); half3 q = SAMPLE_TEXTURE2D_LOD(_GtcGrain, sampler_GtcGrain, float2(az * .72, .31), 1 + blur * 7).rgb, m = SAMPLE_TEXTURE2D_LOD(_GtcGrain, sampler_GtcGrain, float2(az * 2.1, r.y * 1.4 + .2), 2 + blur * 6).rgb;
    half line_ = lerp(.0, .13 + (q.g - .5) * .55, saturate(.35 + walls)), soft = .012 + blur * .5 + .3 * walls * blur, open = smoothstep(line_ - soft, line_ + soft, r.y); half3 sky = GtcSky(float3(r.x, max(r.y, .02), r.z)), sun = _GtcSunCol.rgb * saturate(_GtcSun.w) * (1 - _GtcWeather.z);
    half lit = saturate(dot(normalize(float3(-r.x, .25, -r.z)), _GtcSun.xyz)); half3 street = r.y < 0 ? _GtcAmb.rgb * .20 + sun * .09 : (_GtcAmb.rgb * .34 + sun * .24 * lit) * (.55 + m.r * .9) * half3(1.04, 1, .93); street = lerp(street, _GtcAmb.rgb * .26 + sun * .1, blur); half3 c = lerp(street, sky, open);
    half f = pow(1 - saturate(dot(n, v)), 5); return c * (f0 + (max(smooth.xxx, f0) - f0) * f) * smooth * smooth * lerp(1, .22, _GtcAir.z);
}
// expanding rings where drops hit standing water
half2 GtcRings(float2 p)
{
    half2 o = 0; for (int i = 0; i < 2; i++)
    {
        float2 q = p * (i ? 2.1 : 1.4) + i * 7.7, c = floor(q), f = frac(q) - .5; float t = _GtcAir.y * 1.3 + Hash1(c) * 9, n = floor(t); t = frac(t); f -= (float2(Hash1(c + n), Hash1(c - n * 1.7)) - .5) * .6;
        float d = length(f), w = sin((d - t * .42) * 46) * smoothstep(.06, 0, abs(d - t * .42)) * (1 - t); o += f / max(d, .01) * w;
    }
    return o * _GtcWeather.y;
}
#endif

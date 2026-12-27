Shader "GTC/Sea"
{
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gtc.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };           // uv.x metres from the sea wall, uv.y metres along it
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 uv : TEXCOORD1; };
            float Swell(float2 p, float d)
            {
                float t = _GtcAir.y, rough = 1 + _GtcWeather.z * .9; float h = sin(dot(p, float2(.21, .11)) + t * 1.05) * .5 + sin(dot(p, float2(-.13, .27)) + t * 1.25 + 1) * .32 + sin(dot(p, float2(.34, -.22)) + t * 1.6 + 2) * .18;
                return h * lerp(.10, .34, smoothstep(4, 60, d)) * rough * smoothstep(260, 120, d) + sin(d * .33 + t * 1.1) * .10 * smoothstep(40, 8, d);
            }
            V Vert(A v) { V o; float3 w = v.p.xyz; float h = Swell(w.xz, v.uv.x); w.y += h; o.ws = w; o.cs = TransformWorldToHClip(w); o.uv = float3(v.uv, h); return o; }
            half4 Frag(V i) : SV_Target
            {
                float t = _GtcAir.y, dist = distance(i.ws, _WorldSpaceCameraPos), d = i.uv.x; float2 p = i.ws.xz; half3 v = normalize(_WorldSpaceCameraPos - i.ws); half blur = saturate(dist / 420), rough = 1 + _GtcWeather.z * .7;
                #define N2(q) (UnpackNormal(SAMPLE_TEXTURE2D(_GtcSeaN, sampler_GtcSea, q)).xy)
                #define ROT2(q, c, s) float2((q).x * (c) - (q).y * (s), (q).x * (s) + (q).y * (c))
                float2 warp = float2(sin(p.y * .011 + t * .045), cos(p.x * .013 - t * .038)) * 3.8;
                float2 p1 = ROT2(p, .7986, .6018), p2 = ROT2(p + warp, -.3907, .9205), p3 = ROT2(p - warp * 1.6, -.8572, -.5150);
                half farMid = 1 - saturate(dist / 850) * .72;
                half2 w = N2(p / 13 + t * float2(.030, .021)) * .52 * (1 - blur)
                        + N2(p1 / 37 - t * float2(.012, .016)) * .58 * (1 - blur * .6)
                        + N2(p2 / 151 + t * float2(.004, .005)) * .46 * farMid
                        + N2(p3 / 640 - t * float2(.0009, -.0006)) * .34 * blur;
                half3 n = normalize(half3(w.x * .55 * rough, 1.25, w.y * .55 * rough)); if (_GtcWeather.y > .02 && dist < 45) { half2 r = GtcRings(p * .8); n = normalize(n + half3(r.x, 0, r.y) * .25); }
                if (_GtcUnder > .5)
                {   // from below: a bright round window straight up, a dim mirror further out
                    half up = saturate(-v.y + w.x * .10 + i.uv.z * .1), win = smoothstep(.52, .78, up); float3 out_ = normalize(float3(-v.x * 1.33 + w.x * .4, max(.12, -v.y), -v.z * 1.33 + w.y * .4)); half3 u = lerp(GtcDeep(half3(0, .35, 0)) * (1 + w.x * .8), GtcSky(out_) * half3(.62, .95, .95) + _GtcSunCol.rgb * _GtcSun.w * pow(saturate(dot(out_, _GtcSun.xyz)), 90) * 2, win); return half4(GtcHaze(u, i.ws), 1);
                }
                half day = saturate(dot(_GtcAmb.rgb, .5)); half3 light = _GtcAmb.rgb * .75 + _GtcSunCol.rgb * _GtcSun.w * saturate(_GtcSun.y) * .9;
                half3 body = lerp(half3(.115, .105, .070), half3(.030, .068, .070), smoothstep(6, 140, d)) * light; body *= 1 + (i.uv.z) * .8 + w.x * .3;
                half nv = saturate(dot(n, v)); half f = .02 + .98 * pow(1 - nv, 5) * lerp(1, .62, blur); half3 r = reflect(-v, n); r.y = abs(r.y); half3 c = lerp(body, GtcSky(normalize(r + half3(0, .03, 0))), saturate(f));
                half gl = pow(saturate(dot(normalize(r), _GtcSun.xyz)), lerp(420, 60, blur)); c += _GtcSunCol.rgb * _GtcSun.w * gl * lerp(5, 1.6, blur) * (1 - _GtcWeather.z); half gm = pow(saturate(dot(normalize(r), _GtcMoon.xyz)), 160); c += half3(.7, .8, 1) * gm * .5 * _GtcWeather.w * _GtcMoon.w * (1 - _GtcWeather.z);
                // foam: lines rolling in to the rocks, a churned edge, whitecaps in bad weather (rotated to hide tiling)
                half fa = SAMPLE_TEXTURE2D(_GtcSea, sampler_GtcSea, p1 / 6.5 + w * .02 + t * float2(.011, .007)).g;
                half fb = SAMPLE_TEXTURE2D(_GtcSea, sampler_GtcSea, p2 / 23 - t * float2(.006, -.004)).g;
                half nz = SAMPLE_TEXTURE2D(_GtcSea, sampler_GtcSea, p3 / 90).b;
                half roll = pow(saturate(sin(d * .33 + t * 1.1 + nz * 5) * .5 + .5), 7) * smoothstep(52, 14, d) * smoothstep(.30, .62, nz + .12); half edge = smoothstep(9.5 + sin(t * 1.1 + nz * 8) * 1.4, 3.5, d); half caps = smoothstep(.55, .8, fb + i.uv.z * .7) * (_GtcWeather.z * .6 + .12) * (1 - blur) * smoothstep(20, 60, d);
                half foam = saturate((roll * 1.1 + edge * 1.25 + caps) * smoothstep(.28, .62, fa * .7 + fb * .4)); c = lerp(c, light * .62 + GtcSky(half3(0, 1, 0)) * .1, foam * .85);
                return half4(GtcHaze(c, i.ws), 1);
            }
            ENDHLSL
        }
    }
}

Shader "GTC/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gtc.hlsl"
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half Cloud(float2 q) { return SAMPLE_TEXTURE2D_LOD(_GtcClouds, sampler_GtcClouds, q * float2(.25, 1), 0).b; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); if (_GtcUnder > .5) return half4(GtcDeep(d), 1); half3 c = GtcSky(d); float night = _GtcWeather.w, over = _GtcWeather.z, t = _GtcAir.y; float cover = 0;
                float s = dot(d, _GtcSun.xyz), m = dot(d, _GtcMoon.xyz);
                if (d.y > 0)
                {
                    // the photographed clouds go right round the horizon and drift slowly
                    float2 uv = float2(atan2(d.x, d.z) * .1591549 + t * .00022, asin(saturate(d.y)) * .6366198); half4 k = SAMPLE_TEXTURE2D_LOD(_GtcClouds, sampler_GtcClouds, uv, 0); half fair = k.r * (1 - over) * smoothstep(0, .05, d.y);
                    half silver = pow(saturate(s * .5 + .5), 14); half3 cl = lerp(_GtcCloudDark.rgb * 1.05, _GtcCloudLit.rgb * 1.12, smoothstep(.08, .86, k.g)) + _GtcGlow.rgb * silver * (.25 + .5 * k.g); c = lerp(c, lerp(cl, _GtcLow.rgb, .55 * smoothstep(.22, .02, d.y)), fair * .94); cover = fair;
                    // monsoon ceiling, two layers sliding over each other
                    float2 q = d.xz / (d.y + .16); half a = Cloud(q * .10 + t * float2(.0016, .0009)), b = Cloud(q * .29 + t * float2(.0034, .0015) + .4), e = Cloud(q * .8 - t * .004); half dens = a * .55 + b * .32 + e * .13;
                    half3 storm = lerp(_GtcCloudDark.rgb * .72, _GtcMid.rgb * 1.08, smoothstep(.36, .66, dens)) + _GtcAir.w * smoothstep(.4, .7, a) * half3(1.6, 1.7, 2.1); half ceil = saturate(over * 1.25 - (dens - .5) * .5 * (1 - over)) * smoothstep(0, .22, d.y); c = lerp(c, storm, ceil); cover = max(cover, ceil);
                    float3 g = d * 170; float3 cell = floor(g); float r = Hash3(cell); float star = r > .986 ? smoothstep(.36, 0, length(frac(g) - .5)) * (r - .986) * 70 * (.75 + .25 * sin(t * 3 + r * 900)) : 0; c += star * night * smoothstep(.08, .5, d.y) * (1 - cover) * .7;
                }
                float open = (1 - cover * .96); c += _GtcSunCol.rgb * _GtcSun.w * (smoothstep(.99985, .99993, s) * 5.5 + pow(saturate(s), 2600) * 1.4 + pow(saturate(s), 260) * .18) * open;
                {   // the ring that thin high ice draws round the sun, red inside and blue outside, and two small ones of dust close to it
                    float a = acos(clamp(s, -1, 1)), k = _GtcSun.w * open; half3 r1 = half3(smoothstep(.022, 0, abs(a - .372)), smoothstep(.024, 0, abs(a - .384)), smoothstep(.030, 0, abs(a - .398))); float tail = a > .384 ? exp((.384 - a) * 7) * .35 : 0;
                    c += _GtcSunCol.rgb * (r1 * .085 + tail * .05) * k * smoothstep(-.02, .12, d.y) * (.65 + .35 * sin(atan2(d.x, d.z) * 9)); float q = a / .045; c += _GtcSunCol.rgb * k * .16 * (half3(1, .86, .66) * exp(-pow(q - 1.25, 2) * 9) + half3(.8, .84, 1) * .5 * exp(-pow(q - 2.3, 2) * 7));
                }
                float3 mx = normalize(cross(_GtcMoon.xyz, float3(0, 1, .01))), my = cross(mx, _GtcMoon.xyz); float2 mp = float2(dot(d, mx), dot(d, my)) / .0165; float disc = m > 0 ? smoothstep(1., .94, length(mp)) : 0;
                half sea = SAMPLE_TEXTURE2D_LOD(_GtcClouds, sampler_GtcClouds, mp * float2(.08, .32) + .3, 0).b; c += night * _GtcMoon.w * open * (disc * lerp(.45, 1., smoothstep(.35, .6, sea)) * half3(1., .96, .86) * 1.7 + (m > 0 ? pow(m, 900) * .22 + pow(m, 60) * .045 : 0) * half3(.8, .86, 1.));
                return half4(c + (Hash1(i.cs.xy + frac(t)) - .5) / 220, 1);
            }
            ENDHLSL
        }
    }
}

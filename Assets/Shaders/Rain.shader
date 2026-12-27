Shader "GTC/Rain"
{
    // One mesh of quads that always surrounds the camera: falling streaks (uv.z 0) and splashes on the ground (uv.z 1)
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gtc.hlsl"
            struct A { float4 p : POSITION; float4 uv : TEXCOORD0; };            // p = three random numbers, uv = corner, kind, random
            struct V { float4 cs : SV_POSITION; float4 uv : TEXCOORD0; nointerpolation half3 c : TEXCOORD1; };
            V Vert(A v)
            {
                V o; o.c = GtcSky(float3(0, .35, 0)) * .95 + .10 + _GtcSunCol.rgb * _GtcSun.w * .12; float t = _GtcAir.y; float3 cam = _WorldSpaceCameraPos, w; float2 c = v.uv.xy; float a; float on = step(v.uv.w, _GtcWeather.y);
                if (v.uv.z < .5)
                {
                    float3 box = float3(26, 15, 26), vel = float3(1.3, -(9.5 + v.uv.w * 3), .7); w = v.p.xyz * box + vel * t; w = cam + (frac((w - cam) / box) - .5) * box; float3 to = w - cam; float dist = length(to); float3 ax = normalize(vel), sd = normalize(cross(ax, to)); 
                    w += ax * (c.y - .5) * (.42 + v.uv.w * .3) + sd * (c.x - .5) * (.007 + dist * .0021); a = smoothstep(.5, 2.2, dist) * smoothstep(13, 8, dist) * .62;
                }
                else
                {
                    float2 box = 22; float k = t * 3.1 + v.uv.w * 40, n = floor(k), f = frac(k); w = 0; w.xz = v.p.xz * box + float2(Hash1(float2(n, v.p.x * 91)), Hash1(float2(n, v.p.z * 77))) * box; w.xz = cam.xz + (frac((w.xz - cam.xz) / box) - .5) * box; w.y = .075;
                    float dist = distance(w, cam), size = .03 + f * .10; float3 rt = UNITY_MATRIX_V[0].xyz; w += rt * (c.x - .5) * size * 1.5 + float3(0, 1, 0) * c.y * size * (1.1 - f * .4); a = (1 - f) * smoothstep(11, 6, dist) * .55 * step(cam.y, 14);
                }
                o.uv = float4(c, v.uv.z, a * on); o.cs = TransformWorldToHClip(w); if (on < .5 || _GtcAir.z > .5) o.cs = float4(2, 2, 2, 1); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 c = i.c; half a;
                if (i.uv.z < .5) a = (1 - abs(i.uv.x * 2 - 1)) * smoothstep(0, .25, i.uv.y) * smoothstep(1, .6, i.uv.y);
                else { float2 q = float2(i.uv.x * 2 - 1, i.uv.y); float d = length(q * float2(1, 1.1)); a = smoothstep(.28, 0, abs(d - .72)) * smoothstep(0, .08, i.uv.y) * (.5 + .5 * step(.35, frac(atan2(q.y, q.x) * 2.6))); }
                return half4(c, a * i.uv.w);
            }
            ENDHLSL
        }
    }
}

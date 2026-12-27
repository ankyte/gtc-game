Shader "GTC/Dust"
{
    // Motes that hang in the air round the camera and light up against the sun
    SubShader
    {
        Tags { "Queue" = "Transparent+15" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" } Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gtc.hlsl"
            float _GtcDust;
            struct A { float4 p : POSITION; float4 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 c : TEXCOORD1; };
            V Vert(A v)
            {
                V o; float t = _GtcAir.y; bool sub = _GtcUnder > .5;
                float3 cam = _WorldSpaceCameraPos, box = sub ? float3(10, 6, 10) : float3(13, 7, 13);
                float3 drift = sub ? float3(.06, .30, .04) * t + .28 * float3(sin(t * .7 + v.uv.w * 40), sin(t * .5 + v.uv.w * 90) * .3, cos(t * .6 + v.uv.w * 60)) : float3(.16, -.03, .09) * t + .35 * float3(sin(t * .31 + v.uv.w * 40), sin(t * .43 + v.uv.w * 90), cos(t * .27 + v.uv.w * 60));
                float3 w = v.p.xyz * box + drift; w = cam + (frac((w - cam) / box) - .5) * box; float3 to = w - cam; float d = length(to); to /= max(d, .01); float2 q = v.uv.xy - .5;
                w += (UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y) * (sub ? (.010 + v.uv.z * .018) : (.007 + v.uv.z * .012));
                float s = saturate(dot(to, _GtcSun.xyz) * .5 + .5);
                float a = sub ? smoothstep(.4, 1.4, d) * smoothstep(5.5, 2.5, d) * (.32 + .28 * sin(t * 2.1 + v.uv.w * 77)) : smoothstep(.5, 1.6, d) * smoothstep(6.4, 3.5, d) * (.12 + pow(s, 6) * 1.6) * (.6 + .4 * sin(t * 1.7 + v.uv.w * 77));
                o.c = (sub ? half3(.45, .88, .92) : _GtcSunCol.rgb) * a * _GtcDust; o.uv = q * 2; o.cs = TransformWorldToHClip(w); if (_GtcDust < .01) o.cs = float4(2, 2, 2, 1); return o;
            }
            half4 Frag(V i) : SV_Target { half h = saturate(1 - dot(i.uv, i.uv)); return half4(i.c * h * h, 0); }
            ENDHLSL
        }
    }
}

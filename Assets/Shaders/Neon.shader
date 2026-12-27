Shader "GTC/Neon"
{
    // Signs of bent glass tube. By day the tubes are pale and dead, after dark they burn, some of them not very steadily.
    Properties { _BaseMap("Signs", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Gtc.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; half3 n : TEXCOORD2; half on : TEXCOORD3; };
        V Vert(A i)
        {
            UNITY_SETUP_INSTANCE_ID(i); V o; o.w = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.w); o.uv = i.uv; o.n = TransformObjectToWorldNormal(i.n);
            float3 at = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23); float h = Hash3(floor(at * 3)), t = _GtcAir.y; half on = smoothstep(.12 + h * .25, .3 + h * .3, _GtcWeather.w + _GtcWeather.z * .3);
            if (h > .86) on *= .35 + .65 * step(.22, frac(sin(floor(t * 11) + h * 90) * 43.7)) * step(.3, frac(t * .13 + h * 7)); else on *= .94 + .06 * sin(t * 50 + h * 40); o.on = on; return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target
            {
                half3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; half l = max(t.r, max(t.g, t.b)); half3 day = half3(.028, .028, .032) + smoothstep(.55, .95, l) * lerp(t, .7, .55) * .55;
                half3 c = day * (_GtcAmb.rgb * 1.1 + _GtcSunCol.rgb * _GtcSun.w * .22 * saturate(dot(i.n, _GtcSun.xyz) + .3)); c += t * t * (1.6 + 3.4 * smoothstep(.6, 1, l)) * i.on; return half4(GtcHaze(c, i.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}

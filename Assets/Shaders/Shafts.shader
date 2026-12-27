Shader "Hidden/GTC/Shafts"
{
    // Light that streams past roofs and trees when the sun is low: the open sky round the sun, smeared away from it, laid over the picture
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Gtc.hlsl"
        float4 _GtcShaft;   // strength, reach, -, -
        float2 SunAt() { float4 c = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + _GtcSun.xyz * 900, 1)); float2 n = c.xy / max(c.w, .001) * .5 + .5; 
        #if UNITY_UV_STARTS_AT_TOP
            n.y = 1 - n.y;
        #endif
            return n; }
        half4 Smear(float2 uv, float reach) { float2 step = (SunAt() - uv) * reach / 8; half3 c = 0; half w = 0; float2 p = uv; for (int i = 0; i < 8; i++) { half k = 1 - i * .085; c += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, p, 0).rgb * k; w += k; p += step; } return half4(c / w, 1); }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float z = SampleSceneDepth(i.texcoord);
                #if UNITY_REVERSED_Z
                half sky = z < 1e-6 ? 1 : 0;
                #else
                half sky = z > .999999 ? 1 : 0;
                #endif
                float3 w = ComputeWorldSpacePosition(i.texcoord, UNITY_REVERSED_Z ? .0001 : .9999, UNITY_MATRIX_I_VP), d = normalize(w - _WorldSpaceCameraPos); half s = saturate(dot(d, _GtcSun.xyz)); float2 e = min(i.texcoord, 1 - i.texcoord); return half4((sky * (pow(s, 40) * .55 + pow(s, 300) * .75)).xxx * smoothstep(0, .03, min(e.x, e.y)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return Smear(i.texcoord, .82); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return Smear(i.texcoord, .12); }
            ENDHLSL
        }
        Pass
        {
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { half3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0).rgb; return half4(c * _GtcSunCol.rgb * _GtcShaft.x, 0); }
            ENDHLSL
        }
    }
}

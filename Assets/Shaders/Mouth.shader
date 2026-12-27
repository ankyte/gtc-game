// The open top of a gutter. Nothing is drawn: it only marks the pixels where the ground must not cover the hole. World.shader leaves them out for ground materials.
Shader "GTC/Mouth"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-70" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } ZWrite Off ColorMask 0 Cull Off Stencil { Ref 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID }; struct B { float4 p : SV_POSITION; };
            B V(A i) { UNITY_SETUP_INSTANCE_ID(i); B o; o.p = TransformObjectToHClip(i.p.xyz); return o; }
            half4 F(B i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}

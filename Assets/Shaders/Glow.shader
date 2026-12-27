Shader "GTC/Glow"
{
    // The bloom of a lamp in thick air, as a card that always faces the camera. The matrix of each instance carries everything:
    // last column = place, _m00 = size, _m01 _m11 _m21 = colour, _m22 = 1 for a cone of light under a street lamp of that height
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" } Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gtc.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 uv : TEXCOORD0; half3 c : TEXCOORD1; };
            V Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i); V o; float4x4 m = UNITY_MATRIX_M; float3 at = float3(m._m03, m._m13, m._m23), cam = _WorldSpaceCameraPos; float size = m._m00, cone = m._m22; float2 q = i.p.xy; float3 to = cam - at; float d = length(to); to /= max(d, .01);
                float3 w; if (cone > .5) { float3 side = normalize(cross(float3(0, 1, 0), float3(to.x, 0, to.z) + 1e-4)); float dn = .5 - q.y; w = at + side * q.x * size * lerp(.10, 1, dn) - float3(0, dn * cone, 0); }
                else w = at + to * min(.45, d * .3) + (UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y) * size * (1 + d * .006);
                o.cs = TransformWorldToHClip(w); o.uv = float3(q * 2, cone); float thick = 1 + _GtcWeather.y * .38; o.c = float3(m._m01, m._m11, m._m21) * exp(-d * _GtcAir.x * 1.3) * smoothstep(.4, 2.2, d) * (cone > .5 ? thick * smoothstep(2, 9, d) : thick); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half a; if (i.uv.z > .5) { half x = 1 - abs(i.uv.x); half dn = .5 - i.uv.y * .5; a = x * x * (3 - 2 * x) * pow(1 - dn, 1.6) * smoothstep(0, .02, dn) * .5; }
                else { half r = length(i.uv.xy); half h = saturate(1 - r); half star = saturate(1 - abs(i.uv.y) * 26) * saturate(1 - abs(i.uv.x)); a = h * h * h * .45 + pow(h, 14) * 1.25 + star * star * .18; }
                return half4(i.c * a, 0);
            }
            ENDHLSL
        }
    }
}

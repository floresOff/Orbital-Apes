Shader "Orbital Apes/Surface Plain"
{
    Properties
    {
        [HideInInspector] _Chunk("Chunk", Float) = 0
        [HideInInspector] _OffsetHigh("Offset high", Vector) = (0,0,0,0)
        [HideInInspector] _OffsetLow("Offset low", Vector) = (0,0,0,0)
        [HideInInspector] _Pivot("Pivot and tick", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlanetVert
            #pragma fragment Frag
            #include "PlanetVertex.hlsl"

            half4 Frag(PlanetVaryings i) : SV_Target
            {
                float lambert = saturate(dot(normalize(i.normal), normalize(float3(.3, .7, -.6))));
                return half4(lerp(half3(.14,.08,.04), half3(.88,.52,.24), lambert), 1);
            }
            ENDHLSL
        }
    }
}

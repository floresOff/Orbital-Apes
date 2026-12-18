Shader "Orbital Apes/BodyId"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back ZTest LEqual ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Position
            #pragma fragment Id
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Subject;
            CBUFFER_END
            float4 Position(float3 p:POSITION):SV_POSITION{return TransformObjectToHClip(p);}
            float4 Id():SV_Target{return float4(_Subject,0,0,1);}
            ENDHLSL
        }
    }
}

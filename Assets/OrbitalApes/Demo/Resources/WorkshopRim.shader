Shader "Orbital Apes/Workshop Rim"
{
    Properties { _Tint("Stage",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+40" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            float4 Vert(float3 p:POSITION,float3 n:NORMAL):SV_POSITION
            {
                float4 clipPos=TransformObjectToHClip(p);
                float3 viewNormal=TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                float2 direction=viewNormal.xy*rsqrt(max(dot(viewNormal.xy,viewNormal.xy),.04));
                float width=clamp(_ScaledScreenParams.y/540,1.35,3.8);
                clipPos.xy+=direction*(2*width/_ScaledScreenParams.xy)*clipPos.w;
                return clipPos;
            }
            half4 Frag():SV_Target {return half4(_Tint.rgb,1);}
            ENDHLSL
        }
    }
}

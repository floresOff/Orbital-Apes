Shader "Orbital Apes/Ground contact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-90" }
        Pass
        {
            Cull Off ZWrite Off Blend DstColor Zero
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float2 corner:TEXCOORD0;
            };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.corner=p.xz;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float d=dot(i.corner,i.corner);
                float soft=(1-smoothstep(.04,1,d))*.22;
                float inner=(1-smoothstep(.02,.36,d))*.39;
                return half4(1-float3(1,.94,.87)*(soft+inner),1);
            }
            ENDHLSL
        }
    }
}

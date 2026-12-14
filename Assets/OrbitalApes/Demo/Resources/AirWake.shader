Shader "Orbital Apes/Hot flow"
{
    Properties { _Flow("Flux, time, speed",Vector)=(0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Flow;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(float3 v:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                v.z=min(0,v.z)+max(0,v.z)*(.25+.75*_Flow.z);
                o.p=TransformObjectToHClip(v);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Flow.y,h=i.uv.y,a=i.uv.x*6.2831853;
                float u=a+.027*sin(a*7-t*9+h*15);
                float threads=.56+.25*sin(23*u-h*6)+.19*sin(u*49+h*17-t*4);
                float spark=pow(saturate(sin(u*37)*.5+.5),24)*pow(saturate(cos(h*41-t*24+u*5)),9);
                float front=1-smoothstep(.04,.19,h);
                float alpha=pow(1-h,2)*(.43*threads+.39*front+2*spark);
                return half4(1.7,.32+.64*front+spark,.044+.44*front,alpha*_Flow.x);
            }
            ENDHLSL
        }
    }
}

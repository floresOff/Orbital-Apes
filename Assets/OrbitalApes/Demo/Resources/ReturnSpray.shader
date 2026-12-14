Shader "Orbital Apes/Capsule ejecta"
{
    Properties { _Flow("Flux, time, speed, medium", Vector)=(0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+11" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Flow;
            CBUFFER_END
            struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1;};
            V Vert(float3 v:POSITION)
            {
                V o;
                float r=frac(sin(v.z*7.37)*1571.62), a=v.z*2.39996;
                bool hit=_Flow.w>0;
                float t=hit?saturate(_Flow.y*(.43+.58*r)):frac(_Flow.y*1.6+r);
                float radius=hit?1+t*(2+5*r):1+t*(.4+r);
                float height=hit?t*(1-t)*(1+r*5):t*10-.6;
                float3 p=float3(radius*cos(a),radius*sin(a),height);
                float3 eye=TransformWorldToView(TransformObjectToWorld(p));
                eye.xy+=v.xy*(hit?.045+t*.22:.021);
                o.p=mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv=v.xy;
                o.fade=(1-t)*(hit?.66:_Flow.x);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 color=_Flow.w>1?float3(.65,.89,1):_Flow.w>0?float3(.68,.53,.42):float3(5,1.3,.24);
                return half4(color,i.fade*saturate(1-dot(i.uv,i.uv)));
            }
            ENDHLSL
        }
    }
}

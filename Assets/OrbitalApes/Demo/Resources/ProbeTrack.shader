Shader "Orbital Apes/Probe track"
{
    Properties
    {
        _Tint("Tint",Color)=(1,1,1,1)
        _Progress("Elapsed",Float)=0
        _Width("Pixels",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Progress,_Width;
            CBUFFER_END
            struct V {float4 p:SV_POSITION; float phase:TEXCOORD0; noperspective float edge:TEXCOORD1;};
            V Vert(float3 v:POSITION,float3 dir:NORMAL,float2 uv:TEXCOORD0)
            {
                V o;
                float4 p=TransformObjectToHClip(v);
                float4 d=mul(UNITY_MATRIX_VP,float4(TransformObjectToWorldDir(dir),0));
                float2 t=(d.xy*p.w-p.xy*d.w)*_ScreenParams.xy;
                float2 n=float2(-t.y,t.x)*rsqrt(max(1e-14,dot(t,t)));
                o.phase=uv.x;
                o.edge=uv.y*(_Width+.8);
                p.xy+=n*o.edge*2*p.w/_ScreenParams.xy;
                o.p=p;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                bool future=i.phase>_Progress;
                float dash=future ? lerp(.13,.88,smoothstep(.22,.31,frac(i.phase*96))) : 1;
                return half4(_Tint.rgb,_Tint.a*dash*saturate((future?.67:1)*_Width+.65-abs(i.edge)));
            }
            ENDHLSL
        }
    }
}

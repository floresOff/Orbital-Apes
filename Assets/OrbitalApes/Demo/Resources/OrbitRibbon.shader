Shader "Orbital Apes/Orbit Ribbon"
{
    Properties
    {
        _Tint("Colour",Color)=(1,1,1,1)
        _Stroke("Pixels",Float)=1
        _Origin("Anchor",Vector)=(0,0,0,0)
        _Major("Cosine",Vector)=(0,0,0,0)
        _Minor("Sine",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Origin, _Major, _Minor;
                float _Stroke;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; noperspective float edge:TEXCOORD0; };
            Varyings Vert(float3 v:POSITION)
            {
                float3 p=_Origin.xyz+v.x*_Major.xyz+v.y*_Minor.xyz;
                float3 t=-v.y*_Major.xyz+(1+v.x)*_Minor.xyz;
                float4 c=mul(UNITY_MATRIX_P,float4(p.xy,-p.z,1));
                float4 d=mul(UNITY_MATRIX_P,float4(t.xy,-t.z,0));
                float2 tangent=(d.xy*c.w-c.xy*d.w)*_ScreenParams.xy;
                float2 normal=float2(-tangent.y,tangent.x)*rsqrt(max(1e-14,dot(tangent,tangent)));
                Varyings o;
                o.edge=v.z*(_Stroke*.5+.65);
                c.xy+=normal*o.edge*2*c.w/_ScreenParams.xy;
                o.pos=c;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                return half4(_Tint.rgb,_Tint.a*saturate(.5+.5*_Stroke-abs(i.edge)));
            }
            ENDHLSL
        }
    }
}

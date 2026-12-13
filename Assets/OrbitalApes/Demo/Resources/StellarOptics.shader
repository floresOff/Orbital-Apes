Shader "Orbital Apes/Stellar Optics"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+25" }
        Cull Off ZWrite Off Blend One One
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "StellarField.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Centre, _Disc, _Tone;
            float4x4 _StellarAxes;
        CBUFFER_END
        struct V { float4 position:SV_POSITION; float2 xy:TEXCOORD0; };
        V Vert(float3 pos:POSITION)
        {
            V o;
            o.position=float4(pos.xy,UNITY_RAW_FAR_CLIP_VALUE,1);
            o.xy=pos.xy/float2(UNITY_MATRIX_P[0][0],UNITY_MATRIX_P[1][1]);
            return o;
        }
        ENDHLSL
        Pass
        {
            // Virtual lens ghosts are camera-space effects, independent of corona depth.
            Name "Optics"
            Tags { "LightMode"="UniversalForward" }
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Optics
            #pragma target 3.5
            half4 Optics(V i):SV_Target
            {
                float2 source=_Centre.xy/max(.001,_Centre.z);
                float2 delta=i.xy-source;
                float r=length(delta);
                float extent=max(.004,_Disc.x);
                float glare=.25*exp(-r/(1.32*extent+.013))+.033*exp(-r/(extent*2+.064));
                float spark=(1-smoothstep(.35,2.4,_Disc.y))*exp(-r*r/3e-6)*1.6;
                float ghost=0;
                if (_Disc.z>.5)
                {
                    float g=length(i.xy+source*.52);
                    float h=length(i.xy-source*.64);
                    ghost=.019*exp(-abs(g-.039)*530)+.011*(1-smoothstep(.003,.043,g));
                    ghost+=.015*(1-smoothstep(.006,.009,h));
                    ghost+=.014*exp(-abs(length(i.xy+source*1.18)-.079)*240);
                    ghost+=.089*exp(-abs(delta.y)*514-abs(delta.x)*8);
                }
                return half4((_Tone.rgb*(glare+spark)+float3(1,.72,.48)*ghost)*_Disc.w,0);
            }
            ENDHLSL
        }
    }
}

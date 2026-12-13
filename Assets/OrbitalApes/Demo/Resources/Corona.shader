Shader "Orbital Apes/Stellar Corona"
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
            // Foreground bodies occlude this emitting layer through the scene depth.
            Name "Corona"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex CoronaVertex
            #pragma fragment Corona
            #pragma target 3.5
            V CoronaVertex(float3 p:POSITION)
            {
                V o=Vert(p);
                float4 depth=mul(UNITY_MATRIX_P,float4(0,0,-_Centre.w,1));
                o.position.z=depth.z/depth.w;
                return o;
            }
            half4 Corona(V i):SV_Target
            {
                float3 d=normalize(float3(i.xy,1));
                float3 radial=cross(d,_Centre.xyz);
                float dist=length(radial);
                float r=dist/max(1e-8,_Disc.x);
                float u=max(0,r-1);
                if (r>5 || dot(d,_Centre.xyz)<=0) discard;
                float3 dir=mul((float3x3)_StellarAxes,radial/max(dist,1e-8));
                float plume=1;
                if (_Disc.z>.5 && _Disc.y>8 && u<2.1)
                {
                    float wind=value(dir*15+u*1.9);
                    plume=.25+wind*wind*1.6+.47*value(dir*58+wind+3*u);
                    if (_Disc.z>1.5)
                        plume*=.72+.75*value(dir*139+3*wind+u*7);
                    plume=lerp(1,plume,smoothstep(8,28,_Disc.y));
                }
                float halo=.65*exp(-u*28)+.138*exp(-u*6.7)+.012*exp(-u*2.7);
                halo*=1-smoothstep(1.0,2.1,u);
                return half4(_Tone.rgb*plume*halo*_Tone.w,0);
            }
            ENDHLSL
        }
    }
}

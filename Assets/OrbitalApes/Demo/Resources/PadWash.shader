Shader "Orbital Apes/PadWash"
{
    Properties { _Wash("Strength time quality drift",Vector)=(0,0,1,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" }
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
                float4 _Wash;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float4 uv:TEXCOORD0;};
            V Vert(float3 v:POSITION,float2 uv:TEXCOORD0)
            {
                float seed=v.x;
                float age=frac(seed+.57*_Wash.y);
                float2 dir=float2(cos(v.y),sin(v.y));
                float2 along=dir*(1.4+age*(21+6*sin(133*seed)))+float2(_Wash.w,0)*age;
                float rise=.45+age*age*(2+5*cos(seed*10)*cos(seed*10));
                float3 centre=float3(along.x,rise,along.y);
                float3 view=TransformWorldToView(TransformObjectToWorld(centre));
                view.xy+=uv*(1.28+age*5);
                V o;o.p=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=float4(uv,age,seed);return o;
            }
            float hash(float2 p){return frac(52.982*frac(dot(p,float2(.06711,.005837))));}
            float field(float2 p)
            {
                float2 b=floor(p),f=smoothstep(0,1,frac(p));
                return lerp(lerp(hash(b),hash(b+float2(1,0)),f.x),
                    lerp(hash(b+float2(0,1)),hash(b+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv.xy;
                float age=i.uv.z;
                float2 u=p*3+i.uv.w*37+age*2;
                float n=field(u)*.7+field(u*2.7)*.3;
                if(_Wash.z>1) n+=.14*(field(u*6)-.5);
                float alpha=saturate(1-dot(p,p)+.7*(n-.55))*smoothstep(0,.14,age)*(1-age);
                float3 tint=lerp(float3(.18,.13,.105),float3(.74,.72,.69),n);
                tint+=float3(1.2,.35,.08)*saturate(1-age*4);
                return half4(tint,alpha*_Wash.x*(.91-.17*_Wash.z));
            }
            ENDHLSL
        }
    }
}

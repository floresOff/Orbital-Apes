Shader "Orbital Apes/Exhaust"
{
    Properties { _Burn("Power, time, pressure, height",Vector)=(0,0,0,0) }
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
                float4 _Burn;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(float3 v:POSITION,float2 uv:TEXCOORD0)
            {
                float a=uv.x*6.283185;
                float air=saturate(_Burn.z);
                float h=saturate((uv.y-.09)/.91);
                float len=h*(8+13*_Burn.x)*(1.36-.45*air);
                float r=.63+h*(2.5-2.2*air);
                float cloud=saturate(1-_Burn.w/12);
                float splash=saturate((len-_Burn.w)*.5);
                v.xy=float2(cos(a),sin(a))*(uv.y==0?.02:r+cloud*splash*10);
                v.z=lerp(len,min(len,_Burn.w)-splash*1.6,cloud);
                V o;o.p=TransformObjectToHClip(v);o.uv=uv;return o;
            }
            half4 Frag(V i):SV_Target
            {
                float a=i.uv.x*6.283185,h=i.uv.y,t=_Burn.y;
                float noise=sin(a*16+sin(h*15-t*24))*sin(a*25-h*21+t*15);
                float pulse=.55+.35*sin(36*h+noise-t*7);
                float mist=saturate(1-_Burn.w/12)*smoothstep(.15,.83,h);
                float3 flame=lerp(float3(.45,.72,1.35),float3(2,.52,.06),saturate(_Burn.z+h));
                flame+=float3(1.6,1.3,1)*pulse*(1-h);
                float alpha=(.78+.23*noise)*pow(saturate(1-h),1.2);
                return half4(lerp(flame,float3(.67,.61,.54),mist),
                    _Burn.x*(alpha+mist*(1-h)*(.85+.56*noise)));
            }
            ENDHLSL
        }
    }
}

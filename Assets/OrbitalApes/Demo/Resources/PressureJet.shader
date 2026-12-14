Shader "Orbital Apes/PressureJet"
{
    Properties { _Burn("Power, time, pressure, range",Vector)=(0,0,0,0) }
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
            struct V {float4 p:SV_POSITION;float3 uv:TEXCOORD0;};
            V Vert(float3 v:POSITION,float2 uv:TEXCOORD0)
            {
                float a=uv.x*6.2831853,h=uv.y,s=v.x;
                float air=sqrt(saturate(_Burn.z)), t=_Burn.y;
                float run=h*(6+16*_Burn.x)*(1.36-.4*air)*(.66+.24*s);
                float ripple=sin(a*5+10*h-t*6)*sin(a*3-29*h+t*13);
                float r=(.32+s*.145)+h*(.34+4*(1-air)+s*.57);
                r*=1+.105*air*sin(35*h-t*2)+ripple*h*.23;
                float wall=saturate((run-_Burn.w)*.44);
                float2 radial=float2(cos(a),sin(a));
                float2 sway=float2(sin(h*17-t*4),cos(h*9-t*8))*h*h*.54;
                float3 pos=float3(radial*(r+wall*(1.2+3*h))+sway,min(run,_Burn.w)-wall*h*.64);
                V o;o.p=TransformObjectToHClip(pos);o.uv=float3(uv,s);return o;
            }
            half4 Frag(V i):SV_Target
            {
                float a=i.uv.x*6.2831853,h=i.uv.y,s=i.uv.z,t=_Burn.y;
                float knots=sin(39*h+sin(a*3+t*4)*h*3-t*3);
                float streak=sin(a*29+sin(a*9+17*h-t*8))*sin(43*h-t*23+sin(a*6));
                float heat=saturate(1-.38*s-h*.52+knots*.14);
                float3 gas=lerp(float3(.14,.28,.7),float3(.97,.17,.026),saturate(_Burn.z*2+h));
                float3 light=lerp(gas,float3(1.52,1.26,1.02),heat)+float3(.28,.29,.45)*max(0,knots);
                float fade=pow(saturate(1-h),1.6)*(.83-.31*s);
                return half4(light,fade*(1+streak*.65+knots*.22)*sqrt(_Burn.x));
            }
            ENDHLSL
        }
    }
}

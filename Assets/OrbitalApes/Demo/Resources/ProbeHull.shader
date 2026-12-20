Shader "Orbital Apes/Probe hull"
{
    Properties { _Motor("Power, deck, range, time",Vector)=(0,0,0,0) _Heat("Skin incandescence",Float)=0 _LightDir("Star in body axes",Vector)=(0,1,0,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../LandingLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _LightDir;
                float _Heat;
                float4 _Motor;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 v:TEXCOORD1;float4 tint:COLOR;float3 local:TEXCOORD2;};
            V Vert(float3 v:POSITION,float3 n:NORMAL,float4 tint:COLOR)
            {
                V o;
                o.p=TransformObjectToHClip(v);
                o.n=n;
                o.v=TransformWorldToObject(_WorldSpaceCameraPos)-v;
                o.tint=tint;
                o.local=v;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.n), view=normalize(i.v);
                if(dot(n,view)<0)n=-n;
                float3 l=normalize(_LightDir.xyz);
                float3 h=normalize(l+view);
                float3 paint=i.tint.rgb;
                if(paint.r>paint.g*1.25)
                {
                    float3 p=i.local*64;
                    float foil=sin(p.x+sin(p.y*2))*cos(1.7*p.y+p.z);
                    paint*=.86+foil*.22;
                }
                float spec=pow(saturate(dot(h,n)),42)*i.tint.a;
                float rim=pow(1-saturate(dot(n,view)),3);
                float3 bounce=float3(.16,.27,.39)*saturate(n.z+.3);
                float3 key=float3(1,.92,.78)*saturate(dot(n,l))*_LightDir.w;
                float3 glow=float3(1,.17*_Heat,.02)*_Heat*(.25+.95*saturate(-n.y)+rim*.5);
                float range=(_Motor.y>0)?length(i.local)+_Motor.z:abs(i.local.y);
                glow+=float3(1,.32,.055)*_Motor.x*5/(1+range*range*.32);
                if (_Motor.y>0 && paint.g>.8 && paint.r<.2) glow+=float3(.26,1.15,.84);
                float3 indirect=paint*(.18+bounce)+rim*float3(.24,.38,.54);
                float3 nearby=NearbyRadiance(TransformObjectToWorld(i.local),TransformObjectToWorldNormal(n),paint,0);
                return half4(glow+indirect*lerp(1,.115,_OAAfterdark.w)+nearby+key*(paint*1.6+spec*2),1);
            }
            ENDHLSL
        }
    }
}

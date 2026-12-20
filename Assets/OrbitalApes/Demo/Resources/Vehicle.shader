Shader "Orbital Apes/Vehicle"
{
    Properties
    {
        _ToolFinish("Machining normal",2D)="gray" {}
        _Monogram("Hull marking",2D)="black" {}
        _LightDir("Star",Vector)=(0,1,0,1)
        _Studio("High bay",Float)=0
        _Selected("Highlight",Float)=0
        _Motor("Power, deck, range, time",Vector)=(0,0,0,0)
        _Heat("Entry heat",Float)=0
        _Damage("Ruptured casing",Float)=0
        _SectionWater("Local water plane",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../LandingLight.hlsl"
            TEXTURE2D(_ToolFinish);
            SAMPLER(sampler_ToolFinish);
            TEXTURE2D(_Monogram);
            SAMPLER(sampler_Monogram);
            CBUFFER_START(UnityPerMaterial)
                float4 _LightDir,_Motor,_SectionWater;
                float _Studio,_Selected,_Heat,_Preview,_Damage;
                float4x4 _IconProjection;
            CBUFFER_END
            struct Varyings
            {
                float4 position:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 v:TEXCOORD1;
                float4 tangent:TEXCOORD2;
                float4 paint:COLOR;
                float2 uv:TEXCOORD3;
                float3 local:TEXCOORD4;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float4 c:COLOR,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.position=TransformObjectToHClip(p);
                o.local=p;
                o.n=TransformObjectToWorldDir(n);
                o.tangent=float4(TransformObjectToWorldDir(t.xyz),t.w);
                o.v=GetCameraPositionWS()-TransformObjectToWorld(p);
                if(_Preview>.5)
                {
                    float3 world=TransformObjectToWorld(p);
                    o.position=mul(_IconProjection,float4(world.x,world.y,-world.z-16,1));
                    o.v=float3(0,0,-1);
                }
                o.paint=c;o.uv=uv;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float4 detail=SAMPLE_TEXTURE2D(_ToolFinish,sampler_ToolFinish,i.uv*1.35);
                float3 base=SRGBToLinear(i.paint.rgb)*(.93+.14*detail.b);
                float metal=i.paint.a;
                if(i.uv.x>=3.999 && i.uv.x<=5.001 && abs(i.paint.a-102./255.)<.0017)
                {
                    float2 badge=float2(5.-i.uv.x,i.uv.y);
                    float ink=SAMPLE_TEXTURE2D(_Monogram,sampler_Monogram,badge).a;
                    base=lerp(base,float3(.92,.95,1),ink);
                    metal=lerp(metal,.08,ink);
                }
                float rough=clamp(lerp(.42,.245,metal)+.11*(detail.b-.5),.18,.54);
                if(_Damage>0)
                {
                    float seam=sin(dot(i.local,float3(6.7,3.8,1.3))+detail.b*2.7);
                    float scorch=saturate(_Damage*(.7+seam*.25+detail.r*.18));
                    base=lerp(base,base*.18+float3(.036,.024,.016),scorch);
                    metal*=1-.62*scorch;
                    rough=lerp(rough,.73,scorch);
                }
                float3 v=normalize(i.v);
                float3 n=normalize(i.n);
                float3 t=i.tangent.xyz;
                n=normalize(n+(t*(detail.r-.5)+cross(n,t)*i.tangent.w*(detail.g-.5))*.34);
                if(dot(n,v)<0)n=-n;
                float3 l=normalize(_LightDir.xyz);
                float3 h=SafeNormalize(l+v);
                float nl=saturate(dot(n,l)), nv=max(.002,saturate(dot(n,v)));
                float a2=rough*rough*rough*rough;
                float nh=saturate(dot(n,h));
                float den=nh*nh*(a2-1)+1;
                float distribution=a2/(PI*den*den+.00001);
                float k=(rough+1)*(rough+1)*.125;
                float geometry=rcp(4*lerp(nv,1,k)*lerp(nl,1,k)+.001);
                float3 f0=lerp(.04,base,metal);
                float3 f=f0+(1-f0)*pow(1-saturate(dot(h,v)),5);
                float3 direct=((1-f)*base*(1-metal)/PI+distribution*geometry*f)*nl;
                float3 reflected=reflect(-v,n);
                if(_Studio>.5 && _Preview<.5)
                {
                    float3 vertical=TransformObjectToWorldDir(float3(0,1,0));
                    float3 across=SafeNormalize(cross(vertical,l));
                    reflected=float3(dot(across,reflected),dot(vertical,reflected),dot(cross(across,vertical),reflected));
                }
                float3 sky=lerp(float3(.21,.17,.13),float3(.46,.64,.91),saturate(reflected.y*.55+.5));
                float studio=_Studio;
                float3 environment=sky*(.18+.58*_LightDir.w)*(1-.68*studio);
                float edge=pow(1-nv,3);
                float bank=pow(saturate(1-abs(abs(reflected.x)-.71)),36);
                float lamps=pow(saturate(1-abs(abs(reflected.z)-.93)),84);
                float shoulder=pow(saturate(1-abs(reflected.y-.21)),26);
                float3 panels=(bank*float3(.84,.9,1)*2.1+lamps*float3(1,.74,.48)*1.32+shoulder*.48);
                float bounce=saturate(dot(n,normalize(float3(.65,.24,.71))));
                float3 fill=float3(.43,.69,1)*bounce;
                float3 indirect=base*(1-metal)*(.13+.36*environment+studio*(.043+.33*fill));
                float3 reflection=(f0+(1-f0)*edge*.52)*(environment+studio*(panels+fill*.23));
                float3 c=indirect+reflection+direct*float3(3.21,3.04,2.85)*_LightDir.w;
                if(studio<.5 && _Preview<.5)
                {
                    c*=lerp(1,.35,_OAAfterdark.w);
                    c+=NearbyRadiance(_WorldSpaceCameraPos-i.v,n,base,0);
                    if(abs(i.paint.a-101./255)<.0017)c+=LensGlow(-i.v);
                }
                c+=float3(1,.21,.03)*(_Motor.x*exp(-abs(i.local.y)*1.6)*.46+_Heat);
                float3 accent=_Selected>2.5?float3(1,.21,.05):
                    _Selected>1.5?float3(.19,1,.48):float3(.24,.56,1);
                c+=saturate(_Selected)*accent*((_Selected>1.5?.24:.065)+edge*.78);
                if(dot(_SectionWater.xyz,_SectionWater.xyz)>.5)
                {
                    float water=dot(i.local,_SectionWater.xyz)+_SectionWater.w;
                    clip(water+.018);
                    c*=lerp(float3(.17,.31,.36),1,smoothstep(-.01,.22,water));
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}

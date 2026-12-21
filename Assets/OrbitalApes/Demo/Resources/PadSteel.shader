Shader "Orbital Apes/Pad steel"
{
    Properties
    {
        _LightDir("Star in stand axes",Vector)=(0,1,0,1)
        _Motor("Power, stand, distance, time",Vector)=(0,1,0,0)
        _Rig("Pivot, ship height, beam, mast height",Vector)=(-7.65,0,0,23.75)
        _Arms("Low and high hinges",Vector)=(0,1,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../LandingLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LightDir, _Motor, _Rig, _Arms;
            CBUFFER_END

            struct V
            {
                float4 p:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 local:TEXCOORD1;
                float4 albedo:TEXCOORD2;
                float4 eye:TEXCOORD3;
            };

            V Vert(float3 p:POSITION,float3 n:NORMAL,float4 tint:COLOR)
            {
                V o;
                float code=round(tint.a*255);
                float part=floor(code*.125);
                if(part>=3)
                {
                    float2 cs=part==3?_Arms.xy:_Arms.zw;
                    float2x2 turn=float2x2(cs.x,cs.y,-cs.y,cs.x);
                    float2 pivot=float2(_Rig.x,0);
                    p.xz=mul(turn,p.xz-pivot)+pivot;
                    n.xz=mul(turn,n.xz);
                }
                o.albedo=float4(SRGBToLinear(tint.rgb),code-part*8);
                o.eye=float4(TransformWorldToObject(GetCameraPositionWS()),part);
                o.p=TransformObjectToHClip(p);
                o.n=n;
                o.local=p;
                return o;
            }

            // Cut only geometry in the sightline to the rocket. The same
            // tower remains solid off that column and in the overview.
            void Sightline(float3 p,float3 eye,float2 pixel)
            {
                float range=max(length(eye.xz),.1);
                float2 ray=eye.xz/range;
                float toward=dot(p.xz,ray);
                float t=saturate(toward/range);
                float halfSpan=.5*_Rig.y;
                float mid=lerp(halfSpan+_Motor.z,eye.y,t);
                float halfWidth=lerp(_Rig.z+.65,.7,t);
                float side=abs(dot(p.xz,float2(ray.y,-ray.x)))-halfWidth;
                float h=abs(p.y-mid)-halfSpan*(1-t)-.6;
                float inside=1-smoothstep(0,1.08,max(h,side));
                float noise=frac(52.982*frac(dot(pixel,float2(.06711056,.00583715))));
                clip(noise-inside*step(.01,toward));
            }

            // Hide the mast as a unit when it crosses the sightline. That
            // avoids seeing a hole with severed stairs behind the boosters.
            float TowerCut(float3 eye)
            {
                float range=max(length(eye.xz),.1);
                float2 ray=eye.xz/range;
                float toward=-10.64*ray.x;
                float axis=abs(10.64*ray.y);
                float h=lerp(_Motor.z,eye.y,saturate(toward/range));
                float above=1-smoothstep(_Rig.w+5,_Rig.w+8,h);
                float overlap=1-smoothstep(2.5+_Rig.z,4.0+_Rig.z,axis);
                return overlap*above*step(0,toward);
            }

            float Cast(float3 p,float2 centre,float radius,float height,float3 sun)
            {
                float2 ray=sun.xz;
                float2 offset=centre-p.xz;
                float limit=max(0,height-p.y)/max(.04,sun.y);
                float along=clamp(dot(offset,ray)/max(1e-5,dot(ray,ray)),0,limit);
                float feather=.16+along*.024;
                return 1-smoothstep(radius-feather,radius+feather,length(offset-along*ray));
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.local;
                float material=round(i.albedo.a);
                float section=round(i.eye.w);
                if(_Rig.y>0 && section>=2)
                {
                    float cut=TowerCut(i.eye.xyz);
                    if(cut>0)clip(frac(52.982*frac(dot(i.p.xy,float2(.06711056,.00583715))))-cut);
                }
                if(_Rig.y>0 && section==1)Sightline(p,i.eye.xyz,i.p.xy);

                float3 l=normalize(_LightDir.xyz);
                float daylight=saturate(l.y*6+.03)*saturate(_LightDir.w);
                float3 n=normalize(i.n);
                float3 v=normalize(i.eye.xyz-p);
                float3 paint=i.albedo.rgb;
                float occlusion=1;
                float shadow=0;
                float fire=_Motor.x/(1+.23*_Motor.z*_Motor.z);
                float pool=1/(1+.085*dot(p.xz,p.xz));
                float yardDistance=length(float2(p.x+10.64,p.z));
                if(section==0)
                {
                    // Local contact and three coarse projections on the apron.
                    shadow=.68*Cast(p,float2(-10.64,0),2.22,_Rig.w+2.6,l);
                    shadow=max(shadow,.9*Cast(p,float2(9.48,12.6),2.37,6.45,l));
                    if(_Rig.y>0 && _Motor.z<48)
                        shadow=max(shadow,(1-smoothstep(0,15,_Motor.z))*.91*Cast(p,float2(0,0),_Rig.z,_Rig.y,l));
                    if(material==1)
                    {
                        float2 edge=abs(frac(p.xz*.25)-.5);
                        float2 width=max(fwidth(p.xz*.25),.0005);
                        float2 seam=saturate((edge-.496)/width+.5)*saturate(.009/width);
                        float grain=frac(73.49*frac(dot(floor(p.xz*26),float2(.0721,.0617))));
                        paint*=1-.37*max(seam.x,seam.y)+.076*(grain-.5);
                        float contact=max(1-smoothstep(2.42,3.98,length(p.xz-float2(9.48,12.6))),
                            1-smoothstep(2.72,4.4,max(abs(p.x+10.64),abs(p.z))));
                        contact=max(contact,1-smoothstep(3,4.38,max(abs(abs(p.x)-4.6)+1.55,abs(p.z)*.52)));
                        occlusion-=.52*contact;
                    }
                    paint*=1-.5*pool;
                }
                if(section>=2)
                {
                    float floorShade=smoothstep(.02,.25,frac((p.y+.02)/4.75));
                    float inner=(1-smoothstep(1.7,2.77,yardDistance))*step(p.y,_Rig.w);
                    occlusion-=inner*(.18+.36*(1-floorShade));
                }
                float lit=saturate(dot(n,l))*daylight*(1-shadow);
                float edgeLight=pow(1-saturate(dot(n,v)),4);
                float metal=material==2?1:.2;
                float spec=pow(saturate(dot(normalize(v+l),n)),46);
                float3 sky=lerp(float3(.17,.142,.118),float3(.28,.394,.57),n.y*.5+.5);
                float3 fill=(.012+daylight*sky)*occlusion;
                float3 direct=lit*float3(1.67,1.53,1.31);
                float3 color=paint*(direct+fill);
                color+=daylight*float3(.78,.89,1)*(.19*edgeLight+spec*1.35*lit)*metal;
                if(material==5)color+=float3(.083,.26,.41)*daylight*(.34+edgeLight);
                if(material==3 || material==4 || material==6)
                    color+=paint*(1.9+1.6*(1-daylight));
                float lamp=(1-daylight)*(.22+.39*saturate(n.y))*
                    (saturate(1-yardDistance/4)+pool);
                float3 heat=fire*pool*float3(3.41,1.09,.182)/(1+.059*p.y*p.y);
                color+=(lamp*float3(1,.7,.34)+heat)*(.14+paint);
                color+=NearbyRadiance(TransformObjectToWorld(p),TransformObjectToWorldNormal(n),paint,0);
                color*=BootContact(TransformObjectToWorld(p));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}

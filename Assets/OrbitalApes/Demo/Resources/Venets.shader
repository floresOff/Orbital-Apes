Shader "Orbital Apes/Venets"
{
    Properties
    {
        _Grove("Local instance",Float)=0
        _Grain("Finish",2DArray)="" {}
        _Day("Direction to Aurelis and altitude",Vector)=(0,1,0,1)
        _Anim("Time, selection, interior, humidity",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../VenetsShadow.hlsl"
            TEXTURE2D(_LitPatch);
            float4 _PortEast,_PortNorth;
            float _PortBounce;
            TEXTURE2D_ARRAY(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim;
                float _Grove;
            CBUFFER_END
            float4x4 _PortModel;
            float3 PlantWorld(float3 p,float tag)
            {
                float3 q=TransformObjectToWorld(p);
                if(_Grove<.5)return q;
                if(abs(tag-8)<.2 || tag>10.5)
                    q.x+=min(.13,p.y*.012)*(.43+.57*_Anim.w)*sin(dot(q.xz,float2(.28,.11))+_Anim.x*2);
                return mul(_PortModel,float4(q,1)).xyz;
            }
            struct Input { float3 pos:POSITION;float3 normal:NORMAL;float4 tint:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Data {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float4 tint:COLOR;float3 world:TEXCOORD1;float3 local:TEXCOORD2;float2 uv:TEXCOORD3;};
            Data Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Data o;
                float3 windPosition=i.pos;
                if(i.tint.g>i.tint.r && i.tint.g>i.tint.b && i.tint.a==0 && windPosition.y>4)
                    windPosition.x+=.23*_Anim.w*sin(windPosition.x*.31+windPosition.z*.1+_Anim.x*2);
                o.world=PlantWorld(windPosition,i.tint.a*255);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.normal);
                if(_Grove>.5)o.n=mul((float3x3)_PortModel,o.n);
                o.local=i.pos;o.tint=i.tint;o.uv=i.uv;
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                float kind=round(i.tint.a*255);
                float3 colour=SRGBToLinear(i.tint.rgb);
                float2 uv=i.uv;
                float4 tile=1, map=float4(.5,.5,.61,0);
                if(kind==8)
                {
                    float4 leaves=SAMPLE_TEXTURE2D(_PortLeaves,sampler_PortLeaves,uv);
                    clip(leaves.a-.29);
                    map=SAMPLE_TEXTURE2D_ARRAY(_Grain,sampler_Grain,uv,17);
                    tile.a=.66+.34*leaves.g;
                    tile.rgb=leaves.rgb*1.23;
                }
                else if(_PortMaps>.5)
                {
                    if(kind>=9)uv*=3.1;
                    tile=SAMPLE_TEXTURE2D_ARRAY(_Grain,sampler_Grain,uv*.21,2*kind);
                    map=SAMPLE_TEXTURE2D_ARRAY(_Grain,sampler_Grain,uv*.21,2*kind+1);
                }
                float3 grain=tile.rgb;
                if(kind==11){
                    float vein=1-smoothstep(.018,.069,i.uv.x);
                    float ribs=sin(104*i.uv.y-23*i.uv.x);
                    float residual=1-smoothstep(.003,.024,fwidth(i.uv.y));
                    grain*=.93+residual*(vein*.37+.074*ribs);
                    map.r+=residual*ribs*.054;
                }
                float stain=tile.r;
                float rough=clamp(map.b-.09*_Anim.w,.1,1);
                float3 n=normalize(i.n);
                float3 axis=abs(n.y)<.9?float3(0,1,0):float3(1,0,0);
                float3 T=normalize(cross(n,axis));
                n=normalize(n+T*(map.r-.5)+cross(n,T)*(map.g-.5));
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float3 l=normalize(lerp(_Day.xyz,float3(.32,.68,-.58),_Anim.z));
                float sun=lerp(smoothstep(-.05,.32,_Day.w),1,_Anim.z);
                bool thin=kind==8 || kind==11;
                if(thin && dot(n,v)<0)n=-n;
                float3 h=normalize(l+v);
                float ndv=max(.01,saturate(dot(n,v))),ndl=saturate(dot(l,n));
                float a2=rough*rough*rough*rough;
                float nh=saturate(dot(n,h));
                float den=nh*nh*(a2-1)+1;
                float d=a2/(3.14159*den*den+.0001);
                float k=(rough+1)*(rough+1)*.125;
                float g=rcp(4*lerp(ndv,1,k)*lerp(ndl,1,k)+.001);
                float3 f0=lerp(.04,colour,map.a);
                float3 f=f0+(1-f0)*pow(1-saturate(dot(h,v)),5);
                float ao=lerp(.59,1,smoothstep(0,4,i.local.y)+.0);
                if(kind==5 || kind==6 || kind==7) ao=.9;
                float3 albedo=colour*grain*tile.a;
                if(kind==5) albedo*=.64+.65*stain;
                if(kind==7) albedo*=.84+.16*smoothstep(.002,.012,min(frac(uv.x/6),frac(uv.y/6)));
                float3 up=TransformObjectToWorldDir(float3(0,1,0));
                if(_Grove>.5)up=mul((float3x3)_PortModel,float3(0,1,0));
                float hemi=saturate(.5+.5*dot(n,up));
                float3 sky=lerp(float3(.26,.22,.16),float3(.62,.76,.98),hemi);
                float3 indirect=sky*(.19+sun*.67)*ao;
                if(_Grove>.5 && _PortQuality>2.5)indirect+=float3(.091,.123,.064)*sun*ao;
                if(_Anim.z>.5) indirect=float3(.59,.65,.76)*(.85+.15*grain.b);
                if(_PortBounce>.5 && _Anim.z<.5 && (kind<5 || (_PortQuality>2.5 && _Grove>.5)))
                {
                    float4 probeWS=float4(i.world+n*6,1);
                    float2 xy=float2(dot(_PortEast,probeWS),dot(_PortNorth,probeWS));
                    #if UNITY_UV_STARTS_AT_TOP
                    xy.y=-xy.y;
                    #endif
                    float3 ground=SAMPLE_TEXTURE2D_LOD(_LitPatch,sampler_LinearClamp,.5+.5*xy,0).rgb;
                    indirect+=ground*sun*saturate(1-max(abs(xy.x),abs(xy.y)))*.68*(1-hemi);
                }
                float visibility=_Anim.z>.5?1:PortShade(i.world);
                ndl*=visibility;
                indirect*=lerp(.68,1,visibility);
                if(_Anim.z<.5)indirect*=PortSky(i.world);
                if(kind==0 && _Anim.z<.5 && colour.g>.51)
                    indirect*=1.28;
                float3 lit=(albedo*(1-f)+min(f*d*g,2))*ndl*sun*float3(2.14,1.92,1.53)+albedo*indirect;
                float3 reflected=reflect(-v,n);
                float horizon=dot(reflected,up);
                float3 reflection=lerp(float3(.034,.074,.047),float3(.36,.68,1),smoothstep(-.08,.17,horizon));
                if(kind==1)
                {
                    float pane=frac(uv.x/2.75);
                    float blind=step(.51,frac(sin(floor(uv.x/2.75)*42.3)*731.6));
                    float transmittance=.11+.29*blind;
                    float3 room=lerp(float3(.012,.017,.024),float3(.21,.17,.12),blind*saturate(horizon));
                    lit=lerp(lit,room,transmittance*sun);
                    reflection*=lerp(.27,1,smoothstep(.0,.024,min(pane,1-pane)));
                }
                if(kind==1) lit+=reflection*(.24+.52*pow(1-ndv,2))*sun+float3(.89,.51,.19)*(1-sun)*(.62+.32*stain);
                if(kind==2) lit+=reflection*.085*sun;
                if(kind==3) lit+=float3(2.6,1.93,.89);
                if(kind==4) lit+=float3(4,.06,.02)*smoothstep(.35,.8,sin(_Anim.x*4+i.local.x));
                if(thin){
                    float through=saturate(dot(-n,l))*(.32+.81*pow(saturate(-dot(l,v)),3));
                    lit+=albedo*float3(1.34,1.11,.48)*through*visibility*sun;
                    lit*=.92+.48*saturate(dot(up,n)+.18);
                }
                float haze=_Anim.z>.5?0:1-exp(-length(_WorldSpaceCameraPos-i.world)*(_PortQuality>2.5?.00029:.000125));
                lit=lerp(lit,float3(.17,.34,.52)*sun,haze);
                return half4(lit+_Anim.y*float3(.09,.12,.19),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="VenetsOcclusion" }
            Cull Off ZTest Always ZWrite Off Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../VenetsShadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim;
                float _Grove;
            CBUFFER_END
            float4x4 _PortModel;
            float3 PlantWorld(float3 p,float tag)
            {
                float3 q=TransformObjectToWorld(p);
                if(_Grove<.5)return q;
                if(abs(tag-8)<.2 || tag>10.5)
                    q.x+=min(.13,p.y*.012)*(.43+.57*_Anim.w)*sin(dot(q.xz,float2(.28,.11))+_Anim.x*2);
                return mul(_PortModel,float4(q,1)).xyz;
            }
            struct V {float3 p:POSITION;float2 uv:TEXCOORD0;float4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct O {float4 p:SV_POSITION;float h:TEXCOORD0;float3 mask:TEXCOORD1;};
            O VS(V i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 q=mul(_PortLocal,float4(PlantWorld(i.p,i.tint.a*255),1)).xyz;
                O o;
                o.p=float4(PortUV(q)*2-1,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.p.y=-o.p.y;
                #endif
                o.mask=float3(i.uv,i.tint.a*255);
                o.h=dot(q,_PortSun);
                return o;
            }
            float PS(O i):SV_Target
            {
                if(abs(i.mask.z-8)<.2) clip(SAMPLE_TEXTURE2D(_PortLeaves,sampler_PortLeaves,i.mask.xy).a-.29);
                return i.h;
            }
            ENDHLSL
        }
    }
}

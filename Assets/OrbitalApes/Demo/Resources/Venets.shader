Shader "Orbital Apes/Venets"
{
    Properties
    {
        _Roofs("Campus height field",2D)="black" {}
        _Offset("Building offset",Vector)=(0,0,0,0)
        _Grain("Tile normal and grime",2D)="gray" {}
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
            TEXTURE2D(_Roofs); SAMPLER(sampler_Roofs);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim,_Offset;
            CBUFFER_END
            struct Input { float3 pos:POSITION;float3 normal:NORMAL;float4 tint:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Data {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float4 tint:COLOR;float3 world:TEXCOORD1;float3 local:TEXCOORD2;float2 uv:TEXCOORD3;};
            Data Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Data o;
                float3 windPosition=i.pos;
                if(i.tint.g>i.tint.r && i.tint.g>i.tint.b && i.tint.a==0 && windPosition.y>4)
                    windPosition.x+=.23*_Anim.w*sin(windPosition.x*.31+windPosition.z*.1+_Anim.x*2);
                o.world=TransformObjectToWorld(windPosition);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.normal);
                o.local=i.pos;o.tint=i.tint;o.uv=i.uv;
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                float kind=round(i.tint.a*255);
                float3 colour=SRGBToLinear(i.tint.rgb);
                float2 uv=i.uv;
                float3 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.24).rgb;
                float stain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.local.xz*.011+i.local.y*.013).b;
                float rough=kind==1?.18:kind==2?.4:kind==6?.93:.67;
                rough=clamp(rough+grain.x*.13-.075*_Anim.w,.1,1);
                float3 n=normalize(i.n+(grain.rg-.5).xyx*rough*.12);
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float3 l=normalize(lerp(_Day.xyz,float3(.32,.68,-.58),_Anim.z));
                float sun=lerp(smoothstep(-.05,.32,_Day.w),1,_Anim.z);
                float3 h=normalize(l+v);
                float ndv=max(.01,saturate(dot(n,v))),ndl=saturate(dot(l,n));
                float a2=rough*rough*rough*rough;
                float nh=saturate(dot(n,h));
                float den=nh*nh*(a2-1)+1;
                float d=a2/(3.14159*den*den+.0001);
                float k=(rough+1)*(rough+1)*.125;
                float g=rcp(4*lerp(ndv,1,k)*lerp(ndl,1,k)+.001);
                float3 f0=kind==2?colour*.56:.04;
                float3 f=f0+(1-f0)*pow(1-saturate(dot(h,v)),5);
                float ao=lerp(.59,1,smoothstep(0,4,i.local.y)+.0);
                if(kind==5 || kind==6 || kind==7) ao=.9;
                float3 albedo=colour*(.72+.35*grain.b+.23*stain);
                if(kind==5) albedo*=.64+.65*stain;
                if(kind==7) albedo*=.84+.16*smoothstep(.002,.012,min(frac(uv.x/6),frac(uv.y/6)));
                float3 up=TransformObjectToWorldDir(float3(0,1,0));
                float hemi=saturate(.5+.5*dot(n,up));
                float3 sky=lerp(float3(.21,.17,.1),float3(.37,.54,.76),hemi);
                float3 indirect=sky*(.19+sun*.67)*ao;
                if(_Anim.z>.5) indirect=float3(.59,.65,.76)*(.85+.15*grain.b);
                float shade=0;
                if(_Anim.z<.5 && kind>=5 && i.local.y<.85)
                {
                    float3 dir=TransformWorldToObjectDir(l);
                    float2 at=(i.local.xz+_Offset.xz+float2(384,320))/768;
                    float2 stepUV=dir.xz/max(.22,dir.y)/768;
                    [unroll] for(int j=1;j<=12;j++)
                    {
                        float elevation=j*j*.52;
                        float roof=SAMPLE_TEXTURE2D_LOD(_Roofs,sampler_Roofs,at+stepUV*elevation,0).r*85;
                        shade=max(shade,saturate((roof-elevation)*.58));
                    }
                    ndl*=1-shade*.94;
                    indirect*=1-shade*.36;
                    float2 lane=abs(frac((i.local.xz+_Offset.xz)/float2(10,12))-.5);
                    float path=1-smoothstep(.04,.115,min(lane.x,lane.y));
                    if(kind==5) albedo*=lerp(float3(.64,.85,.67),float3(.84,.91,.72),path);
                    if(kind==6) indirect+=(1-sun)*float3(1.11,.76,.45)*(.33+.5*path);
                }
                float3 lit=(albedo*(1-f)+min(f*d*g,2))*ndl*sun*float3(1.34,1.19,.98)+albedo*indirect;
                float3 reflection=lerp(float3(.085,.132,.16),float3(.36,.68,1),smoothstep(-.2,.35,dot(reflect(-v,n),up)));
                if(kind==1) lit+=reflection*(.24+.52*pow(1-ndv,2))*sun+float3(.89,.51,.19)*(1-sun)*(.62+.32*stain);
                if(kind==2) lit+=reflection*.085*sun;
                if(kind==3) lit+=float3(2.6,1.93,.89);
                if(kind==4) lit+=float3(4,.06,.02)*smoothstep(.35,.8,sin(_Anim.x*4+i.local.x));
                return half4(lit+_Anim.y*float3(.09,.12,.19),1);
            }
            ENDHLSL
        }
    }
}

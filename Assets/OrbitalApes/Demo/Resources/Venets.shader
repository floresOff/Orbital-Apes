Shader "Orbital Apes/Venets"
{
    Properties
    {
        _Grove("Local instance",Float)=0
        _BayFoot("Footprint",Vector)=(0,0,0,0)
        _Grain("Finish",2DArray)="" {}
        _Day("Direction to Aurelis and altitude",Vector)=(0,1,0,1)
        _Anim("Time, selection, interior, humidity",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        // At this distance a spray also covers twigs and dry litter. Keep
        // their lower chroma in both the direct and indirect passes.
        float3 CrownPigment(float3 leaf)
        {
            float y=dot(leaf,float3(.2126,.7152,.0722));
            return lerp(leaf,y*float3(.88,1.055,.79),.23);
        }
        ENDHLSL

        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../PlantPigments.hlsl"
            #include "../VenetsShadow.hlsl"
            TEXTURE2D(_LitPatch);
            float4 _PortEast,_PortNorth;
            float _PortBounce;
            TEXTURE2D_ARRAY(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim,_BayFoot;
                float _Grove;
            CBUFFER_END
            // Development probes change global state without touching shared material layouts.
            float _LegacyGroves,_GroveControl;
            float3 PlantWorld(float3 p,float tag,out float3 litPosition)
            {
                float3 q=TransformObjectToWorld(p);
                if(_Grove<.5){litPosition=q;return q;}
                if(abs(tag-8)<.2 || tag>10.5)
                    q.x+=min(.13,p.y*.012)*(.43+.57*_Anim.w)*sin(dot(q.xz,float2(.28,.11))+_Anim.x*2);
                // One value for every vertex of a plant, fixed to its root
                // in the local metre frame. The camera may rotate, pan or rebase.
                float3 foot=TransformObjectToWorld(float3(0,0,0));
                float3 delta=foot-mul(_PortLocal,float4(_WorldSpaceCameraPos,1)).xyz;
                // The solar field is cached at full tree size. Sample the
                // corresponding point, not the shaded interior of that canopy.
                litPosition=mul(_PortModel,float4(q,1)).xyz;
                q=lerp(foot,q,PortCrownAmount(dot(delta,delta)));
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
                float3 position=PlantWorld(windPosition,i.tint.a*255,o.world);
                o.pos=TransformWorldToHClip(position);
                o.n=TransformObjectToWorldNormal(i.normal);
                if(_Grove>.5)o.n=mul((float3x3)_PortModel,o.n);
                o.local=i.pos;o.tint=i.tint;o.uv=i.uv;
                if(_Grove>.5 && (abs(i.tint.a*255-8)<.2 || i.tint.a*255>10.5))
                    o.tint.rgb*=PortStand(TransformObjectToWorld(float3(0,0,0)).xz);
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                // Section cut through foreground service galleries when orbiting a tall stack.
                if(_Anim.z>.5 && _PortConditions.w==0 && i.local.y>.07 && i.local.y<143)
                {
                    float2 eye=TransformWorldToObject(GetCameraPositionWS()).xz;
                    // Roller gates span the entire service lane. Cut away
                    // the front gate as one unit instead of bisecting panels.
                    if(abs(abs(i.local.z)-43)<1.3 && abs(i.local.x)<36.5 &&
                       i.local.z*eye.y>0 && abs(eye.y)>40) discard;
                    float dist=length(i.local.xz);
                    float along=dot(eye,i.local.xz)/max(.001,length(eye));
                    float across=abs(eye.x*i.local.z-eye.y*i.local.x)/max(.001,length(eye));
                    if(dist>10 && dist<105 && along>1 && across<9+along*.22) discard;
                }
                float kind=round(i.tint.a*255);
                float3 colour=SRGBToLinear(i.tint.rgb);
                if(_Grove>.5 && (kind==8 || kind==11))colour=CrownPigment(FoliageColour(colour,0,.68));
                if(kind==11 && i.uv.x<-.5){
                    colour*=Frond(i.uv);
                    i.uv.x=-i.uv.x-1;
                }
                float2 uv=i.uv;
                float4 tile=1, map=float4(.5,.5,.61,0);
                if(kind==8)
                {
                    float4 leaves=SAMPLE_TEXTURE2D(_PortLeaves,sampler_PortLeaves,uv);
                    clip(leaves.a-.29);
                    map=SAMPLE_TEXTURE2D_ARRAY(_Grain,sampler_Grain,uv,17);
                    tile.a=.66+.34*leaves.g;
                    tile.rgb=leaves.rgb*1.075;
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
                float wet=(kind==6 || kind==7)?_PortConditions.z*smoothstep(.22,.91,stain):0;
                float rough=clamp(map.b-.04*_Anim.w-.55*wet,.095,1);
                if(kind==0)rough=lerp(.5,.32,colour.b);
                if(kind==8)rough=max(rough,.75);
                if(kind==11)rough=max(rough,.56);
                float3 n=normalize(i.n);
                float3 axis=abs(n.y)<.9?float3(0,1,0):float3(1,0,0);
                float3 T=normalize(cross(n,axis));
                n=normalize(n+T*(map.r-.5)+cross(n,T)*(map.g-.5));
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float3 p=mul(_PortLocal,float4(i.world,1)).xyz;
                float3 l=normalize(_Day.xyz);
                float3 localNormal=mul((float3x3)_PortLocal,n);
                if(_Anim.z>.5){
                    float rail=_PortConditions.w==0?45:_PortConditions.w==3?23:9;
                    float3 lamp=float3(sign(i.local.x)*rail*.45,rail,round(i.local.z*.25)*4);
                    l=normalize(mul((float3x3)_PortModel,lamp-i.local+float3(0,.01,0)));
                }
                float sun=lerp(smoothstep(-.05,.32,_Day.w),1,_Anim.z);
                bool thin=kind==8 || kind==11;
                // The interpolated crown normal belongs to the whole spray.
                // Flipping a complete cluster toward the camera makes it flash
                // between sun and shadow when walking around a tree.
                if(kind==11 && dot(n,v)<0)n=-n;
                float3 h=normalize(l+v);
                float ndv=max(.01,kind==8?abs(dot(n,v)):saturate(dot(n,v)));
                float ndl=kind==8?saturate((dot(l,n)+.14)/1.14):saturate(dot(l,n));
                float a2=rough*rough*rough*rough;
                float nh=saturate(dot(n,h));
                float den=nh*nh*(a2-1)+1;
                float d=a2/(3.14159*den*den+.0001);
                float k=(rough+1)*(rough+1)*.125;
                float g=rcp(4*lerp(ndv,1,k)*lerp(ndl,1,k)+.001);
                float3 f0=lerp(thin?.021:.04,colour,map.a);
                float3 f=f0+(1-f0)*pow(1-saturate(dot(h,v)),5);
                float ao=lerp(.59,1,smoothstep(0,4,i.local.y)+.0);
                if(kind==5 || kind==6 || kind==7) ao=.9;
                float3 albedo=colour*grain*tile.a*(1-.41*wet);
                if(kind==5) albedo*=.64+.65*stain;
                if(kind==7) albedo*=.84+.16*smoothstep(.002,.012,min(frac(uv.x/6),frac(uv.y/6)));
                float3 up=TransformObjectToWorldDir(float3(0,1,0));
                if(_Grove>.5)up=mul((float3x3)_PortModel,float3(0,1,0));
                float hemi=saturate(.5+.5*dot(n,up));
                bool room=_Anim.z>.5;
                float visibility=room?1:PortShade(i.world,n);
                float3 solar=PortDay();
                float3 direct=solar*2.64;
                if(_Grove>.5 && _GroveControl==1)direct=0;
                if(_Grove>.5 && _GroveControl==2)visibility=1;
                float3 sky=lerp(float3(.28,.225,.134),float3(.45,.665,.98),hemi);
                float3 indirect=sky*(.048+.72*sun)*ao*(room?1:PortSky(p));
                if(room){
                    bool bay=_PortConditions.w==0 || _PortConditions.w==3;
                    float width=_PortConditions.w==0?120:bay?22:14;
                    float height=_PortConditions.w==0?148:_PortConditions.w==3?24:10;
                    float window=saturate(abs(i.local.x)/width)*smoothstep(.15,.64,i.local.y/height);
                    float door=saturate(1-abs(i.local.x)*.063)*smoothstep(4,23,abs(i.local.z));
                    float screen=exp(-length(i.local-float3(0,4,10))*.19);
                    float3 work=_PortConditions.w==1?float3(.59,.73,1):_PortConditions.w==2?float3(.91,.97,1):float3(.96,.88,.74);
                    direct=work*(.58+.97*smoothstep(0,height,i.local.y));
                    direct+=solar*(.36*window+.82*door);
                    indirect=work*(.29+.23*hemi)+solar*(.16+.42*window+.21*door);
                    float strip=abs(frac(i.local.z*.25+.5)-.5);
                    float fixture=exp(-abs(i.local.y-height)*.14-abs(abs(i.local.x)-width*.52)*.26);
                    indirect+=work*fixture*(1.8-2.7*strip)+screen*float3(.048,.36,.68);
                    indirect*=lerp(.58,1,smoothstep(0,height*.22,i.local.y));
                    if(_PortConditions.w==0)
                    {
                        float2 floorXZ=i.local.xz;
                        float r=length(floorXZ);
                        float low=exp(-abs(i.local.y)*.65);
                        float stage=exp(-r*.056);
                        float task=pow(saturate(.5+.5*cos(i.local.y*.83776)),5);
                        float lamps=task*exp(-abs(abs(i.local.x)-14)*.24);
                        float3 cool=float3(.54,.71,1);
                        float3 warm=float3(1,.70,.38);
                        direct=(.36+stage*.81)*work+cool*(.37+lamps);
                        indirect=cool*(.108+.23*hemi)+warm*(lamps*.41+.14*stage);
                        // Overhead light pools, darker bays and open sky through the gantry.
                        float2 raster=abs(frac(floorXZ/float2(23,18)+.5)-.5);
                        float pools=exp(-dot(raster,raster)*16);
                        indirect+=low*cool*(.07+pools*.34)*hemi;
                        indirect+=warm*low*exp(-abs(abs(i.local.x)-9)*.35)*.24;
                        if(kind==7)albedo*=float3(.51,.56,.64);
                        if(i.local.y<.56)
                        {
                            float2 delta=abs(floorXZ-float2(0,14));
                            float tower=length(max(float2(abs(delta.x-13.8),delta.y)-float2(2.2,2.1),0));
                            float plate=1-smoothstep(7.25,8.05,r);
                            float cart=length(max(abs(float2(abs(i.local.x)-12,i.local.z-10.2))-float2(.7,5.2),0));
                            float2 stack=floorXZ-_BayFoot.xy;
                            float under=length(stack)/max(.18,_BayFoot.z);
                            float fall=saturate(dot(stack,float2(.55,.835))/max(.1,_BayFoot.w));
                            float stripe=length(stack-fall*_BayFoot.w*float2(.55,.835));
                            float shade=(1-fall)*exp(-stripe*stripe/(.98+fall*4))*.65;
                            float shadow=max(exp(-tower*.72),exp(-cart*1.52));
                            shadow=max(shadow,max(shade,exp(-under*under*.69))*saturate(_BayFoot.z*4));
                            shadow=max(shadow,plate*step(i.local.y,.18));
                            indirect*=1-.76*shadow;direct*=1-.94*shadow;
                        }
                        if(kind==1)
                        {
                            float cellID=floor(i.local.x*.38)+floor(i.local.z*.5)*7;
                            float glass=step(.51,frac(cellID*.61803));
                            indirect+=lerp(cool*1.4,warm*4.8,glass);
                        }
                    }
                }
                if(_PortOptions.y<2)indirect=0;
                if(_PortOptions.y>=3){
                    indirect+=PortBounceLight(p,mul((float3x3)_PortLocal,n));
                    if(_PortBounce>.5 && !room){
                        float4 probeWS=float4(i.world+n*6,1);
                        float2 xy=float2(dot(_PortEast,probeWS),dot(_PortNorth,probeWS));
                        #if UNITY_UV_STARTS_AT_TOP
                        xy.y=-xy.y;
                        #endif
                        float3 ground=SAMPLE_TEXTURE2D_LOD(_LitPatch,sampler_LinearClamp,.5+.5*xy,0).rgb;
                        indirect+=ground*solar*saturate(1-max(abs(xy.x),abs(xy.y)))*.95*(1-hemi);
                    }
                }
                float3 pools=room?0:PortNight(p);
                float specLimit=kind==8?.012:kind==11?.055:1.52;
                float3 lit=(albedo*(1-f)+min(f*d*g,specLimit))*ndl*direct*visibility;
                lit+=albedo*(indirect+pools*1.52);
                float3 reflected=reflect(-v,n);
                float3 ray=mul((float3x3)_PortLocal,reflected);
                if(!(room && _PortConditions.w==0) && _PortOptions.w>.5 && (kind<=2 || wet>.01)){
                    float3 env=PortReflect(p+localNormal*.42,ray,rough);
                    float fresnel=pow(1-ndv,5);
                    float weight=kind==1?.39:kind==2?.31:kind==0?.058:.036+wet*.38;
                    float refl=lerp(weight,1,fresnel)*(1-rough*.74);
                    if(kind==1){
                        float pane=frac(uv.x/2.75);
                        env*=lerp(.22,1,smoothstep(.0,.027,min(pane,1-pane)));
                        lit*=.48;
                    }
                    lit=lerp(lit,env+pools*.65,refl);
                }
                if(kind==1 && !room){
                    float blind=step(.24,frac(sin(floor(uv.x/2.75)*42.3)*731.6));
                    lit+=float3(1,.51,.19)*(1-sun)*blind*(.42+.45*stain);
                }
                if(kind==3)lit+=float3(2.4,1.79,1.04)*(room?1:1-.915*sun);
                if(kind==4)lit+=float3(4,.06,.02)*smoothstep(.35,.8,sin(_Anim.x*4+i.local.x));
                if(thin && _PortOptions.z>.5){
                    float thickness=kind==8?lerp(.25,1,tile.a):lerp(.82,.18,smoothstep(0,1,i.uv.x));
                    float through=saturate(dot(-n,l))*(.32+.83*pow(saturate(-dot(l,v)),4));
                    float3 transmit=exp(-thickness*(1.28-colour)*1.62);
                    lit+=albedo*float3(1.09,1.06,.72)*transmit*through*visibility*direct;
                }
                if(!room && _PortOptions.y>=6){
                    float distanceM=length(_WorldSpaceCameraPos-i.world);
                    if(_Grove>.5 && _LegacyGroves<.5){
                        // Soft air over the far crowns shares its colour with the
                        // filtered ground. Leave the nearby park unaltered.
                        lit+=solar*PortAerialTint(distanceM)*smoothstep(670,1880,distanceM);
                    }else{
                        float haze=1-exp(-distanceM*.000205);
                        lit=lerp(lit,float3(.24,.418,.63)*sun,haze);
                    }
                }
                if(room && _PortConditions.w==0)
                {
                    float fade=exp(-max(0,length(i.world-_WorldSpaceCameraPos)-21)*.006);
                    lit=lerp(float3(.063,.093,.132),lit,fade);
                }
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
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../VenetsShadow.hlsl"
            #include "../PlantPigments.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim;
                float _Grove;
            CBUFFER_END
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
                o.p=float4(PortUV(q,_PortWritingFine>.5?_PortContact:_PortOffset)*2-1,.5,1);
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
                if(abs(i.mask.z-11)<.2 && i.mask.x<-.5)Frond(i.mask.xy);
                return i.h;
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="VenetsEmitters" }
            Cull Off ZTest LEqual ZWrite On
            HLSLPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../PlantPigments.hlsl"
            #include "../VenetsShadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Day,_Anim;
                float _Grove;
            CBUFFER_END
            struct V {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 tint:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct O {float4 p:SV_POSITION;float3 local:TEXCOORD0;float2 uv:TEXCOORD1;float4 tint:COLOR;float3 n:TEXCOORD2;};
            O VS(V i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                O o;
                float3 world=TransformObjectToWorld(i.p);
                float3 n=TransformObjectToWorldNormal(i.n);
                o.local=_Grove>.5?world:mul(_PortLocal,float4(world,1)).xyz;
                o.n=_Grove>.5?n:mul((float3x3)_PortLocal,n);
                float z=saturate((o.local.y+80)/280);
                #if !UNITY_REVERSED_Z
                z=1-z;
                #endif
                o.p=float4(PortFieldUV(o.local)*2-1,z,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.p.y=-o.p.y;
                #endif
                o.uv=i.uv;o.tint=i.tint;
                if(_Grove>.5 && (abs(i.tint.a*255-8)<.2 || i.tint.a*255>10.5))
                    o.tint.rgb*=PortStand(TransformObjectToWorld(float3(0,0,0)).xz);
                return o;
            }
            float4 PS(O i):SV_Target
            {
                float kind=round(i.tint.a*255);
                if(kind==8)clip(SAMPLE_TEXTURE2D(_PortLeaves,sampler_PortLeaves,i.uv).a-.29);
                bool indoors=_PortConditions.w>=0;
                if(indoors)clip(7-(i.local.y-_PortExtent.y));
                float3 base=SRGBToLinear(i.tint.rgb);
                if(kind==11 && i.uv.x<-.5)base*=Frond(i.uv);
                if(_Grove>.5 && (kind==8 || kind==11))base=CrownPigment(FoliageColour(base,0,.68));
                float3 direct=PortDay()*saturate(dot(i.n,_PortSun))*PortVisibility(i.local);
                float3 radiance=base*(indoors?float3(.58,.69,.8):direct+PortNight(i.local));
                if(kind==3)radiance+=float3(1,.69,.41);
                if(_PortConditions.y<0)radiance=dot(radiance,float3(.21,.72,.07))*float3(1.9,.05,.03);
                else radiance*=_PortConditions.y;
                return float4(radiance,i.local.y);
            }
            ENDHLSL
        }
    }
}

Shader "Orbital Apes/Living"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../VenetsShadow.hlsl"
        #include "../LivingShade.hlsl"
        #include "../LandingLight.hlsl"
        #include "../PlantPigments.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        struct Plant {float4 root;float4 traits;};
        Texture2D<float4> _PlantAtlas;
        int _PlantLayer;
        float _WildPhase;
        #include "../ObserverSight.hlsl"
        float2 _WildGradient;
        TEXTURE2D(_LeafShape);SAMPLER(sampler_LeafShape);
        struct Out
        {
            float4 pos:SV_POSITION;
            float3 world:TEXCOORD0;
            float3 n:TEXCOORD1;
            float3 tint:TEXCOORD2;
            float3 shape:TEXCOORD3;
            float2 habit:TEXCOORD4;
            nointerpolation float screened:TEXCOORD5;
        };
        float3 pigmentation(int b,float r,float coast)
        {
            float3 a=b==3?float3(.37,.256,.052):b==4?float3(.24,.212,.049):
                b==5?float3(.42,.294,.105):b==8?float3(.178,.152,.058):
                b==10?float3(.089,.146,.039):b==1?float3(.043,.144,.016):
                b==11?float3(.105,.18,.038):float3(.093,.174,.031);
            return lerp(a,float3(.17,.212,.052),coast*.77)*lerp(float3(.51,.69,.66),float3(1.46,1.28,.94),r);
        }
        float2 Spin(float2 p,float2 sc){return p*sc.y+p.yx*float2(sc.x,-sc.x);}
        Out Grow(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float2 uv:TEXCOORD0,uint instance:SV_InstanceID)
        {
            uint baseId=_PlantLayer<3?_PlantLayer*65536:3*65536+(_PlantLayer-3)*32768;
            uint index=baseId+instance;
            int3 texel=int3((index&511u)*2,index>>9,0);
            Plant s;
            s.root=_PlantAtlas.Load(texel);
            s.traits=_PlantAtlas.Load(texel+int3(1,0,0));
            float2 sc;
            sincos(s.traits.x,sc.x,sc.y);
            p.xz=Spin(p.xz,sc);n.xz=Spin(n.xz,sc);
            float peak=max(0,p.y);
            bool stone=_PlantLayer==8;
            float2 face=p.xz;
            float seed=s.traits.y;
            bool firStand=_PlantLayer==10;
            bool grove=firStand || (_PlantLayer==4 && s.traits.w>1);
            if(stone){
                float3 axes=float3(.82+.53*frac(11.13*seed),.31+.71*frac(5.41*seed),.63+.52*seed);
                // Vary the dip with seed. Apply the inverse transpose to normals.
                float dip=(seed-.5)*.72;
                p.x+=p.y*dip;
                n.y-=dip*n.x;
                float chip=.5+.5*sin(dot(p.xz,float2(2.81,5.93))+seed*4.8);
                p.xz*=.91+.2*chip;
                p.y+=smoothstep(.06,.68,p.y)*(chip-.5)*.154;
                p*=axes;
                n=normalize(n/axes);
            }
            bool grass=_PlantLayer<3;
            bool plumed=false;
            float tip=saturate(grass?peak:peak*.088);
            float h=s.root.w;
            int b=(int)s.traits.z;
            float vigour=2*frac(s.traits.z);
            float2 w=_WildWind.xy;
            float wave=_WildPhase+dot(s.root.xz,_WildGradient)-_WildWind.z*2;
            float sway=.64+.24*sin(wave)+.12*sin(3*wave+s.traits.x);
            float2 bend=w*rsqrt(42+dot(w,w))*sway;
            if(grass){
                p.xz*=(_PlantLayer==0?1:_PlantLayer==1?2.45:5.7)*(.48+.62*h);
                float kind=frac(s.traits.y*8.371);
                bool culm=uv.y>3.5;
                bool broad=!culm && uv.y>1.5;
                uv.y-=culm?4:broad?2:0;
                // A rare pair of flowering stems on warm grassland.
                plumed=culm && (b==3 || b==4) && frac(seed*11.03)>.79;
                if(plumed){
                    float2 edge=normalize(float2(-n.z,n.x));
                    float radius=dot(p.xz,edge);
                    float width=uv.y>.99?.001:uv.y>.7?.013:.0037;
                    p.xz+=edge*(width*(2*uv.x-1)-radius);
                    p.y=uv.y*(1.12+.27*frac(seed*27.3));
                }
                p.y*=h*(broad?lerp(.65,1.12,kind):lerp(.82,1.13,kind));
                // Small ground overlap only at the base helps on inclined beds.
                p.y-=.036*(1-saturate(uv.y*5))*min(1,h*5);
                p.xz*=lerp(.84,1.14,frac(s.traits.y*6.37));
                tip=uv.y;
                c.a=plumed?2:broad?1:0;
                p.xz+=bend*tip*tip*h*(b==3?.31:.67);
                n=normalize(float3(n.x,.57+tip,n.z));
            }else{
                // Width, lean and crown height are constant over the lifetime of the seed.
                if(_PlantLayer<=6 || firStand){
                    float age=frac(17.71*s.traits.y);
                    float tall=lerp(.71,1.31,age);
                    float wide=lerp(.69,1.14,frac(7.23*s.traits.y));
                    if(b==3 || b==4){
                        // Open-grown crowns branch out above the fork, leaving
                        // the stem and the original attachment points joined.
                        float canopy=lerp(.36,.61,frac(seed*5.73));
                        p.y-=max(p.y-4.7,0)*(1-canopy);
                        if(peak>4.7)n.y/=canopy;
                        wide*=1.22;
                    }
                    if(grove){
                        wide*=firStand?1.21:(b==3 || b==4)?1.05:1.83;
                        tall*=firStand?1.03:1.14;
                    }
                    p*=float3(wide,tall,wide);
                    p.xz+=sc*p.y*(.03+.086*frac(11.9*s.traits.y));
                    n=normalize(n/float3(wide,tall,wide));
                }
                p*=h;
                if(_PlantLayer!=8)p.xz+=bend*tip*tip*.69;
            }
            float3 q=p+s.root.xyz;
            Out o;
            o.world=mul(_WildFrame,float4(q,1)).xyz;
            o.pos=TransformWorldToHClip(o.world);
            o.screened=0;
            // Hide whole plants along the near witness line, never fragments of a trunk
            // under the vehicle. This is purely a camera aid. Cast() preserves their shade.
            [branch] if(_OAObserver.w>0 && !grass && !stone)
            {
                float3 eye=mul(_WildLocal,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 sight=mul((float3x3)_WildLocal,_OAObserver.xyz);
                o.screened=HideNearStem(s.root.xyz-eye,sight,h);
                if(o.screened>=.9999)o.pos=float4(2,2,2,1);
            }
            o.n=mul((float3x3)_WildFrame,n);
            o.habit=float2(stone?p.y/max(.001,h):peak,s.traits.y);
            o.shape=float3(uv,grass?(-1-c.a):round(c.a*255));
            o.tint=grass?pigmentation(b,s.traits.y,s.traits.w)*(.25+1.23*tip):
                SRGBToLinear(c.rgb)*lerp(.75,1.12,s.traits.y);
            if(stone){
                float3 granite=lerp(float3(.096,.092,.084),float3(.36,.34,.31),seed);
                float3 sandstone=lerp(float3(.19,.084,.037),float3(.57,.34,.16),seed);
                o.tint=b==5?sandstone:b==8?granite*float3(.86,.95,1.06):granite;
                o.tint*=.33+.67*smoothstep(-.05,.36,o.habit.x);
            }
            if(grass){
                float dry=(b==3 || b==4 || b==5)?1:0;
                float woodland=(b==1 || b==2 || b==6 || b==7)?1:0;
                o.tint=HerbColour(o.tint,dry,woodland)*lerp(.56,1,tip);
                if(b==3 || b==4)o.tint=lerp(o.tint,DryGrass(vigour)*(.3+.81*tip),.58);
                else o.tint*=PatchTint(vigour);
                float ripe=frac(39.3*s.traits.y);
                float3 seed=b==3||b==4||b==5?float3(.48,.346,.145):float3(.241,.293,.109);
                if(b==4)o.tint*=float3(.79,1.09,1.15);
                if(c.a>.5)o.tint*=float3(.74,1.04,1.13);
                o.tint=lerp(o.tint,seed,smoothstep(.86,1,ripe)*tip*.67);
            }
            if(!grass && _PlantLayer!=8){
                float farMix=smoothstep(118,484,length(o.world-_WorldSpaceCameraPos));
                if(o.shape.z==8 || o.shape.z==11){
                    float fir=(_PlantLayer==6 || firStand)?1:0;
                    float wet=(b==1 || b==2)?1:0;
                    float3 variety=lerp(float3(.79,.89,1.03),float3(1.19,1.09,.88),frac(19*seed));
                    float3 foliage=FoliageColour(o.tint,fir,wet);
                    float3 distant=StandColour(fir,wet)*.80;
                    o.tint=lerp(foliage,distant,farMix*.42)*variety*PatchTint(vigour);
                    if(b==3 || b==4){
                        float3 dryCrown=lerp(float3(.124,.107,.041),float3(.072,.112,.046),vigour);
                        o.tint=lerp(o.tint,dryCrown*variety,.71);
                    }
                    o.tint*=lerp(.69,1.06,saturate(peak*.084));
                }
                else o.tint*=lerp(1,.7,farMix);
            }
            return o;
        }
        Out Cast(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float2 uv:TEXCOORD0,uint instance:SV_InstanceID)
        {
            Out o=Grow(p,n,c,uv,instance);
            float3 q=mul(_WildLocal,float4(o.world,1)).xyz;
            o.pos=float4(GroveUV(q)*2,.5,1);
            #if UNITY_UV_STARTS_AT_TOP
            o.pos.y=-o.pos.y;
            #endif
            o.tint.x=dot(q,_WildLight);
            return o;
        }
        float Cut(Out i)
        {
            float value=1;
            [branch] if(abs(i.shape.z-8)<.2){
                float4 spray=SAMPLE_TEXTURE2D(_LeafShape,sampler_LeafShape,i.shape.xy);
                clip(spray.a-.29);
                value=clamp(spray.r/max(spray.a,.29)*1.22,.42,1.12);
            }
            if(abs(i.shape.z-11)<.2 && i.shape.x<-.5)value=Frond(i.shape.xy);
            return value;
        }
        float grain(float2 p)
        {
            float2 f=frac(p);
            f=f*f*(3-2*f);
            uint2 cell=(uint2)(int2)floor(p);
            uint4 h=uint4(cell.x,cell.x+1,cell.x,cell.x+1)*1597334677u ^
                    uint4(cell.y,cell.y,cell.y+1,cell.y+1)*3812015801u;
            h=(h^(h>>16))*2246822519u;
            float4 a=(h^(h>>13))*(1.0/4294967296.0);
            return lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
        }
        // Filter metre-space furrows using the projected footprint. Never
        // sample world positions here: origin shifts must not move the bark.
        void Bark(Out i,float3 up,float dist,inout float3 n,inout float3 albedo)
        {
            float2 uv=i.shape.xy+float2(8,3)*i.habit.y;
            float age=grain(uv*float2(4,1.74));
            uv.x+=.105*age+.017*grain(uv*float2(12,5));
            float relief=grain(uv*float2(22,3.8));
            float rough=grain(uv*float2(57,13));
            float groove=smoothstep(.15,.43,relief*.71+.29*rough);
            float fine=1-smoothstep(4,23,dist);
            float scale=lerp(.48,1.37,age)*lerp(.54,1.12,groove);
            scale*=1+fine*((rough-.5)*.51+.39*(grain(uv*float2(160,84))-.5));
            if(i.shape.z>9.5)scale*=.87+.28*smoothstep(.16,.29,frac(uv.y*5+age*.6));
            float moss=(1-smoothstep(.14,1.92,i.habit.x))*smoothstep(.39,.73,age+.24*rough);
            albedo=lerp(albedo,float3(.076,.097,.022),moss*.87);
            albedo*=lerp(1,scale,1-smoothstep(16,54,dist))*(.45+.55*smoothstep(0,.64,i.habit.x));
            n=normalize(n+cross(up,n)*(relief-.5)*(.53+.33*fine));
        }
        void Mineral(Out i,float3 up,float dist,inout float3 n,inout float3 albedo)
        {
            float2 plane=i.shape.xy+i.habit.y*7+float2(.35,.76)*i.habit.x;
            float macro=grain(plane*4);
            float detail=grain(plane*17);
            float dust=grain(plane*78);
            float bedding=i.habit.x+.22*i.shape.x+.127*macro+.033*detail;
            float band=sin((16+21*i.habit.y)*bedding+9*i.habit.y);
            float closeMix=1-smoothstep(7,33,dist);
            float fillet=smoothstep(.76,.97,band);
            float fleck=smoothstep(.62,.95,dust);
            albedo*=.64+.65*macro+closeMix*(.44*(detail-.5)+.22*fleck-.31*fillet);
            if(abs(i.shape.z+10)<.2)
                albedo=lerp(albedo,float3(.48,.59,.63),smoothstep(.57,.84,macro)*saturate(dot(up,n)));
            float3 grainNormal=float3(detail-.5,macro-.5,(dust-.5)*closeMix);
            n=normalize(n+mul((float3x3)_WildFrame,grainNormal)*(.09+closeMix*.27));
        }
        float Depth(Out i):SV_Target{Cut(i);return i.tint.x;}
        half4 Lit(Out i):SV_Target
        {
            ApplyNearCut(i.screened,i.pos.xy);
            i.tint*=Cut(i);
            if(i.shape.z<0 && _PlantLayer!=8){
                float ridge=1-abs(2*i.shape.x-1);
                if(i.shape.z< -2.5 && i.shape.y>.69){
                    float awn=.5+.5*sin(i.shape.y*179-4*ridge);
                    float fringe=smoothstep(.71,.81,i.shape.y);
                    clip(ridge+.29*awn-.28*fringe);
                    float3 straw=float3(.82,.554,.207)*(.77+.49*awn);
                    i.tint=lerp(i.tint,straw,fringe*.81);
                }
                i.tint*=.8+.32*ridge+.19*smoothstep(.87,.99,ridge);
            }
            float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.world);
            float3 l=mul((float3x3)_WildFrame,_WildLight);
            float3 up=mul((float3x3)_WildFrame,float3(0,1,0));
            bool leaf=(_PlantLayer!=8 && i.shape.z<0) || abs(i.shape.z-8)<.2 || i.shape.z>10.5;
            if(dot(n,v)<0)n=-n;
            [branch] if(_PlantLayer==8)
                Mineral(i,up,length(i.world-_WorldSpaceCameraPos),n,i.tint);
            [branch] if(abs(i.shape.z-9.5)<.65){
                Bark(i,up,length(i.world-_WorldSpaceCameraPos),n,i.tint);
            }
            float day=smoothstep(-.05,.24,_WildLight.y);
            float3 flux=_WildFlux.rgb*day;
            float3 ambient=lerp(float3(.18,.137,.069),float3(.335,.51,.71),.5+.5*dot(n,up))*(.012+day);
            // The rock spans many texels. Project the receiver just outside
            // the face so the stepped caster depth cannot stripe a grazing slope.
            float3 receiver=i.world;
            if(_PlantLayer==8){
                float texel=_WildWind.w/max(1,_WildShadowSize);
                float3 geom=SafeNormalize(cross(ddx(i.world),ddy(i.world)));
                if(dot(geom,v)<0)geom=-geom;
                receiver+=geom*texel*1.12;
                n=SafeNormalize(lerp(n,geom,.45));
            }
            float visibility=GroveVisibility(receiver);
            if(_PortActive>.5){
                flux=PortDay();
                visibility*=PortShade(i.world,n);
                float3 local=mul(_PortLocal,float4(i.world,1)).xyz;
                ambient+=PortBounceLight(local,mul((float3x3)_PortLocal,n))+PortNight(local);
            }
            float through=leaf?saturate(-dot(l,n))*(.31+.64*pow(saturate(-dot(l,v)),4)):0;
            // In a distant stand many branch tips share a broad facet.
            // Break up that facet using local coordinates, anchored to the plant.
            if(_PlantLayer==10 && i.shape.z>10.5){
                float band=grain(i.shape.xy*1.9+i.habit.y*8);
                i.tint*=.78+.39*band;
                n=SafeNormalize(n+.18*up+.4*(band-.5)*cross(up,n));
            }
            float rough=leaf?.66:.87;
            float spec=(leaf?.016:.046)*pow(saturate(dot(n,SafeNormalize(l+v))),10/(rough*rough));
            float3 direct=i.tint*(saturate(dot(n,l))+float3(.96,.88,.62)*through)+spec;
            return half4(NearbyRadiance(i.world,n,i.tint,0)+ambient*i.tint+direct*flux*visibility*2.52,1);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Grow
            #pragma fragment Lit
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="LivingShadow" }
            ZWrite Off ZTest Always Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Cast
            #pragma fragment Depth
            ENDHLSL
        }
    }
}

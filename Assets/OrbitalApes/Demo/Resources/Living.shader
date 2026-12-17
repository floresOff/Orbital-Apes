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
        struct Plant {float4 root;float4 traits;};
        Texture2D<float4> _PlantAtlas;
        int _PlantLayer;
        float _WildPhase;
        float2 _WildGradient;
        TEXTURE2D(_LeafShape);SAMPLER(sampler_LeafShape);
        struct Out
        {
            float4 pos:SV_POSITION;
            float3 world:TEXCOORD0;
            float3 n:TEXCOORD1;
            float3 tint:TEXCOORD2;
            float3 shape:TEXCOORD3;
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
            bool grass=_PlantLayer<3;
            float tip=saturate(grass?peak:peak*.088);
            float h=s.root.w;
            int b=(int)s.traits.z;
            float2 w=_WildWind.xy;
            float wave=_WildPhase+dot(s.root.xz,_WildGradient)-_WildWind.z*2;
            float sway=.64+.24*sin(wave)+.12*sin(3*wave+s.traits.x);
            float2 bend=w*rsqrt(42+dot(w,w))*sway;
            if(grass){
                p.xz*=(_PlantLayer==0?1:_PlantLayer==1?2.45:5.7)*(.48+.62*h);
                p.y*=h;
                p.xz+=bend*tip*tip*h*(b==3?.31:.67);
                n=normalize(float3(n.x,.57+tip,n.z));
            }else{
                p*=h;
                if(_PlantLayer!=8)p.xz+=bend*tip*tip*.69;
            }
            float3 q=p+s.root.xyz;
            Out o;
            o.world=mul(_WildFrame,float4(q,1)).xyz;
            o.pos=TransformWorldToHClip(o.world);
            o.n=mul((float3x3)_WildFrame,n);
            o.shape=float3(uv,grass?-1:round(c.a*255));
            o.tint=grass?pigmentation(b,s.traits.y,s.traits.w)*(.34+1.04*tip):
                c.rgb*c.rgb*lerp(.69,1.13,s.traits.y);
            if(!grass && _PlantLayer!=8){
                float farMix=smoothstep(118,484,length(o.world-_WorldSpaceCameraPos));
                o.tint*=lerp(float3(1,1,1),float3(.57,.71,.64),farMix);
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
        void Cut(Out i)
        {
            if(abs(i.shape.z-8)<.2)clip(SAMPLE_TEXTURE2D(_LeafShape,sampler_LeafShape,i.shape.xy).a-.29);
        }
        float Depth(Out i):SV_Target{Cut(i);return i.tint.x;}
        half4 Lit(Out i):SV_Target
        {
            Cut(i);
            float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.world);
            float3 l=mul((float3x3)_WildFrame,_WildLight);
            float3 up=mul((float3x3)_WildFrame,float3(0,1,0));
            bool leaf=i.shape.z<0 || abs(i.shape.z-8)<.2 || i.shape.z>10.5;
            if(dot(n,v)<0)n=-n;
            float day=smoothstep(-.05,.24,_WildLight.y);
            float3 flux=_WildFlux.rgb*day;
            float3 ambient=lerp(float3(.18,.137,.069),float3(.335,.51,.71),.5+.5*dot(n,up))*(.012+day);
            float visibility=GroveVisibility(i.world);
            if(_PortActive>.5){
                flux=PortDay();
                visibility*=PortShade(i.world,n);
                float3 local=mul(_PortLocal,float4(i.world,1)).xyz;
                ambient+=PortBounceLight(local,mul((float3x3)_PortLocal,n))+PortNight(local);
            }
            float through=leaf?saturate(-dot(l,n))*(.31+.64*pow(saturate(-dot(l,v)),4)):0;
            float rough=leaf?.66:.87;
            float spec=.046*pow(saturate(dot(n,normalize(l+v))),10/(rough*rough));
            float3 direct=i.tint*(saturate(dot(n,l))+float3(1.16,.94,.46)*through)+spec;
            return half4(ambient*i.tint+direct*flux*visibility*2.52,1);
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

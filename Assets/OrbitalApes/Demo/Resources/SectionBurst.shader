Shader "Orbital Apes/Impact"
{
    Properties
    {
        _Burst("Age, progress, size, seed",Vector)=(0,0,1,0)
        _Source("Fuel, water, surface, detail",Vector)=(0,0,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+4" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Burst,_Source;
            CBUFFER_END

            struct Varyings
            {
                float4 clip:SV_POSITION;
                float2 corner:TEXCOORD0;
                float4 cfg:TEXCOORD1;
            };

            Varyings Vert(float3 corner:POSITION,float4 seed:TEXCOORD0)
            {
                Varyings o;
                float r=seed.z;
                float u=frac(seed.x*13.8+seed.y*18.6+_Burst.w);
                float tail=step(1.5,seed.w);
                float flame=step(.5,seed.w)*(1-tail)*_Source.x;
                float wet=_Source.y;
                float age=max(0,_Burst.x-.077*r);
                float rate=1+u*.36;
                float t=saturate(lerp(_Burst.y*rate,age*(.94+.49*u),saturate(tail+flame)));
                float progress=1-exp(-age*(2.5+2*r));
                float outward=(.14+r)*progress;
                float h=.14+(.16+u)*(age*.54+progress*.44);
                if(flame>.5)
                {
                    outward*=.87;
                    h=.17+(u*.7+.38)*progress;
                }
                if(tail>.5 || wet>.5)
                {
                    outward=age*(.57+3.1*r);
                    h=max(-.3,age*(1.9+3.3*u)-3.4*age*age);
                    if(wet>.5)h=max(.045,h);
                }
                float3 dir=float3(seed.x,0,seed.y);
                float3 fly=dir*outward+float3(0,h,0);
                if(_Source.z<.5)fly.y-=(.15+progress*.33)*1.32;
                float3 p=TransformObjectToWorld(fly);
                float3 eye=TransformWorldToView(p);
                float size=lerp(.13,.4+.53*r,progress)*(.76+.46*u);
                if(flame>.5)size=(.53+.53*r)*(1-.45*t);
                if(wet>.5)size=(.15+r*.19)*(.52+progress);
                float2 xy=corner.xy*size;
                if(tail>.5)
                {
                    float3 v=TransformWorldToViewDir(TransformObjectToWorldDir(
                       dir*(.57+3.1*r)+float3(0,1.9+3.3*u-6.8*age,0)));
                    float2 ax=v.xy*rsqrt(max(.00001,dot(v.xy,v.xy)));
                    xy=corner.x*float2(ax.y,-ax.x)*(.009+.012*r+wet*.014)
                      +corner.y*ax*(.14+.24*u)*(1-.63*t);
                }
                float active=step(.002,_Burst.x)*step(t,.9999)*step(r,.48+.53*_Source.w);
                eye.xy+=xy*_Burst.z*active;
                o.clip=mul(UNITY_MATRIX_P,float4(eye,1));
                o.corner=corner.xy;
                o.cfg=float4(t,u,tail,flame);
                return o;
            }

            float Hash(float2 p)
            {
                float3 a=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f*=f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                    lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float t=i.cfg.x,u=i.cfg.y;
                float rim=1-dot(i.corner,i.corner);
                clip(rim);
                float fade=1-smoothstep(.22,1,t);
                if(i.cfg.z>.5)
                {
                    float3 spark=lerp(float3(3.21,1.41,.4),float3(1,.17,.025),t);
                    float3 colour=lerp(spark,float3(.63,.91,1.1),_Source.y);
                    return half4(colour,fade*rim*(.51+.4*u));
                }
                float2 at=3.1*i.corner+float2(u*44.6,u*27-_Burst.x*.78);
                float fog=Noise(at);
                if(_Source.w>.5)fog=.65*fog+.35*Noise(at*2.7+.38);
                float v=saturate(rim*1.6+fog*.91-.76);
                float3 dust=lerp(float3(.29,.19,.12),float3(.58,.47,.35),fog);
                float3 soot=lerp(float3(.034,.026,.024),float3(.24,.193,.17),fog+.32*t);
                float3 cloud=lerp(dust,soot,_Source.x);
                cloud=lerp(cloud,float3(.58,.81,1)*(.78+.46*fog),_Source.y);
                if(i.cfg.w>.5)
                {
                    float burn=saturate(v*(1-t)*(.66+fog));
                    float3 glow=lerp(float3(.74,.055,.006),float3(4,1.21,.06),burn);
                    glow=lerp(glow,float3(6,4.7,1.3),smoothstep(.59,.89,burn));
                    return half4(lerp(glow,soot,smoothstep(.34,.91,t)),v*fade*.91);
                }
                return half4(cloud,fade*v*(.25+.21*rim));
            }
            ENDHLSL
        }
    }
}

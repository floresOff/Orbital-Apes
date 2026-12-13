Shader "Orbital Apes/Aurelis Star"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StellarField.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _StarColor, _EyeOS, _Plasma;
            CBUFFER_END
            struct V { float4 position:SV_POSITION; float3 ray:TEXCOORD0; };
            V Vert(float3 pos:POSITION)
            {
                V o;
                o.position=TransformObjectToHClip(pos);
                o.ray=pos;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.ray);
                float mu=saturate(dot(n,normalize(_EyeOS.xyz-i.ray)));
                float limb=.37+.63*pow(mu,.68);
                float pixels=_Plasma.x;
                float coarse=smoothstep(5,55,pixels);
                float3 rgb=_StarColor.rgb;
                float3 disc=rgb*limb;
                if (pixels>5)
                {
                    float t=_Plasma.y, quality=_Plasma.z;
                    float3 wobble=sin(t+float3(0,2,4));
                    float3 w=float3(value(n*5+wobble*.32),value(n*8-3),value(n*11+2+wobble*.21))-.5;
                    float3 p=n+w*.079;
                    float field=value(p*9+.5*wobble);
                    float a=value(p*19+w*1.4);
                    float b=value(p*43+a);
                    float3 q=p+(float3(a,b,field)-.5)*.026;
                    float activity=field*.46+a*.28+b*.26;
                    float lane=1-smoothstep(.03,.16,abs(b-.5));
                    float bright=pow(saturate(1.48*activity),4);
                    float knots=1-smoothstep(.16,.29,field*.6+a*.4+.05*(b-.5));
                    float grain=.5;
                    float resolve=smoothstep(32,170,pixels)*saturate(mu*4);
                    if (resolve>0)
                    {
                        grain=value(q*177+wobble*.8);
                        if (quality>.5)
                        {
                            float cells=granules(q*94+2.2*w+grain*.42,t);
                            float micro=smoothstep(220,750,pixels);
                            float crush=value(q*354+grain*1.35+wobble*.64);
                            grain=lerp(grain,.62*grain+.38*crush,micro);
                            grain=.34*cells+.66*grain;
                        }
                        if (quality>1.5 && pixels>220)
                            grain+=.48*(value(q*440+wobble)-.5)*smoothstep(220,560,pixels);
                    }
                    float detail=resolve*(grain-.5);
                    float intensity=max(.07,.20+bright*.92+.31*activity+detail*.81+.08*lane);
                    intensity*=1-.71*knots;
                    float3 colour=lerp(float3(1,.26,.12),float3(1,1.08,1.16),saturate(bright+detail+.22));
                    disc*=lerp(1,colour*intensity,coarse);
                }
                return half4(disc*_Plasma.w,1);
            }
            ENDHLSL
        }
    }
}

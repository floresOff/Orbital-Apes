Shader "Orbital Apes/Kronos ice"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-5" }
        Pass
        {
            Cull Back ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RingField.hlsl"
            #include "Occultation.hlsl"
            float _PlanetShadow;
            float4 _SunOS,_EyeOS,_StarFlux;
            struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
            V vert(float3 p:POSITION)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.p=p;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                float3 p=i.p;
                float r=length(p.xz);
                float width=fwidth(r);
                float3 v=normalize(_EyeOS.xyz-p);
                float3 l=_SunOS.xyz;
                float mu=max(.012,abs(v.y));
                float tau=ringDepth(r,width);
                float fine=1-smoothstep(.00045,.003,width);
                float mid=1-smoothstep(.004,.028,width);
                float grain=frac(52.982*frac(dot(floor(p.xz*1900+_RingBelt.w),float2(.06711056,.00583715))));
                tau*=1+fine*.38*(grain-.5)+mid*.1*cos(1377*r+3*sin(32*r));
                float opacity=1-exp(-tau/mu);
                float daylight=max(.001,abs(l.y));
                float bounce=v.y*l.y>0 ? 1 : .15+.64*exp(-tau/daylight);
                float occult=1;
                if(_PlanetShadow>0 && dot(p,l)<0)
                {
                    float d=length(cross(p,l));
                    float pen=max(.001,length(p)*_SunOS.w);
                    occult=smoothstep(1-pen,1+pen,d);
                }
                float3 frost=lerp(float3(.45,.32,.23),float3(1,.92,.78),saturate( .15+tau*.69+.17*sin(33*r)+.37*variation(70*r)*saturate(1-27*width)));
                frost*=.82+mid*.26*variation(136*r)+fine*.42*(grain-.5);
                float forward=pow(saturate(-dot(l,v)),9);
                float light=bounce*(.35+.74*daylight+.45*forward)*occult*stellarWindow(p);
                return float4(frost*_StarFlux.rgb*(.012+light)*opacity,opacity);
            }
            ENDHLSL
        }
    }
}

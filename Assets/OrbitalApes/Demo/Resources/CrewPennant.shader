Shader "Orbital Apes/Expedition standard"
{
    Properties
    {
        _Mark("Emblem", 2D) = "white" {}
        _Ink("Field", Color) = (.085,.218,.441,1)
        _Motion("Staff impulse", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Mark);
            SAMPLER(sampler_Mark);
            CBUFFER_START(UnityPerMaterial)
            float4 _Ink;
            float4 _Motion;
            CBUFFER_END

            struct Vary
            {
                float4 position:SV_POSITION;
                float2 st:TEXCOORD0;
                float3 n:TEXCOORD1;
                float fold:TEXCOORD2;
            };

            Vary Vert(float3 p:POSITION,float2 st:TEXCOORD0,float3 n:NORMAL)
            {
                Vary o;
                // The reinforced top edge follows the staff. Residual sway comes from
                // the hand. A planted pennant can use the same material at rest.
                float u=saturate(st.x),v=saturate(st.y);
                float ripple=11*u-2.7*_Motion.x+1.4*v;
                float fold=sin(ripple)*.78+.22*sin(21*u-3.5*_Motion.x-.9*v);
                float sway=u*(.12+_Motion.y)*(1-.86*v);
                if(st.x>=0)
                {
                    p.z+=.066*sway*fold;
                    p.y-=.016*u*u*(1-v)+.014*sway*sin(ripple-.8);
                }
                o.position=TransformObjectToHClip(p);
                o.st=st;
                o.fold=sway*(.58*cos(ripple)+.23*cos(21*u-3.5*_Motion.x-.9*v));
                o.n=TransformObjectToWorldNormal(n);
                return o;
            }

            half4 Frag(Vary i):SV_Target
            {
                float3 gold=float3(1,.51,.051);
                float3 paper=float3(.94,.977,1);
                if(i.st.x<0)
                {
                    float d=saturate(dot(normalize(i.n),float3(-.6,.6,.54)));
                    float3 enamel=i.st.x< -1.5?gold:paper;
                    return half4(enamel*(.18+.82*d)+.36*pow(d,28),1);
                }
                float2 st=i.st;
                float3 field=_Ink.rgb*(.82+.31*st.y);
                float2 logo=(st-float2(_Motion.z>.5?.149:.44,.50))*float2(2.42,1);
                logo=logo*(_Motion.z>.5?2.45:1.55)+.5;
                float alpha=SAMPLE_TEXTURE2D(_Mark,sampler_Mark,saturate(logo)).a;
                float boundary=min(st.y,1-st.y);
                float stripe=step(.876,st.x+.073*(st.y-.5));
                field=lerp(field,gold,stripe);
                field=lerp(field,gold,step(boundary,.024));
                field=lerp(field,float3(.021,.048,.095),step(.958,st.x+.073*(st.y-.5)));
                field=lerp(field,paper,alpha*step(max(abs(logo.x-.5),abs(logo.y-.5)),.5));
                float thread=step(.038,boundary)*step(boundary,.045)*step(.32,frac(st.x*40));
                field=lerp(field,paper,thread*.28);
                return half4(field*max(.18,_Motion.w)*(1+i.fold*.53),1);
            }
            ENDHLSL
        }
    }
}

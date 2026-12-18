Shader "Orbital Apes/Section wash"
{
    Properties
    {
        _Patch("Length, half beam, radius, illumination",Vector)=(0,1,1,1)
        _Ripple("Age, activity",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-89" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Patch,_Ripple;
            CBUFFER_END
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float2 corner:TEXCOORD0;
            };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.corner=p.xz*float2(_Patch.y,_Patch.y+_Patch.x);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.corner;
                float r=max(.06,_Patch.z);
                float y=max(abs(p.y)-_Patch.x,0);
                float d=length(float2(p.x,y))/r;
                float t=_Ripple.x;
                float energy=_Ripple.y;
                float a=sin(dot(p,float2(8.67,4.3))+t*1.6);
                float b=sin(dot(p,float2(1.81,-9.6))-t*1.2+.65*a);
                float c=sin(dot(p,float2(14.2,15.7))-t+.65*b);
                float pattern=a*.54+b*.28+c*.18;
                float radius=d+.135*pattern;
                float meniscus=1-smoothstep(.02,.22,abs(radius-1));
                float wake=1-smoothstep(.035,.145,abs(frac(.5+1.6*radius-.36*t)-.5));
                float fade=1-smoothstep(.8,2.1,d);
                float froth=meniscus*(.62+.38*b)+energy*fade*wake*.7;
                float opacity=.53*(1-smoothstep(.53,1.52,d));
                float3 colour=lerp(float3(.003,.023,.032),float3(.43,.69,.74)*_Patch.w,saturate(froth));
                return half4(colour,saturate(opacity+froth*.61));
            }
            ENDHLSL
        }
    }
}

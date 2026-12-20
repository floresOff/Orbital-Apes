Shader "Orbital Apes/Recovery lamp"
{
    Properties
    {
        _Centre("Capsule centre, dimmer",Vector)=(0,0,0,0)
        _Axis("Up, beacon",Vector)=(0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Local illumination"
            Cull Off
            ZTest Equal
            ZWrite Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Centre, _Axis;
            CBUFFER_END

            struct Surface
            {
                float4 position:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 eye:TEXCOORD1;
                float3 p:TEXCOORD2;
                float4 paint:COLOR;
            };

            Surface Vert(float3 vertex:POSITION,float3 normal:NORMAL,float4 color:COLOR)
            {
                Surface o;
                // Keep the vertex transform identical to Vehicle and ProbeHull.
                o.position=TransformObjectToHClip(vertex);
                float3 world=TransformObjectToWorld(vertex);
                o.p=world-_Centre.xyz;
                o.n=TransformObjectToWorldNormal(normal);
                o.eye=GetCameraPositionWS()-world;
                o.paint=color;
                return o;
            }

            half4 Frag(Surface i):SV_Target
            {
                float3 n=SafeNormalize(i.n), v=SafeNormalize(i.eye);
                n=dot(v,n)<0?-n:n;
                float3 axis=_Axis.xyz;
                float h=dot(i.p,axis);
                float3 radial=i.p-h*axis;
                float r=length(radial);
                float3 base=saturate(i.paint.rgb);
                float edge=pow(1-saturate(dot(v,n)),3);
                float peak=_Axis.w;

                // The shoulder strip grazes the ceramic wall and the landing
                // struts. Glass and the four locator lenses are tagged in the
                // C1 vertex colours and stay dark when the lamp is off.
                float3 lamp=SafeNormalize(axis*(.78-h)+SafeNormalize(radial)*(1.08-r));
                float shoulder=.2+.8*saturate(dot(lamp,n));
                float3 spill=float3(.16,.27,.39)*shoulder/(1+.43*(h-.78)*(h-.78));
                float3 surface=base*(spill+float3(.025,.047,.085));
                surface+=float3(.082,.16,.25)*edge;
                float3 halfRay=SafeNormalize(lamp+v);
                surface+=.25*i.paint.a*pow(saturate(dot(n,halfRay)),22)*shoulder;
                float glass=step(base.r,.035)*step(.15,base.g)*step(.25,base.b);
                surface+=glass*float3(.19,.084,.013)*(.56+.44*saturate(dot(n,axis)));
                float lens=step(.8,base.g)*step(.56,base.b)*step(base.r,.13)*step(i.paint.a,.18);
                surface+=lens*float3(.26,1.05,1.2)*(.72+1.5*peak);

                // Light scattered from the riser head into the vented canopy.
                // Two-sided cloth transmits part of the lit underside.
                float3 toCap=axis*.94-i.p;
                float d2=dot(toCap,toCap);
                float facing=dot(n,SafeNormalize(toCap));
                float through=.34+.66*abs(facing);
                float energy=through/(1+.0018*d2);
                float3 fabric=base*float3(.43,.48,.56)*energy;
                fabric+=float3(.036,.054,.084)*edge;
                float cord=step(.76,i.paint.a)*step(.32,base.b)*step(base.r,.65);
                fabric+=cord*float3(.056,.095,.152)*(.55+energy);
                float3 addition=lerp(surface,fabric,smoothstep(.86,2.4,h));
                return half4(addition*_Centre.w,0);
            }
            ENDHLSL
        }
    }
}

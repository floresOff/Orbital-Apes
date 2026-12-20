Shader "Orbital Apes/Crew • pressure glass"
{
    Properties { _SunRay("Aurelis",Vector) = (-.6,.6,.5,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _SunRay;
            CBUFFER_END
            struct Vary
            {
                float4 vertex : SV_POSITION;
                float3 n : TEXCOORD0;
                float3 view : TEXCOORD1;
                float3 up : TEXCOORD2;
            };
            Vary Vert(float4 p:POSITION,float3 n:NORMAL)
            {
                Vary o;
                o.vertex=TransformObjectToHClip(p.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.view=GetCameraPositionWS()-TransformObjectToWorld(p.xyz);
                o.up=TransformObjectToWorldDir(float3(0,1,0));
                return o;
            }
            half4 Frag(Vary i):SV_Target
            {
                float3 n=SafeNormalize(i.n),v=SafeNormalize(i.view);
                float edge=pow(1-saturate(dot(v,n)),3);
                float3 reflected=reflect(-v,n);
                float glint=pow(saturate(dot(reflected,SafeNormalize(_SunRay.xyz))),290)*_SunRay.w;
                float sky=smoothstep(.15,.80,dot(reflected,i.up));
                float3 light=lerp(float3(.024,.058,.087),float3(.28,.65,.89),sky)*(.27+.66*_SunRay.w);
                return half4(light+glint*3,saturate(.039+.086*sky+.44*edge+.78*glint));
            }
            ENDHLSL
        }
    }
}

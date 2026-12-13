Shader "Orbital Apes/Surface Check"
{
    Properties
    {
        _Cells ("Cells", Float) = 64
        _View ("View", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Cells, _View;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv - 0.5; // Preserve small offsets near the centre of each face.
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                if (_View > 1.5) return half4(n * 0.5 + 0.5, 1);
                float light = saturate(dot(n, normalize(float3(-0.45, 0.86, -0.65))) * 0.86 + 0.14);
                half3 col = lerp(half3(0.009, 0.029, 0.078), half3(0.19, 0.65, 0.79), light);
                if (_View < 0.5)
                {
                    // Cell and face boundaries in pixel units. Fade subpixel lines.
                    float2 pixel = max(fwidth(i.uv), 1e-10);
                    float2 q = i.uv * _Cells + frac(0.5 * _Cells);
                    float2 cell = abs(q - round(q));
                    float2 grid = saturate(1 - cell / (pixel * _Cells)) * saturate(1 - pixel * _Cells * 2);
                    float2 edge = (0.5 - abs(i.uv)) / pixel;
                    col = lerp(col, half3(0.48, 0.92, 1), max(grid.x, grid.y) * 0.38);
                    col = lerp(col, half3(1, 0.63, 0.21), saturate(1.45 - min(edge.x, edge.y)));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}

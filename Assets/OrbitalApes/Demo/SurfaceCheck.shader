Shader "Orbital Apes/Surface Check"
{
    Properties
    {
        _Cells ("Cells", Float) = 64
        _View ("View", Float) = 0
        [HideInInspector] _Chunk("Chunk", Float) = 0
        [HideInInspector] _Boundaries("Boundaries", Float) = 0
        [HideInInspector] _Selected("Selected", Float) = 0
        [HideInInspector] _Colour("Colour", Float) = 0
        [HideInInspector] _OffsetHigh("Offset high", Vector) = (0,0,0,0)
        [HideInInspector] _OffsetLow("Offset low", Vector) = (0,0,0,0)
        [HideInInspector] _Pivot("Pivot and tick", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlanetVert
            #pragma fragment Frag
            #include "PlanetVertex.hlsl"

            half4 Frag(PlanetVaryings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                if (_View > 1.5) return half4(n * 0.5 + 0.5, 1);
                float light = saturate(dot(n, normalize(float3(-0.45, 0.86, -0.65))) * 0.86 + 0.14);
                half3 col = lerp(half3(0.009, 0.029, 0.078), half3(0.19, 0.65, 0.79), light);
                if (_Colour > 0.5)
                {
                    const half3 palette[6] = {half3(.04,.39,.61), half3(.28,.67,.91),
                        half3(.28,.16,.60), half3(.57,.39,.95), half3(.02,.51,.43), half3(.17,.82,.66)};
                    col = palette[(int)_Colour - 1] * (.28 + light * .72);
                }
                if (_Selected > .5) col = lerp(col, half3(1,.46,.075), .8);
                if (_View < 0.5 || _Boundaries > .5)
                {
                    // Cell and face boundaries in pixel units. Fade subpixel lines.
                    float2 pixel = max(fwidth(i.uv), 1e-10);
                    float2 q = i.uv * _Cells + frac(0.5 * _Cells);
                    float2 cell = abs(q - round(q));
                    float2 grid = saturate(1 - cell / (pixel * _Cells)) * saturate(1 - pixel * _Cells * 2);
                    float4 distancePx = abs(i.edges) / max(fwidth(i.edges), 1e-10);
                    float2 edge = min(distancePx.xy, distancePx.zw);
                    if (_View < 0.5) col = lerp(col, half3(0.48, 0.92, 1), max(grid.x, grid.y) * 0.38);
                    if (_Chunk < .5 || _Boundaries > .5)
                        col = lerp(col, _Selected > .5 ? half3(1,.94,.62) : half3(.84,.9,1),
                                   saturate(1.1 + _Selected - min(edge.x, edge.y)));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}

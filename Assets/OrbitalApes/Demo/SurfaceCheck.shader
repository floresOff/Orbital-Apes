Shader "Orbital Apes/Surface Check"
{
    Properties
    {
        [HideInInspector] _MergeWeight("Merge weight", Float) = 0
        [HideInInspector] _MorphStart("Split time", Float) = 0
        [HideInInspector] _Atlas("Surface atlas", 2D) = "black" {}
        [HideInInspector] _Anchor("Anchor", Vector) = (0,0,0,0)
        [HideInInspector] _SunWS("To star", Vector) = (0,0,0,0)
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

            TEXTURE2D(_Atlas);

            float4 sampleAtlas(int2 p)
            {
                return round(LOAD_TEXTURE2D(_Atlas,int2(p.x & 4095,clamp(p.y,0,2047)))*255);
            }

            float metres(float4 code) { return dot(code.ba,float2(.25,64))-8192; }

            half3 atlasColour(int2 p)
            {
                float4 data = sampleAtlas(p);
                int region = (int)data.g >> 4;
                int biome = (int)data.g & 15;
                float z = metres(data);

                const half3 vegetation[11] = {
                    half3(.012,.053,.12),half3(.021,.192,.088),half3(.103,.298,.092),
                    half3(.43,.47,.12),half3(.50,.37,.14),half3(.76,.415,.145),
                    half3(.10,.315,.154),half3(.046,.167,.118),half3(.32,.39,.33),
                    half3(.83,.929,.985),half3(.276,.18,.114)
                };
                half3 col = vegetation[min(biome,10)];
                if (_View == 7) col = biome == 0 ? half3(0,0,0) : half3(1,1,1);
                else if (_View == 5) col = vegetation[min(biome,10)];
                else if (region == 0)
                {
                    col = lerp(half3(.005,.024,.085),half3(.018,.155,.302),saturate(1+z/4900));
                    col = lerp(col,half3(.068,.54,.56),saturate(1+z/750));
                }
                else if (region == 7) col = half3(.045,.309,.46);
                else
                {
                    if (_View == 4 || _View == 6)
                        col = lerp(half3(.085,.35,.17),half3(.76,.56,.22),saturate(z/1600));
                    else if (biome != 9)
                        col = lerp(col,half3(.78,.608,.297),.38*saturate(1-z/95));
                    col = lerp(col,half3(.34,.19,.12),saturate((z-1400)/1400)*.8);
                    col = lerp(col,half3(.96,.97,1),smoothstep(3250,4300,z));
                }
                return col;
            }

            float gradient(int2 p)
            {
                return metres(sampleAtlas(p+int2(1,1)))-metres(sampleAtlas(p-int2(1,1)));
            }

            half3 geography(float3 ray, float3 normalWS)
            {
                float longitude = dot(ray.xz,ray.xz)<1e-14 ? 0 : atan2(ray.x,-ray.z);
                float2 uv = float2(0.5 + longitude/(2*PI),0.5 - asin(clamp(ray.y,-1,1))/PI);
                float2 xy = uv*float2(4096,2048);
                // Keep categorical modes exact. Interpolate decoded colours, never class IDs.
                bool categorical = _View == 7 || _View == 5;
                xy -= .5;
                int2 p = (int2)floor(xy);
                float2 f = frac(xy);
                half3 col = lerp(lerp(atlasColour(p),atlasColour(p+int2(1,0)),f.x),
                                 lerp(atlasColour(p+int2(0,1)),atlasColour(p+int2(1,1)),f.x),f.y);

                if (_SunWS.w>0 && !categorical && _View!=6)
                {
                    float cosine=dot(TransformObjectToWorldDir(ray),_SunWS.xyz);
                    float day=smoothstep(-_SunWS.w,_SunWS.w,cosine);
                    return col*(.002+day*(.024+1.23*saturate(dot(normalWS,_SunWS.xyz))));
                }
                float3 keyLight = normalize(mul((float3x3)UNITY_MATRIX_I_V,float3(-.48,.65,.79)));
                float shade = saturate(dot(normalWS,keyLight));
                float slope = lerp(lerp(gradient(p),gradient(p+int2(1,0)),f.x),
                                   lerp(gradient(p+int2(0,1)),gradient(p+int2(1,1)),f.x),f.y);
                if (_View != 6)
                {
                    float3 radial=TransformObjectToWorldDir(ray);
                    float3 slopeWS=normalWS-radial;
                    float exposure=dot(slopeWS,keyLight);
                    float rock=smoothstep(.15,.55,length(slopeWS));
                    col=lerp(col,half3(.24,.17,.12),rock*.67);
                    // Oblique diagnostic illumination from the actual mesh normals.
                    col *= clamp(.38+.68*shade+clamp(slope/3300,-.25,.25)+exposure*1.95,.105,1.35);
                }
                return categorical ? atlasColour((int2)(xy+.5)) : col;
            }

            half4 Frag(PlanetVaryings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                // Reduced distant globe shares the exact atlas colours with the near mesh.
                if (_View == 12) return half4(geography(normalize(i.planet),n),1);
                if (_View == 9)
                    return half4(lerp(half3(.09,.1,.13),i.detail.x<0 ? half3(.06,.57,.97) : half3(1,.48,.08),
                        saturate(abs(i.detail.x)/12)),1);
                if (_View == 11) return half4(lerp(half3(.025,.16,.32),half3(1,.38,.06),saturate(i.detail.x)),1);
                if (_View == 10) return half4(.035 + i.detail.yzw * .85,1);
                if (_View >= 3 && _View < 8 && _Chunk > .5 && _Colour < .5 && _Boundaries < .5)
                    return half4(geography(normalize(i.planet),n),1);
                if (_View == 2) return half4(n * 0.5 + 0.5, 1);
                float light = saturate(dot(n, normalize(float3(-0.45, 0.86, -0.65))) * 0.86 + 0.14);
                half3 col = lerp(half3(0.009, 0.029, 0.078), half3(0.19, 0.65, 0.79), light);
                if (_Colour > 0.5)
                {
                    const half3 palette[6] = {half3(.04,.39,.61), half3(.28,.67,.91),
                        half3(.28,.16,.60), half3(.57,.39,.95), half3(.02,.51,.43), half3(.17,.82,.66)};
                    col = palette[(int)_Colour - 1] * (.28 + light * .72);
                }
                if (_View >= 3 && _View < 8 && _Chunk > .5 && _Colour < .5)
                    col = geography(normalize(i.planet),n);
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

Shader "Orbital Apes/Surface Check"
{
    Properties
    {
        [HideInInspector] _MergeWeight("Merge weight", Float) = 0
        [HideInInspector] _MorphStart("Split time", Float) = 0
        [HideInInspector] _Atlas("Surface atlas", 2D) = "black" {}
        [HideInInspector] _Anchor("Anchor", Vector) = (0,0,0,0)
        [HideInInspector] _SunWS("To star", Vector) = (0,0,0,0)
        [HideInInspector] _Shelf("Filtered ocean", 2D) = "black" {}
        [HideInInspector] _GroundPigment("Colour and roughness", 2DArray) = "" {}
        [HideInInspector] _GroundShape("Normal, relief and occlusion", 2DArray) = "" {}
        [HideInInspector] _SurfaceTier("Ground detail", Float) = 2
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
        HLSLINCLUDE
            #include "PlanetVertex.hlsl"

            #include "StellarBRDF.hlsl"
            #include "Resources/Occultation.hlsl"
            TEXTURE2D(_Atlas);
            TEXTURE2D(_TerrainDepth);
            float localShadow(float3 world,float3 n,float3 plane)
            {
                if (_ShadowInfo.x<1) return 1;
                // Compare at each texel centre on the receiver plane. A constant
                // bias alone paints rows of false shadows at grazing incidence.
                if (dot(plane,n)<0) plane=-plane;
                float2 slope=-float2(dot(plane,normalize(_ShadowX.xyz)),dot(plane,normalize(_ShadowY.xyz)))
                    /max(_SurfaceTier>0?.19:.04,dot(plane,_SunWS.xyz));
                float4 p=float4(world,1);
                float2 uv=float2(dot(_ShadowX,p),dot(_ShadowY,p))*.5+.5;
                float edge=max(abs(uv.x-.5),abs(uv.y-.5));
                if (edge>.5) return 1;
                float depth=dot(_ShadowZ,p);
                float bias=(.7+1.6*(1-saturate(dot(n,_SunWS.xyz))))/_ShadowInfo.x;
                int width=(_ShadowInfo.y>1.5)?2:1;
                // Approximate penumbra from the central blocker distance.
                float centre=LOAD_TEXTURE2D(_TerrainDepth,min((int2)(uv*_ShadowInfo.x),(int)_ShadowInfo.x-1)).r;
                float penumbra=saturate((centre-depth)*_SunWS.w*_ShadowInfo.x*.5);
                if(_SurfaceTier>1.5 && !Cut(32))
                    bias*=lerp(.83,1.24,penumbra);
                // Continuous box footprint. Integrate partially covered border
                // texels instead of moving a whole row at each shadow texel.
                if(_SurfaceTier>0)
                {
                    float2 at=uv*_ShadowInfo.x-.5;
                    float2 t=frac(at);
                    float sum=0,area=0;
                    for(int y=-width;y<=width+1;y++)
                    for(int x=-width;x<=width+1;x++)
                    {
                        float softness=Cut(32)?1:lerp(.7,1,penumbra);
                        float2 w=saturate(width*softness+1-abs(float2(x,y)-t));
                        int2 q=clamp(int2(floor(at))+int2(x,y),0,(int)_ShadowInfo.x-1);
                        float d=LOAD_TEXTURE2D(_TerrainDepth,q).r;
                        float2 offset=2*(q-at)/_ShadowInfo.x;
                        area+=w.x*w.y;
                        sum+=w.x*w.y*smoothstep(bias,2*bias,d-depth-dot(slope,offset));
                    }
                    return 1-(1-smoothstep(.35,.5,edge))*sum/max(.001,area);
                }
                float hit=0.0;
                for (int j=-width;j<=width;j++)
                for (int k=-width;k<=width;k++)
                {
                    int2 texel=clamp((int2)(uv*_ShadowInfo.x)+int2(k,j),0,(int)_ShadowInfo.x-1);
                    float d=LOAD_TEXTURE2D(_TerrainDepth,texel).r;
                    float2 offset=2*((texel+.5)/_ShadowInfo.x-uv);
                    hit+=smoothstep(bias,2*bias,d-depth-dot(slope,offset));
                }
                return 1-(1-smoothstep(.35,.5,edge))*hit/((2*width+1)*(2*width+1));
            }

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

            float4 _ContactWS, _ContactGridU, _ContactGridV;
            #include "Ground.hlsl"

            half3 geography(float3 ray, float3 normalWS,float3 world,float3 strata,float elevation)
            {
                float longitude = dot(ray.xz,ray.xz)<1e-14 ? 0 : atan2(ray.x,-ray.z);
                float2 uv = float2(0.5 + longitude/(2*PI),0.5 - atan2(ray.y,max(1e-12,length(ray.xz)))/PI);
                float2 xy = uv*float2(4096,2048);
                // Keep categorical modes exact. Interpolate decoded colours, never class IDs.
                bool categorical = _View == 7 || _View == 5;
                xy -= .5;
                int2 p = (int2)floor(xy);
                float2 f = frac(xy);
                half3 col = lerp(lerp(atlasColour(p),atlasColour(p+int2(1,0)),f.x),
                                 lerp(atlasColour(p+int2(0,1)),atlasColour(p+int2(1,1)),f.x),f.y);

                if ((_View==3 || _View==12) && _SurfaceTier>0)
                    col=GroundRadiance(ray,normalWS,world,strata,xy,col,elevation);
                else if (_SunWS.w>0 && !categorical && _View!=6)
                {
                    float3 radial=TransformObjectToWorldDir(ray);
                    float3 V=SafeNormalize(_WorldSpaceCameraPos-world);
                    int region=(int)sampleAtlas((int2)(xy+.5)).g >> 4;
                    bool sea=region==0 || region==7;
                    float3 N=sea ? radial : normalWS;
                    float roughness=sea ? _StarFlux.w : lerp(.84,.38,smoothstep(.56,.91,col.b));
                    if (sea)
                    {
                        float depth=saturate(-lerp(lerp(metres(sampleAtlas(p)),metres(sampleAtlas(p+int2(1,0))),f.x),
                            lerp(metres(sampleAtlas(p+int2(0,1))),metres(sampleAtlas(p+int2(1,1))),f.x),f.y)/4300);
                        col=lerp(float3(.015,.23,.33),float3(.004,.033,.104),sqrt(depth));
                        col*=.72+.28*saturate(dot(N,V));
                    }
                    else
                    {
                        float rock=smoothstep(.08,.47,length(normalWS-radial));
                        col=lerp(col,half3(.24,.17,.12),rock*.64);
                    }
                    float shadeFactor=1;
                    float3 plane=SafeNormalize(cross(ddx(world),ddy(world)));
                    if (!sea && _Chunk>.5) shadeFactor=localShadow(world,N,plane);
                    col=StellarBRDF(col,N,V,_SunWS.xyz,radial,_StarFlux.rgb,_SunWS.w,
                        roughness,sea?.0204:.038,shadeFactor*stellarWindow(radial));
                }
                else
                {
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
                }
                // Contact laboratory only. Project the support sphere along
                // the stellar ray and mark the physical (not render) grid.
                if (_ContactWS.w>0 && _Chunk>.5)
                {
                    float3 offset=world-_ContactWS.xyz;
                    float along=dot(-offset,_SunWS.xyz);
                    float miss=length(offset+along*_SunWS.xyz);
                    float radius=_ContactWS.w;
                    float blur=.08+abs(along)*.045;
                    float occlusion=(1-smoothstep(radius-blur,radius+blur,miss))*step(0,along);
                    col*=1-.76*occlusion*(1-smoothstep(12,65,along));
                    col*=lerp(.37,1,smoothstep(radius,radius*1.65,length(offset)));
                    if (dot(_ContactGridU.xyz,_ContactGridU.xyz)>0)
                    {
                        float2 tile=float2(dot(_ContactGridU,float4(offset,1)),dot(_ContactGridV,float4(offset,1)));
                        float2 edge=abs(frac(tile+.5)-.5)/max(fwidth(tile),1e-6);
                        col=lerp(col,half3(.1,.84,.83),.8*saturate(1.7-min(edge.x,edge.y))*(1-smoothstep(12,30,length(offset))));
                    }
                }
                return categorical ? atlasColour((int2)(xy+.5)) : col;
            }

            half4 Frag(PlanetVaryings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                bool mapped=_View >= 3 && _View < 8 && _Chunk > .5 && _Colour < .5;
                half3 mappedColour=0;
                if(mapped || _View==12 || _WritePatch>.5)
                {
                    mappedColour=geography(normalize(i.planet),n,i.world,i.strata,length(i.planet)-1200000);
                    if(_WritePatch>.5) return half4(mappedColour,PatchPoint(i.world).z);
                    if(_View==12 || _Boundaries<.5) return half4(mappedColour,1);
                }
                if (_View == 9)
                    return half4(lerp(half3(.09,.1,.13),i.detail.x<0 ? half3(.06,.57,.97) : half3(1,.48,.08),
                        saturate(abs(i.detail.x)/12)),1);
                if (_View == 11) return half4(lerp(half3(.025,.16,.32),half3(1,.38,.06),saturate(i.detail.x)),1);
                if (_View == 10) return half4(.035 + i.detail.yzw * .85,1);
                if (_View == 2) return half4(n * 0.5 + 0.5, 1);
                float light = saturate(dot(n, normalize(float3(-0.45, 0.86, -0.65))) * 0.86 + 0.14);
                half3 col = lerp(half3(0.009, 0.029, 0.078), half3(0.19, 0.65, 0.79), light);
                if (_Colour > 0.5)
                {
                    const half3 palette[6] = {half3(.04,.39,.61), half3(.28,.67,.91),
                        half3(.28,.16,.60), half3(.57,.39,.95), half3(.02,.51,.43), half3(.17,.82,.66)};
                    col = palette[(int)_Colour - 1] * (.28 + light * .72);
                }
                if(mapped) col=mappedColour;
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
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlanetVert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Name "LightPatch"
            Tags { "LightMode"="OrbitalLightPatch" }
            // Independent orthographic projection. Camera winding may be inverted.
            Cull Off ZTest LEqual ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlanetVert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Name "LocalDepth"
            Tags { "LightMode"="OrbitalLocalDepth" }
            Cull Off ZTest Always ZWrite Off Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            struct ShadowVertex { float4 pos:SV_POSITION; float height:TEXCOORD0; };
            ShadowVertex Cast(float3 p:POSITION,float4 packed:COLOR,float3 delta:TEXCOORD2)
            {
                float split=_MorphStart>0?1-smoothstep(0,.15,_Time.y-_MorphStart):0;
                float4 world=float4(PlanetPositionWS(p+delta*max(split,_MergeWeight),packed.rgb),1);
                ShadowVertex o;
                float y=dot(_ShadowY,world);
                #if UNITY_UV_STARTS_AT_TOP
                y=-y;
                #endif
                o.pos=float4(dot(_ShadowX,world),y,.5,1);
                o.height=dot(_ShadowZ,world);
                return o;
            }
            float Depth(ShadowVertex i):SV_Target { return i.height; }
            ENDHLSL
        }
        Pass
        {
            Name "PlantRoots"
            Tags { "LightMode"="OrbitalRootHeight" }
            Cull Off ZTest Always ZWrite Off Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Place
            #pragma fragment Height
            float4x4 _RootFrame;
            float _RootSpan;
            struct PlantVertex {float4 p:SV_POSITION;float h:TEXCOORD0;};
            PlantVertex Place(float3 p:POSITION,float4 packed:COLOR,float3 delta:TEXCOORD2)
            {
                float morph=_MorphStart>0?1-smoothstep(0,.15,_Time.y-_MorphStart):0;
                float3 w=PlanetPositionWS(p+delta*max(morph,_MergeWeight),packed.rgb);
                float3 local=mul(_RootFrame,float4(w,1)).xyz;
                PlantVertex o;
                o.p=float4(local.xz*2/_RootSpan,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                o.p.y=-o.p.y;
                #endif
                o.h=local.y;
                return o;
            }
            float Height(PlantVertex i):SV_Target{return i.h;}
            ENDHLSL
        }
        Pass
        {
            Name "OpticalSurface"
            Tags { "LightMode"="OpticalSurface" }
            Cull Back ZTest LEqual ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlanetVert
            #pragma fragment SurfaceId
            // Reserved byte 255 is the near terrain, regardless of catalogue order.
            float4 SurfaceId(PlanetVaryings i):SV_Target{return float4(1,0,0,1);}
            ENDHLSL
        }
    }
}

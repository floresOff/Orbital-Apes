#ifndef OA_PLANET_VERTEX_INCLUDED
#define OA_PLANET_VERTEX_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
    float _Cells, _View, _Chunk, _Boundaries;
    float _Selected, _Colour, _MorphStart, _MergeWeight;
    float4 _OffsetHigh, _OffsetLow, _Pivot, _Anchor, _SunWS;
    float4 _GroundPhase;
    float _SurfaceTier;
    float4 _StarFlux, _ShadowX, _ShadowY, _ShadowZ, _ShadowInfo;
    float4 _GroundEast,_GroundNorth,_GroundUp,_PatchInfo;
CBUFFER_END

float _WritePatch;
float _OriginalTerrain;
float3 PatchPoint(float3 world)
{
    float4 p=float4(world,1);
    return float3(dot(_GroundEast,p)*_PatchInfo.y,dot(_GroundNorth,p)*_PatchInfo.y,dot(_GroundUp,p));
}

// The input is the welded Mesh itself. All passes must use this world position
// before applying their view/projection or a light-specific shadow bias.
float3 PlanetPositionWS(float3 position, float3 correction)
{
    if (_Chunk > 0.5)
    {
        int3 offset = (int3)_OffsetHigh.xyz * 4096 + (int3)_OffsetLow.xyz;
        float3 whole = round(position / _Pivot.w);
        precise float3 remainder = position - whole * _Pivot.w;
        float3 residual = (round(correction * 255.0) - 128.0) * _OffsetHigh.w;
        float3 delta = (float3)(offset + (int3)whole) * _Pivot.w + (remainder + residual);
        return TransformObjectToWorldDir(delta, false) + _Pivot.xyz;
    }
    return TransformObjectToWorld(position);
}

struct PlanetVaryings
{
    float4 position : SV_POSITION;
    float3 normal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float4 edges : TEXCOORD2;
    float3 planet : TEXCOORD3;
    float4 detail : TEXCOORD4;
    float3 world : TEXCOORD5;
    float3 strata : TEXCOORD6;
};

PlanetVaryings PlanetVert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float4 packed : COLOR,
    float4 detail : TEXCOORD1, float3 delta : TEXCOORD2, float3 broad : TEXCOORD3)
{
    PlanetVaryings o;
    o.detail = _Anchor.w > .5 ? detail : 0;
    if (_View==11 && _Anchor.w > .5) o.detail.x=packed.a;
    float split = _MorphStart > 0 ? 1-smoothstep(0,.15,_Time.y-_MorphStart) : 0;
    position += delta * max(split,_MergeWeight);
    float3 world = PlanetPositionWS(position, packed.rgb);
    o.world = world;
    o.position = TransformWorldToHClip(world);
    if(_WritePatch>.5)
    {
        float3 v=PatchPoint(world);
        float z=.5+v.z/8192;
        #if !UNITY_REVERSED_Z
        z=1-z;
        #endif
        o.position=float4(v.xy,z,1);
    }
    // View-space antialiasing only. Identical endpoints share world, broad and normal.
    if ((_View==3 || _View==4) && _Anchor.w > .5)
        normal=lerp(normal,broad,smoothstep(70,1900,distance(world,_WorldSpaceCameraPos))*.86);
    // Do not form a sub-metre UV from a million-metre float. Each patch
    // receives the same global lattice reduced modulo 4096 on the CPU.
    o.strata = _GroundPhase.xyz + (position + (round(packed.rgb*255)-128)*_OffsetHigh.w);
    o.planet = _Anchor.xyz + position;
    o.normal = TransformObjectToWorldNormal(normal);
    if (_View==3 || _View==4)
        o.normal=lerp(o.normal,TransformObjectToWorldDir(normalize(o.planet)),
            lerp(.84*smoothstep(2500,25500,distance(world,_WorldSpaceCameraPos)),
                    .59*smoothstep(5600,41500,distance(world,_WorldSpaceCameraPos)),
                    saturate(_SurfaceTier-1)*(1-_OriginalTerrain)));
    o.uv = uv - 0.5;
    // Interpolate distances from zero at each edge, avoiding cancellation near 1.
    o.edges = float4(uv, 1.0 - uv);
    return o;
}
#endif

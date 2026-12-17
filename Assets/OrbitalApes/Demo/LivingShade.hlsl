#ifndef OA_PLANT_SHADE
#define OA_PLANT_SHADE
float4x4 _WildFrame,_WildLocal;
float3 _WildLight,_WildX,_WildY;
float4 _WildWind,_WildFlux;
float _WildActive;
TEXTURE2D(_WildDepth);SAMPLER(sampler_WildDepth);
float2 GroveUV(float3 p){return float2(dot(p,_WildX),dot(p,_WildY))/_WildWind.w;}
float GroveVisibility(float3 world)
{
    if(_WildActive<.5)return 1;
    float3 q=mul(_WildLocal,float4(world,1)).xyz;
    float2 uv=GroveUV(q);
    float edge=max(abs(uv.x),abs(uv.y));
    if(edge>=.5)return 1;
    float top=SAMPLE_TEXTURE2D_LOD(_WildDepth,sampler_WildDepth,uv+.5,0).r;
    float blocked=smoothstep(.0008,.0028,(top-dot(q,_WildLight))/_WildWind.w);
    return 1-.79*blocked*(1-smoothstep(.39,.5,edge));
}
#endif

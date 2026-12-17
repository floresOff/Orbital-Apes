#ifndef OA_PLANT_SHADE
#define OA_PLANT_SHADE
float4x4 _WildFrame,_WildLocal;
float3 _WildLight,_WildX,_WildY;
float4 _WildWind,_WildFlux,_WildWindow;
float _WildActive, _WildShadowSize;
TEXTURE2D(_WildDepth);SAMPLER(sampler_WildDepth);
float2 GroveUV(float3 p)
{
    p-=_WildWindow.xyz;
    return float2(dot(p,_WildX),dot(p,_WildY))/_WildWind.w;
}
float GroveVisibility(float3 world)
{
    if(_WildActive<.5)return 1;
    float3 q=mul(_WildLocal,float4(world,1)).xyz;
    float2 uv=GroveUV(q);
    float edge=max(abs(uv.x),abs(uv.y));
    if(edge>=.5)return 1;
    // Compare each depth before filtering. The empty texel is -10000 m,
    // so hardware bilinear filtering of raw depths erased thin grass shadows.
    float2 pixel=(uv+.5)*_WildShadowSize-.5;
    int2 cell=clamp(int2(floor(pixel)),0,(int)_WildShadowSize-2);
    float4 depth=float4(LOAD_TEXTURE2D(_WildDepth,cell).r,
                        LOAD_TEXTURE2D(_WildDepth,cell+int2(1,0)).r,
                        LOAD_TEXTURE2D(_WildDepth,cell+int2(0,1)).r,
                        LOAD_TEXTURE2D(_WildDepth,cell+1).r);
    float4 occlusion=smoothstep(.22,1.14,(depth-dot(q,_WildLight))*(_WildShadowSize/_WildWind.w));
    float2 w=frac(pixel);
    float blocked=lerp(lerp(occlusion.x,occlusion.y,w.x),lerp(occlusion.z,occlusion.w,w.x),w.y);
    return 1-.79*_WildWindow.w*blocked*(1-smoothstep(.34,.5,edge));
}
#endif

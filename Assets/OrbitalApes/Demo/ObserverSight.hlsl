#ifndef OA_OBSERVER_SIGHT_INCLUDED
#define OA_OBSERVER_SIGHT_INCLUDED
// XYZ is the vector from the current camera to the selected object in render space.
// W is its protected radius. Evaluate once per instance in the forward pass only.
float4 _OAObserver;

float HideNearStem(float3 stem,float3 sight,float h)
{
    float t=saturate(dot(stem.xz,sight.xz)/max(.01,dot(sight.xz,sight.xz)));
    float2 d=stem.xz-sight.xz*t;
    float radius=lerp(1.,_OAObserver.w,t);
    float vertical=sight.y*t-stem.y;
    float within=smoothstep(-1.3,-.25,vertical)*(1-smoothstep(14*h+1,19*h+2,vertical));
    return (1-smoothstep(radius*radius,(radius+.68)*(radius+.68),dot(d,d)))*within;
}

void ApplyNearCut(float hidden,float2 pixel)
{
    if(hidden>0)clip(frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))))-hidden);
}
#endif

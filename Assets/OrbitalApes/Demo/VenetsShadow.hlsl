#ifndef OA_VENETS_INCLUDED
#define OA_VENETS_INCLUDED
TEXTURE2D(_PortLeaves); SAMPLER(sampler_PortLeaves);
float4x4 _PortLocal;
float _PortActive, _PortMaps;
float3 _PortX, _PortY, _PortSun;
TEXTURE2D(_PortDepth); SAMPLER(sampler_PortDepth);
TEXTURE2D(_PortBed); SAMPLER(sampler_PortBed);
float2 PortUV(float3 p)
{
    p.z-=62;
    return float2(dot(p,_PortX),dot(p,_PortY))+.5;
}
float PortShade(float3 world)
{
    if(_PortActive<1.5) return 1;
    float3 q=mul(_PortLocal,float4(world,1)).xyz;
    float2 at=PortUV(q);
    if(any(abs(at-.5)>.498)) return 1;
    float h=dot(_PortSun,q);
    float shadow=0;
    [unroll] for(int k=-1;k<=1;k++)
    [unroll] for(int j=-1;j<=1;j++)
        shadow+=smoothstep(.41,1.08,SAMPLE_TEXTURE2D_LOD(_PortDepth,sampler_PortDepth,at+float2(k,j)/2048,0).r-h);
    return 1-.093*shadow;
}
#endif

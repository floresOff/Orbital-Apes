#ifndef OA_VENETS_INCLUDED
#define OA_VENETS_INCLUDED
TEXTURE2D(_PortLeaves); SAMPLER(sampler_PortLeaves);
float4x4 _PortLocal;
float _PortActive, _PortMaps, _PortQuality;
float4 _PortOffset;
float3 _PortX, _PortY, _PortSun;
TEXTURE2D(_PortDepth); SAMPLER(sampler_PortDepth);
TEXTURE2D(_PortBed); SAMPLER(sampler_PortBed);
float2 PortUV(float3 p)
{
    return float2(dot(p,_PortX),dot(p,_PortY))+.5-_PortOffset.xy;
}
float PortShade(float3 world)
{
    if(_PortActive<1.5) return 1;
    float3 q=mul(_PortLocal,float4(world,1)).xyz;
    float2 at=PortUV(q);
    if(any(abs(at-.5)>.498)) return 1;
    float h=dot(_PortSun,q);
    if(_PortQuality<1.5)
        return 1-.82*step(.74,SAMPLE_TEXTURE2D_LOD(_PortDepth,sampler_PortDepth,at,0).r-h);
    float shadow=0;
    [unroll] for(int k=-1;k<=1;k++)
    [unroll] for(int j=-1;j<=1;j++)
        shadow+=smoothstep(.84,2.38,(SAMPLE_TEXTURE2D_LOD(_PortDepth,sampler_PortDepth,at+float2(k,j)*_PortOffset.w,0).r-h)/_PortOffset.z);
    float fade=smoothstep(.43,.498,max(abs(at.x-.5),abs(at.y-.5)));
    return 1-.104*shadow*(1-fade);
}
// Sample a wider cone for the low-frequency sky obstruction proxy.
float PortSky(float3 world)
{
    if(_PortActive<1.5 || _PortQuality<2.5) return 1;
    float3 q=mul(_PortLocal,float4(world,1)).xyz;
    float2 at=PortUV(q);
    if(any(abs(at-.5)>.49))return 1;
    float sky=1;
    [unroll] for(int k=0;k<4;k++){
        float2 offset=float2((k&1)?1:-1,k>1?1:-1)*1.5*_PortOffset.w/_PortOffset.z;
        sky-=.13*smoothstep(1,6,SAMPLE_TEXTURE2D_LOD(_PortDepth,sampler_PortDepth,at+offset,0).r-dot(q,_PortSun));
    }
    return sky;
}
#endif

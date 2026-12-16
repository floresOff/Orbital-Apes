// The value and analytical derivative share eight taps. The gradient
// is in lattice cells, not pixels. It has zero normal derivative across
// each cell boundary and follows the exact same 4096 m wrap as Ground.
float4 ReliefField(float3 p,int cells)
{
    int mask=cells-1;
    float3 q=p*(cells/4096.0);
    int3 i=(int3)floor(q);
    float3 u=frac(q);
    float3 t=u*u*(3-2*u);
    float4 a=float4(StrataHash(i,mask),StrataHash(i+int3(0,1,0),mask),
        StrataHash(i+int3(0,0,1),mask),StrataHash(i+int3(0,1,1),mask));
    i.x++;
    float4 b=float4(StrataHash(i,mask),StrataHash(i+int3(0,1,0),mask),
        StrataHash(i+int3(0,0,1),mask),StrataHash(i+int3(0,1,1),mask));
    float4 x=lerp(a,b,t.x);
    float2 y=lerp(x.xz,x.yw,t.y);
    float4 dx=b-a;
    float2 gx=lerp(dx.xz,dx.yw,t.y);
    float3 gradient=float3(lerp(gx.x,gx.y,t.z),
        lerp(x.y-x.x,x.w-x.z,t.z), y.y-y.x)*(6*u*(1-u));
    return float4(gradient,lerp(y.x,y.y,t.z)-.5);
}

// Preserve the silhouette and macro-normal of the actual mountain.
// Restrict weathering to rocky ribs, with small snow pockets on benches.
void Highland(float3 p,float footprint,float3 ray,float range,float high,float slope,
              float desert,float cold,float rock,float mesa,float outcrop,float elevation,
              inout float3 colour,inout float3 normalWS,inout float roughness)
{
    float mask=high*(1-smoothstep(38,142,footprint))*(1-smoothstep(51000,106000,range));
    [branch] if(mask<.004)return;
    float4 ledge=ReliefField(p.zxy+331,32);
    ledge.xyz=ledge.yzx;
    float face=smoothstep(.12,.72,slope+.08*outcrop);
    float aerial=smoothstep(.9,9,footprint);
    float cut=smoothstep(.01,.19,rock-.27)*face;
    float drift=.71*ledge.w+.27*mesa+.43*outcrop;
    float fracture=abs(.69*drift+.31*outcrop);
    float ledges=lerp(.82,1.04,smoothstep(.018,.19,fracture));
    float3 shale=lerp(float3(.267,.229,.204),float3(.118,.107,.099),saturate(.34+.75*drift+.35*face));
    shale*=lerp(float3(1,1,1),float3(1.34,.73,.45),desert);
    float snowline=smoothstep(2860,3610,elevation+drift*515);
    float frost=max(cold,snowline)*(1-smoothstep(.34,.77,slope+.13*drift));
    float3 cap=lerp(float3(.57,.71,.83),float3(.95,.969,1),saturate(.71+.5*drift-face*.51));
    float3 tint=lerp(colour,shale*ledges,cut*(.15+.33*aerial));
    tint=lerp(tint,cap,frost*(.31+.42*aerial));
    tint*=1+clamp(.24*drift,-.13,.14)*(1-.67*frost);
    colour=lerp(colour,tint,mask);
    float3 grad=ledge.xyz-ray*dot(ray,ledge.xyz);
    float strength=mask*(.012+.031*cut)*(1-.73*frost)*(1-smoothstep(32,95,footprint));
    normalWS=normalize(normalWS-TransformObjectToWorldDir(grad,false)*strength);
    roughness=lerp(roughness,.67,mask*frost*aerial);
}

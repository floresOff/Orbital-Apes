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
    // At altitude the sparse vertex normals suppress relief between
    // distant shoulders. Shade broad folds in angular coordinates, while
    // the local surface and the actual horizon still come from the mesh.
    float heightBand=smoothstep(960,2180,elevation);
    float distant=mask*heightBand*smoothstep(570,2420,range)*
                  smoothstep(.031,.28,slope+.045*drift);
    [branch] if(distant>.004){
        // Independent spatial periods keep a cliff band from repeating every 4096 m.
        float4 ridge=ReliefField(ray*525000+31,16);
        float4 ribs=ReliefField(ray*364000+189,64);
        float fine=1-smoothstep(16,54,footprint);
        float value=ridge.w+.245*ribs.w*fine+.094*ledge.w;
        // The fall line follows the existing slope. Stretch structure
        // down the slope by damping the gradient along this direction.
        float3 fall=TransformWorldToObjectDir(normalWS);
        fall=SafeNormalize(fall-dot(fall,ray)*ray);
        float3 g=ridge.xyz+.68*ribs.xyz*fine;
        g-=ray*dot(g,ray);
        g-=fall*dot(fall,g)*.58;
        float3 lateral=ledge.xyz-ray*dot(ray,ledge.xyz);
        lateral-=fall*dot(fall,lateral)*.73;
        float shoulder=value*rsqrt(.009+value*value);
        float3 facet=(.182*g*shoulder-.077*lateral*fine)*(1-.37*frost);
        normalWS=normalize(normalWS+TransformObjectToWorldDir(facet,false)*distant);
        float cleft=smoothstep(.062,.35,abs(value)+.11*ledge.w);
        float streak=smoothstep(.04,.31,abs(ledge.w+.24*ribs.w*fine));
        float exposed=saturate(.31+.63*cleft+.38*streak);
        float3 ledgeTint=lerp(shale*.66,cap,frost*(1-exposed*.61));
        colour=lerp(colour,ledgeTint,distant*exposed*.58);
        colour*=1+distant*(.22-.39*cleft-.14*streak);
    }
}

// Wind slab over compact, blue ice. Integer shear of the repeating
// body-space coordinates keeps the two sides of the wrap in phase.
void SnowBed(float3 p,float3 ray,float footprint,float snow,float outcrop,
              inout float3 colour,inout float3 normalWS,inout float roughness)
{
    float local=snow*(1-smoothstep(.86,4.2,footprint));
    [branch] if(local<.002)return;
    float4 slab=ReliefField(p.zxy+p*2+78,256);
    float4 drift=ReliefField(p.yzx+float3(4,1,1)*p+101,1024);
    float ripple=1-smoothstep(.09,.62,footprint);
    float erosion=slab.w+.32*outcrop+.19*drift.w*ripple;
    float ice=smoothstep(.04,.31,erosion);
    float lip=(1-smoothstep(.01,.13,abs(erosion-.16)))*ripple;
    float3 crust=lerp(colour,float3(.84,.9,.98),.31+.24*drift.w*ripple);
    float3 blue=lerp(float3(.29,.61,.8),float3(.12,.39,.61),smoothstep(.15,.43,erosion));
    colour=lerp(colour,lerp(crust,blue,ice*.83)*(1-.13*lip),local);
    float3 g=slab.yzx+2*slab.xyz;
    g+=ripple*(drift.zxy+drift.xyz*float3(4,1,1))*.29;
    float3 perp=g-ray*dot(g,ray);
    normalWS=normalize(normalWS+TransformObjectToWorldDir(perp,false)*local*(.023+.042*lip));
    roughness=lerp(roughness,lerp(.75,.27,ice),local*.68);
}

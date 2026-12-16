#ifndef OA_LITTORAL
#define OA_LITTORAL
float4 _Column; // RGB vertical optical thickness, w = atmosphere enabled
float4 _WaveClock;

TEXTURE2D(_LitPatch);

float3 SkyTerm(float3 ray,float3 up,float3 L,float rough)
{
    float h=saturate(dot(up,ray));
    float altitude=dot(up,L);
    float gate=smoothstep(-.095,.24,altitude);
    float3 light=exp(-_Column.xyz/max(.12,altitude+.1));
    float3 haze=1-exp(-_Column.xyz/(.18+.82*h));
    float aureole=pow(saturate(dot(L,ray)),lerp(36,3,rough));
    return gate*_Column.w*light*haze*(.49+.43*aureole+.18*(1-h));
}

// Normalised convolution of *water only*. Decoding before filtering
// preserves metre units and prevents cliffs on land tinting the seabed.
void DepthTap(int2 cell,float w,inout float4 sum)
{
    float4 a=sampleAtlas(cell);
    int id=(int)a.g>>4;
    float lake=id==7;
    float water=id==0 || id==7;
    float sand=((int)a.g&15)==5;
    sum+=w*float4(water*max(0,-metres(a)),water,lake,sand);
}
float4 CubicWater(float x)
{
    float q=1-x;
    return float4(q*q*q,4-6*x*x+3*x*x*x,1+3*x+3*x*x-3*x*x*x,x*x*x)/6;
}
float4 WaterColumn(float2 xy)
{
    float4 u=CubicWater(frac(xy.x)),v=CubicWater(frac(xy.y)),a=0;
    int2 cell=int2(floor(xy))-1;
    [unroll] for(int j=0;j<4;j++)
    [unroll] for(int k=0;k<4;k++) DepthTap(cell+int2(k,j),u[k]*v[j],a);
    a.x/=max(.001,a.y);
    return a;
}

TEXTURE2D(_Shelf); SAMPLER(sampler_Shelf);
float3 Chop(float3 p,int cells,float phase,float footprint)
{
    float stride=4096.0/cells;
    float cutoff=1-smoothstep(.22,.91,footprint/stride);
    if(cutoff<=0) return 0;
    float a=6.2831853*phase;
    float3 q=p+stride*float3(cos(a),sin(a),.58*sin(a));
    return cutoff*float3(Field3(q,cells),Field3(q.yzx+1387,cells),Field3(q.zxy+413,cells));
}

void Water(float3 ray,float3 p,float3 up,float3 V,float2 xy,float cover,float footprint,
           float relief,float warp,out float3 water,out float3 waveN,out float gloss)
{
    float4 bed=WaterColumn(xy);
    float lake=saturate(bed.z/max(.001,bed.y));
    float cold=smoothstep(.57,.98,abs(ray.y));
    float province=Field3(ray*2700,16)+.46*Field3(ray*4700+156,32);
    float turbidity=saturate(.22+.39*lake+.36*cold+.48*province+.19*relief);
    // The low-pass pyramid stores numerator and coverage separately.
    // Shore reach follows land coverage over several physical scales.
    float2 st=(xy+.5)/float2(4096,2048);
    float2 b=SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,st,1.3).rg;
    float2 c=SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,st,2.7).rg;
    float2 d=SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,st,4.0).rg;
    float offshore=1-lake;
    float shore=saturate((1-bed.y)*1.52+(1-b.y)*.45+(1-c.y)*.22);
    // A resolved shelf should retain its underwater hue near a headland.
    // Wide depth has less authority where there is land in its footprint.
    float2 wide=b*.62+c*.28+d*.10;
    float low=wide.x/max(.001,wide.y);
    bed.x=lerp(bed.x,low,offshore*wide.y*.63*smoothstep(.22,.96,b.y));
    turbidity=saturate(turbidity+.24*shore);
    // Fractional coastal coverage is independent of the bathymetric spline.
    float inland=smoothstep(.5,.91,cover);
    float depth=lerp(bed.x,6+22*turbidity,lake)*lerp(.09,1,inland);
    float estuary=saturate((1-b.y)*1.6+(1-c.y)*.65);
    depth*=max(.10,1+relief*.22+province*.14-.58*shore-.48*estuary*offshore);
    float path=depth*(.64/max(.45,dot(up,_SunWS.xyz))+.48/max(.42,dot(up,V)));
    float3 trans=exp(-path*float3(.012,.004,.0024)*(1+.65*turbidity));
    float3 sand=lerp(float3(.12,.28,.24),float3(.44,.55,.31),saturate(.38+bed.w*2+.55*province));
    float3 shelf=lerp(float3(.025,.50,.55),float3(.041,.34,.36),turbidity);
    float3 pelagic=lerp(float3(.005,.066,.192),float3(.014,.103,.154),turbidity);
    float3 deep=lerp(float3(.002,.019,.071),float3(.004,.042,.085),turbidity);
    float3 volume=lerp(deep,pelagic,exp(-depth/2250));
    volume=lerp(volume,shelf,exp(-depth/(480+270*turbidity)));
    water=lerp(volume,lerp(shelf,sand,.55*shore),trans);
    if(_Chunk>.5 && _SurfaceTier>1.5){
        float shallows=exp(-depth/107)*(1-lake);
        float sky=saturate(1-dot(up,V));
        float folds=saturate(.49+.6*relief+.29*province);
        float3 clearSea=lerp(float3(.013,.248,.353),float3(.047,.578,.651),folds);
        water=lerp(water,clearSea,shallows*(.38+.35*sky)*(1-smoothstep(45,180,footprint)));
    }
    water*=1+.105*province+.105*relief;
    // Advect periodic noise in body axes. The long waves use direction,
    // small waves use the same reduced chunk phase as ground materials.
    float3 w=.023*Chop(ray*75000,8,_WaveClock.x,footprint/16);
    if(_Chunk>.5 && footprint<125)
    {
        float3 v=p+float3(warp,-warp,relief)*1.4;
        w+=.084*Chop(v,32,_WaveClock.y,footprint);
        w+=.121*Chop(v,256,_WaveClock.z,footprint);
        if(_SurfaceTier>1.5)
            w+=.134*Chop(v+v.zxy,2048,_WaveClock.w,footprint*1.6);
        if(_SurfaceTier>2.5)
            w+=.082*Chop(v*4,4096,_WaveClock.z*7,footprint*4);
        w.xz+=w.zx*float2(.35,-.18);
    }
    w*=lerp(1,.4,lake)*(.83+.36*province);
    waveN=TransformObjectToWorldDir(normalize(ray+w-ray*dot(ray,w)));
    gloss=clamp(_StarFlux.w+.034*province+.044*shore+.064*(1-smoothstep(.04,1,footprint)),.105,.36);
}

// Breakers follow *signed water coverage*, never shifting the atlas edge.
// Width is an approximate distance at atlas resolution. Venets uses its
// local bed instead. Existing four/eight second phases wrap exactly at AE0.
void Swash(float3 p,float footprint,float signedBeach,float coast,
           inout float3 sand,inout float3 water,inout float glossy,inout float waterRough)
{
    float fade=(1-smoothstep(1.45,7.2,footprint))*coast;
    if(fade<.003)return;
    float phase=6.2831853*_WaveClock.z;
    float2 tide=float2(sin(phase),cos(phase));
    float low=Field3(p.yzx+float3(2*tide,33),512);
    float foam=Field3(p+float3(1.4*tide.yx,123),4096);
    float trace=Field3(p.zxy*4+float3(tide,55),4096)*(1-smoothstep(.04,.3,footprint));
    float band=signedBeach+low*2.7+.51*foam;
    float pulse=sin(.91*band+phase+low*1.6);
    float nearEdge=1-smoothstep(.18,1.62+.77*tide.x+.65*foam,abs(band));
    float wet=smoothstep(-7.3,-1.2,band+1.4*pulse);
    float shore=1-smoothstep(1.4,19,band);
    // Wet sand darkens. Broken foam is an opaque diffuse reflectance
    // mixed into the water, without additive light on the night side.
    float glint=smoothstep(.18,.37,trace+.24*foam+.12*low);
    float fan=sin(2.42*band+.57*trace+1.26*foam)*(1-smoothstep(.12,1,footprint));
    sand*=1+fade*(.16*fan*wet+.26*glint-.39*wet);
    sand=lerp(sand,float3(.56,.431,.273),fade*(1-wet)*.17);
    glossy=lerp(glossy,.235,wet*fade);
    float lace=smoothstep(-.09,.25,foam+.45*trace+.14*low);
    float surf=shore*smoothstep(.36,.97,pulse+.45*foam)*(.24+.76*lace);
    surf=max(nearEdge*(.55+.45*lace),surf);
    float3 shallows=lerp(float3(.028,.32,.346),float3(.118,.597,.566),saturate(.51+.57*low+.27*pulse));
    water=lerp(water,shallows,fade*(1-smoothstep(2,31,band))*.68);
    water=lerp(water,float3(.84,.923,.906),fade*surf*.94);
    waterRough=lerp(waterRough,.58,fade*surf);
}

// Local diffuse gather from the illuminated height relief. Two distances
// per spoke, nearer sample also limits visibility of the further emitter.
float3 Gather(float3 world,float3 n,out float openness)
{
    float3 q=PatchPoint(world);
    float fade=_PatchInfo.w*(1-smoothstep(.48,.84,max(abs(q.x),abs(q.y))));
    openness=1;
    if(fade<=0 || _PatchInfo.w<=0 || Cut(8)) return 0;
    float3 normal=float3(dot(n,_GroundEast.xyz),dot(n,_GroundNorth.xyz),dot(n,_GroundUp.xyz));
    float3 bounce=0;
    float blocked=0;
    int count=_SurfaceTier>2.5?8:4;
    float2 axis=float2(.92388,.382683);
    float2 turn=count==8?float2(.707107,.707107):float2(0,1);
    float2 uv=q.xy*.5+.5;
    [loop] for(int j=0;j<count;j++)
    {
        float obstruction=-10;
        [unroll] for(int i=0;i<2;i++)
        {
            float r=(i==0?.035:.14)*_PatchInfo.x;
            float2 sampleUV=uv+axis*(.5*r/_PatchInfo.x);
            #if UNITY_UV_STARTS_AT_TOP
            sampleUV.y=1-sampleUV.y;
            #endif
            float4 a=SAMPLE_TEXTURE2D_LOD(_LitPatch,sampler_LinearClamp,sampleUV,0);
            float slope=(a.a-q.z-.05)/r;
            float visible=smoothstep(obstruction-.075,obstruction+.10,slope)*step(-8000,a.a);
            float receive=saturate(dot(normal,normalize(float3(axis,slope))));
            float weight=visible*receive*(i==0?.72:.28);
            bounce+=a.rgb*weight;
            blocked+=weight;
            obstruction=slope;
        }
        axis=float2(axis.x*turn.x-axis.y*turn.y,dot(axis,turn.yx));
    }
    openness=1-min(.46,blocked/count*1.6)*fade;
    return bounce*(fade*1.65/count);
}
#endif

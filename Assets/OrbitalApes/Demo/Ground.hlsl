#ifndef OA_GROUND_INCLUDED
#define OA_GROUND_INCLUDED
#include "VenetsShadow.hlsl"
#include "LivingShade.hlsl"
#include "PlantPigments.hlsl"
#include "LandingLight.hlsl"
TEXTURE2D_ARRAY(_GroundPigment); SAMPLER(sampler_GroundPigment);
TEXTURE2D_ARRAY(_GroundShape);
float _GroundControl; // Development measurements only: 1 single projection, 2 single stratum.

#include "Littoral.hlsl"
#include "Highland.hlsl"

struct Zone
{
    float4 cover; // sand, permanent snow, woodland, grassland
    float4 ground; // volcanic, water, wet climate, mountain
    float elevation;
    float4 trees; // conifer, humid broadleaf, dry open woodland, steppe
};

Zone Climate(int2 p)
{
    float4 d=sampleAtlas(p);
    int b=(int)d.g & 15,land=(int)d.g>>4,c=(int)d.r>>4;
    Zone z;
    z.cover=float4(b==5,b==9,b==1||b==2||b==6||b==7,b==3||b==4||b==8);
    z.ground=float4(land==5,land==0||land==7,c==1||c==2||c==6||c==8,b==10);
    z.elevation=metres(d);
    z.trees=float4(b==7?1:b==6?.39:0,b==1 || b==2,b==3 || b==4,b==4);
    return z;
}

Zone Habitat(float2 xy)
{
    int2 cell=(int2)floor(xy);
    float2 t=frac(xy);
    float4 w=float4(1-t.x,t.x,1-t.x,t.x)*float4(1-t.y,1-t.y,t.y,t.y);
    Zone a=Climate(cell),b=Climate(cell+int2(1,0)),c=Climate(cell+int2(0,1)),d=Climate(cell+1);
    Zone z;
    z.cover=a.cover*w.x+b.cover*w.y+c.cover*w.z+d.cover*w.w;
    z.ground=a.ground*w.x+b.ground*w.y+c.ground*w.z+d.ground*w.w;
    z.elevation=dot(float4(a.elevation,b.elevation,c.elevation,d.elevation),w);
    z.trees=a.trees*w.x+b.trees*w.y+c.trees*w.z+d.trees*w.w;
    return z;
}

struct SurfaceMix
{
    float4 pigment;
    float3 gradient;
    float ao, f0, total;
};

void Stratum(inout SurfaceMix m,float amount,float index,float3 p,float3 dx,float3 dy,
    float3 axes,float strength)
{
    float4 colour=0,shape=0;
    float3 g=0;
    // The sample gives the gradient along the two projected axes. Their
    // sum is projected onto the actual R2 tangent plane after layer mixing.
    [branch] if(axes.x>.001)
    {
        float4 a=SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape,sampler_GroundPigment,p.zy,index,dx.zy,dy.zy);
        colour+=axes.x*SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundPigment,sampler_GroundPigment,p.zy,index,dx.zy,dy.zy);
        shape+=axes.x*a;
        g.zy+=axes.x*(a.xy*2-1);
    }
    [branch] if(axes.y>.001)
    {
        float4 a=SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape,sampler_GroundPigment,p.xz,index,dx.xz,dy.xz);
        colour+=axes.y*SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundPigment,sampler_GroundPigment,p.xz,index,dx.xz,dy.xz);
        shape+=axes.y*a;
        g.xz+=axes.y*(a.xy*2-1);
    }
    [branch] if(axes.z>.001)
    {
        float4 a=SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundShape,sampler_GroundPigment,p.xy,index,dx.xy,dy.xy);
        colour+=axes.z*SAMPLE_TEXTURE2D_ARRAY_GRAD(_GroundPigment,sampler_GroundPigment,p.xy,index,dx.xy,dy.xy);
        shape+=axes.z*a;
        g.xy+=axes.z*(a.xy*2-1);
    }
    // Height changes coverage in the blend only. No displacement or UV parallax.
    float weight=amount*max(.3,1+1.85*(shape.z-.5));
    m.pigment+=colour*weight;
    m.gradient+=g*(strength*weight);
    m.ao+=shape.w*weight;
    m.f0+=weight*(index==11?.019:index==5?.025:.039);
    m.total+=weight;
}

// Project distant dry stands into the surface, using the same body-fixed
// cell seeds as the outer instance band. Never build or retain a second mesh.
// Geometry samples slope and the categorical atlas at its root. This footprint
// approximation instead uses the receiver's blended habitat and coarse slope.
void DryStands(float3 ray,float3 lamp,float strength,float steppe,float slope,
               float footprint,float grain,inout float3 pigment,inout float shade)
{
    float3 mag=abs(ray);
    int axis=mag.x>max(mag.y,mag.z)?0:mag.y>mag.z?1:2;
    uint face=2*axis+(ray[axis]<0?1:0);
    float major=mag[axis];
    float3 cube=ray*(1200000/major);
    float2 tile=axis==0?cube.yz:axis==1?cube.zx:cube.xy;
    // A small clear margin rather than sampling foreign seeds at a cube edge.
    strength*=smoothstep(0,20,1200000-max(abs(tile.x),abs(tile.y)));
    float2 coord=tile/22.0;
    int2 cell=(int2)floor(coord);
    float3 light=lamp-ray*dot(lamp,ray);
    float3 offset=light*min(11,7/max(.1,dot(lamp,ray)));
    float area=major*major*major;
    float aa=clamp(footprint*.63,.65,6);
    float2 cover=0;
    float tone=0;
    [loop] for(uint k=0u;k<9u;k++){
        int2 delta=int2(k%3u,k/3u)-1;
        uint id=StandSeed(cell+delta,face,true);
        float decision=PlantRoll(id+2);
        if(decision>.32*area)continue;
        float2 diff=(frac(coord)-delta-float2(PlantRoll(id),PlantRoll(id+1)))*22;
        float3 v=axis==0?float3(0,diff):axis==1?float3(diff.y,0,diff.x):float3(diff,0);
        float patches=StandPatch(cube-v);
        float threshold=DryDensity(steppe,patches)*area*saturate(1.17-slope);
        float keep=1-smoothstep(.71,1.24,decision/max(.0001,threshold));
        float3 drift=(v-ray*dot(v,ray))*major;
        float radius=lerp(4.7,8.8,PlantRoll(id+3))*(1+.43*grain);
        float2 dist=float2(length(drift),length(drift+offset));
        float2 mask=keep*(1-smoothstep(radius-aa,radius+aa,dist));
        if(mask.x>cover.x)
            tone=.14+.74*PlantRoll(id+5)+.78*dot(drift,light)/radius+.49*grain;
        cover=max(cover,mask);
    }
    float3 stand=lerp(float3(.033,.057,.024),float3(.132,.169,.079),saturate(tone));
    pigment=lerp(pigment,stand,cover.x*strength);
    shade=1-.66*strength*cover.y*(1-cover.x);
}

float3 GroundRadiance(float3 ray,float3 normalWS,float3 world,float3 p,float2 xy,float3 macroColour,float elevation)
{
    float3 radial=TransformObjectToWorldDir(ray);
    float3 V=SafeNormalize(_WorldSpaceCameraPos-world);
    float range=distance(world,_WorldSpaceCameraPos);
    // Far meshes can be rendered at a compressed scale. Their object-space
    // radius is one, so only body direction is meaningful.
    float footprint=max(length(ddx(ray)),length(ddy(ray)))*1200000;
    if(_Chunk>.5) footprint=max(length(ddx(world)),length(ddy(world)));
    float film=1-smoothstep(800,8500,footprint);
    float fine=_Chunk>.5 ? 1-smoothstep(.22,2.7,footprint) : 0;
    float mid=_Chunk>.5 ? 1-smoothstep(30,lerp(730,430,_OriginalTerrain),footprint) : 0;
    float3 N=normalize(lerp(radial,normalWS,_Chunk>.5 ? 1-smoothstep(10000,300000,range):0));
    float3 local=TransformWorldToObjectDir(N);
    Zone z=Habitat(xy);
    float edge=max(.001,min(.44,max(.65*fwidth(z.ground.y),footprint*.00032)));
    float sea=smoothstep(.5-edge,.5+edge,z.ground.y);
    float shore=1-smoothstep(.001,.008,abs(.5-z.ground.y));
    float slope=length(N-radial);
    float band=Field3(ray*75000,32)+.54*Field3(ray*75000+172,128);
    float large=Field3(ray*1200000,4)*film;
    float mesa=Field3(p,32)*mid;
    float outcrop=Field3(p.zxy+413,256)*mid*(1-smoothstep(2,lerp(72,32,_OriginalTerrain),footprint));
    float scatter=Field3(p,1024)*fine;
    float variation=.4*large+.46*mesa+.54*outcrop+.62*scatter;
    float deposit=saturate(.5+variation+.3*band);
    // The divergence of the smooth surface normals per metre estimates
    // local convexity. Avoid triangle face normals in the material selector.
    float curvature=clamp((dot(ddx(N),ddx(world))+dot(ddy(N),ddy(world)))/
        max(.0001,dot(ddx(world),ddx(world))+dot(ddy(world),ddy(world))),-.4,.4);
    // Atlas elevation zero also occurs inland. It is not a beach mask.
    float beach=1-smoothstep(.014,.075,abs(.5-z.ground.y));
    beach=max(beach,.18*(1-smoothstep(0,42,abs(z.elevation))));
    float moisture=saturate(.12+z.ground.z*.46+beach*.06+shore*.81+.41*variation-curvature);
    float cold=max(z.cover.y,smoothstep(3150,4200,z.elevation+band*330));
    float exposure=smoothstep(.095,.46,slope+.17*variation+.19*z.ground.w+curvature*.27);
    float ice=cold*smoothstep(.095,.46,slope+.53*variation);
    float snow=cold*(1-smoothstep(.35,.68,slope+.19*variation));
    float rock=saturate(exposure+.13*z.ground.w+.12*deposit+
        .56*beach*smoothstep(.15,.43,outcrop+.5*scatter));
    float desert=z.cover.x;
    float garden=saturate(z.cover.w+z.cover.z*.8);
    float3 base=macroColour*(1+film*(.25*band+.22*large));
    base=lerp(base,float3(.26,.205,.157),rock*.75*(1-cold));
    base=lerp(base,float3(.66,.515,.29),beach*mid*(1-cold)*(1-rock));
    base*=1+mid*(mesa*.23+outcrop*.18);
    float rough=.82,f0=.038,ao=1;
    float3 rockTint=lerp(float3(.29,.245,.201),float3(.125,.098,.067),z.ground.x);
    float3 geo=lerp(float3(.246,.149,.078),float3(.667,.358,.138),desert);
    geo=lerp(geo,lerp(float3(.219,.232,.075),float3(.071,.163,.056),z.cover.z),garden);
    geo=lerp(geo,float3(.68,.509,.265),beach);
    geo=lerp(geo,rockTint,rock);
    geo=lerp(geo,lerp(float3(.83,.895,.953),float3(.222,.52,.65),ice),snow);
    base=lerp(base,geo*(1+.58*variation+.19*band),mid*.77);

    // Explicit derivatives outside divergent projection/layer selection.
    float warp=Field3(p,2048);
    float3 uv=(p+float3(mesa+outcrop,scatter-mesa,scatter-outcrop)*1.27+
        float3(warp,-warp,warp)*.23)*.125;
    float3 dx=ddx(uv),dy=ddy(uv);
    float3 weights=local*local;
    weights*=weights;
    weights/=max(.001,dot(weights,1));
    float micro=1-smoothstep(.007,.05,footprint);

    [branch] if(fine>0 && sea<.999)
    {
        float volcanic=z.ground.x;
        float fall=saturate(.32+.66*variation+.22*curvature);
        float loose=smoothstep(.10,.30,slope)*(1-smoothstep(.32,.54,slope))*fall;
        float dust=saturate(desert*(.28+deposit*.55)+garden*.25);
        float exposed=rock*(1-snow);
        float soil=(1-rock)*(1-snow);
        float sand=soil*max(beach,desert*(.72+.28*deposit));
        soil-=sand;
        float green=soil*garden;
        soil-=green;
        float damp=smoothstep(.38,.85,moisture);
        float stone=exposed*(1-loose);
        float basalt=volcanic*stone;
        stone-=basalt;
        float layers=stone*desert;
        stone-=layers;
        float grit=soil*saturate(fall*.65+.12);
        soil-=grit;
        float ash=soil*volcanic;
        soil-=ash;
        float clay=soil*dust;
        soil-=clay;
        float meadow=green*smoothstep(-.31,.26,variation+.09-.15*z.cover.z);
        float share[16]={
            stone*(1-fall),basalt,layers,stone*fall,
            soil*(1-damp),soil*damp,green-meadow,meadow,
            sand*(1-beach),sand*beach,snow*(1-ice),snow*ice,
            grit,clay,ash,exposed*loose
        };
        if(_SurfaceTier<1.5)
        {
            share[0]+=share[3]+share[15]; share[3]=0;share[15]=0;
            share[4]+=share[12]+share[13];share[12]=0;share[13]=0;
            share[7]+=share[6];share[6]=0;
        }
        if(_GroundControl==1) weights=float3(0,0,1);
        SurfaceMix m=(SurfaceMix)0;
        float strength=_SurfaceTier<1.5?.6:1;
        float best=0,runner=0;
        int primary=0;
        [loop] for(int i=0;i<16;i++)
        {
            float amount=share[i];
            if(amount>best){runner=best;best=amount;primary=i;}
            else runner=max(runner,amount);
            [branch] if(amount>.003 && _GroundControl!=2)
                Stratum(m,amount,i,uv,dx,dy,weights,strength);
        }
        if(_GroundControl==2) Stratum(m,1,primary,uv,dx,dy,weights,strength);
        micro*=smoothstep(0,.14,best-runner);
        float inv=1/max(.001,m.total);
        float4 pigment=m.pigment*inv;
        float3 g=m.gradient*inv;
        ao=m.ao*inv;
        f0=m.f0*inv;
        // A rotated projection at 0.9 m and an Ultra grit band at 23 cm.
        [branch] if(_SurfaceTier>1.5 && micro>0)
        {
            // Do not replicate wind ripples at the scale of sand grains.
            int grainId=primary==8 ? 9 : primary;
            float3 small=uv.yzx*8+uv.zxy*3;
            float3 blend=weights.yzx;
            SurfaceMix detail=(SurfaceMix)0;
            Stratum(detail,1,grainId,small,dx.yzx*8+dx.zxy*3,dy.yzx*8+dy.zxy*3,blend,1);
            float3 grad=detail.gradient/detail.total;
            g+=micro*(grad.zxy+.375*grad.yzx)*.51;
            float grain=detail.pigment.a/detail.total-pigment.a;
            pigment.rgb*=1+.54*micro*grain;
            pigment.a+=micro*.42*grain;
            if(_SurfaceTier>2.5)
            {
                SurfaceMix finest=(SurfaceMix)0;
                Stratum(finest,1,grainId,small.zxy*4,dx.xyz*32+dx.yzx*12,dy.xyz*32+dy.yzx*12,blend.zxy,1);
                float3 fg=finest.gradient/finest.total;
                g+=.27*micro*(fg+.375*fg.zxy);
                ao*=lerp(1,finest.ao/finest.total,.38*micro);
            }
        }
        float3 tangent=g-local*dot(local,g);
        float3 perturbed=normalize(local+tangent*1.22);
        if(!Cut(1)) N=normalize(lerp(N,TransformObjectToWorldDir(perturbed),fine));
        base=lerp(base,pigment.rgb*(1+.76*variation+.23*band)*lerp(1,.54,damp*beach),fine);
        rough=lerp(rough,clamp(pigment.a-damp*(beach*.42+.17*rock),.16,.96),fine);
        ao=lerp(1,ao,fine);
    }
    if(_Chunk>.5 && _SurfaceTier>1.5 && sea<.999 && _OriginalTerrain<.5){
        float high=max(z.ground.w,max(z.cover.y,smoothstep(950,2650,z.elevation)));
        high=max(high,smoothstep(.22,.68,slope))*(1-sea);
        Highland(p,footprint,ray,range,high,slope,desert,cold,rock,mesa,outcrop,elevation,base,N,rough);
        SnowBed(p,ray,footprint,snow*(1-sea),outcrop,base,N,rough);
    }
    float3 port=mul(_PortLocal,float4(world,1)).xyz;
    float portWeight=_PortActive>0 ? 1-smoothstep(2650,2860,length(port)) : 0;
    // The survey bed controls the shore. Pigment and distant canopy can
    // fade over a wider interval on dry land without changing that shore.
    float portMaterial=portWeight,portTrees=0,crownAmount=1;
    float bed=0,shelfCover=0;
    if(portWeight>0)
    {
        bed=SAMPLE_TEXTURE2D_LOD(_PortBed,sampler_PortBed,.5+port.xz/5760,0).r;
        float siteElevation=max(port.y+27+dot(port.xz,port.xz)/2400000,0);
        sea=lerp(sea,1-smoothstep(-.5,.4,bed),portWeight);
        float broadPatch=Field3(port,32);
        float fineWeight=1-smoothstep(.35,3.8,footprint);
        float noise=Field3(port,256)*.65+broadPatch*.26+Field3(port,2048)*(.72*fineWeight);
        // Use the site's existing metres-space fields for the sand and dark
        // bottom. Filter details with the surface footprint just as on land.
        shelfCover=smoothstep(-.28,.27,noise+.43*broadPatch);
        float3 turf=lerp(float3(.058,.106,.031),float3(.211,.294,.099),saturate(.51+noise));
        float crag=Field3(port.yzx+17,1024)*fineWeight+.43*Field3(port,2048);
        float3 rockTone=float3(.12,.103,.08)*(.93+crag*.8);
        float3 jungle=lerp(float3(.017,.048,.019),float3(.103,.203,.068),saturate(.48+noise+.32*crag));
        turf=lerp(turf,jungle,smoothstep(165,330,length(port.xz)))*PortStand(port.xz);
        turf=lerp(turf,rockTone,smoothstep(.19,.62,1-dot(radial,normalWS)+.23*crag+.0005*siteElevation));
        turf=lerp(turf,float3(.66,.5,.295),1-smoothstep(.35,2.4,bed));
        float fineLeaf=Field3(port*4,2048)+.53*Field3(port*11,2048);
        turf*=1.04+.26*variation+.55*fineLeaf*(1-smoothstep(.12,1.3,footprint));
        float inland=smoothstep(2,12,bed);
        float siteRadius=length(port.xz);
        float margin=siteRadius+smoothstep(275,1090,siteRadius)*(347*large+154*band+92*broadPatch);
        portMaterial*=1-smoothstep(785,2690,margin)*inland;
        crownAmount=PortCrownAmount(range*range);
        portTrees=portWeight*inland*smoothstep(218,605,margin)*
            smoothstep(410,1630,range)*(1-smoothstep(1030,2490,margin));
        base=lerp(base,turf,portMaterial);
    }
    float3 water=float3(.012,.06,.142),waveN=radial;
    float waterRough=_StarFlux.w;
    if(sea>0)
    {
        if(Cut(16)) water=lerp(float3(.015,.23,.33),float3(.004,.033,.104),sqrt(saturate(-z.elevation/4300)));
        else Water(ray,p,radial,V,xy,z.ground.y,footprint,large+outcrop*.24,mesa+warp*fine,water,waveN,waterRough);
    }
    if(portWeight>0)
    {
        // The graded survey has a shallow lagoon and drops to 55 m, unlike
        // ocean data offshore. Blue survives longer than green on the way
        // through the water. Substrate changes only the reflectance.
        float depthM=max(0,-bed);
        float3 bottom=lerp(float3(.024,.263,.335),float3(.118,.682,.659),shelfCover);
        float3 through=exp(-depthM*float3(.218,.079,.049));
        float3 shoal=lerp(float3(.003,.068,.216),bottom,through);
        float breakers=(1-smoothstep(.23,1.42,abs(bed+.78+.46*mesa)))*(.54+.3*shelfCover);
        shoal=lerp(shoal,float3(.82,.894,.899),breakers);
        water=lerp(water,shoal,portWeight*.97);
    }
    if(_PortActive>0)
    {
        // Viewing-distance haze on the water only. No bathymetry changes outside the site.
        float oceanSky=smoothstep(1700,2750,length(port));
        float3 baySky=lerp(float3(.006,.069,.235),float3(.118,.26,.45),smoothstep(2200,16500,length(port)));
        water=lerp(water,baySky,oceanSky*.94);
    }
    if(_Chunk>.5 && _SurfaceTier>1.5 && !Cut(16)){
        float signedBeach=lerp((z.ground.y-.5)*1840,-bed*3.1,portWeight);
        float edgeFade=1-smoothstep(16,31,abs(signedBeach));
        Swash(p,footprint,signedBeach,edgeFade,base,water,rough,waterRough);
    }
    [branch] if(_Chunk>.5 && sea>.01 && _OABoots.w<-.5)SuitWake(world,radial,water,waveN);
    float dryShade=1;
    N=normalize(lerp(N,waveN,sea));
    rough=lerp(rough,waterRough,sea);
    f0=lerp(f0,.0204,sea);
    if(_OriginalTerrain<.5 && _Chunk>.5){
        float cover=smoothstep(15,192,length(world-_WorldSpaceCameraPos))*(1-snow)*(1-rock)*(1-beach);
        base*=1-cover*z.cover.w*(.14-.2*variation);
        // Match the projected crowns with a body-fixed, filtered understory.
        // Coastal atlas weights include open water. Condition on dry area
        // before masking the result with the actual shoreline below.
        float woods=saturate(z.cover.z/max(.25,1-z.ground.y));
        float2 traits=saturate(z.trees.xy/max(.08,z.cover.z));
        // Retain mineral streaks and leaf litter between rooted patches.
        // Match the broad signals sampled at each stem, without re-sampling noise.
        float vigour=PlantPatch(mesa,outcrop);
        float substrate=(1-rock)*(1-snow)*(1-beach)*(1-sea)*(1-portMaterial);
        float mottling=lerp(.74,1.22,saturate(.49+scatter+.41*variation));
        float nearMix=1-smoothstep(90,450,range);
        float moss=smoothstep(.22,.82,vigour+.19*moisture+.34*scatter);
        float3 humus=lerp(float3(.092,.066,.037),float3(.076,.127,.046),moss);
        base=lerp(base,humus*mottling,woods*substrate*nearMix*(.21+.39*moss));
        float dry=z.trees.z*substrate*(1-smoothstep(21000,47000,range));
        [branch] if(dry>.001){
            // Preserve visible clumps of straw and exposed clay after the last
            // 3D blades fade. Reuse the root fields for broad, dry hollows.
            float fleck=Field3(p.yzx+197,512)*(1-smoothstep(2.2,9,footprint));
            float streak=Field3(p.zxy+p.yzx+61,64)*(1-smoothstep(10,46,footprint));
            float sod=smoothstep(-.28,.26,.38*mesa+.74*outcrop+.69*streak+.62*fleck);
            float3 loam=float3(.148,.085,.043)*(1+.38*variation);
            float3 field=DryGrass(vigour)*mottling*(1.16+.38*band+.57*fleck);
            float3 veld=lerp(loam,field,saturate(.36+.77*sod));
            base=lerp(base,veld,dry*lerp(.58,.40,nearMix));
            float distant=dry*smoothstep(520,1150,range)*(1-smoothstep(4,17,footprint));
            [branch] if(_SurfaceTier>1.5 && distant>.005 && !Cut(1024))
                DryStands(ray,TransformWorldToObjectDir(_SunWS.xyz),distant,
                    saturate(z.trees.w/max(.01,z.trees.z)),slope,footprint,fleck,base,dryShade);
        }
        float distanceMix=smoothstep(36,300,range)*(1-smoothstep(35000,90000,range));
        float landWoods=woods*distanceMix*(1-portMaterial)*(1-beach);
        float area=max(landWoods,portTrees)*(1-snow)*(1-rock)*(1-sea);
        traits=lerp(traits,float2(0,1),portTrees);
        [branch] if(area>.001){
            // The broad field has 21.3 m cells. An integer rotation times
            // three keeps all Cartesian seams periodic without an axis-aligned
            // row of highlights. Transform its differential back to body space.
            const float3x3 warpBasis=float3x3(2,-2,1,1,2,2,-2,-1,2);
            // Bend the lattice with the existing coarse, continuous fields.
            // Avoid warping by the fine band, which is view-filtered.
            float3 drift=float3(mesa,large,band)*24;
            float4 mass=ReliefField(mul(warpBasis,p+drift)+65,64);
            float4 crown=ReliefField(p+121,512);
            float broad=1-smoothstep(7,25,footprint);
            float fineCover=1-smoothstep(2.5,9,footprint);
            float stands=mass.w*broad;
            float crowns=crown.w*fineCover;
            float leaf=saturate(.49+1.21*stands+1.12*crowns+.28*outcrop+.22*mesa);
            float closed=saturate(.85+.40*stands+.16*mesa+.08*band);
            float3 slopeField=mul(mass.xyz,warpBasis)*(.77*broad/3)+crown.xyz*(.68*fineCover);
            float3 gradient=slopeField-ray*dot(ray,slopeField);
            float blend=area*closed*smoothstep(160,830,range);
            if(_SurfaceTier>.5)
                N=normalize(N-TransformObjectToWorldDir(gradient,false)*(.78*blend));
            float top=smoothstep(.04,.96,leaf);
            float3 canopy=PatchTint(vigour)*StandColour(traits.x,traits.y)*
                lerp(float3(.48,.62,.56),float3(1.86,1.96,1.77),top);
            float3 floorTint=lerp(base,canopy,.56);
            base=lerp(base,lerp(floorTint,canopy,closed),area);
            ao*=1-.22*area*(1-top);
            f0=lerp(f0,.018,area);
        }
    }
    base=lerp(base,water,sea);
    if(_SunWS.w<=0)
        return base*ao*(.28+1.03*saturate(dot(N,normalize(mul((float3x3)UNITY_MATRIX_I_V,float3(-.48,.65,.79))))));
    float shade=1;
    if(_Chunk>.5)
    {
        float siteShadow=lerp(1,PortShade(world,normalWS),crownAmount);
        shade=localShadow(world,normalWS,normalWS)*siteShadow*GroveVisibility(world)*dryShade;
    }
    float3 L=_SunWS.xyz;
    float incidence=dot(radial,L);
    float window=stellarWindow(radial);
    float3 flux=_StarFlux.rgb;
    float3 dusk=exp(-_Column.xyz*_Column.w*max(0,rcp(max(.13,incidence)) - 1.6));
    if(_WritePatch>.5)
    {
        // Review controls isolate the albedo of emitters only. Receivers,
        // roughness, direct illumination and exposure are unchanged.
        float3 emitter=Cut(256)?float3(.045,.044,.040):Cut(512)?float3(.89,.93,.97):base;
        return emitter*ao*shade*saturate(dot(N,L))*smoothstep(-.01,.04,incidence);
    }
    float3 direct=StellarBRDF(base,N,V,L,radial,flux*dusk,_SunWS.w,rough,f0,shade*window);
    float openness=1;
    float3 bounce=0;
    if(_Chunk>.5 && _SurfaceTier>1.5 && _PatchInfo.w>0 && !Cut(8))
        bounce=Gather(world,normalWS,openness)*dusk;
    float3 sky=Cut(64)?0:SkyTerm(N,radial,L,1)*(.35+.58*saturate(dot(N,radial)));
    // Approximate diffuse sky return on high-albedo snow in low sun.
    // Shares the atmosphere switch, the daylight gate and stellar flux.
    if(!Cut(64) && _SurfaceTier>1.5 && _OriginalTerrain<.5){
        float lowSun=smoothstep(-.02,.16,incidence)*(1-smoothstep(.22,.55,incidence));
        float scatterGain=lowSun*snow*(1-sea)*_Column.w*saturate(dot(radial,N));
        // Bias the diffuse return toward the short wavelengths
        // scattered out of the stellar beam, retaining the warm direct term.
        sky+=scatterGain*float3(.107,.237,.446);
    }
    if(Cut(128)) {openness=1;ao=1;}
    float3 spec=0;
    if(!Cut(2))
    {
        float3 mirror=reflect(-V,N);
        float fresnel=f0+(1-f0)*pow(1-saturate(dot(N,V)),5);
        spec=SkyTerm(mirror,radial,L,rough)*fresnel*(1-rough*.88)*smoothstep(-.12,.14,dot(mirror,radial));
    }
    float3 extra=0;
    if(portWeight>0 && _Chunk>.5){
        float3 localNormal=mul((float3x3)_PortLocal,N);
        openness*=lerp(1,PortSky(port),portWeight*crownAmount);
        if(_PortOptions.y<2)sky=0;
        if(_PortOptions.y<3)bounce=0;
        if(_PortOptions.w<.5)spec=0;
        extra=base*(PortNight(port)*1.41+PortBounceLight(port,localNormal));
        if(sea>.1 && _PortOptions.w>.5){
            float3 r=mul((float3x3)_PortLocal,reflect(-V,N));
            float fresnel=.023+.18*pow(1-saturate(dot(N,V)),4);
            extra+=PortReflect(port+r*3,r,rough)*float3(.35,.76,.98)*fresnel*sea;
            spec*=lerp(1,.32,sea);
            extra+=float3(.0,.045,.069)*PortDay()*sea*saturate(1+bed/26);
        }
        if(_PortOptions.y>=6)
            // The local aerial tint must follow the same dry-land fade as
            // the canopy, or it draws a bright circle at the survey border.
            extra+=PortAerialTint(range)*PortDay()*lerp(portMaterial,1,sea);
    }
    float3 localLamps=_Chunk>.5?NearbyRadiance(world,N,base,sea)*lerp(1,ao,.37):0;
    return (_Chunk>.5?BootContact(world):1)*(localLamps+direct*lerp(1,ao,.37)+flux*window*openness*(base*ao*(sky+bounce)+spec)+extra*portWeight);
}
#endif

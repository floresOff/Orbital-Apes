#ifndef OA_PLANT_PIGMENTS
#define OA_PLANT_PIGMENTS

uint PlantHash(uint x)
{
    x=(x^(x>>16))*0x7feb352du;
    x=(x^(x>>15))*0x846ca68bu;
    return x^(x>>16);
}
float PlantRoll(uint x){return (PlantHash(x)>>8)*(1.0/16777216);}
uint StandSeed(int2 cell,uint face,bool distant)
{
    uint id=PlantHash((uint)cell.x*0xb5297a4du^(uint)cell.y*0x68e31da4u^face*0x1b56c4e9u^0xE171A001u);
    return distant?PlantHash(id^0x7d92142bu):id;
}
float StandPatch(float3 cube)
{
    return .5+.24*sin(dot(cube,float3(.159,.211,.081)))+.23*sin(dot(cube,float3(.43,-.14,.28)));
}
float DryDensity(float steppe,float patches)
{
    return lerp(lerp(.034,.32,patches),lerp(.006,.078,patches),steppe);
}

float StrataHash(int3 lattice,int mask)
{
    uint3 p=(uint3)(lattice & mask);
    uint k=p.x*1597334677u ^ p.y*3812015801u ^ p.z*2798796415u;
    k=(k^(k>>16))*2246822519u;
    return (k^(k>>13))*(1.0/4294967296.0);
}

// Tileable in Cartesian body axes. The period is the same on every face.
float Field3(float3 p,int cells)
{
    int m=cells-1;
    float3 q=p*(cells/4096.0);
    int3 i=(int3)floor(q);
    float3 t=frac(q); t=t*t*(3-2*t);
    float4 a=float4(StrataHash(i,m),StrataHash(i+int3(0,1,0),m),
        StrataHash(i+int3(0,0,1),m),StrataHash(i+int3(0,1,1),m));
    i.x++;
    float4 b=float4(StrataHash(i,m),StrataHash(i+int3(0,1,0),m),
        StrataHash(i+int3(0,0,1),m),StrataHash(i+int3(0,1,1),m));
    float4 x=lerp(a,b,t.x);
    float2 y=lerp(x.xz,x.yw,t.y);
    return lerp(y.x,y.y,t.z)-.5;
}

// Same two fields in the root kernel and in Ground. Distance only affects
// filtering on the terrain, never the chosen colour of an individual stem.
float PlantPatch(float ridge,float pocket)
{
    return smoothstep(-.32,.32,.78*ridge+.56*pocket);
}
float3 PatchTint(float vigour)
{
    return lerp(float3(1.11,1,.84),float3(.86,1.04,1.07),vigour);
}
float3 DryGrass(float vigour)
{
    return lerp(float3(.292,.184,.073),float3(.149,.154,.056),vigour);
}

// Linear reflectances. A canopy read at a distance has more occluded
// material than a sun-facing leaf. Do not tint incoming light or the sky.
float3 StandColour(float boreal,float wet)
{
    float3 broad=lerp(float3(.074,.136,.047),float3(.054,.14,.051),wet);
    return lerp(broad,float3(.048,.093,.052),boreal);
}

// Preserve variation in the asset, compress the bright chartreuse tops.
// Match the same green response for the planted and the planetary forest.
float3 FoliageColour(float3 paint,float boreal,float wet)
{
    float3 reference=StandColour(boreal,wet);
    float reflectance=dot(paint,float3(.24,.67,.09));
    float exposure=reflectance/(.093+reflectance);
    float3 pigment=lerp(paint,reference*(.52+1.01*exposure),.52);
    return pigment*lerp(float3(.93,1.01,1.06),float3(.54,.69,.96),exposure);
}

// The port model uses local metre coordinates, including in its indirect
// pass. Sun and wind can change without moving these stand boundaries.
float3 PortStand(float2 xz)
{
    float vigour=.5+.28*sin(dot(xz,float2(.089,.057)))+.22*cos(dot(xz,float2(.041,-.131)));
    return PatchTint(vigour)*lerp(.89,1.05,vigour);
}
// Only call in pixel passes. The large notches reach into the silhouette.
// Filter subpixel leaflets before clipping in both colour and shadow maps.
float Frond(float2 uv)
{
    float x=-uv.x-1;
    float t=uv.y*17.0-x*.37+.17*sin(uv.y*19.0);
    float resolved=1-smoothstep(.22,.91,fwidth(t));
    float tooth=abs(frac(t)-.5)*2;
    float notch=smoothstep(.71,.99,tooth)*(.39+.28*sin(6.7*t));
    clip(.998-x-resolved*notch);
    float vein=1-smoothstep(.018,.083,x);
    return .69+.26*uv.y+resolved*(.32*vein+.16*tooth)+.14*x;
}
float3 HerbColour(float3 paint,float dry,float woodland)
{
    float3 litter=lerp(float3(.105,.156,.061),float3(.236,.172,.074),dry);
    float3 green=lerp(paint,litter,.35+.12*woodland);
    return green*lerp(float3(.81,.8,.93),float3(.81,.8,.86),woodland);
}
#endif

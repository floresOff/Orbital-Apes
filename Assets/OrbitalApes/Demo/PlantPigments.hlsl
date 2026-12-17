#ifndef OA_PLANT_PIGMENTS
#define OA_PLANT_PIGMENTS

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

float3 HerbColour(float3 paint,float dry,float woodland)
{
    float3 litter=lerp(float3(.105,.156,.061),float3(.236,.172,.074),dry);
    float3 green=lerp(paint,litter,.35+.12*woodland);
    return green*lerp(float3(.81,.8,.93),float3(.81,.8,.86),woodland);
}
#endif

#ifndef OA_STELLAR_BRDF
#define OA_STELLAR_BRDF

float _SurveyCuts; // Development Player ablations, zero in regular views.
bool Cut(int bit){return ((int)_SurveyCuts & bit)!=0;}

// Irradiance includes chromaticity and exposure. Angular radius is a sine.
float3 StellarBRDF(float3 base,float3 N,float3 V,float3 L,float3 radial,
    float3 irradiance,float radius,float rough,float f0,float shadow)
{
    float cosine=dot(radial,L);
    float gate=smoothstep(-radius,radius,cosine);
    float nl=dot(N,L);
    // Integral of clamped cosine over a uniform strip through the stellar disc.
    float w=max(1e-6,radius);
    float t=saturate(.5+.5*nl/w);
    float diffuse=max(0,nl-w)+w*t*t;
    float nv=max(.0001,dot(N,V));
    float3 H=SafeNormalize(V+L);
    float nh=saturate(dot(N,H)), vh=saturate(dot(V,H));
    float a2=max(.00005,rough*rough*rough*rough+radius*radius*.25);
    float den=nh*nh*(a2-1)+1;
    float D=a2/(PI*den*den);
    float F=f0+(1-f0)*pow(1-vh,5);
    float ggx=.5/max(.0001,diffuse*sqrt(nv*nv*(1-a2)+a2)+nv*sqrt(diffuse*diffuse*(1-a2)+a2));
    return irradiance*diffuse*gate*shadow*(base*(1-F)+(Cut(2)?0:PI*D*ggx*F));
}
#endif

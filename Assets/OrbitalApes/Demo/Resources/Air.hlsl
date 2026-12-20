#ifndef OA_AIR
#define OA_AIR
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

#include "Occultation.hlsl"
TEXTURE2D_X_FLOAT(_AirDepth);
TEXTURE2D(_Optical);
TEXTURE2D(_Sky);
TEXTURE2D(_Through);
TEXTURE2D(_WeatherShadow);
TEXTURE2D(_Cloud);
TEXTURE2D(_History);
float4 _EyeKm, _World, _Ray, _Haze, _Sun, _Light, _Settings, _Grid;
float4 _OAAfterdark;
float4 _Right, _Up, _Forward;
#define R (_EyeKm.w)
#define TOP (_World.x)
#define Q (_Settings.x)
#define STEPS (_Settings.y)

float3 sight(float2 uv)
{
    float2 s=uv*2-1;
    return normalize(_Forward.xyz+s.x*_Right.xyz-s.y*_Up.xyz*_ProjectionParams.x);
}
float opaqueKm(float2 uv,float3 dir)
{
    float depth=SAMPLE_TEXTURE2D_X_LOD(_AirDepth,sampler_PointClamp,uv,0).r;
    return LinearEyeDepth(depth,_ZBufferParams)*_World.y/max(.1,dot(_Forward.xyz,dir));
}
// The reduced atmosphere grid and full-size depth grid do not share
// pixel centres. At orbital range, even 1/4 px along a grazing ray can
// correspond to kilometres of false altitude in the extinction integral.
float distanceKm(float2 uv,float3 dir)
{
    float stop=opaqueKm(uv,dir);
    float3 eye=_EyeKm.xyz;
    if(dot(eye,eye)<9*R*R || stop>length(eye)+R+TOP)return stop;

    // Recover the terrain radius on the ray actually sampled by PointClamp.
    // Re-intersect that local shell on the weather ray. Don't blur the limb
    // or pull an intervening object (including another moon) onto the globe.
    float2 size=GetScaledScreenParams().xy;
    float2 center=(floor(uv*size)+.5)/size;
    float3 proxy=sight(center);
    float range=stop*max(.1,dot(_Forward.xyz,dir))/max(.1,dot(_Forward.xyz,proxy));
    float3 hit=eye+proxy*range;
    float radius=length(hit);
    if(abs(radius-R)>24 || dot(hit,proxy)>=0)return stop;
    float3 offset=cross(eye,dir);
    float square=radius*radius-dot(offset,offset);
    return square>0 ? max(0,-dot(eye,dir)-sqrt(max(0,square))) : stop;
}
float2 interval(float3 p,float3 d,float r)
{
    float mid=-dot(p,d);
    float3 b=cross(p,d);
    float det=r*r-dot(b,b);
    float t=sqrt(max(0,det));
    return det>0 ? max(0,mid+float2(-t,t)) : 0;
}
float phase(float mu,float g)
{
    float k=max(.001,1+g*g-2*g*mu);
    return (1-g*g)/ (4*PI*k*sqrt(k));
}
float2 density(float h)
{
    return exp(-max(0,h)*float2(_Ray.w,_Haze.w))*(1-smoothstep(TOP*.78,TOP,h));
}
float horizon(float h)
{
    return -sqrt(saturate(h*(2*R+h)/((R+h)*(R+h))));
}
float4 optical(float h,float mu)
{
    float2 uv=float2(.5+.5*sign(mu)*sqrt(abs(mu)),sqrt(saturate(h/TOP)));
    return SAMPLE_TEXTURE2D_LOD(_Optical,sampler_LinearClamp,uv,0);
}
float3 sunlight(float h,float mu)
{
    float x=mu-horizon(max(0,h));
    return optical(h,mu).rgb*smoothstep(-_Sun.w,_Sun.w,x);
}
struct AirResult { float4 scatter:SV_Target0; float4 through:SV_Target1; };
AirResult skyView(Varyings i)
{
    float2 uv=i.texcoord;
    float3 d=sight(uv), p=_EyeKm.xyz;
    float stop=distanceKm(uv,d);
    float2 span=interval(p,d,R+TOP);
    span.y=min(span.y,stop);
    AirResult o;
    o.scatter=float4(0,0,0,log2(min(stop,1e6)+1));
    o.through=float4(1,1,1,0);
    if(span.x>=span.y) return o;
    float mu=dot(d,_Sun.xyz);
    float rayPhase=.0596831*(1+mu*mu);
    float miePhase=min(2.4,phase(mu,_World.z));
    float3 sum=0,T=1;
    float3 start=p+d*span.x;
    float len=span.y-span.x;
    // Pack more samples near the observer inside air and near the surface from space.
    float bias=clamp(dot(normalize(start),d)*len/70,-.92,.92);
    float prev=0;
    [loop] for(int j=1;j<=STEPS;j++)
    {
        float t=j/STEPS;
        float end=len*t*(1-bias*(1-t));
        float ds=end-prev;
        float3 v=start+d*((prev+end)*.5);
        prev=end;
        float r=length(v),h=max(0,r-R),z=dot(v,_Sun.xyz)/r;
        float2 rho=density(h);
        float3 mol=_Ray.rgb*rho.x,aer=_Haze.rgb*rho.y;
        float3 ext=mol+aer;
        float4 lut=optical(h,z);
        float sunHeight=z-horizon(h);
        float visible=stellarWindow(v/R);
        float3 direct=visible*lut.rgb*smoothstep(-_Sun.w,_Sun.w,sunHeight);
        float3 ambient=lerp(.2,1,visible)*lut.a*float3(.46,.69,1)*smoothstep(-.16,.22,sunHeight);
        float3 source=(mol*rayPhase+aer*(.92*miePhase))*direct+ext*ambient;
        float3 segment=exp(-ext*ds);
        sum+=T*source*(1-segment)/max(ext,1e-8);
        T*=segment;
    }
    o.scatter.rgb=sum*_Light.rgb*lerp(float3(5.4,4.2,5.5),float3(3.35,5.55,9.3),smoothstep(-.065,.13,dot(normalize(p),_Sun.xyz)+saturate((length(p)-R)/80)));
    float3 ground=p+d*stop;
    float h=length(ground)-R;
    if(abs(h)<24)
    {
        float z=dot(normalize(ground),_Sun.xyz);
        float3 light=optical(max(0,h),z).rgb;
        // LUT is the stellar path. A nearby landing light has already reached
        // the surface, and loses energy only along the observer ray (T).
        float nearby=_OAAfterdark.w*(1-smoothstep(12,28,stop));
        T*=max(nearby,light+float3(.053,.081,.12)*smoothstep(-.08,.14,z));
        o.through.a=1;
    }
    // Daylight veiling of the distant stellar background, preserving the disc.
    if(stop>span.y+1 && length(p)<R+TOP)
    {
        float elevation=dot(normalize(p),_Sun.xyz);
        float mask=1-smoothstep(_Sun.w,3*_Sun.w,length(cross(d,_Sun.xyz)));
        T*=lerp(1,.018,smoothstep(-.075,.13,elevation)*(1-mask)*exp(-max(0,length(p)-R)/15));
    }
    // Short-range photographic lift of the night horizon, in atmosphere only.
    float limb=1-saturate(abs(dot(normalize(p),d)));
    float haze=_OAAfterdark.w*smoothstep(.15,7,stop);
    o.scatter.rgb+=float3(.009,.021,.048)*(.26+.74*limb*limb)*haze;
    o.through.rgb=T;
    return o;
}
#endif

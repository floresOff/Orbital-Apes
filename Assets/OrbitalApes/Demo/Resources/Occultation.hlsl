#ifndef OA_OCCULTATION
#define OA_OCCULTATION
// Body-centred positions in receiver radii. All inputs share one set of axes.
float4 _Blocker[14];
float4 _SolarVector; // centre, photosphere radius
int _BlockerCount;

float fractionOpen(float separation,float radius)
{
    if(separation>=1+radius) return 1;
    if(radius>=1+separation) return 0;
    if(1>=radius+separation) return 1-radius*radius;
    float x=(1+(separation-radius)*(separation+radius))/(2*separation);
    float y=(separation-x)/radius;
    float h=sqrt(saturate(1-x*x));
    // The small segment of a large occluder is ill-conditioned in float.
    float b=radius>30 ? .666667*h*h*h/radius :
        radius*radius*acos(clamp(y,-1,1))-(separation-x)*h;
    return saturate(1-(acos(clamp(x,-1,1))-x*h+b)/PI);
}

float stellarWindow(float3 samplePos)
{
    if(_BlockerCount==0) return 1;
    float3 sun=_SolarVector.xyz-samplePos;
    float sine=_SolarVector.w/length(sun);
    float3 axis=normalize(sun);
    float open=1;
    int hits=0;
    [loop] for(int j=0;j<_BlockerCount;j++)
    {
        float3 v=_Blocker[j].xyz-samplePos;
        float z=dot(axis,v);
        if(z<=0) continue;
        float d=length(cross(axis,v));
        float r=_Blocker[j].w;
        if(d>r+z*sine+.0002*(r+z*sine)) continue;
        float a=asin(sine);
        float f=fractionOpen(atan2(d,z)/a,asin(saturate(r/length(v)))/a);
        if(f<=0){hits=1;open=0;break;}
        if(f<1){hits++;open=f;}
    }
    if(hits<=1) return open;

    // Rare overlapping silhouettes. Trace the union, evaluating each ray only once.
    float3 u=normalize(cross(axis,abs(axis.y)<.8?float3(0,1,0):float3(1,0,0)));
    float3 w=cross(axis,u);
    float uncovered=0;
    [loop] for(int k=0;k<128;k++)
    {
        float2 h=float2(cos(2.39996323*k),sin(2.39996323*k))*sqrt((k+.5)/128)*sine;
        float3 ray=axis*sqrt(1-dot(h,h))+u*h.x+w*h.y;
        float visible=1;
        [loop] for(int m=0;m<_BlockerCount;m++)
        {
            float3 v=_Blocker[m].xyz-samplePos;
            if(dot(ray,v)>0 && length(cross(ray,v))<_Blocker[m].w){visible=0;break;}
        }
        uncovered+=visible;
    }
    return uncovered/128;
}
#endif

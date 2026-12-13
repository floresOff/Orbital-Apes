#ifndef OA_PLASMA
#define OA_PLASMA
float3 hashCell(float3 p)
{
    p=frac(p*float3(.1031,.1030,.0973));
    p+=dot(p,p.yxz+33.33);
    return frac((p.xxy+p.yxx)*p.zyx);
}
float value(float3 p)
{
    float3 f=frac(p);
    f=f*f*(3-2*f);
    float3 q=floor(p);
    float2 s=float2(0,1);
    float4 a=float4(hashCell(q).x,hashCell(q+s.yxx).x,hashCell(q+s.xyx).x,hashCell(q+s.yyx).x);
    q.z++;
    float4 b=float4(hashCell(q).x,hashCell(q+s.yxx).x,hashCell(q+s.xyx).x,hashCell(q+s.yyx).x);
    a=lerp(a,b,f.z);
    return lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
}

// F2-F1 gives a connected network of dark, thin intergranular lanes.
float granules(float3 p,float phase)
{
    float3 f=frac(p),cell=floor(p);
    float a=4,b=4;
    [unroll] for(int i=-1;i<=1;i++)
    [unroll] for(int j=-1;j<=1;j++)
    [unroll] for(int k=-1;k<=1;k++)
    {
        float3 offset=float3(i,j,k);
        float3 h=hashCell(cell+offset);
        float3 v=offset+.20+.60*h+.14*sin(phase+h.zxy*6.283)-f;
        float m=dot(v,v);
        b=min(b,max(a,m));
        a=min(a,m);
    }
    return smoothstep(.005,.32,sqrt(b)-sqrt(a));
}
#endif

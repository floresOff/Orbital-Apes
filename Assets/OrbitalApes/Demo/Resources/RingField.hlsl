#ifndef OA_RING_FIELD
#define OA_RING_FIELD
float4 _RingBelt; // inner / outer radii, half thickness, grain phase
float stripe(float r,float a,float b,float blur)
{
    return smoothstep(a-blur,a+blur,r)*(1-smoothstep(b-blur,b+blur,r));
}
float variation(float x)
{
    float i=floor(x),u=frac(x);
    float2 h=frac(float2(i,i+1)*.1031);
    h*=h+33.33;
    h=frac((h+h)*h);
    return lerp(h.x,h.y,u*u*(3-2*u))-.5;
}
float ringDepth(float r,float width)
{
    float w=max(.0014,width);
    float ice=.18*stripe(r,_RingBelt.x,1.52,w)+1.04*stripe(r,1.527,1.945,w)
             +.56*stripe(r,2.008,2.258,w)+.23*stripe(r,2.285,_RingBelt.y,w);
    ice*=1-.88*stripe(r,1.714,1.732,w)-.98*stripe(r,2.183,2.198,w);
    ice*=1-.65*stripe(r,1.34,1.43,w)-.51*stripe(r,1.815,1.866,w)-.63*stripe(r,2.079,2.11,w);
    float wave=.16*sin(89*r+3*sin(13*r))+.08*sin(191*r+2.6*cos(71*r));
    float lanes=.17*sin(471*r+3*sin(93*r))+.14*cos(876*r+cos(58*r));
    float thread=.13*sin(1814*r+4*sin(504*r))+.09*cos(3958*r+2*sin(397*r));
    float braid=.76*variation(47*r)*saturate(1-16*width)+.68*variation(155*r)*saturate(1-68*width);
    return ice*max(.08,1+braid+wave*saturate(1-10*w)+lanes*saturate(1-105*w)+thread*saturate(1-264*width));
}
float ringTransmission(float3 n,float3 star,float angular)
{
    if(_RingBelt.x<=1 || n.y*star.y>=0) return 1;
    float t=-n.y/star.y;
    float r=length(n.xz+t*star.xz);
    if(r<_RingBelt.x-.05 || r>_RingBelt.y+.05) return 1;
    float mu=max(.001,abs(star.y));
    float penumbra=min(.12,angular*t/mu);
    float through=0;
    [unroll] for(int i=-2;i<=2;i++)
        through+=exp(-ringDepth(r+i*.36*penumbra,.0008+penumbra*.21)/mu);
    return through*.2;
}
#endif

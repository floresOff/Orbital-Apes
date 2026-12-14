#ifndef OA_VOLUME
#define OA_VOLUME
TEXTURE3D(_Noise);
TEXTURE2D(_Land);
TEXTURE2D(_Climate);
float4 _Low, _High, _Storm, _Seed, _Blend;
float3 _PrevEye, _PrevU, _PrevV, _PrevZ;

float4 turbulence(float3 p,float lod)
{
    return SAMPLE_TEXTURE3D_LOD(_Noise,sampler_LinearRepeat,p+_Seed.xyz,lod);
}

float profile(float base,float top,float h)
{
    return smoothstep(base,base+.14*(top-base),h)*(1-smoothstep(base+.53*(top-base),top,h));
}

// One column descriptor for a short segment of the ray. Long grazing
// paths refresh it along the arc, including changes in terrain and climate.
struct Column
{
    float cover,storm,flat,ground,ice;
};
Column weather(float3 n)
{
    float3 flow=n*R-_Low.xyz;
    float4 a=turbulence(flow/1511,0);
    float4 b=turbulence(flow/513+a.gbr*.082,0);
    float z=abs(n.y);
    float land=0,arid=0,height=0;
    if(_Seed.w>0)
    {
        float2 uv=float2(.5+atan2(n.x,-n.z)/(2*PI),.5-asin(clamp(n.y,-1,1))/PI);
        float3 habitat=SAMPLE_TEXTURE2D_LOD(_Climate,sampler_LinearClamp,uv,0).rgb;
        land=habitat.x;
        arid=habitat.y;
        height=habitat.z*8;
    }
    float tropic=n.y-.31*_Sun.y;
    float climate=.13*exp(-48*tropic*tropic)-.09*exp(-65*(z-.42)*(z-.42))
        +.1*exp(-51*(z-.72)*(z-.72))-.13*smoothstep(.82,1,z);
    float front=sin(9*n.z+5*n.x+4*n.y+_High.w+2*a.z+.52*b.r);
    float band=exp(-19*front*front)*smoothstep(.15,.43,z)*(.35+.65*a.b);
    float storm=0;
    float3 offset=n-_Storm.xyz;
    offset+=.052*(a.yzx-.5)+.024*(b.xyz-.5);
    float radius=length(offset);
    if(radius<.49 && _Seed.w>0)
    {
        float3 east=normalize(cross(_Storm.xyz,float3(0,1,0)));
        float3 north=cross(east,_Storm.xyz);
        float angle=atan2(dot(offset,north),dot(offset,east)+1e-6);
        float arm=cos(angle*2+radius*28-2*_Low.w+2.35*(a.z-.5)+.85*sin(angle+_Low.w));
        storm=_Storm.w*(1-smoothstep(.11,.49,radius))*smoothstep(.018,.052,radius)
           *(.54+.46*arm+.28*(a.z-.5));
    }
    Column c;
    c.storm=saturate(storm+.6*band+.8*smoothstep(.60,.82,b.x));
    c.flat=smoothstep(.32,.68,a.z)*(1-c.storm);
    float mean=_World.w-.103+.71*climate-.058*land-.15*arid+.014*height;
    c.cover=saturate(mean+1.55*(a.x-.5)+.52*(b.x-.5)+.22*(b.y-.55)+.39*band);
    float influence=_Seed.w*(1-smoothstep(.08,.47,radius))*_Storm.w;
    c.cover=lerp(c.cover,saturate(.1+.74*storm+.31*b.x+.17*(a.x-.5)),influence);
    // At extreme time compression most small formations cross a pixel
    // within a single frame. Display their long exposure climate envelope.
    c.cover=lerp(c.cover,mean+.09*(turbulence(n*1.6,1).r-.5),_Blend.z);
    c.storm*=1-_Blend.z;
    c.ground=height;
    c.ice=saturate(.6*a.y+.7*b.z+band*.35-.15);
    return c;
}

float cloudDensity(float3 p,float h,Column c,float blur,bool detail)
{
    if(h<.45 || h>18 || h<c.ground) return 0;
    float base=.58+1.18*(1-c.cover)+.48*c.ground;
    float top=lerp(3.1+4*c.cover,3.55,c.flat)+11*smoothstep(.38,1,c.storm);
    float low=profile(base,max(base+.5,top),h);
    float middle=.54*profile(3.9,8.4,h)*smoothstep(.4,.8,c.ice);
    float veil=profile(9,14,h);
    float shape=max(low,middle);
    float result=0;
    if(shape>.001)
    {
        float3 q=p-_Low.xyz*(1-_Blend.z);
        q+=.29*sin(p.yzx*.44+_Low.w);
        float4 lump=turbulence(q/123,blur);
        float4 cells=turbulence(q/36+lump.rgb*.079,blur);
        float body=.40*lump.x+.29*lump.y+.16*cells.y+.15*cells.b;
        float fill=body+.63*(c.cover-.5)-.499-.32*(1-shape);
        if(detail && fill>-.12 && blur<2.6)
        {
            float4 grain=turbulence((q+_High.xyz*.034)/9+cells.gbr*.094,blur+.4);
            fill+=(grain.y+grain.a-1.0)*.084*(1-smoothstep(.4,2.6,blur));
        }
        result=shape*smoothstep(-.075,.23,fill)*(1.02+.83*c.storm);
    }
    if(veil>0 && c.ice>.32)
    {
        float3 q=(p-_High.xyz*(1-_Blend.z))*float3(.002,.021,.009);
        float streak=turbulence(q,blur).b;
        result+=veil*.081*smoothstep(.52,.9,streak+.51*(c.ice-.6))*smoothstep(.15,.55,c.cover);
    }
    result=lerp(result,profile(1,7,h)*.15*saturate((c.cover-.22)*2.5),_Blend.z);
    return result*smoothstep(c.ground,c.ground+.28,h);
}

// Short light cone. Successively wider footprints suppress high-frequency
// shadow noise while following the same volumetric density.
float opticalCloud(float3 p,Column c,float blur,int count)
{
    float tau=0, t=0;
    [loop] for(int j=0;j<count;j++)
    {
        float stepSize=.38+.61*j;
        float3 v=p+_Sun.xyz*(t+.47*stepSize);
        float h=length(v)-R;
        if(h>18) break;
        tau+=stepSize*cloudDensity(v,h,c,max(blur,1+.28*j),false);
        t+=stepSize;
    }
    return tau;
}
float shadowMap(Varyings i):SV_Target
{
    float2 uv=i.texcoord;
    float3 d=sight(uv);
    float3 p=_EyeKm.xyz+d*distanceKm(uv,d);
    float h=length(p)-R;
    float mu=dot(normalize(p),_Sun.xyz);
    if(abs(h)>19 || mu<=0) return 1;
    float stop=interval(p,_Sun.xyz,R+18).y;
    int count=Q<.5?5:Q<1.5?9:15;
    float ds=stop/count;
    float tau=0;
    Column c=weather(normalize(p));
    [loop] for(int j=0;j<count;j++)
    {
        float3 v=p+_Sun.xyz*((j+.42)*ds);
        if(ds>4 && (j&1)==0) c=weather(normalize(v));
        tau+=ds*cloudDensity(v,length(v)-R,c,.75,false);
    }
    return .24+.76*exp(-tau*.72);
}

float2 cloudSpan(float3 d,float maxDistance)
{
    float2 s=interval(_EyeKm.xyz,d,R+18);
    float2 hole=interval(_EyeKm.xyz,d,R+.45);
    if(hole.y>0)
    {
        if(hole.x>0 && maxDistance<hole.y) s.y=min(s.y,hole.x);
        else if(hole.x<=0) s.x=max(s.x,hole.y);
    }
    s.y=min(s.y,maxDistance);
    return s;
}
float4 volume(Varyings i):SV_Target
{
    float2 uv=i.texcoord;
    float3 d=sight(uv);
    float stop=distanceKm(uv,d);
    float2 span=cloudSpan(d,stop);
    if(span.x>=span.y) return 0;

    float fogDistance=max(0,length(_EyeKm.xyz)-R);
    float lod=smoothstep(18,640,fogDistance);
    float blur=1.55*lod;
    int count=(int)lerp(Q<.5?24:Q<1.5?48:64,Q<.5?10:Q<1.5?18:26,lod);
    float len=span.y-span.x;
    float ds=len/count;
    float jitter=frac(52.982*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715)))+_Blend.y);
    float3 origin=_EyeKm.xyz+d*span.x;
    float3 p=origin;
    float start=0;
    float concentrate=(1-lod)*.91*smoothstep(12,80,len);
    jitter=lerp(.5,jitter,_Blend.x>0?1:.72);
    float mu=dot(d,_Sun.xyz);
    float silver=phase(mu,.81);
    float T=1;
    float3 light=0;
    float weighted=0;
    Column c=weather(normalize(p));
    int taps=Q<.5?3:Q<1.5?4:6;
    [loop] for(int j=0;j<count;j++)
    {
        float t=(j+1.0)/count;
        float end=len*t*(1-concentrate*(1-t));
        ds=end-start;
        p=origin+d*(start+jitter*ds);
        start=end;
        // Refresh on fixed sample indices. Distance-threshold updates switch
        // samples across neighbouring rays and draw horizontal contours.
        if(ds>1 || (j&1)==0) c=weather(normalize(p));
        float r=length(p);
        float h=r-R;
        float den=cloudDensity(p,h,c,max(blur,1.35*smoothstep(22,120,end)),Q>.5);
        if(den<.002) continue;
        float z=dot(p,_Sun.xyz)/r;
        float sunHeight=z-horizon(h);
        float visible=stellarWindow(p/R);
        float3 transmitted=visible*sunlight(h,z);
        float depth=opticalCloud(p,c,blur,taps);
        float direct=exp(-depth*1.14);
        float diffuse=.054+.24*exp(-depth*.38);
        float3 bounced=lerp(.2,1,visible)*float3(.43,.64,1)*smoothstep(-.085,.25,sunHeight)*diffuse;
        float rim=silver*exp(-den*2.6)*.72;
        float3 beam=transmitted*(direct*(.59+rim+.49*phase(mu,.48))+.18*exp(-depth*.18));
        float a=1-exp(-den*ds*.78);
        light+=T*a*(beam+bounced);
        weighted+=T*a*(end-.5*ds);
        T*=1-a;
        if(T<.013) break;
    }
    float opacity=1-T;
    float dist=span.x+weighted/max(.0001,opacity);
    float airLength=min(dist,135.0);
    float3 mid=_EyeKm.xyz+d*(dist-.5*airLength);
    float2 rho=density(length(mid)-R);
    float3 airT=exp(-airLength*(rho.x*_Ray.rgb+rho.y*_Haze.rgb));
    float3 ambient=SAMPLE_TEXTURE2D_LOD(_Sky,sampler_LinearClamp,uv,0).rgb;
    float factor=1-exp(-dist*.012);
    float3 color=light*_Light.rgb*float3(1,1.19,1.61)*airT+ambient*factor*opacity;
    return float4(color,opacity);
}

// Use the current colour neighbourhood to reject newly revealed edges.
float4 history(Varyings i):SV_Target
{
    float2 uv=i.texcoord;
    float4 current=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
    if(_Blend.x<=0) return current;
    float3 d=sight(uv);
    float2 limits=cloudSpan(d,distanceKm(uv,d));
    if(limits.x>=limits.y) return current;
    float3 proxy=_EyeKm.xyz+d*lerp(limits.x,limits.y,.49)-_PrevEye;
    float z=dot(_PrevZ,proxy);
    float2 prev=.5+.5*float2(dot(_PrevU,proxy),-dot(_PrevV,proxy)*_ProjectionParams.x)/max(.001,z);
    if(z<=0 || any(prev<0) || any(prev>1)) return current;
    float4 before=SAMPLE_TEXTURE2D_LOD(_History,sampler_LinearClamp,prev,0);
    float4 lo=current,hi=current;
    [unroll] for(int j=0;j<4;j++)
    {
        float2 delta=float2(j==0?1:j==1?-1:0,j==2?1:j==3?-1:0);
        float4 v=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+delta*_Grid.zw,0);
        lo=min(lo,v);
        hi=max(hi,v);
    }
    return lerp(current,clamp(before,lo,hi),_Blend.x*(1-smoothstep(.22,.67,abs(before.a-current.a))));
}
#endif

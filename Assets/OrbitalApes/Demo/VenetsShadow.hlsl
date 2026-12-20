#ifndef OA_VENETS_INCLUDED
#define OA_VENETS_INCLUDED
TEXTURE2D(_PortLeaves); SAMPLER(sampler_PortLeaves);
float4x4 _PortLocal, _PortModel;
float _PortActive, _PortMaps, _PortQuality, _PortFine, _PortWritingFine;
float4 _PortOffset, _PortContact, _PortFlux, _PortColumn, _PortOptions, _PortConditions, _PortExtent;
float3 _PortX, _PortY, _PortSun;
float4 _PortCanopy;
float PortCrownAmount(float distanceSquared)
{
    return 1-smoothstep(_PortCanopy.x,_PortCanopy.y,distanceSquared);
}
TEXTURE2D(_PortDepth); SAMPLER(sampler_PortDepth);
TEXTURE2D(_PortClose);
TEXTURE2D(_PortBed); SAMPLER(sampler_PortBed);
TEXTURE2D(_PortLamps);
TEXTURE2D(_PortField);
float2 PortUV(float3 p,float4 frame)
{
    return (float2(dot(p,_PortX),dot(p,_PortY))-frame.xy)*frame.z+.5;
}
float3 PortAerialTint(float range)
{
    return float3(.046,.112,.174)*smoothstep(360,1970,range);
}
float3 PortDay()
{
    float column=max(0,rcp(max(_PortSun.y,.075))-1.14);
    return _PortFlux.rgb*exp(-_PortColumn.rgb*_PortColumn.w*column)*smoothstep(-.032,.105,_PortSun.y);
}
float PortDepth(float2 uv,bool close)
{
    if(close)return SAMPLE_TEXTURE2D_LOD(_PortClose,sampler_PortDepth,uv,0).r;
    return SAMPLE_TEXTURE2D_LOD(_PortDepth,sampler_PortDepth,uv,0).r;
}
float PortVisibility(float3 p)
{
    if(_PortActive<1.5)return 1;
    float2 uv=PortUV(p,_PortOffset);
    return smoothstep(-.52,-.1,dot(p,_PortSun)-PortDepth(uv,false));
}
float PortFilter(float3 p,float4 frame,bool nearField,float slope,float base)
{
    float2 uv=PortUV(p,frame);
    float edge=max(abs(uv.x-.5),abs(uv.y-.5));
    if(edge>.497)return base;
    float stepM=frame.w/frame.z;
    float height=dot(_PortSun,p);
    float blocker=max(0,PortDepth(uv,nearField)-height);
    // Finite stellar disc. Cap the search to avoid bleeding through thin fronds.
    float spread=clamp(.83+blocker*_PortConditions.x/stepM,.83,_PortOptions.x>1.5?4.1:2.6);
    float bias=(.51+.82*slope)*stepM;
    int count=_PortOptions.x>1.5?16:_PortOptions.x>.5?9:4;
    float occlusion=0;
    float2 d=float2(1,0);
    [loop] for(int i=0;i<count;i++){
        float2 offset=d*sqrt((i+.28)/count)*spread;
        float delta=PortDepth(uv+offset*frame.w,nearField)-height;
        occlusion+=smoothstep(bias,bias+stepM*(.63+slope),delta);
        d=float2(-.73737*d.x-.67549*d.y,.67549*d.x-.73737*d.y);
    }
    return lerp(1-.966*occlusion/count,base,smoothstep(.398,.497,edge));
}
float PortShade(float3 world,float3 n)
{
    if(_PortActive<1.5)return 1;
    float3 q=mul(_PortLocal,float4(world,1)).xyz;
    float3 N=mul((float3x3)_PortLocal,n);
    float slope=1-saturate(dot(N,_PortSun));
    float result=PortFilter(q+N*.093,_PortOffset,false,slope,1);
    if(_PortFine>0)result=lerp(result,PortFilter(q+N*.027,_PortContact,true,slope,result),_PortFine);
    return result;
}
float PortSky(float3 q)
{
    float sky=1;
    if(_PortActive<1.5 || _PortOptions.y<2)return sky;
    [unroll] for(int k=0;k<4;k++){
        float2 offset=float2((k&1)?1:-1,k>1?1:-1)*2.65;
        sky-=.102*(1-PortVisibility(q+float3(offset.x,0,offset.y)));
    }
    return sky;
}
// Stable local light field. A small oblique shear retains vertical sunlit walls.
float2 PortFieldUV(float3 p)
{
    float3 d=p-_PortExtent.xyz;
    return (d.xz+d.y*float2(.37,.26))/_PortExtent.w+.5;
}
float4 PortEmitter(float2 uv)
{
    return SAMPLE_TEXTURE2D_LOD(_PortField,sampler_LinearClamp,uv,0);
}
float3 PortBounceLight(float3 p,float3 n)
{
    if(_PortOptions.y<3 || _PortActive<.5)return 0;
    float2 uv=PortFieldUV(p);
    if(any(abs(uv-.5)>.49))return 0;
    int count=_PortOptions.x>1.5?13:_PortOptions.x>.5?7:3;
    float reach=_PortConditions.w>=0?6:23;
    float2 d=float2(.857,.515);
    float3 sum=0;
    [loop] for(int j=0;j<count;j++){
        float f=(j+.75)/count;
        float2 offset=(d+n.xz*.78)*reach*(.15+.85*f*f);
        float4 src=PortEmitter(uv+offset/_PortExtent.w);
        float h=src.a-p.y;
        float2 xz=offset-h*float2(.37,.26);
        float3 delta=float3(xz.x,h,xz.y);
        float facing=saturate(dot(n,delta)*rsqrt(dot(delta,delta)+.01));
        sum+=src.rgb*(.12+.88*facing)/(1+dot(delta,delta)*6/(reach*reach));
        d=float2(-.73737*d.x-.67549*d.y,.67549*d.x-.73737*d.y);
    }
    return sum*(2.3/count);
}
float3 PortNight(float3 p)
{
    float2 uv=p.xz/1024+.5;
    float night=1-smoothstep(-.115,.1,_PortSun.y);
    if(night==0 || any(abs(uv-.5)>.499))return 0;
    return SAMPLE_TEXTURE2D_LOD(_PortLamps,sampler_LinearClamp,uv,0).rgb*night*(.25+.81*exp(-max(0,p.y-2)*.108));
}
float3 PortReflect(float3 p,float3 ray,float roughness)
{
    float sun=smoothstep(-.17,.37,_PortSun.y);
    float3 sky=lerp(float3(.025,.083,.045),lerp(float3(.64,.82,1.08),float3(.136,.35,.74),
        saturate(ray.y*1.6)),smoothstep(-.13,.09,ray.y));
    sky*=.046+sun;
    sky+=PortDay()*pow(saturate(dot(ray,_PortSun)),lerp(450,12,roughness))*(1-roughness);
    bool indoors=_PortConditions.w>=0;
    if(indoors)sky=float3(.36,.5,.68)*(.42+.47*ray.y)+.65*smoothstep(.87,.98,ray.y);
    if(_PortOptions.x<.5)return sky;
    // Trace the port's captured geometry, including emitters outside the viewport.
    int count=_PortOptions.x>1.5?15:7;
    float3 c=sky;
    float prior=0;
    [loop] for(int j=0;j<count;j++){
        float t=(j+1.0)/count;
        float distance=(.006+t*t*.58)*_PortExtent.w;
        float3 probe=p+ray*distance;
        float2 uv=PortFieldUV(probe);
        if(any(abs(uv-.5)>.495))break;
        float4 sample=PortEmitter(uv);
        float hit=sample.w-probe.y;
        if(hit>=0 && prior<=0 && hit<distance*.47+6 && sample.a>-90){
            float weight=(1-t*.58)*(1-roughness*.83);
            float blur=roughness*roughness*.018;
            float3 local=sample.rgb;
            if(_PortOptions.x>1.5)
                local=(local*2+PortEmitter(uv+float2(blur,0)).rgb+PortEmitter(uv-float2(blur,0)).rgb)*.25;
            c=lerp(sky,local,weight);
            break;
        }
        prior=hit;
    }
    return c;
}
#endif

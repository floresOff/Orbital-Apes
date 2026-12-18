#ifndef OA_HIGH_BAY_LIGHT
#define OA_HIGH_BAY_LIGHT

// Assembly-cell coordinates in metres. Only the lift uses the top two bits of
// the finish byte. Three vertex groups share the one static Venets room draw.
void PositionHoist(inout float3 p, inout float tag)
{
    float section=floor((tag*255+.5)/64);
    tag=(round(tag*255)-64*section)/255;
    if(_BayLift.w<1){p=0;return;}
    p.xz=_BayLift.xy+p.xz*(_BayLift.z*.5);
    if(section==1)p.y+=.56;
    else if(section==2)p.y=.86+(p.y-.30)*((_BayLift.w-1.21)/3.35);
    else p.y+=_BayLift.w-4;
}

// Hide complete foreground gates and service masts when the camera travels
// behind them. Avoid cutting a row of panels in half as the user turns.
bool BayBetween(float3 p,float2 eye)
{
    if(p.y<.07 || p.y>143)return false;
    float2 d=abs(p.xz);
    if(abs(d.y-43)<1.86 && d.x<31.4)return p.z*eye.y>0 && abs(eye.y)>40;
    if(d.x>28.05 && d.x<31.53 && d.y<41)return p.x*eye.x>0 && abs(eye.x)>26;
    if(abs(d.x-59)<1.52)return p.x*eye.x>0 && abs(eye.x)>56;
    float travel=length(eye);
    if(travel<10)return false;
    float2 dir=eye/travel;
    if(d.x>7.72 && d.x<14.06 && p.z>15.61 && p.z<20.43 && p.y<121)
    {
        float2 pivot=float2(sign(p.x)*10.95,18.72);
        return dot(dir,pivot)>0 && travel>17 && abs(dir.x*pivot.y-dir.y*pivot.x)<13.7;
    }
    float along=dot(dir,p.xz);
    float across=abs(dir.x*p.z-dir.y*p.x);
    return along>10 && along<travel+4 && across<8.5+along*.18 && max(d.x,d.y)<105;
}

float BayDaylight(float3 p)
{
    // Project the right-hand window banks onto the steelwork and floor.
    // Members project a broad penumbra, even on distant door panels.
    float travel=max(0,29.52-p.x);
    float2 pane=p.zy+travel*float2(-.34,.53);
    float2 grid=float2(9,15);
    float2 cell=abs(frac((pane-float2(0,9))/grid+.5)-.5)*grid;
    float blur=.12+travel*.086;
    float edge=max(cell.x-3.68,cell.y-3.42);
    float window=smoothstep(-blur,blur,-edge);
    float range=abs(pane.x);
    return window*smoothstep(4-blur,5+blur,range)*(1-smoothstep(38,42,range))*
        smoothstep(4,6,pane.y)*(1-smoothstep(100,120,pane.y));
}

void HighBayLight(float3 p,float finish,float hemi,float3 key,
    inout float3 albedo,out float3 direct,out float3 indirect)
{
    float3 cold=float3(.52,.72,1);
    float3 warm=float3(1,.57,.23);
    float x=abs(p.x), r=length(p.xz);
    float core=exp2(-r*.049);
    float deck=abs(frac((p.y+.51)/7.5+.5)-.5)*7.5;
    float post=length(float2(x-10.95,p.z-17.16));
    float pool=exp2(-post*.48-deck*1.41);
    float right=BayDaylight(p);
    float steel=1-smoothstep(18,43,r);
    float wing=smoothstep(15,30,x);
    float fade=smoothstep(0,8,p.y);
    direct=float3(.47,.59,.78)*(.58+steel*.36+core*.52);
    direct+=cold*right*(.56+.86*wing)+warm*pool;
    indirect=cold*(.102+.075*hemi+.11*core+.072*fade);
    indirect+=warm*(.085*steel+1.01*pool+.06*core);
    indirect+=cold*(.16+.48*max(0,-key.x))*right;
    // Keep an unbroken deep-blue field behind the vehicle.
    if(abs(p.z)>40 || (x>27 && abs(p.z)<4.2))
    {
        float bounce=exp2(-abs(x-10.95)*.32);
        direct*=.42;indirect+=cold*(.044+.10*bounce);
    }
    // Warm local floor reflections under the service lights and a soft
    // contact footprint for the hoist. The same transform drives the deck.
    if(finish==7)albedo*=float3(.225,.278,.358);
    if(p.y<.56)
    {
        float base=length(max(float2(abs(x-11.60),abs(p.z-18.72))-float2(2.42,1.56),0));
        float nearCart=length(max(abs(float2(x-11.4,p.z-14.1))-float2(1.76,1.04),0));
        float farCart=length(max(abs(float2(x-18.6,p.z-(p.x>0?9.6:5.2)))-float2(1.78,1.02),0));
        float contact=max(exp2(-base*1.62),exp2(-min(nearCart,farCart)*2.65));
        float turntable=(1-smoothstep(7.23,7.88,r))*step(p.y,.19);
        float2 footprint=p.xz-_BayFoot.xy;
        float shade=1-smoothstep(_BayFoot.z*.74,_BayFoot.z*1.44+.40,length(footprint));
        float fall=saturate(dot(footprint,float2(-.84,.542))/max(.1,_BayFoot.w));
        float2 shadow=footprint-fall*_BayFoot.w*float2(-.84,.542);
        float penumbra=(1-fall)*exp2(-dot(shadow,shadow)/(1+fall*4))*.76;
        float occlusion=max(turntable,max(contact,max(shade,penumbra)*saturate(_BayFoot.z*4)));
        indirect+=warm*exp2(-abs(x-10.7)*.91)*.41;
        direct*=1-.96*occlusion;
        indirect*=1-.81*occlusion;
    }
}

float3 BayFinish(float3 lit,float3 p,float3 eye,float finish,float facing,float grain)
{
    float x=abs(p.x);
    if(finish==1)
    {
        float pane=floor(p.z*.49)+floor(p.y*.38)*7;
        float light=.76+.24*frac(pane*.61803);
        float3 glass=p.x>0?float3(.62,.79,1):float3(.29,.435,.62);
        lit=glass*light*(.74+.39*smoothstep(3,28,p.y));
    }
    if(finish==3)lit=float3(1.72,1.12,.57)*(.58+.42*facing);
    float3 delta=eye-p;
    float distance=length(delta);
    if(p.y<.56 && facing>0 && finish!=3)
    {
        // A broad reflected bank, evaluated analytically on the ground.
        // No planar reflection camera, texture readback or additional pass.
        float2 dir=-delta.xz/max(distance,.001);
        float reach=clamp((sign(dir.x)*29.5-p.x)/max(.002,abs(dir.x))*sign(dir.x),0,100);
        float glass=1-smoothstep(36,51,abs(p.z+dir.y*reach));
        glass*=smoothstep(.07,.38,abs(dir.x))*smoothstep(4,12,reach*max(.001,facing));
        float3 sheen=glass*float3(.063,.093,.15);
        float path=max(0,(18.72-p.z)/max(.05,dir.y));
        float post=abs(abs(p.x+path*dir.x)-10.95);
        sheen+=float3(.20,.117,.038)*exp2(-post*.58)*smoothstep(0,.29,dir.y);
        float lobe=1-saturate(facing);
        lit+=sheen*lobe*lobe*lerp(.34,.99,grain);
    }
    // Cool diffusion at the two banks of high windows. Keep the centre clear.
    float depth=1-exp2(-max(0,distance-18)*.006);
    float3 fog=float3(.022,.042,.077);
    float altitude=smoothstep(3,22,p.y);
    float side=smoothstep(13,31,x)*(1-smoothstep(32,68,x));
    float beam=side*(.04+altitude*.16)*(.31+.69*BayDaylight(p));
    beam*=p.x>0?1:.37;
    return lerp(lit,fog,depth)+float3(.52,.69,1)*beam;
}
#endif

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
bool BayBetween(float3 p,float2 eye,float group)
{
    if(group==3)return p.x*eye.x>0 && abs(eye.x)>26;
    if(group==2)
    {
        float z=p.z<0?-31:(p.z>12?23:5);
        return eye.y*z>0 && abs(eye.y)>abs(z)-4;
    }
    if(group==1)
    {
        float2 pivot=float2(sign(p.x)*10.95,18.72);
        float travel=length(eye);
        return travel>17 && dot(eye,pivot)>0 && abs(eye.x*pivot.y-eye.y*pivot.x)<13.7*travel;
    }
    if(p.y<.07 || p.y>143)return false;
    float2 d=abs(p.xz);
    if(abs(d.y-43)<2 && d.x<31.4)return p.z*eye.y>0 && abs(eye.y)>40;
    if(abs(d.x-59)<1.52)return p.x*eye.x>0 && abs(eye.x)>56;
    if(p.y>4)return false;
    // Keep storage and carts clear of a low approach to the nozzle.
    float travel=length(eye);
    float2 dir=eye/max(1,travel);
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
    float3 cold=float3(.51,.65,1);
    float3 warm=float3(1,.59,.22);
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
    direct+=cold*right*(.78+1.24*wing)+warm*pool*1.6;
    indirect=cold*(.102+.075*hemi+.11*core+.072*fade);
    indirect+=warm*(.069*steel+1.79*pool+.04*core);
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
        if(p.x<0)farCart=50;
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

float BayTracery(float2 pos)
{
    // One filterable crossbar for each pair of panes. Avoid moire when the
    // far-side wall occupies a few pixels or is seen at a grazing angle.
    float2 pitch=float2(2.0875,2.33333);
    float2 d=abs(frac(pos/pitch+.5)-.5)*pitch;
    float2 px=clamp(fwidth(pos)*.58,.018,.48);
    float2 gaps=smoothstep(.008,.066+px,d);
    return lerp(.13,1,gaps.x*gaps.y);
}

// A perspective ray crossing a broad shaft from the large east window bank.
// Coordinates are constant parallel to the incoming light. Integrate with
// a midpoint on the aperture, softened over the thickness of a window.
// No full-screen buffer or history. Switch off with the low lighting tier.
float BayShaft(float3 eye,float3 delta,float aperture)
{
    float dz=delta.z+.34*delta.x;
    float start=eye.z-.34*(29.52-eye.x);
    float t=(aperture-start)*rcp(max(abs(dz),.01))*sign(dz);
    float slice=abs(dz);
    float3 q=eye+t*delta;
    float edge=min(t,1-t)*slice;
    float wall=29.52-q.x;
    float h=q.y+.53*wall;
    float slit=abs(frac((h-9)/15+.5)-.5)*15;
    float fade=smoothstep(0,8,wall)*(1-smoothstep(15,35,wall));
    float louvre=1-smoothstep(1.13,3.98,slit);
    louvre*=.69+.31*smoothstep(.04,.55,abs(frac((h-9)/2.33)-.5));
    return louvre*fade*smoothstep(-3,4,edge)*smoothstep(4,16,slice)*smoothstep(9,22,h);
}

float3 BayFinish(float3 lit,float3 p,float3 eye,float finish,float facing,float grain)
{
    float x=abs(p.x);
    float3 delta=eye-p;
    float distance=length(delta);
    float2 axis=eye.xz-p.xz;
    float across=abs(eye.x*axis.y-eye.z*axis.x)*rcp(max(1,length(axis)));
    float screen=1-smoothstep(.15,.43,across*rcp(max(1,length(eye.xz))));
    // Dark ballast under the galleries. Diffuse north light on the door.
    float recess=1-smoothstep(15,44,length(p.xz));
    float door=smoothstep(38,42,abs(p.z));
    float level=abs(frac(p.y/7.5+.5)-.5);
    float shadow=exp2(-level*19)*exp2(-abs(x-10.95)*.27-abs(p.z-16)*.26);
    lit*=1-shadow*.5;
    float backdrop=saturate(max(door,.94-recess));
    lit*=lerp(float3(.84,.80,.85),float3(.60,.54,.67),backdrop);
    if(finish==1)
    {
        float2 pos=float2(p.z,p.y-9);
        float2 bank=pos-float2(9,15)*floor(pos/float2(9,15)+.5);
        float lattice=BayTracery(bank+float2(0,1.16666));
        float pane=floor(bank.x*.48)+floor((p.y+.86)*.43)*7;
        float light=.76+.24*frac(pane*.61803);
        float3 glass=p.x>0?float3(.37,.51,.73):float3(.115,.19,.34);
        float day=.54+.68*smoothstep(4,44,p.y);
        float horizon=smoothstep(-3.9,.65,bank.y);
        float glint=smoothstep(3,14,abs(p.z));
        lit=glass*day*light*lerp(.60,1,horizon)*lerp(.56,1,glint)*lattice;
    }
    if(finish==3)lit=float3(1.51,.865,.426)*(.54+.46*facing);
    if(p.y<.56 && facing>0 && finish!=3)
    {
        float2 dir=-delta.xz/max(distance,.001);
        float reach=clamp((sign(dir.x)*29.5-p.x)/max(.002,abs(dir.x))*sign(dir.x),0,100);
        float azimuth=abs(p.z+dir.y*reach);
        float glass=1-smoothstep(36,51,azimuth);
        glass*=smoothstep(.07,.38,abs(dir.x))*smoothstep(4,12,reach*max(.001,facing));
        float ribs=smoothstep(.015,.11,abs(frac(azimuth/9)-.5));
        float3 sheen=glass*float3(.063,.093,.15)*(.56+.44*ribs);
        float path=max(0,(18.72-p.z)/max(.05,dir.y));
        float post=abs(abs(p.x+path*dir.x)-10.95);
        sheen+=float3(.46,.238,.078)*exp2(-post*.97)*smoothstep(0,.29,dir.y);
        float lobe=1-saturate(facing);
        lit+=sheen*lobe*lobe*lerp(.42,.89,grain);
    }
    float d=1-exp2(-max(0,distance-18)*.006);
    float3 fog=float3(.024,.037,.068);
    float altitude=smoothstep(3,22,p.y);
    float side=smoothstep(13,31,x)*(1-smoothstep(32,68,x));
    float beam=side*(.018+altitude*.088)*(.25+.75*BayDaylight(p));
    beam*=p.x>0?1:.27;
    if(_PortOptions.y>=3)
        beam+=.097*BayShaft(eye,-delta,9)+.043*BayShaft(eye,-delta,18);
    float haze=saturate(max(0,distance-9)*.055);
    // Keep detail away from the work axis. The low-key fill sits behind
    // the stack and does not change the vehicle's material or selection.
    float quiet=screen*smoothstep(8,21,length(p.xz));
    float3 room=lerp(lit*(1-.64*quiet),fog,d)+float3(.52,.63,1)*beam*haze;
    // During close inspection the specimen needs a quiet background at
    // every camera angle. This only affects the room, never the part.
    return _BayFoot.w<0 ? lerp(room,float3(.019,.032,.057),.76) : room;
}
#endif

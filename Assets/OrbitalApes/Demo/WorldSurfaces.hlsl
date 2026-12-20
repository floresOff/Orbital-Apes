// Diagnostic cloud tops, locked to the rotation in the ephemeris. These
// directions live in body space. No longitude seam or extra weather clock.
float3 turnJet(float3 p,float3 centre,float width,float height,float rotation,out float eye)
{
    float3 c=normalize(centre);
    float3 east=normalize(cross(float3(0,1,0),c));
    float3 north=cross(c,east);
    float2 shape=float2(width,height);
    float2 uv=float2(dot(p,east),dot(p,north))/shape;
    float r=length(uv);
    float facing=smoothstep(.72,.92,dot(p,c));
    float influence=facing*(1-smoothstep(.29,1.67,r));
    eye=facing*(1-smoothstep(.67,1.13,r));
    float s,t;
    // Keep an inner spiral instead of rotating the core as a solid oval.
    sincos(rotation*influence*(1-.46*saturate(r)),s,t);
    float2 d=(uv*(t-1)+float2(-uv.y,uv.x)*s)*shape;
    return normalize(p+east*d.x+north*d.y);
}

float visibleBand(float metre,float footprint)
{
    return 1-smoothstep(.38,1.12,metre*footprint);
}

float3 JetClouds(float3 n,float3 pigment,float limb,float footprint)
{
    bool amber=_BodyStyle==4;
    bool blue=_BodyStyle==6;
    bool dense=_BodyStyle==2 || _BodyStyle==13;
    bool detailed=_Finish.z>.5;
    float3 flow=n;
    float eye=0,eddy=0;
    if(amber){
        flow=turnJet(flow,float3(-.34,-.24,-.91),.249,.108,4.71,eye);
        flow=turnJet(flow,float3(.84,.34,.41),.157,.068,-3.36,eddy);
    }else if(blue){
        flow=turnJet(flow,float3(.71,-.36,-.61),.22,.119,-3.6,eye);
        flow=turnJet(flow,float3(-.68,.22,.71),.124,.087,3.8,eddy);
    }else if(!dense){
        flow=turnJet(flow,float3(-.39,.51,.73),.15,.066,-2.36,eddy);
    }
    float shift=(_BodyStyle+1)*5.31;
    float curl=noise(flow*5.7+shift)-.5;
    float cloud=noise(flow*17.3+3.4*curl+shift)-.5;
    float dist=amber?.026:blue?.044:dense?.128:.014;
    float lat=flow.y+dist*(curl+.48*cloud);
    float drift=sin(31*lat+.81*curl);
    float3 shear=float3(flow.x,lat,flow.z);
    shear.xz+=float2(-flow.z,flow.x)*(.23*drift+.04*cloud);
    float a=noise(shear*float3(9,65,9)+curl+shift)-.5;
    float b=0;
    if(detailed){
        b=(noise(shear*float3(42,176,42)+3*a+cloud)-.5)*visibleBand(176,footprint);
        if(_Finish.z>1.5)
            b+=.52*(noise(shear*float3(127,407,127)+3*b)-.5)*visibleBand(407,footprint);
    }
    float turbulent=lat+dist*(.55*a+.26*b);
    float fine=visibleBand(215,footprint)*sin(392*turbulent+5*cloud+3*b);
    float belt=noise(float3(turbulent*(amber?36:62),shift,1.42))-.5;
    float filaments=.37*a+.27*b+.07*fine;
    float3 colour;
    if(amber){
        float lanes=.51+.26*sin(turbulent*34+.92*drift)+.74*belt+filaments;
        float3 ochre=lerp(float3(.29,.089,.034),pigment*.94,smoothstep(.02,.58,lanes));
        colour=lerp(ochre,float3(1,.907,.762),smoothstep(.48,.98,lanes));
        float curlLight=saturate(.49+.59*a+.87*b+.42*cloud+.29*curl);
        float3 umber=lerp(float3(.29,.061,.018),float3(1,.49,.204),curlLight);
        colour=lerp(colour,umber,eye*saturate(.79+.67*a));
        float3 pearl=lerp(float3(.45,.223,.118),float3(1,.948,.838),curlLight);
        colour=lerp(colour,pearl,eddy*saturate(.73+.8*b+.44*curl));
    }else if(blue){
        float bands=.52+.26*sin(20*turbulent)+.18*belt+filaments*.52;
        colour=lerp(float3(.026,.092,.35),float3(.23,.64,.96),saturate(bands));
        colour*=1-.56*eye-.31*eddy;
        float cirrus=smoothstep(.33,.56,a+.43*b+.09*fine+.23*eye+.16*eddy);
        colour=lerp(colour,float3(.79,.94,.99),cirrus*.79);
    }else if(dense){
        float swirls=.5+.68*curl+.48*cloud+.34*filaments+.15*sin(14*lat+cloud);
        colour=lerp(pigment*float3(.69,.47,.29),lerp(pigment,1,.65),saturate(swirls));
    }else{
        float lanes=.48+.19*sin(22*turbulent)+.52*belt+filaments*.59;
        colour=lerp(float3(.44,.271,.126),float3(.994,.875,.653),saturate(lanes));
        colour=lerp(colour,float3(.27,.374,.486),smoothstep(.69,.996,abs(lat))*.72);
        colour=lerp(colour,float3(.94,.87,.7),eddy*.59);
    }
    return colour*(1-.33*limb*limb);
}

// A crater has compact support inside its body-space 3D cell. The
// projected centre must be near the sphere, otherwise the cell is empty.
// The envelope goes to zero before the nearest possible lattice boundary.
void Impact(float3 p,float3 n,float scale,float footprint,float density,
            inout float3 normalDelta,inout float ejecta)
{
    float fade=visibleBand(scale*6,footprint);
    if(fade<=0)return;
    float3 cell=floor(p);
    float h=hash(cell);
    float3 centre=float3(hash(cell+17),hash(cell+39),hash(cell-8));
    float3 delta=frac(p)-(.4+.2*centre);
    float altitude=dot(delta,n);
    float mask=fade*(1-smoothstep(.096,.186,abs(altitude)))*step(h,density);
    float3 radial=delta-n*altitude;
    float size=.114+.124*hash(cell+6);
    float radius=length(radial)/size;
    float outer=1-smoothstep(1.09,1.42,radius);
    float rim=exp2(-62*(radius-.89)*(radius-.89));
    float floorMask=1-smoothstep(.32,.85,radius);
    float outerSlope=smoothstep(.81,.98,radius)*(1-smoothstep(.98,1.37,radius));
    float slope=.39*outerSlope-.72*smoothstep(.26,.64,radius)*(1-smoothstep(.63,.9,radius));
    normalDelta+=mask*outer*radial*(slope/max(.001,length(radial)));
    ejecta+=mask*outer*(.42*rim+.17*outerSlope-.28*floorMask);
}

// The same body-fixed impact centres at every range. Young pits have steep
// walls, old ones have broader aprons. Fade before sub-pixel craters sparkle.
void SelenaPit(float3 n, float3 p, float rate, float pixelWidth, float material,
               inout float3 tilt, inout float lightness)
{
    float visibility = visibleBand(rate*3.1,pixelWidth);
    if(visibility<=0)return;
    float3 cell=floor(p);
    float3 offset=float3(hash(cell+17),hash(cell+39),hash(cell-8));
    float3 q=frac(p)-(.452+.096*offset);
    float h=dot(q,n);
    // Even an oblique cut through a rim must end before the cell face.
    float depth=visibility*(1-smoothstep(.04,.31,abs(h)))*(1-smoothstep(.41,.45,length(q)));
    float3 radial=q-n*h;
    float size=.072+.235*pow(hash(cell+6),1.25);
    float u=length(radial)/size;
    float age=hash(cell-7);
    float wear=lerp(.97,.36,age*age);
    wear*=lerp(.46,1,smoothstep(-.19,.18,material));
    float k=depth*wear*(1-smoothstep(1.09,1.42,u));
    float3 axis=radial/max(.0001,length(radial));
    float r=u*(1+.069*dot(axis,offset-.5)+.11*material);
    float width=.112+.1*age+.11*saturate(rate*pixelWidth);
    float rim=(r-.87)/width;
    float lip=exp2(-2*rim*rim);
    float apron=smoothstep(.855,.98,r)*(1-smoothstep(1.01,1.36,r));
    float wall=smoothstep(.16,.52,r)*(1-smoothstep(.73,.92,r));
    float core=saturate((size-.17)*12)*(1-smoothstep(.12,.27,r));
    float inside=1-smoothstep(.49,.85,r);
    float incidence=saturate(dot(n,_SunOS.xyz));
    float shelter=smoothstep(.26,.9,dot(axis,_SunOS.xyz))*(1-smoothstep(.18,.68,incidence));
    tilt+=k*axis*(.49*apron-1.18*wall+.34*core);
    lightness+=k*(.48*lip+.12*apron-(.39+.5*shelter)*inside+.14*core);
}

void SelenaRegolith(float3 n, float footprint, float folds, float grain,
                    inout float3 slopes, inout float lightness)
{
    // All coordinates live on the sphere. Stagger scales and axes to avoid
    // alignment, and attenuate microfacets towards the limb.
    float close=visibleBand(262,footprint);
    if(close<=0 || _Finish.z<.5)return;
    float3 shifted=n+float3(-.2,.3,.14);
    float3 grit=float3(noise(shifted*431.0),noise(shifted.yzx*738.0),noise(shifted.zxy*1327.0))-.5;
    float3 facet=grit*(1-smoothstep(.38,1.15,footprint*float3(431,738,1327)));
    float scars=facet.x+.58*facet.y+.4*facet.z;
    slopes+=close*(facet*.53+facet.yzx*.27);
    lightness+=close*(.26*scars+.14*grain);
    float wear=.66*(folds-.5)+.47*grain+.32*scars;
    SelenaPit(n,n*42+61.36,42,footprint,wear,slopes,lightness);
    SelenaPit(n,n*83.3-229.59,83.3,footprint,wear,slopes,lightness);
    SelenaPit(n,n*153.6+77.14,153.6,footprint,wear,slopes,lightness);
    if(_Finish.z>1.5){
        SelenaPit(n,n*204.7-18.42,204.7,footprint,wear,slopes,lightness);
        SelenaPit(n,n*322.4+175.8,322.4,footprint,wear,slopes,lightness);
        SelenaPit(n,n*513.9+194.2,513.9,footprint,wear,slopes,lightness);
    }
}

void Crust(float3 n,float footprint,inout float3 colour,inout float rough,out float3 N)
{
    float seed=9.271*_BodyStyle;
    float3 p=n+float3(seed,3,-seed);
    bool ice=_BodyStyle==7 || _BodyStyle==11 || _BodyStyle==12;
    bool oldIce=_BodyStyle==12;
    bool lava=_BodyStyle==1 || _BodyStyle==10;
    bool ochre=_BodyStyle==3;
    float terrain=noise(p*3.6);
    float uplift=noise(p*11+1.79*terrain);
    float fold=noise(p*33+2.7*uplift+terrain);
    float grain=(noise(p*93+3*fold)-.5)*visibleBand(93,footprint);
    float fine=_Finish.z>.5?(noise(p*289+fold)-.5)*visibleBand(289,footprint):0;
    float field=.55*terrain+.28*uplift+.17*fold+.086*grain+.042*fine;
    float3 relief=0;
    float rim=0;
    float density=ochre?.43:oldIce?.99:ice?.35:lava?.48:.93;
    Impact(n*5.7+seed,n,5.7,footprint,density,relief,rim);
    Impact(n*14.1+seed*3,n,14.1,footprint,density,relief,rim);
    if(_Finish.z>.5){
        Impact(n*27.3+seed*2,n,27.3,footprint,density,relief,rim);
        Impact(n*57.5+seed,n,57.5,footprint,density,relief,rim);
    }
    if(_Finish.z>1.5)Impact(n*116+seed*4,n,116,footprint,density,relief,rim);

    if(_BodyStyle==9){
        SelenaRegolith(n,footprint,fold,grain,relief,rim);
        float mare=smoothstep(.33,.56,field+.085*grain+.063*fine);
        colour=lerp(float3(.044,.045,.049),float3(.118,.118,.123),mare)*(.9+.20*fold);
        rough=.93;
    }else if(oldIce){
        // Entrapped dust in an old, cratered ice shell. No active plumes.
        float mantle=smoothstep(.35,.68,field+.13*grain);
        colour=lerp(float3(.21,.22,.21),float3(.88,.897,.824),mantle);
        float scar=abs(n.x-.41*n.z+.17*(uplift-.5)+.028*fold);
        colour*=.97-.31*(1-smoothstep(.01,.045,scar));
        rough=lerp(.72,.44,mantle);
    }else if(ice){
        float3 frost=_BodyStyle==7?float3(.74,.725,.91):float3(.74,.91,.98);
        float3 floorTone=colour*float3(.25,.36,.48);
        colour=lerp(floorTone,frost,smoothstep(.22,.74,field+.13*grain));
        // Branching fracture lines, stable on the rotating body. Soften
        // narrow features in the distance instead of drawing subpixel lines.
        float warp=noise(p*8+terrain+.41*uplift)+.061*grain;
        float cracks=(1-smoothstep(.004,.033,abs(warp-.43)))*visibleBand(132,footprint);
        cracks*=smoothstep(.35,.68,fold+.37*terrain);
        colour*=1-.69*cracks;
        rough=lerp(.27,.73,saturate(field+.21*fine));
    }else if(_BodyStyle==10){
        // Ochre highlands and cooled, dark floors. No permanent magma sea.
        float deposits=smoothstep(.24,.53,field-.24*grain);
        float3 rust=lerp(float3(.135,.044,.017),float3(.83,.46,.159),deposits);
        colour=lerp(rust,float3(.91,.735,.46),smoothstep(.59,.72,field+.1*fold));
        rough=.84;
    }else if(lava){
        float crust=smoothstep(.34,.62,field+.093*grain);
        float fractures=1-smoothstep(.014,.089,abs(uplift+.18*fold-.56));
        float3 ash=lerp(float3(.069,.048,.045),colour*.49,crust);
        // Mineral material only. No added emission or night-side illumination.
        colour=lerp(ash,colour,saturate(fractures*.76+smoothstep(.57,.74,field)));
        rough=lerp(.61,.9,crust);
    }else if(ochre){
        float terraces=sin(43*field+6*uplift)*visibleBand(90,footprint);
        float plains=smoothstep(.28,.65,field+.047*terraces+.06*grain);
        colour=lerp(colour*float3(.37,.23,.22),float3(.879,.238,.126),plains);
        colour*=.78+.37*fold+.14*grain;
    }else{
        float basin=smoothstep(.32,.53,field);
        colour*=.36+.7*basin+.29*grain+.21*fine;
    }
    float3 rock=float3(grain,fold-.5,fine);
    relief+=rock*(_Finish.w*.92);
    N=normalize(n+relief-n*dot(n,relief));
    colour*=clamp(1+rim+.18*grain+.21*fine,.56,1.55);
}

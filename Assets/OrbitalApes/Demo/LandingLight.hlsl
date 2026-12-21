#ifndef OA_LOCAL_LIGHTS
#define OA_LOCAL_LIGHTS

// World axes, metres relative to the camera. Cleared on every camera change.
// The celestial lighting and probe/render space conversion remain authoritative.
float4 _OAAfterdark;     // unit direction of the strongest visible moon, night adaptation
float4 _OAField;         // local up, relative strength of the reflected key
float4 _OATouch;         // centre of landing gear, strength of soft occlusion
float4 _OABoots;         // local ambient occlusion below the sole plane
float4 _OABeamStart[8];  // source position and inverse range squared
float4 _OABeamAxis[8];   // outward optical axis, cosine of outer half angle
float4 _OABeamTint[8];   // linear spectrum x intensity, cosine of inner half angle
float _OABeamCount;

// The wake is an optical contact cue on the existing water surface.
// Both phase and velocity come from the suit snapshot, not render time.
float4 _OASwim;
void SuitWake(float3 world,float3 up,inout float3 pigment,inout float3 n)
{
    float3 q=world-_WorldSpaceCameraPos-_OABoots.xyz;
    q-=up*dot(q,up);
    float r2=dot(q,q);
    [branch] if(r2>4.0)return;
    float speed=saturate(length(_OASwim.xyz)*1.2);
    float aft=max(0,-dot(q,_OASwim.xyz));
    float3 delta=q+_OASwim.xyz*(.08+.38*aft);
    float r=sqrt(max(.00001,dot(delta,delta)));
    float3 dir=delta/r;
    float mask=(1-smoothstep(.22,.91+.75*speed,r))*(1-smoothstep(2.0,4.0,r2));
    float disturbance=sin(dot(float3(14,22,17),q))*.32+sin(dot(float3(19,-4,25),q))*.43;
    float theta=r*28-_OASwim.w+disturbance;
    float wave=sin(theta)+.36*sin(1.63*r*28-_OASwim.w*2-disturbance);
    float crest=pow(saturate(.88*wave),5.0)*mask;
    pigment*=1-.56*(1-smoothstep(.12,.37,sqrt(r2)));
    pigment+=float3(.28,.39,.45)*crest*(.27+speed*.53);
    n=normalize(n+dir*mask*wave*(.052+speed*.085));
}

float BootContact(float3 world)
{
    if(_OABoots.w<.5)return 1;
    float3 d=world-_WorldSpaceCameraPos-_OABoots.xyz;
    return 1-.72*exp2(-dot(d,d)*16);
}

float3 LitVicinity(float3 world,float3 normal,float3 pigment,float water)
{
    float3 relative=world-_WorldSpaceCameraPos;
    float2 gate=float2(dot(relative,relative),_OAAfterdark.w);
    float3 albedo=saturate(pigment);
    float3 result=0;
    [branch] if(gate.y>0)
    {
        // Exposure for the observer in the lower atmosphere. Preserve hue,
        // slope shading and a readable silhouette on moonless nights.
        float hemi=saturate(dot(normal,_OAField.xyz)*.5+.5);
        float key=saturate(dot(normal,_OAAfterdark.xyz))*_OAField.w;
        float3 ambient=float3(.036,.073,.15)*(.32+.68*hemi);
        float3 silver=key*float3(.118,.167,.265);
        float3 neutral=dot(albedo,float3(.2126,.7152,.0722));
        float3 material=lerp(albedo,neutral,.60);
        float3 duskAlbedo=.73*material+.27*sqrt(material);
        result=(ambient+silver)*duskAlbedo;
        float glint=pow(saturate(dot(normal,SafeNormalize(_OAAfterdark.xyz-SafeNormalize(relative)))),128);
        result+=water*float3(.35,.52,.79)*glint*_OAField.w;
        result*=gate.y*(1-smoothstep(144000000.,784000000.,gate.x));
    }

    [branch] if(_OABeamCount>0 && gate.x<4000000.)
    {
        float3 fill=0;
        [loop] for(int i=0;i<(int)_OABeamCount;i++)
        {
            float3 offset=relative-_OABeamStart[i].xyz;
            float d2=max(.003,dot(offset,offset));
            float f=d2*_OABeamStart[i].w;
            if(f>=1)continue;
            float3 dir=offset*rsqrt(d2);
            float cosine=dot(dir,_OABeamAxis[i].xyz);
            float cone=smoothstep(_OABeamAxis[i].w,_OABeamTint[i].w,cosine);
            float diffuse=.105+.895*saturate(-dot(normal,dir));
            float power=(1-f)*(1-f)/(1+f*10);
            float pool=cone*power*diffuse;
            float reflected=0;
            [branch] if(water>.04 && pool>.001)
            {
                float3 halfway=SafeNormalize(-dir-SafeNormalize(relative));
                reflected=water*pow(saturate(dot(halfway,normal)),64)*.39;
            }
            fill+=_OABeamTint[i].rgb*pool*(albedo+.16*sqrt(albedo)+water*float3(.024,.043,.058)+reflected);
        }
        result+=fill/(1+fill*.62);
    }
    // A soft contact footprint. No screen-space light halo over the hull.
    if(_OATouch.w>0)
    {
        float3 delta=relative-_OATouch.xyz;
        float side=max(0,dot(delta,delta)-pow(abs(dot(delta,_OAField.xyz)),2));
        result*=1-_OATouch.w*.82*exp2(-side*1.23);
    }
    return result;
}

float3 NearbyRadiance(float3 world,float3 normal,float3 pigment,float water)
{
    float3 result=float3(0,0,0);
    [branch] if(_OAAfterdark.w>0 || _OABeamCount>0)
        result=LitVicinity(world,normal,pigment,water);
    return result;
}

// Hardware lenses use a reserved material code. Only light the active lens
// matching this emitter. Nearby sides of the hull remain diffuse receivers.
float3 LensGlow(float3 relative)
{
    float3 lit=0;
    [loop] for(int i=0;i<(int)_OABeamCount;i++)
    {
        float3 delta=relative-_OABeamStart[i].xyz;
        lit+=_OABeamTint[i].rgb*(1-smoothstep(.011,.09,dot(delta,delta)));
    }
    return lit;
}
#endif

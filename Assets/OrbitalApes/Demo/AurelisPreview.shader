Shader "Orbital Apes/Aurelis Preview"
{
    Properties
    {
        _SunOS("To star",Vector)=(0,0,0,0)
        _Kind("Appearance",Float)=0
        _Tint("Tint",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StellarBRDF.hlsl"
            #include "Resources/Occultation.hlsl"
            #include "Resources/RingField.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _SunOS, _StarFlux, _EyeOS, _Finish;
                float _Kind;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 n : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };
            Varyings Vert(float3 position:POSITION, float3 normal:NORMAL, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(position);
                if (_Kind>9.5) o.pos=float4(position.xy,UNITY_RAW_FAR_CLIP_VALUE,1);
                o.n=normal;
                o.uv=uv;
                return o;
            }
            float hash(float3 a)
            {
                a=frac(a*.1031);
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float3 s)
            {
                float3 p=floor(s),f=frac(s);
                f=f*f*(3-2*f);
                float4 r=float4(hash(p),hash(p+float3(1,0,0)),hash(p+float3(0,1,0)),hash(p+float3(1,1,0)));
                p.z++;
                float4 q=float4(hash(p),hash(p+float3(1,0,0)),hash(p+float3(0,1,0)),hash(p+float3(1,1,0)));
                r=lerp(r,q,f.z);
                return lerp(lerp(r.x,r.y,f.x),lerp(r.z,r.w,f.x),f.y);
            }
            // A star is a compact 3D kernel intersected by the unit sphere.
            // Keep its support inside its cell. No screen-space seeds or UV seams.
            float3 field(float3 ray,float frequency,float density)
            {
                float3 p=ray*frequency;
                float3 cell=floor(p);
                float3 centre=.24+.52*float3(hash(cell),hash(cell+7),hash(cell+19));
                float3 d=frac(p)-centre;
                float energy=hash(cell+43);
                float luminosity=.022+.65*pow(energy,7);
                float3 tint=lerp(float3(.53,.73,1),float3(1,.79,.59),hash(cell+67));
                return tint*luminosity*step(hash(cell+103),density)*exp2(-dot(d,d)*126);
            }
            half4 Frag(Varyings i):SV_Target
            {
                if (_Kind>8.5)
                {
                    // Same signed GPU projection as the bodies, including URP target flips.
                    float2 xy=(2*i.uv-1)/float2(UNITY_MATRIX_P[0][0],UNITY_MATRIX_P[1][1]);
                    float3 dir=normalize(mul((float3x3)UNITY_MATRIX_I_V,float3(xy,-1)));
                    float mist=.54*noise(dir*5)+.28*noise(dir*15)+.18*noise(dir*36);
                    float h=dir.y-dir.x*.32+mist*.22;
                    float band=exp2(-h*h*39)*mist*mist;
                    float3 space=float3(.001,.002,.005)+band*float3(.016,.022,.042);
                    float3 fine=field(dir,128,.34+band);
                    float3 bright=field(dir.zxy,72,.19+.55*band);
                    return half4(space+fine*.74+bright,1);
                }
                if (_Kind>7.5) return _Tint;
                float3 n=normalize(i.n);
                float3 v=normalize(TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(n))));
                float limb=1-saturate(dot(v,n));

                float a=noise(n*5);
                float b=noise(n*18+2*a);
                float f=_Finish.z<.5 ? b : noise(n*75+3*b);
                float3 albedo=_Tint.rgb;
                float rough=_Finish.x;
                if (_Kind<.5)
                {
                    rough=clamp(rough+.24*(b-.5),.44,1);
                    float3 rock=lerp(albedo*.38,albedo*1.35,smoothstep(.15,.83,a*.42+b*.4+f*.18));
                    float basin=noise(n*11+2);
                    albedo=rock*(.65+.35*smoothstep(.15,.24,basin)+.25*exp(-abs(basin-.25)*43));
                }
                else if (_Kind<1.5)
                {
                    float lat=n.y+.045*(a-.5)+.013*(b-.5);
                    float bands=noise(float3(lat*_Finish.y,3,7))+.16*sin(117*lat+f);
                    if (_Finish.z>.5)
                    {
                        float eddy=noise(n*float3(14,79,14)+2*b+lat*3);
                        float shear=noise(n*float3(38,255,38)+eddy*3+f);
                        bands+=.33*(eddy-.5)+.22*(shear-.25);
                        albedo*=lerp(float3(1,.74,.57),float3(1,1.08,1.14),eddy);
                    }
                    albedo=lerp(albedo*.29,lerp(albedo,1,.48),saturate(bands));
                    float2 vortex=(n.xy-float2(-.34,-.24))*float2(4,11);
                    if (n.z<0) albedo=lerp(albedo,albedo*float3(1.16,.5,.32),1-smoothstep(.65,1.1,length(vortex)+b*.3));
                }
                else
                {
                    albedo*=.61+.28*a+.16*b+.19*sin(17*n.y+f+4*b);
                    rough=clamp(rough+.24*(b-.5),.21,.85);
                }
                float3 N=n;
                if (_Kind<.5 && _Finish.z>.5)
                {
                    float3 perturb=float3(f-.5,b-.5,a-.5)*_Finish.w;
                    N=normalize(n+perturb-n*dot(n,perturb));
                }
                if (_Kind> .5 && _Kind<1.5)
                    albedo*=1-.32*limb;
                return half4(StellarBRDF(albedo,N,v,_SunOS.xyz,n,_StarFlux.rgb,_SunOS.w,
                    rough,_Kind<.5?.036:.021,stellarWindow(n)*ringTransmission(n,_SunOS.xyz,_SunOS.w)),1);
            }
            ENDHLSL
        }
    }
}

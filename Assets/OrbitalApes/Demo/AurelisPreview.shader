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
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _SunOS;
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
            float stars(float2 uv, float k)
            {
                float2 cell=floor(uv/k);
                float s=hash(float3(cell,2));
                float2 d=frac(uv/k)-.2-.6*float2(hash(float3(cell,1)),hash(float3(cell,3)));
                return step(.78,s)*exp(-dot(d,d)*k*k/(.2+s*s))*pow(s,8);
            }
            half4 Frag(Varyings i):SV_Target
            {
                if (_Kind>8.5)
                {
                    float2 xy=i.pos.xy/_ScreenParams.y;
                    float dust=noise(float3(xy*4,5))*.6+noise(float3(xy*10,3))*.4;
                    float band=exp(-pow(abs(xy.y-xy.x*.38-.03+dust*.2)*4,2));
                    float3 sky=float3(.002,.004,.011)+band*dust*dust*float3(.018,.034,.064);
                    if (_Kind>9.5)
                    {
                        float3 dir=normalize(mul((float3x3)UNITY_MATRIX_I_V,
                            float3((2*i.uv-1)/float2(UNITY_MATRIX_P[0][0],abs(UNITY_MATRIX_P[1][1])),-1)));
                        float mist=.55*noise(dir*5)+.28*noise(dir*15)+.17*noise(dir*36);
                        float cloud=exp(-pow(abs(dir.y-dir.x*.32+mist*.22)*5,2));
                        float3 space=float3(.0015,.0029,.0065)+cloud*mist*mist*float3(.025,.037,.062);
                        // Cells on the sphere, independent of observer translation.
                        float3 cell=dir*181;
                        float3 seed=floor(cell);
                        float3 starSite=.18+.64*float3(hash(seed),hash(seed+2),hash(seed+5));
                        float3 v=frac(cell)-starSite;
                        float light=pow(hash(seed+13),12)*exp(-dot(v,v)*51);
                        return half4(space+light*float3(.62,.74,.96),1);
                    }
                    return half4(sky+float3(.59,.78,1)*(.24*stars(i.pos.xy,14)+.73*stars(i.pos.xy,33)),1);
                }
                if (_Kind>7.5) return _Tint;
                float3 n=normalize(i.n);
                float3 v=normalize(TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(n))));
                float limb=1-saturate(dot(v,n));
                float key=saturate(dot(n,_SunOS.xyz));
                float a=noise(n*5);
                float b=noise(n*18+2*a);
                float f=noise(n*75+3*b);
                float3 albedo=_Tint.rgb;
                if (_Kind<.5)
                {
                    float3 rock=lerp(albedo*.38,albedo*1.35,smoothstep(.15,.83,a*.42+b*.4+f*.18));
                    float basin=noise(n*11+2);
                    albedo=rock*(.65+.35*smoothstep(.15,.24,basin)+.25*exp(-abs(basin-.25)*43));
                }
                else if (_Kind<1.5)
                {
                    float lat=n.y+.045*(a-.5)+.013*(b-.5);
                    float bands=noise(float3(lat*33,3,7))+.22*sin(117*lat+f);
                    albedo=lerp(albedo*.29,lerp(albedo,1,.48),saturate(bands));
                    float2 vortex=(n.xy-float2(-.34,-.24))*float2(4,11);
                    if (n.z<0) albedo=lerp(albedo,albedo*float3(1.16,.5,.32),1-smoothstep(.65,1.1,length(vortex)+b*.3));
                }
                else if (_Kind<2.5)
                    albedo*=.74+.28*a+.14*b+.14*sin(n.y*24+a*2);
                else
                    return half4(_Tint.rgb*(.55+.65*saturate(.54+.17*a+.23*f-.7*limb)),1);
                if (_SunOS.w<.5) return half4(albedo*(.38+.78*(1-limb)),1);
                return half4(albedo*(.002+1.35*key),1);
            }
            ENDHLSL
        }
    }
}

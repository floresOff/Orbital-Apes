Shader "Orbital Apes/Crew • suit"
{
    Properties
    {
        [MainTexture] _Weave("Flight suit", 2D) = "white" {}
        _Enamel("Hardware", Float) = 0
        _Apron("EVA deck", Float) = 0
        _Cabin("Cabin lights", Float) = 0
        _SunRay("Aurelis",Vector) = (-.6,.6,.5,1)
        _Mood("Lids, eyes, smile, strain",Vector) = (0,0,0,0)
        _Gaze("Focus",Vector) = (0,0,0,0)
        _GripTravel("Control spring",Float) = 0
        _Fur("Coat multiplier",Vector) = (1,1,1,0)
        _Iris("Iris and skin",Vector) = (.29,.089,.023,0)
        _Strap("Harness",Vector) = (0,0,0,0)
        _PilotUp("Suit vertical and helmet light",Vector) = (0,1,0,0)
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../LandingLight.hlsl"
            TEXTURE2D(_Weave); SAMPLER(sampler_Weave);
            CBUFFER_START(UnityPerMaterial)
            float4 _Mood, _SunRay, _Gaze;
            float4 _Fur, _Iris, _Strap;
            float _GripTravel;
            float4 _PilotUp;
            float _Enamel, _Cabin, _Apron;
            CBUFFER_END
            struct Vary
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 rest : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 toEye : TEXCOORD3;
                float4 coat : COLOR;
            };
            Vary Vert(float4 pos:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,
                float2 plane:TEXCOORD1,float2 depth:TEXCOORD2,float4 paint:COLOR)
            {
                Vary o;
                float3 anchor=TransformObjectToWorld(pos.xyz);
                if(_Cabin>.5 && _Enamel>.5 && abs(paint.a-.50196)<.004)anchor.y-=_GripTravel;
                o.vertex=TransformWorldToHClip(anchor);
                o.normal=TransformObjectToWorldNormal(n);
                o.toEye=GetCameraPositionWS()-anchor;
                o.uv=uv;
                o.rest=float3(plane.x-.5,plane.y,depth.x-.5);
                o.coat=float4(SRGBToLinear(paint.rgb),paint.a);
                return o;
            }
            float maskDisc(float d,float r,float aa) { return 1-smoothstep(r-aa,r+aa,d); }
            // The supplied eye and mouth are painted on the same curved mesh.
            // Articulate them in the bind pose so the face follows every bone.
            float3 expression(float3 col,float3 p,float aa)
            {
                float2 q=float2(abs(p.x)-.048,p.y-.806);
                float eye=length(q*float2(1.02,1));
                float area=maskDisc(eye,.035,aa+.002)*(1-smoothstep(.145,.159,-p.z));
                float open=saturate(1-_Mood.x-.48*_Mood.w+.08*_Mood.y);
                float3 lid=float3(.39,.17,.073)*(1-.18*saturate(eye/.034));
                float slit=abs(q.y-.005+.004*saturate(abs(q.x)/.033));
                float width=.032*open;
                float3 white=float3(.87,.86,.82)*(.60+.4*saturate(1-eye/.035));
                float2 irisAt=float2(sign(p.x)*q.x+.003*sign(p.x),q.y)-_Gaze.xy*.010;
                float iris=length(irisAt);
                float radius=.0215+.002*_Mood.z-.003*_Mood.y;
                float3 colour=lerp(_Iris.rgb,float3(.042,.015,.006),smoothstep(-.02,.006,irisAt.y));
                colour=lerp(float3(.007,.005,.009),colour,maskDisc(iris,radius-.003,aa));
                colour=lerp(colour,float3(.006,.006,.013),maskDisc(iris,radius*.61,aa));
                float sparkle=maskDisc(length(irisAt-float2(.006,.008)),.0045,aa);
                sparkle+=.38*maskDisc(length(irisAt+float2(.004,.006)),.0023,aa);
                colour+=sparkle;
                white=lerp(white,colour,maskDisc(iris,radius,aa));
                float3 tint=lerp(lid,white,maskDisc(slit,width,aa)*saturate(open*6));
                float edge=maskDisc(abs(slit-width),.0015,aa);
                tint=lerp(tint,float3(.068,.021,.009),edge);
                col=lerp(col,tint,area);
                // Open the mouth along the original smile. Fade out at the
                // cheeks and at the back face of the muzzle.
                float x=p.x/.068;
                float aperture=.014*_Mood.z+.025*_Mood.y;
                float z=p.y-.716-.012*x*x+.30*aperture;
                float dist=length(float2(x*(1+.76*_Mood.y),z/max(.001,aperture)));
                float mouth=maskDisc(dist,1,aa/max(.003,aperture))*saturate(aperture*230)*smoothstep(.142,.179,-p.z);
                float3 inner=lerp(float3(.038,.006,.006),float3(.54,.075,.061),smoothstep(.28,.62,-z/max(.001,aperture)));
                inner=lerp(inner,float3(.94,.84,.71),smoothstep(.49,.69,z/max(.001,aperture))*_Mood.z);
                return lerp(col,inner,mouth);
            }
            half4 Frag(Vary i):SV_Target
            {
                float3 n=SafeNormalize(i.normal);
                float3 v=SafeNormalize(i.toEye);
                if(dot(n,v)<0)n=-n;
                float3 colour=lerp(SAMPLE_TEXTURE2D(_Weave,sampler_Weave,i.uv).rgb,i.coat.rgb,_Enamel);
                float aa=clamp(.65*length(fwidth(i.rest.xy)),.00045,.005);
                if(_Enamel<.5 && _Fur.w>0)
                {
                    if(i.rest.y>.635)
                    {
                        // The face and dense fur share the supplied unwrap.
                        // Preserve the artist's highlights, mouth and ear tips.
                        float fur=(1-smoothstep(.12,.32,colour.r))*smoothstep(.007,.044,colour.r);
                        float3 warm=lerp(float3(1,.84,.77),float3(1.02,1.13,1.19),.5*(_Iris.w-1));
                        colour*=lerp(warm,_Fur.rgb,fur);
                    }
                    else
                    {
                        float strap=smoothstep(.052,.15,colour.b-colour.r);
                        colour=lerp(colour,_Strap.rgb*(colour.b*2.15),strap);
                    }
                }
                if(_Enamel<.5 && i.rest.z<-.084 && i.rest.y>.66 && abs(i.rest.x)<.115)
                    colour=expression(colour,i.rest,aa);
                float3 l=SafeNormalize(_SunRay.xyz);
                float diffuse=saturate((.09+dot(n,l))*.92);
                float rim=pow(1-saturate(dot(v,n)),3);
                float3 sky=lerp(float3(.067,.093,.149),float3(.24,.316,.46),.5+.5*dot(n,_PilotUp.xyz));
                sky+=_PilotUp.w*float3(.164,.176,.175);
                float right=saturate(dot(n,float3(.84,.15,.46)));
                float3 light=sky*lerp(.30+.60*_SunRay.w,1.04,_Cabin);
                light+=float3(1.12,.956,.82)*diffuse*_SunRay.w;
                light+=float3(.14,.37,.61)*right*_Cabin;
                float3 lit=colour*light;
                lit+=float3(.42,.73,1)*rim*(.1+.2*_Cabin);
                float shine=pow(saturate(dot(n,SafeNormalize(l+v))),lerp(45,28,_Enamel));
                lit+=shine*lerp(.039,.24,_Enamel)*_SunRay.w;
                if(_Enamel>.5 && abs(i.coat.a-.941176)<.004)lit=colour*1.52;
                [branch] if(_Apron>.5)
                {
                    float3 world=_WorldSpaceCameraPos-i.toEye;
                    lit+=NearbyRadiance(world,n,colour,0);
                    // Project the suit's centreline on the deck along the actual sun ray.
                    // BootContact also works with the sun down or when the pilot jumps.
                    if(_OABoots.w>.5)
                    {
                        float3 up=_PilotUp.xyz;
                        float3 from=-i.toEye-_OABoots.xyz-up*.13;
                        float3 across=up-l*dot(up,l);
                        float h=clamp(dot(from,across)/max(.001,dot(across,across)),0,.72);
                        float3 d=from-up*h;
                        float3 r=d-l*dot(d,l);
                        float shade=(1-smoothstep(.14,.37,length(r)))*step(dot(d,l),0);
                        lit*=BootContact(world)*(1-.66*shade*_SunRay.w);
                    }
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
    }
}

Shader "Orbital Apes/Venets Air"
{
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D_X_FLOAT(_VenetsDepth);
            #include "../VenetsShadow.hlsl"
            float4 Vert(uint id:SV_VertexID):SV_POSITION{return GetFullScreenTriangleVertexPosition(id);}
            float3 Position(float2 uv)
            {
                return ComputeWorldSpacePosition(uv,SAMPLE_TEXTURE2D_X_LOD(_VenetsDepth,sampler_PointClamp,uv,0).r,UNITY_MATRIX_I_VP);
            }
            half4 Frag(float4 coord:SV_POSITION):SV_Target
            {
                float2 uv=coord.xy/_ScaledScreenParams.xy;
                float3 world=Position(uv);
                float3 delta=world-_WorldSpaceCameraPos;
                float distanceM=length(delta);
                float3 eye=mul(_PortLocal,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 ray=mul((float3x3)_PortLocal,delta/max(distanceM,.0001));
                float3 normal=SafeNormalize(cross(ddy(world),ddx(world)));
                if(dot(normal,delta)>0)normal=-normal;
                if(distanceM<.05 || distanceM>5800)return 0;
                bool ultra=_PortOptions.x>1.5;
                float radius=clamp(.65+distanceM*.008,.65,3.8);
                float pixels=clamp(radius*_ScaledScreenParams.y*abs(UNITY_MATRIX_P[1][1])*.5/distanceM,2,47);
                float loss=0;
                int taps=ultra?14:7;
                float2 direction=float2(.8,.6);
                [loop] for(int j=0;j<taps;j++){
                    float2 at=uv+direction*(pixels*(j+.8)/taps)/_ScaledScreenParams.xy;
                    float3 offset=Position(saturate(at))-world;
                    float r2=dot(offset,offset);
                    float horizon=saturate(dot(normal,offset)*rsqrt(.0001+r2)-.14);
                    loss+=horizon*saturate(1-r2/(radius*radius));
                    direction=float2(-.73737*direction.x-.67549*direction.y,.67549*direction.x-.73737*direction.y);
                }
                float contact=min(.42,loss*lerp(1.81,1.35,step(0,_PortConditions.w))/taps)*(1-smoothstep(1600,3100,distanceM));
                if(_PortOptions.y<6 || _PortConditions.w>=0)return half4(0,0,0,contact);
                float facing=saturate(dot(ray,_PortSun));
                float segment=min(distanceM,eye.y<60?136:630);
                float scatter=0;
                int steps=ultra?19:9;
                if(_PortActive>1.5){
                    [loop] for(int s=0;s<steps;s++){
                        float3 p=eye+ray*((s+.5)*segment/steps);
                        float density=exp(-max(0,p.y)*.028);
                        float2 at=PortUV(p,_PortOffset);
                        float open=any(abs(at-.5)>.49)?1:PortVisibility(p);
                        scatter+=density*open;
                    }
                }
                // The planet atmosphere already owns the distant horizon.
                float localAir=1-smoothstep(2300,5700,distanceM);
                float haze=(1-exp(-distanceM*.000029))*localAir;
                float low=1-smoothstep(14,79,eye.y);
                float3 shafts=PortDay()*(scatter*segment/steps)*(lerp(.000045,.00034,low)+
                    lerp(.00071,.0048,low)*pow(facing,10))*float3(1,.903,.71)*localAir;
                float3 fog=PortDay()*haze*float3(.26,.425,.68);
                return half4(fog+shafts,1-(1-contact)*(1-haze));
            }
            ENDHLSL
        }
    }
}

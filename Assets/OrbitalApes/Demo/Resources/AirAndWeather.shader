Shader "Orbital Apes/Air and weather"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off
        HLSLINCLUDE
        #include "Air.hlsl"
        #include "Volume.hlsl"
        float4 _FootLight;
        float4 composite(Varyings i):SV_Target
        {
            float2 uv=i.texcoord;
            float3 scene=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
            float3 ray=sight(uv);
            float opaque=opaqueKm(uv,ray);
            float z=log2(min(opaque,1e6)+1);
            // Joint bilateral reconstruction using the actual opaque depth.
            float2 cell=uv*_Grid.xy-.5;
            float2 t=frac(cell);
            float3 color=0;
            float total=0;
            [unroll] for(int j=0;j<4;j++)
            {
                float2 offset=float2(j&1,j>>1);
                float2 a=(floor(cell)+.5+offset)*_Grid.zw;
                float2 f=lerp(1-t,t,offset);
                float4 sky=SAMPLE_TEXTURE2D_LOD(_Sky,sampler_LinearClamp,a,0);
                float4 through=SAMPLE_TEXTURE2D_LOD(_Through,sampler_LinearClamp,a,0);
                float w=f.x*f.y*max(1e-5,exp2(-10*abs(z-sky.a)));
                float4 clouds=0;
                float shade=1;
                if(_Settings.z>0)
                {
                    clouds=SAMPLE_TEXTURE2D_LOD(_Cloud,sampler_LinearClamp,a,0);
                    if(_Settings.w>0 && through.a>0)
                        shade=SAMPLE_TEXTURE2D_LOD(_WeatherShadow,sampler_LinearClamp,a,0).r;
                }
                float3 base=scene*through.rgb*shade+sky.rgb;
                color+=(base*(1-clouds.a)+clouds.rgb)*w;
                total+=w;
            }
            float3 resolved=color/max(1e-7,total);
            // Ray distance and lamp offset use the same camera-relative
            // metres. Restrict reflected light to the flood under C1.
            [branch] if(_FootLight.w>0 && opaque<.51)
            {
                float3 rel=ray*(opaque*1000)-_FootLight.xyz;
                float down=-dot(rel,normalize(_EyeKm.xyz));
                float r2=max(0,dot(rel,rel)-down*down);
                float height=max(.3,down+.75);
                float ring=smoothstep(.35,2.1,r2)*smoothstep(-.4,.9,down);
                float pool=ring*(1-smoothstep(3,8,r2/(height*height)));
                float power=pool*_FootLight.w*(1-smoothstep(12,24,down));
                float3 albedo=saturate(scene*float3(2.4,6,9));
                resolved+=float3(.26,.41,.61)*(.23+.77*albedo)*power/(1+.24*r2+.12*height*height);
            }
            return float4(resolved,1);
        }
        ENDHLSL
        Pass
        {
            Name "skyView"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment skyView
            ENDHLSL
        }
        Pass
        {
            Name "shadowMap"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment shadowMap
            ENDHLSL
        }
        Pass
        {
            Name "volume"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment volume
            ENDHLSL
        }
        Pass
        {
            Name "history"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment history
            ENDHLSL
        }
        Pass
        {
            Name "composite"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment composite
            ENDHLSL
        }
    }
}

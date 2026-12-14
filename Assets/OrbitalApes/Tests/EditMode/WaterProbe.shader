Shader "Hidden/Orbital Apes/Tests/Water probe"
{
    SubShader
    {
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Test
            #include "../../Demo/PlanetVertex.hlsl"
            #include "../../Demo/StellarBRDF.hlsl"

            // Synthetic 400 m shelf next to a 4 km cliff. Changing the cliff
            // must not change underwater depth. No scene lighting required.
            float4 sampleAtlas(int2 p)
            {
                return p.x<0 ? float4(0,0,0,400) : float4(0,16,0,4000);
            }
            float metres(float4 data){return data.g==0?-data.a:data.a;}
            float stellarWindow(float3 n){return 1;}
            float localShadow(float3 p,float3 n,float3 plane){return 1;}
            #include "../../Demo/Ground.hlsl"

            float4 Vertex(float4 pos:POSITION):SV_POSITION
            {
                return TransformObjectToHClip(pos.xyz);
            }

            float4 Test(float4 pos:SV_POSITION):SV_Target
            {
                int i=int(pos.x);
                float t=(i+.5)/128;
                float3 n=float3(0,1,0);
                float3 v=normalize(float3(.8,.6,0));
                float3 l=reflect(-v,n);
                float4 bed=WaterColumn(float2(t-1,.43));
                float4 b=CubicWater(t);
                if(i<120) return float4(bed.x,bed.y,dot(b,1),min(min(b.x,b.y),min(b.z,b.w)));
                // Fresnel via the fraction missing from a white diffuse lobe.
                float3 eye=i==122?n:v;
                float3 star=i==122?n:i==121?v:i==124?-n:l;
                float rough=i==123?.5:.2;
                float gate=i==125?0:1;
                float size=i==126?.08:.005;
                float3 spec=StellarBRDF(0,n,eye,star,n,1,size,rough,.0204,gate);
                float3 total=StellarBRDF(1,n,eye,star,n,1,size,rough,.0204,gate);
                return float4(spec.r,(total.r-spec.r)/max(.001,star.y),0,1);
            }
            ENDHLSL
        }
    }
}

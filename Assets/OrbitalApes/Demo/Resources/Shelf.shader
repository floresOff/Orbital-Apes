Shader "Hidden/Orbital Apes/Filtered depths"
{
    Properties { _MainTex ("Elyria atlas", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Depths
            #include "UnityCG.cginc"
            Texture2D<float4> _MainTex;
            float2 Depths(v2f_img i):SV_Target
            {
                // Both inputs and render target use platform texel order.
                int2 cell=int2(i.pos.xy)*4;
                float2 sum=0;
                for(int y=0;y<4;y++)
                for(int x=0;x<4;x++)
                {
                    float4 raw=round(_MainTex.Load(int3(cell+int2(x,y),0))*255);
                    int id=(int)raw.g>>4;
                    if(id==0) sum+=float2(max(0,8192-dot(raw.ba,float2(.25,64))),1);
                }
                return sum/16;
            }
            ENDHLSL
        }
    }
}

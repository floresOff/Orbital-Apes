using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsLight
    {
        readonly RenderTexture depth;
        readonly CommandBuffer commands=new(){name="Venets · solar occlusion"};
        readonly MeshFilter[] casters;
        readonly Texture2D bed,leaves;
        public VenetsLight(Transform grounds)
        {
            casters=grounds.GetComponentsInChildren<MeshFilter>(true);
            depth=new RenderTexture(2048,2048,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear)
                {name="Venets solar depth",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            depth.Create();
            bed=new Texture2D(768,768,TextureFormat.RFloat,false,true){wrapMode=TextureWrapMode.Clamp};
            var shelf=new float[768*768];
            for(int i=0;i<shelf.Length;i++)
                shelf[i]=(float)VenetsRelief.Bed((i%768-383.5)*7.5,(i/768-383.5)*7.5);
            bed.SetPixelData(shelf,0);bed.Apply(false,true);
            leaves=Canopy();
        }
        // Overlapping leaflets carry a vertical light gradient. The depth pass uses the same silhouette.
        static Texture2D Canopy()
        {
            var t=new Texture2D(256,256,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[65536];
            var r=new System.Random(227);
            float F()=>(float)r.NextDouble();
            for(int cluster=0;cluster<90;cluster++){
                float angle=cluster*2.4f,rad=94*Mathf.Sqrt(1-cluster/90f);
                float x=128+Mathf.Cos(angle)*rad,y=128+Mathf.Sin(angle)*rad;
                float light=.18f+.36f*(1-rad/95)+.23f*y/256;
                for(int j=0;j<82;j++)
                {
                    float a=F()*6.28f,d=F()*30;
                    int u=(int)(x+d*Mathf.Cos(a)),v=(int)(y+d*Mathf.Sin(a));
                    float value=light+F()*.42f;
                    for(int i=-4;i<=4;i++) for(int k=-4;k<=4;k++)
                    {
                        if((uint)(u+i)>255 || (uint)(v+k)>255 || i*i+k*k+i*k>13) continue;
                        pixels[(v+k)*256+u+i]=new Color(value,value,value*.82f,1);
                    }
                }
            }
            t.SetPixels32(pixels);t.Apply(true,true);return t;
        }

        public void Render(Transform root,V sun,VenetsForest plants,Material mat,bool shadows)
        {
            Shader.SetGlobalMatrix("_PortLocal",root.worldToLocalMatrix);
            Shader.SetGlobalTexture("_PortBed",bed);
            Shader.SetGlobalTexture("_PortLeaves",leaves);
            Shader.SetGlobalFloat("_PortActive",shadows && sun.y>0?2:1);
            if(!shadows || sun.y<=0){plants?.Draw(root,mat,null);return;}
            var u=V.Cross(sun,V.forward).normalized;
            var v=V.Cross(sun,u);
            Shader.SetGlobalVector("_PortX",u/1080);
            Shader.SetGlobalVector("_PortY",v/1080);
            Shader.SetGlobalVector("_PortSun",sun);
            Shader.SetGlobalTexture("_PortDepth",depth);
            commands.Clear();
            commands.SetRenderTarget(depth);
            commands.ClearRenderTarget(false,true,new Color(-500,-500,-500,0));
            foreach(var filter in casters)
            {
                if(!filter || !filter.gameObject.activeInHierarchy || !filter.sharedMesh || filter.name=="Distant") continue;
                commands.DrawMesh(filter.sharedMesh,filter.transform.localToWorldMatrix,mat,0,1);
            }
            plants?.Draw(root,mat,commands);
            Graphics.ExecuteCommandBuffer(commands);
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_PortActive",0);
            commands.Dispose();depth.Release();Object.Destroy(depth);Object.Destroy(bed);Object.Destroy(leaves);
        }

        // Two linear array slices per material. RGB pigment + AO, tangent XY + roughness + metalness.
        public static Texture2DArray Surfaces()
        {
            const int n=256;
            var result=new Texture2DArray(n,n,16,TextureFormat.RGBA32,true,true)
                {name="Venets · marine finishes",filterMode=FilterMode.Trilinear,anisoLevel=4};
            var color=new Color32[n*n];
            var shape=new Color32[n*n];
            var random=new System.Random(771);
            var height=new float[n*n];
            for(int kind=0;kind<8;kind++)
            {
                bool stone=kind>=6;
                for(int i=0;i<height.Length;i++)
                {
                    float x=i%n,y=i/n;
                    float grit=(float)random.NextDouble()-.5f;
                    float stain=Mathf.PerlinNoise(x*.036f+kind,y*.036f);
                    float cut=stone && Mathf.Abs(y-86-44*Mathf.PerlinNoise(x*.05f,1)-.23f*x)<.64f?1:0;
                    float joint=kind==0 && (x<2 || y<2)?1:0;
                    float pit=stone?cut*.6f:joint*.22f;
                    float noise=(grit*.31f+.46f*(stain-.5f))*(stone?1:.27f);
                    height[i]=noise-pit;
                    float value=.87f+noise-pit*.65f;
                    color[i]=new Color(value,value*.99f,value-.045f*stain,1-pit*.7f);
                }
                for(int i=0;i<height.Length;i++)
                {
                    float dx=height[i]-height[i%256==255?i-255:i+1];
                    float dy=height[i]-height[(i+256)%height.Length];
                    float r=kind switch{1=>.12f,2=>.31f,6=>.88f,7=>.76f,_=>.54f};
                    shape[i]=new Color(.5f+dx*.44f,.5f+dy*.44f,r+height[i]*.32f,kind==2?.82f:.025f);
                }
                result.SetPixels32(color,2*kind);result.SetPixels32(shape,2*kind+1);
            }
            result.Apply(true,true);return result;
        }
    }
}

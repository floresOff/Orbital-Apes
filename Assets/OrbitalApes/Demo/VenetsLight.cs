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
            depth=new RenderTexture(3072,3072,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear)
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
            for(int cluster=0;cluster<40;cluster++)
            {
                float heading=cluster*2.4f,reach=98*Mathf.Sqrt(1-cluster/40f);
                float x=128+Mathf.Cos(heading)*reach,y=128+Mathf.Sin(heading)*reach;
                for(int j=0;j<20;j++)
                {
                    float angle=heading+(j%2==0?1:-1)*(.51f+F()*1.14f);
                    float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                    float length=6+F()*11,width=length*(.27f+.22f*F());
                    float value=.38f+.52f*F()+.14f*(1-reach/98);
                    float u=x+(j-10)*Mathf.Cos(heading)*2.1f+c*length;
                    float v=y+(j-10)*Mathf.Sin(heading)*2.1f+s*length;
                    for(int i=-17;i<=17;i++)for(int l=-17;l<=17;l++){
                        int px=(int)u+i,py=(int)v+l;
                        if((uint)px>254 || (uint)py>254)continue;
                        float along=(i*c+l*s)/length,w=(i*s-l*c)/width;
                        if(along*along+Mathf.Abs(w)>1) continue;
                        float shade=value*(.89f+.11f*w+(Mathf.Abs(w)<.112f?.34f:0));
                        pixels[py*256+px]=new Color(shade,shade,shade*.83f,1);
                    }
                }
            }
            t.SetPixels32(pixels);t.Apply(true,true);return t;
        }

        internal int Mode=3;
        V lastSun;
        int previousMode;
        bool aerialCache;
        V lastEye;
        public void Render(Transform root,V sun,VenetsForest plants,Material mat,Material grove,bool shadows)
        {
            shadows &= Mode!=0;
            Shader.SetGlobalFloat("_PortQuality",Mode);
            Shader.SetGlobalMatrix("_PortLocal",root.worldToLocalMatrix);
            Shader.SetGlobalTexture("_PortBed",bed);
            Shader.SetGlobalTexture("_PortLeaves",leaves);
            Shader.SetGlobalFloat("_PortActive",shadows && sun.y>0?2:1);
            if(!shadows || sun.y<=0){aerialCache=false;plants?.Draw(root,grove,null);return;}
            V eye=plants?.Eye(root)??V.up*300;
            bool aerial=plants!=null && eye.y>68;
            bool sameLod=eye.y>218 && lastEye.y>218 || (eye-lastEye).sqrMagnitude<.25f;
            if(aerial && sameLod && aerialCache && previousMode==Mode && (sun-lastSun).sqrMagnitude<.00000004f){
                plants.Draw(root,grove,null);
                return;
            }
            lastEye=eye;
            aerialCache=aerial;
            previousMode=Mode;
            lastSun=sun;
            var u=V.Cross(sun,V.forward).normalized;
            var v=V.Cross(sun,u);
            bool detail=Mode>=2 && eye.y<60 && eye.sqrMagnitude<520*520;
            float span=Mode==1?1080:detail?268:984;
            V focus=detail?eye+root.InverseTransformDirection(Camera.main?Camera.main.transform.forward:V.forward)*47:new V(0,0,62);
            float pixel=span/depth.width;
            Shader.SetGlobalVector("_PortOffset",new Vector4(Mathf.Round(V.Dot(focus,u)/pixel)/depth.width,
                Mathf.Round(V.Dot(focus,v)/pixel)/depth.width,pixel,1f/depth.width));
            Shader.SetGlobalVector("_PortX",u/span);
            Shader.SetGlobalVector("_PortY",v/span);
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
            plants?.Draw(root,grove,commands);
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
            var result=new Texture2DArray(n,n,24,TextureFormat.RGBA32,true,true)
                {name="Venets · marine finishes",filterMode=FilterMode.Trilinear,anisoLevel=4};
            var color=new Color32[n*n];
            var shape=new Color32[n*n];
            var random=new System.Random(771);
            var height=new float[n*n];
            for(int kind=0;kind<12;kind++)
            {
                bool stone=kind==6 || kind==7;
                for(int i=0;i<height.Length;i++)
                {
                    float x=i%n,y=i/n;
                    float grit=(float)random.NextDouble()-.5f;
                    float stain=Mathf.PerlinNoise(x*.036f+kind,y*.036f);
                    float cut=stone && Mathf.Abs(y-86-44*Mathf.PerlinNoise(x*.05f,1)-.23f*x)<.64f?1:0;
                    float joint=(kind==0 || kind==7) && (x<2 || y<2)?1:0;
                    float pit=stone?cut*.6f:joint*.22f;
                    float noise=(grit*.31f+.46f*(stain-.5f))*(stone?1:.27f);
                    if(kind==9 || kind==10){
                        float grooves=kind==9?Mathf.PerlinNoise(.2f*x+stain*2,y*.018f):
                            Mathf.Repeat((y+stain*6)/32,1);
                        pit=Mathf.Clamp01((.32f-grooves)*2);
                        noise=.29f*(grooves-.5f)+grit*.21f;
                    }
                    if(kind==6 || kind==7)
                        noise-=.14f*Mathf.Clamp01(1-Mathf.Abs(Mathf.Abs(x-128)-53+stain*10)/14);
                    if(kind==11 || kind==8)
                        noise+=.08f*Mathf.Sin(.56f*(y+Mathf.Abs(x-128)));
                    height[i]=noise-pit;
                    float value=.87f+noise-pit*.65f;
                    color[i]=new Color(value,value*.99f,value-.045f*stain,1-pit*.7f);
                }
                for(int i=0;i<height.Length;i++)
                {
                    float dx=height[i]-height[i%256==255?i-255:i+1];
                    float dy=height[i]-height[(i+256)%height.Length];
                    float r=kind switch{1=>.12f,2=>.31f,6=>.88f,7=>.76f,9=>.86f,10=>.69f,8 or 11=>.47f,_=>.54f};
                    shape[i]=new Color(.5f+dx*.44f,.5f+dy*.44f,r+height[i]*.32f,kind==2?.82f:.025f);
                }
                result.SetPixels32(color,2*kind);result.SetPixels32(shape,2*kind+1);
            }
            result.Apply(true,true);return result;
        }
    }
}

using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsLight
    {
        RenderTexture depth,detail,field;
        readonly CommandBuffer close=new(){name="Venets · contact cascade"};
        readonly CommandBuffer capture=new(){name="Venets · irradiance emitters"};
        readonly Texture2D lamps;
        readonly CommandBuffer commands=new(){name="Venets · solar occlusion"};
        readonly MeshFilter[] casters;
        readonly Texture2D bed,leaves;
        public VenetsLight(Transform grounds,VenetsRoads roads)
        {
            casters=grounds.GetComponentsInChildren<MeshFilter>(true);
            lamps=Lanterns(roads);
            bed=new Texture2D(768,768,TextureFormat.RFloat,false,true){wrapMode=TextureWrapMode.Clamp};
            var shelf=new float[768*768];
            System.Threading.Tasks.Parallel.For(0,768,
                new System.Threading.Tasks.ParallelOptions {MaxDegreeOfParallelism=2},y=>{
                    for(int x=0;x<768;x++)
                        shelf[y*768+x]=(float)VenetsRelief.Bed((x-383.5)*7.5,(y-383.5)*7.5);
                });
            bed.SetPixelData(shelf,0);bed.Apply(false,true);
            leaves=Canopy();
        }
        // Overlapping leaflets carry a vertical light gradient. The depth pass uses the same silhouette.
        internal static Texture2D Canopy()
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

        static Texture2D Lanterns(VenetsRoads roads)
        {
            const int size=1024;
            var t=new Texture2D(size,size,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            void Pool(V p,int range,Color hue){
                int cx=512+Mathf.RoundToInt(p.x),cy=512+Mathf.RoundToInt(p.z);
                for(int y=-range;y<=range;y++)for(int x=-range;x<=range;x++){
                    float a=Mathf.Clamp01(1-(x*x+y*y)/(float)(range*range));
                    int index=(cy+y)*size+cx+x;
                    pixels[index]=(Color)pixels[index]+hue*(a*a*.79f);
                }
            }
            foreach(var p in roads.Lamps)Pool(p,18,new Color(.89f,.63f,.36f));
            foreach(var edge in roads.Edges)
                Pool(edge.at,8,edge.threshold?new Color(.74f,.06f,.025f):new Color(.14f,.38f,.64f));
            var hangar=Venets.Sites[3];
            var front=Quaternion.Euler(0,Venets.Heading(3),0);
            foreach(float x in new[]{-13f,0f,13f})
                Pool(hangar.At+front*new V(x,0,-23),12,new Color(.28f,.51f,.82f));
            for(int j=0;j<Venets.Sites.Length;j++){
                var site=Venets.Sites[j];
                for(int i=0;i<10;i++){
                    float a=i*.6283185f;
                    var around=new V(site.Span.x*.51f*Mathf.Cos(a),0,site.Span.z*.51f*Mathf.Sin(a));
                    Pool(site.At+Quaternion.Euler(0,Venets.Heading(j),0)*around,22,new Color(.51f,.72f,1));
                }
                if(j>=5)Pool(site.At,46,new Color(1,.69f,.32f));
            }
            t.SetPixels32(pixels);t.Apply(true,true);return t;
        }

        static void Resize(ref RenderTexture target,int size,string label,bool color=false)
        {
            if(target && target.width==size && target.IsCreated())return;
            Release(target);
            target=new RenderTexture(size,size,color?24:0,color?RenderTextureFormat.ARGBHalf:RenderTextureFormat.RFloat,
                RenderTextureReadWrite.Linear){name=label,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            target.Create();
        }
        static void Release(RenderTexture t){if(t){t.Release();Object.Destroy(t);}}
        internal int Mode=3;
        V lastSun,lastEye;
        int previousMode=-1,lastTier=-1;
        bool aerialCache,lastActive;
        internal void InvalidateForest()=>aerialCache=false;
        float oldEmitter;
        public void Render(Transform root,V sun,VenetsForest plants,Material mat,Material grove,bool shadows,
            VenetsCinematic cinema,MeshFilter room,Material inside)
        {
            int tier=(int)cinema.Tier;
            int side=tier==2?4096:tier==1?3072:1536;
            int sampleSize=tier==2?1536:tier==1?1024:384;
            V eye=plants?.Eye(root)??V.up*300;
            bool fine=tier>0 && eye.y<86 && eye.sqrMagnitude<550*550 && sun.y>0 && shadows;
            bool aerial=plants!=null && eye.y>90;
            bool sameLod=eye.y>218 && lastEye.y>218 || (eye-lastEye).sqrMagnitude<.25f;
            bool active=shadows && Mode!=0 && sun.y>0 && cinema.Stage>=1;
            Shader.SetGlobalFloat("_PortQuality",Mode);
            Shader.SetGlobalMatrix("_PortLocal",root.worldToLocalMatrix);
            Shader.SetGlobalTexture("_PortBed",bed);
            Shader.SetGlobalTexture("_PortLeaves",leaves);
            Shader.SetGlobalVector("_PortCanopy",VenetsForest.CanopyLimits);
            Shader.SetGlobalTexture("_PortLamps",lamps);
            Shader.SetGlobalFloat("_PortActive",active?2:1);
            Shader.SetGlobalFloat("_PortFine",fine?Mathf.Clamp01((86-eye.y)/23):0);
            if(aerial && sameLod && aerialCache && lastActive==active && previousMode==Mode && lastTier==tier &&
                oldEmitter==cinema.EmitterScale && (sun-lastSun).sqrMagnitude<.00000004f &&
                depth && field && depth.IsCreated() && field.IsCreated())
            {
                plants.Draw(root,grove,null,quality:tier);
                return;
            }
            lastEye=eye;lastTier=tier;previousMode=Mode;lastSun=sun;
            oldEmitter=cinema.EmitterScale;aerialCache=aerial;lastActive=active;
            Resize(ref depth,side,"Venets solar depth");
            Resize(ref field,sampleSize,"Venets emitters",true);
            if(fine)Resize(ref detail,tier==2?3072:1536,"Venets contact depth");
            var u=V.Cross(sun,Mathf.Abs(sun.z)>.999f?V.right:V.forward).normalized;
            var v=V.Cross(sun,u);
            Shader.SetGlobalVector("_PortX",u);
            Shader.SetGlobalVector("_PortY",v);
            Shader.SetGlobalTexture("_PortDepth",depth);
            Shader.SetGlobalTexture("_PortClose",fine?detail:depth);
            Shader.SetGlobalTexture("_PortField",field);
            void Cascade(CommandBuffer cmd,RenderTexture target,float span,V focus,bool near)
            {
                float pixel=span/target.width;
                var offset=new Vector4(Mathf.Round(V.Dot(focus,u)/pixel)*pixel,
                    Mathf.Round(V.Dot(focus,v)/pixel)*pixel,1/span,1f/target.width);
                Shader.SetGlobalVector(near?"_PortContact":"_PortOffset",offset);
                cmd.Clear();
                cmd.SetGlobalFloat("_PortWritingFine",near?1:0);
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(false,true,new Color(-500,-500,-500,0));
            }
            Cascade(commands,depth,1000,new V(0,0,62),false);
            if(fine)Cascade(close,detail,154,eye,true);
            capture.Clear();
            capture.SetRenderTarget(field);
            capture.ClearRenderTarget(true,true,new Color(0,0,0,-500));
            V at=room?room.transform.localPosition:new V(0,0,52);
            Shader.SetGlobalVector("_PortExtent",new Vector4(at.x,at.y,at.z,room?72:970));
            if(room){
                capture.DrawMesh(room.sharedMesh,room.transform.localToWorldMatrix,inside,0,2);
            }else foreach(var filter in casters)
            {
                if(!filter || !filter.gameObject.activeInHierarchy || !filter.sharedMesh || filter.name=="Distant") continue;
                if(active)commands.DrawMesh(filter.sharedMesh,filter.transform.localToWorldMatrix,mat,0,1);
                if(fine)close.DrawMesh(filter.sharedMesh,filter.transform.localToWorldMatrix,mat,0,1);
                capture.DrawMesh(filter.sharedMesh,filter.transform.localToWorldMatrix,mat,0,2);
            }
            plants?.Draw(root,grove,commands,fine?close:null,capture,tier);
            if(active)Graphics.ExecuteCommandBuffer(commands);
            if(fine)Graphics.ExecuteCommandBuffer(close);
            Graphics.ExecuteCommandBuffer(capture);
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_PortActive",0);
            commands.Dispose();close.Dispose();capture.Dispose();
            Release(depth);Release(detail);Release(field);
            Object.Destroy(bed);Object.Destroy(leaves);Object.Destroy(lamps);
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
            // Reuse the same crack path across rows and the same leaf vein
            // profile along each diagonal. Keep the 771 random stream unchanged.
            var cliff=new float[n];
            var vein=new float[n+n/2];
            for(int i=0;i<cliff.Length;i++)cliff[i]=44*Mathf.PerlinNoise(i*.05f,1);
            for(int i=0;i<vein.Length;i++)vein[i]=.08f*Mathf.Sin(.56f*i);
            for(int kind=0;kind<12;kind++)
            {
                bool stone=kind==6 || kind==7;
                for(int i=0;i<height.Length;i++)
                {
                    float x=i%n,y=i/n;
                    float grit=(float)random.NextDouble()-.5f;
                    float stain=Mathf.PerlinNoise(x*.036f+kind,y*.036f);
                    float cut=stone && Mathf.Abs(y-86-cliff[i%n]-.23f*x)<.64f?1:0;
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
                        noise+=vein[i/n+Mathf.Abs(i%n-128)];
                    height[i]=noise-pit;
                    float value=.87f+noise-pit*.65f;
                    color[i]=new Color(value,value*.99f,value-.045f*stain,1-pit*.7f);
                }
                float r=kind switch{1=>.12f,2=>.31f,6=>.88f,7=>.76f,9=>.86f,10=>.69f,8 or 11=>.47f,_=>.54f};
                float metal=kind==2?.82f:.025f;
                for(int i=0;i<height.Length;i++)
                {
                    float dx=height[i]-height[i%n==n-1?i-n+1:i+1];
                    float dy=height[i]-height[(i+n)%height.Length];
                    shape[i]=new Color(.5f+dx*.44f,.5f+dy*.44f,r+height[i]*.32f,metal);
                }
                result.SetPixelData(color,0,2*kind);
                result.SetPixelData(shape,0,2*kind+1);
            }
            result.Apply(true,true);return result;
        }
    }
}

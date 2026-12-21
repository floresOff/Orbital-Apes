using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal PlanetaryVegetationSystem living;
        internal bool OriginalTerrain;
        void LivingTick()
        {
            Shader.SetGlobalFloat("_WildActive",0);
            living?.Sleep();
            Shader.SetGlobalFloat("_OriginalTerrain",OriginalTerrain?1:0);
            elyria.TerrainReach=OriginalTerrain || IsMap?0:1+(int)GroundQuality;
            if(OriginalTerrain || !Near || IsMap || InRoom || !SystemInfo.supportsComputeShaders ||
                !SystemInfo.supportsInstancing || !SystemInfo.supportsIndirectArgumentsBuffer) return;
            var w=Snapshot[earth];
            double3 eye=math.mul(math.transpose(w.Rotation.Axes),Eye.Global-w.Position);
            double radius=math.length(eye);
            if(radius>1206500 || radius<1199000)return;
            var n=eye/radius;
            double ground=elyria.Atlas.Sample(n,1200000,out _);
            float altitude=(float)(radius-1200000-ground);
            if(altitude>PlanetaryVegetationSystem.WoodlandReach((int)GroundQuality)+25)return;
            living??=new PlanetaryVegetationSystem();
            var light=new StellarLight(Snapshot,Eye.Global);
            living.Update(lens,n,w.Rotation.Axes,altitude,(float)ground,Snapshot.Instant,
                Float(light.Direction),Star.Irradiance(light),(int)GroundQuality,elyria.Atlas.HasVenets,
                Center!=null && Center.Root.gameObject.activeSelf);
        }
    }

    internal sealed class PlanetaryVegetationSystem
    {
        const double R=1200000;
        static readonly float[] Pitch={.32f,1,3.8f,8};
        // Two adjacent RGBA32F texels per instance. DX12 can bind this UAV as
        // a vertex texture in both URP and CommandBuffer indirect passes.
        const int LayerCount=11;
        // First three layers store 65536 entries each, woody and mineral
        // layers 32768 each. One 1024-texel row holds 512 entries.
        const int AtlasRows=3*128+(LayerCount-3)*64;
        readonly RenderTexture instances=new(1024,AtlasRows,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
            {name="Elyria vegetation",enableRandomWrite=true,filterMode=FilterMode.Point};
        // D3D11 exposes an indirect argument UAV as R32_UINT, without Raw.
        readonly bool typedArgs=SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11;
        readonly GraphicsBuffer[] args=new GraphicsBuffer[LayerCount];
        readonly GraphicsBuffer counts=new(GraphicsBuffer.Target.Structured,LayerCount,4);
        readonly uint[] empty=new uint[LayerCount];
        readonly Mesh[] meshes=new Mesh[LayerCount];
        readonly Material[] paint=new Material[LayerCount];
        readonly CommandBuffer cmd=new(){name="Elyria · plant roots and canopy"};
        readonly ComputeShader cs=Resources.Load<ComputeShader>("Living");
        readonly Texture2D leaf=VenetsLight.Canopy(),needles=VenetsMesh.Bough();
        Texture2D clear;
        RenderTexture near,wide,distant,shade;
        Matrix4x4 frame;
        double3 up,east,north;
        float altitude,height,clip,scale;
        int tier;
        V forward;
        bool active,district,port;
        int first,stop;
        internal double PrepareUs;
        internal int DebugOmit;
        // Same texture and receiver on ascent. Grow the light-space span
        // continuously instead of dropping the entire shadow pass at 150 m.
        internal static float ShadowSpan(int quality,float metres)
        {
            float approach=Mathf.InverseLerp(12,65,metres);
            float local=Mathf.Lerp(62,220,approach*approach*(3-2*approach));
            float aerial=local+Mathf.Max(0,metres-65)*3.9f;
            return Mathf.Min(2.1f*WoodlandReach(quality),aerial);
        }
        public static float Reach(int quality)=>quality==0?430:quality==1?630:840;
        internal static float WoodlandReach(int quality)=>quality==0?Reach(0):quality==1?1690:2130;
        public PlanetaryVegetationSystem()
        {
            instances.Create();
            var shader=Resources.Load<Shader>("Living");
            for(int i=0;i<LayerCount;i++)
            {
                var m=new VenetsMesh(i>3);
                if(i<3)m.Tuft(i);
                else if(i==3)m.WoodlandTree();
                else if(i==6)m.Fir();
                else if(i==10)m.FirStand();
                else if(i==8)m.Outcrop();
                else m.Plant(i switch{5=>Flora.Coconut,7=>Flora.Shrub,9=>Flora.Fern,_=>Flora.RainTree},i==5?1:2);
                meshes[i]=m.Finish("Wild "+i);
                var target=GraphicsBuffer.Target.IndirectArguments;
                if(!typedArgs)target|=GraphicsBuffer.Target.Raw;
                args[i]=new GraphicsBuffer(target,1,GraphicsBuffer.IndirectDrawIndexedArgs.size);
                args[i].SetData(new[]{new GraphicsBuffer.IndirectDrawIndexedArgs{indexCountPerInstance=meshes[i].GetIndexCount(0)}});
                paint[i]=new Material(shader){enableInstancing=true};
                paint[i].SetInt("_PlantLayer",i);
                paint[i].SetTexture("_LeafShape",i==6 || i==10?needles:leaf);
                paint[i].SetTexture("_PlantAtlas",instances);
            }
        }

        // Values are conservative signed-clearance classes, not an atlas edit.
        internal static byte[] Reserve()
        {
            var roads=new VenetsRoads();
            byte[] data=new byte[800*800];
            for(int i=0;i<data.Length;i++)
            {
                float margin=roads.Margin(i%800-400,i/800-400);
                data[i]=(byte)(margin<2?0:margin<14?1:2);
            }
            for(int i=0;i<Venets.Sites.Length;i++)
            {
                var site=Venets.Sites[i];
                var inv=Quaternion.Euler(0,-Venets.Heading(i),0);
                int r=Mathf.CeilToInt(site.Span.magnitude*.5f)+20;
                for(int z=(int)site.At.z-r;z<=site.At.z+r;z++)
                for(int x=(int)site.At.x-r;x<=site.At.x+r;x++)
                {
                    if((uint)(x+400)>=800 || (uint)(z+400)>=800)continue;
                    var q=inv*(new V(x,0,z)-site.At);
                    float gap=Mathf.Max(Mathf.Abs(q.x)-site.Span.x*.5f,Mathf.Abs(q.z)-site.Span.z*.5f);
                    int k=(z+400)*800+x+400;
                    if(gap<3)data[k]=0;
                    else if(gap<16 && data[k]>1)data[k]=1;
                }
            }
            return data;
        }

        static void Resize(ref RenderTexture t,int side)
        {
            if(t && t.width==side)return;
            Drop(t);
            t=new RenderTexture(side,side,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear)
                {name="Vegetation field",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            t.Create();
        }
        static void Drop(RenderTexture t){if(t){t.Release();Object.Destroy(t);}}
        static V Vec(double3 p)=>(float3)p;
        public void Sleep(){active=false;}
        public void Update(Camera lens,double3 n,double3x3 axes,float alt,float ground,SimulationInstant time,
            V sun,Vector4 flux,int quality,bool modified,bool center)
        {
            active=true;tier=quality;up=n;altitude=alt;height=ground;
            east=math.normalize(math.cross(n,math.abs(n.y)<.98?new double3(0,1,0):new double3(1,0,0)));
            north=math.cross(east,n);
            V y=Vec(math.mul(axes,n));
            var rotation=Quaternion.LookRotation(Vec(math.mul(axes,north)),y);
            frame=Matrix4x4.TRS(lens.transform.position-y*alt,rotation,V.one);
            forward=Quaternion.Inverse(rotation)*lens.transform.forward;
            float tangent=Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            clip=1/Mathf.Sqrt(1+tangent*tangent*(1+lens.aspect*lens.aspect));
            district=modified && math.distance(n,Venets.Up)<.0033;
            port=center;
            scale=quality==0?.7f:quality==1?1:1.18f;
            first=alt>345*scale?3:alt>135*scale?2:alt>47*scale?1:0;
            stop=DebugOmit==2?3:tier==0?LayerCount-1:LayerCount;
            if(DebugOmit==1)first=3;
            if(!clear && district){
                clear=new Texture2D(800,800,TextureFormat.R8,false,true);
                clear.LoadRawTextureData(Reserve());clear.Apply(false,true);
            }
            Resize(ref near,tier==0?384:640);
            Resize(ref wide,tier==0?768:tier==1?1024:1536);
            if(tier>0)Resize(ref distant,tier==1?768:1024);
            Resize(ref shade,512<<tier);
            var wind=PhysicalAir.Wind(n,ground,time);
            var l=Quaternion.Inverse(rotation)*sun;
            V a=V.Cross(l,Mathf.Abs(l.y)<.99f?V.up:V.forward).normalized;
            V b=V.Cross(a,l);
            double phase=math.dot(n*R,new double3(.67,.19,.38));
            Shader.SetGlobalFloat("_WildPhase",(float)(phase%(2*math.PI)));
            Shader.SetGlobalVector("_WildGradient",Project(new double3(.67,.19,.38)));
            Shader.SetGlobalMatrix("_WildFrame",frame);
            Shader.SetGlobalMatrix("_WildLocal",frame.inverse);
            Shader.SetGlobalVector("_WildX",a);Shader.SetGlobalVector("_WildY",b);
            Shader.SetGlobalVector("_WildLight",l);Shader.SetGlobalVector("_WildFlux",flux);
            float span=ShadowSpan(tier,alt);
            float offset=Mathf.Min(.27f*span,Mathf.Max(0,alt-20)*.87f);
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f*WoodlandReach(tier),WoodlandReach(tier),alt));
            Shader.SetGlobalVector("_WildWindow",new Vector4(forward.x*offset,0,forward.z*offset,weight));
            Shader.SetGlobalVector("_WildWind",new Vector4((float)math.dot(wind,east),(float)math.dot(wind,north),
                (float)time.PhaseSeconds(86400),span));
            Shader.SetGlobalTexture("_WildDepth",shade);
            Shader.SetGlobalFloat("_WildShadowSize",shade.width);
            Shader.SetGlobalFloat("_WildActive",l.y>.012f && weight>0 && DebugOmit!=3?1:0);
            for(int i=first;i<stop;i++)
            {
                var rp=new RenderParams(paint[i]){camera=lens,worldBounds=new Bounds(lens.transform.position,V.one*(2*WoodlandReach(tier)+180)),
                    shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
                Graphics.RenderMeshIndirect(rp,meshes[i],args[i]);
            }
        }
        void Clear(RenderTexture t)
        {
            cmd.SetRenderTarget(t);
            cmd.ClearRenderTarget(false,true,new Color(-10000,0,0,0));
        }
        void Bed(PlanetSurface surface,Material ground,RenderTexture target,float span)
        {
            Clear(target);
            int pass=ground.FindPass("PlantRoots");
            cmd.SetGlobalFloat("_RootSpan",span);
            V origin=frame.GetColumn(3);
            foreach(var c in surface.Chunks.Active)
                if(c.Renderer.bounds.SqrDistance(origin)<span*span)
                    cmd.DrawRenderer(c.Renderer,ground,0,pass);
        }
        void Set(string key,Vector4 value)=>cmd.SetComputeVectorParam(cs,key,value);
        public void Prepare(ScriptableRenderContext context,PlanetSurface surface,Material ground)
        {
            if(!active || surface.Chunks==null)return;
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            float span=2.15f*Reach(tier);
            cmd.Clear();
            cmd.SetGlobalMatrix("_RootFrame",frame.inverse);
            Bed(surface,ground,near,128);
            if(altitude<=Reach(tier))Bed(surface,ground,wide,span);
            bool groves=tier>0 && stop>3;
            float groveSpan=2.15f*WoodlandReach(tier);
            if(groves)Bed(surface,ground,distant,groveSpan);
            cmd.SetBufferData(counts,empty);

            Set("_PlantPhase",Vec(SurfaceLibrary.Phase(up*(R+height))));
            Set("_East",Vec(east));Set("_North",Vec(north));Set("_Look",forward);
            Set("_Limits",new Vector4(tier==0?.72f:1,scale,span,height));
            var local=district?VenetsRelief.Project(up):new double2(8000);
            Texture shore=port && district?Shader.GetGlobalTexture("_PortBed"):null;
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(ReviewUnmasked)shore=null;
#endif
            Set("_Site",new Vector4((float)local.x,(float)local.y,port?1:0,shore?1:0));
            Set("_SiteX",Project(Venets.Basis.c0));Set("_SiteY",Project(Venets.Basis.c2));
            // Small fragments reuse layer 8 and its original instance cap.
            int kernels=groves?6:stop>3 && altitude<126*scale?5:math.min(4,stop);
            for(int j=first;j<kernels;j++)
            {
                bool outer=j==5;
                if(j==4 && altitude>126*scale)continue;
                if(j==3 && altitude>Reach(tier))continue;
                if(outer)Set("_Limits",new Vector4(1,scale,groveSpan,height));
                int k=cs.FindKernel(j<3?"Grass":j==4?"Talus":"Woodland");
                cmd.SetComputeTextureParam(cs,k,"_Habitat",surface.Atlas.map);
                cmd.SetComputeTextureParam(cs,k,"_PortShore",shore?shore:Texture2D.whiteTexture);
                cmd.SetComputeTextureParam(cs,k,"_Reserve",clear?clear:Texture2D.whiteTexture);
                cmd.SetComputeTextureParam(cs,k,"_NearBed",near);
                cmd.SetComputeTextureParam(cs,k,"_WideBed",outer?distant:wide);
                cmd.SetComputeBufferParam(cs,k,"_Counts",counts);
                cmd.SetComputeTextureParam(cs,k,"_OutputPlants",instances);
                float range=outer?WoodlandReach(tier):j==4?126*scale:j==3?Reach(tier):scale*(j==0?38:j==1?110:280);
                Set("_Clip",new Vector4(range,altitude,clip,39));
                cmd.SetComputeIntParam(cs,"_Layer",outer?4:j==4?8:j);
                for(int axis=0;axis<3;axis++) Dispatch(k,axis,outer?22f:j==4?1.34f:Pitch[j],range);
            }
            int final=cs.FindKernel(typedArgs?"PublishTyped":"Publish");
            cmd.SetComputeBufferParam(cs,final,"_Counts",counts);
            for(int i=first;i<stop;i++)
            {
                cmd.SetComputeIntParam(cs,"_Layer",i);
                cmd.SetComputeBufferParam(cs,final,"_Args",args[i]);
                cmd.DispatchCompute(cs,final,1,1,1);
            }

            Clear(shade);
            if(Shader.GetGlobalFloat("_WildActive")>.5f)
                for(int i=first;i<stop;i++)
                    if(i==0 || i>=3)cmd.DrawMeshInstancedIndirect(meshes[i],0,paint[i],1,args[i]);
            context.ExecuteCommandBuffer(cmd);
            PrepareUs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e6/System.Diagnostics.Stopwatch.Frequency;
        }
        Vector4 Project(double3 axis)=>new((float)math.dot(axis,east),(float)math.dot(axis,north),0,0);
        void Dispatch(int kernel,int axis,float step,float range)
        {
            double a=math.abs(up[axis]);
            if(math.cmax(math.abs(up))-a>.003)return;
            double3 u=double3.zero,v=double3.zero;
            u[(axis+1)%3]=1;v[(axis+2)%3]=1;
            double x=math.dot(up,u)/a,z=math.dot(up,v)/a;
            double factor=math.sqrt(1+math.max(x*x,z*z))/a;
            int groups=(int)math.ceil((range+3)*factor/(4*step));
            double2 cell=new double2(x,z)*(R/step);
            double2 firstCell=math.floor(cell)-4*groups;
            double2 offset=cell-firstCell;
            cmd.SetComputeIntParam(cs,"_Face",2*axis+(up[axis]<0?1:0));
            Set("_Tile",new Vector4((float)firstCell.x,(float)firstCell.y,(float)offset.x,(float)offset.y));
            Set("_Radial",new Vector4((float)up.x,(float)up.y,(float)up.z,(float)(R/a)));
            Set("_GridU",new Vector4((float)u.x,(float)u.y,(float)u.z,step));Set("_GridV",Vec(v));
            cmd.DispatchCompute(cs,kernel,groups,groups,1);
        }
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        // Explicit review only. No readback in gameplay or in timed samples.
        internal bool ReviewUnmasked;
        internal void CheckShore(string key)
        {
            var n=ReadCounts();
            var read=AsyncGPUReadback.Request(instances,0);
            read.WaitForCompletion();
            if(read.hasError)throw new System.InvalidOperationException("Root readback");
            var roots=read.GetData<Vector4>();
            var toPort=Shader.GetGlobalMatrix("_PortLocal")*frame;
            var rows=new System.Text.StringBuilder();
            for(int layer=0;layer<n.Length;layer++){
                int start=layer<3?layer*65536:3*65536+(layer-3)*32768;
                if(n[layer]>(layer<3?65536:32768))throw new System.InvalidOperationException("Plant overflow");
                int samples=0,wet=0;
                double min=double.PositiveInfinity;
                for(int i=0;i<n[layer];i++){
                    var local=toPort.MultiplyPoint3x4(roots[2*(start+i)]);
                    if(local.x*local.x+local.z*local.z>2650*2650)continue;
                    double bed=VenetsRelief.Bed(local.x,local.z);
                    min=math.min(min,bed);
                    samples++;
                    if(bed<=0)wet++;
                }
                rows.AppendLine($"{key},{layer},{samples},{wet},{(samples>0?min:0):F4}");
            }
            System.IO.File.AppendAllText("shore.csv",rows.ToString());
        }
#endif
        internal uint[] ReadCounts(){var data=new uint[LayerCount];counts.GetData(data);return data;}
        public void Dispose()
        {
            Shader.SetGlobalFloat("_WildActive",0);
            Drop(near);Drop(wide);Drop(distant);Drop(shade);
            Object.Destroy(needles);Object.Destroy(leaf);Object.Destroy(clear);
            for(int i=0;i<LayerCount;i++){
                Object.Destroy(meshes[i]);Object.Destroy(paint[i]);args[i].Dispose();
            }
            Drop(instances);counts.Dispose();cmd.Release();
        }
    }

    internal sealed partial class VenetsMesh
    {
        internal void Tuft(int band)
        {
            int steps=band==0?4:band==1?2:1;
            int blades=band==0?16:band==1?10:6;
            for(int i=0;i<blades;i++){
                var d=Rad(i*2.39996f);
                V root=d*R(.012f,.136f);
                V edge=V.Cross(d,V.up)*(band==0?.013f:band==1?.028f:.052f);
                bool broad=i%5==1;
                // Two flower-capable culms in the close mesh. Their last
                // segment is tapered at both ends by the shader when ripe.
                bool culm=band==0 && (i==4 || i==10);
                if(broad)edge*=1.83f;
                float h=R(.54f,1.14f),bend=R(.12f,.64f);
                if(broad){h*=.69f;bend*=1.18f;}
                V At(float f)=>root+d*(bend*f*f)+V.up*(h*f-.19f*bend*f*f*f);
                float Radius(float t)=>broad && steps>1?.05f+.93f*Mathf.Sin(t*2.99f):1-.98f*t*t;
                // One left/right pair per ring, shared by adjacent quads.
                // The normal comes from the centreline tangent at that ring.
                for(int j=0;j<=steps;j++){
                    float t=(float)j/steps;
                    V mid=At(t),half=edge*Radius(t);
                    V normal=(d*(h-.57f*bend*t*t)-V.up*(2*bend*t)).normalized;
                    int k=points.Count;
                    for(int side=0;side<2;side++){
                        points.Add(side==0?mid-half:mid+half);
                        normals.Add(normal);
                        colour.Add(new Color32(113,150,64,11));
                        uv.Add(new Vector2(side,t+(culm?4:broad?2:0)));
                    }
                    if(j==0)continue;
                    tris.Add(k-2);tris.Add(k-1);tris.Add(k+1);
                    tris.Add(k-2);tris.Add(k+1);tris.Add(k);
                }
            }
        }
    }
}

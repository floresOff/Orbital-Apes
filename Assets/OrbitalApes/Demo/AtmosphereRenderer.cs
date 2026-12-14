using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    [Flags] public enum WeatherLayers { Air=1, Clouds=2, Shadows=4, History=8, All=15 }

    public sealed partial class AurelisView
    {
        public WeatherLayers Weather=WeatherLayers.All;
        public int WeatherSeed=14719;
        public AtmosphereRenderer Atmosphere { get; private set; }

        void QueueAtmosphere(Camera camera)
        {
            if(camera!=lens || !nearAtlas || Snapshot==null) return;
            if((Weather&WeatherLayers.Air)==0 || IsMap && !Chart.Shows(ChartLayers.Bodies))
            {
                Atmosphere?.Invalidate();
                return;
            }
            int target=earth;
            if(SelectedId=="vespera" || SelectedId=="rubis") target=Selected;
            var state=Snapshot[target];
            double d=math.distance(Eye.Global,state.Position);
            if((camera.cullingMask & (1<<models[target].gameObject.layer))==0 ||
                d>state.Body.Radius*180 || target!=earth && !models[target].gameObject.activeSelf)
            {
                Atmosphere?.Invalidate();
                return;
            }
            Atmosphere??=new AtmosphereRenderer();
            double scale=IsMap?RenderScale:ProjectDistance(d)/d;
            Atmosphere.Prepare(this,camera,target,scale,elyria.Atlas.map);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(Atmosphere);
        }
    }

    // One instance per Aurelis camera. All textures except reprojected clouds
    // are overwritten before reading, even after a camera cut.
    public sealed partial class AtmosphereRenderer : ScriptableRenderPass, IDisposable
    {
        readonly Material mat;
        readonly ProfilingSampler[] timers={new("OA Air"),new("OA Shade"),new("OA Clouds"),new("OA History"),new("OA Resolve")};
        public float Gpu(int index)=>timers[index].gpuElapsedTime;
        public void RecordTimings(bool enabled)
        {
            foreach(var timer in timers) timer.enableRecording=enabled;
        }
        Texture2D optical;
        string profileId;
        readonly RTHandle[] buffers=new RTHandle[6];
        int w,h,back;
        WeatherLayers layers;
        bool valid;
        public int Resets { get; private set; }
        public bool Accumulating { get; private set; }
        public long BufferBytes=>(long)w*h*(8*5+2);
        public const int LutWidth=256,LutHeight=96;
        public Texture Optical=>optical;
        public Texture CloudTexture=>buffers[4+back]?.rt;
        public Texture ShadowTexture=>buffers[2]?.rt;

        public AtmosphereRenderer()
        {
            mat=new Material(Resources.Load<Shader>("AirAndWeather"));
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture=true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        static Vector3 Vec(double3 p)=>(Vector3)(float3)p;
        static Vector4 V(Vector3 v,float w)=>new(v.x,v.y,v.z,w);
        void Lookup(AtmosphereProfile profile,double radius)
        {
            if(profileId==profile.Id) return;
            Invalidate();
            profileId=profile.Id;
            if(!optical) optical=new Texture2D(LutWidth,LutHeight,TextureFormat.RGBAHalf,false,true)
                {name="Atmospheric columns",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[LutWidth*LutHeight];
            for(int y=0;y<LutHeight;y++)
            {
                double k=(y+.5)/LutHeight;
                double altitude=k*k*profile.Top;
                double limit=-Math.Sqrt(altitude*(2*radius+altitude))/(radius+altitude);
                for(int x=0;x<LutWidth;x++)
                {
                    double u=2*(x+.5)/LutWidth-1;
                    double mu=math.max(limit,u*Math.Abs(u));
                    var t=profile.Transmission(profile.Column(radius,altitude,mu));
                    double albedo=.45*(1-t.y);
                    // Isotropic bounce series, bounded even for the dense profile.
                    pixels[x+y*LutWidth]=new Color((float)t.x,(float)t.y,(float)t.z,
                        (float)(.006+.026*albedo/(1-albedo)));
                }
            }
            optical.SetPixels(pixels);
            optical.Apply(false);
            mat.SetTexture("_Optical",optical);
            mat.SetVector("_Ray",V(Vec(profile.Rayleigh*1000),(float)(1000/profile.RayHeight)));
            mat.SetVector("_Haze",V(Vec(profile.Aerosol*1000),(float)(1000/profile.AerosolHeight)));
        }

        void Resize(Camera c,int quality)
        {
            int div=quality==2?3:quality==1?4:6;
            int width=math.max(1,c.pixelWidth*2/div),height=math.max(1,c.pixelHeight*2/div);
            if(w==width && h==height) return;
            Invalidate();
            w=width; h=height;
            for(int i=0;i<buffers.Length;i++)
            {
                buffers[i]?.Release();
                var format=i==2?UnityEngine.Experimental.Rendering.GraphicsFormat.R16_SFloat:
                    UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
                buffers[i]=RTHandles.Alloc(w,h,colorFormat:format,filterMode:FilterMode.Bilinear,
                    wrapMode:TextureWrapMode.Clamp,name:"Weather "+i);
            }
            mat.SetTexture("_Sky",buffers[0].rt);
            mat.SetTexture("_Through",buffers[1].rt);
            mat.SetTexture("_WeatherShadow",buffers[2].rt);
        }

        public void Prepare(AurelisView view,Camera camera,int target,double scale,Texture atlas)
        {
            var frame=view.Snapshot;
            var body=frame[target];
            var profile=AtmosphereProfile.For(body.Body.Id);
            var sun=new StellarLight(frame,body.Position,target);
            var inverse=math.transpose(body.Rotation.Axes);
            var star=Vec(math.mul(inverse,sun.Direction));
            var eye=Vec(math.mul(inverse,view.Eye.Global-body.Position)*.001);
            int quality=(int)view.Star.Quality;
            Lookup(profile,body.Body.Radius);
            Resize(camera,quality);
            float f=Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            Vector3 Axis(Vector3 v)=>Vec(math.mul(inverse,(double3)(float3)v));
            var right=Axis(camera.transform.right)*(camera.aspect*f);
            var up=Axis(camera.transform.up)*f;
            var forward=Axis(camera.transform.forward);
            mat.SetVector("_Right",right);
            mat.SetVector("_Up",up);
            mat.SetVector("_Forward",forward);
            mat.SetVector("_EyeKm",V(eye,(float)(body.Body.Radius*.001)));
            mat.SetVector("_World",new Vector4((float)profile.Top*.001f,(float)(.001/scale),
                (float)profile.Asymmetry,(float)profile.Coverage));
            mat.SetVector("_Sun",V(star,(float)Math.Sin(sun.AngularRadius)));
            mat.SetVector("_Light",view.Star.Irradiance(sun,true));
            view.BindShadow(mat,target,inverse,1+profile.Top/body.Body.Radius);
            mat.SetVector("_Grid",new Vector4(w,h,1f/w,1f/h));
            Climate((Texture2D)atlas);
            layers=view.Weather;
            mat.SetVector("_Settings",new Vector4(quality,quality==0?8:quality==1?14:22,
                (layers&WeatherLayers.Clouds)!=0?1:0,(layers&WeatherLayers.Shadows)!=0?1:0));
            PrepareWeather(view,eye,right,up,forward,star,quality);
        }

        public void Invalidate()
        {
            if(valid) Resets++;
            valid=Accumulating=false;
        }

        static readonly int DepthId=Shader.PropertyToID("_AirDepth");
        sealed class Data
        {
            public Material material;
            public TextureHandle src,depth;
            public int index;
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var data=frame.Get<UniversalResourceData>();
            var source=data.activeColorTexture;
            var depth=data.activeDepthTexture;
            if(data.isActiveTargetBackBuffer || !depth.IsValid()){Invalidate();return;}
            var desc=graph.GetTextureDesc(source);
            desc.name="Weather HDR";
            desc.clearBuffer=false;
            var result=graph.CreateTexture(desc);
            var sky=graph.ImportTexture(buffers[0]);
            var through=graph.ImportTexture(buffers[1]);
            var shade=graph.ImportTexture(buffers[2]);
            var cloud=graph.ImportTexture(buffers[3]);
            var history=graph.ImportTexture(buffers[4+back]);
            var next=graph.ImportTexture(buffers[5-back]);
            bool cloudy=(layers&WeatherLayers.Clouds)!=0;
            bool shadows=cloudy && (layers&WeatherLayers.Shadows)!=0;
            bool temporal=cloudy && (layers&WeatherLayers.History)!=0 && mat.GetVector("_Settings").x>0;
            mat.SetTexture("_History",buffers[4+back].rt);
            Pass("OA Sky and perspective",0,sky,through);
            if(shadows) Pass("OA Weather shadows",1,shade);
            if(cloudy) Pass("OA Cloud volume",2,cloud,default,sky);
            if(temporal)
            {
                Pass("OA Cloud history",3,next,default,cloud,history);
                back=1-back;
            }
            mat.SetTexture("_Cloud",buffers[temporal?4+back:3].rt);
            Pass("OA Weather composite",4,result,default,sky,through,shadows?shade:default,
                cloudy?(temporal?next:cloud):default);
            data.cameraColor=result;
            valid=temporal;

            void Pass(string name,int index,TextureHandle output,TextureHandle second=default,
                TextureHandle a=default,TextureHandle b=default,TextureHandle c=default,TextureHandle d=default)
            {
                using var pass=graph.AddRasterRenderPass<Data>(name,out var info,timers[index]);
                info.material=mat;
                info.index=index;
                info.src=index==3?a:source;
                pass.UseTexture(source);
                pass.UseTexture(depth);
                pass.AllowGlobalStateModification(true);
                info.depth=depth;
                if(a.IsValid()) pass.UseTexture(a);
                if(b.IsValid()) pass.UseTexture(b);
                if(c.IsValid()) pass.UseTexture(c);
                if(d.IsValid()) pass.UseTexture(d);
                pass.SetRenderAttachment(output,0);
                if(second.IsValid()) pass.SetRenderAttachment(second,1);
                pass.SetRenderFunc(static (Data p,RasterGraphContext ctx)=>
                {
                    ctx.cmd.SetGlobalTexture(DepthId,p.depth);
                    Blitter.BlitTexture(ctx.cmd,p.src,new Vector4(1,1,0,0),p.material,p.index);
                });
            }
        }

        public void Dispose()
        {
            foreach(var buffer in buffers) buffer?.Release();
            if(optical) Object.Destroy(optical);
            if(climate) Object.Destroy(climate);
            if(noise) {noise.Release();Object.Destroy(noise);}
            Object.Destroy(mat);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // Activated only for the existing port camera. The astronomical exposure
    // remains responsible for distance from the star.
    public sealed class VenetsCinematic : System.IDisposable
    {
        readonly Volume volume;
        readonly VolumeProfile profile;
        readonly ColorAdjustments grade;
        readonly Bloom bloom;
        readonly Material air;
        // Read the actual world depth, including custom forward-only port meshes.
        // The camera prepass need not contain those objects.
        sealed class PortAirPass : ScriptableRenderPass
        {
            static readonly int Depth=Shader.PropertyToID("_VenetsDepth");
            sealed class Data { public TextureHandle depth; public Material material; }
            readonly Material air;
            internal PortAirPass(Material material)
            {
                air=material;
                renderPassEvent=RenderPassEvent.BeforeRenderingTransparents;
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var scene=frame.Get<UniversalResourceData>();
                if(scene.isActiveTargetBackBuffer || !scene.activeDepthTexture.IsValid())return;
                using var pass=graph.AddRasterRenderPass<Data>("Venets contact and air",out var data);
                data.depth=scene.activeDepthTexture;
                data.material=air;
                pass.UseTexture(data.depth);
                pass.SetRenderAttachment(scene.activeColorTexture,0,AccessFlags.ReadWrite);
                pass.AllowGlobalStateModification(true);
                pass.SetRenderFunc(static (Data p,RasterGraphContext ctx)=>{
                    ctx.cmd.SetGlobalTexture(Depth,p.depth);
                    ctx.cmd.DrawProcedural(Matrix4x4.identity,p.material,0,MeshTopology.Triangles,3,1);
                });
            }
        }
        readonly PortAirPass pass;
        bool renderAir;
        readonly Camera lens;
        float ev;
        public float Exposure=>ev;
        public int Stage=7;
        public float EmitterScale=1;
        public bool LockExposure;
        public bool Transmission=true;
        public bool Mirrors=true;
        public float Wetness=.24f;
        public SpaceQuality Tier {get; private set;}
        public static float Adapt(float current,float target,float seconds)
        {
            float speed=target>current?1.26f:2.1f;
            return Mathf.Lerp(current,target,1-Mathf.Exp(-speed*Mathf.Max(0,seconds)));
        }
        internal VenetsCinematic(Transform root,Camera camera)
        {
            lens=camera;
            volume=root.gameObject.AddComponent<Volume>();
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name="VENETS TROPICAL CINEMATIC";
            volume.sharedProfile=profile;
            volume.isGlobal=true;
            volume.priority=150;
            volume.enabled=false;
            bloom=profile.Add<Bloom>();
            bloom.threshold.Override(1.47f);
            bloom.scatter.Override(.46f);
            grade=profile.Add<ColorAdjustments>();
            grade.saturation.Override(7);
            grade.contrast.Override(11);
            var balance=profile.Add<WhiteBalance>();
            balance.temperature.Override(4f);
            balance.tint.Override(2f);
            var curves=profile.Add<LiftGammaGain>();
            curves.lift.Override(new Vector4(.93f,.98f,1,.004f));
            curves.gamma.Override(new Vector4(1,.99f,.97f,.026f));
            curves.gain.Override(new Vector4(1,.989f,.956f,.02f));
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            air=new Material(Resources.Load<Shader>("VenetsAir"));
            pass=new PortAirPass(air);
            RenderPipelineManager.beginCameraRendering+=QueueAir;
        }

        void QueueAir(ScriptableRenderContext context,Camera camera)
        {
            if(renderAir && camera==lens)
                lens.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        internal void Apply(Transform root,VenetsForest plants,V sun,Vector4 flux,float radius,int room,SpaceQuality quality,bool atPort)
        {
            Tier=quality;
            var eye=root.InverseTransformPoint(lens.transform.position);
            float canopy=room<0?plants.Cover(eye):0;
            float day=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.08f,.45f,sun.y));
            float target=room>=0?.21f:Mathf.Lerp(1.43f,.36f,day)+canopy*.62f;
            if(!LockExposure)ev=Adapt(ev,target,Mathf.Min(.1f,Venets.Delta));
            volume.enabled=atPort && Stage>=7;
            grade.postExposure.Override(ev);
            bloom.intensity.Override(quality==SpaceQuality.Performance?0:Mathf.Lerp(.21f,.076f,day));
            bloom.highQualityFiltering.Override(quality==SpaceQuality.Ultra);
            Shader.SetGlobalVector("_PortOptions",new Vector4((int)quality,Stage,Transmission?1:0,Mirrors && Stage>=5?1:0));
            Shader.SetGlobalVector("_PortConditions",new Vector4(radius,EmitterScale,Wetness,room));
            Shader.SetGlobalVector("_PortFlux",flux);
            Shader.SetGlobalVector("_PortSun",sun);
            Shader.SetGlobalMatrix("_PortModel",root.localToWorldMatrix);
            renderAir=atPort && Stage>=4 && quality!=SpaceQuality.Performance;
        }
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering-=QueueAir;
            if(volume)volume.sharedProfile=null;
            foreach(var item in profile.components)Object.Destroy(item);
            Object.Destroy(profile);Object.Destroy(air);
        }
    }
}

using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace OrbitalApes.Demo
{
    // Geometry and light stay in the camera-relative flight layer. They
    // are never used as mass, contact points or equipment by the simulator.
    public sealed partial class AurelisView
    {
        // C1, four feet, two canopies and the optional flotation collar.
        // Never draw the plasma trail or spray in the local-light pass.
        readonly MeshRenderer[] returnMeshes=new MeshRenderer[8];
        float recoveryGlow;
        public bool ReturnLampActive=>Atmosphere?.ReturnLampActive==true;

        void PrepareRecoveryLight(AtmosphereRenderer sky,Camera camera)
        {
            if(!LaunchLab || !CloseProbe || IsMap || camera!=lens || recoveryGlow<=0 ||
                !returnMeshes[0] || !returnMeshes[0].enabled || !returnMeshes[0].gameObject.activeInHierarchy || !ContactFlight.Recovery.Detached ||
                ContactFlight.Wrecked || WatchingSection || (camera.cullingMask & (1<<returnMeshes[0].gameObject.layer))==0)return;
            var pod=rig[0];
            float distance=(camera.transform.position-pod.position).magnitude;
            float strength=recoveryGlow*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(155,470,distance)));
            if(strength<.001f)return;
            // Do the phase reduction in double. A paused or restored vessel
            // has exactly the same beacon phase, even at a distant epoch.
            float phase=(float)(ContactFlight.Elapsed%3.2)*(2*Mathf.PI/3.2f);
            float pulse=options.Reduced?.8f:Mathf.Pow(.5f+.5f*Mathf.Cos(phase),4);
            sky.LightRecovery(returnMeshes,pod.position,pod.up,strength,pulse);
            if(ContactFlight.Clearance<25)
            {
                var toFixed=math.transpose(Snapshot[earth].Rotation.Axes);
                var offset=(double3)(float3)(pod.position-camera.transform.position);
                sky.LightFeet(math.mul(toFixed,offset),strength);
            }
        }

        public static float RecoveryLightWeight(float sunElevationSine,double altitude)
        {
            float night=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.18f,.035f,sunElevationSine));
            float low=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6500,18500,(float)altitude));
            return night*low;
        }
    }

    public sealed partial class AtmosphereRenderer
    {
        // The weather resolve includes stellar transmission all the way
        // down to the surface. The return lamps only travel metres from
        // the vehicle. Add them to the resolved colour at the exact
        // opaque C1 depth without changing the sky or exposure.
        sealed class RecoveryDraw
        {
            public Material material;
            public MeshRenderer[] items;
        }

        Material lamp;
        MeshRenderer[] litParts;

        internal void LightFeet(double3 offset,float strength) =>
            mat.SetVector("_FootLight",V(Vec(offset),strength));

        internal void ResetRecovery()=>litParts=null;
        public bool ReturnLampActive=>litParts!=null && lamp;

        internal void LightRecovery(MeshRenderer[] parts,Vector3 centre,Vector3 axis,float strength,float pulse)
        {
            if(!lamp)lamp=new Material(Resources.Load<Shader>("RecoveryLamp"));
            lamp.SetVector("_Centre",new Vector4(centre.x,centre.y,centre.z,strength));
            lamp.SetVector("_Axis",new Vector4(axis.x,axis.y,axis.z,pulse));
            litParts=parts;
        }

        void ResolveRecovery(RenderGraph graph,TextureHandle result,TextureHandle depth)
        {
            if(litParts==null || !lamp)return;
            using var pass=graph.AddRasterRenderPass<RecoveryDraw>("OA Recovery lamps",out var info);
            info.material=lamp;
            info.items=litParts;
            pass.SetRenderAttachment(result,0,AccessFlags.ReadWrite);
            pass.SetRenderAttachmentDepth(depth,AccessFlags.Read);
            pass.SetRenderFunc(static (RecoveryDraw data,RasterGraphContext ctx)=>
            {
                foreach(var part in data.items)
                    if(part && part.enabled && part.gameObject.activeInHierarchy)
                        ctx.cmd.DrawRenderer(part,data.material,0,0);
            });
        }
    }
}

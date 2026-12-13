using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        CommandBuffer shadowCommands;
        RenderTexture localDepth;
        int shadowPass;
        public int ShadowCasters { get; private set; }
        public bool TerrainShadows=true;

        static Vector4 Row(Vector3 axis,Vector3 centre,float extent)
        {
            return new Vector4(axis.x,axis.y,axis.z,-Vector3.Dot(axis,centre))/extent;
        }

        // After PlanetSurface.LateUpdate has supplied the final stitched, morphed poses.
        void OnEnable() => RenderPipelineManager.beginCameraRendering+=BeforeRender;
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=BeforeRender;
            Atmosphere?.Dispose();
            Atmosphere=null;
        }

        void BeforeRender(ScriptableRenderContext context,Camera camera)
        {
            if (camera!=lens || !nearAtlas) return;
            QueueAtmosphere(camera);
            ShadowCasters=0;
            nearAtlas.SetVector("_ShadowInfo",Vector4.zero);
            if (!Near || !TerrainShadows || elyria.Chunks==null) return;
            var vector=Eye.Global-home.Global;
            double height=math.length(vector)-elyria.RadiusMetres;
            if (height>65000) return;
            var sun=(Vector3)nearAtlas.GetVector(SunWS);
            var radial=Float(math.normalize(vector));
            if (Vector3.Dot(sun,radial)<-.035f) return;
            int resolution=512<<(int)spaceQuality;
            if (!localDepth || localDepth.width!=resolution)
            {
                ReleaseShadow();
                localDepth=new RenderTexture(resolution,resolution,0,RenderTextureFormat.RFloat)
                    {name="Elyria local sun depth",filterMode=FilterMode.Point};
                localDepth.Create();
                shadowCommands=new CommandBuffer {name="Elyria • terrain occlusion"};
                shadowPass=nearAtlas.FindPass("LocalDepth");
            }
            if (shadowPass<0) return;
            float radius=Mathf.Clamp((float)height*2.7f,1200,85000);
            Vector3 centre=camera.transform.position-radial*(float)height;
            // Keep the basis attached to the planet as the observer moves.
            Vector3 x=Vector3.Cross(sun,home.transform.up).normalized;
            Vector3 y=Vector3.Cross(x,sun);
            nearAtlas.SetVector("_ShadowX",Row(x,centre,radius));
            nearAtlas.SetVector("_ShadowY",Row(y,centre,radius));
            nearAtlas.SetVector("_ShadowZ",Row(sun,centre,radius));
            nearAtlas.SetVector("_ShadowInfo",new Vector4(resolution,spaceQuality==SpaceQuality.Ultra?2:1,0,0));
            nearAtlas.SetTexture("_TerrainDepth",localDepth);
            var cmd=shadowCommands;
            cmd.Clear();
            cmd.SetRenderTarget(localDepth);
            cmd.ClearRenderTarget(false,true,new Color(-10000,0,0,0));
            foreach(var chunk in elyria.Chunks.Active)
            {
                var renderer=chunk.Renderer;
                if (renderer.bounds.SqrDistance(centre)>16*radius*radius) continue;
                cmd.DrawRenderer(renderer,nearAtlas,0,shadowPass);
                ShadowCasters++;
            }
            context.ExecuteCommandBuffer(cmd);
        }

        void ReleaseShadow()
        {
            shadowCommands?.Release();
            shadowCommands=null;
            if (localDepth) { localDepth.Release(); Destroy(localDepth); }
            localDepth=null;
        }
    }
}

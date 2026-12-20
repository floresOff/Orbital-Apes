using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        CommandBuffer shadowCommands;
        RenderTexture localDepth;
        RenderTexture patch,shelf;
        void PrepareShelf()
        {
            if(shelf && shelf.IsCreated()) return;
            if(!shelf)
                shelf=new RenderTexture(1024,512,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear)
                {
                    name="Elyria water integral",useMipMap=true,autoGenerateMips=false,
                    filterMode=FilterMode.Trilinear,wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp
                };
            shelf.Create();
            var m=new Material(Resources.Load<Shader>("Shelf"));
            var old=RenderTexture.active;
            try
            {
                Graphics.Blit(elyria.Atlas.map,shelf,m);
                shelf.GenerateMips();
                nearAtlas.SetTexture("_Shelf",shelf);
                farAtlas.SetTexture("_Shelf",shelf);
            }
            finally{RenderTexture.active=old;Destroy(m);}
        }
        int shadowPass,patchPass;
        public RenderTexture LocalRadiance=>patch;
        internal bool BounceEnabled=true, WideReview;
        static readonly AtmosphereProfile air=AtmosphereProfile.For("elyria");

        void Medium()
        {
            PrepareShelf();
            var tau=air.Rayleigh*air.RayHeight+air.Aerosol*air.AerosolHeight;
            var column=new Vector4((float)tau.x,(float)tau.y,(float)tau.z,(Weather&WeatherLayers.Air)!=0?1:0);
            var t=Snapshot.Instant;
            double seconds=(t.Seconds%256)+t.Nanos*1e-9;
            var phase=new Vector4((float)(seconds/256),(float)(seconds/64),(float)(seconds/8),(float)(seconds/4));
            nearAtlas.SetVector("_Column",column);
            Shader.SetGlobalVector("_PortColumn",column);
            farAtlas.SetVector("_Column",column);
            nearAtlas.SetVector("_WaveClock",phase);
            farAtlas.SetVector("_WaveClock",phase);
            nearAtlas.SetVector("_PatchInfo",Vector4.zero);
            Shader.SetGlobalFloat("_PortBounce",0);
        }

        // Local orthographic map of incident diffuse colour and relative elevation.
        void LightPatch(ScriptableRenderContext context,Vector3 centre,Vector3 up,float clearance)
        {
            if(patchPass<0 || !BounceEnabled || GroundQuality==SpaceQuality.Performance || clearance>900) return;
            int side=GroundQuality==SpaceQuality.Ultra?384:256;
            if(!patch || patch.width!=side)
            {
                if(patch){patch.Release();Destroy(patch);}
                patch=new RenderTexture(side,side,24,RenderTextureFormat.ARGBHalf)
                    {name="Elyria reflected light",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                patch.Create();
            }
            float extent=Mathf.Clamp(96+clearance*1.1f,96,768);
            if(AtCenter && !InRoom)
            {
                centre=Center.Root.position;
                extent=475;
            }
            var x=Vector3.Cross(up,home.transform.up);
            if(x.sqrMagnitude<.0001f) x=Vector3.Cross(up,home.transform.right);
            x.Normalize();
            var y=Vector3.Cross(x,up);
            float pixel=extent*2/side;
            var bodyOffset=Eye.Global-home.Global+(double3)(float3)(centre-lens.transform.position);
            float Lock(Vector3 a)
            {
                double d=math.dot(bodyOffset,(double3)(float3)a);
                return (float)(math.round(d/pixel)*pixel-d);
            }
            centre+=x*Lock(x)+y*Lock(y);
            nearAtlas.SetVector("_GroundEast",Row(x,centre,1));
            nearAtlas.SetVector("_GroundNorth",Row(y,centre,1));
            nearAtlas.SetVector("_GroundUp",Row(up,centre,1));
            nearAtlas.SetVector("_PatchInfo",new Vector4(extent,1/extent,0,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(480,900,clearance))));
            var cmd=shadowCommands;
            cmd.Clear();
            cmd.SetGlobalTexture("_LitPatch",Texture2D.blackTexture);
            cmd.SetGlobalFloat("_WritePatch",1);
            cmd.SetRenderTarget(patch);
            cmd.ClearRenderTarget(true,true,new Color(0,0,0,-10000));
            foreach(var chunk in elyria.Chunks.Active)
            {
                var r=chunk.Renderer;
                if(r.bounds.SqrDistance(centre)<extent*extent*9) cmd.DrawRenderer(r,nearAtlas,0,patchPass);
            }
            cmd.SetGlobalFloat("_WritePatch",0);
            cmd.SetGlobalTexture("_LitPatch",patch);
            if(AtCenter && !InRoom)
            {
                cmd.SetGlobalVector("_PortEast",Row(x,centre,1)/extent);
                cmd.SetGlobalVector("_PortNorth",Row(y,centre,1)/extent);
                cmd.SetGlobalFloat("_PortBounce",1);
            }
            context.ExecuteCommandBuffer(cmd);
        }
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
            ClearFlightLights();
            if(shelf){shelf.Release();Destroy(shelf);shelf=null;}
            Atmosphere?.Dispose();
            Atmosphere=null;
            EndReadout();
            FreeFilm();
        }

        void BeforeRender(ScriptableRenderContext context,Camera camera)
        {
            FlightLights(camera);
            if(camera==opticsCam && opticsCam){QueueLens(camera);return;}
            if (camera!=lens || !nearAtlas) return;
            Medium();
            living?.Prepare(context,elyria,nearAtlas);
            QueueAtmosphere(camera);
            ShadowCasters=0;
            nearAtlas.SetVector("_ShadowInfo",Vector4.zero);
            if (!Near || elyria.Chunks==null) return;
            var vector=Eye.Global-home.Global;
            double height=math.length(vector)-elyria.RadiusMetres;
            if (height>65000) return;
            var sun=(Vector3)nearAtlas.GetVector(SunWS);
            var radial=Float(math.normalize(vector));
            if (Vector3.Dot(sun,radial)<-.035f) return;
            var local=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),math.normalize(vector));
            float clearance=(float)math.max(0,height-elyria.Atlas.Sample(local,elyria.RadiusMetres,out _));
            int resolution=512<<(int)GroundQuality;
            if (!localDepth || localDepth.width!=resolution)
            {
                ReleaseShadow();
                localDepth=new RenderTexture(resolution,resolution,0,RenderTextureFormat.RFloat)
                    {name="Elyria local sun depth",filterMode=FilterMode.Point};
                localDepth.Create();
                shadowCommands=new CommandBuffer {name="Elyria • terrain occlusion"};
                patchPass=nearAtlas.FindPass("LightPatch");
                shadowPass=nearAtlas.FindPass("LocalDepth");
            }
            if (shadowPass<0) return;
            float radius=WideReview?Mathf.Clamp((float)height*2.7f,1200,85000):Mathf.Clamp(clearance*2.7f+360,360,85000);
            Vector3 centre=camera.transform.position-radial*(WideReview?(float)height:clearance);
            if(!TerrainShadows){LightPatch(context,centre,radial,clearance);return;}
            // Keep the basis attached to the planet as the observer moves.
            Vector3 x=Vector3.Cross(sun,home.transform.up).normalized;
            Vector3 y=Vector3.Cross(x,sun);
            float unit=radius*2/resolution;
            // Quantise relative to the body, independent of render-origin shifts.
            double3 centreBody=math.normalize(vector)*(elyria.RadiusMetres+height-clearance);
            float Snap(Vector3 a)
            {
                double d=math.dot(centreBody,(double3)(float3)a);
                return (float)(math.round(d/unit)*unit-d);
            }
            if(!WideReview) centre+=x*Snap(x)+y*Snap(y);
            nearAtlas.SetVector("_ShadowX",Row(x,centre,radius));
            nearAtlas.SetVector("_ShadowY",Row(y,centre,radius));
            nearAtlas.SetVector("_ShadowZ",Row(sun,centre,radius));
            nearAtlas.SetVector("_ShadowInfo",new Vector4(resolution,GroundQuality==SpaceQuality.Ultra?2:1,0,0));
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
            LightPatch(context,centre,radial,clearance);
        }

        void ReleaseShadow()
        {
            if(patch){patch.Release();Destroy(patch);patch=null;}
            living?.Dispose();living=null;
            shadowCommands?.Release();
            shadowCommands=null;
            if (localDepth) { localDepth.Release(); Destroy(localDepth); }
            localDepth=null;
        }
    }
}

using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        Camera opticsCam;
        RenderTexture monitor,plateTarget;
        bool exposing;
        RawImage finderOutput;
        AtmosphereRenderer opticalAir;
        ExposedBodies silhouettes;
        double nextPreview;
        SimulationInstant previewTime;
        public Texture LiveImage=>monitor;
        public string OpticsStatus=>opticNote;

        void PrepareReadout()
        {
            if(opticsCam)return;
            var holder=new GameObject("Фотоприёмник",typeof(Camera));
            holder.transform.SetParent(transform,false);
            opticsCam=holder.GetComponent<Camera>();
            opticsCam.enabled=false;
            opticsCam.clearFlags=CameraClearFlags.SolidColor;
            opticsCam.backgroundColor=Color.black;
            opticsCam.allowHDR=true;
            opticsCam.allowMSAA=false;
            opticsCam.useOcclusionCulling=false;
            opticsCam.allowDynamicResolution=false;
            opticsCam.nearClipPlane=.018f;
            opticsCam.farClipPlane=500000000;
            opticsCam.aspect=16f/9;
            var data=opticsCam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.antialiasing=AntialiasingMode.None;
            data.renderShadows=false;
            data.volumeLayerMask=lens.GetUniversalAdditionalCameraData().volumeLayerMask;
            holder.AddComponent<OpticalReadout>().Owner=this;
        }

        static void Buffer(ref RenderTexture rt,int w,int h,string label)
        {
            if(rt && rt.width==w && rt.height==h)return;
            Free(ref rt);
            rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
            {name=label,antiAliasing=1,useMipMap=false,wrapMode=TextureWrapMode.Clamp};
            rt.Create();
        }

        static void Free(ref RenderTexture rt)
        {
            if(rt){rt.Release();Destroy(rt);}
            rt=null;
        }

        void EndReadout()
        {
            if(opticsCam)Destroy(opticsCam.gameObject);
            opticsCam=null;
            exposing=shutter=false;
            finderOutput=null;
            Free(ref monitor);
            Free(ref plateTarget);
            opticalAir?.Dispose();
            opticalAir=null;
            silhouettes?.Dispose();
            silhouettes=null;
        }

        void QueueLens(Camera camera)
        {
            var renderer=camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            if(exposing)renderer.EnqueuePass(silhouettes);
            if((Weather&WeatherLayers.Air)==0 || !nearAtlas)return;
            int target=boresight.Primary;
            var world=Snapshot[target];
            if(world.Body.Id is not ("elyria" or "vespera" or "rubis"))return;
            double d=math.length(boresight.Position);
            if(d>world.Body.Radius*180)return;
            opticalAir??=new AtmosphereRenderer();
            opticalAir.Invalidate();
            opticalAir.Prepare(this,camera,target,ProjectDistance(d)/d,elyria.Atlas.map,boresight.Observer);
            renderer.EnqueuePass(opticalAir);
        }

        // The chase camera can be looking at the sky while the actual telescope
        // looks straight down. Its quadtree still covers the globe, but disables
        // renderers outside its own view. Submit just the missing leaves for the
        // sensor. No new terrain, no extra scheduler ticks, no changes to LOD.
        readonly List<MeshRenderer> sensorLeaves=new();
        void RevealToSensor(double degrees,int height)
        {
            if(!Near || elyria.Scheduler==null || elyria.Chunks==null)return;
            var terrain=elyria.Chunks;
            var inverse=math.transpose(terrain.Axes);
            double3 Local(double3 v)=>math.mul(inverse,v);
            var view=new LODView(Local(-boresight.To(earth)),Local(boresight.Forward),
                Local(boresight.Up),degrees,height,16d/9);
            var scheduler=elyria.Scheduler;
            foreach(var chunk in terrain.Active)
            {
                var renderer=chunk.Renderer;
                if(!renderer || renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
                var node=scheduler.Tree.Find(chunk.Key);
                if(node==null || node.Visible || !view.Visible(node.Centre,node.Bound,
                    scheduler.Tree.Radius+PlanetAtlas.MaxHeight,0,scheduler.Settings.heightMargin))continue;
                sensorLeaves.Add(renderer);
                renderer.enabled=true;
            }
        }

        void DrawLens(RenderTexture destination,bool measure)
        {
            var o=opticsCam;
            var eye=boresight.Observer;
            o.transform.SetPositionAndRotation(transform.position+Float(eye-Eye.Global),
                Quaternion.LookRotation(Float(boresight.Forward),Float(boresight.Up)));
            o.fieldOfView=(float)math.degrees(OpticalTrain.For(instrument).HeightRad(opticalZoom));
            o.cullingMask=lens.cullingMask & ~(1<<5);
            // The navigation camera's flares and its star's screen footprint
            // don't belong on the sensor. Restore both even after a failed shot.
            var skyPos=sky.localPosition;
            var plasma=paints[0].GetVector("_Plasma");
            var previous=RenderTexture.active;
            try
            {
                if(measure)
                {
                    silhouettes??=new ExposedBodies(this);
                    silhouettes.Begin();
                }
                RevealToSensor(o.fieldOfView,destination.height);
                exposing=measure;
                Star.InstrumentView(true);
                sky.position=o.transform.position+o.transform.forward*2;
                double sin=math.min(.999999,Catalogue[0].Radius/math.length(boresight.To(0)));
                float px=(float)(.5*destination.height*sin/(math.sqrt(1-sin*sin)*math.tan(math.radians(o.fieldOfView)*.5)));
                float radiance=Mathf.Lerp(9,2.05f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,260,px)));
                paints[0].SetVector("_Plasma",new Vector4(px,plasma.y,plasma.z,radiance));
                RenderPipeline.SubmitRenderRequest(o,new RenderPipeline.StandardRequest{destination=destination});
            }
            finally
            {
                exposing=false;
                foreach(var leaf in sensorLeaves)if(leaf)leaf.enabled=false;
                sensorLeaves.Clear();
                sky.localPosition=skyPos;
                paints[0].SetVector("_Plasma",plasma);
                Star.InstrumentView(false);
                RenderTexture.active=previous;
            }
        }

        // All readbacks are explicit shutter events. The viewfinder is GPU-only.
        static Texture2D ReadSensor(RenderTexture src,bool linear)
        {
            var t=new Texture2D(src.width,src.height,TextureFormat.RGBA32,false,linear);
            RenderTexture.active=src;
            t.ReadPixels(new Rect(0,0,src.width,src.height),0,0,false);
            return t;
        }

        void ExposeSensor()
        {
            if(ExposureWarning(shutterSpectrum) is { } why){opticNote=why;return;}
            var spec=OpticalTrain.For(instrument);
            Buffer(ref plateTarget,spec.Width,spec.Height,"Негатив");
            DrawLens(plateTarget,true);
            if(silhouettes is not {Rendered:true} || !silhouettes.Pixels)
            {
                opticNote="Матрица не получила карту глубины";
                return;
            }
            var prev=RenderTexture.active;
            Texture2D rgb=null,ids=null;
            try
            {
                rgb=ReadSensor(plateTarget,false);
                ids=ReadSensor(silhouettes.Pixels,true);
                var brightness=rgb.GetRawTextureData<Color32>();
                var index=ids.GetRawTextureData<Color32>();
                var meter=new ExposureMeter(Catalogue.Count,spec,shutterSpectrum);
                int w=spec.Width,h=spec.Height,iw=ids.width,ih=ids.height;
                for(int y=0;y<h;y++)
                {
                    int line=(y*2+1)*ih/(h*2)*iw;
                    for(int x=0;x<w;x++)
                    {
                        byte id=index[line+(x*2+1)*iw/(w*2)].r;
                        meter.Add(x,y,id==255?earth:id-1,brightness[y*w+x]);
                    }
                }
                if(Payload.Expose(opticId,opticalZoom,boresight,meter,rgb.EncodeToJPG(94),shutterSpectrum))
                {
                    LastFrame=Payload.Records[Payload.Records.Count-1].data;
                    var plate=LastFrame.Image;
                    opticNote=(plate.Main?.name??"Без объекта")+"   ·   "+math.max(1,(plate.bytes+1023)/1024)+" КиБ"+
                        (plate.Spectrum is { } trace?$"   /   {trace.Detections} из {SpectralTrace.Bins}":string.Empty);
                    Graphics.Blit(plateTarget,monitor);
                    uiDirty=true;
                }
                else opticNote=Payload.Message;
            }
            finally
            {
                RenderTexture.active=prev;
                if(rgb)Destroy(rgb);
                if(ids)Destroy(ids);
            }
        }

        // Invoked after PlanetSurface applies this instant's terrain transforms.
        internal void RefreshLens()
        {
            if(!FinderActive){EndReadout();return;}
            if(overlay || !CloseProbe || IsMap || !isActiveAndEnabled)return;
            var p=SelectedLens;
            if(Payload==null || Payload.Broken || p==null ||
               p.kind==ModuleKind.Reflector && Payload.Bus.Bay(opticId) is not {Working:true,Moving:false})
            {
                EndReadout();
                CloseScience();
                return;
            }
            if(Snapshot!=Payload.Site.Frame)return;
            boresight=SightLine(p,out var rotation,out requestedPose,out stopReached);
            if(p.kind==ModuleKind.Reflector)
                foreach(var bay in bayModels)
                    if(bay.Part==p.id && bay.Root.gameObject.activeSelf)
                        bay.Pose(p,ContactFlight.Stack.AxisOrigin,Payload.Bus.Bay(p.id),rotation);
            if(!shutter && (!dirtyOptics && previewTime.Equals(Snapshot.Instant) ||
                Time.unscaledTimeAsDouble<nextPreview-(dirtyOptics?.25:0)))return;
            bool shot=shutter;
            dirtyOptics=shutter=false;
            Buffer(ref monitor,640,360,"Видоискатель");
            if(shot)ExposeSensor();else DrawLens(monitor,false);
            if(finderOutput)finderOutput.texture=monitor;
            previewTime=Snapshot.Instant;
            nextPreview=Time.unscaledTimeAsDouble+(shot?.46:.38);
        }
    }
}

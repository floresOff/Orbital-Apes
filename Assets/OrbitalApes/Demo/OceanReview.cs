#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;

namespace OrbitalApes.Demo
{
    public sealed partial class SurfaceReview
    {
        static void Cuts(int mask)=>Shader.SetGlobalFloat("_SurveyCuts",mask);
        void SeaPose()
        {
            Frame(4,65,21);
            offset=0;
        }
        IEnumerator OceanAudit()
        {
            File.WriteAllText("settled.csv","name,chunks,pending,extra_s\n");
            Glacier();
            Frame(2,32,28);
            yield return Still("Shadow",200);
            view.TerrainShadows=false;
            yield return Still("Open",30);
            view.TerrainShadows=true;
            planet.Chunks.Diagnostics(2,false,false);
            yield return Still("Normal",25);
            planet.Chunks.Diagnostics(3,false,false);
            Cuts(1);
            yield return Still("Unmapped",30);
            Cuts(0);
            view.Weather=0;
            yield return Still("Vacuum",30);
            view.Weather=WeatherLayers.All;
            Cuts(2);
            yield return Still("Matte",60);
            Cuts(0);
            Frame(0,3200000,89);
            yield return Still("Globe",90);
            Frame(0,215000,89);
            yield return Still("Shelf",100);
            SeaPose();
            yield return Still("Coast",120);
            yield return OceanMeasurements(true);
        }

        IEnumerator OceanStudy()
        {
            File.WriteAllText("settled.csv","name,chunks,pending,extra_s\n");
            Glacier();
            yield return OceanMeasurements(false);
            yield return Comparisons();
        }

        static Color32[] ReadFrame()
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            var pixels=tex.GetPixels32();
            Destroy(tex);
            return pixels;
        }

        // Capture *before* JPEG encoding. The two cuts differ only by terrain gather.
        IEnumerator MeasureBounce(string label)
        {
            Cuts(136);
            for(int j=0;j<20;j++) yield return null;
            yield return end;
            var a=ReadFrame();
            Cuts(128);
            for(int j=0;j<20;j++) yield return null;
            yield return end;
            var b=ReadFrame();
            var target=view.LocalRadiance;
            var old=RenderTexture.active;
            RenderTexture.active=target;
            var tex=new Texture2D(target.width,target.height,TextureFormat.RGBAFloat,false,true);
            tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            RenderTexture.active=old;
            var data=tex.GetPixels();
            Destroy(tex);
            int valid=0,lit=0;
            foreach(var p in data)
                if(p.a>-8000){valid++;if(p.r+p.g+p.b>.01)lit++;}
            int changed=0,peak=0,red=0,green=0,blue=0;
            for(int i=0;i<a.Length;i++)
            {
                int dr=b[i].r-a[i].r,dg=b[i].g-a[i].g,db=b[i].b-a[i].b;
                int delta=Math.Max(dr,Math.Max(dg,db));
                if(delta>0) changed++;
                peak=Math.Max(peak,delta);
                red+=dr;green+=dg;blue+=db;
            }
            File.AppendAllText("bounce.csv",$"{label},{a.Length},{changed},{peak},{red},{green},{blue},{valid},{lit}\n");
            if(valid==0 || lit==0 || (label=="Glacier" && (changed==0 || red+green+blue<=0)))
                throw new InvalidOperationException("No local radiance on "+label);
            Cuts(0);
        }

        IEnumerator Comparisons()
        {
            Frame(2,32,28);
            foreach(var pair in new[]{("Direct",202),("Air",138),("Bounce",194),("Occlusion",66),
                                      ("Finish",0),("NoGI",8),("Hard",32),("IceMatte",2)})
            {
                view.WideReview=pair.Item2==32;
                Cuts(pair.Item2);
                yield return Still(pair.Item1,40);
            }
            Cuts(0);
            File.WriteAllText("bounce.csv","region,pixels,increased,peak,sumR,sumG,sumB,valid,lit\n");
            yield return MeasureBounce("Glacier");
            Cuts(256);yield return Still("BasaltEmitter",24);
            Cuts(512);yield return Still("SnowEmitter",24);
            Cuts(0);
            Frame(0,3200000,89);
            yield return Still("Globe",90);
            Frame(0,215000,89);
            yield return Still("Shelf",90);
            Frame(4,110000,89);
            yield return Still("Inlet",90);
            Frame(2,450000,89);
            yield return Still("Polar",90);
            foreach(int i in new[]{0,1,3,4})
            {
                Frame(i,i==4?65:14,i==4?21:40);
                yield return Still(names[i],90);
                Cuts(8);
                yield return Still(names[i]+"NoGI",25);
                yield return MeasureBounce(names[i]);
                Cuts(0);
            }
            Cuts(2);yield return Still("WaterMatte",24);Cuts(0);
            foreach(int tier in new[]{1,2,3})
            {
                view.SetGroundQuality((SpaceQuality)(tier-1));
                yield return Still("Quality"+tier,42);
            }
            view.SetGroundQuality(SpaceQuality.High);
            view.ShotPose=null;
            view.Explore();
            view.DrivingSurvey=true;
            var rig=view.Navigator;
            rig.Go(AurelisView.Preset(5));
            view.Clean(false);
            yield return Still("Navigator",75);
            view.Clean(true);
            using var log=new StreamWriter("camera.csv");
            log.WriteLine("frame,poseUs,stepUs,ms,clearance");
            rig.Fly(AurelisView.Preset(2),10);
            for(int j=0;j<320;j++)
            {
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                rig.Step(1d/30,default,default,default,0);
                double us=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e6/System.Diagnostics.Stopwatch.Frequency;
                yield return null;
                log.WriteLine($"{j},{view.CameraUs:R},{us:R},{Time.unscaledDeltaTime*1000:R},{rig.Clearance:R}");
            }
        }

        struct Tide
        {
            public double frame,cpu,gpu,cam;
            public long gc,mem,gfx,rt;
        }
        IEnumerator OceanMeasurements(bool baseline)
        {
            using var log=new StreamWriter("profile.csv");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var rt=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Render Textures Bytes");
            var timing=new FrameTiming[1];
            var rows=new Tide[200];
            log.WriteLine("site,tier,cut,frame,ms,cpuMs,gpuMs,camUs,gc,used,driver,targets");
            File.WriteAllText("device.txt",$"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceType}, RT={SystemInfo.supportsRayTracing}, {Screen.width}x{Screen.height}");
            for(int siteId=0;siteId<3;siteId++)
            {
                if(siteId==0) Frame(2,32,28);
                if(siteId==1) SeaPose();
                if(siteId==2) Frame(0,215000,89);
                yield return Still("Start"+siteId,150);
                foreach(int tier in baseline?new[]{2}:new[]{1,2,3,2,2,2,2})
                {
                    int cut=tier!=2?0:new[]{0,4,8,2,16}[stepIndex++];
                    view.TerrainShadows=cut!=4;
                    view.BounceEnabled=cut!=8;
                    Cuts(cut);
                    view.SetGroundQuality((SpaceQuality)(tier-1));
                    for(int i=0;i<80;i++) yield return null;
                    for(int i=0;i<rows.Length;i++)
                    {
                        yield return null;
                        FrameTimingManager.CaptureFrameTimings();
                        bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                        rows[i]=new Tide{frame=Time.unscaledDeltaTime*1000,cpu=ok?timing[0].cpuFrameTime:-1,
                            gpu=ok?timing[0].gpuFrameTime:-1,cam=view.CameraUs,
                            gc=gc.Valid?gc.LastValue:-1,mem=Profiler.GetTotalAllocatedMemoryLong(),
                            gfx=Profiler.GetAllocatedMemoryForGraphicsDriver(),rt=rt.Valid?rt.LastValue:-1};
                    }
                    for(int i=0;i<rows.Length;i++)
                    {
                        var r=rows[i];
                        log.WriteLine($"{siteId},{tier},{cut},{i},{r.frame:R},{r.cpu:R},{r.gpu:R},{r.cam:R},{r.gc},{r.mem},{r.gfx},{r.rt}");
                    }
                    log.Flush();
                }
                stepIndex=0;
                view.SetGroundQuality(SpaceQuality.High);
                Cuts(0);
                view.TerrainShadows=true;
                view.BounceEnabled=true;
            }
        }
        int stepIndex;
    }
}
#endif

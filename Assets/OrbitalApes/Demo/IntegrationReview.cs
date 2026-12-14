#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Mathematics;
using Unity.Profiling;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Memory=UnityEngine.Profiling.Profiler;

namespace OrbitalApes.Demo
{
    // One driver for ordinary windowed builds. Pose overrides reuse the CS-006 camera.
    public sealed partial class EclipseReview
    {
        static readonly string[] Args=Environment.GetCommandLineArgs();
        static readonly int Slot=Array.IndexOf(Args,"-oaCase");
        internal static readonly string Control=Slot>=0 && Slot+1<Args.Length?Args[Slot+1]:null;
        static bool IntegrationRequested=>Control!=null || Arg("-oaIntegrationFilm") || Arg("-oaSeven");
        internal static void Configure(AurelisView v)
        {
            switch(Control)
            {
                case "noAir":v.Weather=0;break;
                case "noCloud":v.Weather=WeatherLayers.Air;break;
                case "perf":v.SetSpaceQuality(SpaceQuality.Performance);break;
                case "ultra":v.SetSpaceQuality(SpaceQuality.Ultra);break;
            }
        }

        void Fly(double altitude,float pitch,double longitude=-50,double latitude=12,float heading=0)
        {
            if(view.Mode!=ObservatoryMode.Free) view.Free();
            var body=view.Snapshot["elyria"];
            var radial=PlanetAtlas.Direction(longitude,latitude);
            var site=new SolarSite(radial,body.Body.Radius+altitude);
            var axes=body.Rotation.Axes;
            var up=math.mul(axes,radial);
            var east=math.mul(axes,site.East);
            var north=math.cross(up,east);
            view.Eye.Global=body.Position+up*site.Radius;
            var aim=north*math.cos(math.radians(heading))+east*math.sin(math.radians(heading));
            view.transform.rotation=Quaternion.LookRotation((Vector3)(float3)aim,(Vector3)(float3)up)*Quaternion.Euler(-pitch,0,0);
        }

        IEnumerator Integration()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived+=FailFast;
            view.ShotPose=null;
            if(Arg("-oaIntegrationFilm")) yield return Journey();
            else if(Control!=null)
            {
                view.Clock.SetRate(0);
                Date(0);
                foreach(var id in new[]{"elyria","kronos","elyria"})
                {
                    view.Focus(id);
                    for(int i=0;i<100;i++) yield return null;
                    Debug.Log($"Control {Control} {id} {view.Weather} {view.Star.Quality} near={view.Near} tables={view.Atmosphere?.TableCount}");
                }
            }
            else yield return Audit();
            Application.logMessageReceived-=FailFast;
        }

        static void FailFast(string message,string trace,LogType kind)
        {
            if(kind==LogType.Exception || kind==LogType.Error || kind==LogType.Assert) Application.Quit(2);
        }

        IEnumerator Journey()
        {
            Application.targetFrameRate=60;
            Set("Map");
            view.Chart.Aim(15,64);
            yield return new WaitForSecondsRealtime(3);
            File.WriteAllText("Ready.txt","Aurelis");
            view.Clock.SetRate(100000);
            yield return Sweep(6,t=>view.Chart.Aim(15+14*t,64-17*t));
            double far=view.Chart.Range;
            double close=view.Catalogue[0].Radius*4;
            view.Clock.SetRate(1);
            yield return Sweep(10,t=>view.Chart.Fly(view.Snapshot,0,far*Math.Pow(close/far,t*t*(3-2*t)),false));
            yield return new WaitForSecondsRealtime(4);
            view.Clock.SetRate(0);
            Date(-5998.497880232);
            yield return null;
            // Direct traverse in barycentric space, ending on the dayside.
            var home=view.Snapshot["elyria"];
            var from=view.Eye.Global;
            var up=math.mul(home.Rotation.Axes,PlanetAtlas.Direction(-48,12));
            var to=home.Position+up*4400000;
            view.Focus("elyria");
            view.Free();
            yield return Sweep(10,t=>{
                double f=1-Math.Pow(1-t,5);
                view.Eye.Global=math.lerp(from,to,f);
                view.transform.rotation=Quaternion.LookRotation(F(home.Position-view.Eye.Global),F(home.Rotation.Axes.c1));
            });
            yield return Sweep(18,t=>Fly(3200000*Math.Pow(240.0/3200000,t),-86+93*Mathf.SmoothStep(0,1,((float)t-.15f)*1.25f),-48));
            yield return Sweep(7,t=>Fly(240+2760*t,7,-48-7*t));
            yield return Sweep(7,t=>Fly(3000+12000*t,7-35*(float)t,-55+7*t));
            foreach(int which in new[]{0,1})
            {
                view.Observer(-50,12,1,1);
                yield return null;
                view.GoToEvent(which);
                view.Clock.Jump(-500);
                view.Clock.SetRate(100);
                yield return new WaitForSecondsRealtime(10);
                view.Clock.SetRate(0);
            }
            view.ShotPose=Position;
            foreach(string id in new[]{"Selena","Phobris"})
            {
                Set(id);
                double period=view.Catalogue[target].Orbit.Period;
                yield return Sweep(8,t=>Date(t*period));
            }
            Set("Transit",Solar-1850);
            yield return Sweep(10,t=>Date(Solar-1850+3700*t));
            Set("Track",Solar);
            yield return Sweep(6,t=>Date(Solar-2400+t*4800));
            Set("Lunar",Lunar);
            yield return Sweep(7,t=>Date(Lunar-3500+t*7000));
            Set("Ring");
            yield return Sweep(12,t=>{range=10-5*t;elevation=62-57*t;azimuth=17+67*t;});
            view.ShotPose=null;
            foreach(string id in new[]{"nerea","nox","elyria"})
            {
                view.Focus(id,3.2);
                view.Mounted=true;
                view.Clock.SetRate(1000);
                yield return Sweep(6,t=>view.FrameWeather(-62+33*(float)t,18));
            }
            File.WriteAllText("Done.txt","Completed");
            yield return new WaitForSecondsRealtime(2);
        }

        struct Row
        {
            public double ms,cpu,gpu,build;
            public long alloc,managed,total,gfx,rt;
            public int active,shift,switched,rate,gc,split,merge;
        }

        static readonly string[] Worlds={"vespera","rubis","kronos","titanor","nerea","nox","ignis"};
        static readonly int[] Rates={1,10,100,1000,10000,100000,1000000,-1000000,0,-100};
        static long Bytes<T>(T[] items) where T:UnityEngine.Object
        {
            long sum=0;
            foreach(var item in items) sum+=Memory.GetRuntimeMemorySizeLong(item);
            return sum;
        }
        void Census(StreamWriter writer,string name)
        {
            var meshes=Resources.FindObjectsOfTypeAll<Mesh>();
            var rt=Resources.FindObjectsOfTypeAll<RenderTexture>();
            var mats=Resources.FindObjectsOfTypeAll<Material>();
            var textures=Resources.FindObjectsOfTypeAll<Texture2D>();
            writer.WriteLine($"{name},{meshes.Length},{mats.Length},{rt.Length},{textures.Length},{Bytes(meshes)},{Bytes(rt)},{Bytes(textures)},{Memory.GetMonoUsedSizeLong()},{Memory.GetTotalAllocatedMemoryLong()},{view.Atmosphere?.TableCount},{GC.CollectionCount(0)}");
            writer.Flush();
        }

        IEnumerator Audit()
        {
            using var log=new StreamWriter("Timing.csv");
            using var counts=new StreamWriter("Resources.csv");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var gfx=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Gfx Used Memory");
            var timing=new FrameTiming[1];
            var samples=new Row[3600];
            var loadingRows=new Row[256];
            using var loads=new StreamWriter("Reload.csv");
            loads.WriteLine("load,frame,ms,cpuMs,gpuMs,gcBytes,managedBytes,totalBytes,gfxBytes");
            var check=new TreeAudit();
            counts.WriteLine("phase,meshes,materials,rt,textures,meshBytes,rtBytes,textureBytes,managed,total,tables,gc");
            log.WriteLine("pose,frameMs,cpuMs,gpuMs,gcBytes,managedBytes,totalBytes,gfxBytes,weatherRTBytes,chunks,shifts,switch,warp,collections,lutMs,splits,merges");
            foreach(string stage in new[]{"Map","Focus","Moons","Ground","Cloud","Sunset","Transit","Ring","Planets","Zoom","Rotate","Fast","Reverse","Switch","Stress","Terrain","Reload"})
            {
                view.ShotPose=null;
                view.Focus("elyria");
                view.Clock.SetRate(0);
                Date(-5998.497880232);
                view.SetSpaceQuality(SpaceQuality.High);
                switch(stage)
                {
                    case "Map":case "Zoom":view.Map(ObservatoryMode.System);break;
                    case "Rotate":case "Moons":view.Map(ObservatoryMode.Satellites);break;
                    case "Ground":case "Sunset":
                        view.Observer(-50,12,1,1);
                        yield return null;
                        view.GoToEvent(stage=="Sunset"?1:2);
                        break;
                    case "Transit":case "Ring":
                        view.ShotPose=Position;
                        Set(stage,stage=="Transit"?Solar:0);
                        break;
                    case "Fast":view.Clock.SetRate(1000000);break;
                    case "Reverse":view.Clock.SetRate(-1000000);break;
                    case "Terrain":view.Mounted=true;break;
                }
                for(int i=0;i<100;i++) yield return null;
                yield return end;
                if(stage=="Cloud") Fly(11000,-14,-55);
                int n=stage switch {"Stress"=>1200,"Terrain"=>3600,"Reload"=>12,_=>180};
                int shifts=view.Eye.Origin.ShiftCount;
                for(int i=0;i<n;i++)
                {
                    double u=i/(double)n;
                    switch(stage)
                    {
                        case "Cloud":Fly(11000-10500*u,-14,-55+7*u);break;
                        case "Planets":view.Focus(Worlds[(i/8)%Worlds.Length]);break;
                        case "Zoom":view.ScrollMap(Math.Exp(.14*Math.Cos(8*Math.PI*u)));break;
                        case "Rotate":view.Chart.Rotate(2,.2*Math.Cos(6*Math.PI*u));break;
                        case "Switch":case "Stress":
                            view.Focus(i%2==0?Worlds[(i/2)%Worlds.Length]:"elyria");
                            if(stage=="Stress")
                            {
                                view.Clock.SetRate(Rates[i%Rates.Length]);
                                if(i%40==0) view.SetSpaceQuality((SpaceQuality)(i/40%3));
                                if(i%97==0) Date(1e9*(u-.5));
                            }
                            break;
                        case "Terrain":
                            int block=i/300;
                            view.Focus("elyria",1.015+1.9*Math.Pow(Math.Sin(i*Math.PI/300),6));
                            view.Mounted=true;
                            view.FrameWeather(-48+180*(block%2)+(i%300)*.003f,12*(block%2==0?1:-1));
                            view.Clock.SetRate(100);
                            break;
                        case "Reload":
                            double begin=Time.realtimeSinceStartupAsDouble;
                            var loading=SceneManager.LoadSceneAsync("Aurelis",LoadSceneMode.Single);
                            int step=0;
                            int tail=0;
                            while(!loading.isDone || tail++<10)
                            {
                                FrameTimingManager.CaptureFrameTimings();
                                yield return end;
                                bool measured=FrameTimingManager.GetLatestTimings(1,timing)>0;
                                if(step<loadingRows.Length)
                                    loadingRows[step++]=new Row{ms=Time.unscaledDeltaTime*1000d,
                                        cpu=measured?timing[0].cpuFrameTime:0,gpu=measured?timing[0].gpuFrameTime:0,
                                        alloc=gc.Valid?gc.LastValue:-1,managed=Memory.GetMonoUsedSizeLong(),
                                        total=Memory.GetTotalAllocatedMemoryLong(),gfx=gfx.Valid?gfx.LastValue:-1};
                            }
                            view=FindAnyObjectByType<AurelisView>();
                            for(int k=0;k<step;k++)
                            {
                                var sample=loadingRows[k];
                                loads.WriteLine(FormattableString.Invariant($"{i},{k},{sample.ms:F4},{sample.cpu:F4},{sample.gpu:F4},{sample.alloc},{sample.managed},{sample.total},{sample.gfx}"));
                            }
                            view.Clean(true);
                            view.Clock.SetRate(0);
                            Date(0);
                            view.Focus("elyria");
                            yield return end;
                            Debug.Log($"ReloadMs {i} {(Time.realtimeSinceStartupAsDouble-begin)*1000:F3}");
                            for(int k=0;k<90;k++) yield return null;
                            shifts=view.Eye.Origin.ShiftCount;
                            break;
                    }
                    FrameTimingManager.CaptureFrameTimings();
                    yield return end;
                    if(view.elyria.Style!=TerrainStyle.R2Balanced) throw new InvalidOperationException("Terrain preset");
                    if(stage=="Terrain") check.Check(view.elyria.Chunks,view.elyria.Scheduler,i%120==0);
                    var scheduler=view.elyria.Scheduler;
                    int now=view.Eye.Origin.ShiftCount;
                    bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                    samples[i]=new Row{ms=Time.unscaledDeltaTime*1000d,cpu=ok?timing[0].cpuFrameTime:0,
                        gpu=ok?timing[0].gpuFrameTime:0,alloc=gc.Valid?gc.LastValue:-1,
                        managed=Memory.GetMonoUsedSizeLong(),total=Memory.GetTotalAllocatedMemoryLong(),
                        gfx=gfx.Valid?gfx.LastValue:-1,rt=view.Atmosphere?.BufferBytes??0,
                        active=view.elyria.Chunks?.Count??0,shift=now-shifts,switched=view.Switched?1:0,
                        rate=view.Clock.Rate,gc=GC.CollectionCount(0),build=view.Atmosphere!=null && view.Atmosphere.PreparedAt.Equals(view.Snapshot.Instant)?view.Atmosphere.LastBuildMs:0,
                        split=scheduler?.Splits??0,merge=scheduler?.Merges??0};
                    shifts=now;
                    if(stage=="Reload" || stage=="Stress" && i%200==199 || stage=="Terrain" && i%600==599)
                        Census(counts,stage+i);
                }
                for(int i=0;i<n;i++)
                {
                    var r=samples[i];
                    log.WriteLine(FormattableString.Invariant($"{stage},{r.ms:F4},{r.cpu:F4},{r.gpu:F4},{r.alloc},{r.managed},{r.total},{r.gfx},{r.rt},{r.active},{r.shift},{r.switched},{r.rate},{r.gc},{r.build:F4},{r.split},{r.merge}"));
                }
                log.Flush();
                Census(counts,stage);
                Debug.Log($"Integration {stage} {n}");
            }
        }
    }
}
#endif

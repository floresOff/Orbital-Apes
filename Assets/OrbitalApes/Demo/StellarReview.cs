#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    // Review-only camera choreography. No alternate ephemeris or render path.
    public sealed partial class AurelisView
    {
        internal void Clean(bool clean)=>hide=clean;
        internal void GroundCamera(float heading,float tilt) { yaw=heading; pitch=tilt; }
    }

    public sealed class StellarReview : MonoBehaviour
    {
        static readonly bool Film=Array.IndexOf(Environment.GetCommandLineArgs(),"-oaSkyFilm")>=0;
        static readonly bool Gallery=Array.IndexOf(Environment.GetCommandLineArgs(),"-oaGallery")>=0;
        static readonly string[] Worlds={"ignis","vespera","elyria","rubis","titanor","kronos","nerea","nox"};

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Gallery || Film || Array.IndexOf(Environment.GetCommandLineArgs(),"-oaStellar")>=0)
                new GameObject("Stellar capture").AddComponent<StellarReview>();
        }

        AurelisView view;
        int earth;
        readonly WaitForEndOfFrame end=new();
        readonly FrameTiming[] timing=new FrameTiming[1];
        StreamWriter metrics;
        ProfilerRecorder gc;

        IEnumerator Start()
        {
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=Film?60:-1;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            earth=view.Catalogue.Index("elyria");
            yield return null;
            if(Gallery){yield return ReviewWorlds(); Application.Quit(); yield break;}
            if (Film)
            {
                yield return Route();
                Application.Quit();
                yield break;
            }
            Debug.Log($"StellarRenderer hardware {SystemInfo.processorType}, {SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}, timing {FrameTimingManager.IsFeatureEnabled()}");
            metrics=new StreamWriter("Timing.csv");
            metrics.WriteLine("quality,pose,frame,ms,cpuFrameMs,mainMs,gpuMs,gcBytes,unityBytes,shadowCasters,diskPx,visibility,glare");
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            foreach(var q in new[]{SpaceQuality.High,SpaceQuality.Ultra,SpaceQuality.Performance})
            {
                view.SetSpaceQuality(q);
                view.Clock.SetRate(0);
                view.Clock.Seek(default);
                yield return null;
                yield return Poses(q.ToString());
                view.Map(ObservatoryMode.System);
                view.Chart.Aim(20,45);
                yield return Measure("System");
                Pose("aurelis",3.42,50,18);
                yield return Measure("Star");
                var star=view.transform.Find("Aurelis • projected space/Аурелис");
                var frame=view.Snapshot;
                long bytes=GC.GetAllocatedBytesForCurrentThread();
                for(int pass=0;pass<512;pass++) view.Star.Update(frame,view.Eye.Global,star,0,true);
                bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
                Debug.Log($"StellarRenderer {q} update 512 calls allocated {bytes} B");
                Pose("aurelis",1.24,50,18);
                yield return Measure("Close");
                Pose("elyria",4.65,57,18);
                yield return Measure("Elyria");
                view.Approach(0);
                yield return Measure("Transition",0,680);
                view.Clock.SetRate(1000000);
                yield return Measure("Warp");
                view.Clock.SetRate(0);
                view.Clock.Seek(default);
                view.Surface(0,1);
                yield return null;
                view.GoToEvent(0);
                view.Clock.Jump(1200);
                view.GroundCamera(26,-20);
                view.Clean(true);
                yield return Capture(q+"Terrain",370);
                Debug.Log($"StellarRenderer shadows {view.ShadowCasters}, altitude {math.degrees(view.Sky.Sun.Altitude)}");
                yield return Measure("Terrain");
                if (q==SpaceQuality.High)
                {
                    view.TerrainShadows=false;
                    yield return Capture("NoShadow",4);
                    view.TerrainShadows=true;
                }
                view.Clean(false);
            }
            gc.Dispose();
            metrics.Dispose();
            view.SetSpaceQuality(SpaceQuality.High);
            view.Clock.Seek(default);
            yield return null;
            view.Map(ObservatoryMode.System);
            view.Chart.Aim(20,45);
            yield return Capture("System");
            view.Clean(true);
            foreach(string id in Worlds)
            {
                Face(id, angle:42);
                yield return Capture(id,320);
            }
            Pose("aurelis",1.24,50,18);
            yield return Capture("Close");
            Face("elyria",95);
            yield return Capture("Dusk");
            Face("elyria",168);
            yield return Capture("Night");
            foreach(float a in new[]{1.85f,1f,0f})
            {
                Cover(a);
                yield return Capture(a==0?"Hidden":a==1?"Partial":"Clear");
                Debug.Log($"StellarRenderer offset {a} fraction {view.Star.Observer.Visibility} glare {view.Star.Glare}");
            }
            Debug.Log("StellarRenderer complete");
            Application.Quit();
        }

        // Use the normal camera and snapshot, with a fixed exposure warmup.
        // Capture is separate from the timing window.
        IEnumerator ReviewWorlds()
        {
            bool tour=Array.IndexOf(Environment.GetCommandLineArgs(),"-tour")>=0;
            int frame=0;
            view.SetSpaceQuality(SpaceQuality.High);
            view.Clean(true);
            using var log=new StreamWriter("Worlds.csv");
            metrics=log;
            log.WriteLine("quality,pose,frame,ms,cpuFrameMs,mainMs,gpuMs,gcBytes,unityBytes,shadowCasters,diskPx,visibility,glare");
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            if(tour)Time.captureFramerate=24;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cleanSky")>=0)
                view.Chart.Layers&=~ChartLayers.Orbits;
            foreach(string id in new[]{"ignis","vespera","rubis","phobris","selena","titanor",
                "pyros","cryona","kronos","entar","mira","nerea","nox"}){
                Face(id,tour?21:42);
                for(int j=0;j<175;j++)yield return null;
                if(tour){
                    for(int i=0;i<120;i++){
                        float t=Mathf.SmoothStep(0,1,i/119f);
                        Face(id,21+48*t,9+10*t);
                        yield return null;
                        yield return Capture((frame++).ToString("D5"),0);
                    }
                }else{
                    yield return Measure(id,45,150);
                    yield return Capture(id,1);
                }
            }
            gc.Dispose();
            Debug.Log("World gallery complete");
        }

        void Face(string id,float angle,float pitch=14)
        {
            var axis=view.Snapshot[id].Position-view.Snapshot[0].Position;
            float yaw=Quaternion.LookRotation((Vector3)(float3)axis).eulerAngles.y;
            Pose(id,3.8,yaw+angle,pitch);
        }

        void Cover(float offset)
        {
            var world=view.Snapshot[earth];
            var axis=math.normalize(view.Snapshot[0].Position-world.Position);
            var side=math.normalize(math.cross(axis,new double3(0,1,0)));
            if (view.IsMap) view.Free();
            view.Eye.Global=world.Position+world.Body.Radius*(side*offset-axis*6.2);
            view.transform.rotation=Quaternion.LookRotation((Vector3)(float3)axis)*Quaternion.Euler(3,-9,0);
        }

        struct Row
        {
            public double ms,cpu,main,gpu,visibility;
            public long gc,mem;
            public int casters;
            public float size,glare;
        }

        IEnumerator Measure(string label,int warm=85,int count=260)
        {
            var rows=new Row[count];
            for(int i=0;i<warm;i++) yield return null;
            for(int i=0;i<count;i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return end;
                bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                rows[i]=new Row{ms=Time.unscaledDeltaTime*1000d,cpu=ok?timing[0].cpuFrameTime:0,
                    main=ok?timing[0].cpuMainThreadFrameTime:0,gpu=ok?timing[0].gpuFrameTime:0,
                    gc=gc.Valid?gc.LastValue:-1,mem=Profiler.GetTotalAllocatedMemoryLong(),casters=view.ShadowCasters,
                    size=view.Star.RadiusPixels,visibility=view.Star.Observer.Visibility,glare=view.Star.Glare};
            }
            for(int i=0;i<count;i++)
            {
                var r=rows[i];
                metrics.WriteLine(FormattableString.Invariant($"{view.Star.Quality},{label},{i},{r.ms:F4},{r.cpu:F4},{r.main:F4},{r.gpu:F4},{r.gc},{r.mem},{r.casters},{r.size:F2},{r.visibility:F5},{r.glare:F4}"));
            }
            metrics.Flush();
        }
        // Real-time sweep. Capture externally from the live Player client rectangle.
        IEnumerator Sweep(float seconds,Action<float> pose)
        {
            double begin=Time.realtimeSinceStartupAsDouble;
            while(true)
            {
                float t=Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble-begin)/seconds);
                pose(Mathf.SmoothStep(0,1,t));
                if (t>=1) break;
                yield return null;
            }
        }

        IEnumerator Route()
        {
            view.Map(ObservatoryMode.System);
            view.Chart.Aim(20,45);
            File.WriteAllText("Ready.txt","Windows Player");
            yield return new WaitForSecondsRealtime(3);
            view.SelectBody(0);
            yield return new WaitForSecondsRealtime(1.7f);
            view.ClosePopups();
            double start=view.Chart.Range;
            view.Clock.SetRate(1);
            yield return Sweep(8,t=>
            {
                double d=math.exp(math.lerp(math.log(start),math.log(view.Catalogue[0].Radius*3.1),t));
                view.Chart.Fly(view.Snapshot,0,d,false);
                view.Chart.Aim(20+30*t,45-27*t);
            });
            view.Clean(true);
            yield return Sweep(7,t=>Pose("aurelis",3.1-1.72*t,50+34*t,18-12*t));
            yield return Sweep(4,t=>Pose("aurelis",1.38+2*t,84+17*t,6+7*t));
            view.Clean(false);
            yield return Sweep(6,t=>view.Chart.Fly(view.Snapshot,0,
                math.exp(math.lerp(math.log(view.Catalogue[0].Radius*3.38),math.log(start),t)),false));
            view.Clean(true);
            view.Clock.Seek(default);
            view.Clock.SetRate(1000);
            yield return Sweep(14,t=>Face("elyria",5+170*t,12));
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            yield return Sweep(3,t=>Cover(1.75f-.75f*t));
            yield return Sweep(3,t=>Cover(1-t));
            yield return Sweep(3,t=>Cover(-t));
            yield return Sweep(3,t=>Cover(-1-.75f*t));
            view.Clock.SetRate(50);
            foreach(string id in Worlds)
            {
                Face(id,24);
                yield return Sweep(3.3f,t=>Face(id,24+38*t,14-6*t));
            }
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            foreach(string id in new[]{"aurelis","elyria","titanor"})
                foreach(var q in new[]{SpaceQuality.Performance,SpaceQuality.High,SpaceQuality.Ultra})
                {
                    view.SetSpaceQuality(q);
                    if (id=="aurelis") Pose(id,3.42,50,18);
                    if (id=="elyria") Pose(id,4.65,57,18);
                    if (id=="titanor") Pose(id,3.84,292,20);
                    yield return new WaitForSecondsRealtime(1.6f);
                }
            File.WriteAllText("Done.txt","Completed");
            yield return new WaitForSecondsRealtime(2);
        }

        void Pose(string id,double radii,float yaw,float pitch)
        {
            int target=view.Catalogue.Index(id);
            view.Approach(target,false,false);
            view.Chart.Fly(view.Snapshot,target,view.Catalogue[target].Radius*radii,false);
            view.Chart.Aim(yaw,pitch);
        }

        IEnumerator Poses(string tag)
        {
            Pose("aurelis",3.42,50,18);
            yield return Capture(tag+"Star");
            Pose("elyria",4.65,57,18);
            yield return Capture(tag+"Elyria");
            Pose("titanor",3.84,292,20);
            yield return Capture(tag+"Titanor");
        }

        IEnumerator Capture(string label,int warm=110)
        {
            if(warm>4) yield return new WaitForSecondsRealtime(1.25f);
            for(int i=0;i<warm;i++) yield return null;
            yield return end;
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(label+".jpg",frame.EncodeToJPG(95));
            Destroy(frame);
        }
    }
}
#endif

#if (OA_ATLAS_BENCH || OA_DETAIL_BENCH) && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using OrbitalApes.Planets;

namespace OrbitalApes.Demo
{
    // Only the explicit review build runs this sequence. Capture and CPU microtest
    // are outside the measured frame ranges.
    [DefaultExecutionOrder(800)]
    public sealed partial class AtlasBench : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.runInBackground=true;
            FindAnyObjectByType<ElyriaCamera>().gameObject.AddComponent<AtlasBench>();
        }

        [Serializable] class Row
        {
            public string model, view;
            public int frames, splits, merges, peakLevel;
            public double fps, p50, p95, p99, max, chunks, triangles, draws, gcBytes, meshMiB;
            public double generationMean, generationMax, uploadMean, uploadMax;
        }

        [Serializable] class Report
        {
            public string cpu, gpu, api, unity, digest;
            public int width, height, memoryMiB;
            public double sampleNs, checksum;
            public long sampleAlloc;
            public Row[] runs=new Row[14];
        }

        readonly DrawMetrics draws=new();
        ProfilerRecorder gc;
        readonly string[] views={"Space","Orbit","10 km","1 km","100 m","10 m","Transit"};
        readonly double[] heights={2000000,100000,10000,1000,100,10};
        readonly double[] durations=new double[6000];
        readonly Report report=new();
        ElyriaCamera rig;
        AtlasGuide guide;
        SurfaceDiagnostics hud;
        string folder;
        Camera survey;
        RenderTexture target;
        Texture2D pixel;
        RenderPipeline.StandardRequest request;
        int frames;
        Row row;

        void Observe(int i, int frame)
        {
            if (i==6)
            {
                double t=frame/150d;
                int leg=(int)t;
                var a=PlanetAtlas.Direction(-115,5);
                var b=PlanetAtlas.Direction(85,-15);
                var v=Vector3.Slerp((Vector3)(Unity.Mathematics.float3)a,(Vector3)(Unity.Mathematics.float3)b,
                    (float)(leg%2==0?t-leg:1-t+leg));
                rig.Visit(Unity.Mathematics.math.normalize((Unity.Mathematics.double3)(Unity.Mathematics.float3)v),180000,"Transit");
            }
            else rig.Visit(PlanetAtlas.Direction(-96.02051,4.96582),heights[i],views[i],i<2?90:35);
        }

        void LateUpdate()
        {
            if (target)
            {
                RenderPipeline.SubmitRenderRequest(survey,request);
                var prior=RenderTexture.active;
                RenderTexture.active=target;
                pixel.ReadPixels(new Rect(640,360,1,1),0,0,false);
                RenderTexture.active=prior;
            }
            if (row==null) return;
            var lod=rig.planet.Scheduler;
#if OA_DETAIL_BENCH
            TrackCommit(lod);
#endif
            var m=rig.planet.Chunks;
            durations[frames++]=Time.unscaledDeltaTime*1000d;
            row.chunks+=m.Count;
            row.triangles+=m.Triangles;
            row.draws+=draws.Count;
            row.gcBytes+=gc.Valid ? gc.LastValue : -1;
            row.generationMean+=lod.GenerationMs;
            row.uploadMean+=lod.UploadMs;
            row.generationMax=Math.Max(row.generationMax,lod.GenerationMs);
            row.uploadMax=Math.Max(row.uploadMax,lod.UploadMs);
            row.peakLevel=Math.Max(row.peakLevel,lod.MaxLevel);
        }

        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Results"));
            Directory.CreateDirectory(folder);
            rig=GetComponent<ElyriaCamera>();
            hud=GetComponent<SurfaceDiagnostics>();
            hud.Hidden=true;
            yield return null;
            guide=GetComponent<AtlasGuide>();
#if OA_ATLAS_BENCH
            rig.planet.SetDetail(DetailMode.Canonical,1);
#endif
            var atlas=rig.planet.Atlas;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            report.cpu=SystemInfo.processorType;
            report.gpu=SystemInfo.graphicsDeviceName;
            report.api=SystemInfo.graphicsDeviceVersion;
            report.memoryMiB=SystemInfo.systemMemorySize;
            report.unity=Application.unityVersion;
            report.digest=atlas.checksum;
            survey=rig.GetComponent<Camera>();
            survey.enabled=false;
            target=new RenderTexture(1280,720,24);
            target.Create();
            request=new RenderPipeline.StandardRequest {destination=target};
            pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
            report.width=target.width;
            report.height=target.height;
            draws.Start();
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
#if OA_GEOM_REVIEW
            yield return Review();
#elif OA_DETAIL_BENCH
            yield return DetailRun();
#else
            for (int model=0;model<2;model++)
            {
                rig.planet.SetAtlas(model==0?null:atlas);
                rig.planet.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
                hud.SetMode(model==0?1:3);
                hud.SetOverlay(false,false);
                var lod=rig.planet.Scheduler;
                for (int i=0;i<views.Length;i++)
                {
                    Observe(i,0);
                    for (int warm=0;warm<200;warm++) yield return null;
                    frames=0;
                    row=new Row { model=model==0?"Sphere":"Atlas", view=views[i] };
                    int splits=lod.Splits, merges=lod.Merges;
                    while (frames<(i==6?900:300))
                    {
                        if (i==6) Observe(i,frames);
                        yield return null;
                    }
                    report.runs[7*model+i]=Finish(splits,merges);
                }
            }

            var dirs=new Unity.Mathematics.double3[4096];
            for (int i=0;i<dirs.Length;i++) dirs[i]=PlanetAtlas.Direction((i*137)%360-180,(i*71)%178-89);
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            long memory=GC.GetAllocatedBytesForCurrentThread();
            for (int i=0;i<262144;i++)
                report.checksum+=atlas.Sample(dirs[i%dirs.Length],1200000,out var normal)+normal.y;
            report.sampleAlloc=GC.GetAllocatedBytesForCurrentThread()-memory;
            report.sampleNs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e9/System.Diagnostics.Stopwatch.Frequency/262144;
            File.WriteAllText(Path.Combine(folder,"Player.json"),JsonUtility.ToJson(report,true));
            for (int i=0;i<14;i++)
            {
                if (i<7) guide.Show(i);
                else if (i==7) rig.Visit(PlanetAtlas.Direction(82,14.4),18000,"Ridge",16);
                else if (i==8) guide.Show(0);
                else if (i==12) rig.Visit(PlanetAtlas.Direction(-96,3.765),100,"Coast",9);
                else if (i==13) rig.Visit(PlanetAtlas.Direction(82,14.4),10,"Ground",7);
                hud.SetMode(i<8?3:i==8?7:i==9?5:i==10?8:i==11?2:3);
                for (int j=0;j<200;j++) yield return null;
                var prior=RenderTexture.active;
                RenderTexture.active=target;
                var capture=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                capture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                RenderTexture.active=prior;
                File.WriteAllBytes(Path.Combine(folder,$"View{i:00}.jpg"),capture.EncodeToJPG(93));
                Destroy(capture);
            }
#endif
            Application.Quit();
        }

        Row Finish(int splits,int merges)
        {
            var lod=rig.planet.Scheduler;
            var result=row;
            row=null;
            result.frames=frames;
            result.splits=lod.Splits-splits;
            result.merges=lod.Merges-merges;
            Array.Sort(durations,0,frames);
            for (int j=0;j<frames;j++) result.fps+=durations[j];
            result.fps=frames*1000/result.fps;
            result.p50=durations[(frames-1)/2];
            result.p95=durations[(frames*95-1)/100];
            result.p99=durations[(frames*99-1)/100];
            result.max=durations[frames-1];
            result.chunks/=frames;
            result.triangles/=frames;
            result.draws/=frames;
            result.gcBytes/=frames;
            result.generationMean/=frames;
            result.uploadMean/=frames;
            foreach (var chunk in rig.planet.Chunks.Active)
                result.meshMiB+=Profiler.GetRuntimeMemorySizeLong(chunk.Mesh)/1048576d;
            return result;
        }

        void OnDestroy()
        {
            if (target) { target.Release(); Destroy(target); }
            if (pixel) Destroy(pixel);
            gc.Dispose();
            draws.Dispose();
        }
    }
}
#endif

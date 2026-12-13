#if UNITY_EDITOR || OA_LOD_BENCH || OA_R1_STRESS
using System;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using OrbitalApes.Planets;

namespace OrbitalApes.Demo
{
    // Opt-in reproduction harness. Excluded from ordinary Players.
    [DefaultExecutionOrder(700)]
    public sealed class LODFlightBench : MonoBehaviour
    {
        [Serializable]
        class Distribution
        {
            public double mean, p50, p95, p99, max;
            public Distribution(double[] values, int n)
            {
                Array.Sort(values,0,n);
                for (int i=0;i<n;i++) mean += values[i]/n;
                p50 = values[(n-1)/2];
                p95 = values[(int)Math.Ceiling(n*.95)-1];
                p99 = values[(int)Math.Ceiling(n*.99)-1];
                max = values[n-1];
            }
        }

        [Serializable]
        class Row
        {
            public string scenario;
            public int frames, splits, merges, cancelled, timeouts, maxLevel;
            public long meshBytes;
            public Distribution frameMs, selectMs, generateMs, uploadMs, active, visible, pending,
                staged, draws, gcBytes, geometryMiB, allocatedMiB, recoveryMs, recoveryFrames;
        }

        [Serializable]
        class Report
        {
            public string unity, device, gpu, api, driver;
            public int width, height, ram;
            public bool editor;
            public int submissions;
            public string centreRGB, cornerRGB;
            public LODSettings settings;
            public Row[] rows = new Row[7];
        }

        const int Capacity = 32768;
        readonly double[][] values = new double[12][];
        readonly double[] recovery = new double[100], latency = new double[100];
        readonly Report report = new();
        readonly DrawMetrics draws = new();
        ProfilerRecorder gc;
        ElyriaCamera rig;
        ChunkScheduler lod;
        SurfaceDiagnostics hud;
        int scenario = -1, frame, idle, moves, ticks, skip, maxLevel, splits, merges, cancelled, timeouts;
        double clock;
        Camera survey;
        RenderTexture target;
        Texture2D pixel;
        RenderPipeline.StandardRequest request;

#if OA_LOD_BENCH && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.runInBackground = true;
            Begin();
        }
#endif
        public static void Begin()
        {
            var r = FindAnyObjectByType<ElyriaCamera>();
            if (!r.GetComponent<LODFlightBench>()) r.gameObject.AddComponent<LODFlightBench>();
        }

        void Start()
        {
            rig = GetComponent<ElyriaCamera>();
            hud = GetComponent<SurfaceDiagnostics>();
            hud.enabled = false;
            rig.planet.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
            lod = rig.planet.Scheduler;
            for (int i=0;i<values.Length;i++) values[i] = new double[Capacity];
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            draws.Start();
            report.unity = Application.unityVersion;
            report.device = SystemInfo.processorType;
            report.gpu = SystemInfo.graphicsDeviceName;
            report.api = SystemInfo.graphicsDeviceType.ToString();
            report.driver = SystemInfo.graphicsDeviceVersion;
            report.editor = Application.isEditor;
            report.ram = SystemInfo.systemMemorySize;
            report.settings = lod.Settings;
            if (!Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-windowBench") < 0)
            {
                survey = rig.GetComponent<Camera>();
                survey.enabled = false;
                target = new RenderTexture(1920,1080,24);
                target.Create();
                request = new RenderPipeline.StandardRequest {destination=target};
                pixel = new Texture2D(1,1,TextureFormat.RGB24,false);
            }
            rig.FramePlanet();
        }

        void OnDestroy()
        {
            if (target) { target.Release(); Destroy(target); }
            if (pixel) Destroy(pixel);
            gc.Dispose();
            draws.Dispose();
        }

        // A hidden Player may skip presentation entirely. Request one URP frame and
        // synchronously read a pixel so the timing includes completed graphics work.
        void RenderOffscreen()
        {
            RenderPipeline.SubmitRenderRequest(survey,request);
            var prior = RenderTexture.active;
            RenderTexture.active = target;
            pixel.ReadPixels(new Rect(960,540,1,1),0,0,false);
            if (++report.submissions==100)
            {
                report.centreRGB = ColorUtility.ToHtmlStringRGB(pixel.GetPixel(0,0));
                pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);
                report.cornerRGB = ColorUtility.ToHtmlStringRGB(pixel.GetPixel(0,0));
            }
            RenderTexture.active = prior;
        }

        void Update()
        {
            if (skip > 0) return;
            switch (scenario)
            {
                case 1: rig.Survey(Math.Pow(10,6-5*Math.Min(frame/599d,1))); break;
                case 2: rig.Survey(Math.Pow(10,6-5*Math.Min(frame/29d,1))); break;
                case 3: rig.Survey(100,.003*frame/300); break;
                case 4: if (ticks==0) rig.Survey(10,Math.PI); break;
                case 5: if (ticks==0) rig.LowOrbit(); break;
                case 6:
                    if (ticks==0) rig.Survey((moves%4) switch {0=>1000,1=>10,2=>100000,_=>100});
                    break;
            }
        }

        void LateUpdate()
        {
            if (target) RenderOffscreen();
            if (scenario < 0)
            {
                if (++ticks >= 120) Next();
                return;
            }
            if (skip > 0) { skip--; return; }
            double ms = Time.unscaledDeltaTime*1000d;
            values[0][frame] = ms;
            values[1][frame] = lod.SelectionMs;
            values[2][frame] = lod.GenerationMs;
            values[3][frame] = lod.UploadMs;
            values[4][frame] = lod.Tree.Leaves;
            values[5][frame] = lod.Visible;
            values[6][frame] = lod.Pending;
            values[7][frame] = lod.Staged;
            values[8][frame] = draws.Count;
            values[9][frame] = gc.Valid ? gc.LastValue : -1;
            values[10][frame] = lod.GeometryMiB;
            values[11][frame] = Profiler.GetTotalAllocatedMemoryLong()/1048576d;
            frame++;
            maxLevel = Math.Max(maxLevel,lod.MaxLevel);
            ticks++;
            if (ticks > 1) clock += ms;
            idle = !lod.Busy && lod.Pending == 0 ? idle+1 : 0;
            if (scenario < 4)
            {
                int duration = scenario switch {0=>240,1=>600,2=>120,_=>300};
                if (frame == duration) Next();
            }
            else if (idle >= 5 || ticks >= 300)
            {
                if (idle < 5) timeouts++;
                recovery[moves] = clock;
                latency[moves] = ticks;
                moves++;
                clock = ticks = idle = 0;
                if (scenario != 6 || moves == 100) Next();
            }
        }

        void Next()
        {
            if (scenario >= 0)
            {
                Distribution D(int i) => new Distribution(values[i],frame);
                var row = new Row {
                    scenario = scenario switch {0=>"overview",1=>"descent",2=>"rapid",3=>"flyby",
                        4=>"antipode",5=>"orbit",_=>"100 changes"},
                    frames=frame,splits=lod.Splits-splits,merges=lod.Merges-merges,
                    cancelled=lod.Cancelled-cancelled,maxLevel=maxLevel,timeouts=timeouts,
                    frameMs=D(0),selectMs=D(1),generateMs=D(2),uploadMs=D(3),active=D(4),visible=D(5),
                    pending=D(6),staged=D(7),draws=D(8),gcBytes=D(9),geometryMiB=D(10),allocatedMiB=D(11)
                };
                if (moves>0)
                {
                    row.recoveryMs = new Distribution(recovery,moves);
                    row.recoveryFrames = new Distribution(latency,moves);
                }
                foreach (var c in rig.planet.Chunks.Active) row.meshBytes += Profiler.GetRuntimeMemorySizeLong(c.Mesh);
                report.rows[scenario] = row;
            }
            splits = lod.Splits;
            merges = lod.Merges;
            cancelled = lod.Cancelled;
            clock = ticks = frame = idle = moves = maxLevel = timeouts = 0;
            skip = 3;
            scenario++;
            if (scenario==2) { rig.Survey(1000000); skip=100; }
            if (scenario < report.rows.Length) return;
            report.width = Screen.width;
            report.height = Screen.height;
            string path = Application.isEditor ? "Temp/OA-PE-004/Editor.json" :
                Path.Combine(Application.dataPath,"..","Player.json");
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            enabled = false;
            hud.enabled = true;
            rig.FramePlanet();
            Destroy(this);
            if (!Application.isEditor) Application.Quit();
        }
    }
}
#endif

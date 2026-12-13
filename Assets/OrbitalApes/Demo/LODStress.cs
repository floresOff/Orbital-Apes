#if OA_R1_STRESS || UNITY_EDITOR
using System;
using System.IO;
using OrbitalApes.Planets;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Profiling.Memory;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    // Test build only. The binary trace stays in Build; Analyse.py produces the review tables.
    [DefaultExecutionOrder(700)]
    public sealed class LODStress : MonoBehaviour
    {
        static readonly int[] Heights = {100000,10000,1000,100,10};
        static bool Flag(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(),flag)>=0;
#if OA_R1_STRESS && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.runInBackground=true;
            if (Flag("-windowBench") || Flag("-textureBench")) LODFlightBench.Begin();
            else Begin();
        }
#endif
        public static void Begin() => FindAnyObjectByType<ElyriaCamera>().gameObject.AddComponent<LODStress>();

        readonly TreeAudit audit=new();
        readonly DrawMetrics draws=new();
        ProfilerRecorder gc;
        ElyriaCamera rig;
        ChunkScheduler lod;
        Camera survey;
        RenderTexture target;
        RenderPipeline.StandardRequest request;
        BinaryWriter trace;
        StreamWriter memory;
        string folder;
        int phase,cycle,stage,ticks,idle,frames,shifts,collections,limit,flips;
        int previousBuilds,previousShifts;
        bool snapshot,waiting,shift,finished;
        double3 centre;

        void Start()
        {
            rig=GetComponent<ElyriaCamera>();
            rig.enabled=false;
            GetComponent<SurfaceDiagnostics>().enabled=false;
            survey=GetComponent<Camera>();
            snapshot=Flag("-snapshots");
            var preset=Flag("-low") ? LODPreset.Low : Flag("-high") ? LODPreset.High : LODPreset.Balanced;
            limit=Application.isEditor || snapshot ? 3 : Flag("-long") ? 1000 : 20;
            folder=Application.isEditor ? "Temp/OA-PE-004/R1" : Path.Combine(Application.dataPath,"..",
                snapshot ? "Snapshots" : Flag("-long") ? "Long" : preset.ToString());
            Directory.CreateDirectory(folder);
            trace=new BinaryWriter(new BufferedStream(File.Create(Path.Combine(folder,"frames.bin")),65536));
            memory=new StreamWriter(Path.Combine(folder,"memory.csv"));
            memory.WriteLine("point,cycle,frame,usedMono,heapMono,allocated,reserved,graphics,active,staged,nativeMeshCount,meshBytes,collections");
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            draws.Start();
            if (!Application.isEditor)
            {
                survey.enabled=false;
                target=new RenderTexture(1920,1080,24);
                target.Create();
                request=new RenderPipeline.StandardRequest {destination=target};
            }
            rig.planet.SetAutomatic(LODSettings.Preset(preset));
            lod=rig.planet.Scheduler;
            rig.Body.Global=centre=new double3(1e12,-1e11,1e9);
            rig.FarView();
            collections=GC.CollectionCount(0);
            Sample("start");
        }

        void Sample(string point)
        {
            int count=0;
            long bytes=0;
            foreach(var m in Resources.FindObjectsOfTypeAll<Mesh>())
                if (m.name=="Surface patch") { count++; bytes+=Profiler.GetRuntimeMemorySizeLong(m); }
            int active=rig.planet.Chunks?.Count??0;
            memory.WriteLine(string.Join(",",point,cycle,frames,Profiler.GetMonoUsedSizeLong(),
                Profiler.GetMonoHeapSizeLong(),Profiler.GetTotalAllocatedMemoryLong(),
                Profiler.GetTotalReservedMemoryLong(),Profiler.GetAllocatedMemoryForGraphicsDriver(),
                active,lod.Staged,count,bytes,GC.CollectionCount(0)));
            memory.Flush();
            trace.Flush();
            if (point!="start" && count!=active+lod.Staged)
                throw new InvalidOperationException($"Unexpected native patch count at {point}: {count} vs {active}");
            if (!snapshot || (point!="near" && point!="released")) return;
            waiting=true;
            MemoryProfiler.TakeSnapshot(Path.GetFullPath(Path.Combine(folder,point+".snap")),
                (path,ok)=>{ Debug.Log("R1 snapshot "+point+" "+ok); waiting=false; },
                CaptureFlags.ManagedObjects|CaptureFlags.NativeObjects|CaptureFlags.NativeAllocations);
        }

        void Update()
        {
            if (waiting || finished) return;
            shift=false;
            if (phase==1 && ticks==0)
            {
                if (stage==5) rig.FarView();
                else rig.Survey(Heights[stage]);
            }
            if (phase==2 && ticks==0) rig.Survey(10);
            if (phase==3 && flips<1000)
            {
                rig.Antipode();
                flips++;
            }
            if (phase==4)
            {
                if (ticks==0) rig.Survey(Heights[stage]);
                if (idle>=3)
                {
                    previousShifts=rig.Space.ShiftCount;
                    previousBuilds=rig.planet.Chunks.Generations;
                    rig.ForceShift();
                    shift=true;
                }
            }
            if (phase==5 && ticks==0)
            {
                var q=Quaternion.Euler(23+stage*11,-51+stage*7,17-stage*6);
                rig.planet.transform.rotation=q;
                var dir=math.mul(ChunkManager.Rotation(q),math.normalize(new double3(
                    (stage&1)==0?-1:1,(stage&2)==0?-1:1,(stage&4)==0?-1:1)));
                rig.Eye.Global=centre+dir*(rig.planet.RadiusMetres+10);
                rig.transform.rotation=Quaternion.LookRotation((float3)(-dir),Vector3.up);
                rig.Space.Synchronize();
            }
            if (phase==6 && ticks==0) rig.FarView();
        }

        void Record()
        {
            int gcCount=GC.CollectionCount(0);
            trace.Write(phase);
            trace.Write(cycle);
            trace.Write(stage);
            trace.Write(lod.Tree.Leaves);
            trace.Write(lod.Pending);
            trace.Write(lod.Staged);
            trace.Write(lod.Uploads);
            trace.Write(lod.Splits);
            trace.Write(lod.Merges);
            trace.Write(lod.Cancelled);
            trace.Write(lod.MaxLevel);
            trace.Write(draws.Count);
            trace.Write(gcCount-collections);
            collections=gcCount;
            trace.Write(gc.Valid ? gc.LastValue : -1L);
            trace.Write(1000d*Time.unscaledDeltaTime);
            trace.Write(lod.SelectionMs);
            trace.Write(lod.GenerationMs);
            trace.Write(lod.MeshMs);
            trace.Write(lod.StitchMs);
            trace.Write(lod.ReleaseMs);
            trace.Write(lod.CancelMs);
            trace.Write(lod.UploadMs);
            trace.Write(lod.MaxRowMs);
            trace.Write(lod.MaxCreateMs);
            trace.Write(lod.MaxUploadMs);
            trace.Write(lod.CommitMs);
            trace.Write(lod.GeometryMiB);
        }

        void LateUpdate()
        {
            if (waiting || finished) return;
            try { Step(); }
            catch(Exception e)
            {
                Debug.LogException(e);
                Finish(false);
            }
        }

        void Next(int next,int index=0)
        {
            phase=next;
            stage=index;
            ticks=idle=0;
        }

        void Step()
        {
            ticks++;
            frames++;
            if (phase==7)
            {
                if (ticks==8) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
                if (ticks==16) Sample("released");
                if (ticks==20) Finish(true);
                return;
            }
            if (ticks>1500) throw new TimeoutException($"phase {phase}, cycle {cycle}, stage {stage}");
            if (!centre.Equals(rig.Body.Global)) throw new InvalidOperationException("Body moved");
            if (shift && (rig.Space.ShiftCount!=previousShifts+1 ||
                rig.planet.Chunks.Generations!=previousBuilds || lod.Busy || lod.Pending!=0))
                throw new InvalidOperationException("Shift changed settled topology");
            audit.Check(rig.planet.Chunks,lod,phase>=3 && ticks%25==0);
            if (target) RenderPipeline.SubmitRenderRequest(survey,request);
            Record();
            idle=!lod.Busy && lod.Pending==0 ? idle+1 : 0;
            if (phase==0 && ticks>=120 && idle>=3)
            {
                Sample("warm");
                Next(1);
            }
            else if (phase==1 && idle>=3)
            {
                if (stage<5) Next(1,stage+1);
                else
                {
                    if (lod.Tree.Leaves!=6) throw new InvalidOperationException("Did not return to roots");
                    cycle++;
                    if (cycle%50==0 || cycle==limit || cycle==1 || cycle==limit/2) Sample("far");
                    Next(cycle==limit ? 2 : 1);
                }
            }
            else if (phase==2 && idle>=3)
            {
                Sample("near");
                Next(3);
            }
            else if (phase==3 && flips==1000 && idle>=3)
            {
                Sample("antipodes");
                Next(4);
            }
            else if (phase==4 && shift && ++shifts%200==0)
            {
                Sample("shift"+stage);
                if (stage<4) Next(4,stage+1); else Next(5);
            }
            else if (phase==5 && idle>=3)
            {
                Sample("corner"+stage);
                if (stage<7) Next(5,stage+1); else Next(6);
            }
            else if (phase==6 && idle>=3)
            {
                Sample("end");
                rig.planet.enabled=false;
                Next(7);
            }
        }

        void Finish(bool pass)
        {
            finished=true;
            Debug.Log($"R1 pass={pass} phase={phase} stage={stage} frames={frames} cycles={cycle} flips={flips} shifts={shifts} maxBusy={audit.Longest}");
            if (!Application.isEditor) Application.Quit(pass?0:1);
            else Destroy(this);
        }

        void OnDestroy()
        {
            trace?.Dispose();
            memory?.Dispose();
            gc.Dispose();
            draws.Dispose();
            if (target) { target.Release(); Destroy(target); }
            if (Application.isEditor && rig)
            {
                rig.planet.enabled=true;
                rig.enabled=true;
                GetComponent<SurfaceDiagnostics>().enabled=true;
            }
        }
    }
}
#endif

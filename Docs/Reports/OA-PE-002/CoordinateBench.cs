using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using OrbitalApes.Coordinates;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CoordinateBench
{
    const int Samples = 101;
    const int FrameSamples = 120;
    static readonly double3 Base = new double3(1e12, -9e10, 4e11);
    static double checksum;

    static object Stats(string name, int count, int batch, double[] us, double[] bytes)
    {
        Array.Sort(us);
        Array.Sort(bytes);
        int p = (int)Math.Ceiling(us.Length * .95) - 1;
        double Median(double[] a) => (a[(a.Length-1)/2] + a[a.Length/2]) * .5;
        return new {name,count,batch,samples=us.Length,medianUs=Median(us),p95Us=us[p],
            medianBytes=Median(bytes),p95Bytes=bytes[p],maxBytes=bytes[bytes.Length-1]};
    }

    static object Measure(string name, int count, int batch, Action operation)
    {
        var times = new double[Samples];
        var bytes = new double[Samples];
        for (int i=0; i<32; i++) operation();
        GC.GetAllocatedBytesForCurrentThread();
        Stopwatch.GetTimestamp();
        for(int i=0;i<Samples;i++)
        {
            long b = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for(int j=0;j<batch;j++) operation();
            long end = Stopwatch.GetTimestamp();
            bytes[i] = (GC.GetAllocatedBytesForCurrentThread() - b) / (double)batch;
            times[i] = (end - start) * 1e6 / Stopwatch.Frequency / batch;
        }
        return Stats(name,count,batch,times,bytes);
    }

    static void MoveAll(UniversePosition[] roots, FloatingOrigin frame)
    {
        var delta = new double3(.0625, -.125, .03125);
        for(int i=0;i<roots.Length;i++) roots[i].Global += delta;
        frame.Synchronize();
    }

    static async Task<object> Frames(string name, UniversePosition[] roots, FloatingOrigin frame, bool moving)
    {
        var times = new double[FrameSamples];
        var bytes = new double[FrameSamples];
        for(int i=-24; i<FrameSamples; i++)
        {
            int f=Time.frameCount;
            long before = GC.GetAllocatedBytesForCurrentThread();
            if(moving) MoveAll(roots, frame);
            long after = GC.GetAllocatedBytesForCurrentThread();
            do { await Task.Yield(); } while (Time.frameCount == f);
            if(i<0) continue;
            times[i]=Time.unscaledDeltaTime*1e6;
            // Deliberately only the synchronous workload, not editor/await allocations.
            bytes[i]=after-before;
        }
        return Stats(name,roots.Length,1,times,bytes);
    }

    public static async Task<object> Run()
    {
        var cam = Object.FindAnyObjectByType<ElyriaCamera>();
        if(!Application.isPlaying || !cam) throw new InvalidOperationException("Run in Elyria Play Mode");
        var hud=cam.GetComponent<SurfaceDiagnostics>();
        bool prior=hud.enabled;
        hud.enabled=false;
        cam.FramePlanet();
        var rows = new List<object>();
        var frame=new GameObject("Measurement frame").AddComponent<FloatingOrigin>();
        frame.enabled=false;
        var objects=new List<UniversePosition>();
        try
        {
            frame.ShiftTo(Base);
            double3 sample = Base + new double3(126.47,-543.21,.17);
            rows.Add(Measure("global-local-global",1,10000,() =>
            {
                var point=RenderSpace.Global(RenderSpace.Local(sample,Base),Base);
                checksum += point.y - Base.y;
            }));
            bool flip=false;
            Action shift=()=> {flip=!flip;frame.ShiftTo(Base+new double3(flip ? 128 : -128,0,0));};
            rows.Add(Measure("shift",0,200,shift));
            foreach(int count in new[]{10,100,1000})
            {
                while(objects.Count<count)
                {
                    var anchor=new GameObject("Probe").AddComponent<UniversePosition>();
                    anchor.Bind(frame,Base+new double3(objects.Count*.625,7,-90));
                    objects.Add(anchor);
                }
                var array=objects.ToArray();
                int batch=1000/count;
                rows.Add(Measure("clean",count,batch,frame.Synchronize));
                rows.Add(Measure("moving",count,batch,()=>MoveAll(array,frame)));
                rows.Add(Measure("shift",count,batch,shift));
                rows.Add(await Frames("baseline-frame",array,frame,false));
                rows.Add(await Frames("moving-frame",array,frame,true));
            }
            return new {unity=Application.unityVersion, cpu=SystemInfo.processorType, gpu=SystemInfo.graphicsDeviceName,
                ram=SystemInfo.systemMemorySize,screen=new[]{Screen.width,Screen.height},scene=cam.gameObject.scene.path,
                vsync=QualitySettings.vSyncCount, fpsLimit=Application.targetFrameRate, checksum,rows};
        }
        finally
        {
            hud.enabled=prior;
            foreach(var o in objects) if(o) Object.Destroy(o.gameObject);
            Object.Destroy(frame.gameObject);
        }
    }
}

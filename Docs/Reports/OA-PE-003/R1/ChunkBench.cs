using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Profiling;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

public static class ChunkBench
{
    const int N = 31, Frames = 120;

    static async Task Wait(int frames = 1)
    {
        int f = Time.frameCount;
        while (Time.frameCount < f + frames) await Task.Yield();
    }

    static object Stats(double[] a)
    {
        Array.Sort(a);
        return new {p50 = (a[(a.Length-1)/2] + a[a.Length/2])*.5,
            p95 = a[(int)Math.Ceiling(.95*a.Length)-1], min = a[0], max = a[a.Length-1]};
    }

    static async Task<object> Measure(Action operation, Action before = null)
    {
        var times = new double[N];
        var bytes = new double[N];
        var idle = new double[N];
        using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        if (!gc.Valid) throw new InvalidOperationException("GC counter unavailable");
        for (int i = -3; i < N; i++)
        {
            if (before != null) { before(); await Wait(); }
            await Wait();
            int f = Time.frameCount;
            await Wait();
            long baseline = gc.LastValue;
            if (Time.frameCount != f + 1) { i--; continue; }
            f = Time.frameCount;
            long start = Stopwatch.GetTimestamp();
            operation();
            long end = Stopwatch.GetTimestamp();
            await Wait();
            if (Time.frameCount != f + 1) { i--; continue; }
            long allocated = gc.LastValue;
            if (i >= 0)
            {
                times[i] = (end - start) * 1000d / Stopwatch.Frequency;
                bytes[i] = allocated;
                idle[i] = baseline;
            }
        }
        return new {ms = Stats(times), frameAllocatedBytes = Stats(bytes), idleBytes = Stats(idle)};
    }

    static async Task<object> Steady(PlanetSurface p)
    {
        var calls = new double[Frames];
        var main = new double[Frames];
        var frame = new double[Frames];
        using var cpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
        await Wait(12);
        for (int i = 0; i < Frames; i++)
        {
            await Wait();
            calls[i] = UnityStats.drawCalls;
            main[i] = cpu.Valid ? cpu.LastValue * 1e-6 : -1;
            frame[i] = Time.unscaledDeltaTime * 1000d;
        }
        long meshBytes = 0;
        int vertices = 0;
        void Count(Mesh mesh)
        {
            meshBytes += Profiler.GetRuntimeMemorySizeLong(mesh);
            vertices += mesh.vertexCount;
        }
        if (p.Chunks == null) Count(p.GetComponent<MeshFilter>().sharedMesh);
        else foreach (var chunk in p.Chunks.Active) Count(chunk.Mesh);
        return new {meshBytes, vertices, triangles=p.TriangleCount, drawCalls=Stats(calls),
            mainMs=Stats(main), frameMs=Stats(frame), editorBytes=Profiler.GetTotalAllocatedMemoryLong()};
    }

    public static async Task<object> Run()
    {
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        var rig = Object.FindAnyObjectByType<ElyriaCamera>();
        var p = rig.planet;
        var hud = rig.GetComponent<SurfaceDiagnostics>();
        var rows = new List<object>();
        bool prior = hud.enabled;
        int originalLevel = p.Chunks.Level, originalCells = p.Chunks.Cells;
        try
        {
            hud.enabled = false;
            rig.FramePlanet();
            await Wait(10);
            for (int level = -1; level < 4; level++)
            {
                int cells = level < 0 ? p.CellsPerEdge : 64 >> level;
                void Full()
                {
                    if (level < 0) p.SetSingleMesh();
                    else p.SetChunks(level, cells);
                }
                Full();
                var create = await Measure(() => p.enabled = true, () => p.enabled = false);
                var rebuild = await Measure(Full);
                var m = p.Chunks;
                object one = null, add = null;
                if (m != null)
                {
                    var key = m.Selected;
                    add = await Measure(() => m.Create(key), () => m.Remove(key));
                    one = await Measure(() => m.Rebuild(key));
                    m.Diagnostics(0, false, false);
                }
                var steady = await Steady(p);
                var from = rig.Space.Origin;
                var to = from + new double3(32, -17, 7);
                var shifts = new double[101];
                for (int j = -5; j < shifts.Length; j++)
                {
                    long start = Stopwatch.GetTimestamp();
                    rig.Space.ShiftTo(to);
                    rig.Space.ShiftTo(from);
                    if (j >= 0) shifts[j] = (Stopwatch.GetTimestamp()-start)*500d/Stopwatch.Frequency;
                    await Wait();
                }
                var shiftMs = Stats(shifts);
                rows.Add(new {level, cells, chunks = m?.Count ?? 0, create, rebuild, add, one, steady, shiftMs});
            }
            return new {unity=Application.unityVersion, cpu=SystemInfo.processorType, gpu=SystemInfo.graphicsDeviceName,
                ram=SystemInfo.systemMemorySize,screen=new[]{Screen.width,Screen.height},scene=rig.gameObject.scene.path,
                vsync=QualitySettings.vSyncCount, fpsLimit=Application.targetFrameRate, samples=N, frames=Frames,rows};
        }
        finally
        {
            p.enabled = true;
            p.SetChunks(originalLevel, originalCells);
            hud.enabled = prior;
            hud.SetMode(0);
        }
    }
}

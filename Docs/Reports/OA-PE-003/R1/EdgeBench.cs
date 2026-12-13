using System;
using System.Collections.Generic;
using System.Diagnostics;
using OrbitalApes.Planets;
using Unity.Mathematics;

public static class EdgeBench
{
    const double Radius = 1200000;
    const int N = 101;
    static double3 checksum;

    static double3 Batch(ChunkKey key, int cells, int mode, int loops)
    {
        double tick = BoundarySampler.Tick(Radius);
        var patch = key.Patch;
        double3 sum = default;
        for (int repeat = 0; repeat < loops; repeat++)
        for (int edge = 0; edge < 4; edge++)
        for (int i = 0; i < cells; i++)
        {
            int x = edge == 0 ? i : edge == 1 ? cells : edge == 2 ? cells-i : 0;
            int y = edge == 0 ? 0 : edge == 1 ? i : edge == 2 ? cells : cells-i;
            if (mode == 0)
            {
                var old = patch.Direction64(x,y,cells) * Radius;
                var high = (float3)old;
                var low = (float3)(old - (double3)high);
                sum += (double3)high + (double3)low;
            }
            else
            {
                var cube = BoundarySampler.Cube(key,x,y,cells);
                var p = BoundarySampler.Direction(cube) * Radius;
                sum += mode == 1 ? p : BoundarySampler.Weld(cube,p,key.Side,cells,Radius,tick);
            }
        }
        return sum;
    }

    static object Measure(ChunkKey key, int n, int mode)
    {
        var times = new double[N];
        int loops = 1024 / (4*n);
        for (int i = -5; i < N; i++)
        {
            long start = Stopwatch.GetTimestamp();
            checksum += Batch(key,n,mode,loops);
            if (i >= 0) times[i] = (Stopwatch.GetTimestamp()-start)*1e9/Stopwatch.Frequency/1024;
        }
        Array.Sort(times);
        return new {p50=times[50],p95=times[95]};
    }

    public static object Run()
    {
        var rows = new List<object>();
        for(int level = 0; level < 4; level++)
        {
            var key = new ChunkKey(CubeFace.Back,level,0,0);
            int n = 64 >> level;
            rows.Add(new {level,n,before=Measure(key,n,0),canonical=Measure(key,n,1),weld=Measure(key,n,2)});
        }
        return new {samples=N,pointsPerBatch=1024,checksum=checksum.x,rows};
    }
}

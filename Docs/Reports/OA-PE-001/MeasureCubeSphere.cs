using UnityEngine;
using OrbitalApes.Planets;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;

public static class MeasureCubeSphere
{
    public static object Run()
    {
        var measurements = new List<object>();
        foreach (int cells in new[]{32,64,128})
        {
            var mesh = new Mesh();
            try
            {
                for (int i=0; i<5; i++) CubeSphere.Build(mesh, 1200000, cells);
                var ms = new double[30];
                var timer = new Stopwatch();
                for(int i=0; i<ms.Length; i++)
                {
                    timer.Restart();
                    CubeSphere.Build(mesh,1200000,cells);
                    timer.Stop();
                    ms[i] = timer.Elapsed.TotalMilliseconds;
                }
                var sorted=ms.OrderBy(v=>v).ToArray();
                measurements.Add(new {cells, vertices=mesh.vertexCount, triangles=mesh.GetIndexCount(0)/3,
                    medianMs=(sorted[14]+sorted[15])/2, p95Ms=sorted[28], totalMs=ms.Sum(), samplesMs=ms});
            }
            finally { Object.DestroyImmediate(mesh); }
        }
        return new {unity=Application.unityVersion, cpu=SystemInfo.processorType, gpu=SystemInfo.graphicsDeviceName,
            ramMB=SystemInfo.systemMemorySize, scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
            radiusMetres=1200000, warmups=5, measurements};
    }
}

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OrbitalApes.Planets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal int RecordGround(CommandBuffer cmd,RenderTexture rt,ProfilingSampler sample)
        {
            var planes=GeometryUtility.CalculateFrustumPlanes(lens);
            cmd.Clear();
            cmd.SetRenderTarget(rt);
            cmd.SetViewProjectionMatrices(lens.worldToCameraMatrix,GL.GetGPUProjectionMatrix(lens.projectionMatrix,true));
            cmd.SetGlobalVector("_WorldSpaceCameraPos",lens.transform.position);
            int draws=0;
            using(new ProfilingScope(cmd,sample))
            {
                cmd.ClearRenderTarget(true,true,Color.black);
                foreach(var leaf in elyria.Chunks.Active)
                {
                    var r=leaf.Renderer;
                    if(!r.enabled || !GeometryUtility.TestPlanesAABB(planes,r.bounds)) continue;
                    cmd.DrawRenderer(r,nearAtlas,0,0);
                    draws++;
                }
            }
            return draws;
        }
    }

    public sealed partial class SurfaceReview
    {
        struct Row
        {
            public float ms;
            public double gpu;
            public long allocated,gc,graphics,targets;
            public ulong textures;
        }
        // Independent profiling run. Never replay extra passes during frame timing.
        IEnumerator Bench()
        {
            Frame(0,2.1,60);
            for(int i=0;i<320;i++) yield return null;
            var library=Resources.Load<SurfaceLibrary>("ElyriaGround");
            using var log=new StreamWriter("frames.csv");
            using var passes=new StreamWriter("passes.csv");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var rt=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Render Textures Bytes");
            var timing=new FrameTiming[1];
            var rows=new Row[240];
            int variant=0;
            Debug.Log($"Surface benchmark {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, timing {FrameTimingManager.IsFeatureEnabled()}");
            File.WriteAllText("banks.csv","colourBytes,normalBytes,streamingTextures,nonStreamingTextures\n"+
                $"{Profiler.GetRuntimeMemorySizeLong(library.pigment)},{Profiler.GetRuntimeMemorySizeLong(library.structure)},{Texture.streamingTextureCount},{Texture.nonStreamingTextureCount}\n");
            log.WriteLine("tier,control,frame,ms,gpuMs,gcBytes,usedBytes,graphicsBytes,textureBytes,renderTextureBytes");

            foreach(int tier in new[]{0,1,2,3,2,2})
            {
                int control=tier==2?variant++:0;
                Shader.SetGlobalFloat("_GroundControl",control);
                view.ReviewGround(tier);
                for(int j=0;j<90;j++) yield return null;
                for(int i=0;i<rows.Length;i++)
                {
                    yield return null;
                    FrameTimingManager.CaptureFrameTimings();
                    rows[i]=new Row{ms=Time.unscaledDeltaTime*1000,
                        gpu=FrameTimingManager.GetLatestTimings(1,timing)>0?timing[0].gpuFrameTime:-1,
                        gc=gc.Valid?gc.LastValue:-1,allocated=Profiler.GetTotalAllocatedMemoryLong(),
                        graphics=Profiler.GetAllocatedMemoryForGraphicsDriver(),textures=Texture.currentTextureMemory,
                        targets=rt.Valid?rt.LastValue:-1};
                }
                for(int i=0;i<rows.Length;i++)
                {
                    var a=rows[i];
                    log.WriteLine($"{tier},{control},{i},{a.ms:R},{a.gpu:R},{a.gc},{a.allocated},{a.graphics},{a.textures},{a.targets}");
                }
                log.Flush();
            }
            variant=0;
            passes.WriteLine("tier,control,frame,draws,gpuMs,submitAndWaitMs");
            var buffer=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGBHalf);
            buffer.Create();
            var sampler=new ProfilingSampler("Surface redraw"){enableRecording=true};
            using var commands=new CommandBuffer();
            try
            {
                foreach(int tier in new[]{0,1,2,3,2,2})
                {
                    int control=tier==2?variant++:0;
                    view.ReviewGround(tier);
                    Shader.SetGlobalFloat("_GroundControl",control);
                    for(int i=-24;i<80;i++)
                    {
                        yield return null;
                        yield return end;
                        int draws=view.RecordGround(commands,buffer,sampler);
                        // Drain the queue first. The blocking 1px readback includes
                        // command submission and synchronization, not pure GPU time.
                        Sync(buffer);
                        long t=Watch.GetTimestamp();
                        Graphics.ExecuteCommandBuffer(commands);
                        Sync(buffer);
                        double elapsed=1000d*(Watch.GetTimestamp()-t)/Watch.Frequency;
                        if(i>=0) passes.WriteLine($"{tier},{control},{i},{draws},{sampler.gpuElapsedTime:R},{elapsed:R}");
                    }
                    passes.Flush();
                }
            }
            finally
            {
                Shader.SetGlobalFloat("_GroundControl",0);
                sampler.enableRecording=false;
                buffer.Release();
                Destroy(buffer);
            }
        }
        static void Sync(RenderTexture buffer)
        {
            var read=AsyncGPUReadback.Request(buffer,0,0,1,0,1,0,1);
            read.WaitForCompletion();
            if(read.hasError) throw new InvalidOperationException("GPU readback failed");
        }
    }
}
#endif

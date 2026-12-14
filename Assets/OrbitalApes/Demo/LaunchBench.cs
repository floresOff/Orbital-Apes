#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class LaunchReview
    {
        void Components()
        {
            using var log=new StreamWriter("kernels.csv");
            log.WriteLine("case,n,rep,us_per_batch,alloc_B,digest");
            var s=Ship;
            var state=s.AirState;
            var gas=s.Loads.Air;
            var v=state.Velocity+state.Axes.c2*180;
            var e=s.Engine;
            var m=s.Motor;m.Spool=.75;
            var b=new Burn(e,m,s.Orders,state.Axes.c0,1,.02);
            var mass=m.Mass;
            var body=view.Snapshot["elyria"].Body;
            void Measure(string name,int size,int loops,Func<double,double> sample)
            {
                for(int rep=-1;rep<5;rep++)
                {
                    double digest=0;
                    long bytes=GC.GetAllocatedBytesForCurrentThread();
                    long t=Watch.GetTimestamp();
                    for(int i=0;i<loops;i++) digest+=sample((i%100)*.0001);
                    double micros=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency/loops;
                    long delta=GC.GetAllocatedBytesForCurrentThread()-bytes;
                    if(rep>=0) log.WriteLine($"{name},{size},{rep},{micros:R},{delta},{digest:R}");
                }
            }
            Measure("thrust",1,10000,d=>e.Thrust(94000+d,.75));
            Measure("flow",1,10000,d=>b.At(d).Fuel);
            Measure("mass",1,10000,d=>new MassProperties(13000+d).Side);
            Measure("control",1,10000,d=>new Steering(state,mass,b,410000+d).Torque.y);
            Measure("aero",1,10000,d=>new AirLoads(gas,s.Aircraft,v+d,state.Axes,state.Spin,default,mass.Centre).Force.x);
            foreach(int count in new[]{1,10,100})
            {
                var group=new AirNode[count];
                for(int k=0;k<count;k++) group[k]=state.WithMotion(new Cartesian(state.Position+state.Axes.c0*k,v));
                Measure("RK4",count,Math.Max(20,2000/count),d=>
                {
                    double sum=0;
                    for(int k=0;k<group.Length;k++) sum+=group[k].Integrate(body,default,.01+d,s.Aircraft,mass.Mass,b).Velocity.x;
                    return sum;
                });
            }
        }

        IEnumerator Study()
        {
            File.WriteAllText("device.txt",$"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}");
            Components();
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var log=new StreamWriter("frames.csv");
            log.WriteLine("run,index,t,phase,map,dt_ms,cpu_ms,gpu_ms,step_us,projection_ms,ui_us,gc_B,total_B,deck_ms");
            var timing=new FrameTiming[1];
            var rows=new (float dt,double cpu,double gpu,double us,double proj,double ui,long bytes,long mem,LaunchPhase phase,bool map,double t)[910];
            foreach(string run in new[]{"full","noFX","stand"})
            {
                yield return ResetLab();
                view.NoJet=run=="noFX";
                if(run=="stand")
                {
                    var o=Ship.Orders;o.Ignition=o.Clamp=true;
                    Ship.Command(view.Snapshot,o);
                }
                else view.AutoLaunch();
                view.Clock.SetRate(0);
                Seek(0);
                int count=run=="full"?910:200;
                double t=0;
                for(int n=0;n<count;n++)
                {
                    t+=n<200?.05:n<810?.5:.2;
                    if(n==741) view.CentreTrial();
                    if(n==823) view.WatchProbe();
                    Seek(t);
                    yield return null;yield return end;
                    Check(t);
                    FrameTimingManager.CaptureFrameTimings();
                    bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                    rows[n]=(Time.unscaledDeltaTime*1000,ok?timing[0].cpuFrameTime:-1,ok?timing[0].gpuFrameTime:-1,
                        view.IntegrationUs,view.ProjectionMs,view.UiUs,gc.Valid?gc.LastValue:-1,
                        Profiler.GetTotalAllocatedMemoryLong(),Ship.Motor.Phase,view.IsMap,t);
                }
                if(run=="full" && !Ship.CanDrift) throw new Exception("Perf flight incomplete");
                for(int i=0;i<count;i++)
                {
                    var r=rows[i];
                    log.WriteLine($"{run},{i},{r.t:F2},{r.phase},{r.map},{r.dt:R},{r.cpu:R},{r.gpu:R},{r.us:R},{r.proj:R},{r.ui:R},{r.bytes},{r.mem},{view.DeckSetupMs:R}");
                }
                log.Flush();
            }
        }
    }
}
#endif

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
    public sealed partial class AirReview
    {
        void Kernels()
        {
            using var log=new StreamWriter("kernels.csv");
            log.WriteLine("name,run,ns,B,check");
            var body=view.Snapshot["elyria"].Body;
            var p=new double3(body.Radius+4000,0,0);
            var v=new double3(-30,40,1200);
            var m=new Airframe(AirShape.Wing,10,.5,500);
            var layer=HeatLayer.For(Skin.Metal);
            var x=new AirNode(p,v,double3x3.identity,default,ThermalState.Initial);
            var gas=PhysicalAir.Relative(body,p,default);
            void Measure(string name,Func<double,double> fun)
            {
                const int N=12000;
                for(int rep=-1;rep<5;rep++)
                {
                    double total=0;
                    long bytes=GC.GetAllocatedBytesForCurrentThread();
                    long t=Watch.GetTimestamp();
                    for(int i=0;i<N;i++) total+=fun(i*.00001);
                    double ns=(Watch.GetTimestamp()-t)*1e9/Watch.Frequency/N;
                    long alloc=GC.GetAllocatedBytesForCurrentThread()-bytes;
                    if(rep>=0) log.WriteLine($"{name},{rep},{ns:R},{alloc},{total:R}");
                }
            }
            Measure("sample",d=>PhysicalAir.Relative(body,p+d,default).Pressure);
            Measure("vacuum",d=>PhysicalAir.Relative(body,p*2+d,default).Density);
            Measure("wind",d=>PhysicalAir.Wind(new double3(1,0,0),4000+d,default).y);
            Measure("Cd",d=>AerodynamicsCd(d));
            Measure("Cl",d=>AirLoads.LiftCoefficient(d,.7));
            Measure("moment",d=>AirLoads.Moment(x.Axes,m,v+d,v,4000,100).x);
            Measure("heat",d=>x.Heat.Rates(layer,3,200,AirLoads.HeatFlux(.04,3000+d,10,.5,AirShape.Capsule,1),700).Surface);
            Measure("loads",d=>new AirLoads(gas,m,v+d,x.Axes,default).Force.x);
            Measure("RK4",d=>x.Integrate(body,default,.018+.01*d,m,700).Position.x);
        }

        static double AerodynamicsCd(double mach)=>AirLoads.DragCoefficient(AirShape.Wing,new double3(0,0,1),0,1+mach,.6);

        IEnumerator Study()
        {
            view.Clean(true);
            Kernels();
            File.WriteAllText("device.txt",$"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var log=new StreamWriter("frames.csv");
            log.WriteLine("case,n,effects,frame,ms,cpu,gpu,physics_us,gc_B,total_B,altitude,flux");
            var timing=new FrameTiming[1];
            var rows=new (float dt,double cpu,double gpu,double cost,long gc,long memory,double alt,double flux)[150];
            foreach(var test in new[]{AirTrial.Entry,AirTrial.Fall,AirTrial.Shields,AirTrial.Wind})
            foreach(int count in new[]{1,10,100})
            foreach(bool cut in test==AirTrial.Shields?new[]{false,true}:new[]{false})
            {
                view.EndTrial();
                view.Clock.SetRate(0);
                view.Clock.Seek(default);
                yield return null;
                view.RunAir(test,count);
                view.Clock.SetRate(0);
                view.ProbeFilm=true;
                view.DisableWake=cut;
                for(int i=0;i<80;i++) yield return null;
                for(int i=0;i<rows.Length;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds((i+1)*.02m));
                    yield return null;
                    yield return end;
                    if(math.abs(view.ProbeElapsed-(i+1)*.02)>.001) throw new Exception("Benchmark time");
                    FrameTimingManager.CaptureFrameTimings();
                    bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                    var f=view.ContactFlight.Loads;
                    rows[i]=(Time.unscaledDeltaTime*1000,ok?timing[0].cpuFrameTime:-1,ok?timing[0].gpuFrameTime:-1,
                        view.IntegrationUs,gc.Valid?gc.LastValue:-1,Profiler.GetTotalAllocatedMemoryLong(),f.Air.Altitude,f.Flux);
                }
                for(int i=0;i<rows.Length;i++)
                {
                    var r=rows[i];
                    log.WriteLine($"{test},{count},{!cut},{i},{r.dt:R},{r.cpu:R},{r.gpu:R},{r.cost:R},{r.gc},{r.memory},{r.alt:F1},{r.flux:F2}");
                }
                log.Flush();
            }
        }
    }
}
#endif

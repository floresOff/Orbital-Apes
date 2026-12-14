#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class ProbeReview
    {
        IEnumerator RailMovie()
        {
            var trace=new StringBuilder("frame,trial,rate,mode,id,t,ref,x,y,z,vx,vy,vz,status\n");
            bool shots=Arg("-oaRailsShots");
            string saved=null;
            bool pairOnly=Arg("-oaRailsPair");
            if(pairOnly) frame=3630;
            void Rate(int rate)=>v.Clock.SetRate(rate);
            foreach(var episode in new[]{
                (Trial.Circle,26),(Trial.Ellipse,21),(Trial.Flyby,27),
                (Trial.Impact,22),(Trial.Fleet,25),(Trial.Pair,21)})
            {
                if(pairOnly && episode.Item1!=Trial.Pair) continue;
                if(v.LabOpen) v.EndTrial();
                Rate(0);v.Clock.Seek(default);
                yield return null;
                var trial=episode.Item1;
                v.ProbeFilm=true;
                v.ReviewNote=null;
                v.RunTrial(trial);
                Rate(0);
                if(trial==Trial.Circle) v.WatchProbe();
                for(int j=0;j<800 && (!v.ReadyPath || j<(trial==Trial.Circle?140:15));j++) yield return null;
                if(!v.ReadyPath) throw new InvalidOperationException("Forecast timeout");
                for(int i=0;i<episode.Item2*Fps;i++)
                {
                    float t=i/(float)Fps;
                    switch(trial)
                    {
                        case Trial.Circle:
                            if(i==0) Rate(1);
                            v.Dolly=1+1.4f*Mathf.SmoothStep(0,1,t/7);
                            v.ArcTilt=.25f-.55f*t/7;
                            if(i==210){v.CentreTrial();Rate(100);}
                            if(i==360) Rate(10000);
                            if(i==480) Rate(1000000);
                            if(i==630) Rate(1);
                            v.ReviewNote=t<7?"OA-01   /   200 км":$"Полных оборотов   {Math.Floor(v.ProbeElapsed/v.ProbePeriod):N0}";
                            break;
                        case Trial.Ellipse:
                            if(i==0) Rate(100);
                            if(i==135) Rate(1000);
                            if(i==255) Rate(100);
                            if(i==495) Rate(1);
                            v.ReviewNote=t<4.5f?"Численный шаг 0,5 с":t<8.5f?"Состояние на целевую дату":"Продолжение полёта с тем же запасом энергии";
                            break;
                        case Trial.Flyby:
                            if(i==0)
                            {
                                Rate(1000);
                                v.Chart.Aim(0,78);
                                v.Chart.Fly(v.Snapshot,v.Catalogue.Index("elyria"),115e6,false);
                            }
                            if(i==105) v.CentreTrial();
                            if(i==150 || i==285 || i==360) Rate(1000);
                            if(i==525) Rate(100);
                            break;
                        case Trial.Impact:
                            if(i==0) Rate(1000000);
                            if(i==75) Rate(100);
                            if(i==135) Rate(10);
                            if(i==531) Rate(1);
                            break;
                        case Trial.Fleet:
                            if(i==0) Rate(100);
                            if(i==90) Rate(1000);
                            if(i==165) Rate(100);
                            if(i==255) v.ChooseProbe(0,true);
                            if(i==390) v.ChooseProbe(1,true);
                            if(i==535) v.ChooseProbe(2,true);
                            if(i==675) v.CentreTrial();
                            v.ReviewNote="Выбран  "+v.ActiveProbe.Id+"    /    три независимых состояния";
                            break;
                        case Trial.Pair:
                            if(i==0) Rate(100);
                            if(i==120) Rate(1000);
                            if(i==150) Rate(0);
                            // The pause takes effect on the next scene tick.
                            if(i==151){saved=v.CaptureFlight();v.ReviewNote="Сохранено   /   OA-01 + OA-02";}
                            if(i==270){Rate(1000);v.ReviewNote="Продолжаем полёт";}
                            if(i==390) Rate(0);
                            if(i==450)
                            {
                                if(!v.RestoreFlight(saved) || saved!=v.CaptureFlight())
                                    throw new InvalidOperationException("Restore failed");
                                v.ReviewNote="Восстановлены оба аппарата";
                            }
                            if(i==555) Rate(100);
                            break;
                    }
                    yield return null;
                    yield return end;
                    if(!shots) Capture("f"+frame.ToString("D5"));
                    else if(i%90==45 || i==episode.Item2*Fps-1) Capture(trial+"_"+i);
                    if(i%15==0)
                    {
                        var s=v.ActiveProbe;
                        var p=s.Barycentric.Position;
                        var u=s.Barycentric.Velocity;
                        trace.AppendLine($"{frame},{trial},{v.Clock.Rate},{v.ProbeMode},{s.Id},{s.Instant},{v.ProbeReference},{p.x:R},{p.y:R},{p.z:R},{u.x:R},{u.y:R},{u.z:R},{s.Status}");
                    }
                    frame++;
                }
            }
            File.WriteAllText("route.csv",trace.ToString());
        }

        IEnumerator RailBench()
        {
            var output=new StringBuilder("trial,rate,initial_ms,frame_ms,integrate_us,safety_us,switch_us,prediction_us,projection_us,hud_us,gc_B,memory_B,ready\n");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            foreach(var run in new[]{(Trial.Circle,1),(Trial.Circle,1000),(Trial.Circle,10000),
                (Trial.Circle,100000),(Trial.Circle,1000000),(Trial.Fleet,1000000),(Trial.Selena,1000),(Trial.Flyby,1000)})
            {
                v.EndTrial();
                v.Clock.SetRate(0);v.Clock.Seek(default);
                yield return null;
                v.ProbeFilm=true;
                v.RunTrial(run.Item1);
                v.Clock.SetRate(0);v.Clock.Seek(default);
                var rows=new (float dt,double integrate,double safety,double change,double forecast,double project,double hud,long gc,long mem,bool ready,int rate)[600];
                int warm=0;
                for(int j=0;j<rows.Length;j++)
                {
                    yield return end;
                    rows[j]=(Time.unscaledDeltaTime*1000,v.IntegrationUs,v.HazardUs,v.TransitionUs,v.ForecastSliceUs,
                        v.ProbeProjectionUs,v.ProbeHudUs,gc.Valid?gc.LastValue:-1,Profiler.GetTotalAllocatedMemoryLong(),v.ReadyPath,v.Clock.Rate);
                    if(warm==0 && v.ReadyPath){v.Clock.SetRate(run.Item2);warm=j+1;}
                }
                foreach(var r in rows) output.AppendLine($"{run.Item1},{r.rate},{v.ForecastMs},{r.dt},{r.integrate},{r.safety},{r.change},{r.forecast},{r.project},{r.hud},{r.gc},{r.mem},{r.ready}");
            }
            File.WriteAllText("frames.csv",output.ToString());
            var cpu=new StringBuilder("n,repeat,operation,batch_us,bytes_per_batch,checksum\n");
            var s=v.Snapshot;
            int id=v.Catalogue.Index("elyria");
            var x=s[id];
            foreach(int n in new[]{1,10,100})
            {
                var sims=new ProbeFlight[n];
                for(int i=0;i<n;i++)
                {
                    double r=1400000+3000*i;
                    var start=new Cartesian(new double3(r,0,0),new double3(0,Math.Sqrt(x.Body.Mu/r),0));
                    sims[i]=new ProbeFlight(new ProbeState("Q"+i,260,s.Instant,start.ToUniverse(x.Inertial),
                        double3x3.identity,id),s);
                }
                foreach(string task in new[]{"active","switchPair","safety","coast1","coast1M"})
                {
                    bool coast=task.StartsWith("coast");
                    double dt=task=="coast1M"?1e6:task=="active"?.5:1;
                    var target=CelestialEphemeris.EvaluateAll(s.System,SimulationInstant.FromSeconds(s.Instant.Total+(decimal)dt));
                    foreach(var sim in sims){sim.Rewind();if(coast) sim.Switch(PhysicsMode.Rails,s);}
                    for(int rep=-1;rep<5;rep++)
                    {
                        int loops=3000/n;
                        double sum=0;
                        long bytes=GC.GetAllocatedBytesForCurrentThread();
                        long begin=Watch.GetTimestamp();
                        for(int j=0;j<loops;j++)
                        foreach(var sim in sims)
                        {
                            if(task=="safety") sum+=WarpSafety.Next(s.System,id,sim.Arc).Seconds;
                            else if(task=="switchPair"){sim.Switch(PhysicsMode.Rails,s);sim.Switch(PhysicsMode.Active,s);}
                            else
                            {
                                if(!sim.Advance(target)) throw new InvalidOperationException();
                                sum+=sim.Working.Position.y;
                                if(coast) sim.Advance(s); else sim.Rewind();
                            }
                        }
                        double us=(Watch.GetTimestamp()-begin)*1e6/Watch.Frequency/loops;
                        double alloc=(GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)loops;
                        if(rep>=0) cpu.AppendLine($"{n},{rep},{task},{us},{alloc},{sum:R}");
                    }
                    yield return null;
                }
            }
            File.WriteAllText("cost.csv",cpu.ToString());
        }
    }
}
#endif

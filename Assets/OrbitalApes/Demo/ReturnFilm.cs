#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void ShowReturn()
        {
            Clock.Seek(ContactFlight.State.Instant);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,ContactFlight.State.Instant);
        }
    }

    public sealed partial class ReturnStudy
    {
        static readonly double[] Movie={0,6,24,36,45,85,103,116,124,145,176,213,224,237,251,268,298,317,332,340,350};
        static readonly double[] Dates={0,4,125,290,330,2010,2026,2037,2042,2770,2930,3125,3138,3150,3287,3300,3478,3534,3542,3544,3553};
        static double DateAt(double screen)
        {
            int k=1;
            while(k<Movie.Length-1 && screen>Movie[k]) k++;
            return math.lerp(Dates[k-1],Dates[k],(screen-Movie[k-1])/(Movie[k]-Movie[k-1]));
        }
        void Move(double t,int wait,bool bare,bool hard)
        {
            var s=Ship;
            double burn=330+wait;
            CelestialSnapshot Date(double time)=>CelestialEphemeris.EvaluateAll(view.Snapshot.System,SimulationInstant.FromSeconds((decimal)time));
            void Reach(double at)
            {
                while(s.Elapsed<at-1e-8)
                {
                    double before=s.Elapsed;
                    if(!s.Advance(Date(at),300) && (s.SurfaceBlocked || s.Elapsed<=before)) throw new Exception("Stop at "+before);
                }
            }
            if(t>=330 && s.Elapsed<330)
            {
                Reach(330);
                if(!s.Switch(PhysicsMode.Rails,Date(330))) throw new Exception("No orbit");
            }
            if(t>=burn && s.Recovery.Phase==ReturnPhase.None)
            {
                Reach(burn);
                if(!s.BeginReturn(Date(burn),20000,bare,hard)) throw new Exception("No deorbit");
            }
            Reach(t);
            view.ShowReturn();
        }

        IEnumerator Film(int wait,string prefix,bool movie,bool bench)
        {
            var end=new WaitForEndOfFrame();
            const int fps=12;
            if(movie) Time.captureFramerate=fps;
            bool bare=prefix=="bare",hard=prefix=="hard";
            double burn=330+wait;
            double[] stops=bare?new[]{burn+810,burn+890}:hard?new[]{burn+1300,burn+1348,burn+1360}:
                wait==1920?new[]{burn+1557,burn+1562,burn+1570}:
                new double[]{0,325,2009,2028,2032,2040,2830,2930,2990,3135,3137,3150,3291,3294,3310,3534,3542,3543,3552};
            using var log=new StreamWriter(prefix+".csv"){AutoFlush=true};
            log.WriteLine("frame,t,phase,mode,kg,stageFuel,velocity,agl,q,skin,flux,shield,g,peakG,drogue,main,feet,depth,damage,cues,pericentre,daylight,ms,step_us,rig_us,hud_us,gc_B,total_B,cpu_ms,gpu_ms");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            var timings=new FrameTiming[1];
            view.ProbeFilm=true;
            RecoveryMeter.Enabled=bench;
            int frames=movie?350*fps:bench?600:stops.Length;
            for(int i=0;i<frames;i++)
            {
                double screen=(double)i/fps;
                double t=movie?DateAt(screen):bench?i<200?burn+900+i*.02:i<400?burn+1330+(i-200)*.02:burn+(wait==1920?1569:1538)+(i-400)*.02:stops[i];
                bool map=movie?screen>=69 && screen<83 || screen>=106 && screen<113:t==2032 || t==2009;
                if(map && !view.IsMap) view.CentreTrial();
                if(!map && view.IsMap) view.WatchProbe();
                long tick=Watch.GetTimestamp();
                Move(t,wait,bare,hard);
                double step=(Watch.GetTimestamp()-tick)*1e6/Watch.Frequency;
                var s=Ship;
                var r=s.Recovery;
                view.ReplayRate=movie?$"{(DateAt(screen+1d/fps)-t)*fps:F1}×":"AE0";
                view.ArcTilt=(float)(.86+.62*math.sin(screen*.063));
                view.Dolly=(float)(1.16+.2*math.cos(screen*.12));
                view.CameraPitch=(float)(.34+.3*math.sin(screen*.078));
                if(s.Clearance<60) view.CameraPitch=.21f;
                if(movie && screen>=320 && screen<343)
                {
                    float close=Mathf.SmoothStep(0,1,(float)(screen-320)/10);
                    view.Dolly=1.1f-.9f*close*(1-Mathf.SmoothStep(0,1,(float)(screen-340)/2));
                }
                FrameTimingManager.CaptureFrameTimings();
                int settle=movie || bench?1:55;
                for(int j=0;j<settle;j++) yield return null;
                yield return end;
                if(math.abs(Ship.Elapsed-t)>.001) throw new Exception("Clock moved");
                var f=s.Loads;
                var light=new StellarLight(view.Snapshot,s.State.Barycentric.Position);
                FrameTimingManager.GetLatestTimings(1,timings);
                log.WriteLine($"{i},{s.Elapsed:F6},{r.Phase},{s.Mode},{s.State.Kilograms:F4},{s.Motor.Fuel:F4},{math.length(s.Local.Velocity):F3},{s.Clearance:F4},{f.Dynamic:F2},{s.AirState.Heat.Surface:F2},{f.Flux:F1},{r.Shield:F5},{r.G:F4},{r.PeakG:F3},{r.Drogue.Fill:F4},{r.Main.Fill:F4},{r.Feet},{r.Depth:F4},{r.Hull.Damage:F5},{(int)r.Cues},{s.CurrentOrbit.Periapsis-1200000:F1},{math.dot(math.normalize(s.Working.Position),light.Direction):F3},{Time.unscaledDeltaTime*1000},{step:F2},{view.RigUs:F2},{view.RetainedUs:F2},{gc.LastValue},{Profiler.GetTotalAllocatedMemoryLong()},{timings[0].cpuFrameTime},{timings[0].gpuFrameTime}");
                if(!bench)
                {
                    var tex=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes((movie?i.ToString("D5"):prefix+t.ToString("F0"))+".jpg",tex.EncodeToJPG(movie?86:94));
                    Destroy(tex);
                }
            }
            if(bench) Benchmarks();
        }

        void Benchmarks()
        {
            RecoveryMeter.Enabled=false;
            using var report=new StreamWriter("parts.csv");
            report.WriteLine("component,count,us_per_call");
            int j=0;
            foreach(string stage in new[]{"air","heat_ablation","canopies","feet_five_casts","water","damage"})
            {
                var count=RecoveryMeter.Calls[j];
                if(count>0) report.WriteLine($"{stage},{count},{RecoveryMeter.Ticks[j]*1e6/Watch.Frequency/count:F5}");
                j++;
            }
            var body=view.Snapshot[Ship.Launch.Primary].Body;
            var model=ProbeFlight.C1();
            foreach(int n in new[]{1,10,100})
            {
                var states=new RecoveryState[n];
                var temperatures=new ThermalState[n];
                var speed=new double[n];
                for(int k=0;k<n;k++)
                {
                    speed[k]=2660+k;
                    temperatures[k]=new ThermalState(1190,310,0);
                    states[k].Shield=18;
                }
                var stamp=Watch.GetTimestamp();
                for(int i=0;i<2000;i++)
                for(int k=0;k<n;k++)
                {
                    var x=new double3(1250000+k,0,0);
                    var gas=PhysicalAir.Relative(body,x,Ship.State.Instant,true);
                    var f=new AirLoads(gas,model,new double3(0,0,-speed[k]),double3x3.identity,default);
                    temperatures[k]=states[k].Heat(temperatures[k],f.Flux,gas.Temperature,1,.01);
                    speed[k]-=math.length(f.Force)*.01/states[k].Mass;
                }
                double us=(Watch.GetTimestamp()-stamp)*1e6/Watch.Frequency/2000;
                report.WriteLine($"batch_{n},2000,{us:F4}");
                if(!double.IsFinite(speed[n-1])) throw new Exception("Invalid batch");
            }
        }
    }
}
#endif

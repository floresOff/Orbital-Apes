#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void ScienceExample()
        {
            LoadResearch();
            ReviewAngle(-29,13);
            FrameVehicle();
        }

        internal void ResearchPage(int id,ScienceReading r=null,K k=K.Densimeter)
        {
            if(id<0){CloseScience();return;}
            if(!ScienceOpen)OpenScience(false);
            else if(id==(int)LabPage.Locations && labPage==LabPage.Archive && r==selectedReading)
            {Locations(true);return;}
            else if(id==(int)LabPage.Archive && labPage==LabPage.Locations && r==selectedReading)
            {Locations(false);return;}
            if(id==(int)LabPage.Projects)
                projectIndex=Research.Projects.ToList().FindIndex(g=>g.Sensor==k);
            instrument=k;
            intervalChoice=0;
            ChangeSciencePage((LabPage)id,r);
            showSeries=r?.kind==K.Pyrometer;
        }
    }

    // Only opt-in development reviews use a disposable profile in the review folder.
    public sealed partial class VenetsReview
    {
        IEnumerator ScienceOrbit()
        {
            var lab=view.Payload;
            var sim=view.ContactFlight;
            using var log=new StreamWriter("orbit.csv");
            log.AutoFlush=true;
            log.WriteLine("elapsed_s,height_m,gravity_m_s2,pressure_Pa,flux_W_m2,generation_W,charge_J,link,link_m,queue_KiB,transmitted,points,phase");
            void Trace()
            {
                var a=lab.Site;
                var b=lab.Bus;
                double unsent=lab.Records.Where(p=>p.pending).Sum(p=>p.Size-p.uploaded);
                log.WriteLine(FormattableString.Invariant($"{sim.Elapsed:R},{a.Air.Altitude:R},{a.Gravity:R},{a.Air.Pressure:R},{a.Light.DirectFlux:R},{b.Generation:R},{b.Charge:R},{b.Link.State},{b.Link.Distance:R},{unsent:R},{lab.Sent},{lab.Archive.Points},{sim.Motor.Phase}"));
            }
            lab.PreferRecorder=true;
            lab.Capture(K.Gravimeter);
            lab.Capture(K.Radiometer);
            lab.Capture(K.Telescope);
            bool survey=Arg("-labSurvey");
            bool selena=false,phobris=false,sea=false;
            bool Observe(string id)
            {
                for(int j=0;j<lab.Site.Frame.System.Count;j++)
                {
                    if(lab.Site.Frame[lab.Target].Body.Id==id)return lab.Capture(K.Telescope);
                    lab.Aim(1,false);
                }
                return false;
            }
            if(survey)
            {
                lab.Capture(K.Radar);
                lab.Capture(K.Anemometer);
                lab.Series(K.Anemometer,10);
            }
            view.ResearchPage(0,k:K.Telescope);
            yield return Wait(hold);Shot("Optics");
            lab.Series(K.Pyrometer,5);
            lab.Series(K.Thermometer,5);
            lab.Series(K.ImpactProbe,5);
            lab.Series(K.VacuumGauge,5);
            lab.Series(K.Barometer,5);
            lab.Series(K.Gravimeter,10);
            view.ResearchPage(0);
            view.AutoLaunch();view.Clock.SetRate(0);
            bool density=false,vacuum=false;
            for(int i=1;i<=360 && !sim.CanDrift;i++)
            {
                decimal dt=Math.Min(.25m*sim.LaunchLimit,sim.Elapsed<115?1:3);
                if(dt<=0)throw new InvalidOperationException("No surface coverage");
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+dt));
                yield return null;
                Trace();
                if(!density && sim.Elapsed>=58)
                {
                    yield return Wait(hold);Shot("Profile");
                    density=true;
                    view.ResearchPage(0,k:K.VacuumGauge);
                }
                if(!vacuum && lab.Site.Air.Altitude>104000)
                {
                    yield return Wait(hold);Shot("Vacuum");
                    vacuum=true;
                    view.ResearchPage(-1);
                }
                if(sim.Motor.Phase==LaunchPhase.Abort || sim.SurfaceBlocked)break;
            }
            if(survey)lab.Series(K.Anemometer,0);
            if(!sim.CanDrift || !lab.Extend(true))throw new InvalidOperationException($"Orbit {sim.Elapsed} {sim.Motor.Phase} {lab.Message}");
            Debug.Log($"Research orbit {sim.Elapsed:F3} s, peri {sim.CurrentOrbit.Periapsis-1200000:F1} m apo {sim.CurrentOrbit.Apoapsis-1200000:F1} m");
            foreach(var kind in new[]{K.Densimeter,K.Thermometer,K.ImpactProbe,K.VacuumGauge,K.Barometer,K.Gravimeter,K.Pyrometer})
                lab.Series(kind,0);
            view.Dolly=.84f;view.ArcTilt=.25f;
            yield return Wait(recordFilm?37:10);Shot("Orbit");
            lab.Series(K.Radiometer,30);
            view.ResearchPage(0,k:K.Radiometer);
            yield return Wait(hold);Shot("Wings");
            if(!sim.Switch(PhysicsMode.Rails,view.Snapshot))throw new InvalidOperationException("Rails");
            bool shadow=false,lit=false,blackout=false;
            int sent=lab.Sent;
            for(int i=1;i<=120;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+30));
                yield return null;
                Trace();
                if(survey)
                {
                    if(!selena || Arg("-knowledge") && i%5==1)selena=Observe("selena");
                    if(!phobris)phobris=Observe("phobris");
                    if(!sea && i%5==1 && lab.Capture(K.Radar))sea=lab.Records.Last().data.water==0;
                }
                if(lab.Bus.Link.State==LinkState.Occulted)blackout=true;
                if(lab.Site.Light.DirectFlux<.001 && !shadow)
                {
                    shadow=true;
                    if(lab.Bus.Generation>.001)throw new InvalidOperationException("Solar generation in shade");
                    yield return Wait(hold);Shot("Shadow");
                }
                if(shadow && lab.Bus.Generation>50 && !lit)
                {
                    lit=true;
                    yield return Wait(hold);Shot("Daylight");
                }
                if(shadow && lit && blackout && lab.Sent>sent+10 && lab.Active==null)break;
            }
            Debug.Log($"Research science packets {lab.Sent}, topics {lab.Archive.Topics}, day {lit}, night {shadow}, occulted {blackout}");
            if(!shadow || !lit || !blackout || lab.Sent<sent+10)throw new InvalidOperationException("Incomplete orbit");
            if(Arg("-labRepeat"))yield return RepeatAtmosphere();
            else if(Arg("-knowledge"))yield return ReviewAtmosphere();
            if(Arg("-labMetrics"))Debug.Log("Research bench archive count "+lab.Archive.Items.Count);
            foreach(var item in lab.Archive.Items)
                if(!item.Studied && lab.Archive.StudySeries(item.Data.id)==0)
                    throw new InvalidOperationException("Series study failed");
            if(Arg("-knowledge"))
            {
                yield return ShowResult(Inquiry.MaxLoads,"PressurePeak",false);
                yield return ShowResult(Inquiry.ThermalLag,"Inertia");
                yield return ShowResult(Inquiry.Gravity,"Gravity");
                yield return ShowResult(Inquiry.Economy,"Economy");
                if(lab.Archive.Graph.Programs.Any(n=>n.Kind==Inquiry.Disk && n.Ready))
                {
                    yield return ShowResult(Inquiry.Disk,"Disk");
                    if(lab.Archive.Graph.Programs.Any(n=>n.Kind==Inquiry.Diameter && n.Ready))
                        yield return ShowResult(Inquiry.Diameter,"Diameter");
                }
            }
            var heat=lab.Archive.Items.Where(f=>f.Data.kind==K.Pyrometer).OrderByDescending(f=>f.Data.third).First();
            view.ResearchPage(2,heat.Data);
            yield return Wait(hold);Shot("Heat");
            var night=lab.Archive.Items.First(f=>f.Data.kind==K.Radiometer && f.Data.value==0);
            view.ResearchPage(2,night.Data);
            yield return Wait(hold);Shot("Illumination");
            view.ResearchPage(4,night.Data);
            yield return Wait(hold);Shot("Locations");
            var dens=lab.Archive.Items.Last(f=>f.Data.kind==K.Densimeter);
            view.ResearchPage(2,dens.Data);
            yield return Wait(hold);Shot("Atmosphere");
            view.ResearchPage(3);
            yield return Wait(hold);Shot("Projects");
            if(survey)
            {
                view.ResearchPage(3,k:K.Anemometer);
                yield return Wait(hold);Shot("Wind");
                view.ResearchPage(3,k:K.Radar);
                yield return Wait(hold);Shot("Coast");
                view.ResearchPage(3,k:K.Telescope);
                yield return Wait(hold);Shot("Moons");
            }
            foreach(var group in lab.Archive.Items.Select(f=>f.Data).GroupBy(r=>r.kind))
                File.WriteAllText(PartSpec.Get(group.Key).Code+".tsv",
                    ScienceTable.Tsv(group.OrderBy(r=>r.Instant.Total).ToList(),lab.Archive));
            var check=new ResearchArchive(Path.GetFullPath("expedition.log"));
            if(check.Points!=lab.Archive.Points || check.Projects.Count(p=>p.Complete)<4)
                throw new InvalidOperationException("Project replay");
            Debug.Log($"Research orbital verification {check.Items.Count} observations, {check.Points} points, {check.Projects.Count(p=>p.Complete)} discoveries");
        }

        // Use the ordinary UI and flight path with an isolated review save. Film
        // and benchmark runs are deliberately separate to exclude JPEG encoding.
        bool recordFilm;
        int hold=>recordFilm?42:7;
        IEnumerator FilmScience()
        {
            Directory.CreateDirectory("reel");
            int frame=0;
            while(recordFilm)
            {
                yield return end;
                if(recordFilm)Shot(Path.Combine("reel",(frame++).ToString("D5")));
            }
        }

        // Serial operations on a disposable journal. Keep the measurement boundaries
        // narrow. No screenshots, string formatting or logging inside the timed interval.
        IEnumerator MeasureKnowledge()
        {
            var a=view.Research;
            var rows=a.Items.Select(f=>f.Data).ToArray();
            var copy=new ResearchArchive();
            string scratch=Path.GetFullPath("write-test.log");
            if(File.Exists(scratch))throw new IOException("Fresh directory required");
            var disk=new ResearchArchive(scratch);
            var grouped=new ResearchArchive(Path.GetFullPath("pass-test.log"));
            using var log=new StreamWriter("lab-operations.csv");
            log.WriteLine("phase,batch,count,wall_us,thread_B");
            void TimeIt(string phase,int group,int count,Action run)
            {
                long before=GC.GetAllocatedBytesForCurrentThread();
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                run();
                long endTick=System.Diagnostics.Stopwatch.GetTimestamp();
                long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
                double micros=(endTick-start)*1e6/System.Diagnostics.Stopwatch.Frequency;
                log.WriteLine(FormattableString.Invariant($"{phase},{group},{count},{micros:R},{allocated}"));
            }
            const int batch=10;
            for(int i=0;i<rows.Length;i+=batch)
            {
                int limit=Math.Min(rows.Length,i+batch);
                TimeIt("receive",i,limit-i,()=>
                {
                    for(int j=i;j<limit;j++)copy.Receive(rows[j],false);
                });
                TimeIt("append",i,limit-i,()=>
                {
                    for(int j=i;j<limit;j++)disk.Receive(rows[j],false);
                });
                TimeIt("pass",i,limit-i,()=>
                {
                    using var pass=grouped.Delivery();
                    for(int j=i;j<limit;j++)grouped.Receive(rows[j],false);
                });
                TimeIt("study",i,limit-i,()=>
                {
                    for(int j=i;j<limit;j++)copy.Study(rows[j].id);
                });
                yield return null;
            }
            if(disk.Error!=null || grouped.Error!=null || grouped.Items.Count!=rows.Length || disk.Items.Count!=rows.Length)throw new IOException("Failed to append observations");
            foreach(var d in copy.Graph.Programs.ToArray())
                if(d.Ready)TimeIt("decision",0,1,()=>copy.Test(d.Id));
            using(var slice=new ResearchArchive.Reader(Path.GetFullPath("expedition.log")))
            {
                int i=0;
                while(!slice.Done)
                {
                    int before=slice.Processed;
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    slice.Step();
                    double us=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e6/System.Diagnostics.Stopwatch.Frequency;
                    log.WriteLine(FormattableString.Invariant($"preload,{i++},{slice.Processed-before},{us:R},0"));
                    yield return null;
                }
                var loaded=slice.Finish();
                if(loaded.Error!=null || loaded.Points!=a.Points || loaded.Items.Count!=a.Items.Count)
                    throw new InvalidDataException("Preload mismatch");
            }
            var revision=copy.Graph.Revision;
            for(int i=0;i<10;i++)
            {
                TimeIt("panel-read",i,copy.Graph.Programs.Count,()=>
                {
                    foreach(var d in copy.Graph.Programs) _=d.State;
                });
                yield return null;
            }
            if(revision!=copy.Graph.Revision)throw new InvalidOperationException("Reading a graph triggered writes");
        }

        // Stress only. Repeat measured packets with new identities inside a
        // disposable review journal. These are not new scientific observations.
        IEnumerator StressJournal()
        {
            var a=view.Research;
            var rows=a.Items.Select(f=>f.Data).ToArray();
            if(rows.Length!=400 || Arg("-labContinue"))throw new InvalidOperationException("Run on a clean benchmark");
            var point=rows.Last(r=>r.kind==K.Radiometer);
            view.ResearchPage(-1);
            using var log=new StreamWriter("lab-stress.csv");
            log.WriteLine("size,page,cycle,tick,frame_ms,retained_us,gc_B");
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            foreach(int size in new[]{400,4000})
            {
                if(size>400)
                {
                    for(int i=1;i<10;i++)
                    {
                        string id=Guid.NewGuid().ToString("N");
                        for(int j=0;j<rows.Length;j+=16)
                        {
                            using(var pass=a.Delivery())
                            {
                                for(int k=j;k<j+16;k++)
                                {
                                    var packet=rows[k].Copy();
                                    packet.flight=id;
                                    packet.id=Guid.NewGuid().ToString("N");
                                    if(!a.Receive(packet,false) || !a.Study(packet.id))
                                        throw new IOException("Synthetic archive load failed");
                                }
                            }
                            yield return null;
                        }
                    }
                    if(a.Items.Count!=size)throw new IOException("Invalid test size");
                }
                yield return Wait(14);
                int revision=a.Graph.Revision;
                // Include transition frames, with two frames of grace for recorder latency.
                var pages=new[]{"knowledge","archive","projects","closed"};
                var results=new (double frame,double cpu,long bytes)[4*6*8];
                int n=0;
                for(int i=0;i<6;i++)
                for(int p=0;p<4;p++)
                {
                    view.ResearchPage(p switch {0=>6,1=>2,2=>3,_=>-1},point,K.Radiometer);
                    for(int t=0;t<8;t++)
                    {
                        yield return null;
                        yield return end;
                        results[n++]=(Time.unscaledDeltaTime*1000d,view.RetainedUs,gc.LastValue);
                    }
                }
                if(revision!=a.Graph.Revision)throw new InvalidOperationException("UI navigation modified evidence");
                for(int i=0;i<results.Length;i++)
                {
                    var r=results[i];
                    log.WriteLine(FormattableString.Invariant($"{size},{pages[i/8%4]},{i/32},{i%8},{r.frame:R},{r.cpu:R},{r.bytes}"));
                }
                log.Flush();
            }
            Debug.Log("Research UI stress 400 and 4000 synthetic packets");
        }

        IEnumerator LabBench()
        {
            const int count=90;
            var phases=new[]{"orbit","live","archive","map","projects","navigation","knowledge","save","analysis"};
            var samples=new VehicleFrame[phases.Length*count];
            var times=new double[samples.Length];
            var action=new double[samples.Length];
            var findings=view.Research.Items;
            var pointer=findings.Last(f=>f.Data.kind==K.Radiometer).Data;
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            using var draws=new DrawMetrics();
            draws.Start();
            var timing=new FrameTiming[1];
            for(int j=0;j<phases.Length;j++)
            {
                view.ResearchPage(j switch {0=>-1,1=>0,3=>4,4=>3,6=>6,7 or 8=>-1,_=>2},pointer,K.Radiometer);
                yield return Wait(14);
                for(int i=0;i<count;i++)
                {
                    if(j==5 && i%10==0)view.ResearchPage(i%20==0?4:2,pointer);
                    if(j==1)view.Clock.Seek(SimulationInstant.FromSeconds(view.ContactFlight.State.Instant.Total+2m));
                    var start=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(j==7 && i%5==0)view.CaptureFlight();
                    if(j==8 && i%10==0)
                    {
                        var replay=new ResearchArchive(Path.GetFullPath("expedition.log"));
                        if(replay.Error!=null)throw new IOException(replay.Error);
                    }
                    action[j*count+i]=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e6/System.Diagnostics.Stopwatch.Frequency;
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    yield return end;
                    FrameTimingManager.GetLatestTimings(1,timing);
                    int n=j*count+i;
                    samples[n]=new VehicleFrame(timing[0],view.RetainedUs,draws.Count,gc.LastValue);
                    times[n]=view.ScienceUs;
                }
            }
            using var output=new StreamWriter("lab-frames.csv");
            output.WriteLine("phase,frame,frame_ms,cpu_ms,gpu_ms,ui_us,draws,managed_alloc_B,allocated_B,science_us,action_us");
            for(int i=0;i<samples.Length;i++)
            {
                var s=samples[i];
                output.WriteLine($"{phases[i/count]},{i%count},{s.Frame},{s.Cpu},{s.Gpu},{s.Canvas},{s.Draws},{s.Gc},{s.Memory},{times[i]},{action[i]}");
            }
        }

        IEnumerator ResearchDemo()
        {
            string path=Path.GetFullPath("expedition.log");
            bool soil=Arg("-labSoil");
            if(File.Exists(path) && !Arg("-labContinue"))throw new IOException("Use a fresh review folder");
            var incoming=new ResearchArchive(path);
            if(incoming.Error!=null)throw new IOException(incoming.Error);
            Debug.Log($"Research previous observations {incoming.Items.Count}, points {incoming.Points}");
            view.ReviewArchive(incoming);
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            recordFilm=Arg("-labFilm") && !Arg("-labMetrics");
            if(recordFilm)StartCoroutine(FilmScience());
            yield return Wait(14);
            if(Arg("-labRepeat"))
            {
                var study=incoming.Graph.Programs.First(d=>d.Kind==Inquiry.RepeatProfile);
                if(study.Resolved || study.Forecast.Count!=0 || !incoming.Choose(study.Id))
                    throw new InvalidOperationException("Need a new prediction");
                view.SeeProgram(study);
                yield return Exhibit("Forecast");
                view.ResearchPage(-1);
            }
            else if(Arg("-knowledge"))yield return DiscoveryIntro(incoming);
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            if(Arg("-compass"))view.DiscoveryExample();
            else view.ScienceExample();
            yield return Wait(recordFilm?84:22);Shot("Workshop");
            view.SciencePlan(true);
            yield return Wait(recordFilm?83:hold);Shot("Manifest");
            view.SciencePlan(false);yield return Wait(3);
            if(!view.RollOut())throw new InvalidOperationException(view.BuildIssue);
            yield return Wait(29);Shot("Pad");
            var sim=view.ContactFlight;
            var lab=view.Payload;
            if(Arg("-compass"))
            {
                yield return CompassReview();
                recordFilm=false;
                yield break;
            }
            if(lab==null || !lab.Capture(K.Densimeter))throw new InvalidOperationException("Payload");
            lab.QueueAll();
            lab.Relay=true;
            lab.Series(K.Densimeter,Arg("-labRepeat")?3:2);
            view.ResearchPage(0);
            yield return Wait(hold);Shot("Readout");
            if(Arg("-labOrbit"))
            {
                view.ResearchPage(5);
                yield return Wait(hold);Shot("Programs");
                yield return ScienceOrbit();
                recordFilm=false;
                if(Arg("-labMetrics"))
                {
                    yield return LabBench();
                    yield return MeasureKnowledge();
                    if(Arg("-labLong"))yield return StressJournal();
                }
                yield break;
            }
            decimal begin=view.Snapshot.Instant.Total;
            using var log=new StreamWriter("measurements.csv");
            log.WriteLine("elapsed_s,height_m,density_kg_m3,temperature_K,pressure_Pa,gravity_m_s2,charge_J,solar_W,readings,received,points,phase");
            void Trace()
            {
                var a=lab.Site;
                log.WriteLine(FormattableString.Invariant($"{sim.Elapsed:R},{a.Air.Altitude:R},{a.Air.Density:R},{a.Air.Temperature:R},{a.Air.Pressure:R},{a.Gravity:R},{lab.Bus.Charge:R},{lab.Bus.Generation:R},{lab.Records.Count},{lab.Sent},{lab.Archive.Points},{sim.Recovery.Phase}"));
            }
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=(soil?22:40);i++)
            {
                if(i==25)view.TriggerStage();
                view.Clock.Seek(SimulationInstant.FromSeconds(begin+i*.25m));
                yield return null;
                if(i%4==0)Trace();
            }
            yield return Wait(hold);Shot("Climb");
            lab.Relay=false;
            lab.PreferRecorder=true;
            if(!lab.Capture(K.Gravimeter) || lab.Exposed!=1)throw new InvalidOperationException("Recorder");
            view.ResearchPage(1);
            yield return Wait(hold);Shot("Cargo");
            if(lab.Secure()!=1 || lab.Exposed!=0)throw new InvalidOperationException("Transfer to C1");
            yield return Wait(hold);Shot("Secured");
            view.ResearchPage(-1);
            view.TriggerStage(true);
            yield return Wait(hold);Shot("Pod");
            if(!sim.Recovery.Detached)throw new InvalidOperationException("Separation");
            lab.Series(K.Densimeter,0);
            if(lab.Bus.First(K.Gravimeter)==null)throw new InvalidOperationException("Return instrument");
            double top=0;
            for(int i=1;i<=640 && !sim.Recovery.Success;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+.25m));
                yield return null;
                if(i%4==0)Trace();
                if(sim.Clearance>top)top=sim.Clearance;
                if(i==30){view.ResearchPage(0);yield return Wait(4);Shot("Return");view.ResearchPage(-1);}
                if(sim.Recovery.Hull.Failed || sim.SurfaceBlocked)break;
            }
            Trace();
            yield return Wait(10);Shot("Landing");
            Debug.Log($"Research flight {sim.Elapsed} s top {top} m recovery {sim.Recovery.Phase} air {lab.Site.Air.Density} received {lab.Sent} returned {lab.Recovered} lost {lab.Lost}");
            if(!sim.Recovery.Success || !lab.Capture(K.Sampler) || sim.Recovery.Water && lab.Records.Last().data.water!=0)throw new InvalidOperationException("Sample retrieval "+lab.Message);
            var archive=lab.Archive;
            foreach(var item in archive.Items)archive.Study(item.Data.id);
            var last=archive.Items.Last(f=>f.Data.kind==K.Densimeter).Data;
            File.WriteAllText("M3.tsv",ScienceTable.Tsv(archive.Items.Select(x=>x.Data)
                .Where(r=>r.kind==K.Densimeter).OrderBy(r=>r.Instant.Total).ToList(),archive));
            view.ResearchPage(2,last);
            yield return Wait(hold);Shot("Archive");
            view.ResearchPage(3);
            yield return Wait(hold);Shot("Discovery");
            if(soil)
            {
                view.ResearchPage(3,k:K.Sampler);
                yield return Wait(hold);Shot("Materials");
                if(sim.Recovery.Water)throw new InvalidOperationException("Site was submerged");
            }
            File.WriteAllText("K1.tsv",ScienceTable.Tsv(archive.Items.Select(x=>x.Data)
                .Where(r=>r.kind==K.Sampler).ToList(),archive));
            view.ResearchPage(2,archive.Items.Last().Data);
            yield return Wait(hold);Shot("Sample");
            if(Arg("-knowledge"))yield return ShowResult(Inquiry.Sample,"Assay");
            Trace();
            recordFilm=false;
            var replay=new ResearchArchive(path);
            if(replay.Error!=null || replay.Points!=archive.Points || lab.Sent<2 ||
                !replay.Items.Last().Material || !replay.Items.Any(f=>f.Data.kind==K.Gravimeter && f.Returned))
                throw new InvalidOperationException("Research archive mismatch");
            Debug.Log($"Research verified {replay.Items.Count} observations, {replay.Topics} topics, {replay.Points} points, {replay.Projects.Count(x=>x.Complete)} discoveries");
        }
    }
}
#endif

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
            instrument=k;
            intervalChoice=0;
            ChangeSciencePage((LabPage)id,r);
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
            view.ResearchPage(0,k:K.Telescope);
            yield return Wait(7);Shot("Optics");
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
                    yield return Wait(6);Shot("Profile");
                    density=true;
                    view.ResearchPage(0,k:K.VacuumGauge);
                }
                if(!vacuum && lab.Site.Air.Altitude>104000)
                {
                    yield return Wait(6);Shot("Vacuum");
                    vacuum=true;
                    view.ResearchPage(-1);
                }
                if(sim.Motor.Phase==LaunchPhase.Abort || sim.SurfaceBlocked)break;
            }
            if(!sim.CanDrift || !lab.Extend(true))throw new InvalidOperationException($"Orbit {sim.Elapsed} {sim.Motor.Phase} {lab.Message}");
            Debug.Log($"Research orbit {sim.Elapsed:F3} s, peri {sim.CurrentOrbit.Periapsis-1200000:F1} m apo {sim.CurrentOrbit.Apoapsis-1200000:F1} m");
            foreach(var kind in new[]{K.Densimeter,K.Thermometer,K.ImpactProbe,K.VacuumGauge,K.Barometer,K.Gravimeter})
                lab.Series(kind,0);
            view.Dolly=.84f;view.ArcTilt=.25f;
            yield return Wait(10);Shot("Orbit");
            lab.Series(K.Radiometer,30);
            view.ResearchPage(0,k:K.Radiometer);
            yield return Wait(8);Shot("Wings");
            if(!sim.Switch(PhysicsMode.Rails,view.Snapshot))throw new InvalidOperationException("Rails");
            bool shadow=false,lit=false,blackout=false;
            int sent=lab.Sent;
            for(int i=1;i<=120;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+30));
                yield return null;
                Trace();
                if(lab.Bus.Link.State==LinkState.Occulted)blackout=true;
                if(lab.Site.Light.DirectFlux<.001 && !shadow)
                {
                    shadow=true;
                    if(lab.Bus.Generation>.001)throw new InvalidOperationException("Solar generation in shade");
                    yield return Wait(6);Shot("Shadow");
                }
                if(shadow && lab.Bus.Generation>50 && !lit)
                {
                    lit=true;
                    yield return Wait(6);Shot("Daylight");
                }
                if(shadow && lit && blackout && lab.Sent>sent+10 && lab.Active==null)break;
            }
            Debug.Log($"Research science packets {lab.Sent}, topics {lab.Archive.Topics}, day {lit}, night {shadow}, occulted {blackout}");
            if(!shadow || !lit || !blackout || lab.Sent<sent+10)throw new InvalidOperationException("Incomplete orbit");
            foreach(var item in lab.Archive.Items)lab.Archive.Study(item.Data.id);
            var night=lab.Archive.Items.First(f=>f.Data.kind==K.Radiometer && f.Data.value==0);
            view.ResearchPage(2,night.Data);
            yield return Wait(7);Shot("Illumination");
            view.ResearchPage(4,night.Data);
            yield return Wait(7);Shot("Locations");
            var dens=lab.Archive.Items.Last(f=>f.Data.kind==K.Densimeter);
            view.ResearchPage(2,dens.Data);
            yield return Wait(7);Shot("Atmosphere");
            view.ResearchPage(3);
            yield return Wait(7);Shot("Projects");
            var check=new ResearchArchive(Path.GetFullPath("expedition.log"));
            if(check.Points!=lab.Archive.Points || check.Projects.Count(p=>p.Complete)<4)
                throw new InvalidOperationException("Project replay");
            Debug.Log($"Research orbital verification {check.Items.Count} observations, {check.Points} points, {check.Projects.Count(p=>p.Complete)} discoveries");
        }

        IEnumerator ResearchDemo()
        {
            string path=Path.GetFullPath("expedition.log");
            if(File.Exists(path))throw new IOException("Use a fresh review folder");
            view.ReviewArchive(new ResearchArchive(path));
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            yield return Wait(14);
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            view.ScienceExample();
            yield return Wait(22);Shot("Workshop");
            view.SciencePlan(true);
            yield return Wait(7);Shot("Manifest");
            view.SciencePlan(false);yield return Wait(3);
            if(!view.RollOut())throw new InvalidOperationException(view.BuildIssue);
            yield return Wait(29);Shot("Pad");
            var sim=view.ContactFlight;
            var lab=view.Payload;
            if(lab==null || !lab.Capture(K.Densimeter))throw new InvalidOperationException("Payload");
            lab.QueueAll();
            lab.Relay=true;
            lab.Series(K.Densimeter,2);
            view.ResearchPage(0);
            yield return Wait(8);Shot("Readout");
            if(Arg("-labOrbit")){yield return ScienceOrbit();yield break;}
            decimal begin=view.Snapshot.Instant.Total;
            using var log=new StreamWriter("measurements.csv");
            log.WriteLine("elapsed_s,height_m,density_kg_m3,temperature_K,pressure_Pa,gravity_m_s2,charge_J,solar_W,readings,received,points,phase");
            void Trace()
            {
                var a=lab.Site;
                log.WriteLine(FormattableString.Invariant($"{sim.Elapsed:R},{a.Air.Altitude:R},{a.Air.Density:R},{a.Air.Temperature:R},{a.Air.Pressure:R},{a.Gravity:R},{lab.Bus.Charge:R},{lab.Bus.Generation:R},{lab.Records.Count},{lab.Sent},{lab.Archive.Points},{sim.Recovery.Phase}"));
            }
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=40;i++)
            {
                if(i==25)view.TriggerStage();
                view.Clock.Seek(SimulationInstant.FromSeconds(begin+i*.25m));
                yield return null;
                if(i%4==0)Trace();
            }
            yield return Wait(6);Shot("Climb");
            view.ResearchPage(1);
            yield return Wait(5);Shot("Cargo");
            view.ResearchPage(-1);
            view.TriggerStage(true);
            yield return Wait(7);Shot("Pod");
            if(!sim.Recovery.Detached)throw new InvalidOperationException("Separation");
            lab.Relay=false;
            lab.Series(K.Densimeter,0);
            if(!lab.Capture(K.Gravimeter))throw new InvalidOperationException("Return instrument");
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
            view.ResearchPage(2,last);
            yield return Wait(7);Shot("Archive");
            view.ResearchPage(3);
            yield return Wait(5);Shot("Discovery");
            view.ResearchPage(2,archive.Items.Last().Data);
            yield return Wait(5);Shot("Sample");
            Trace();
            var replay=new ResearchArchive(path);
            if(replay.Error!=null || replay.Points!=archive.Points || lab.Sent<2 ||
                !replay.Items.Last().Material || !replay.Items.Any(f=>f.Data.kind==K.Gravimeter && f.Returned))
                throw new InvalidOperationException("Research archive mismatch");
            Debug.Log($"Research verified {replay.Items.Count} observations, {replay.Topics} topics, {replay.Points} points");
        }
    }
}
#endif

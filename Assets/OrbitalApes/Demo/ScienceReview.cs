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

        internal void ResearchPage(int id,ScienceReading r=null)
        {
            if(id<0){CloseScience();return;}
            if(!ScienceOpen)OpenScience(false);
            instrument=K.Densimeter;
            intervalChoice=0;
            ChangeSciencePage((LabPage)id,r);
        }
    }

    // Only opt-in development reviews use a disposable profile in the review folder.
    public sealed partial class VenetsReview
    {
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

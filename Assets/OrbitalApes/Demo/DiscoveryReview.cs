#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void DiscoveryExample()
        {
            LoadLab(true);
            ReviewAngle(-29,13);
            FrameVehicle();
        }

        internal void SeeProgram(Discovery d,int field=0)
        {
            if(!ScienceOpen)OpenScience(Payload==null);
            InspectProgram(d);
            branchIndex=field;
        }
    }

    public sealed partial class VenetsReview
    {
        int studyHold=>recordFilm?76:7;
        IEnumerator Exhibit(string key)
        {
            yield return Wait(studyHold);
            Shot(key);
        }

        IEnumerator DiscoveryIntro(ResearchArchive archive)
        {
            yield return Exhibit("Venets");
            view.SelectFacility(2);
            yield return Exhibit("ScienceBuilding");
            view.EnterFacility();
            view.CompleteTransition();
            yield return Exhibit("ScienceHall");
            view.OpenScience(true);
            yield return Exhibit("ScienceArchive");
            var target=archive.Graph.Programs.FirstOrDefault(d=>d.Kind==Q.Density);
            view.SeeProgram(target);
            yield return Exhibit("VenetsMap");
            if(target!=null)
            {
                archive.Choose(target.Id);
                view.SeeProgram(target,5);
                yield return Exhibit("Program");
            }
            view.ResearchPage(-1);
            view.Overview();
            yield return Wait(14);
        }

        IEnumerator ShowResult(Q kind,string key,bool expect=true)
        {
            var a=view.Research;
            var d=a.Graph.Programs.FirstOrDefault(n=>n.Kind==kind && n.Ready);
            if(d==null)throw new InvalidOperationException("No evidence "+kind+" "+a.Error);
            view.SeeProgram(d);
            yield return Exhibit(key+"Trial");
            if(!a.Test(d.Id) || d.Result!=(expect?Verdict.Confirmed:Verdict.Refuted))
                throw new InvalidOperationException(key+" "+d.Conclusion);
            Debug.Log("Discovery "+kind+" "+d.Result+" "+d.Conclusion);
            view.SeeProgram(d);
            yield return Exhibit(key);
        }

        IEnumerator ReviewAtmosphere()
        {
            var a=view.Research;
            var d=a.Graph.Programs.First(n=>n.Kind==Q.Density);
            view.SeeProgram(d);
            yield return Exhibit("Clue");
            a.Choose(d.Id);
            var first=a.Items.First(f=>!f.Studied && f.Data.kind==K.Densimeter);
            view.ResearchPage(2,first.Data);
            yield return Exhibit("Fresh");
            a.Study(first.Data.id);
            view.SeeProgram(d);
            yield return Exhibit("Hypothesis");
            a.StudySeries(first.Data.id);
            view.ResearchPage(2,first.Data);
            yield return Exhibit("Series");
            yield return ShowResult(Q.Uniform,"Negative",false);
            yield return ShowResult(Q.Density,"ProfileKnown");
            yield return ShowResult(Q.Scale,"Scale",false);
            yield return ShowResult(Q.Layers,"Layers");
            yield return ShowResult(Q.Gas,"Gas");
            view.SeeProgram(a.Graph.Programs.First(n=>n.Kind==Q.Habitat),4);
            yield return Exhibit("Bio");
            yield return ShowResult(Q.Habitat,"Window");
            yield return ShowResult(Q.Telemetry,"Protocol");
        }

        IEnumerator RepeatAtmosphere()
        {
            var a=view.Research;
            var study=a.Graph.Programs.First(d=>d.Kind==Q.RepeatProfile);
            if(study.Ready)throw new InvalidOperationException("Validation without analysis");
            var incoming=a.Items.First(n=>n.Data.kind==K.Densimeter && !n.Studied);
            if(a.StudySeries(incoming.Data.id)<3 || !study.Ready)
                throw new InvalidOperationException("Independent profile is incomplete");
            yield return ShowResult(Q.RepeatProfile,"CheckForecast",study.Forecast.MaximumError<=.2);
            var replay=new ResearchArchive(Path.GetFullPath("expedition.log"));
            if(replay.Error!=null || replay.Graph.Find(study.Id)?.Conclusion!=study.Conclusion)
                throw new IOException("Forecast replay");
        }

        IEnumerator CompassReview()
        {
            var lab=view.Payload;
            var sim=view.ContactFlight;
            var a=view.Research;
            if(lab==null || !lab.Capture(K.Magnetometer))throw new InvalidOperationException("Compass payload");
            view.ResearchPage(0,k:K.Magnetometer);
            yield return Exhibit("B0");
            lab.QueueAll();
            lab.Relay=true;
            lab.Series(K.Gravimeter,12);
            view.AutoLaunch();
            view.Clock.SetRate(0);
            for(int i=1;i<=420 && !sim.CanDrift;i++)
            {
                decimal dt=Math.Min(.25m*sim.LaunchLimit,sim.Elapsed<115?1:3);
                if(dt<=0)throw new InvalidOperationException("No coverage");
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+dt));
                yield return null;
                if(i==45)
                {
                    view.ResearchPage(-1);
                    yield return Exhibit("Departure");
                }
                if(sim.Motor.Phase==LaunchPhase.Abort || sim.SurfaceBlocked)break;
            }
            if(!sim.CanDrift || !sim.Switch(PhysicsMode.Rails,view.Snapshot))
                throw new InvalidOperationException($"Compass launch {sim.Elapsed} {sim.Motor.Phase}");
            lab.StopAll();
            var d=a.Graph.Programs.First(n=>n.Kind==Q.Field);
            a.Choose(d.Id);
            view.SeeProgram(d);
            yield return Exhibit("Dipole");
            view.ResearchPage(0,k:K.Magnetometer);
            lab.Relay=false;
            lab.Series(K.Magnetometer,45);
            for(int i=1;i<=150;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+30));
                yield return null;
                if(i==14){yield return Exhibit("Quiet");view.ResearchPage(-1);}
                if(i==61)yield return Exhibit("SurveyOrbit");
            }
            lab.StopAll();
            view.ResearchPage(1);
            yield return Exhibit("Recorder");
            lab.QueueAll();
            for(int i=0;i<200 && lab.Active!=null;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+30));
                yield return null;
            }
            foreach(var f in a.Items)if(!f.Studied)a.StudySeries(f.Data.id);
            Debug.Log($"Research Compass {sim.Elapsed}s sent {lab.Sent}, coverage {d.Source.Coverage} clearance {lab.MagneticClearance}");
            view.ResearchPage(2,d.Source.First);
            yield return Exhibit("FieldReadings");
            yield return ShowResult(Q.Field,"SurveyKnown");
            yield return ShowResult(Q.Polarity,"Polarity");
            if(a.Graph.Programs.Any(n=>n.Kind==Q.Gravity && n.Ready))
                yield return ShowResult(Q.Gravity,"Gravity");
            if(a.Graph.Programs.Any(n=>n.Kind==Q.Economy && n.Ready))
                yield return ShowResult(Q.Economy,"Efficiency");
            File.WriteAllText("B0.tsv",ScienceTable.Tsv(a.Items.Select(f=>f.Data).Where(r=>r.kind==K.Magnetometer).ToList(),a));
            var copy=new ResearchArchive(Path.GetFullPath("expedition.log"));
            if(copy.Error!=null || copy.Graph.Reviewed!=a.Graph.Reviewed)throw new InvalidDataException("Replay");
        }
    }
}
#endif

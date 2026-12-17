#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using OrbitalApes.Celestial;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void ReviewInspect(PartSpec spec)=>Inspect(spec);
        internal void ReviewAngle(float turn,float elevation,float range=0,bool clean=false)
        {
            insideYaw=turn;insidePitch=elevation;hide=clean;
            if(range>0)insideRange=range;
        }
        internal void ReviewPick(int id,bool focus=false)
        {
            PickModule(id);
            if(focus)FrameVehicle(true);
        }
    }

    public sealed partial class VenetsReview
    {
        IEnumerator VehicleReview()
        {
            yield return Wait(18);
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return Wait(15);
            Debug.Log($"Vehicle editor {view.InteriorBuildMs} ms");
            Shot("Workshop");
            if(Arg("-parts"))
            {
                foreach(var p in view.Workbench.Drawing.parts)
                {
                    view.ReviewInspect(p.Spec);
                    view.ReviewAngle(28,p.kind==ModuleKind.Shield?-35:p.Spec.Motor?-15:11,0,p.kind!=ModuleKind.Shield);
                    yield return Wait(4);
                    Shot(p.Spec.Code);
                    if(p.kind==ModuleKind.Shield)
                    {
                        view.ReviewAngle(5,-57,0,true);yield return Wait(3);Shot("Tiles");
                    }
                }
                view.ReviewInspect(null);view.ReviewPick(6,true);
                yield return Wait(3);Shot("Adapter");
                view.FrameVehicle();
                view.ReviewAngle(-22,13,39,true);
                yield return Wait(6);Shot("Bay");
                yield break;
            }
            if(!view.RollOut())throw new InvalidOperationException(view.BuildIssue);
            yield return Wait(32);Shot("Pad");
            var sim=view.ContactFlight;
            decimal begin=view.Snapshot.Instant.Total;
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=180;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(begin+i/20m));
                yield return null;
                if(i==63 || i==116 || i==140 || i==170)
                {
                    yield return end;
                    Shot("Burn"+i);
                    Debug.Log($"Vehicle {i} {sim.Elapsed} stage {sim.StageIndex} {sim.Clearance} m {sim.Thrust} N");
                }
                if(i==120)view.TriggerStage();
            }
            if(sim.StageIndex!=1 || !sim.Motor.Released || sim.Thrust<=0)
                throw new InvalidOperationException("Staging");
            view.TriggerStage(true);
            yield return Wait(5);Shot("Pod");
            if(!sim.Recovery.Detached)throw new InvalidOperationException("Capsule");
            Debug.Log("Vehicle verified");
        }
    }
}
#endif

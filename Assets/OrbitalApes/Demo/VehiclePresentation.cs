using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Planets;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        VehicleAssets flightKit;
        Transform discarded;
        int displayedStage;
        UniversalArc discardArc;

        public void TriggerStage(bool escape=false)
        {
            if(!LaunchLab || ContactFlight.Vehicle==null)return;
            var s=ContactFlight;
            if(!s.Stage(Snapshot,escape))
            {
                flightNote="Отделение недоступно на опоре или в режиме возвращения";
                return;
            }
            flightNote=null;uiDirty=true;
        }

        void Relaunch()
        {
            var s=ContactFlight;
            if(s.Vehicle==null){RunLaunch();return;}
            var model=s.Vehicle;
            var site=s.Stand;
            ReleaseProbes();
            Clock.SetRate(0);Clock.Seek(Snapshot.Instant);
            Ground=new TerrainColliders(elyria.Atlas);
            StartRocket(ProbeFlight.OnPad(Snapshot,earth,Ground,site,vehicle:model));
            uiDirty=true;
        }

        void ClearDiscard()
        {
            if(!discarded)return;
            discarded.gameObject.SetActive(false);
            Destroy(discarded.GetComponent<MeshFilter>().sharedMesh);
            Destroy(discarded.gameObject);discarded=null;
        }

        void PresentStages(ProbeFlight sim)
        {
            if(displayedStage!=sim.StageIndex)
            {
                ClearDiscard();
                if(sim.StageIndex>0 && sim.DiscardedKg>0)
                {
                    var prior=sim.Vehicle.Stages[sim.StageIndex-1];
                    var released=prior.Parts.Where(p=>!sim.Stack.Parts.Contains(p));
                    var origin=prior.AxisOrigin+Vector3.up*(float)sim.DiscardBase;
                    discarded=Model("Отделённая ступень",flightKit.Combine(released,origin,prior.Parts),flightKit.Paint);
                    discardArc=new UniversalArc(sim.Discard,Catalogue[earth].Mu,sim.CutInstant);
                }
                displayedStage=sim.StageIndex;
                Destroy(hardware);
                hardware=flightKit.Combine(sim.Stack.Parts,sim.Stack.AxisOrigin);
                satellite.GetComponent<MeshFilter>().sharedMesh=hardware;
                uiDirty=true;
            }
            if(!discarded)return;
            // Short visual coast only; discard is not promoted to an active vessel.
            double age=(double)(Snapshot.Instant.Total-sim.CutInstant.Total);
            bool show=CloseProbe && age>=0 && age<12 && !sim.Recovery.Detached;
            discarded.gameObject.SetActive(show);
            if(!show)return;
            if(!discardArc.TryAt(Snapshot.Instant,out var state)){discarded.gameObject.SetActive(false);return;}
            var inv=Quaternion.Inverse(transform.rotation);
            discarded.localPosition=inv*Float(Snapshot[earth].Position-Eye.Global+state.Position);
            discarded.localRotation=inv*Orient(sim.CutAxes)*Quaternion.Euler(90,0,0);
        }

        Mesh PodMesh(VehicleStage stage)=>flightKit.Combine(
            stage.Parts.Where(p=>p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute || p.kind==ModuleKind.Shield),
            stage.AxisOrigin+Vector3.up*(float)stage.PodCentre);
    }
}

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
        readonly System.Collections.Generic.List<(Transform body,Vector3 velocity)> dropped=new();
        int displayedStage;
        UniversalArc discardArc;

        bool stagingLocked;
        void ToggleStagingLock(){stagingLocked=!stagingLocked;uiDirty=true;}

        void AdvanceSequence()
        {
            var sim=ContactFlight;
            if(!LaunchLab || sim?.Vehicle==null || stagingLocked || sim.NextEvent<0)return;
            if(!sim.Motor.Released)
            {
                if(!sim.Orders.Ignition && sim.Motor.Spool==0)
                {
                    var orders=sim.Orders;
                    orders.Ignition=true;orders.Clamp=false;
                    if(orders.Throttle==0)orders.Throttle=1;
                    sim.Command(Snapshot,orders);
                    Clock.SetRate(1);
                }
            }
            else if(!sim.ExecuteEvent(Snapshot))
            {
                flightNote="До отделения нужен отрыв не менее 5 м";
                return;
            }
            flightNote=null;uiDirty=true;
        }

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

        // Reuse a single procedural stream mesh and its pressure-dependent
        // material. The old rocket and the central engine still own one light.
        readonly System.Collections.Generic.List<Transform> extraJets=new();
        void ProjectJets(VehicleStage stage,MotorState motor)
        {
            var filter=jet.GetComponent<MeshFilter>();
            var renderer=jet.GetComponent<MeshRenderer>();
            var engines=motor.Feed?.Engines??stage.Engines;
            if(engines.Count==0){jet.gameObject.SetActive(false);return;}
            for(int i=1;i<engines.Count;i++)
            {
                if(i>extraJets.Count)
                {
                    var obj=new GameObject("Сопло "+i,typeof(MeshFilter),typeof(MeshRenderer));
                    obj.transform.SetParent(jet,false);
                    obj.GetComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;
                    extraJets.Add(obj.transform);
                }
                var plume=extraJets[i-1];
                var copy=plume.GetComponent<MeshFilter>();
                if(copy.sharedMesh!=filter.sharedMesh)copy.sharedMesh=filter.sharedMesh;
            }
            for(int j=0;j<extraJets.Count;j++)extraJets[j].gameObject.SetActive(j+1<engines.Count);
            var first=engines[0];
            float Width(VehiclePart p)=>p.kind==ModuleKind.MotorS?.69f:1;
            var firstOffset=first.Bottom-stage.AxisOrigin;
            jet.localPosition=satellite.localPosition+satellite.localRotation*firstOffset;
            jet.localScale=new Vector3(Width(first),Width(first),1);
            for(int i=1;i<engines.Count;i++)
            {
                var plume=extraJets[i-1];
                var engine=engines[i];
                plume.position=satellite.TransformPoint(engine.Bottom-stage.AxisOrigin);
                float size=Width(engine)/Width(first);
                plume.localScale=new Vector3(size,size,1);
            }
        }

        void ClearDiscard()
        {
            foreach(var (body,_) in dropped)
            {
                body.gameObject.SetActive(false);
                Destroy(body.GetComponent<MeshFilter>().sharedMesh);
                Destroy(body.gameObject);
            }
            dropped.Clear();
        }

        void DropHardware(VehicleStage prior,VehicleStage kept,float centre)
        {
            var origin=prior.AxisOrigin+Vector3.up*centre;
            var released=prior.Parts.Where(p=>!kept.Parts.Contains(p)).ToList();
            void Drop(System.Collections.Generic.List<VehiclePart> parts,Vector3 kick)
            {
                var shell=flightKit.Combine(parts,origin,prior.Parts);
                var body=Model("Отделённая ступень",shell,flightKit.Paint);
                var properties=new MaterialPropertyBlock();
                properties.SetVector("_Motor",Vector4.zero);
                body.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
                dropped.Add((body,kick));
            }
            var cluster=new VehicleDrawing{parts=released};
            foreach(var p in released.Where(q=>q.kind==ModuleKind.Radial).ToArray())
            {
                var branch=cluster.Branch(p.id);
                Drop(branch,p.rotation*Vector3.right*1.6f);
                foreach(var q in branch)released.Remove(q);
            }
            if(released.Count>0)Drop(released,Vector3.zero);
        }

        void PresentStages(ProbeFlight sim)
        {
            if(displayedStage!=sim.StageIndex)
            {
                ClearDiscard();
                if(sim.StageIndex>0 && sim.DiscardedKg>0)
                {
                    DropHardware(sim.Vehicle.Stages[sim.StageIndex-1],sim.Stack,(float)sim.DiscardBase);
                    discardArc=new UniversalArc(sim.Discard,Catalogue[earth].Mu,sim.CutInstant);
                }
                displayedStage=sim.StageIndex;
                Destroy(hardware);
                hardware=flightKit.Combine(sim.Stack.Parts,sim.Stack.AxisOrigin);
                satellite.GetComponent<MeshFilter>().sharedMesh=hardware;
                uiDirty=true;
            }
            if(dropped.Count==0)return;
            // Group COM follows its two-body arc. Short-lived visual offsets
            // represent the opposed D2 springs, without persistent debris.
            double age=(double)(Snapshot.Instant.Total-sim.CutInstant.Total);
            if(age>12 || sim.Recovery.Detached){ClearDiscard();return;}
            bool show=CloseProbe && age>=0;
            if(!discardArc.TryAt(Snapshot.Instant,out var state))show=false;
            var inv=Quaternion.Inverse(transform.rotation);
            var position=inv*Float(Snapshot[earth].Position-Eye.Global+state.Position);
            var axes=inv*Orient(sim.CutAxes)*Quaternion.Euler(90,0,0);
            foreach(var (body,velocity) in dropped)
            {
                body.gameObject.SetActive(show);
                if(show)body.SetLocalPositionAndRotation(position+axes*(velocity*(float)age),axes);
            }
        }

        Mesh PodMesh(VehicleStage stage)=>flightKit.Combine(
            stage.Parts.Where(p=>p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute || p.kind==ModuleKind.Shield),
            stage.AxisOrigin+Vector3.up*(float)stage.PodCentre);
    }
}

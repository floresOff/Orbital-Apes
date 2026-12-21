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
        int displayedStage;

        bool stagingLocked;
        void ToggleStagingLock()
        {
            stagingLocked=!stagingLocked;
            if(stagingLocked && duties.Active(Specialty.Pilot))
            {
                ClearDuty(Specialty.Pilot);
                FlightMessage("Защита ступеней   ·   автоспуск на 150 м отменён");
            }
            uiDirty=true;
        }

        bool AllowStageInput()
        {
            if(!stagingLocked)return true;
            FlightMessage("Ступени защищены. Сними защиту у номера ступени.");
            return false;
        }

        void AdvanceSequence()
        {
            var sim=ContactFlight;
            if(!LaunchLab || sim?.Vehicle==null || !AllowStageInput() || sim.NextEvent<0)return;
            if(sim.Motor.Released)GuardData();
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
            if(sim.Recovery.Detached)ClearDuty(Specialty.Pilot|Specialty.Engineer);
            SyncPayload();
            flightNote=null;uiDirty=true;
        }

        public void TriggerStage(bool escape=false)
        {
            if(!LaunchLab || ContactFlight.Vehicle==null || !AllowStageInput())return;
            var s=ContactFlight;
            GuardData();
            if(!s.Stage(Snapshot,escape))
            {
                flightNote="Отделение недоступно на опоре или в режиме возвращения";
                return;
            }
            if(s.Recovery.Detached)ClearDuty(Specialty.Pilot|Specialty.Engineer);
            SyncPayload();
            flightNote=null;uiDirty=true;
        }

        void Relaunch()
        {
            var s=ContactFlight;
            if(s.Vehicle==null){RunLaunch();return;}
            var model=s.Vehicle;
            var site=s.Stand;
            var name=flightName;
            ReleaseProbes();
            Clock.SetRate(0);Clock.Seek(Snapshot.Instant);
            Ground=new TerrainColliders(elyria.Atlas);
            StartRocket(ProbeFlight.OnPad(Snapshot,earth,Ground,site,vehicle:model),name:name);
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

        void PresentStages(ProbeFlight sim)
        {
            if(displayedStage!=sim.StageIndex)
            {
                displayedStage=sim.StageIndex;
                Destroy(hardware);
                hardware=flightKit.Combine(sim.Stack.Installed,sim.Stack.AxisOrigin,flight:true,controls:Payload,mechanisms:sim.Stack);
                satellite.GetComponent<MeshFilter>().sharedMesh=hardware;
                uiDirty=true;
            }
            ProjectSections(sim);
        }

        Mesh PodMesh(VehicleStage stage)=>flightKit.Combine(
            stage.Parts.Where(stage.IsReturned),
            stage.AxisOrigin+Vector3.up*(float)stage.PodCentre,controls:Payload,mechanisms:stage);
    }
}

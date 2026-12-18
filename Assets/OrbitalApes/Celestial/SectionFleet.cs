using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    public sealed partial class ProbeFlight
    {
        readonly List<LooseSection> debris=new();
        ModuleSpan[] liveShape;
        public IReadOnlyList<LooseSection> Debris=>debris;
        public int DebrisRevision {get;private set;}
        public SectionContact VehicleStrike {get;private set;}
        public double CollisionDamage {get;private set;}
        public bool Wrecked=>CollisionDamage>=1;
        public event Action<SectionContact> Strike;

        void ClearSections()
        {
            if(debris.Count>0)DebrisRevision++;
            debris.Clear();
            CollisionDamage=0;
            VehicleStrike=default;
            liveShape=null;
        }

        // If a line releases several disconnected subtrees, each one obtains
        // its own trajectory. Membership is by part ID, also after reprogramming.
        internal static List<List<VehiclePart>> Groups(List<VehiclePart> parts)
        {
            var set=new HashSet<int>(parts.Select(p=>p.id));
            var drawing=new VehicleDrawing{parts=parts};
            var groups=new List<List<VehiclePart>>();
            foreach(var p in parts)
                if(!set.Contains(p.parent))groups.Add(drawing.Branch(p.id));
            return groups;
        }

        void Shed(int stage,VehicleStage old,in MotorState source,SimulationInstant time,
            Cartesian centre,double baseY,ref AirNode retained,bool capsule)
        {
            if(old==null)return;
            var parts=capsule?old.Installed.Where(p=>!old.IsReturned(p)).ToList():
                old.Installed.Where(p=>!Stack.Installed.Any(q=>q.id==p.id)).ToList();
            // The ring and payload can be released in the same row. Only a
            // fired panel flies free, otherwise it stays with its discarded base.
            bool Opening(VehiclePart p)=>!capsule && p.Leaf!=null && old.Opens(p.parent);
            var groups=Groups(parts.FindAll(p=>!Opening(p)));
            foreach(var p in parts)if(Opening(p))groups.Add(new List<VehiclePart>{p});
            var origin=old.AxisOrigin+V.up*(float)baseY;
            double mass=0;
            double3 offset=0,net=0;
            int first=debris.Count;
            var axes=retained.Axes;
            foreach(var group in groups)
            {
                var chunk=new LooseSection(stage,time,group,LooseSection.Contents(group,source),old.Installed);
                var r=math.mul(axes,ModuleSpan.VehicleAxes(chunk.Origin-origin));
                var spring=double3.zero;
                if(Opening(group[0]))
                    spring=math.mul(axes,ModuleSpan.VehicleAxes(group[0].rotation*V.right))*3.8;
                foreach(var ring in group)
                {
                    if(ring.kind!=ModuleKind.Radial)continue;
                    spring=math.mul(axes,ModuleSpan.VehicleAxes(ring.rotation*V.right))*1.6;
                    break;
                }
                mass+=chunk.Mass;
                offset+=r*chunk.Mass;
                net+=spring*chunk.Mass;
                // With a centred separation, opposite springs cancel. A single
                // booster pushes back on the core as well as moving outwards.
                chunk.State=new AirNode(centre.Position+r,centre.Velocity+spring,axes,
                    retained.Spin,retained.Heat);
                debris.Add(chunk);
            }
            if(first==debris.Count)return;
            var recoil=capsule?double3.zero:net/source.Mass.Mass;
            offset/=mass;
            for(int i=first;i<debris.Count;i++)
            {
                var block=debris[i];
                var node=block.State;
                var r=node.Position-centre.Position-offset;
                var drift=math.cross(retained.Spin,r);
                var velocity=node.Velocity+drift-recoil;
                double rate=Opening(block.Parts[0])?math.min(.14,.64/math.max(1,block.Extent)):.12;
                var spin=retained.Spin+math.cross(axes.c2,node.Velocity-centre.Velocity)*rate;
                block.State=new AirNode(node.Position,velocity,axes,spin,node.Heat);
            }
            if(!capsule)
            {
                retained=retained.WithMotion(new Cartesian(retained.Position,retained.Velocity-recoil));
                Discard=new Cartesian(centre.Position,centre.Velocity+net/mass-recoil);
            }
            DebrisRevision++;
            liveShape=null;
        }

        void ShedBus(SimulationInstant time,ref AirNode pod,in MotorState source,in RecoveryState recovery)
        {
            if(Vehicle==null || recovery.DiscardMass<=0)return;
            var m=source.Mass;
            double baseY=m.Centre-(Stack.PodCentre-m.Centre)*recovery.Mass/recovery.DiscardMass;
            Shed(StageIndex,Stack,source,time,new Cartesian(recovery.DiscardPosition,recovery.DiscardVelocity),
                baseY,ref pod,true);
        }

        // Break only along the actual module joints. The parent is replaced by
        // its pieces once. Ruptured tanks vent the remaining propellant.
        // A single module remains a damaged piece.
        void BreakSection(int index,SimulationInstant end)
        {
            var source=debris[index];
            var impact=source.Strike;
            var start=source.State;
            var n=impact.Normal;
            bool surface=impact.Target is ContactTarget.Rock or ContactTarget.Sea;
            var drift=surface?math.cross(BodyRotation.At(primary,impact.Time).Spin,impact.Position):start.Velocity;
            double burst=math.min(24,.07*impact.Speed+(impact.Ignited?8:1));
            if(impact.Target==ContactTarget.Sea)burst*=.68;
            var groups=source.Parts;
            int seed=groups[0].id;
            int main=0;
            for(int i=1;i<groups.Count;i++)
                if(groups[i].Spec.Dry>groups[main].Spec.Dry)main=i;
            for(int i=0;i<groups.Count;i++)
            {
                var p=groups[i];
                var single=new LooseSection(source.SourceStage,impact.Time,new List<VehiclePart>{p},
                    new[]{0d},Vehicle.Stages[source.SourceStage].Installed,true);
                var arm=math.mul(start.Axes,ModuleSpan.VehicleAxes(single.Origin-source.Origin));
                double angle=(seed+p.id*2.39996323);
                var scatter=math.mul(start.Axes,new double3(math.cos(angle),math.sin(angle),.45*math.sin(3*angle)));
                var kick=scatter*burst;
                if(surface)kick+=(.3*burst+math.abs(math.dot(kick,n))-math.dot(kick,n))*n;
                var velocity=drift+kick+math.cross(start.Spin,arm);
                var spin=start.Spin+math.cross(scatter,start.Axes.c2)*math.min(5,burst*.4);
                single.State=new AirNode(start.Position+arm,velocity,start.Axes,spin,start.Heat);
                // One effect per rupture, regardless of the number of parts.
                if(i==main)single.Breakup=impact;
                single.Fly(primary,Terrain,end);
                if(i==main)debris[index]=single;else debris.Add(single);
            }
            DebrisRevision++;
        }

        void TravelSections(SimulationInstant end)
        {
            int count=debris.Count;
            for(int i=0;i<count;i++)
            {
                var block=debris[i];
                if(block.Instant.Total>=end.Total)continue;
                var before=block.Strike;
                block.Fly(primary,Terrain,end);
                if(block.Strike.Target!=ContactTarget.None && !block.Strike.Time.Equals(before.Time))
                    Strike?.Invoke(block.Strike);
                if(block.CanSplit)BreakSection(i,end);
            }
        }
    }
}

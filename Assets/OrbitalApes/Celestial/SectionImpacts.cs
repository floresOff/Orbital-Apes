using System;
using System.Linq;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class ProbeFlight
    {
        double liveRadius;
        bool podShape;

        void PrepareHull()
        {
            if(liveShape!=null && podShape==recoveryKnot.Detached)return;
            podShape=recoveryKnot.Detached;
            var stage=Stack;
            var hull=new System.Collections.Generic.List<ModuleSpan>(stage.Installed.Count);
            foreach(var p in stage.Installed)
                if(!podShape || stage.IsReturned(p))
                    ModuleSpan.AddHull(hull,p,stage.AxisOrigin,stage.Installed);
            liveShape=hull.ToArray();
            liveRadius=0;
            foreach(var beam in liveShape)liveRadius=math.max(liveRadius,beam.SupportExtent);
        }

        // For each released group, wait for real geometric clearance at the
        // attachment before accepting a return strike. No timed immunity.
        bool Recontact(LooseSection bit,in AirNode was,in AirNode before,ref AirNode ship,
            SimulationInstant from,SimulationInstant until,double centre,double mass,double inertia)
        {
            var now=bit.State;
            var a=was.Position-before.Position;
            var b=now.Position-ship.Position;
            double radius=liveRadius+math.abs(centre)+bit.Extent;
            double reach=radius+math.distance(a,b);
            if(math.lengthsq(a)>reach*reach){bit.Cleared=true;return false;}
            double first=double.PositiveInfinity;
            double3 normal=0,point=0;
            bool separate=true;
            for(int i=0;i<bit.Hull.Count;i++)
            {
                var oldBody=bit.Hull[i].World(was);
                var newBody=bit.Hull[i].World(now);
                foreach(var beam in liveShape)
                {
                    var x=beam.World(before,centre);
                    var y=beam.World(ship,centre);
                    if(!bit.Cleared && oldBody.Clearance(x)<1e-5)separate=false;
                    if(!oldBody.Sweep(newBody,x,y,out double t,out var n,out var hit) || t>=first)continue;
                    first=t;normal=n;point=hit;
                }
            }
            if(separate)bit.Cleared=true;
            if(!double.IsFinite(first))return false;
            var shipArm=point-math.lerp(before.Position,ship.Position,first);
            var partArm=point-math.lerp(was.Position,now.Position,first);
            var relative=now.Velocity+math.cross(now.Spin,partArm)-ship.Velocity-math.cross(ship.Spin,shipArm);
            double closing=-math.dot(relative,normal);
            if(closing<=.03 || (!bit.Cleared && closing<.4))return false;
            var shipAxis=math.cross(shipArm,normal);
            var partAxis=math.cross(partArm,normal);
            double inverse=1/bit.Mass+1/mass+math.lengthsq(partAxis)/bit.Shape.Inertia+math.lengthsq(shipAxis)/inertia;
            double magnitude=1.09*closing/inverse;
            var impulse=normal*magnitude;
            ship=new AirNode(ship.Position,ship.Velocity-impulse/mass,ship.Axes,
                ship.Spin-shipAxis*(magnitude/inertia),ship.Heat);
            bit.State=new AirNode(now.Position,now.Velocity+impulse/bit.Mass,now.Axes,
                now.Spin+partAxis*(magnitude/bit.Shape.Inertia),now.Heat);
            bit.CoastArc=null;
            bit.Cleared=false;
            var time=SimulationInstant.FromSeconds(from.Total+(until.Total-from.Total)*(decimal)first);
            bit.Strike=new SectionContact(ContactTarget.Vehicle,time,point,normal,closing,1/inverse,bit.Fuel);
            if(bit.Strike.Ruptured)bit.Breakup=bit.Strike;
            return true;
        }

        void Hurt(SectionContact hit,double kg)
        {
            double limit=hit.Target==ContactTarget.Sea?19:12;
            // Relative energy against the impacted craft, so a light cover does
            // not automatically destroy a heavy launcher even if the cover tears.
            double load=hit.Energy/(.5*kg*limit*limit);
            VehicleStrike=hit;
            double delta=math.max(0,load-.04)/.96;
            CollisionDamage=math.saturate(CollisionDamage+delta);
            if(trialRecovery.Detached)
            {
                trialRecovery.Hull.Damage=math.saturate(trialRecovery.Hull.Damage+delta);
                if(trialRecovery.Hull.Failed)
                {
                    trialRecovery.Phase=ReturnPhase.Failed;
                    trialRecovery.Cues|=RecoveryCue.Failure;
                }
            }
            if(!Wrecked)return;
            trialMotor.Spool=0;
            trialMotor.Phase=LaunchPhase.Hand;
            Orders.Ignition=Orders.Clamp=false;
            Orders.Throttle=0;
            Orders.Assist=Sas.Manual;
            Orders.Stick=default;
            Cue?.Invoke(RecoveryCue.Hard|RecoveryCue.Failure);
        }

        void LoseVehicle(in AirNode ship,SimulationInstant at)
        {
            var stage=Stack;
            var parts=stage.Installed.Where(p=>!trialRecovery.Detached || stage.IsReturned(p)).ToList();
            var loss=new LooseSection(StageIndex,at,parts,LooseSection.Contents(parts,trialMotor),stage.Installed);
            loss.State=ship;
            var strike=VehicleStrike;
            loss.Strike=loss.Breakup=new SectionContact(strike.Target,strike.Time,strike.Position,
                strike.Normal,strike.Speed,loss.Mass,loss.Fuel);
            debris.Add(loss);
            DebrisRevision++;
            if(loss.CanSplit)BreakSection(debris.Count-1,at);
        }

        // Only called after GroundStep accepted a complete knot. Trial contact
        // searches and partial frames cannot create a new fragment or explosion.
        void StepSections(SimulationInstant start,SimulationInstant end,ref Cartesian node)
        {
            if(Wrecked){TravelSections(end);return;}
            if(!trialMotor.Released || Stack==null || trialRecovery.Detached!=recoveryKnot.Detached)
            {if(debris.Count>0)TravelSections(end);return;}
            PrepareHull();
            var previous=airKnot.WithMotion(cursor);
            var ship=trialNode.WithMotion(node);
            var stats=trialMotor.Mass;
            double centre=podShape?Stack.PodCentre:stats.Centre;
            double kg=podShape?trialRecovery.Mass:stats.Mass;
            double inertia=podShape?Aircraft.Inertia:stats.Side;
            int count=debris.Count;
            for(int i=0;i<count;i++)
            {
                var part=debris[i];
                var before=part.State;
                var state=part.Phase;
                var last=part.Strike;
                part.Fly(primary,Terrain,end);
                if(!Wrecked && state==SectionState.Free && part.Phase==SectionState.Free && !part.CanSplit &&
                    Recontact(part,before,previous,ref ship,start,end,centre,kg,inertia))
                    Hurt(part.Strike,kg);
                if(part.Strike.Target!=ContactTarget.None &&
                    (!part.Strike.Time.Equals(last.Time) || part.Strike.Target!=last.Target))
                    Strike?.Invoke(part.Strike);
                if(part.CanSplit)BreakSection(i,end);
            }
            if(!Wrecked && !podShape && math.length(previous.Position)-primary.Radius<30000+liveRadius &&
                LooseSection.Touch(primary,Terrain,start,end,previous,ship,liveShape,liveRadius+math.abs(centre),
                    centre,out var contact,kg,0,out _) && contact.Speed>2.4)
            {
                Hurt(contact,kg);
                Strike?.Invoke(contact);
            }
            if(Wrecked) LoseVehicle(ship,end);
            trialNode=ship;
            node=ship.Motion;
        }
    }
}

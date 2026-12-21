using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const string FlightSlot="Aurelis.probe.1";

        // JsonUtility decimal conversion need not round-trip the last bit of
        // a double. Store raw binary64 words, including the orientation basis.
        [Serializable] struct VectorBits
        {
            public long x,y,z;
            public static implicit operator VectorBits(double3 v)=>new(){x=math.aslong(v.x),y=math.aslong(v.y),z=math.aslong(v.z)};
            public static implicit operator double3(VectorBits v)=>new(math.asdouble(v.x),math.asdouble(v.y),math.asdouble(v.z));
        }
        [Serializable] struct BasisBits
        {
            public VectorBits x,y,z;
            public static implicit operator BasisBits(double3x3 a)=>new(){x=a.c0,y=a.c1,z=a.c2};
            public static implicit operator double3x3(BasisBits a)=>new(a.x,a.y,a.z);
        }
        [Serializable] sealed class ShipRecord
        {
            public string id,centre;
            public double mass,step;
            public VectorBits position,velocity,spin;
            public BasisBits axes;
            public PhysicsMode mode;
            public FlightStatus status;
            public bool multiple;
            public long segment,seconds;
            public int nanos,segmentNanos,revision,steps;
            public VectorBits origin,drift,node,rate,angular,temperatures;
            public BasisBits orientation;
            public ContactPhase support;
            public VectorBits hitPoint,hitNormal,hitVelocity,hitImpulse;
            public long hitTime;
            public int hitFraction;
        }
        [Serializable] sealed class Record
        {
            public string revision;
            public int model;
            public Trial trial;
            public LandingTest landing;
            public int contactVersion,airVersion,rocketVersion;
            public string vehicle,blueprint,bindings,science,looseSections,displayName,excursion,ticket;
            public CrewSchedule crew;
            public int stage,commandRow;
            public long[] tankStart;
            public bool lit,clamp,released,spent,waiting,stageLock;
            public Sas assist;
            public string targetBody;
            public VectorBits bore;
            public LaunchPhase program;
            public RecoveryState recovery;
            public float hatchFraction;
            public bool hatchOpen;
            public VectorBits stand,motor,shape,stick,engine;
            public BasisBits hold;
            public AirTrial scenario;
            public ContactPhase phase;
            public long strike;
            public int subsecond;
            public VectorBits point,normal,incoming,impulse;
            public bool multi,automatic;
            public int index,reference;
            public long epoch,instant;
            public int nanos,fraction;
            public double speed;
            public ShipRecord[] ships;
        }

        public string CaptureFlight()
        {
            var record=new Record{revision=Snapshot.Revision,model=ProbeFlight.ModelVersion,trial=Experiment,
                multi=MultiCheck,automatic=autoReference,index=choice,reference=reference,
                epoch=ActiveProbeOrigin.Seconds,nanos=ActiveProbeOrigin.Nanos,
                instant=Snapshot.Instant.Seconds,fraction=Snapshot.Instant.Nanos,speed=customSpeed,
                ships=new ShipRecord[probes.Length]};
            for(int i=0;i<probes.Length;i++)
            {
                var sim=probes[i].Physics;
                var s=sim.State;
                var begin=sim.Field.Multiple?sim.Initial:sim.Arc.Initial;
                record.ships[i]=new ShipRecord{id=s.Id,centre=Catalogue[s.Primary].Id,mass=s.Kilograms,
                    spin=s.AngularVelocity,axes=s.Attitude,position=s.Barycentric.Position,velocity=s.Barycentric.Velocity,
                    seconds=s.Instant.Seconds,nanos=s.Instant.Nanos,step=sim.Step,mode=sim.Mode,status=s.Status,
                    multiple=sim.Field.Multiple,revision=sim.Revision,segment=sim.SegmentStart.Seconds,
                    segmentNanos=sim.SegmentStart.Nanos,origin=begin.Position,drift=begin.Velocity,
                    steps=sim.Steps,node=sim.Committed.Position,rate=sim.Committed.Velocity};
                if(LaunchLab)
                {
                    var m=sim.MotorKnot;
                    var cmd=sim.Orders;
                    SyncPayload();
                    record.rocketVersion=sim.Vehicle==null?1:Payload==null?3:4;
                    record.science=Payload?.Save();
                    record.looseSections=sim.SaveSections();
                    record.vehicle=sim.Vehicle==null?"OA-R1.1":"OA-VE.1";
                    record.blueprint=sim.Vehicle?.Blueprint;
                    record.bindings=JsonUtility.ToJson(flightActions);
                    record.displayName=flightName;
                    record.ticket=programTicket;
                record.crew=duties;
                    record.stage=sim.StageIndex;
                    if(m.Feed!=null)
                    {
                        record.commandRow=m.Feed.Row;
                        record.tankStart=m.Feed.Save();
                    }
                    record.waiting=m.Waiting;
                    record.stageLock=sim.Vehicle!=null && stagingLocked;
                    record.recovery=sim.RecoveryKnot;
                record.hatchFraction=hatchFraction;record.hatchOpen=hatchOpen;
                if(fieldKit!=null)record.excursion=fieldKit.Encode();
                    record.stand=sim.Stand;
                    record.lit=cmd.Ignition;record.clamp=cmd.Clamp;record.assist=cmd.Assist;
                    record.hold=cmd.Hold;record.stick=cmd.Stick;
                    if(cmd.Assist==Sas.Track){record.targetBody=Catalogue[cmd.TargetBody].Id;record.bore=cmd.Bore;}
                    record.released=m.Released;record.spent=m.Spent;record.program=m.Phase;
                    record.motor=new double3(m.Fuel,m.Spool,cmd.Throttle);
                    var mass=sim.Motor.Mass;
                    record.shape=new double3(mass.Centre,mass.Side,mass.Roll);
                    record.engine=new double3(sim.Engine.SeaIsp,sim.Engine.VacuumIsp,sim.Engine.Flow);
                    var x=sim.AirKnot;
                    var q=record.ships[i];
                    q.orientation=x.Axes;
                    q.angular=x.Spin;
                    q.temperatures=new double3(x.Heat.Surface,x.Heat.Core,x.Heat.Absorbed);
                }
                if(AirLab)
                {
                    record.airVersion=1;
                    record.scenario=AirCase;
                    var q=record.ships[i];
                    var x=sim.AirKnot;
                    q.orientation=x.Axes;
                    q.angular=x.Spin;
                    q.temperatures=new double3(x.Heat.Surface,x.Heat.Core,x.Heat.Absorbed);
                    q.support=sim.Phase;
                    var impact=sim.LastImpact;
                    q.hitTime=impact.Instant.Seconds;
                    q.hitFraction=impact.Instant.Nanos;
                    q.hitPoint=impact.Point;q.hitNormal=impact.Normal;
                    q.hitVelocity=impact.RelativeVelocity;q.hitImpulse=impact.Impulse;
                }
            }
            if(GroundTrial)
            {
                record.contactVersion=1;
                record.landing=Landing;
                record.phase=ContactFlight.Phase;
                var hit=ContactFlight.LastImpact;
                record.strike=hit.Instant.Seconds;
                record.subsecond=hit.Instant.Nanos;
                record.point=hit.Point;
                record.normal=hit.Normal;
                record.incoming=hit.RelativeVelocity;
                record.impulse=hit.Impulse;
            }
            return JsonUtility.ToJson(record);
        }

        public void SaveFlight()
        {
            if(Career!=null)
            {
                if(!CheckpointProgram())flightNote=programMessage;
                return;
            }
            PlayerPrefs.SetString(FlightSlot,CaptureFlight());
            PlayerPrefs.Save();
        }

        public bool LoadFlight()
        {
            bool ok=HasFlightSave && RestoreFlight(Career==null?PlayerPrefs.GetString(FlightSlot):Career.Probe);
            if(!ok) flightNote="Нет совместимого сохранения";
            return ok;
        }

        bool RestoreRocket(Record r,OrbitBerth waking=null)
        {
            bool modular=(r.rocketVersion is 2 or 3 or 4) && r.vehicle=="OA-VE.1";
            if(waking!=null)
            {
                if(!modular || Career?.Berthed(waking.Launch)!=waking || r.ticket!=waking.Ticket)return false;
            }
            else if(!string.IsNullOrEmpty(r.ticket) && (!modular || Career?.OwnsFlight(r.ticket)!=true))return false;
            if(!modular && (r.rocketVersion!=1 || r.vehicle!="OA-R1.1" || r.stage!=0 || !string.IsNullOrEmpty(r.blueprint)) || r.revision!=Catalogue.Revision ||
                r.model!=ProbeFlight.ModelVersion || r.ships?.Length!=1 || r.trial!=Trial.Landing ||
                r.contactVersion!=1 || r.index!=0 || r.airVersion!=0 || r.multi) return false;
            var q=r.ships[0];
            if(q==null || q.id!=(r.recovery.Detached?"OA-C1":modular?"OA-VE":"OA-R1") || q.centre!="elyria" || q.multiple || q.step!=.02 ||
                q.seconds!=r.instant || q.nanos!=r.fraction) return false;
            var epoch=new SimulationInstant(r.epoch,r.nanos);
            var instant=new SimulationInstant(r.instant,r.fraction);
            var date=CelestialEphemeris.EvaluateAll(Catalogue,instant);
            var origin=CelestialEphemeris.EvaluateAll(Catalogue,epoch);
            // Build the same surface the saved flight touched, even on a cold load.
            // Only commit that district to the visible scene once validation succeeds.
            bool district=Venets.IsPad(r.stand);
            var ground=new TerrainColliders(elyria.Atlas,district);
            try
            {
                var vehicle=modular?VehiclePlan.Prepare(VehicleDrawing.Decode(r.blueprint)):null;
                ActionDeck bindings=null;
                if(!string.IsNullOrEmpty(r.bindings))
                {
                    bindings=JsonUtility.FromJson<ActionDeck>(r.bindings);
                    if(bindings==null)return false;
                    bindings.Validate(vehicle?.Stages[0].Parts??Array.Empty<VehiclePart>());
                }
                if(modular && !(r.recovery.Shield>=0 && r.recovery.Shield<=vehicle.Ablator))return false;
                var sim=ProbeFlight.OnPad(origin,earth,ground,r.stand,vehicle:vehicle);
                double3 h=q.temperatures,m=r.motor;
                var node=new AirNode(q.node,q.rate,q.orientation,q.angular,new ThermalState(h.x,h.y,h.z));
                var motor=new MotorState{Fuel=m.x,Spool=m.y,Phase=r.program,Spent=r.spent,Released=r.released,Waiting=r.waiting};
                if(r.rocketVersion>=3)motor.Feed=PropellantInterval.Restore(vehicle,r.stage,r.commandRow,r.tankStart);
                var orders=new FlightOrders{Throttle=m.z,Ignition=r.lit,Clamp=r.clamp,Stick=r.stick,Hold=r.hold,Assist=r.assist};
                if(r.assist==Sas.Track)
                {
                    if(string.IsNullOrEmpty(r.targetBody))return false;
                    orders.TargetBody=Catalogue.Index(r.targetBody);
                    orders.Bore=r.bore;
                }
                var hit=new GroundImpact(new SimulationInstant(r.strike,r.subsecond),r.point,r.normal,r.incoming,r.impulse);
                sim.ResumePowered(date,new SimulationInstant(q.segment,q.segmentNanos),q.steps,q.revision,
                    q.mode,node,motor,orders,r.phase,hit,r.recovery,r.stage);
                if(!new double3(sim.Engine.SeaIsp,sim.Engine.VacuumIsp,sim.Engine.Flow).Equals((double3)r.engine))
                    return false;
                var a=sim.Motor.Mass;
                // A freshly cooked PhysX island may occupy a different float slot.
                double tolerance=r.recovery.Feet>0 || r.recovery.Skid?.001:0;
                if(!new double3(a.Centre,a.Side,a.Roll).Equals((double3)r.shape) || math.abs(sim.State.Kilograms-q.mass)>.0001 ||
                    !(math.distance(sim.State.Barycentric.Position,(double3)q.position)<=tolerance) ||
                    !(math.distance(sim.State.Barycentric.Velocity,(double3)q.velocity)<=tolerance)) return false;
                if((r.rocketVersion==4)!=SciencePayload.Installed(vehicle?.Stages[0]) ||
                   (r.rocketVersion==4)!=!string.IsNullOrEmpty(r.science))return false;
                if(!(r.hatchFraction>=0 && r.hatchFraction<=1) || r.hatchOpen &&
                    (!CanUnseal(sim) || vehicle?.Crewed==false))return false;
                sim.RestoreSections(r.looseSections);
                var bag=RestoreSuit(r.excursion,sim,date,ground,r.hatchOpen);
                if(!CanRestoreCrew(sim,r.ticket,r.crew,bindings,bag,r.stageLock))return false;
                if(waking!=null)
                {
                    // Resolve the original physics knot before propagating it.
                    // Dormant experiments and the radio queue receive no free time.
                    if(!waking.Matches(sim) || date.Instant.Total>Snapshot.Instant.Total ||
                       !sim.Switch(PhysicsMode.Rails,date) || !sim.Advance(Snapshot) ||
                       !sim.State.Instant.Equals(Snapshot.Instant) || !OrbitBerth.Safe(sim))return false;
                    instant=Snapshot.Instant;
                    date=Snapshot;
                }
                var payload=CreatePayload(sim,date,ground,r.science);
                if(payload!=null && !payload.KnownHardware(vehicle.Stages[0]))return false;
                ReleaseProbes();
                if(district)
                {
                    CreatePort();
                    if(InRoom)Center.Exit();
                    PortState.mode=Place.Flight;
                }
                Ground=ground;
                ground=null;
                Clock.SetRate(0);
                Clock.Seek(instant);
                Snapshot=date;
                StartRocket(sim,payload,r.displayName,bindings,r.crew);
                programTicket=r.ticket;
                hatchFraction=hatchStart=r.hatchFraction;hatchOpen=r.hatchOpen;hatchTime=sim.Elapsed;
                fieldKit=bag;
                if(Outside){SuitWorld=LocateSuit(sim,date[earth],Ground,Excursion.space,bag.bridge);ReadSuit();ScanFlags();}
                stagingLocked=modular && r.stageLock;
                StepProbes();
                return true;
            }
            finally {ground?.Dispose();}
        }

        bool RestoreAir(Record r)
        {
            if(r.airVersion!=1 || (uint)r.scenario>=7 || r.revision!=Catalogue.Revision ||
                r.model!=ProbeFlight.ModelVersion || r.trial!=Trial.Landing || r.contactVersion!=1 ||
                r.ships?.Length!=AirCount(r.scenario) || (uint)r.index>=r.ships.Length) return false;
            var epoch=new SimulationInstant(r.epoch,r.nanos);
            var date=new SimulationInstant(r.instant,r.fraction);
            var origin=CelestialEphemeris.EvaluateAll(Catalogue,epoch);
            var end=CelestialEphemeris.EvaluateAll(Catalogue,date);
            var nodes=new AirNode[r.ships.Length];
            for(int i=0;i<nodes.Length;i++)
            {
                var q=r.ships[i];
                if(q==null || q.id!="AIR-"+i || q.centre!="elyria" || q.step!=.02 || q.steps<0 ||
                    q.mode!=PhysicsMode.Active || (uint)q.support>4 || q.multiple) return false;
                decimal gap=date.Total-epoch.Total-q.steps*.02m;
                if(gap<0 || gap>=.02m) return false;
                double3 h=q.temperatures;
                if(!(h.x>0 && h.y>0 && h.z>=0 && double.IsFinite(math.csum(h)))) return false;
                nodes[i]=new AirNode(q.node,q.rate,q.orientation,q.angular,new ThermalState(h.x,h.y,h.z));
                _=new ProbeState(q.id,q.mass,date,nodes[i].Motion,q.orientation,earth,angularVelocity:q.angular);
            }
            Clock.SetRate(0);
            Clock.Seek(epoch);
            Snapshot=origin;
            RunAir(r.scenario);
            Clock.SetRate(0);
            for(int i=0;i<nodes.Length;i++)
            {
                var q=r.ships[i];
                var hit=new GroundImpact(new SimulationInstant(q.hitTime,q.hitFraction),q.hitPoint,q.hitNormal,q.hitVelocity,q.hitImpulse);
                AirProbe(i).RestoreAirKnot(nodes[i]);
                AirProbe(i).ResumeSurface(q.steps,nodes[i].Motion,end,q.support,hit);
            }
            choice=r.index;
            Clock.Seek(date);
            Snapshot=end;
            StepProbes();
            return true;
        }

        public bool RestoreFlight(string json)
        {
            Record r;
            SimulationInstant start,instant;
            ProbeFlight[] pending;
            try
            {
                r=JsonUtility.FromJson<Record>(json);
                if(r!=null && (r.rocketVersion!=0 || r.vehicle=="OA-R1.1" ||
                    r.ships?.Length==1 && r.ships[0]?.id=="OA-R1")) return RestoreRocket(r);
                if(r!=null && r.airVersion!=0) return RestoreAir(r);
                if(r==null || r.revision!=Catalogue.Revision || r.model!=ProbeFlight.ModelVersion ||
                    (uint)r.trial>(int)Trial.Landing || (uint)r.reference>=Catalogue.Count ||
                    r.ships?.Length!=FleetSize(r.trial) || (uint)r.index>=r.ships.Length ||
                    !double.IsFinite(r.speed) || r.speed<0 || r.speed>8000) return false;
                start=new SimulationInstant(r.epoch,r.nanos);
                instant=new SimulationInstant(r.instant,r.fraction);
                if(instant.Total<start.Total) return false;
                var launch=CelestialEphemeris.EvaluateAll(Catalogue,start);
                if(r.trial==Trial.Landing)
                {
                    if(r.contactVersion!=1 || (uint)r.landing>6 || r.reference!=earth || r.multi) return false;
                    var ship=r.ships[0];
                    if(ship==null || ship.mode!=PhysicsMode.Active || ship.centre!="elyria" || ship.step!=.02 ||
                        ship.multiple || ship.status!=FlightStatus.Flying || ship.seconds!=instant.Seconds ||
                        ship.nanos!=instant.Nanos || (uint)r.phase>4 || ship.steps<0) return false;
                    var gap=instant.Total-start.Total-ship.steps*.02m;
                    if(gap<0 || gap>=.02m) return false;
                    var hit=new GroundImpact(new SimulationInstant(r.strike,r.subsecond),r.point,r.normal,r.incoming,r.impulse);
                    var node=new Cartesian(ship.node,ship.rate);
                    var date=CelestialEphemeris.EvaluateAll(Catalogue,instant);
                    Clock.SetRate(0);
                    Clock.Seek(start);
                    Snapshot=launch;
                    RunLanding(r.landing);
                    Clock.SetRate(0);
                    ContactFlight.ResumeSurface(ship.steps,node,date,r.phase,hit);
                    Clock.Seek(instant);
                    Snapshot=date;
                    StepProbes();
                    return true;
                }
                pending=new ProbeFlight[r.ships.Length];
                bool lunar=r.trial==Trial.Selena || r.trial==Trial.Flyby || r.trial==Trial.Check && r.multi;
                for(int i=0;i<pending.Length;i++)
                {
                    var q=r.ships[i];
                    if(q==null || q.id!="OA-"+(i+1).ToString("00") || q.centre!=(lunar?"selena":"elyria") ||
                       q.multiple!=lunar || q.step!=(lunar?8:.5) || (uint)q.mode>1 || q.steps<0 ||
                       q.mode==PhysicsMode.Rails && q.steps!=0) return false;
                    int primary=Catalogue.Index(q.centre);
                    var segment=new SimulationInstant(q.segment,q.segmentNanos);
                    var date=new SimulationInstant(q.seconds,q.nanos);
                    decimal fraction=date.Total-segment.Total-q.steps*(decimal)q.step;
                    if(date.Total>instant.Total || q.status==FlightStatus.Flying && !date.Equals(instant) ||
                        fraction<0 || q.mode==PhysicsMode.Active && fraction>(decimal)q.step) return false;
                    var origin=new Cartesian(q.origin,q.drift);
                    var initial=new ProbeState(q.id,q.mass,start,lunar?origin:origin.ToUniverse(launch[primary].Inertial),
                        q.axes,primary,FlightStatus.Flying,q.spin);
                    var copy=new ProbeFlight(initial,launch,lunar,q.step);
                    copy.Resume(q.mode,q.revision,segment,origin,q.steps,new Cartesian(q.node,q.rate));
                    copy.RestoreSample(new ProbeState(q.id,q.mass,date,new Cartesian(q.position,q.velocity),
                        q.axes,primary,q.status,q.spin));
                    pending[i]=copy;
                }
            }
            catch(Exception e) when(e is ArgumentException || e is OverflowException || e is FormatException || e is System.IO.InvalidDataException)
            {return false;}
            Clock.SetRate(0);
            Clock.Seek(start);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,start);
            RunTrial(r.trial,r.speed,r.multi);
            choice=r.index;reference=r.reference;autoReference=r.automatic;
            Clock.SetRate(0);
            Clock.Seek(instant);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,instant);
            for(int i=0;i<pending.Length;i++)
            {
                var p=probes[i];
                p.Physics=pending[i];
                if(p.Physics.State.Status==FlightStatus.Flying)
                {
                    p.Prediction.Cancel();
                    p.Prediction=new ProbePrediction(p.Physics,Snapshot,p.Tint,ForecastLimit,true);
                }
            }
            StepProbes();
            return true;
        }
    }
}

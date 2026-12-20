using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class ProbeFlight
    {
        RocketEngine defaultEngine;
        public RocketEngine Engine=>Motor.Feed?.Engine??defaultEngine;
        // Keep the mass, surface integrator and save route of a modular
        // vehicle even when there is no motor on the current stage.
        public bool Powered=>Motor.Feed!=null || Engine.Flow>0;
        public MotorState Motor {get;private set;}
        public MotorState MotorKnot=>motorKnot;
        public FlightOrders Orders;
        public double3 Stand {get;private set;}
        public double3x3 Rack {get;private set;}
        MotorState motorKnot,trialMotor;
        double loaded;
        public UniversalArc CurrentOrbit=>new(Working,primary.Mu,State.Instant);
        public double Thrust=>Engine.Thrust(Loads.Air.Pressure,Motor.Spool);
        public double Weight=>Motor.Mass.Mass*primary.Mu/math.lengthsq(Working.Position);
        public bool CanDrift=>Powered && !Wrecked && Motor.Released && Motor.Spool==0 && !Orders.Ignition &&
            (Motor.Phase==LaunchPhase.Orbit || Motor.Phase==LaunchPhase.Hand) &&
            Loads.Air.Vacuum && CurrentOrbit.Alpha>0 &&
            (Recovery.Phase==ReturnPhase.None && CurrentOrbit.Periapsis>primary.Radius+AtmosphereProfile.For(primary.Id).Top ||
             Recovery.Phase==ReturnPhase.Coast && math.length(Working.Position)>primary.Radius+AtmosphereProfile.For(primary.Id).Top+.1 && math.isfinite(CurrentOrbit.Crossing(primary.Radius+AtmosphereProfile.For(primary.Id).Top,false))) &&
            AirState.Heat.Surface<HeatLayer.For(Aircraft.Material).Limit;
        public const int RailsLaunchLimit=10000;
        public int LaunchLimit=>SurfaceBlocked?0:Mode==PhysicsMode.Rails?RailsLaunchLimit:
            Recovery.Phase!=ReturnPhase.None?RecoveryLimit:!Motor.Released?1:Loads.Air.Vacuum?50:Math.Min(AirLimit,10);

        public static ProbeFlight OnPad(CelestialSnapshot date,int body,IContactSurface ground,double3 deck,
            double fuel=MassProperties.Capacity,VehiclePlan vehicle=null)
        {
            var stack=vehicle?.Stages[0];
            if(stack!=null)fuel=stack.Capacity;
            var mass=vehicle?.InitialFeed.MassAt(vehicle.InitialFeed.Capacity)??new MassProperties(fuel);
            var centre=date[body];
            var up=math.normalize(deck);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),up),new double3(1,0,0));
            var rack=new double3x3(east,math.cross(up,east),up);
            double clearance=ground.SurfaceDistance(deck);
            if(!(clearance>.1 && clearance<30) || !ground.Prepare(deck,deck,1,true))
                throw new ArgumentException("Launch foundation unavailable");
            var point=new Cartesian(deck+up*mass.Centre,default).ToUniverse(centre.FixedFrame);
            var state=new ProbeState(vehicle==null?"OA-R1":"OA-VE",mass.Mass,date.Instant,point,math.mul(centre.Rotation.Axes,rack),body,
                angularVelocity:centre.Rotation.Spin);
            var sim=new ProbeFlight(state,date,false,.02);
            sim.Vehicle=vehicle;
            sim.AttachAir(stack?.Shape??new Airframe(AirShape.Cylinder,Math.PI,.55,mass.Side,Skin.Ceramic,
                dragScale:.42,pressureCentre:new double3(0,0,4)));
            sim.AttachSurface(ground,1,new ContactMaterial(.9,0));
            sim.launcher=sim.Aircraft;
            sim.Stand=deck;sim.Rack=rack;
            sim.defaultEngine=RocketEngine.R1;
            sim.loaded=fuel;
            sim.ResetMotor();
            return sim;
        }

        void ResetMotor()
        {
            ConfigureStack(0);
            ClearSections();
            DiscardedKg=0;
            Recovery=recoveryKnot=default;
            Aircraft=launcher;
            Orders=new FlightOrders{Assist=Sas.Vertical,Hold=Launch.Attitude,Throttle=Stack?.Passive==true?0:1};
            motorKnot=new MotorState{Fuel=loaded,Stage=Stack};
            if(Vehicle!=null)motorKnot.Connect(Vehicle.InitialFeed);
            Motor=motorKnot;
        }

        // Rebase at the displayed instant before accepting an input discontinuity.
        public void Command(CelestialSnapshot date,FlightOrders orders,LaunchPhase phase=LaunchPhase.Hand)
        {
            if(Recovery.Phase!=ReturnPhase.None || !Powered || !date.Instant.Equals(State.Instant) || date.System!=System ||
                !orders.ValidFor(System) || (uint)phase>5 || !(orders.Throttle>=0 && orders.Throttle<=1) ||
                !math.all(math.abs(orders.Stick)<=1) || orders.Clamp && Motor.Released)
                throw new ArgumentException();
            if(Wrecked)return;
            if(debris.Count!=0)TravelSections(date.Instant);
            if(Stack?.Passive==true)
            {
                orders.Ignition=false;orders.Throttle=0;
                phase=LaunchPhase.Hand;
            }
            if(Mode==PhysicsMode.Rails && !Switch(PhysicsMode.Active,date)) throw new InvalidOperationException();
            if(phase==LaunchPhase.Climb && (Motor.Fuel<=0 || Motor.Released || orders.Clamp ||
                math.dot(AirState.Axes.c2,math.normalize(Working.Position))<.995 ||
                Engine.Thrust(Loads.Air.Pressure,1)<=Weight)) throw new InvalidOperationException("Not ready");
            SegmentStart=date.Instant;
            Steps=0;
            anchor=date;
            cursor=Working;
            airKnot=AirState;
            motorKnot=Motor;
            motorKnot.Phase=phase;
            Motor=motorKnot;
            Orders=orders;
            Revision++;
            SetArc();
        }

        public void ResumePowered(CelestialSnapshot date,SimulationInstant segment,int steps,int revision,
            PhysicsMode mode,AirNode node,MotorState motor,FlightOrders orders,ContactPhase phase,GroundImpact impact,RecoveryState recovery=default,int stageIndex=0)
        {
            // JsonUtility can round a fractional kg sum by a few binary ulps.
            // Check the save, then use the mass computed from the actual hardware.
            double kit=recovery.Phase==ReturnPhase.None?0:Vehicle?.ReturnKit??0;
            if(!(math.abs(recovery.ReturnKit-kit)<=1e-10))
                throw new ArgumentException("Состав возвращаемой капсулы изменён");
            recovery.ReturnKit=kit;
            double elapsed=(double)(date.Instant.Total-Launch.Instant.Total);
            for(int i=0;i<LandingKit.Limit;i++)
                if(!recovery.Support(i).Valid(elapsed))throw new ArgumentException("Неверное состояние опоры");
            if(recovery.AwaitingCanopy && (Vehicle?.SeparateCanopy!=true || !recovery.Detached ||
                !recovery.Manual || recovery.Request || stageIndex!=Vehicle.Stages.Count-1))
                throw new ArgumentException("Неверная команда парашюта");
            ConfigureStack(stageIndex);
            if(recovery.Phase!=ReturnPhase.None && (!CanRecover || recovery.PackMissing!=(Vehicle?.HasCanopy==false)) ||
                Stack?.Passive==true && (orders.Ignition || motor.Spool>0 || motor.Phase!=LaunchPhase.Hand))
                throw new ArgumentException("Состав аппарата не соответствует сохранённым командам");
            motor.Stage=Stack;
            if(Stack!=null)
            {
                motor.Feed??=PropellantInterval.Begin(Vehicle,stageIndex,motor.Waiting?Stack.EnterRow:Stack.BurnRow);
                if(motor.Feed.Hardware!=Stack || motor.Feed.Waiting!=motor.Waiting && !recovery.Detached ||
                    !motor.Released && (stageIndex!=0 || motor.Feed.Row!=Vehicle.InitialFeed.Row))throw new ArgumentException();
                loaded=motor.Feed.Capacity;
            }
            if(motor.Waiting && (Stack==null || !Stack.WaitForIgnition || motor.Spool>0 || !motor.Released))throw new ArgumentException();
            if(!Powered || (uint)mode>1 || (uint)motor.Phase>5 || !orders.ValidFor(System) ||
                steps<0 || revision<0 || segment.Total<Launch.Instant.Total || date.System!=System ||
                !(motor.Fuel>=0 && motor.Fuel<=loaded && motor.Spool>=0 && motor.Spool<=1 &&
                orders.Throttle>=0 && orders.Throttle<=1 && math.all(math.abs(orders.Stick)<=1)) ||
                (motor.Fuel==0 && motor.Spool>0) || (orders.Clamp && motor.Released)) throw new ArgumentException();
            _=new OrbitalApes.Coordinates.ReferenceFrame(default,orders.Hold);
            SegmentStart=segment;
            Orders=orders;
            Revision=revision;
            Motor=motorKnot=motor;
            Recovery=recoveryKnot=recovery;
            Aircraft=recovery.Detached?C1():launcher;
            RestoreAirKnot(node);
            if(mode==PhysicsMode.Active)
            {
                ResumeSurface(steps,node.Motion,date,phase,impact);
                return;
            }
            if(steps!=0 || date.Instant.Total<segment.Total) throw new ArgumentException();
            Restore(0,node.Motion);
            State=Publish(anchor,node.Motion);
            SetArc();
            if(!CanDrift) throw new ArgumentException();
            Mode=mode;
            if(!Coast(date)) throw new ArgumentException();
        }

        public static double TimeToApo(UniversalArc orbit)
        {
            if(orbit.Alpha<=0) return double.PositiveInfinity;
            var x=orbit.Initial;
            double c=1-math.length(x.Position)*orbit.Alpha;
            double s=math.dot(x.Position,x.Velocity)*math.sqrt(orbit.Alpha/orbit.Mu);
            double mean=math.atan2(s,c)-s;
            return (Math.PI-mean)*orbit.Period/(2*Math.PI);
        }

        double Demand(AirNode x,SimulationInstant time,ref MotorState motor,out double3 target)
        {
            double r=math.length(x.Position),h=r-primary.Radius;
            var up=x.Position/r;
            var rot=BodyRotation.At(primary,time);
            var east=math.normalizesafe(math.cross(rot.Axes.c1,up),rot.Axes.c0);
            var velocity=math.normalizesafe(x.Velocity,east);
            double climb=math.dot(x.Velocity,up);
            var tangent=x.Velocity-up*climb;
            double horizontal=math.length(tangent);
            var along=math.normalizesafe(tangent,east);
            target=along;
            if(Wrecked){target=x.Axes.c2;return 0;}
            if(trialRecovery.Phase!=ReturnPhase.None)
            {
                target=-velocity;
                return BrakeDemand(x,target,time);
            }
            if(motor.Waiting){target=x.Axes.c2;return 0;}
            if(motor.Phase==LaunchPhase.Hand)
            {
                target=Orders.Assist switch
                {
                    Sas.Hold=>Orders.Hold.c2,
                    Sas.Manual or Sas.Track=>x.Axes.c2,
                    _=>new SteeringBasis(rot,x.Motion).Direction(Orders.Assist,x.Axes.c2)
                };
                return Orders.Ignition?Orders.Throttle:0;
            }
            if(x.Heat.Surface>=HeatLayer.For(Aircraft.Material).Limit || motor.Fuel==0)
                motor.Phase=LaunchPhase.Abort;
            if(motor.Phase==LaunchPhase.Orbit || motor.Phase==LaunchPhase.Abort) return 0;
            var orbit=new UniversalArc(x.Motion,primary.Mu,time);
            if(motor.Phase==LaunchPhase.Climb && orbit.Apoapsis>=primary.Radius+190000)
                motor.Phase=LaunchPhase.Coast;
            if(motor.Phase==LaunchPhase.Climb)
            {
                var gas=PhysicalAir.Relative(primary,x.Position,time);
                var rel=x.Velocity-gas.Velocity;
                double q=.5*gas.Density*math.lengthsq(rel);
                double height=r-math.length(Stand);
                double pitch=90-57*math.smoothstep(350,31000,height);
                double track=math.degrees(math.atan2(climb,math.max(1,math.dot(rel,east))));
                if(q>10000 && climb>90) pitch=math.max(pitch,track-8);
                double a=math.radians(pitch);
                target=up*math.sin(a)+east*math.cos(a);
                return math.clamp(1-(q-34500)/22000,.28,1);
            }
            double dv=math.sqrt(primary.Mu/r)-horizontal;
            double acc=Engine.Thrust(0,1)/motor.Mass.Mass;
            double seconds=motor.Mass.Mass*(1-math.exp(-math.max(0,dv)/(Engine.VacuumIsp*RocketEngine.Standard)))/Engine.Flow;
            if(motor.Phase==LaunchPhase.Coast)
            {
                if(climb>0 && TimeToApo(orbit)>seconds*.57+1) return 0;
                motor.Phase=LaunchPhase.Insert;
            }
            // Cancel residual radial velocity while approaching circular speed.
            double elevation=math.clamp(-climb/math.max(45,dv)+.42*(primary.Mu/(r*r)-horizontal*horizontal/r)/acc,-.22,.22);
            target=math.normalize(along+up*elevation);
            if(dv<=math.max(.6,.5*Engine.Fall*acc*motor.Spool*motor.Spool))
            {
                motor.Phase=orbit.Alpha>0 && orbit.Periapsis>primary.Radius+150000 &&
                    orbit.Apoapsis<primary.Radius+250000?LaunchPhase.Orbit:LaunchPhase.Abort;
                return 0;
            }
            return math.clamp(dv/(acc*1.4),Engine.Minimum,1);
        }

        Cartesian PoweredStep(SimulationInstant time,double h)
        {
            var x=airKnot.WithMotion(cursor);
            trialMotor=motorKnot;
            trialRecovery=recoveryKnot;
            if(trialRecovery.Phase!=ReturnPhase.None) trialRecovery.Timer+=h;
            double demand=Demand(x,time,ref trialMotor,out var target);
            double3 rate=default;
            if(Orders.Assist==Sas.Track && trialMotor.Phase==LaunchPhase.Hand && !trialMotor.Waiting &&
               trialRecovery.Phase==ReturnPhase.None)
            {
                var lockOn=new BodyTracking(System,Launch.Primary,Orders.TargetBody,time,x.Motion);
                target=lockOn.Direction;
                rate=lockOn.AngularVelocity;
            }
            double elapsed=0;
            // Each extra iteration must drain at least one circuit.
            int limit=4+(Vehicle?.Circuits.Count??0);
            for(int i=0;i<limit && elapsed<h;i++)
            {
                var burn=new Burn(trialMotor.Feed?.Engine??defaultEngine,trialMotor,Orders,target,demand,h-elapsed,rate);
                var t=SimulationInstant.FromSeconds(time.Total+(decimal)elapsed);
                x=x.Integrate(primary,t,burn.Duration,Aircraft,trialMotor.Mass.Mass,burn);
                trialMotor=burn.At(burn.Duration,true);
                if(burn.Empty && trialMotor.Feed!=null)
                {
                    var next=PropellantInterval.Begin(Vehicle,StageIndex,trialMotor.Feed.Row,trialMotor);
                    if(next.Engines.Count>0)
                    {
                        trialMotor.Connect(next);
                        trialMotor.Spool=burn.At(burn.Duration).Spool;
                        trialMotor.Spent=false;
                    }
                }
                elapsed+=burn.Duration;
                if(h-elapsed<1e-12) break;
            }
            if(!trialMotor.Released)
            {
                var end=SimulationInstant.FromSeconds(time.Total+(decimal)h);
                var pad=Rotating(end);
                var point=Stand+Rack.c2*trialMotor.Mass.Centre;
                var support=new Cartesian(point,default).ToUniverse(pad);
                var axis=math.normalize(support.Position);
                double normal=math.dot(x.Velocity-support.Velocity,axis);
                if(Orders.Clamp || normal<=0 || math.dot(axis,x.Axes.c2)<.995)
                    x=new AirNode(support.Position,support.Velocity,math.mul(pad.Axes,Rack),pad.Spin,x.Heat);
                else trialMotor.Released=true;
            }
            if(h==Step && trialRecovery.Phase==ReturnPhase.Cutoff && trialMotor.Spool==0) Separate(ref x);
            trialNode=x;
            return x.Motion;
        }
    }
}

using System;
using System.Linq;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One rigid assembly in the existing active integrator. A cut changes mass,
    // COM, airframe and engine together at a committed knot or an explicit command.
    public sealed partial class ProbeFlight
    {
        public VehiclePlan Vehicle {get;private set;}
        public int StageIndex {get;private set;}
        public VehicleStage Stack=>Vehicle?.Stages[StageIndex];
        public bool IsSatellite=>Stack?.Passive==true && Motor.Released;
        public bool CanRecover=>Vehicle==null || Vehicle.PodRow>=0;
        public bool HasNextStage=>Vehicle!=null && StageIndex+1<Vehicle.Stages.Count;
        public double FuelCapacity=>Motor.Feed?.Capacity??Stack?.Capacity??MassProperties.Capacity;
        public double AvailableDeltaV(double pressure)=>Motor.Feed?.DeltaV(Motor.Fuel,pressure)??Stack?.DeltaV(Motor.Fuel,pressure)??Engine.DeltaV(Motor.Fuel,pressure);
        public Cartesian Discard {get;private set;}
        public double DiscardedKg {get;private set;}
        public SimulationInstant CutInstant {get;private set;}
        public double3x3 CutAxes {get;private set;}
        public double DiscardBase {get;private set;}

        void ConfigureStack(int index)
        {
            if(Vehicle==null)return;
            if((uint)index>=Vehicle.Stages.Count)throw new ArgumentOutOfRangeException(nameof(index));
            StageIndex=index;
            launcher=Aircraft=Stack.Shape;
            defaultEngine=Stack.Engine;
            loaded=Stack.Capacity;
        }

        void CutStage(ref AirNode x,ref MotorState motor,SimulationInstant instant)
        {
            var old=Stack;
            var priorMotor=motor;
            var prior=motor.Mass;
            int next=StageIndex+1;
            var feed=PropellantInterval.Begin(Vehicle,next,old.ExitRow,motor);
            var priorFeed=motor.Feed;
            bool continuing=feed.Engines.Any(p=>priorFeed.Engines.Contains(p));
            ConfigureStack(next);
            motor=new MotorState{Released=true,Spool=continuing?motor.Spool:0,
                Phase=motor.Phase==LaunchPhase.Abort?LaunchPhase.Hand:motor.Phase};
            motor.Connect(feed);
            if(Stack.Passive)
            {
                motor.Phase=LaunchPhase.Hand;
                Orders.Ignition=false;Orders.Throttle=0;
                Orders.Clamp=false;Orders.Stick=default;
                Orders.Assist=Sas.Hold;Orders.Hold=x.Axes;
            }
            var after=motor.Mass;
            double offset=Stack.Base-old.Base+after.Centre-prior.Centre;
            var arm=x.Axes.c2*offset;
            // Impulse at the ring plus pre-existing tangential velocity.
            var dv=math.cross(x.Spin,arm)+x.Axes.c2*(old.ShellOnly?0:800/after.Mass);
            double drop=prior.Mass-after.Mass;
            DiscardedKg=drop;CutInstant=instant;CutAxes=x.Axes;
            DiscardBase=prior.Centre-offset*after.Mass/drop;
            Discard=new Cartesian(x.Position-arm*(after.Mass/drop),x.Velocity-dv*(after.Mass/drop));
            x=x.WithMotion(new Cartesian(x.Position+arm,x.Velocity+dv));
            Shed(next-1,old,priorMotor,instant,Discard,DiscardBase,ref x,false);
            Revision++;
        }

        void AutomaticCut(ref Cartesian node,SimulationInstant instant)
        {
            if(!HasNextStage || !Stack.Automatic || !trialMotor.Released ||
                Vehicle.Sequence.After(trialMotor.Feed.Row)!=Stack.ExitRow ||
                trialMotor.Feed.Supply(StageIndex,trialMotor.Fuel)>0 ||
                trialRecovery.Phase!=ReturnPhase.None)return;
            trialNode=trialNode.WithMotion(node);
            CutStage(ref trialNode,ref trialMotor,instant);
            node=trialNode.Motion;
        }

        public int NextEvent
        {
            get
            {
                if(Vehicle==null || Wrecked)return -1;
                if(Recovery.Detached)
                    return Recovery.AwaitingCanopy && !Recovery.Drogue.Active && !Recovery.Main.Active &&
                           !Recovery.Success && Recovery.Phase!=ReturnPhase.Failed?Vehicle.CanopyRow:-1;
                if(Recovery.Phase!=ReturnPhase.None)return -1;
                if(!Motor.Released)return Motor.Feed.Engines.Count==0?-1:Stack.BurnRow;
                return Vehicle.Sequence.After(Motor.Feed.Row);
            }
        }

        // Executes one line of the saved command stack. Pad ignition is
        // handled by the existing launch controls, including time unpause.
        public bool ExecuteEvent(CelestialSnapshot date)
        {
            if(NextEvent<0 || !Motor.Released || !date.Instant.Equals(State.Instant) || date.System!=System)return false;
            if(Recovery.Detached)
            {
                if(Mode!=PhysicsMode.Active)return false;
                ChuteCommand(false,false);
                return true;
            }
            if(NextEvent<Stack.ExitRow)
            {
                if(Phase>=ContactPhase.Contact)return false;
                var feed=PropellantInterval.Begin(Vehicle,StageIndex,NextEvent,Motor);
                if(feed.Engines.Count==0)return false;
                var orders=Orders;orders.Ignition=true;
                // Rebase an in-flight command without re-running the pad's
                // launch readiness checks. Continue the existing guidance.
                var phase=Motor.Phase;
                Command(date,orders,LaunchPhase.Hand);
                motorKnot.Phase=phase==LaunchPhase.Abort?LaunchPhase.Hand:phase;
                motorKnot.Connect(feed);
                motorKnot.Spent=false;
                Motor=motorKnot;
                return true;
            }
            if(HasNextStage)return Stage(date);
            if(!Stage(date,true))return false;
            if(Vehicle.SeparateCanopy)
            {
                ChuteCommand(true,false);
                recoveryKnot.AwaitingCanopy=true;
                Recovery=recoveryKnot;
            }
            return true;
        }

        public bool Stage(CelestialSnapshot date,bool escape=false)
        {
            if(Wrecked || Vehicle==null || escape && !CanRecover || !Motor.Released || Recovery.Phase!=ReturnPhase.None ||
                !date.Instant.Equals(State.Instant) || date.System!=System ||
                Phase>=ContactPhase.Contact || Clearance<5 || (!escape && (!HasNextStage || NextEvent!=Stack.ExitRow))) return false;
            var orders=Orders;
            var phase=Motor.Phase;
            if(escape){orders.Ignition=false;phase=LaunchPhase.Hand;}
            else if(!Vehicle.Stages[StageIndex+1].WaitForIgnition &&
                (!Stack.ShellOnly || Vehicle.Sequence[NextEvent].Any(p=>p.Spec.Motor)))orders.Ignition=true;
            Command(date,orders,LaunchPhase.Hand);
            if(escape)
            {
                trialMotor=motorKnot;
                trialMotor.Spool=0;trialMotor.Waiting=false;
                trialRecovery=PrepareRecovery(trialMotor.Fuel);
                Separate(ref airKnot);
                ShedBus(date.Instant,ref airKnot,trialMotor,trialRecovery);
                Recovery=recoveryKnot=trialRecovery;
                motorKnot=trialMotor;
            }
            else
            {
                motorKnot.Phase=phase;
                CutStage(ref airKnot,ref motorKnot,date.Instant);
            }
            Motor=motorKnot;
            AirState=airKnot;
            cursor=Working=airKnot.Motion;
            State=Publish(date,cursor);
            ObserveSurface();
            SetArc();
            Cue?.Invoke(RecoveryCue.Separation);
            return true;
        }
    }
}

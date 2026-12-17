using System;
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
        public bool HasNextStage=>Vehicle!=null && StageIndex+1<Vehicle.Stages.Count;
        public double FuelCapacity=>Stack?.Capacity??MassProperties.Capacity;
        public double AvailableDeltaV(double pressure)=>Stack?.DeltaV(Motor.Fuel,pressure)??Engine.DeltaV(Motor.Fuel,pressure);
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
            Engine=Stack.Engine;
            loaded=Stack.Capacity;
        }

        void CutStage(ref AirNode x,ref MotorState motor,SimulationInstant instant)
        {
            var old=Stack;
            var prior=motor.Mass;
            ConfigureStack(StageIndex+1);
            motor=new MotorState{Stage=Stack,Fuel=loaded,Released=true,
                Phase=motor.Phase==LaunchPhase.Abort?LaunchPhase.Hand:motor.Phase};
            var after=motor.Mass;
            double offset=Stack.Base-old.Base+after.Centre-prior.Centre;
            var arm=x.Axes.c2*offset;
            // Impulse at the ring plus pre-existing tangential velocity.
            var dv=math.cross(x.Spin,arm)+x.Axes.c2*(800/after.Mass);
            double drop=prior.Mass-after.Mass;
            DiscardedKg=drop;CutInstant=instant;CutAxes=x.Axes;
            DiscardBase=prior.Centre-offset*after.Mass/drop;
            Discard=new Cartesian(x.Position-arm*(after.Mass/drop),x.Velocity-dv*(after.Mass/drop));
            x=x.WithMotion(new Cartesian(x.Position+arm,x.Velocity+dv));
            Revision++;
        }

        void AutomaticCut(ref Cartesian node,SimulationInstant instant)
        {
            if(!HasNextStage || !Stack.Automatic || !trialMotor.Released || trialMotor.Fuel>0 ||
                trialRecovery.Phase!=ReturnPhase.None)return;
            trialNode=trialNode.WithMotion(node);
            CutStage(ref trialNode,ref trialMotor,instant);
            node=trialNode.Motion;
        }

        public bool Stage(CelestialSnapshot date,bool escape=false)
        {
            if(Vehicle==null || !Motor.Released || Recovery.Phase!=ReturnPhase.None ||
                !date.Instant.Equals(State.Instant) || date.System!=System ||
                Phase>=ContactPhase.Contact || Clearance<5 || (!escape && !HasNextStage)) return false;
            var orders=Orders;
            var phase=Motor.Phase;
            if(escape){orders.Ignition=false;phase=LaunchPhase.Hand;}
            Command(date,orders,LaunchPhase.Hand);
            if(escape)
            {
                trialMotor=motorKnot;
                trialMotor.Spool=0;
                trialRecovery=PrepareRecovery(trialMotor.Fuel);
                Separate(ref airKnot);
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

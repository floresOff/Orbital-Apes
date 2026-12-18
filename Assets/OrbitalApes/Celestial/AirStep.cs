using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Coupled RK state. Axes are inertial basis columns, omega in inertial axes.
    public readonly struct AirNode
    {
        public readonly double3 Position,Velocity,Spin;
        public readonly double3x3 Axes;
        public readonly ThermalState Heat;
        public AirNode(double3 p,double3 v,double3x3 axes,double3 spin,ThermalState heat)
        {Position=p;Velocity=v;Axes=axes;Spin=spin;Heat=heat;}
        public Cartesian Motion=>new(Position,Velocity);
        public AirNode WithMotion(Cartesian x)=>new(x.Position,x.Velocity,Axes,Spin,Heat);
        public static AirNode operator +(AirNode a,AirNode b)=>new(a.Position+b.Position,a.Velocity+b.Velocity,
            a.Axes+b.Axes,a.Spin+b.Spin,a.Heat+b.Heat);
        public static AirNode operator *(AirNode a,double h)=>new(a.Position*h,a.Velocity*h,a.Axes*h,a.Spin*h,a.Heat*h);

        AirNode Rate(BodyDefinition b,SimulationInstant time,Airframe model,double kg,Burn burn,double offset)
        {
            var air=PhysicalAir.Relative(b,Position,time,model.Wind);
            var drive=double3.zero;
            // A detached instrument stack can still steer with reaction torque.
            // No nozzle force is produced when the active feed has no motors.
            bool powered=burn.Engine.Flow>0 || burn.Start.Feed!=null && burn.Start.Stage.Passive;
            var motor=powered?burn.At(offset):default;
            var mass=powered?motor.Mass:default;
            var f=new AirLoads(air,model,Velocity,Axes,Spin,time,powered?mass.Centre:0);
            var angular=f.Torque/model.Inertia;
            if(powered)
            {
                kg=mass.Mass;
                var control=new Steering(this,mass,burn,burn.Engine.Thrust(air.Pressure,motor.Spool));
                drive=control.Force;
                angular=mass.Acceleration(Axes.c2,control.Torque+f.Torque,Spin);
            }
            var da=new double3x3(math.cross(Spin,Axes.c0),math.cross(Spin,Axes.c1),math.cross(Spin,Axes.c2));
            return new AirNode(Velocity,GravityField.Relative(b,Position)+(f.Force+drive)/kg,da,
                angular,Heat.Rates(HeatLayer.For(model.Material),model.Area,
                    math.max(3,air.Temperature),f.Flux,kg));
        }

        public AirNode Integrate(BodyDefinition b,SimulationInstant time,double h,Airframe model,double kg,Burn burn=default)
        {
            var mid=SimulationInstant.FromSeconds(time.Total+(decimal)h/2);
            var end=SimulationInstant.FromSeconds(time.Total+(decimal)h);
            var k1=Rate(b,time,model,kg,burn,0);
            var k2=(this+k1*(h*.5)).Rate(b,mid,model,kg,burn,h*.5);
            var k3=(this+k2*(h*.5)).Rate(b,mid,model,kg,burn,h*.5);
            var k4=(this+k3*h).Rate(b,end,model,kg,burn,h);
            var x=this+(k1+k2*2+k3*2+k4)*(h/6);
            var z=math.normalize(x.Axes.c2);
            var y=math.normalize(math.cross(z,x.Axes.c0));
            return new AirNode(x.Position,x.Velocity,new double3x3(math.cross(y,z),y,z),x.Spin,x.Heat);
        }
    }

    public sealed partial class ProbeFlight
    {
        public Airframe Aircraft {get;private set;}
        public AirNode AirState {get;private set;}
        public AirNode AirKnot=>airKnot;
        AirNode airKnot,trialNode;
        public AirLoads Loads=>Aircraft==null?default:new AirLoads(
            PhysicalAir.Relative(primary,Working.Position,State.Instant,Aircraft.Wind),Aircraft,
            Working.Velocity,State.Attitude,State.AngularVelocity,State.Instant,Powered&&!Recovery.Detached?Motor.Mass.Centre:0);

        public void AttachAir(Airframe model)
        {
            if(Powered || Field.Multiple || Mode!=PhysicsMode.Active || Step>.020001 || Elapsed!=0)
                throw new InvalidOperationException("Air requires a fresh central active flight, step <=20 ms");
            Aircraft=model??throw new ArgumentNullException(nameof(model));
            ResetAir();
            SetArc();
        }
        void ResetAir()
        {
            airKnot=AirState=new AirNode(Initial.Position,Initial.Velocity,Launch.Attitude,
                Launch.AngularVelocity,ThermalState.Initial);
        }
        public void RestoreAirKnot(AirNode knot)
        {
            if(Aircraft==null || !(knot.Heat.Surface>0 && knot.Heat.Core>0 && knot.Heat.Absorbed>=0 &&
                double.IsFinite(knot.Heat.Surface+knot.Heat.Core+knot.Heat.Absorbed))) throw new ArgumentException();
            _=new ProbeState(Launch.Id,Launch.Kilograms,State.Instant,knot.Motion,knot.Axes,Launch.Primary,
                angularVelocity:knot.Spin);
            airKnot=AirState=knot;
        }
        Cartesian AirStep(SimulationInstant time,double dt)
        {
            if(Powered) return PoweredStep(time,dt);
            trialNode=airKnot.WithMotion(cursor).Integrate(primary,time,dt,Aircraft,Launch.Kilograms);
            return trialNode.Motion;
        }

        ProbeState Publish(CelestialSnapshot snapshot,Cartesian x,FlightStatus status=FlightStatus.Flying)
        {
            var global=Field.Multiple?x:x.ToUniverse(snapshot[Launch.Primary].Inertial);
            return new ProbeState(Recovery.Detached?"OA-C1":Launch.Id,Recovery.Detached?Recovery.Mass:Powered?Motor.Mass.Mass:Launch.Kilograms,snapshot.Instant,global,
                Aircraft==null?Launch.Attitude:AirState.Axes,Launch.Primary,status,
                Aircraft==null?Launch.AngularVelocity:AirState.Spin);
        }

        public int AirLimit
        {
            get
            {
                if(Aircraft==null) return Terrain==null?1000000:ContactLimit;
                var f=Loads;
                double r=math.length(Working.Position);
                double down=math.max(0,-math.dot(Working.Position,Working.Velocity)/r);
                double eta=Terrain!=null?TimeToContact:ContactLaw.TimeToGround(r-primary.Radius,down,primary.Mu/(r*r));
                if(SurfaceBlocked) return 0;
                if(eta<2) return 1;
                // Bound the density increase over one second of descent.
                double predicted=f.Dynamic;
                if(down>0 && !f.Air.Vacuum)
                    predicted=.5*f.Speed*f.Speed*PhysicalAir.Relative(primary,Working.Position*(1-down/r),State.Instant,false).Density;
                if(predicted>20000 || f.Flux>100000 || eta<10) return 5;
                if(predicted>300 || f.Flux>5000 || down>800 || eta<35) return 10;
                return 50;
            }
        }
    }
}

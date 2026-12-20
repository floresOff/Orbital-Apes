using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One fictional single-stage vehicle. Distances along +Z from the nozzle exit.
    public readonly struct MassProperties
    {
        public const double TankDry=850,Dry=3000,Capacity=21000;
        public readonly double Mass,Centre,Side,Roll;
        internal MassProperties(double mass,double centre,double side,double roll)
        {Mass=mass;Centre=centre;Side=side;Roll=roll;}

        public MassProperties(double fuel)
        {
            if(!(fuel>=0 && fuel<=Capacity)) throw new ArgumentOutOfRangeException(nameof(fuel));
            Mass=Dry+fuel;
            double fill=12*fuel/Capacity;
            double liquid=3+fill*.5;
            Centre=(900*1.5+TankDry*9+1250*16+fuel*liquid)/Mass;
            // Each component is an axial solid cylinder, plus parallel-axis shift.
            double Part(double kg,double z,double height,double r,double c)=>
                kg*((3*r*r+height*height)/12+(z-c)*(z-c));
            Side=Part(900,1.5,3,1,Centre)+Part(TankDry,9,12,1,Centre)+
                Part(1250,16,2,.8,Centre)+Part(fuel,liquid,fill,.88,Centre);
            Roll=.5*(900+TankDry+1250*.64+fuel*.88*.88);
        }
        public double3 Acceleration(double3 axis,double3 torque,double3 spin)
        {
            var momentum=Side*spin+(Roll-Side)*math.dot(spin,axis)*axis;
            var t=torque-math.cross(spin,momentum);
            return t/Side+axis*(math.dot(t,axis)*(1/Roll-1/Side));
        }
    }

    // These numbers are persisted in existing vehicles. New targets append after Track.
    public enum Sas
    {
        Manual=0, Hold=1, Prograde=2, Retrograde=3, Radial=4, Normal=5, Vertical=6, Track=7,
        AntiNormal=8, RadialIn=9, North=10, South=11, Nadir=12, SurfacePrograde=13, SurfaceRetrograde=14
    }
    public enum LaunchPhase { Hand, Climb, Coast, Insert, Orbit, Abort }

    public struct FlightOrders
    {
        public bool Ignition,Clamp;
        public double Throttle;
        public double3 Stick;
        public double3x3 Hold;
        public Sas Assist;
        // Only used by Track. Body index belongs to the validated catalogue,
        // Bore is the installed optical axis in vehicle space.
        public int TargetBody;
        public double3 Bore;
        internal bool ValidFor(CelestialSystem system)=>
            (uint)Assist<=(uint)Sas.SurfaceRetrograde && (Assist!=Sas.Track ||
             (uint)TargetBody<(uint)system.Count && math.abs(math.lengthsq(Bore)-1)<1e-8);
    }

    public readonly struct RocketEngine
    {
        public const double Standard=9.80665;
        public readonly double VacuumIsp,SeaIsp,Flow,Minimum,Rise,Fall,Gimbal;
        public readonly bool Restart;
        public RocketEngine(double vacuum,double sea,double flow,double minimum,double rise,double fall,double gimbal,bool restart)
        {
            if(!(vacuum>0 && sea>0 && flow>0 && minimum>=0 && minimum<=1 && rise>0 && fall>0 &&
                gimbal>=0 && gimbal<1 && double.IsFinite(vacuum+sea+flow+rise+fall))) throw new ArgumentException();
            VacuumIsp=vacuum;SeaIsp=sea;Flow=flow;Minimum=minimum;
            Rise=rise;Fall=fall;Gimbal=gimbal;Restart=restart;
        }
        public static RocketEngine R1=>new(370,337,140,.12,1.1,.24,math.radians(7d),true);
        public double Isp(double pressure)=>math.lerp(VacuumIsp,SeaIsp,math.saturate(pressure/101325));
        public double Thrust(double pressure,double spool)=>Flow*math.saturate(spool)*Standard*Isp(pressure);
        public double DeltaV(double fuel,double pressure)=>Standard*Isp(pressure)*math.log(1+fuel/MassProperties.Dry);
    }

    public struct MotorState
    {
        public double Fuel,Spool;
        public LaunchPhase Phase;
        public bool Released,Spent,Waiting;
        public VehicleStage Stage;
        public PropellantInterval Feed;
        public void Connect(PropellantInterval feed)
        {
            Feed=feed;Stage=feed.Hardware;Fuel=feed.Capacity;
            Waiting=feed.Waiting;
        }
        public MassProperties Mass=>Feed?.MassAt(Fuel)??Stage?.MassAt(Fuel)??new MassProperties(Fuel);
    }

    // One interval of linear spool travel, truncated exactly at valve target or depletion.
    public readonly struct Burn
    {
        public readonly RocketEngine Engine;
        public readonly MotorState Start;
        public readonly double Duration,Slope;
        public readonly FlightOrders Orders;
        public readonly double3 Target,TargetRate;
        public readonly bool Empty;
        public Burn(RocketEngine engine,MotorState start,FlightOrders orders,double3 target,double demand,double dt,double3 targetRate=default)
        {
            Start=start;Engine=engine;Orders=orders;Target=target;TargetRate=targetRate;
            double command=start.Fuel<=0 || demand<=0 || (!engine.Restart && start.Spent)?0:
                math.clamp(demand,engine.Minimum,1);
            double diff=command-start.Spool;
            Slope=diff>0?1/engine.Rise:diff<0?-1/engine.Fall:0;
            Duration=Slope==0?dt:math.min(dt,math.abs(diff/Slope));
            Empty=false;
            if(start.Fuel>0 && engine.Flow*Duration*(start.Spool+Slope*Duration*.5)>=start.Fuel)
            {
                double integral=start.Fuel/engine.Flow;
                Duration=math.min(Duration,2*integral/(start.Spool+
                    math.sqrt(math.max(0,start.Spool*start.Spool+2*Slope*integral))));
                Empty=true;
            }
        }
        public MotorState At(double dt,bool commit=false)
        {
            var m=Start;
            m.Fuel=math.max(0,m.Fuel-Engine.Flow*dt*(m.Spool+.5*Slope*dt));
            m.Spool=math.saturate(m.Spool+Slope*dt);
            if(commit && Empty){m.Fuel=0;m.Spool=0;}
            if(commit && m.Spool<1e-12 && Slope<=0)
            {
                m.Spent|=Start.Spool>0;m.Spool=0;
            }
            return m;
        }
    }

    public readonly struct Steering
    {
        public readonly double3 Force,Torque;
        public Steering(AirNode x,MassProperties mass,Burn burn,double thrust)
        {
            var z=x.Axes.c2;
            var o=burn.Orders;
            bool tracking=burn.Start.Phase==LaunchPhase.Hand && o.Assist==Sas.Track;
            var bore=tracking?math.mul(x.Axes,o.Bore):z;
            var wish=math.normalizesafe(burn.Target,bore);
            var axis=math.cross(bore,wish);
            var angle=math.atan2(math.length(axis),math.dot(bore,wish));
            var request=tracking?burn.TargetRate:math.normalizesafe(axis,x.Axes.c0)*math.min(.34,angle*1.55);
            if(tracking && angle>1e-12)
            {
                var fallback=math.abs(math.dot(bore,x.Axes.c0))<.8?x.Axes.c0:x.Axes.c1;
                var swing=math.lengthsq(axis)>1e-22?math.normalize(axis):math.normalize(math.cross(bore,fallback));
                request+=swing*math.min(.34,angle*1.55);
            }
            if(burn.Start.Phase==LaunchPhase.Hand)
            {
                if(o.Assist==Sas.Manual) request=math.mul(x.Axes,o.Stick)*.33;
                if(o.Assist==Sas.Hold)
                    request+=z*math.clamp(math.dot(math.cross(x.Axes.c0,o.Hold.c0),z),-.35,.35);
            }
            var error=request-x.Spin;
            var roll=z*math.dot(error,z);
            var steer=(error-roll)*(mass.Side*4.5);
            // Nozzle pivot is 0.9 m above the base. Reaction torque fills only the residual.
            var arm=(burn.Start.Feed?.Pivot??burn.Start.Stage?.Pivot??.9)-mass.Centre;
            if(math.abs(arm)<.00001)arm=0;
            var lateral=arm==0?double3.zero:math.cross(steer,z)/arm;
            lateral*=math.min(1,thrust*math.sin(burn.Engine.Gimbal)/math.max(1e-9,math.length(lateral)));
            Force=lateral+z*math.sqrt(math.max(0,thrust*thrust-math.lengthsq(lateral)));
            var tvc=math.cross(z*arm,Force);
            var reaction=steer-tvc+roll*(mass.Roll*4);
            Torque=tvc+reaction*math.min(1,21000/math.max(1e-9,math.length(reaction)));
        }
    }
}

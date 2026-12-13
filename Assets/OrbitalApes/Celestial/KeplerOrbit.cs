using System;
using Unity.Mathematics;
using OrbitalApes.Coordinates;

namespace OrbitalApes.Celestial
{
    public readonly struct OrbitalState
    {
        public readonly double3 Position, Velocity;
        public readonly double EccentricAnomaly, TrueAnomaly;
        public double Radius => math.length(Position);
        public OrbitalState(double3 position, double3 velocity, double eccentric, double anomaly)
        {
            Position = position;
            Velocity = velocity;
            EccentricAnomaly = eccentric;
            TrueAnomaly = anomaly;
        }
    }

    public sealed class KeplerOrbit
    {
        const double Tau = Math.PI * 2;
        public readonly double A, E, Inclination, Node, Argument, MeanAtEpoch, PairMu, Period;
        public readonly double3 P, Q, W;
        readonly double minor;
        public double Periapsis => A * (1-E);
        public double Apoapsis => A * (1+E);
        public static readonly double3x3 Plane = new(new double3(1,0,0), new double3(0,0,-1), new double3(0,1,0));

        internal static double3 Rotate(double3 v, double3 axis, double radians)
        {
            double c = Math.Cos(radians);
            return v*c + math.cross(axis,v)*Math.Sin(radians) + axis*(math.dot(axis,v)*(1-c));
        }

        public KeplerOrbit(double a, double e, double i, double node, double argument, double m0,
            double pairMu, double3x3 basis)
        {
            _ = new ReferenceFrame(default,basis);
            if (!(a>0 && pairMu>0 && e>=0 && e<1 && i>=0 && i<=Math.PI) ||
                !double.IsFinite(a+pairMu+node+argument+m0)) throw new ArgumentOutOfRangeException();
            A=a; E=e; Inclination=i; Node=node; Argument=argument; MeanAtEpoch=m0; PairMu=pairMu;
            Period = Tau*Math.Sqrt(a*a*a/pairMu);
            if (!double.IsFinite(Period) || Period<=0 || !double.IsFinite(Apoapsis))
                throw new ArgumentOutOfRangeException();
            var ascending = Rotate(basis.c0,basis.c2,node);
            W = Rotate(basis.c2,ascending,i);
            P = Rotate(ascending,W,argument);
            Q = math.cross(W,P);
            minor = Math.Sqrt((1-e)*(1+e));
        }

        public double3 Point(double eccentric) =>
            A*((Math.Cos(eccentric)-E)*P + minor*Math.Sin(eccentric)*Q);

        public OrbitalState Evaluate(SimulationInstant time)
        {
            double m = Math.IEEERemainder(MeanAtEpoch + Tau*(time.PhaseSeconds(Period)/Period),Tau);
            double x=m, lo=-Math.PI, hi=Math.PI;
            // Keep the monotone root bracket even when Newton overshoots near periapsis.
            for (int k=0;k<64;k++)
            {
                double s=Math.Sin(x), c=Math.Cos(x), d=1-E*c;
                double f=x-E*s-m;
                if (Math.Abs(f)<=2e-15*d || hi-lo<5e-15)
                {
                    var r = A*((c-E)*P + minor*s*Q);
                    var v = (A*Tau/Period/d)*(-s*P + minor*c*Q);
                    ReferenceFrame.Validate(r);
                    ReferenceFrame.Validate(v);
                    return new OrbitalState(r,v,x,Math.Atan2(minor*s,c-E));
                }
                if (f>0) hi=x; else lo=x;
                double next=x-f/d;
                x=next>lo && next<hi ? next : (lo+hi)*.5;
            }
            throw new ArithmeticException("Kepler iteration limit");
        }
    }

    public readonly struct BodyState
    {
        public readonly BodyDefinition Body;
        public readonly OrbitalState Relative;
        public readonly double3 Position, Velocity;
        public readonly BodyRotation Rotation;
        public ReferenceFrame FixedFrame => new(Position,Rotation.Axes,Velocity,Rotation.Spin);
        public ReferenceFrame Inertial => new(Position,double3x3.identity,Velocity);
        internal BodyState(BodyDefinition body, OrbitalState relative, double3 position, double3 velocity, BodyRotation rotation=default)
        {
            Rotation=rotation;
            Body=body; Relative=relative; Position=position; Velocity=velocity;
        }
    }

    public sealed class CelestialSnapshot
    {
        readonly BodyState[] data;
        public readonly CelestialSystem System;
        public readonly SimulationInstant Instant;
        public string Revision => System.Revision;
        public BodyState this[int i] => data[i];
        public BodyState this[string id] => data[System.Index(id)];
        internal CelestialSnapshot(CelestialSystem system, SimulationInstant instant, BodyState[] states)
        {
            System=system; Instant=instant; data=states;
        }
    }

    public interface IOrbitProvider
    {
        OrbitalState Relative(BodyDefinition body, SimulationInstant instant);
    }

    public static class CelestialEphemeris
    {
        public static CelestialSnapshot EvaluateAll(CelestialSystem system, SimulationInstant instant,
            IOrbitProvider provider=null)
        {
            var states = new BodyState[system.Count];
            double3 centre=0, speed=0;
            for (int i=0;i<states.Length;i++)
            {
                var body=system[i];
                var orbit=body.Parent<0 ? default : provider?.Relative(body,instant) ?? body.Orbit.Evaluate(instant);
                var parent=body.Parent<0 ? default : states[body.Parent];
                var point=parent.Position+orbit.Position;
                var velocity=parent.Velocity+orbit.Velocity;
                states[i]=new BodyState(body,orbit,point,velocity);
                double weight=body.Mass/system.Mass;
                centre+=point*weight;
                speed+=velocity*weight;
            }
            for (int i=0;i<states.Length;i++)
            {
                var s=states[i];
                states[i]=new BodyState(s.Body,s.Relative,s.Position-centre,s.Velocity-speed,BodyRotation.At(s.Body,instant));
            }
            return new CelestialSnapshot(system,instant,states);
        }
    }
}

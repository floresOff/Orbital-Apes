using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum PhysicsMode { Active, Rails }
    public enum Hazard { None, Surface, MoonCorridor, ModelBoundary, Encounter, ForecastEnd, Atmosphere }

    public readonly struct WarpEvent
    {
        public readonly Hazard Kind;
        public readonly double Seconds;
        public readonly double Radius;
        public WarpEvent(Hazard kind,double seconds,double radius=0)
        {Kind=kind;Seconds=seconds;Radius=radius;}
        public bool Pending=>Kind!=Hazard.None && double.IsFinite(Seconds);
    }

    public static class WarpSafety
    {
        public static double Influence(CelestialSystem system,int i)
        {
            var b=system[i];
            return b.Orbit==null?double.PositiveInfinity:b.Orbit.A*Math.Pow(b.Mu/system[b.Parent].Mu,.4);
        }

        // A radial exclusion zone around every satellite orbit guarantees that a
        // central, one-step coast cannot jump through a moving moon.
        public static WarpEvent Next(CelestialSystem system,int centre,UniversalArc arc)
        {
            double limit=Influence(system,centre);
            var kind=Hazard.ModelBoundary;
            for(int i=0;i<system.Count;i++)
            {
                var child=system[i];
                if(child.Parent!=centre || child.Orbit==null) continue;
                double inner=child.Orbit.Periapsis-Math.Max(child.Radius,Influence(system,i));
                if(inner<limit){limit=inner;kind=Hazard.MoonCorridor;}
            }
            double r=system[centre].Radius;
            double hit=arc.Crossing(r,false);
            double exit=double.IsFinite(limit)?arc.Crossing(limit,true):double.PositiveInfinity;
            if(double.IsFinite(hit) && hit<=exit) return new WarpEvent(Hazard.Surface,hit,r);
            return double.IsFinite(exit)?new WarpEvent(kind,exit,limit):default;
        }

        // This is a reporting frame only. Hysteresis prevents flicker near the edge.
        public static int Context(CelestialSnapshot s,Cartesian craft,int parent,int moon,int previous)
        {
            var d=craft.Position-s[moon].Position;
            double soi=Influence(s.System,moon);
            double radial=math.dot(d,craft.Velocity-s[moon].Velocity);
            if(previous==moon) return math.length(d)>soi*1.08 && radial>=0?parent:moon;
            return math.length(d)<soi && radial<=0?moon:parent;
        }

        public static int Ceiling(double remaining)
            => remaining<=0?0:remaining<2?1:remaining<20?10:remaining<240?100:
               remaining<2000?1000:remaining<20000?10000:remaining<200000?100000:1000000;
    }

    public sealed partial class ProbeFlight
    {
        public const int ModelVersion=2;
        public PhysicsMode Mode {get;private set;}
        public SimulationInstant SegmentStart {get;private set;}
        public int Revision {get;private set;}
        public UniversalArc Arc {get;private set;}
        public WarpEvent Boundary {get;private set;}
        public double Remaining=>Boundary.Pending?Boundary.Seconds-(double)(State.Instant.Total-Arc.Epoch.Total):double.PositiveInfinity;
        public double PositionJump {get;private set;}
        public double VelocityJump {get;private set;}

        void SetArc()
        {
            if(Field.Multiple) return;
            Arc=new UniversalArc(Working,primary.Mu,State.Instant);
            Boundary=WarpSafety.Next(System,Launch.Primary,Arc);
            if(Aircraft!=null)
            {
                double outer=primary.Radius+AtmosphereProfile.For(primary.Id).Top;
                double hit=Arc.Crossing(outer,false);
                if(double.IsFinite(hit) && (!Boundary.Pending || hit<Boundary.Seconds))
                    Boundary=new WarpEvent(Hazard.Atmosphere,hit,outer);
            }
        }

        public bool Switch(PhysicsMode next,CelestialSnapshot snapshot)
        {
            if(snapshot.System!=System || !snapshot.Instant.Equals(State.Instant)) throw new ArgumentException();
            if(Mode==next) return true;
            if((Terrain!=null && !Powered) || Field.Multiple || State.Status!=FlightStatus.Flying) return false;
            if(Aircraft!=null)
            {
                if(Powered && next==PhysicsMode.Rails && !CanDrift) return false;
                if(!Powered && next==PhysicsMode.Rails && (!Loads.Air.Vacuum || math.lengthsq(State.AngularVelocity)>0 ||
                    AirState.Heat.Surface>300 || AirState.Heat.Core>300)) return false;
                airKnot=AirState;
                if(Powered){motorKnot=Motor;recoveryKnot=Recovery;}
            }
            var before=State.Barycentric;
            SegmentStart=State.Instant;
            Steps=0;
            cursor=Working;
            anchor=snapshot;
            SetArc();
            Mode=next;
            Revision++;
            var projected=Working.ToUniverse(snapshot[Launch.Primary].Inertial);
            PositionJump=math.distance(before.Position,projected.Position);
            VelocityJump=math.distance(before.Velocity,projected.Velocity);
            return true;
        }

        bool Coast(CelestialSnapshot target)
        {
            if(target.Instant.Total<SegmentStart.Total || State.Status!=FlightStatus.Flying) return false;
            // A reentry, rupture or impact of released hardware is irreversible.
            // Replaying the vehicle alone could put the pieces in its future.
            if(debris.Count>0 && target.Instant.Total<State.Instant.Total)return false;
            double dt=(double)(target.Instant.Total-SegmentStart.Total);
            bool stop=Boundary.Pending && dt>=Boundary.Seconds;
            if(stop) target=Sample(TimeAt((decimal)Boundary.Seconds));
            if(!Arc.TryAt(target.Instant,out var value)) return false;
            if(stop && Boundary.Kind==Hazard.Surface) ContactBody=Launch.Primary;
            Working=value;
            if(Aircraft!=null) AirState=Powered?Drift(value,(double)(target.Instant.Total-SegmentStart.Total)):airKnot.WithMotion(value);
            State=Publish(target,value,stop && Boundary.Kind==Hazard.Surface?FlightStatus.SphereContact:FlightStatus.Flying);
            if(Powered) ObserveSurface();
            if(debris.Count!=0)TravelSections(target.Instant);
            if(stop && Boundary.Kind==Hazard.Atmosphere) Switch(PhysicsMode.Active,target);
            return !stop || State.Status==FlightStatus.SphereContact;
        }

        public void RestoreSample(ProbeState sample)
        {
            if(sample.Id!=Launch.Id || sample.Primary!=Launch.Primary ||
                sample.Instant.Total<SegmentStart.Total || (uint)sample.Status>1) throw new ArgumentException();
            var snapshot=Sample(sample.Instant);
            if(!Advance(snapshot,2)) throw new ArgumentException();
            if(math.distance(State.Barycentric.Position,sample.Barycentric.Position)>.001 ||
               math.distance(State.Barycentric.Velocity,sample.Barycentric.Velocity)>.00001)
                throw new ArgumentException("Incompatible checkpoint");
            State=sample;
        }

        // Restore the segment origin and last complete node, never a float Transform.
        public void Resume(PhysicsMode mode,int revision,SimulationInstant segment,Cartesian origin,int steps,Cartesian node)
        {
            if(Terrain!=null || segment.Total<Launch.Instant.Total || revision<0 || (mode==PhysicsMode.Rails && Field.Multiple))
                throw new ArgumentException();
            SegmentStart=segment;
            Mode=mode;
            Revision=revision;
            Restore(0,origin);
            SetArc();
            if(steps>0) Restore(steps,node);
        }
    }
}

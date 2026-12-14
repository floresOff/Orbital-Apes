using System;
using OrbitalApes.Coordinates;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // At and above R this is exactly Newton's field. A uniform sphere extends it
    // continuously to the origin for RK stages straddling a surface crossing.
    public sealed class GravityField : IAccelerationSource
    {
        public readonly int Central;
        public bool Multiple => Central<0;
        public GravityField(int central=-1)
        {
            if(central< -1) throw new ArgumentOutOfRangeException(nameof(central));
            Central=central;
        }
        public static double3 Relative(BodyDefinition b,double3 displacement)
        {
            ReferenceFrame.Validate(displacement);
            double distance=math.max(b.Radius,math.length(displacement));
            return displacement*(-b.Mu/distance/distance/distance);
        }
        public double3 MetresPerSecondSquared(CelestialSnapshot snapshot,double3 barycentricMetres)
        {
            double3 sum=0;
            int end=Multiple?snapshot.System.Count:Central+1;
            for(int i=Multiple?0:Central;i<end;i++)
            {
                var s=snapshot[i];
                sum+=Relative(s.Body,barycentricMetres-s.Position);
            }
            return sum;
        }

        // Display heuristic only. Neither gravity nor coordinates depend on this choice.
        public static int Strongest(CelestialSnapshot snapshot,double3 position)
        {
            double best=-1;
            int index=0;
            for(int i=0;i<snapshot.System.Count;i++)
            {
                var body=snapshot[i];
                double value=math.lengthsq(Relative(body.Body,position-body.Position));
                if(value>best){best=value;index=i;}
            }
            return index;
        }
    }

    public readonly struct Cartesian
    {
        public readonly double3 Position,Velocity;
        public Cartesian(double3 position,double3 velocity)
        {
            ReferenceFrame.Validate(position);
            ReferenceFrame.Validate(velocity);
            Position=position;
            Velocity=velocity;
        }
        public Cartesian In(ReferenceFrame frame) =>
            new(frame.FromUniverse(Position),frame.VelocityFromUniverse(Position,Velocity));
        public Cartesian ToUniverse(ReferenceFrame frame) =>
            new(frame.ToUniverse(Position),frame.VelocityToUniverse(Position,Velocity));
    }

    public enum FlightFrame { Barycentric, BodyInertial }
    public enum FlightStatus { Flying, SphereContact }

    public readonly struct ProbeState
    {
        public readonly string Id;
        public readonly double Kilograms;
        public readonly SimulationInstant Instant;
        public readonly Cartesian Barycentric;
        public readonly double3x3 Attitude;
        public readonly int Primary;
        public readonly FlightStatus Status;
        public readonly double3 AngularVelocity;
        public FlightFrame Frame=>FlightFrame.Barycentric;
        public ProbeState(string id,double kilograms,SimulationInstant instant,Cartesian barycentric,
            double3x3 attitude,int primary,FlightStatus status=FlightStatus.Flying,double3 angularVelocity=default)
        {
            if(string.IsNullOrWhiteSpace(id) || !(kilograms>0 && double.IsFinite(kilograms)) || primary<0)
                throw new ArgumentException("Invalid probe");
            _=new ReferenceFrame(default,attitude);
            ReferenceFrame.Validate(angularVelocity);
            AngularVelocity=angularVelocity;
            Id=id; Kilograms=kilograms; Instant=instant; Barycentric=barycentric;
            Attitude=attitude; Primary=primary; Status=status;
        }
        public Cartesian RelativeTo(CelestialSnapshot snapshot,int index)
        {
            if(!Instant.Equals(snapshot.Instant)) throw new ArgumentException("Epoch mismatch");
            return Barycentric.In(snapshot[index].Inertial);
        }
    }

    public static class OrbitStep
    {
        // For a central field use a freely falling origin, never integrate a
        // barycentric position against a lone moving planet.
        static double3 Force(GravityField field,BodyDefinition primary,CelestialSnapshot frame,double3 p)
            => field.Multiple ? field.MetresPerSecondSquared(frame,p) : GravityField.Relative(primary,p);

        public static Cartesian RK4(Cartesian x,double h,GravityField field,BodyDefinition primary,
            CelestialSnapshot start=null,CelestialSnapshot middle=null,CelestialSnapshot end=null)
        {
            double3 p=x.Position,v=x.Velocity;
            double3 a=Force(field,primary,start,p);
            double3 v2=v+a*(h*.5);
            double3 b=Force(field,primary,middle,p+v*(h*.5));
            double3 v3=v+b*(h*.5);
            double3 c=Force(field,primary,middle,p+v2*(h*.5));
            double3 v4=v+c*h;
            double3 d=Force(field,primary,end,p+v3*h);
            return new Cartesian(p+(v+2*(v2+v3)+v4)*(h/6),v+(a+2*(b+c)+d)*(h/6));
        }

        public static Cartesian Verlet(Cartesian x,double h,BodyDefinition body)
        {
            var half=x.Velocity+GravityField.Relative(body,x.Position)*(.5*h);
            var position=x.Position+half*h;
            return new Cartesian(position,half+GravityField.Relative(body,position)*(.5*h));
        }
    }

    // Only whole steps are committed. A display sample never changes the next
    // integration interval. A missed budget is reported to the clock owner.
    public sealed partial class ProbeFlight
    {
        public readonly ProbeState Launch;
        public readonly GravityField Field;
        public readonly double Step;
        public readonly CelestialSystem System;
        public readonly Cartesian Initial;
        public FlightFrame WorkingFrame => Field.Multiple ? FlightFrame.Barycentric : FlightFrame.BodyInertial;
        public ProbeState State {get;private set;}
        public double Elapsed => (double)(State.Instant.Total-Launch.Instant.Total);
        public int Steps {get;private set;}
        readonly BodyDefinition primary;
        Cartesian cursor;
        CelestialSnapshot anchor;
        readonly CelestialSnapshot epoch;
        readonly decimal stepSeconds;
        public ProbeFlight(ProbeState launch,CelestialSnapshot start,bool multi=false,double step=.5)
        {
            if(!start.Instant.Equals(launch.Instant) || launch.Status!=FlightStatus.Flying ||
                !double.IsFinite(step) || step<.000001 || step>10) throw new ArgumentException();
            Launch=launch;
            System=start.System;
            primary=System[launch.Primary];
            Field=new GravityField(multi?-1:launch.Primary);
            epoch=start;
            Step=step;
            stepSeconds=(decimal)step;
            Initial=multi?launch.Barycentric:launch.RelativeTo(start,launch.Primary);
            Rewind();
        }

        public Cartesian Working {get;private set;}
        public Cartesian Committed=>cursor;

        // Persist the last complete integration knot, not the last rendered fraction.
        public void Restore(int steps,Cartesian position)
        {
            if(steps<0) throw new ArgumentOutOfRangeException(nameof(steps));
            anchor=Sample(TimeAt(steps*stepSeconds));
            Steps=steps;
            Working=cursor=position;
            var global=Field.Multiple?cursor:cursor.ToUniverse(anchor[Launch.Primary].Inertial);
            State=new ProbeState(Launch.Id,Launch.Kilograms,anchor.Instant,global,Launch.Attitude,Launch.Primary);
        }

        public void Rewind()
        {
            ContactBody=-1;
            Phase=ContactPhase.Free;
            LastImpact=default;
            SurfaceBlocked=false;
            SegmentStart=epoch.Instant;
            Mode=PhysicsMode.Active;
            Working=cursor=Initial;
            State=Launch;
            if(Aircraft!=null) ResetAir();
            if(Powered) ResetMotor();
            Steps=0;
            anchor=epoch;
            SetArc();
            if(Terrain!=null) ObserveSurface();
        }

        SimulationInstant TimeAt(decimal seconds)=>SimulationInstant.FromSeconds(SegmentStart.Total+seconds);
        CelestialSnapshot Sample(SimulationInstant t)=>CelestialEphemeris.EvaluateAll(System,t);

        Cartesian Integrate(double h,CelestialSnapshot end)
        {
            if(Aircraft!=null) return AirStep(TimeAt(Steps*stepSeconds),h);
            var mid=Field.Multiple ? Sample(TimeAt(Steps*stepSeconds+(decimal)h/2)) : null;
            return OrbitStep.RK4(cursor,h,Field,primary,anchor,mid,end);
        }

        public int ContactBody {get;private set;}=-1;

        // Check the swept interval against each moving sphere, even when both
        // endpoints are outside. Only a near miss requires extra ephemerides.
        bool FirstContact(double h,Cartesian next,CelestialSnapshot end,out double hit)
        {
            hit=double.PositiveInfinity;
            int first=Field.Multiple?0:Launch.Primary;
            int last=Field.Multiple?System.Count:first+1;
            for(int id=first;id<last;id++)
            {
                if(Contact(id,h,next,end,out double t) && t<hit)
                {
                    hit=t;
                    ContactBody=id;
                }
            }
            return double.IsFinite(hit);
        }

        // The first inbound intersection with this body's reference sphere.
        // Check the interior minimum too, so a grazing step cannot tunnel through.
        bool Contact(int body,double h,Cartesian next,CelestialSnapshot end,out double hit)
        {
            hit=0;
            double3 r0=Field.Multiple ? cursor.Position-anchor[body].Position : cursor.Position;
            double3 r1=Field.Multiple ? next.Position-end[body].Position : next.Position;
            double radius=System[body].Radius;
            if(math.length(r0)-radius>math.distance(r0,r1)+h*h*System[body].Mu/(radius*radius)) return false;
            double Gap(double t)
            {
                var snap=Field.Multiple?Sample(TimeAt(Steps*stepSeconds+(decimal)t)):null;
                var point=Integrate(t,snap).Position;
                return math.length(Field.Multiple?point-snap[body].Position:point)-radius;
            }
            double left=0,right=h;
            if(math.length(r1)>radius)
            {
                double3 v0=Field.Multiple?cursor.Velocity-anchor[body].Velocity:cursor.Velocity;
                double3 v1=Field.Multiple?next.Velocity-end[body].Velocity:next.Velocity;
                if(math.dot(r0,v0)>=0 || math.dot(r1,v1)<=0) return false;
                for(int k=0;k<36;k++)
                {
                    double a=(2*left+right)/3,b=(left+2*right)/3;
                    if(Gap(a)<Gap(b)) right=b; else left=a;
                }
                if(Gap(right)>0) return false;
                left=0;
            }
            for(int k=0;k<38;k++)
            {
                double t=(left+right)*.5;
                if(Gap(t)>0) left=t; else right=t;
            }
            hit=right;
            return true;
        }

        public bool Advance(CelestialSnapshot target,int budget=256)
        {
            if(target.System!=System || budget<1) throw new ArgumentException();
            decimal total=target.Instant.Total-Launch.Instant.Total;
            if(total<0) throw new ArgumentOutOfRangeException(nameof(target));
            if(target.Instant.Equals(State.Instant)) return true;
            if(Mode==PhysicsMode.Rails) return Coast(target);
            if(Terrain!=null) return AdvanceGround(target,budget);
            if(total<ElapsedDecimal) Rewind();
            total=target.Instant.Total-SegmentStart.Total;
            if(State.Status==FlightStatus.SphereContact) return true;
            for(int i=0;i<budget;i++)
            {
                decimal t=Steps*stepSeconds;
                decimal dt=Math.Min(stepSeconds,total-t);
                bool final=t+dt==total;
                double h=(double)dt;
                var end=final ? target : Field.Multiple ? Sample(TimeAt(t+dt)) : null;
                var next=Integrate(h,end);
                var fullStep=trialNode;
                bool contact=FirstContact(h,next,end,out double hit);
                // Gap probes during a grazing miss must not replace the accepted RK knot.
                if(!contact && Aircraft!=null) trialNode=fullStep;
                if(contact)
                {
                    end=Sample(TimeAt(t+(decimal)hit));
                    next=Integrate(hit,end);
                }
                else if(dt==stepSeconds)
                {
                    if(Aircraft!=null) airKnot=trialNode;
                    cursor=next;
                    Steps++;
                    anchor=end;
                }
                if(contact || final || i==budget-1)
                {
                    end??=Sample(TimeAt(t+dt));
                    Working=next;
                    if(Aircraft!=null) AirState=trialNode;
                    State=Publish(end,next,contact?FlightStatus.SphereContact:FlightStatus.Flying);
                    return contact || final;
                }
            }
            return false;
        }
        decimal ElapsedDecimal=>State.Instant.Total-Launch.Instant.Total;
    }
}

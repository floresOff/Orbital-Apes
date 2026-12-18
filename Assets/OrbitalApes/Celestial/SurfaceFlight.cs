using System;
using OrbitalApes.Coordinates;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum ContactPhase { Free, Approach, Contact, Resting, Impacted }
    public readonly struct ContactMaterial
    {
        public readonly double Friction, Restitution;
        public ContactMaterial(double friction,double restitution)
        {
            if(!(friction>=0 && double.IsFinite(friction) && restitution>=0 && restitution<=1))
                throw new ArgumentOutOfRangeException();
            Friction=friction;
            Restitution=restitution;
        }
    }

    public readonly struct GroundHit
    {
        public readonly double Distance;
        public readonly double3 Normal;
        public GroundHit(double distance,double3 normal){Distance=distance;Normal=math.normalize(normal);}
    }

    // All coordinates in this port are metres in the body's rotating frame.
    public interface IContactSurface
    {
        double SurfaceHeight(double3 direction);
        double3 SurfaceNormal(double3 direction);
        double SurfaceDistance(double3 position);
        bool Prepare(double3 from,double3 to,double radius,bool fine);
        bool Raycast(double3 from,double3 direction,double length,out GroundHit hit);
        bool Sweep(double3 from,double3 to,double radius,out GroundHit hit);
    }

    public readonly struct GroundImpact
    {
        public readonly SimulationInstant Instant;
        public readonly double3 Point,Normal,Impulse,RelativeVelocity;
        public readonly double NormalSpeed,TangentSpeed;
        public GroundImpact(SimulationInstant t,double3 point,double3 n,double3 before,double3 impulse)
        {
            Instant=t; RelativeVelocity=before; Point=point; Normal=n; Impulse=impulse;
            NormalSpeed=-math.dot(before,n);
            TangentSpeed=math.length(before+n*NormalSpeed);
        }
    }

    public static class ContactLaw
    {
        // Coulomb disk. A sustained contact receives only the impulse needed
        // to balance the inward velocity created by this step's acceleration.
        public static double3 Resolve(double3 v,double3 n,ContactMaterial material,bool impact)
        {
            double inward=-math.dot(n,v);
            if(inward<=0) return v;
            double rebound=impact && inward>.45?material.Restitution*inward:0;
            double3 tangent=v+n*inward;
            double length=math.length(tangent);
            double budget=(inward+rebound)*material.Friction;
            return n*rebound+(length<=budget?double3.zero:tangent*(1-budget/length));
        }

        public static double TimeToGround(double gap,double down,double gravity)
        {
            if(gap<=0) return 0;
            double root=Math.Sqrt(down*down+2*gravity*gap);
            return down>=0?2*gap/(down+root):(root-down)/gravity;
        }
    }

    public sealed partial class ProbeFlight
    {
        public IContactSurface Terrain {get;private set;}
        public double FootRadius {get;private set;}
        public ContactMaterial Material {get;private set;}
        public ContactPhase Phase {get;private set;}
        public GroundImpact LastImpact {get;private set;}
        public event Action<GroundImpact> Impact;
        public bool SurfaceBlocked {get;private set;}
        public Cartesian Local {get;private set;}
        public double Clearance {get;private set;}
        public double TimeToContact {get;private set;}
        public int ContactLimit=>SurfaceBlocked?0:Phase>=ContactPhase.Contact?5:
            TimeToContact<2?1:TimeToContact<10?5:TimeToContact<60?10:50;

        public void AttachSurface(IContactSurface terrain,double radius,ContactMaterial material)
        {
            if(Field.Multiple || Mode!=PhysicsMode.Active || Step>.020001 || !(radius>0 && radius<=2))
                throw new ArgumentException("Surface requires a single-centre active step <= 20 ms");
            Terrain=terrain??throw new ArgumentNullException(nameof(terrain));
            FootRadius=radius;
            Material=material;
            ObserveSurface();
        }

        ReferenceFrame Rotating(SimulationInstant t)
        {
            var r=BodyRotation.At(primary,t);
            return new ReferenceFrame(default,r.Axes,default,r.Spin);
        }

        void ObserveSurface()
        {
            Local=Working.In(Rotating(State.Instant));
            var up=math.normalize(Local.Position);
            Clearance=Terrain.SurfaceDistance(Local.Position)-FootRadius;
            if(Recovery.Detached && Terrain is ISeaLevel sea && sea.Ocean(up))
                Clearance=math.length(Local.Position)-primary.Radius-(Vehicle!=null?.62:.7906);
            else if(Recovery.Detached) Clearance-=.34;
            TimeToContact=ContactLaw.TimeToGround(Clearance,-math.dot(Local.Velocity,up),
                primary.Mu/math.lengthsq(Local.Position));
            if(Phase<ContactPhase.Contact) Phase=Clearance<12000 || TimeToContact<15?ContactPhase.Approach:ContactPhase.Free;
        }

        // Early landing ellipse centre. Only the exact swept path can authorize contact.
        // Use the physical ray at the support point, not the potentially
        // discontinuous feature selected by a fresh sphere sweep each tick.
        // On a plane p - radius*n is exact. One correction handles smooth slopes.
        bool Support(double3 p,double3 up,out double3 centre,out double3 normal)
        {
            centre=p;
            normal=Terrain.SurfaceNormal(up);
            for(int i=0;i<2;i++)
            {
                var origin=p-normal*FootRadius+up*6;
                if(!Terrain.Raycast(origin,-up,12,out var hit)) return false;
                centre=p+up*(6-hit.Distance);
                if(math.distancesq(normal,hit.Normal)<1e-10) break;
                normal=hit.Normal;
            }
            return true;
        }

        bool GroundStep(SimulationInstant time,double h,out Cartesian result,out ContactPhase phase,out GroundImpact impact)
        {
            if(recoveryKnot.Detached) return CapsuleStep(time,h,out result,out phase,out impact);
            result=cursor;
            phase=ContactPhase.Free;
            impact=default;
            var at=Rotating(time);
            var end=Rotating(SimulationInstant.FromSeconds(time.Total+(decimal)h));
            var start=cursor.In(at);
            var free=Aircraft==null?OrbitStep.RK4(cursor,h,Field,primary):AirStep(time,h);
            if(Powered && !trialMotor.Released)
            {
                phase=ContactPhase.Resting;
                result=free;
                return true;
            }
            var target=free.In(end);
            double3 p=start.Position,v=start.Velocity,up=math.normalize(p);
            double gap=Terrain.SurfaceDistance(p)-FootRadius;
            double g=primary.Mu/math.lengthsq(p);
            double eta=ContactLaw.TimeToGround(gap,-math.dot(v,up),g);
            double travel=math.distance(p,target.Position);
            if(gap<12000 || eta<15)
            {
                phase=ContactPhase.Approach;
                if(gap>travel+12 && (Steps%25==0 || eta<1))
                {
                    var lead=p+v*math.min(eta,55);
                    if(!Terrain.Prepare(lead,lead,FootRadius,gap<550 || eta<2)) return false;
                }
            }
            if(gap>travel*4+12 && Terrain.SurfaceDistance(target.Position)>FootRadius+12)
            {
                result=free;
                return true;
            }

            // Always refine before the first possible contact. Fail closed if cooking
            // or coverage fails. A raised radial cast also resolves initial overlap.
            if(!Terrain.Prepare(p,target.Position,FootRadius,true)) return false;
            double3 ground=up*(primary.Radius+Terrain.SurfaceHeight(up));
            if(!Support(ground,up,out var support,out var n)) return false;
            double distance=math.dot(p-support,up);
            double normalSpeed=math.dot(v,n);
            if(distance<=.0008 && normalSpeed<=.01 && normalSpeed>-.45)
            {
                double3 spin=math.mul(math.transpose(at.Axes),at.Spin);
                double3 accel=-up*g-2*math.cross(spin,v)-math.cross(spin,math.cross(spin,p));
                if(Aircraft!=null) accel+=math.mul(math.transpose(at.Axes),(free.Velocity-cursor.Velocity)/h)+up*g;
                double3 slide=ContactLaw.Resolve(v+accel*h,n,Material,false);
                if(math.lengthsq(slide)<1e-16 && math.dot(accel,n)<0)
                {
                    phase=ContactPhase.Resting;
                    result=new Cartesian(support,double3.zero).ToUniverse(end);
                    return true;
                }
                if(math.dot(slide,n)<1e-7)
                {
                    var moved=support+slide*h;
                    var radial=math.normalize(moved);
                    if(!Support(moved,radial,out var nextSupport,out var nextNormal)) return false;
                    double diff=math.dot(nextSupport-moved,radial);
                    // Do not glue a fast vehicle to a receding slope.
                    if(diff>=-math.max(.001,g*h*h))
                    {
                        slide=ContactLaw.Resolve(slide,nextNormal,Material,false);
                        result=new Cartesian(nextSupport,slide).ToUniverse(end);
                        phase=ContactPhase.Contact;
                        return true;
                    }
                    result=new Cartesian(moved,slide).ToUniverse(end);
                    return true;
                }
            }

            double fraction=0;
            if(distance>.00001 || normalSpeed>0)
            {
                if(!Terrain.Sweep(p,target.Position,FootRadius,out var hit))
                {
                    if(Terrain.SurfaceDistance(target.Position)<FootRadius-.1) return false;
                    result=free;
                    return true;
                }
                fraction=math.saturate(hit.Distance/math.max(1e-12,travel));
                support=math.lerp(p,target.Position,fraction);
                n=hit.Normal;
            }
            double3 incoming=math.lerp(v,target.Velocity,fraction);
            double3 outgoing=ContactLaw.Resolve(incoming,n,Material,true);
            if(math.dot(incoming,n)<-.45)
            {
                // Report impulse at the sweep hit, including propellant already spent.
                double mass=Powered?math.lerp(motorKnot.Mass.Mass,trialMotor.Mass.Mass,fraction):Launch.Kilograms;
                impact=new GroundImpact(SimulationInstant.FromSeconds(time.Total+(decimal)(fraction*h)),
                    support-n*FootRadius,n,incoming,(outgoing-incoming)*mass);
                phase=ContactPhase.Impacted;
            }
            else phase=ContactPhase.Contact;
            // Spend the residual time along the outgoing direction. Re-test the
            // path so a second wall cannot be skipped by a glancing strike.
            var tail=outgoing*(h*(1-fraction));
            if(math.lengthsq(tail)>1e-10)
            {
                var lifted=support+n*.0003;
                if(!Terrain.Prepare(lifted,lifted+tail,FootRadius,true)) return false;
                if(Terrain.Sweep(lifted,lifted+tail,FootRadius,out var second))
                {
                    tail=math.normalize(tail)*second.Distance;
                    outgoing=ContactLaw.Resolve(outgoing,second.Normal,Material,false);
                }
            }
            result=new Cartesian(support+tail,outgoing).ToUniverse(end);
            return true;
        }

        public void ResumeSurface(int steps,Cartesian node,CelestialSnapshot target,ContactPhase phase,GroundImpact impact)
        {
            if(Terrain==null || target.System!=System || (uint)phase>(int)ContactPhase.Impacted ||
                impact.Instant.Total>target.Instant.Total && impact.NormalSpeed>0) throw new ArgumentException();
            decimal t=target.Instant.Total-SegmentStart.Total-steps*stepSeconds;
            if(steps<0 || t<0 || t>=stepSeconds) throw new ArgumentException();
            Restore(steps,node);
            if(Aircraft!=null) State=Publish(anchor,node);
            Phase=phase;
            LastImpact=impact;
            ObserveSurface();
            if(!Recovery.Water && (Clearance< -FootRadius*4 || ((Aircraft==null || Clearance<12) && !Terrain.Prepare(Local.Position,Local.Position,FootRadius,true))) ||
                !Advance(target,1)) throw new ArgumentException();
        }

        bool AdvanceGround(CelestialSnapshot target,int budget)
        {
            decimal total=target.Instant.Total-SegmentStart.Total;
            if(total<Steps*stepSeconds) return false;
            SurfaceBlocked=false;
            for(int i=0;i<budget;i++)
            {
                decimal t=Steps*stepSeconds;
                decimal dt=Math.Min(stepSeconds,total-t);
                if(!GroundStep(TimeAt(t),(double)dt,out var node,out var phase,out var impact))
                {
                    // Expose the last complete knot if several good steps preceded
                    // the failed cast. Never leave a hidden cursor ahead of the clock.
                    if(TimeAt(t).Total>State.Instant.Total)
                    {
                        var saved=Sample(TimeAt(t));
                        Working=cursor;
                        if(Aircraft!=null) AirState=airKnot;
                        if(Powered){Motor=motorKnot;Recovery=recoveryKnot;}
                        State=Publish(saved,cursor);
                        ObserveSurface();
                    }
                    SurfaceBlocked=true;
                    return false;
                }
                if(dt==stepSeconds)
                {
                    if(Vehicle!=null)
                    {
                        StepSections(TimeAt(t),TimeAt(t+dt),ref node);
                        if(!Wrecked && phase<ContactPhase.Contact)AutomaticCut(ref node,TimeAt(t+dt));
                    }
                    if(Aircraft!=null) airKnot=trialNode.WithMotion(node);
                    if(Powered)
                    {
                        motorKnot=trialMotor;
                        var raised=trialRecovery.Cues & ~recoveryKnot.Cues;
                        recoveryKnot=trialRecovery;
                        if(raised!=0) Cue?.Invoke(raised);
                        if((raised & RecoveryCue.Separation)!=0)
                        {
                            // Enter rails on the exact separation knot, regardless of render cadence.
                            var split=Sample(TimeAt(t+dt));
                            ShedBus(split.Instant,ref airKnot,motorKnot,recoveryKnot);
                            Working=cursor=node;
                            Recovery=recoveryKnot;
                            Motor=motorKnot;
                            AirState=airKnot;
                            State=Publish(split,node);
                            ObserveSurface();
                            if(!Switch(PhysicsMode.Rails,split)) throw new InvalidOperationException("No entry arc");
                            return t+dt==total || Coast(target);
                        }
                    }
                    cursor=node;
                    Steps++;
                    if(impact.NormalSpeed>0){LastImpact=impact;Impact?.Invoke(impact);}
                }
                if(t+dt!=total && i+1<budget) continue;
                if(t+dt!=total) target=Sample(TimeAt(t+dt));
                Working=node;
                Phase=phase;
                if(Aircraft!=null) AirState=trialNode.WithMotion(node);
                if(Powered){Motor=trialMotor;Recovery=trialRecovery;}
                State=Publish(target,node);
                ObserveSurface();
                return t+dt==total;
            }
            return false;
        }
    }
}

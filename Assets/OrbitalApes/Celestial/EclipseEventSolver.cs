using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public readonly struct DiscAlignment
    {
        public readonly double Star, Foreground, Separation, Obscuration;
        public double Outer=>Separation-Star-Foreground;
        public double Inner=>Separation-Math.Abs(Star-Foreground);
        public string Kind=>Outer>=0?"clear":Inner>0?"partial":Foreground>=Star?"total":"annular";

        public DiscAlignment(CelestialSnapshot frame,int blocker,double3 eye)
        {
            double3 a=frame[0].Position-eye,b=frame[blocker].Position-eye;
            double da=math.length(a),db=math.length(b);
            Star=StellarLight.DiskRadius(frame[0].Body.Radius,da);
            Foreground=StellarLight.DiskRadius(frame[blocker].Body.Radius,db);
            Separation=db>=da ? Math.PI : Math.Atan2(math.length(math.cross(a,b)),math.dot(a,b));
            Obscuration=1-StellarLight.Uncovered(Star,Foreground,Separation);
        }

        // Intersection of the shadow axis with the illuminated hemisphere in body coordinates.
        // A grazing penumbra can intersect even when the axis misses.
        public static bool Axis(CelestialSnapshot frame,int receiver,int blocker,out double3 fixedPoint)
        {
            var target=frame[receiver];
            var p=frame[blocker].Position-target.Position;
            var ray=math.normalize(frame[blocker].Position-frame[0].Position);
            double b=-math.dot(p,ray);
            var closest=p+b*ray;
            double d=target.Body.Radius*target.Body.Radius-math.lengthsq(closest);
            fixedPoint=math.mul(math.transpose(target.Rotation.Axes),closest-ray*Math.Sqrt(Math.Max(0,d)));
            return b>0 && d>=0;
        }
    }

    public readonly struct EclipseEvent
    {
        public readonly SimulationInstant First, Maximum, Closest, Last;
        public readonly SimulationInstant? Second, Third;
        public readonly DiscAlignment Peak;
        public double Duration=>(double)(Last.Total-First.Total);

        internal EclipseEvent(SimulationInstant first,SimulationInstant peak,SimulationInstant closest,SimulationInstant last,
            SimulationInstant? second,SimulationInstant? third,DiscAlignment alignment)
        {
            First=first; Maximum=peak; Closest=closest; Last=last; Second=second; Third=third; Peak=alignment;
        }
    }

    // A moon/parent pair, in either order. The observer may be attached to a rotating site.
    // Contacts refer to the astronomical discs, independent of local terrain or horizon.
    public sealed class EclipseEventSolver
    {
        readonly CelestialSystem system;
        readonly int receiver,blocker;
        readonly double3 site;
        readonly double speed,step;

        public EclipseEventSolver(CelestialSystem catalogue,int observer,int foreground,double3 fixedOffset=default)
        {
            system=catalogue; receiver=observer; blocker=foreground; site=fixedOffset;
            int moon=catalogue[observer].Parent==foreground ? observer : foreground;
            int planet=catalogue[moon].Parent;
            if(planet<=0 || planet!=(moon==observer?foreground:observer)) throw new ArgumentException("Expected a moon and its planet");
            var orbit=system[moon].Orbit;
            var year=system[planet].Orbit;
            double r=math.length(site);
            double spin=r*2*Math.PI/system[receiver].SpinPeriod;
            double distance=orbit.Periapsis-r;
            if(distance<=system[foreground].Radius) throw new ArgumentOutOfRangeException(nameof(fixedOffset));
            static double Fastest(KeplerOrbit o)=>Math.Sqrt(o.PairMu*(1+o.E)/o.Periapsis);
            // Bound angular direction and asin(R/d) derivatives using maximum relative speeds.
            static double Bound(double v,double d,double radius)=>v/d*(1+radius/Math.Sqrt(d*d-radius*radius));
            speed=Bound(Fastest(orbit)+spin,distance,system[foreground].Radius)+
                Bound(Fastest(year)+Fastest(orbit)+spin,year.Periapsis-orbit.Apoapsis-r,system[0].Radius);
            step=orbit.Period/12;
        }

        public DiscAlignment At(SimulationInstant t)
        {
            var frame=CelestialEphemeris.EvaluateAll(system,t);
            var body=frame[receiver];
            return new DiscAlignment(frame,blocker,body.Position+math.mul(body.Rotation.Axes,site));
        }

        // Search the entire elapsed interval, including reversed jumps. Return complete
        // contacts even for an interval whose first or last instant is in eclipse.
        public IEnumerable<EclipseEvent> Search(SimulationInstant from,SimulationInstant to)
        {
            bool reverse=to.Total<from.Total;
            decimal start=reverse?to.Total:from.Total;
            double length=(double)Math.Abs(to.Total-from.Total);
            SimulationInstant Time(double t)=>SimulationInstant.FromSeconds(start+(decimal)t);
            DiscAlignment Sample(double t)=>At(Time(t));
            double Contact(double outside,double inside,bool inner=false)
            {
                for(int i=0;i<60 && Math.Abs(inside-outside)>.001;i++)
                {
                    double t=(inside+outside)*.5;
                    var a=Sample(t);
                    if((inner?a.Inner:a.Outer)<0) inside=t; else outside=t;
                }
                return (outside+inside)*.5;
            }

            var events=new List<EclipseEvent>();
            double cursor=0;
            while(cursor<=length)
            {
                double gap=Sample(cursor).Outer;
                if(gap>=0)
                {
                    if(cursor==length) break;
                    cursor=Math.Min(length,cursor+math.clamp(.97*gap/speed,.02,step));
                    continue;
                }
                double Edge(int direction)
                {
                    double t=cursor;
                    for(int i=0;i<10000;i++)
                    {
                        double g=Sample(t).Outer;
                        if(g>=0) return Contact(t,cursor);
                        t+=direction*math.clamp(-.97*g/speed,.02,step);
                    }
                    throw new InvalidOperationException("Unbounded occultation");
                }
                double first=Edge(-1),last=Edge(1);
                // Prefer minimum separation on a plateau of equal coverage (totality).
                double l=first,h=last;
                for(int i=0;i<64 && h-l>.001;i++)
                {
                    double a=l+(h-l)/3,b=h-(h-l)/3;
                    var x=Sample(a); var y=Sample(b);
                    if(x.Obscuration>y.Obscuration || (x.Obscuration==y.Obscuration && x.Separation<y.Separation)) h=b;
                    else l=a;
                }
                double peak=(l+h)*.5;
                var point=Sample(peak);
                // Inner contacts bracket the minimum centre separation, not necessarily
                // the maximum area: the moon's apparent radius varies during a transit.
                l=first; h=last;
                for(int i=0;i<64 && h-l>.001;i++)
                {
                    double a=l+(h-l)/3,b=h-(h-l)/3;
                    if(Sample(a).Inner<Sample(b).Inner) h=b; else l=a;
                }
                double closest=(l+h)*.5;
                bool internalContact=Sample(closest).Inner<0;
                events.Add(new EclipseEvent(Time(first),Time(peak),Time(closest),Time(last),
                    internalContact?Time(Contact(first,closest,true)):(SimulationInstant?)null,
                    internalContact?Time(Contact(last,closest,true)):(SimulationInstant?)null,point));
                if(!reverse) yield return events[events.Count-1];
                cursor=last+.02;
            }
            if(reverse) for(int i=events.Count-1;i>=0;i--) yield return events[i];
        }
    }
}

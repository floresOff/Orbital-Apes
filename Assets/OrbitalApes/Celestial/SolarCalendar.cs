using System;

namespace OrbitalApes.Celestial
{
    public readonly struct SolarDay
    {
        public readonly SimulationInstant Start,Noon,End;
        public readonly SimulationInstant? Rise,Set;
        public readonly double Daylight,NoonAltitude;
        public bool Polar => !Rise.HasValue && !Set.HasValue;

        internal SolarDay(SimulationInstant start,SimulationInstant noon,SimulationInstant end,
            SimulationInstant? rise,SimulationInstant? set,double duration,double altitude)
        {
            Start=start; Noon=noon; End=end; Rise=rise; Set=set;
            Daylight=duration; NoonAltitude=altitude;
        }

        public bool Contains(SimulationInstant t) => t.Total>=Start.Total && t.Total<End.Total;
    }

    // For a prograde planet directly orbiting the star, with Elyria's modest e and tilt.
    // Event probes need just the relative ellipse, not a second full system snapshot.
    public sealed class SolarCalendar
    {
        readonly BodyDefinition body;
        readonly double starRadius;
        public readonly double MeanDay;
        const double Tau=2*Math.PI;

        public SolarCalendar(CelestialSystem system)
        {
            body=system[system.Index("elyria")];
            starRadius=system[body.Parent].Radius;
            MeanDay=1/(1/body.SpinPeriod-1/body.Orbit.Period);
        }

        public SolarGeometry At(SolarSite site,SimulationInstant t) =>
            new(site,BodyRotation.At(body,t),body.Orbit.Evaluate(t),starRadius);

        public SimulationInstant Quarter(SimulationInstant near,int quarter)
        {
            var o=body.Orbit;
            double v=quarter*Math.PI/2;
            double E=Math.Atan2(Math.Sqrt(1-o.E*o.E)*Math.Sin(v),o.E+Math.Cos(v));
            double phase=(E-o.E*Math.Sin(E)-o.MeanAtEpoch)*o.Period/Tau;
            double delta=Math.IEEERemainder(phase-near.PhaseSeconds(o.Period),o.Period);
            return Shift(near,delta);
        }

        static SimulationInstant Shift(SimulationInstant t,double seconds) =>
            SimulationInstant.FromSeconds(t.Total+(decimal)seconds);

        // Start near the wanted transit, then follow the signed angular residual.
        SimulationInstant Transit(SolarSite site,SimulationInstant guess,double target)
        {
            for(int i=0;i<8;i++)
            {
                double d=Math.IEEERemainder(At(site,guess).HourAngle-target,Tau)*MeanDay/Tau;
                if (Math.Abs(d)<.00001) return guess;
                guess=Shift(guess,-d);
            }
            throw new ArithmeticException("Solar transit did not converge");
        }

        public SolarDay Day(SolarSite site,SimulationInstant time,bool upperLimb=false)
        {
            var now=At(site,time);
            var noon=Transit(site,Shift(time,-now.HourAngle*MeanDay/Tau),0);
            var start=Transit(site,Shift(noon,-MeanDay/2),Math.PI);
            var end=Transit(site,Shift(noon,MeanDay/2),Math.PI);
            double length=(double)(end.Total-start.Total);
            double middle=(double)(noon.Total-start.Total);
            double Horizon(double offset)
            {
                var sun=At(site,Shift(start,offset)).Sun;
                return sun.Altitude+(upperLimb ? .5*sun.Diameter : 0);
            }

            // Include the extrema even for very short days near the polar circles.
            double Extreme(double lo,double hi,int sign)
            {
                for(int n=0;n<40 && hi-lo>.0005;n++)
                {
                    double a=(2*lo+hi)/3, b=(lo+2*hi)/3;
                    if (sign*Horizon(a)<sign*Horizon(b)) lo=a;
                    else hi=b;
                }
                return .5*(lo+hi);
            }

            SimulationInstant? rise=null,set=null;
            double light=0, left=0, h=Horizon(0);
            void Integrate(double right)
            {
                double next=Horizon(right);
                if ((h>=0)==(next>=0))
                {
                    if (h>=0) light+=right-left;
                }
                else
                {
                    double a=left,b=right;
                    for(int i=0;i<40 && b-a>.0002;i++)
                    {
                        double c=(a+b)*.5;
                        if ((Horizon(c)>=0)==(h>=0)) a=c;
                        else b=c;
                    }
                    double root=(a+b)*.5;
                    if (h<0) { rise=Shift(start,root); light+=right-root; }
                    else { set=Shift(start,root); light+=root-left; }
                }
                left=right;
                h=next;
            }
            if (Math.Abs(site.Latitude)>1.16)
            {
                Integrate(Extreme(0,middle/2,-1));
                Integrate(Extreme(middle/2,(middle+length)/2,1));
                Integrate(Extreme((middle+length)/2,length,-1));
            }
            else Integrate(middle);
            Integrate(length);
            return new SolarDay(start,noon,end,rise,set,light,At(site,noon).Sun.Altitude);
        }

        public SimulationInstant? Next(SolarSite site,SimulationInstant now,bool rise)
        {
            var day=Day(site,now);
            if (day.Polar) return null;
            var result=rise ? day.Rise : day.Set;
            if (result.HasValue && result.Value.Total>now.Total+.001m) return result;
            day=Day(site,Shift(day.End,1));
            return rise ? day.Rise : day.Set;
        }
    }
}

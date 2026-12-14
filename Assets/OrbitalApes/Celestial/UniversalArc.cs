using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One osculating conic in non-rotating parent axes. SI, including the input epoch.
    public readonly struct UniversalArc
    {
        public readonly SimulationInstant Epoch;
        public readonly Cartesian Initial;
        public readonly double Mu, Alpha, Eccentricity, Periapsis, Period;
        readonly double r0, radial, root;
        public double Apoapsis => Alpha>0 ? (1+Eccentricity)/Alpha : double.PositiveInfinity;

        public UniversalArc(Cartesian origin,double mu,SimulationInstant epoch)
        {
            Initial=origin;
            Mu=mu;
            Epoch=epoch;
            r0=math.length(origin.Position);
            if(!(r0>0 && mu>0 && double.IsFinite(mu) && double.IsFinite(r0))) throw new ArgumentException();
            root=Math.Sqrt(mu);
            radial=math.dot(origin.Position,origin.Velocity)/root;
            Alpha=2/r0-math.lengthsq(origin.Velocity)/mu;
            var h=math.cross(origin.Position,origin.Velocity);
            Eccentricity=math.length(math.cross(origin.Velocity,h)/mu-origin.Position/r0);
            Periapsis=math.lengthsq(h)/mu/(1+Eccentricity);
            Period=Alpha>0 ? 2*Math.PI/(root*Alpha*Math.Sqrt(Alpha)) : double.PositiveInfinity;
            if(!double.IsFinite(Eccentricity+Alpha+Periapsis)) throw new ArgumentException();
        }

        static void Stumpff(double z,out double c,out double s)
        {
            if(Math.Abs(z)<.01)
            {
                c=.5-z*(1d/24-z*(1d/720-z*(1d/40320-z*(1d/3628800-z/479001600))));
                s=1d/6-z*(1d/120-z*(1d/5040-z*(1d/362880-z*(1d/39916800-z/6227020800))));
                return;
            }
            double q=Math.Sqrt(Math.Abs(z));
            c=(1-(z>0?Math.Cos(q):Math.Cosh(q)))/z;
            s=(1-(z>0?Math.Sin(q):Math.Sinh(q))/q)/z;
        }

        // Derivative of the time equation is the instantaneous radius.
        double TimeTerm(double x,out double r,out double u2,out double u3)
        {
            double z=Alpha*x*x;
            Stumpff(z,out double c,out double s);
            u2=x*x*c;
            u3=x*x*x*s;
            r=r0+radial*(x-Alpha*u3)+(1-Alpha*r0)*u2;
            return r0*x+radial*u2+(1-Alpha*r0)*u3;
        }

        public bool TryAt(SimulationInstant date,out Cartesian result)
        {
            result=default;
            if(!(Mu>0)) return false;
            decimal elapsed=date.Total-Epoch.Total;
            double dt=Period<1e18 ? SimulationInstant.FromSeconds(elapsed).PhaseSeconds(Period) : (double)elapsed;
            if(dt==0){result=Initial;return true;}
            double sign=Math.Sign(dt),target=root*Math.Abs(dt);
            double lo=0,hi=Math.Min(Math.Sqrt(r0),target/r0);
            if(!(hi>0) || !double.IsFinite(target)) return false;
            for(int i=0;sign*TimeTerm(sign*hi,out _,out _,out _)<target;i++)
            {
                if(i==63) return false;
                hi*=2;
            }
            double a=hi;
            for(int i=0;i<80;i++)
            {
                double x=sign*a;
                double f=sign*TimeTerm(x,out double r,out double u2,out double u3)-target;
                if(Math.Abs(f)<=4e-15*target && r>0)
                {
                    var p=(1-u2/r0)*Initial.Position+(dt-u3/root)*Initial.Velocity;
                    var v=root*(Alpha*u3-x)/(r*r0)*Initial.Position+(1-u2/r)*Initial.Velocity;
                    if(!math.all(math.isfinite(p)) || !math.all(math.isfinite(v))) return false;
                    result=new Cartesian(p,v);
                    return true;
                }
                if(f<0) lo=a; else hi=a;
                a-=f/r;
                if(!(a>lo && a<hi)) a=(lo+hi)*.5;
            }
            return false;
        }

        // Positive elapsed time from periapsis to a radius, also valid for e=1.
        double FromPeri(double radius)
        {
            double d=Math.Max(0,radius-Periapsis)/Eccentricity;
            double q=Math.Sqrt(.5*Math.Abs(Alpha)*d);
            double x=Alpha==0 ? Math.Sqrt(2*d) : 2*(Alpha>0?
                Math.Asin(Math.Min(1,q)):Math.Log(q+Math.Sqrt(1+q*q)))/Math.Sqrt(Math.Abs(Alpha));
            if(q<1e-4) x=Math.Sqrt(2*d)*(1+Alpha*d/12+3*Alpha*Alpha*d*d/160);
            Stumpff(Alpha*x*x,out _,out double s);
            return (Periapsis*x+Eccentricity*x*x*x*s)/root;
        }

        // First future crossing. No stepping through intermediate revolutions.
        public double Crossing(double radius,bool outward)
        {
            if(outward?r0>=radius:r0<=radius) return 0;
            if(Eccentricity<1e-12 || radius<Periapsis || radius>Apoapsis) return double.PositiveInfinity;
            double start=FromPeri(r0);
            double target=FromPeri(radius);
            if(outward) return radial<0 ? start+target : Math.Max(0,target-start);
            return radial>0 ? Math.Max(0,Period-start-target) : Math.Max(0,start-target);
        }
    }
}

using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // All distances in metres, angles in radians. Flux is bolometric, perpendicular to the ray.
    public readonly struct StellarLight
    {
        public readonly double3 Direction;
        public readonly double Distance, AngularRadius, Flux, Temperature, Visibility;
        public double DirectFlux => Flux*Visibility;

        public StellarLight(CelestialSnapshot frame,double3 eye,int exclude=-1,bool resolveVisibility=true)
        {
            var star=frame[0];
            var vector=star.Position-eye;
            Distance=math.length(vector);
            Direction=math.normalizesafe(vector,new double3(0,0,1));
            AngularRadius=DiskRadius(star.Body.Radius,Distance);
            Temperature=frame.System.StarTemperature;
            double d=math.max(Distance,star.Body.Radius);
            Flux=frame.System.LuminosityWatts/(4*Math.PI*d*d);
            // Spatial receivers integrate occluders per fragment. Do not eclipse them twice.
            Visibility=resolveVisibility?Occultation.Visible(frame,eye,exclude,Direction,Distance,AngularRadius):1;
        }

        public static double DiskRadius(double radius,double distance) =>
            Math.Asin(radius/math.max(radius,distance));

        public static double Uncovered(double a,double b,double separation)
        {
            if (a<=0 || b<0 || separation<0) throw new ArgumentOutOfRangeException();
            if (separation>=a+b) return 1;
            if (b>=a+separation) return 0;
            if (a>=b+separation) return 1-b*b/(a*a);
            // Common chord, with both circular segments expressed in units of the star radius.
            double r=b/a, x=separation/a;
            double u=(x*x+1-r*r)/(2*x),v=(x-u)/r;
            double sector=Math.Acos(math.clamp(u,-1,1))+r*r*Math.Acos(math.clamp(v,-1,1));
            return math.saturate(1-(sector-x*Math.Sqrt(math.max(0,1-u*u)))/Math.PI);
        }
    }
}

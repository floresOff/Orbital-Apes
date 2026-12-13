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

        public StellarLight(CelestialSnapshot frame,double3 eye,int exclude=-1)
        {
            var star=frame[0];
            var vector=star.Position-eye;
            Distance=math.length(vector);
            Direction=math.normalizesafe(vector,new double3(0,0,1));
            AngularRadius=DiskRadius(star.Body.Radius,Distance);
            Temperature=frame.System.StarTemperature;
            double d=math.max(Distance,star.Body.Radius);
            Flux=frame.System.LuminosityWatts/(4*Math.PI*d*d);
            Visibility=1;
            // Keep the dominant foreground occultation. Multiple simultaneous
            // silhouettes require a union, not the product of transit fractions.
            for(int i=1;i<frame.System.Count;i++)
            {
                if (i==exclude) continue;
                var blocker=frame[i];
                var v=blocker.Position-eye;
                double z=math.dot(Direction,v);
                if (z<=0 || z>=Distance) continue;
                double radius=blocker.Body.Radius;
                double miss=math.length(math.cross(Direction,v));
                if (miss>radius+(math.length(v)*star.Body.Radius/d)) continue;
                double sep=math.atan2(miss,z);
                Visibility=math.min(Visibility,Uncovered(AngularRadius,DiskRadius(radius,math.length(v)),sep));
                if (Visibility==0) break;
            }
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

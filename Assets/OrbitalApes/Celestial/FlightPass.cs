using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One prospective revolution of a coastable flight. Samples are for
    // choosing alarm times only. Nothing here observes or pays for science.
    public sealed class FlightPass
    {
        public const int Steps=192;

        public readonly struct Point
        {
            public readonly SimulationInstant Date;
            public readonly double Latitude,Longitude,Altitude,Flux;
            public readonly bool Sight;
            public double U=>.5+Longitude/360;
            public double V=>.5+Latitude/180;
            public bool Sunlit=>Flux>0;

            internal Point(CelestialSnapshot sky,int body,double3 local,bool sight)
            {
                Date=sky.Instant;
                var parent=sky[body];
                var up=math.mul(math.transpose(parent.Rotation.Axes),math.normalize(local));
                ScienceSite.Coordinates(up,out Latitude,out Longitude);
                Altitude=math.length(local)-parent.Body.Radius;
                Flux=new StellarLight(sky,parent.Position+local).DirectFlux;
                Sight=sight;
            }
        }

        public readonly UniversalArc Arc;
        public readonly SimulationInstant Start;
        public readonly double BaseLatitude,BaseLongitude;
        public readonly int Closest,LightChange;
        readonly Point[] path=new Point[Steps+1];
        public Point this[int i]=>path[i];

        public FlightPass(CelestialSystem system,int centre,UniversalArc arc,SimulationInstant start,double3 receiver)
        {
            if(system==null || centre!=system.Index(PlanetScienceProfile.Home) || start.Total<arc.Epoch.Total ||
               !(arc.Period>0 && double.IsFinite(arc.Period) && arc.Mu==system[centre].Mu) ||
               arc.Periapsis<=system[centre].Radius+AtmosphereProfile.For(system[centre].Id).Top ||
               WarpSafety.Next(system,centre,arc).Pending ||
               !(Math.Abs(math.lengthsq(receiver)-1)<1e-6))throw new ArgumentException("Unsupported coast");
            Start=start;
            Arc=arc;
            ScienceSite.Coordinates(receiver,out BaseLatitude,out BaseLongitude);
            double best=double.PositiveInfinity;
            LightChange=Closest=-1;
            for(int i=0;i<=Steps;i++)
            {
                var date=SimulationInstant.FromSeconds(start.Total+(decimal)arc.Period*i/Steps);
                if(!arc.TryAt(date,out var state))throw new ArgumentException("Unresolved track");
                var frame=CelestialEphemeris.EvaluateAll(system,date);
                var ray=new RadioRay(frame,centre,state.Position,receiver);
                var p=new Point(frame,centre,state.Position,ray.Obstacle()==null);
                path[i]=p;
                if(i==0)continue;
                if(ray.Distance<best && p.Sight){best=ray.Distance;Closest=i;}
                // Aim a few samples inside the changed lighting, when possible.
                if(LightChange<0 && p.Sunlit!=path[0].Sunlit)
                {
                    if(i>=3 && path[i-2].Sunlit==p.Sunlit)LightChange=i;
                }
            }
        }

        public double Offset(int i)=>(double)(path[i].Date.Total-Start.Total);

        // Longitude is circular. The nearest point might be across the seam.
        public int Nearest(double u,double v)
        {
            int best=0;
            double distance=double.PositiveInfinity;
            for(int i=0;i<=Steps;i++)
            {
                var p=path[i];
                double du=p.U-u;
                double x=(du-Math.Round(du))*2,y=p.V-v;
                double d=x*x+y*y;
                if(d<distance){distance=d;best=i;}
            }
            return best;
        }
    }
}

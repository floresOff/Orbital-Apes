using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Geometry common to the live receiver and predictions. A local ray
    // needs just the planet spin if every other sphere is provably clear.
    internal readonly struct RadioRay
    {
        readonly CelestialSnapshot sky;
        readonly int home;
        readonly BodyDefinition body;
        readonly double3 station,ray;
        public readonly double Distance,SinElevation;

        public RadioRay(CelestialSnapshot frame,int primary,double3 local,double3 up)
            :this(frame,frame.System.Index("elyria"),primary,local,up){}
        RadioRay(CelestialSnapshot frame,int receiver,int primary,double3 local,double3 up)
            :this(frame[receiver].Body,frame[receiver].Rotation,
                primary==receiver?local:frame[primary].Position-frame[receiver].Position+local,up)
        {
            sky=frame;
            home=receiver;
        }

        public RadioRay(BodyDefinition planet,BodyRotation rotation,double3 fromHome,double3 up)
        {
            sky=null;
            home=0;
            body=planet;
            station=math.mul(rotation.Axes,up)*(planet.Radius+54);
            ray=fromHome-station;
            Distance=math.length(ray);
            SinElevation=math.dot(station,ray)/((planet.Radius+54)*math.max(1e-9,Distance));
        }

        public string Obstacle()
        {
            int count=sky?.System.Count??1;
            double length2=math.max(1e-10,math.lengthsq(ray));
            for(int i=0;i<count;i++)
            {
                var centre=i==home?-station:sky[i].Position-sky[home].Position-station;
                double t=math.saturate(math.dot(centre,ray)/length2);
                var other=i==home?body:sky[i].Body;
                if(math.lengthsq(centre-t*ray)<other.Radius*other.Radius)return other.Name;
            }
            return null;
        }
    }

    internal readonly struct RadioPath
    {
        readonly CelestialSystem system;
        readonly int primary;
        readonly double3 up;
        readonly double clear2;

        public RadioPath(CelestialSystem catalogue,int centre,double3 station)
        {
            system=catalogue;
            primary=centre;
            up=station;
            double radius=centre==catalogue.Index("elyria")?ClearRadius(catalogue,centre):0;
            clear2=radius>catalogue[centre].Radius+54?radius*radius:0;
        }

        public RadioRay At(SimulationInstant date,double3 local)
        {
            if(math.lengthsq(local)<clear2)
            {
                var body=system[primary];
                return new RadioRay(body,BodyRotation.At(body,date),local,up);
            }
            return new RadioRay(CelestialEphemeris.EvaluateAll(system,date),primary,local,up);
        }

        // Sum the relative orbit vectors on the unique tree path to each
        // possible blocker. |sum| >= max_i(peri_i - sum_{j!=i} apo_j).
        // Both endpoints inside this open ball => so is the entire ray.
        static double ClearRadius(CelestialSystem system,int centre)
        {
            double limit=double.PositiveInfinity;
            for(int j=0;j<system.Count;j++)
            {
                if(j==centre)continue;
                int a=centre,b=j;
                double apo=0,longest=0;
                while(a!=b)
                {
                    int i=Math.Max(a,b);
                    var child=system[i];
                    var edge=child.Orbit;
                    if(edge==null || child.Parent<0 || child.Parent>=i)return 0;
                    apo+=edge.Apoapsis;
                    longest=Math.Max(longest,edge.Periapsis+edge.Apoapsis);
                    if(a==i)a=child.Parent;else b=child.Parent;
                }
                limit=Math.Min(limit,longest-apo-system[j].Radius);
            }
            return limit-100; // Conservative margin in metres, including subtraction of barycentric positions.
        }
    }
}

using System;
using Unity.Mathematics;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Geometry belongs to the accepted instant. The player camera has no part
    // in the pinhole projection. Focal lengths and clear apertures here are mm.
    public readonly struct OpticalTrain
    {
        public readonly K Kind;
        public readonly int Width,First,Last,Aperture,Sensor,Joules;
        public int Height=>Width*9/16;
        public const int Stops=6;
        public static bool Fits(K k)=>k==K.Telescope || Dedicated(k);
        public static bool Dedicated(K k)=>k is K.PanCamera or K.SurveyCamera or K.Reflector or K.Observatory;

        OpticalTrain(K k,int width,int first,int last,int aperture,int sensor,int joules)
        {
            Kind=k;Width=width;First=first;Last=last;Aperture=aperture;Sensor=sensor;Joules=joules;
        }

        public static OpticalTrain For(K k)=>k switch
        {
            K.PanCamera=>new(k,768,10,40,9,18,96),
            K.SurveyCamera=>new(k,1024,65,520,98,24,370),
            K.Telescope=>new(k,960,250,2000,212,18,540),
            K.Observatory=>new(k,1600,3000,36000,1160,36,2900),
            K.Reflector=>new(k,1280,1200,14400,464,24,1520),
            _=>throw new ArgumentOutOfRangeException(nameof(k))
        };

        // Effective focal length includes a reversible relay. Do not invent
        // digital resolution by cutting the central pixels out of a wide shot.
        public double Focal(int step)
        {
            if((uint)step>Stops)throw new ArgumentOutOfRangeException(nameof(step));
            return First*Math.Pow((double)Last/First,(double)step/Stops);
        }
        public double WidthRad(int step)=>2*math.atan(Sensor/(2*Focal(step)));
        public double HeightRad(int step)=>2*math.atan(Sensor*9/(32*Focal(step)));
        public double Pitch(int step)=>2*math.atan(Sensor/(2*Width*Focal(step)));
        public double Rayleigh=>1.22*.00055/Aperture;
        public double Limit(int step)=>math.max(Rayleigh,2*Pitch(step));
        public double PixelScale(int step)=>math.degrees(Pitch(step))*3600;
        public int Suggested(double diameter)
        {
            for(int i=Stops;i>0;i--)
                if(HeightRad(i)*.78>=diameter)return i;
            return 0;
        }

        // Front pupil relative to a part pivot in the editor +Y stack frame.
        public double3 Pupil=>Kind switch
        {
            K.PanCamera=>new double3(.145,.043,0),
            K.SurveyCamera=>new double3(0,.448,0),
            K.Observatory=>new double3(0,1.825,0),
            K.Telescope=>new double3(0,.362,0),
            _=>new double3(0,.766,0)
        };
    }

    public readonly struct LensPose
    {
        public readonly double3 Position,Right,Up,Forward;
        public readonly double Bearing,Elevation;
        public readonly int Primary;
        public readonly CelestialSnapshot Frame;
        public double3 Observer=>Frame[Primary].Position+Position;
        public double3 To(int i)=>Frame[i].Position-Frame[Primary].Position-Position;
        public double3 Ray(double x,double y)=>math.normalize(Forward+Right*x+Up*y);
        public double3 Project(double3 ray)=>new(math.dot(ray,Right),math.dot(ray,Up),math.dot(ray,Forward));

        // Local azimuth is east of north. Heading remains defined at zenith
        // and nadir, and changes the roll of a down-looking frame.
        public LensPose(in ScienceSite site,double3 offset,double bearing,double elevation,int target=-1,double3? direction=null)
        {
            if(!math.all(math.isfinite(offset)) || !double.IsFinite(bearing) || !double.IsFinite(elevation) ||
                target < -1 || target>=site.Frame.System.Count)
                throw new ArgumentOutOfRangeException();
            Frame=site.Frame;Primary=site.Primary;
            Position=site.Local.Position+offset;
            var state=Frame[Primary];
            var surface=new SolarSite(site.FixedUp,math.length(Position));
            double3 up=math.mul(state.Rotation.Axes,site.FixedUp);
            double3 east=math.mul(state.Rotation.Axes,surface.East);
            double3 north=math.cross(up,east);
            if(target>=0 || direction.HasValue)
            {
                if(direction.HasValue && (!math.all(math.isfinite(direction.Value)) ||
                    math.lengthsq(direction.Value)<1e-14 || target>=0))throw new ArgumentOutOfRangeException();
                double3 aim=math.normalizesafe(direction??(Frame[target].Position-state.Position-Position),-up);
                double e=math.dot(aim,east),n=math.dot(aim,north);
                if(e*e+n*n>1e-20)bearing=math.degrees(math.atan2(e,n));
                elevation=math.degrees(math.atan2(math.dot(aim,up),math.sqrt(e*e+n*n)));
            }
            Bearing=(bearing%360+360)%360;
            Elevation=math.clamp(elevation,-90,90);
            double az=math.radians(Bearing),el=math.radians(Elevation);
            var horizon=east*math.sin(az)+north*math.cos(az);
            Forward=math.normalize(up*math.sin(el)+horizon*math.cos(el));
            Right=math.normalize(math.cross(up,horizon));
            Up=math.normalize(math.cross(Forward,Right));
        }
    }
}

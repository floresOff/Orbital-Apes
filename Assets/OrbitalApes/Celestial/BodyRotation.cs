using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Equator is inertial. The local atlas has north +Y and prime meridian -Z.
    public readonly struct BodyRotation
    {
        public readonly double3x3 Axes;
        public readonly double3 Spin;
        public readonly double Phase;

        BodyRotation(double3x3 axes,double3 spin,double phase)
        {
            Axes=axes;
            Spin=spin;
            Phase=phase;
        }

        public static BodyRotation At(BodyDefinition body,SimulationInstant time)
        {
            var eq=body.Equator;
            double rate=body.Sense*2*Math.PI/body.SpinPeriod;
            double angle=Math.IEEERemainder(body.Prime+rate*time.PhaseSeconds(body.SpinPeriod),2*Math.PI);
            double c=Math.Cos(angle), s=Math.Sin(angle);
            return new BodyRotation(new double3x3(c*eq.c0+s*eq.c1,eq.c2,s*eq.c0-c*eq.c1),rate*eq.c2,angle);
        }
    }

    public readonly struct SkyDirection
    {
        public readonly double3 Direction;
        public readonly double Altitude, Azimuth, Diameter;
        public double Zenith => Math.PI/2-Altitude;
        public bool Above => Altitude>=0;
        public bool LimbVisible => Altitude+Diameter*.5>=0;

        public SkyDirection(double3 vector,double radius,double3 up,double3 east)
        {
            double length=math.length(vector);
            Direction=vector/length;
            double n=math.dot(Direction,math.cross(up,east)), e=math.dot(Direction,east);
            Altitude=Math.Atan2(math.dot(Direction,up),Math.Sqrt(n*n+e*e));
            Azimuth=n*n+e*e<1e-24 ? 0 : (Math.Atan2(e,n)+2*Math.PI)%(2*Math.PI);
            Diameter=2*Math.Asin(Math.Min(1,radius/length));
        }

        public double Separation(SkyDirection other) =>
            Math.Atan2(math.length(math.cross(Direction,other.Direction)),math.dot(Direction,other.Direction));
    }

    public readonly struct SolarSite
    {
        public readonly double3 Radial, East;
        public readonly double Longitude, Latitude, Radius;

        public SolarSite(double3 radial,double radius)
        {
            if (!(radius>0) || !double.IsFinite(radius) || !(math.lengthsq(radial)>0))
                throw new ArgumentOutOfRangeException();
            Radial=math.normalize(radial);
            double h=math.length(Radial.xz);
            Latitude=Math.Atan2(Radial.y,h);
            Longitude=h<1e-12 ? 0 : Math.Atan2(Radial.x,-Radial.z);
            East=new double3(-Math.Cos(Longitude),0,-Math.Sin(Longitude));
            Radius=radius;
        }

        public SkyDirection Observe(BodyState home,BodyState target) =>
            new(target.Position-home.Position-math.mul(home.Rotation.Axes,Radial*Radius),
                target.Body.Radius,math.mul(home.Rotation.Axes,Radial),math.mul(home.Rotation.Axes,East));
    }

    // Geocentric apparent time, topocentric altitude. Angular quantities in radians.
    public readonly struct SolarGeometry
    {
        public readonly SkyDirection Sun;
        public readonly double Declination, HourAngle;
        public readonly int Season;
        public double LocalDayFraction => .5+HourAngle/(2*Math.PI);
        public bool Morning => HourAngle<0;

        public SolarGeometry(SolarSite site,BodyRotation rotation,OrbitalState orbit,double starRadius)
        {
            var r=rotation.Axes;
            var direction=math.mul(math.transpose(r),-orbit.Position);
            Declination=Math.Atan2(direction.y,math.length(direction.xz));
            HourAngle=Math.IEEERemainder(Math.Atan2(direction.x,-direction.z)-site.Longitude,2*Math.PI);
            Sun=new SkyDirection(-orbit.Position-math.mul(r,site.Radial*site.Radius),starRadius,
                math.mul(r,site.Radial),math.mul(r,site.East));
            Season=((int)Math.Floor(orbit.TrueAnomaly/(Math.PI/2)+1e-13)+4)%4;
        }
    }
}

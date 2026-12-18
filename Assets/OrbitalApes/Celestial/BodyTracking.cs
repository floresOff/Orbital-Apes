using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One finite-distance line of sight from the actual craft. The primary-relative
    // state lives in inertial axes, as do the orbit differences below.
    public readonly struct BodyTracking
    {
        public readonly double3 Direction,AngularVelocity;
        public BodyTracking(CelestialSystem catalogue,int primary,int target,SimulationInstant time,Cartesian ship)
        {
            if((uint)primary>=(uint)catalogue.Count || (uint)target>=(uint)catalogue.Count)
                throw new ArgumentOutOfRangeException();
            var separation=-ship.Position;
            var speed=-ship.Velocity;
            // Catalogue is parent-first. Cancel the common ancestry before summing
            // to avoid subtracting two barycentric AU-scale positions near a moon.
            while(target!=primary)
            {
                bool outbound=target>primary;
                var body=catalogue[outbound?target:primary];
                var orbit=body.Orbit.Evaluate(time);
                int sign=outbound?1:-1;
                separation+=sign*orbit.Position;
                speed+=sign*orbit.Velocity;
                if(outbound)target=body.Parent;else primary=body.Parent;
            }
            double d2=math.lengthsq(separation);
            if(!(d2>1)){Direction=AngularVelocity=default;return;}
            Direction=separation/math.sqrt(d2);
            AngularVelocity=math.cross(separation,speed)/d2;
        }
    }
}

using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One convention for the HUD and for the controller. All axes are
    // planet-centred inertial vectors, including the ground-relative velocity.
    public readonly struct SteeringBasis
    {
        public readonly double3 Up,East,North,Surface,Orbit,Normal,Radial;
        public readonly bool HasSurfaceCourse,HasPlane;
        public SteeringBasis(BodyRotation body,Cartesian motion)
        {
            Up=math.normalizesafe(motion.Position,body.Axes.c1);
            East=math.normalizesafe(math.cross(body.Axes.c1,Up),body.Axes.c0);
            North=math.cross(Up,East);
            var ground=motion.Velocity-math.cross(body.Spin,motion.Position);
            HasSurfaceCourse=math.lengthsq(ground)>.04;
            Surface=HasSurfaceCourse?math.normalize(ground):default;
            Orbit=math.normalizesafe(motion.Velocity,East);
            var perpendicular=math.cross(Up,Orbit);
            HasPlane=math.lengthsq(perpendicular)>1e-16;
            Normal=HasPlane?math.normalize(perpendicular):East;
            Radial=HasPlane?math.normalize(math.cross(Orbit,Normal)):Up;
        }

        public double3 Direction(Sas mode,double3 nose)=>mode switch
        {
            Sas.Prograde=>Orbit,Sas.Retrograde=>-Orbit,
            Sas.Normal=>Normal,Sas.AntiNormal=>-Normal,
            Sas.Radial=>Radial,Sas.RadialIn=>-Radial,
            Sas.SurfacePrograde=>HasSurfaceCourse?Surface:nose,
            Sas.SurfaceRetrograde=>HasSurfaceCourse?-Surface:nose,
            Sas.North=>North,Sas.South=>-North,
            Sas.Vertical=>Up,Sas.Nadir=>-Up,
            _=>nose
        };
    }
}

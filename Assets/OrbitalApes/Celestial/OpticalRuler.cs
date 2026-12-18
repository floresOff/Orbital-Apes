using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One angular ruler for all lenses. Inputs are fractions of the uncropped
    // image, from the bottom left. The result remains stable off the optical axis.
    public readonly struct OpticalRuler
    {
        public readonly double Pixels,Angle,Sampling;
        public double Degrees=>math.degrees(Angle);
        public double ArcSeconds=>Degrees*3600;
        public bool Resolved=>Angle>=Sampling;
        // Only valid if the marked endpoints are opposite limbs of a spherical
        // target whose centre distance is known, not arbitrary surface features.
        public double LimbDiameter(double distance)
        {
            if(!(distance>0) || !double.IsFinite(distance))throw new ArgumentOutOfRangeException(nameof(distance));
            return 2*distance*math.sin(Angle*.5);
        }

        public OpticalRuler(in OpticalTrain lens,int stop,double2 a,double2 b)
        {
            if(!math.all((a>=0) & (a<=1) & (b>=0) & (b<=1)) || lens.Width<=0)throw new ArgumentOutOfRangeException();
            var dimensions=new double2(lens.Width,lens.Height);
            double pitch=lens.Sensor/(lens.Width*lens.Focal(stop));
            var x=new double3((a-.5)*dimensions*pitch,1);
            var y=new double3((b-.5)*dimensions*pitch,1);
            Angle=math.atan2(math.length(math.cross(x,y)),math.dot(x,y));
            Pixels=math.length((b-a)*dimensions);
            Sampling=lens.Limit(stop);
        }
    }
}

using System;
using System.Collections.Generic;
using Unity.Mathematics;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Truth is queried at acquisition. A lab only sees the resulting packet.
    // No noise stream, chunk id or renderer state participates in a measurement.
    public readonly struct PlanetScienceProfile
    {
        public const int Model=1,Rules=1;
        public readonly string BodyId;
        public readonly double Radius,GasTop;
        public readonly bool Mapped,TestDipole,WindModel;
        public const string Home="elyria";

        public PlanetScienceProfile(BodyDefinition body)
        {
            BodyId=body.Id;
            Radius=body.Radius;
            GasTop=AtmosphereProfile.For(body.Id).Top;
            Mapped=BodyId==Home;
            WindModel=BodyId==Home;
            TestDipole=BodyId==Home; // exercise only, never enters forces, climate or the catalogue
        }

        // Diagnostic axial dipole with an inclined moment. B in microtesla,
        // n in body-fixed axes. The test coefficient is defined at the magnetic equator.
        public double3 Field(double3 n,double h)
        {
            if(!TestDipole || !(Radius+h>0))throw new InvalidOperationException("No dipole model");
            var axis=math.normalize(new double3(.27,1,-.38));
            double f=Radius/(Radius+h);
            return 29*f*f*f*(3*math.dot(axis,n)*n-axis);
        }

        // Shared by the editor and accepted flight state. Use the cleanest retained sensor.
        public static double Separation(IReadOnlyList<VehiclePart> parts)
        {
            double best=0;
            for(int i=0;i<parts.Count;i++)
            {
                var sensor=parts[i];
                if(sensor.kind!=K.Magnetometer)continue;
                double nearest=10;
                for(int j=0;j<parts.Count;j++)
                {
                    var p=parts[j];
                    if(p.Spec.Motor || ScienceSpec.For(p.kind).Antenna)
                        nearest=Math.Min(nearest,(sensor.position-p.position).magnitude);
                }
                best=Math.Max(best,nearest);
            }
            return best;
        }

        // Returned dry material has no simulated mineral composition. A labelled
        // analogue sieve exercises the sample pipeline using the surveyed slope.
        public static double TestCoarsePercent(ScienceReading r)
        {
            if(!r.Physical || r.mode!=SiteMode.Ground || !r.surveyed)
                throw new InvalidOperationException("No surveyed soil");
            return 12+58*Math.Sin(Math.Min(90,Math.Abs(r.third))*Math.PI/180);
        }
    }
}

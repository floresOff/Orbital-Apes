using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Provisional optical profiles. SI at the public boundary, km on GPU.
    public readonly struct AtmosphereProfile
    {
        public readonly string Id;
        public readonly double Top,Pressure,Temperature,LapseRate,MolarMass,RayHeight,AerosolHeight;
        public readonly double3 Rayleigh,Aerosol;
        public readonly double Asymmetry,Coverage;

        AtmosphereProfile(string id,double top,double pressure,double temperature,double lapse,double molar,
            double rayHeight,double aerosolHeight,double molecular,double haze,double3 tint,double g,double clouds)
        {
            Id=id; Top=top; Pressure=pressure; Temperature=temperature; LapseRate=lapse; MolarMass=molar;
            RayHeight=rayHeight; AerosolHeight=aerosolHeight; Asymmetry=g; Coverage=clouds;
            var ratio=550.0/new double3(680,550,450);
            Rayleigh=molecular*ratio*ratio*ratio*ratio;
            Aerosol=haze*tint*ratio;
        }

        public static AtmosphereProfile For(string id)=>id switch
        {
            "elyria"=>new(id,90000,101325,288,.0065,.02896,8600,1550,13.4e-6,5.2e-6,new double3(1),.76,.51),
            "vespera"=>new(id,110000,4800000,640,.008,.043,12900,6100,28e-6,61e-6,new double3(.67,.92,1.35),.71,.9),
            "rubis"=>new(id,52000,900,227,.004,.043,9600,4800,.32e-6,4.7e-6,new double3(1.7,.78,.42),.63,.18),
            _=>default
        };

        public double2 Density(double h)
        {
            double taper=1-math.smoothstep(.78*Top,Top,h);
            return taper*math.exp(-math.max(0,h)/new double2(RayHeight,AerosolHeight));
        }

        // Integrate column lengths. Below-horizon directions are clipped by the caller.
        public double2 Column(double radius,double altitude,double cosine)
        {
            double r=radius+altitude, b=r*cosine;
            double length=Math.Sqrt(math.max(0,b*b+(Top-altitude)*(radius+Top+r)))-b;
            double2 sum=0;
            const int count=64;
            for(int i=0;i<count;i++)
            {
                double d=length*(i+.5)/count;
                sum+=Density(Math.Sqrt(r*r+d*(2*b+d))-radius);
            }
            return sum*(length/count);
        }

        public double3 Transmission(double2 column)=>math.exp(-Rayleigh*column.x-Aerosol*column.y);
        public static double Phase(double mu,double g)=>(1-g*g)/(4*Math.PI*Math.Pow(1+g*g-2*g*mu,1.5));
    }
}

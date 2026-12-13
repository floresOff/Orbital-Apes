using System;
using System.Globalization;
using OrbitalApes.Celestial;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    public enum DistanceUnit { Auto, Metres, Kilometres, MillionKm, Au, Elyrian }

    // Display ratios only. Physical states and save files never pass through this class.
    public sealed class DisplayUnits
    {
        public const double Au=149597870700d;
        public readonly double EU, MassUnit, GravityUnit, RadiusUnit;
        public DistanceUnit DistanceMode { get; set; }
        public bool Kilograms, RelativeGravity, RelativeRadius, Seconds;

        public DisplayUnits(CelestialSystem catalogue)
        {
            if (catalogue.Revision!="OA-CS-001.R1")
                throw new ArgumentException("Expected OA-CS-001.R1 unit references");
            var e=catalogue[catalogue.Index("elyria")];
            EU=e.Orbit.A;
            RadiusUnit=e.Radius;
            MassUnit=e.Mass;
            GravityUnit=e.Mu/(e.Radius*e.Radius);
        }

        static string Number(double n)
        {
            double a=Math.Abs(n);
            return n.ToString(a>=1e8 || (a>0 && a<.0001) ? "0.####E+0" :
                a<1 ? "0.#######" : a<100 ? "0.#####" : a<10000 ? "0.###" : "0.##",
                CultureInfo.InvariantCulture).Replace('.',',');
        }

        public string Distance(double m,bool local=false)
        {
            var unit=DistanceMode==DistanceUnit.Auto ? (local ? DistanceUnit.Kilometres : DistanceUnit.Elyrian) : DistanceMode;
            return unit switch
            {
                DistanceUnit.Elyrian=>Number(m/EU)+" ЭЕ",
                DistanceUnit.Au=>Number(m/Au)+" au",
                DistanceUnit.MillionKm=>Number(m/1e9)+" млн км",
                DistanceUnit.Kilometres=>Number(m/1000)+" км",
                _=>Number(m)+" м"
            };
        }

        public string Mass(double kg) => Kilograms ? Number(kg)+" кг" : Number(kg/MassUnit)+" MЭ";
        public string Gravity(double g) => RelativeGravity ? Number(g/GravityUnit)+" gЭ" : Number(g)+" м/с²";
        public string Radius(double r) => RelativeRadius ? Number(r/RadiusUnit)+" RЭ" : Number(r/1000)+" км";
        public string Period(double t) => Seconds ? Number(t)+" с" : Number(t/86400)+" зем. сут";
    }

    [Flags]
    public enum ChartLayers { Orbits=1, Bodies=2, Labels=4, Motion=8 }

    // Centre and half-height are metres in the projected primary's plane.
    // The local chart is independent of the Unity camera, render origin and time warp.
    public sealed class OrbitalMap
    {
        public int Selected { get; internal set; }
        public int Primary { get; private set; }
        public bool Following { get; private set; }
        public bool Physical { get; set; }
        public ChartLayers Layers=ChartLayers.Orbits|ChartLayers.Bodies|ChartLayers.Labels|ChartLayers.Motion;
        public bool Shows(ChartLayers layer) => (Layers&layer)!=0;
        public double Range { get; private set; }
        public double Fit { get; private set; }
        public double2 Centre { get; private set; }
        double minRange;
        double3x3 plane;

        internal void Reset(CelestialSystem catalogue,int primary,double fit)
        {
            Primary=primary;
            plane=primary==0 ? KeplerOrbit.Plane : catalogue[primary].Equator;
            Fit=Range=fit;
            minRange=Math.Max(1.25*catalogue[primary].Radius,fit/2000);
            Following=false;
            Centre=default;
        }

        public double2 Project(double3 relative) => new(math.dot(relative,plane.c0),math.dot(relative,plane.c1));
        public double2 Point(CelestialSnapshot snapshot,int index)
        {
            if (index==Primary) return default;
            var state=snapshot[index];
            if (state.Body.Parent!=Primary) throw new ArgumentException("Body outside primary system");
            return Project(state.Relative.Position);
        }

        public double2 ToChart(double2 position) => (position-Centre)*(500/Range);
        public double2 FromChart(double2 offset) => Centre+offset*(Range/500);
        internal void Track(CelestialSnapshot snapshot)
        {
            if (Following) Centre=Point(snapshot,Selected);
        }
        internal void Lock(CelestialSnapshot snapshot,bool follow)
        {
            Centre=Point(snapshot,Selected);
            Following=follow;
        }
        public void Pan(double2 delta)
        {
            Following=false;
            Centre=math.clamp(Centre-delta*(Range/500),-Fit,Fit);
        }
        public void Zoom(double factor,double2 cursor)
        {
            if (!double.IsFinite(factor) || factor<=0) return;
            var next=math.clamp(Range*factor,minRange,Fit*2);
            if (!Following) Centre=math.clamp(Centre+cursor*((Range-next)/500),-Fit,Fit);
            Range=next;
        }
    }
}

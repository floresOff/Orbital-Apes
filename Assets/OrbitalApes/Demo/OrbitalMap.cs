using System;
using System.Globalization;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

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

        public void Scientific(bool enable)
        {
            DistanceMode=enable ? DistanceUnit.Au : DistanceUnit.Auto;
            Kilograms=Seconds=enable;
            RelativeRadius=RelativeGravity=false;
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
            var unit=local && DistanceMode==DistanceUnit.Au && Kilograms ? DistanceUnit.Kilometres : DistanceMode==DistanceUnit.Auto ? (local ? DistanceUnit.Kilometres : DistanceUnit.Elyrian) : DistanceMode;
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

    public enum PathKind { Closed, Flyby, Timed }
    public readonly struct TrajectorySegment
    {
        public readonly int Centre;
        public readonly SimulationInstant? Start, End;
        public readonly PathKind Kind;
        public readonly Color Style;
        readonly Func<SimulationInstant,OrbitalState> sample;
        public TrajectorySegment(int centre,PathKind kind,Color style,Func<SimulationInstant,OrbitalState> sample,
            SimulationInstant? start=null,SimulationInstant? end=null)
        {
            if (centre<0 || start?.Total>end?.Total) throw new ArgumentException();
            Centre=centre; Kind=kind; Style=style;
            this.sample=sample ?? throw new ArgumentNullException(nameof(sample));
            Start=start; End=end;
        }
        public OrbitalState At(SimulationInstant t)
        {
            if (t.Total<Start?.Total || t.Total>End?.Total) throw new ArgumentOutOfRangeException(nameof(t));
            return sample(t);
        }
    }

    // Camera distances and translations are metres. This rig never writes to the ephemeris.
    public sealed class OrbitalMap
    {
        public int Selected { get; internal set; }
        public int Target { get; private set; }
        public bool Following { get; private set; }
        public ChartLayers Layers=ChartLayers.Orbits|ChartLayers.Bodies|ChartLayers.Labels|ChartLayers.Motion;
        public bool Shows(ChartLayers layer) => (Layers&layer)!=0;
        public double Range { get; private set; }
        public double Goal { get; private set; }
        public double3 Centre { get; private set; }
        public double3 Eye => Centre-(double3)(float3)(Attitude*Vector3.forward)*Range;
        public Quaternion Attitude => Quaternion.Euler((float)pitch,(float)yaw,0);
        public bool Moving => phase<1;
        double pitch=18, yaw=57, nextPitch=18, nextYaw=57;
        double phase=1, initial, min, max;
        double3 pan, departure, fixedPoint;
        int previous;
        public void Aim(double azimuth,double elevation)
        {
            nextYaw=yaw=azimuth;
            nextPitch=pitch=math.clamp(elevation,-89.99,89.99);
        }
        public void Rotate(double dx,double dy)
        {
            nextYaw+=dx;
            nextPitch=math.clamp(nextPitch+dy,-89.99,89.99);
        }
        public void Fly(CelestialSnapshot snapshot,int target,double distance,bool animate=true,bool follow=true)
        {
            var next=snapshot[target].Position;
            previous=Target;
            departure=Centre-snapshot[previous].Position;
            Target=target;
            min=1.12*snapshot[target].Body.Radius;
            max=snapshot["nox"].Body.Orbit.Apoapsis*6;
            Goal=math.clamp(distance,min,max);
            fixedPoint=next;
            Following=follow;
            pan=default;
            initial=Range;
            phase=animate && initial>0 ? 0 : 1;
            if (!Moving) { Centre=next; Range=Goal; }
        }

        public void Advance(CelestialSnapshot snapshot,double dt)
        {
            double decay=1-Math.Exp(-13*dt);
            pitch+=(nextPitch-pitch)*decay;
            yaw+=(nextYaw-yaw)*decay;
            if (Moving)
            {
                phase=math.min(1,phase+dt/1.12);
                double t=math.smoothstep(0d,1d,phase);
                var from=snapshot[previous].Position+departure;
                var to=Following ? snapshot[Target].Position : fixedPoint;
                // Pull back before crossing between unrelated systems. Decouple panning
                // from log zoom so the destination is centred before the final dive.
                double gap=math.distance(from,to);
                double apex=math.max(math.max(initial,Goal),gap*1.65);
                double a=initial>=apex ? 0 : .38, b=Goal>=apex ? 1 : .62;
                double blend=math.smoothstep(a*.55,1-(1-b)*.55,t);
                Centre=math.lerp(from,to,blend);
                double up=a==0 ? 1 : math.smoothstep(0d,a,t);
                double down=b==1 ? 0 : math.smoothstep(b,1d,t);
                Range=math.exp(math.lerp(math.lerp(math.log(initial),math.log(apex),up),math.log(Goal),down));
            }
            else
            {
                Centre=(Following ? snapshot[Target].Position : fixedPoint)+pan;
                Range=math.exp(math.lerp(math.log(Range),math.log(Goal),decay));
            }
        }
        public void Pan(double2 screenFraction)
        {
            if (Moving) return;
            fixedPoint=Centre-pan;
            Following=false;
            var shift=Attitude*new Vector3((float)screenFraction.x,(float)screenFraction.y,0);
            pan-=(double3)(float3)shift*(Range*.89045737);
        }
        public void Zoom(double factor)
        {
            if (double.IsFinite(factor) && factor>0) Goal=math.clamp(Goal*factor,min,max);
        }
    }
}

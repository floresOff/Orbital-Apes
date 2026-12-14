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
        internal double3 TrackedOffset;
        public int Target { get; private set; }
        public bool Following { get; private set; }
        public ChartLayers Layers=ChartLayers.Orbits|ChartLayers.Bodies|ChartLayers.Labels|ChartLayers.Motion;
        public bool Shows(ChartLayers layer) => (Layers&layer)!=0;
        public double Range { get; private set; }
        public double Goal { get; private set; }
        public double3 Centre { get; private set; }
        public double3 Eye => Centre-Forward*Range;
        public Quaternion Attitude => Quaternion.Euler((float)pitch,(float)yaw,0);
        public bool Moving => phase<1;
        double pitch=18, yaw=57, nextPitch=18, nextYaw=57;
        public int ReferenceBody { get; private set; }
        double phase=1, initial, duration, max, radius;
        double3 departure, fixedPoint, offset;
        int previous;
        bool detached, autoFrame;
        double3 Forward => math.normalize((double3)(float3)(Attitude*Vector3.forward));
        static double Clearance(double r) => math.max(100,math.min(2500,r*.004));
        public void Aim(double azimuth,double elevation)
        {
            nextYaw=yaw=azimuth;
            nextPitch=pitch=math.clamp(elevation,-89.99,89.99);
        }

        public void Interrupt()
        {
            if (!Moving) return;
            phase=1;
            fixedPoint=Centre;
            Following=false;
            offset=default;
            Goal=Range;
        }

        public void Rotate(double dx,double dy)
        {
            if (dx==0 && dy==0) return;
            Interrupt();
            nextYaw+=dx;
            nextPitch=math.clamp(nextPitch+dy,-89.99,89.99);
        }

        public void Fly(CelestialSnapshot snapshot,int target,double distance,bool animate=true,bool follow=true)
        {
            var next=snapshot[target].Position;
            TrackedOffset=default;
            previous=Target;
            detached=!Following || Moving;
            departure=detached ? Centre : Centre-snapshot[previous].Position;
            Target=ReferenceBody=target;
            radius=snapshot[target].Body.Radius;
            max=snapshot["nox"].Body.Orbit.Apoapsis*6;
            Goal=math.clamp(distance,radius+Clearance(radius),max);
            fixedPoint=next;
            Following=follow;
            autoFrame=false;
            offset=default;
            initial=Range;
            phase=animate && initial>0 ? 0 : 1;
            if (!Moving) { Centre=next; Range=Goal; return; }
            double gap=math.distance(Centre,next);
            double travel=math.log(math.max(math.max(initial,Goal),gap*1.6)/math.min(initial,Goal));
            duration=math.clamp(.31+.078*travel+.18*gap/(gap+Goal),.32,1.48);
        }

        // Reversible scale-dependent centre. The context id has hysteresis, but
        // never selects a body and never participates in the camera interpolation.
        double3 Anchor(CelestialSnapshot s)
        {
            if (!Following) return fixedPoint;
            double3 centre=s[Target].Position+TrackedOffset;
            if (!autoFrame) return centre;
            int id=Target;
            while (id>0)
            {
                var body=s[id].Body;
                int parent=body.Parent;
                double ratio=Range/body.Orbit.A;
                double blend=parent==0 ? math.smoothstep(1.35,3.8,ratio) : math.smoothstep(3d,7d,ratio);
                if (blend<.4) ReferenceBody=id;
                else if (blend>.6) ReferenceBody=parent;
                if (blend<=0) break;
                centre=math.lerp(centre,s[parent].Position,blend);
                if (blend<1) break;
                id=parent;
            }
            return centre;
        }

        public void Advance(CelestialSnapshot snapshot,double dt)
        {
            double decay=1-Math.Exp(-23*dt);
            pitch+=(nextPitch-pitch)*decay;
            yaw+=(nextYaw-yaw)*decay;
            if (Moving)
            {
                phase=math.min(1,phase+dt/duration);
                var from=detached ? departure : snapshot[previous].Position+departure;
                var to=Following ? snapshot[Target].Position : fixedPoint;
                double apex=math.max(math.max(initial,Goal),math.distance(from,to)*1.6);
                double rise=math.log(apex/initial), fall=math.log(apex/Goal);
                double a=.76*rise/(rise+fall+1e-10), b=a+.24;
                double up=rise==0 ? 1 : math.smoothstep(0d,a,phase);
                double down=fall==0 ? 0 : math.smoothstep(b,1d,phase);
                Centre=math.lerp(from,to,math.smoothstep(a,math.min(1,b),phase));
                Range=math.exp(math.log(initial)+rise*up-fall*down);
                if (!Moving) { Centre=to; Range=Goal; }
            }
            else
            {
                // Log altitude near a body, log distance in open space.
                double baseR=Following ? math.min(radius,math.min(Range,Goal)*.999999) : 0;
                Range=baseR+math.exp(math.lerp(math.log(Range-baseR),math.log(Goal-baseR),decay));
                offset*=1-decay;
                Centre=Anchor(snapshot)+offset;
            }
            // Also covers pan, interrupted flights and a moon crossing the line of sight.
            double3 eye=Eye;
            for (int i=0;i<snapshot.System.Count;i++)
            {
                var v=eye-snapshot[i].Position;
                double r=snapshot[i].Body.Radius;
                double safe=r+Clearance(r);
                if (math.lengthsq(v)>=safe*safe) continue;
                Centre+=math.normalizesafe(v,-Forward)*safe-v;
                eye=Eye;
            }
        }

        public void Pan(double2 screenFraction)
        {
            if (math.lengthsq(screenFraction)==0) return;
            Interrupt();
            Following=false;
            offset=default;
            var shift=Attitude*new Vector3((float)screenFraction.x,(float)screenFraction.y,0);
            fixedPoint=Centre-(double3)(float3)shift*(Range*.89045737);
        }

        public static double Notches(double raw,bool nativeWindows,bool fast,bool fine)
        {
            double steps=nativeWindows ? raw/120 : raw;
            if (!double.IsFinite(steps)) return 0;
            return math.clamp(steps,-4,4)*(fine?.24:fast?1.95:1);
        }

        public static double Sensitivity(double altitude,double r)
        {
            double h=altitude/r;
            return .185+.19*h/(h+1.6)+.37*h/(h+75);
        }

        public void Wheel(CelestialSnapshot s,double steps,int hit=-1)
        {
            if (steps==0) return;
            Interrupt();
            if (steps>0 && hit>=0 && (!Following || hit!=Target))
            {
                // Retarget without moving the eye. Dissolve the lateral offset
                // together with the zoom impulse. A wheel gesture never selects.
                double3 point=s[hit].Position;
                Target=ReferenceBody=hit;
                Following=true;
                radius=s[hit].Body.Radius;
                var eye=Eye;
                Range=Goal=math.max(radius+Clearance(radius),math.distance(eye,point));
                Centre=eye+Forward*Range;
                autoFrame=true;
                offset=Centre-Anchor(s);
            }
            autoFrame=true;
            double r=Following ? radius : 0;
            double floor=Following ? Clearance(r) : 100;
            double h=math.max(floor,Range-r);
            double pending=math.max(floor,Goal-r);
            if ((Goal-Range)*steps>0) pending=h;
            double gain=Sensitivity(pending,radius);
            double limit=math.min(2.35,4*gain);
            double delta=math.clamp(math.log(pending/h)-steps*gain,-limit,limit);
            Goal=math.clamp(r+h*math.exp(delta),r+floor,max);
        }

        // Absolute ratios used by the automated survey, not mouse input.
        public void Zoom(double factor)
        {
            if (!double.IsFinite(factor) || factor<=0) return;
            Interrupt();
            Goal=math.clamp(Goal*factor,Following ? radius+Clearance(radius) : 100,max);
        }
    }
}

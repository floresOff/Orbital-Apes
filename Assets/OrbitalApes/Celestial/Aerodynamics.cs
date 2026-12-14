using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum AirShape { Sphere, Box, Cylinder, Cone, Capsule, Wing }
    public enum Skin { Metal, Shield, Ceramic }

    public readonly struct HeatLayer
    {
        public readonly double Mass,SpecificHeat,Emissivity,Conductance,Limit;
        public double Capacity=>Mass*SpecificHeat;
        HeatLayer(double kg,double cp,double epsilon,double wattsPerK,double limit)
        {Mass=kg;SpecificHeat=cp;Emissivity=epsilon;Conductance=wattsPerK;Limit=limit;}
        public static HeatLayer For(Skin skin)=>skin switch
        {
            Skin.Metal=>new(6,500,.34,54,920),
            Skin.Shield=>new(18,1150,.87,3,1790),
            Skin.Ceramic=>new(12,910,.93,9,2050),
            _=>throw new ArgumentOutOfRangeException()
        };
    }

    // SI. A scalar inertia deliberately represents an isotropic test article.
    public sealed class Airframe
    {
        public readonly AirShape Shape;
        public readonly double Area,Nose,Inertia,DragScale,Trim;
        public readonly double3 PressureCentre,MassCentre;
        public readonly bool Wind,Enabled;
        public readonly Skin Material;
        public readonly SimulationInstant? StallEpoch;
        public double TrimAt(SimulationInstant date)
        {
            if(!StallEpoch.HasValue) return Trim;
            double t=(double)(date.Total-StallEpoch.Value.Total);
            return Trim+math.radians(26d)*(math.smoothstep(9,13,t)-math.smoothstep(18,22,t));
        }
        public Airframe(AirShape shape,double area,double nose,double inertia,Skin skin=Skin.Metal,
            bool wind=true,bool enabled=true,double dragScale=1,double trimDegrees=5,
            double3? pressureCentre=null,double3 massCentre=default,SimulationInstant? stallEpoch=null)
        {
            if(!(area>0 && nose>0 && inertia>0 && dragScale>0 &&
                double.IsFinite(area+nose+inertia+dragScale+math.abs(trimDegrees))) ||
                (uint)shape>5 || (uint)skin>2) throw new ArgumentOutOfRangeException();
            Shape=shape;Area=area;Nose=nose;Inertia=inertia;Material=skin;
            Wind=wind;Enabled=enabled;DragScale=dragScale;Trim=math.radians(trimDegrees);
            StallEpoch=stallEpoch;
            MassCentre=massCentre;
            PressureCentre=pressureCentre??new double3(0,0,shape==AirShape.Sphere?0:shape==AirShape.Wing?-.08:-.14);
            if(!math.all(math.isfinite(MassCentre+PressureCentre))) throw new ArgumentException();
        }
    }

    public readonly struct ThermalState
    {
        public readonly double Surface,Core,Absorbed;
        public ThermalState(double skin,double core,double joules=0){Surface=skin;Core=core;Absorbed=joules;}
        public static ThermalState Initial=>new(288,288);
        public static ThermalState operator +(ThermalState a,ThermalState b)=>
            new(a.Surface+b.Surface,a.Core+b.Core,a.Absorbed+b.Absorbed);
        public static ThermalState operator *(ThermalState a,double k)=>new(a.Surface*k,a.Core*k,a.Absorbed*k);
        public double Radiation(HeatLayer layer,double area,double ambient)=>
            5.670374419e-8*layer.Emissivity*area*(math.pow(Surface,4)-math.pow(ambient,4));
        public ThermalState Rates(HeatLayer layer,double area,double ambient,double flux,double mass)
        {
            double input=area*flux;
            double inside=layer.Conductance*(Surface-Core);
            return new ThermalState((input-Radiation(layer,area,ambient)-inside)/layer.Capacity,
                inside/(mass*700),input);
        }
    }

    public readonly struct AirLoads
    {
        public readonly AtmosphericSample Air;
        public readonly double3 Relative,Drag,Lift,Torque;
        public readonly double Speed,Mach,Angle,Cd,Cl,Dynamic,Flux;
        public double3 Force=>Drag+Lift;
        public AirLoads(AtmosphericSample air,Airframe model,double3 velocity,double3x3 axes,double3 omega,SimulationInstant date=default,double centreShift=0)
        {
            this=default;
            Air=air;
            if(air.Vacuum) return;
            Relative=velocity-air.Velocity;
            Speed=math.length(Relative);
            Mach=Speed/air.Sound;
            Dynamic=.5*air.Density*Speed*Speed;
            if(!model.Enabled || Speed<1e-8) return;
            double3 dir=Relative/Speed;
            double3 local=math.mul(math.transpose(axes),dir);
            double forward=local.z;
            Angle=math.atan2(-local.y,forward);
            double areaLoad=Dynamic*model.Area;
            double side=math.sqrt(math.max(0,1-forward*forward));
            bool wing=model.Shape==AirShape.Wing;
            Cl=wing?LiftCoefficient(Angle,Mach)*(1-local.x*local.x):0;
            Cd=model.DragScale*DragCoefficient(model.Shape,local,side,Mach,Cl);
            Drag=-dir*(areaLoad*Cd);
            Lift=math.normalizesafe(math.cross(dir,axes.c0))*(areaLoad*Cl);
            Torque=Moment(axes,model,Drag+Lift,omega,areaLoad,Speed,centreShift);
            if(wing)
            {
                // Tail weathercock stability about trim (including post-stall flow).
                Torque+=axes.c0*(areaLoad*1.12*math.sin(Angle-model.TrimAt(date)));
            }
            Flux=HeatFlux(air.Density,Speed,Mach,model.Nose,model.Shape,forward);
        }

        public static double3 Moment(double3x3 axes,Airframe m,double3 force,double3 omega,double qA,double speed,double centreShift=0)
        {
            double3 arm=math.mul(axes,m.PressureCentre-m.MassCentre-new double3(0,0,centreShift));
            double damping=qA*(m.Shape==AirShape.Wing?6:1.6)/math.max(1,speed);
            return math.cross(arm,force)-damping*omega;
        }

        public static double LiftCoefficient(double alpha,double mach)
        {
            double a=math.abs(alpha);
            double attached=4.8*alpha;
            double stalled=.65*math.sin(2*alpha);
            return math.lerp(attached,stalled,math.smoothstep(.23,.44,a))/
                math.sqrt(1+.48*mach*mach);
        }

        public static double DragCoefficient(AirShape shape,double3 local,double side,double mach,double lift)
        {
            double cd=shape switch
            {
                AirShape.Sphere=>.47,
                AirShape.Box=>1.04*math.csum(math.abs(local)),
                AirShape.Cylinder=>.8+.42*side,
                AirShape.Cone=>.22+.72*side+.76*math.max(0,-local.z),
                AirShape.Capsule=>1.21-.48*side-.38*math.max(0,-local.z),
                AirShape.Wing=>.025+.075*lift*lift+1.24*local.y*local.y+.35*local.x*local.x,
                _=>throw new ArgumentOutOfRangeException()
            };
            double wave=math.smoothstep(.65,1.08,mach)*(1-.68*math.smoothstep(1.08,3.8,mach));
            return cd+wave*(shape==AirShape.Sphere?.49:shape==AirShape.Wing?.14:.29);
        }

        // Game approximation for air. k in kg^0.5/m, output W/m^2.
        public static double HeatFlux(double rho,double speed,double mach,double nose,AirShape shape,double forward)
        {
            if(rho<=0 || mach<=2) return 0;
            double coupling=shape==AirShape.Sphere?1:(shape==AirShape.Capsule?.89:1)*(1+.23*(1-forward));
            return 1.8e-4*math.sqrt(rho/nose)*speed*speed*speed*coupling*math.smoothstep(2,5,mach);
        }
    }
}

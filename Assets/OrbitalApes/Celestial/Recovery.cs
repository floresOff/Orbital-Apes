using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum ReturnPhase { None, Turn, Brake, Cutoff, Coast, Entry, Descent, Contact, Landed, Floating, Failed }
    public enum Fabric { Packed, Extracting, Reefed, Open, Torn, Lost, Used }
    [Flags] public enum RecoveryCue
    {
        Entry=1, HeatingPeak=2, HighQ=4, Deployment=8, Shock=16,
        Foot=32, Hard=64, Splash=128, Critical=256, Failure=512, Separation=1024
    }

    [Serializable] public struct Integrity
    {
        public double Damage;
        public bool Failed=>Damage>=1;
        public void Load(double temperature,double limit,double impulse,double strength,double dt)
        {
            Damage=math.saturate(Damage+dt*math.max(0,temperature/limit-1)+math.max(0,impulse/strength-1));
        }
    }

    [Serializable] public struct Canopy
    {
        public Fabric Stage;
        public double Fill,Force,Peak,Age;
        public Integrity Lines;
        public bool Active=>Stage>=Fabric.Extracting && Stage<=Fabric.Torn;
        public static bool Safe(bool main,double height,AirLoads f,double temp)=>
            height>15 && height<(main?3500:11000) && f.Air.Pressure>18000 && f.Dynamic>3 &&
            f.Dynamic<(main?1750:12000) && f.Speed<(main?64:190) && f.Mach<(main?.28:.78) && temp<580;

        public void Step(bool main,bool deploy,bool cut,AirLoads f,double dt,ref RecoveryCue events)
        {
            Force=0;
            if(cut && Active) Stage=Fabric.Used;
            if(deploy && Stage==Fabric.Packed && !cut)
            {
                Stage=Fabric.Extracting;
                events|=RecoveryCue.Deployment;
            }
            if(!Active) {Fill=math.max(0,Fill-dt);return;}
            Age+=dt;
            double capacity=main?540:28;
            double target=math.smoothstep(.35,main?9:5,Age);
            // Reef until line tension allows more fabric. A gust can still overload it.
            target=math.min(target,65000/math.max(1,f.Dynamic*capacity));
            Fill+=math.clamp(target-Fill,0,dt*(main?.21:.35));
            Force=f.Dynamic*capacity*Fill;
            if(Force>34000 && Peak<34000) events|=RecoveryCue.Shock;
            Peak=math.max(Peak,Force);
            Lines.Load(f.Dynamic,main?2300:15000,Force*dt,98000*dt,dt);
            if(Lines.Failed){Stage=Fabric.Lost;Force=0;}
            else if(Lines.Damage>.25){Stage=Fabric.Torn;Force*=.45;}
            else if(Fill>.999) Stage=Fabric.Open;
            else if(Fill>0) Stage=Fabric.Reefed;
        }
    }

    [Serializable] public partial struct Strut
    {
        public Integrity Condition;
        public double Compression,Load;
        public double3 Reaction(double depth,double3 n,double3 velocity,double dt)
        {
            Compression=math.clamp(depth,0,.46);
            Load=0;
            if(depth<=0 || Condition.Failed) return default;
            double normal=math.dot(velocity,n);
            Load=math.max(0,63000*Compression+320000*math.max(0,depth-.46)-7700*normal);
            Condition.Load(0,1,Load*dt,82000*dt,dt);
            double3 slide=velocity-normal*n;
            return n*Load-slide*math.min(13500,.82*Load/math.max(.0001,math.length(slide)));
        }
    }

    [Serializable] public partial struct RecoveryState
    {
        public ReturnPhase Phase;
        public RecoveryCue Cues;
        public Canopy Drogue,Main;
        public Strut A,B,C,D;
        public Integrity Hull;
        public double Target,Timer,FuelAtStart,Shield,LostHeat,PeakFlux,PeakG,Overload,G,AirG,ContactG;
        public double Stable,Depth,Flood,ImpactEnergy,ImpactImpulse,ImpactTime,DiscardMass,Attack;
        public double3 DiscardPosition,DiscardVelocity;
        public int Feet;
        public bool Bare,NoMain,Manual,Request,Water,PackMissing;
        // A scheduled arming event is distinct from choosing manual control.
        public bool AwaitingCanopy;
        public bool Detached=>DiscardMass>0;
        public bool Success=>Phase==ReturnPhase.Landed || Phase==ReturnPhase.Floating;
        public double ReturnKit;
        double Dry=>1232-(PackMissing?PartSpec.Get(ModuleKind.Chute).Dry:0);
        public double Mass=>Dry+ReturnKit+Shield+Flood;
        public const double Latent=3600000;
        public ThermalState Heat(ThermalState x,double flux,double ambient,double facing,double dt)
        {
            var layer=HeatLayer.For(Skin.Shield);
            double capacity=3000+Shield*layer.SpecificHeat;
            double cover=math.saturate(Shield/6)*math.smoothstep(.55,.95,facing);
            double conducted=math.lerp(100,layer.Conductance,cover)*(x.Surface-x.Core);
            double input=flux*Math.PI*dt;
            double net=input-dt*(conducted+x.Radiation(layer,Math.PI,math.max(3,ambient)));
            double spent=math.min(Shield,math.min(math.max(0,net),
                math.max(0,(x.Surface-1190)*capacity+net))*math.smoothstep(.55,.95,facing)/Latent);
            LostHeat+=spent*Latent;
            Shield-=spent;
            double skin=x.Surface+(net-spent*Latent)/capacity;
            Hull.Load(skin,math.lerp(870,layer.Limit,cover),0,1,dt);
            double core=x.Core+conducted*dt/(Dry*700);
            Hull.Load(core,420,0,1,dt);
            return new ThermalState(skin,core,x.Absorbed+input);
        }

        public void Strike(double3 v,double3 n,bool water,double elapsed)
        {
            double inward=math.max(0,-math.dot(v,n));
            double side=math.length(v+n*inward);
            ImpactEnergy=.5*Mass*(inward*inward+.6*side*side);
            ImpactImpulse=Mass*math.sqrt(inward*inward+.35*side*side);
            ImpactTime=elapsed;
            Hull.Load(0,1,ImpactImpulse,water?15700:12700,0);
            Hull.Damage=math.saturate(Hull.Damage+math.max(0,ImpactEnergy/(water?94000:71000)-1)*.55);
            Cues|=water?RecoveryCue.Splash:RecoveryCue.Foot;
            if(ImpactEnergy>45000) Cues|=RecoveryCue.Hard;
        }
    }

    public interface ISeabed { double BedHeight(double3 direction); }
    public interface ISeaLevel { bool Ocean(double3 direction); }

    public sealed partial class ProbeFlight
    {
        RecoveryState recoveryKnot,trialRecovery;
        Airframe launcher;
        public RecoveryState Recovery {get;private set;}
        public RecoveryState RecoveryKnot=>recoveryKnot;
        public event Action<RecoveryCue> Cue;
        public static Airframe C1()=>new(AirShape.Capsule,Math.PI,.95,620,Skin.Shield,
            dragScale:1.55,pressureCentre:new double3(0,0,.21));

        public double BrakeDelta(double peri)
        {
            var r=math.length(Working.Position);
            var p=primary.Radius+peri;
            // Keep velocity direction incl. radial component at the burn point.
            double sine=math.length(math.cross(Working.Position,Working.Velocity))/(r*math.length(Working.Velocity));
            return math.length(Working.Velocity)-math.sqrt(2*primary.Mu*(1/p-1/r)/(math.pow(r*sine/p,2)-1));
        }

        RecoveryState PrepareRecovery(double fuel,bool bare=false)
        {
            double shield=bare?0:Vehicle?.Ablator??18;
            var state=new RecoveryState{FuelAtStart=fuel,ReturnKit=Vehicle?.ReturnKit??0,Shield=shield,Bare=shield==0,PackMissing=Vehicle?.HasCanopy==false};
            state.TakeGear(recoveryKnot,Stack?.Landing.Parts.Count??0);
            return state;
        }

        public bool BeginReturn(CelestialSnapshot date,double peri=20000,bool bare=false,bool noMain=false)
        {
            if(!CanRecover || !CanDrift || Recovery.Phase!=ReturnPhase.None || !(peri>=-80000 && peri<=50000) ||
                !(BrakeDelta(peri)+2<AvailableDeltaV(0))) return false;
            var o=Orders;
            o.Ignition=false;o.Assist=Sas.Retrograde;o.Stick=default;
            Command(date,o);
            var recovery=PrepareRecovery(Motor.Fuel,bare);
            recovery.Target=peri;recovery.Phase=ReturnPhase.Turn;recovery.NoMain=noMain;
            Recovery=recoveryKnot=recovery;
            return true;
        }

        public void ChuteCommand(bool manual,bool request)
        {
            if(!Recovery.Detached || Recovery.PackMissing || Mode!=PhysicsMode.Active) return;
            var s=Recovery;
            s.AwaitingCanopy=recoveryKnot.AwaitingCanopy=false;
            s.Manual=recoveryKnot.Manual=manual;
            s.Request=recoveryKnot.Request=request;
            Recovery=s;
        }

        double BrakeDemand(AirNode x,double3 target,SimulationInstant time)
        {
            ref var s=ref trialRecovery;
            if(s.Phase==ReturnPhase.Turn && s.Timer>=60) s.Phase=ReturnPhase.Failed;
            if(s.Phase==ReturnPhase.Turn && math.dot(x.Axes.c2,target)>.99998 && math.length(x.Spin)<.012)
                s.Phase=ReturnPhase.Brake;
            if(s.Phase==ReturnPhase.Brake)
            {
                var orbit=new UniversalArc(x.Motion,primary.Mu,time);
                double coast=.5*Engine.Fall*Engine.Thrust(0,1)*motorKnot.Spool*motorKnot.Spool/motorKnot.Mass.Mass;
                double miss=orbit.Periapsis-primary.Radius-s.Target;
                if(miss>math.max(180,coast*1600) && s.Timer<60 && motorKnot.Fuel>0) return .16;
                s.Phase=miss<3000?ReturnPhase.Cutoff:ReturnPhase.Failed;
            }
            return 0;
        }

        void Separate(ref AirNode x)
        {
            ref var s=ref trialRecovery;
            var m=trialMotor.Mass;
            double payload=s.Mass;
            s.DiscardMass=m.Mass-payload;
            var arm=x.Axes.c2*((Stack?.PodCentre??16)-m.Centre);
            var dv=math.cross(x.Spin,arm)+x.Axes.c2*(600/payload);
            s.DiscardPosition=x.Position-arm*(payload/s.DiscardMass);
            s.DiscardVelocity=x.Velocity-dv*(payload/s.DiscardMass);
            x=x.WithMotion(new Cartesian(x.Position+arm,x.Velocity+dv));
            s.Phase=ReturnPhase.Coast;
            s.Cues|=RecoveryCue.Separation;
            Aircraft=C1();
        }

        AirNode Drift(Cartesian value,double dt)
        {
            var x=airKnot;
            double speed=math.length(x.Spin);
            double3 n=math.normalizesafe(x.Spin);
            double angle=speed*dt;
            double3 Turn(double3 a)=>a*math.cos(angle)+math.cross(n,a)*math.sin(angle)+n*math.dot(n,a)*(1-math.cos(angle));
            var heat=x.Heat;
            var layer=HeatLayer.For(Aircraft.Material);
            var s=recoveryKnot;
            // Vacuum heat exchange, bounded effort even on multi-year coasts.
            for(int i=0;i<4096 && dt>0;i++)
            {
                double h=math.min(dt,math.min(90,1100/math.max(1,math.pow(heat.Surface/350,3))));
                // For exposed backing C = 3000 J/K and conductance reaches 100 W/K.
                // Keep dt below a quarter of the shortest local relaxation time.
                if(s.Detached && s.Shield<6)
                    h=math.min(h,.25*(3000+s.Shield*1150)/(100+4*5.670374419e-8*Math.PI*math.pow(heat.Surface,3)));
                heat=s.Detached?s.Heat(heat,0,3,1,h):heat+heat.Rates(layer,Aircraft.Area,3,0,Motor.Mass.Mass)*h;
                dt-=h;
            }
            Recovery=s;
            return new AirNode(value.Position,value.Velocity,new double3x3(Turn(x.Axes.c0),Turn(x.Axes.c1),Turn(x.Axes.c2)),x.Spin,heat);
        }
    }
}

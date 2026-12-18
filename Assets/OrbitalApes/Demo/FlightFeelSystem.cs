using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public enum FlightShot { Follow, Close, Launch, Orbit }
    public enum EffectDetail { Performance, High, Ultra }

    [Serializable] public sealed class FeelSettings
    {
        public bool Shake=true, Reduced, Cinematic;
        public float Strength=.8f, Smoothness=.55f, Inertia=.72f, Impact=.85f;
        public float Master=.76f, Engine=.88f, Environment=.78f, Interface=.42f;
        public EffectDetail Flame=EffectDetail.High, Dust=EffectDetail.High, Air=EffectDetail.High;
        const string Key="OA.FlightFeel.1";
        public void Save()=>PlayerPrefs.SetString(Key,JsonUtility.ToJson(this));
        public void Read()
        {
            if(PlayerPrefs.HasKey(Key)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key),this);
        }
    }

    // One-way boundary. Future joints can contribute measured structural vibration here.
    public struct FlightSignals
    {
        public double Power,Spool,Throttle,Q,Mach,Rho,Angle,Flux,G,Shock,Structure;
        public double3 Acceleration,Spin,Wind;
        public bool Released,Contact;
        public RecoveryCue Cues;
        public Fabric Main,Drogue;
        public static FlightSignals Read(ProbeFlight s,double3x3 axes)
        {
            var r=s.Recovery;
            var air=s.Loads;
            var mass=r.Detached?r.Mass:s.Motor.Mass.Mass;
            double thrust=r.Detached?0:s.Engine.Thrust(air.Air.Pressure,s.Motor.Spool);
            var force=s.State.Attitude.c2*thrust+air.Drag+air.Lift-
                math.normalizesafe(air.Relative)*(r.Main.Force+r.Drogue.Force);
            return new FlightSignals{
                Throttle=s.Orders.Ignition?s.Orders.Throttle:0,Power=thrust>0?thrust/s.Engine.Thrust(0,1):0,
                Spool=r.Detached?0:s.Motor.Spool,Q=air.Dynamic,Mach=air.Mach,Rho=air.Air.Density,
                Wind=air.Air.Wind,Angle=air.Angle,Flux=air.Flux,
                G=r.ImpactImpulse>0?0:math.max(r.G,math.length(force)/(mass*9.4)),
                Acceleration=s.Motor.Released?math.mul(math.transpose(axes),force)/mass:default,
                Spin=math.mul(math.transpose(axes),s.State.AngularVelocity),Released=s.Motor.Released,
                Contact=s.Motor.Released && s.Phase>=ContactPhase.Contact || r.ImpactImpulse>0,
                Shock=math.max(r.ImpactImpulse,math.length(s.LastImpact.Impulse))/mass,
                Cues=r.Cues,Main=r.Main.Stage,Drogue=r.Drogue.Stage};
        }
    }

    // All vectors in body-fixed metres or dimensionless fractions of shot distance.
    public sealed class FlightFeelSystem
    {
        FlightSignals last;
        double clock;
        public double Motor,Air,Load,Kick,Rustle,Thump,Cloud;
        public double3 Drift,Turn,Wave;
        public bool Burning {get;private set;}
        public void Prime(FlightSignals x)
        {
            last=x;
            Burning=x.Power>.001;
            Motor=x.Power;
            Air=Load=Kick=Rustle=Thump=Cloud=clock=0;
            Drift=Turn=Wave=default;
        }

        static double Gain(double dt,double seconds)=>1-math.exp(-dt/seconds);
        static double3 Band(double t,double rate)=>math.sin(t*rate*new double3(5.78,6.43,7.13)+new double3(.2,2,4));
        public void Sample(FlightSignals x,double dt,FeelSettings cfg)
        {
            if(!(dt>0)) return;
            clock+=dt;
            var events=x.Cues&~last.Cues;
            void Pulse(double scale,bool fabric=false)
            {
                Kick=math.max(Kick,scale);
                if(fabric) Rustle=math.max(Rustle,scale);
                else Thump=math.max(Thump,scale);
            }
            if(!Burning && x.Power>.001){Burning=true;Pulse(.32+.19*x.Throttle);}
            if(Burning && x.Power<=.001){Burning=false;Pulse(.34);}
            if(x.Released && !last.Released) Pulse(.83);
            if((events&RecoveryCue.Separation)!=0) Pulse(.68);
            if((events&(RecoveryCue.Entry|RecoveryCue.HighQ|RecoveryCue.HeatingPeak))!=0 ||
                x.Q>=18000 && last.Q<18000 || x.G>=4 && last.G<4) Pulse(.38,true);
            if((events&RecoveryCue.Deployment)!=0 || x.Main==Fabric.Extracting && last.Main==Fabric.Packed)
                Pulse(.8,true);
            if((events&RecoveryCue.Shock)!=0 || x.Main==Fabric.Open && last.Main!=x.Main ||
                x.Drogue==Fabric.Open && last.Drogue!=x.Drogue) Pulse(.71);
            if(x.Contact && !last.Contact || (events&RecoveryCue.Foot)!=0) Pulse(.42+.55*math.saturate(x.Shock/9));
            if((events&RecoveryCue.Splash)!=0) Pulse(1,true);
            if((events&(RecoveryCue.Hard|RecoveryCue.Critical|RecoveryCue.Failure))!=0) Pulse(1.3);
            // Integrate the entire interval, including the first frame of an event.
            Kick*=math.exp(-dt*6);
            Thump*=math.exp(-dt*8);
            Rustle*=math.exp(-dt*3);
            double gust=math.saturate((math.length(x.Wind-last.Wind)*.035+math.abs(math.sin(x.Angle-last.Angle))*.4)/dt);
            var air=math.saturate(x.Q/26000)*(.52+.28*math.saturate(x.Mach)+.2*gust)
                *math.saturate(x.Rho*120)+.13*math.saturate(x.Flux/400000);
            Air+=Gain(dt,.19)*(air-Air);
            Motor+=Gain(dt,x.Power>Motor?.09:.21)*(.75*x.Power+.25*x.Spool-Motor);
            Load+=Gain(dt,.23)*(math.saturate(x.G/6)-Load);
            var blend=Gain(dt,.055+.32*cfg.Smoothness);
            Drift+=blend*(-x.Acceleration/(800+19*math.length(x.Acceleration))-Drift);
            Turn+=blend*(x.Spin*.048-Turn);
            double rumble=Motor*.86+Air*.71+Load*.23+math.saturate(x.Structure)*.5;
            Wave=.0028*Band(clock,2.1)*rumble+.0018*Band(clock,11)*Motor+
                .0024*Band(clock,6.7)*Air+.0065*Band(clock,4.2)*Kick*cfg.Impact;
            if(cfg.Air!=EffectDetail.Performance) Wave+=.00086*Band(clock,13.4)*Air;
            if(cfg.Air==EffectDetail.Ultra) Wave+=.00055*Band(clock,17.1)*Air;
            last=x;
        }

        public double3 Offset(FeelSettings cfg,double3 direction,FlightShot shot)
        {
            if(cfg.Reduced) return default;
            double level=shot==FlightShot.Orbit?.17:shot==FlightShot.Close?.72:shot==FlightShot.Launch?1.14:1;
            var v=(Drift+math.cross(Turn,direction))*cfg.Inertia+
                (cfg.Shake?Wave*cfg.Strength:default);
            return v*level*math.min(1,.044/math.max(1e-8,math.length(v)));
        }
    }
}

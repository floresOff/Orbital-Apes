using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Wind and gas velocity are expressed along inertial axes. For Relative()
    // the centre's translation has already been removed from both velocities.
    public readonly struct AtmosphericSample
    {
        public readonly double Altitude,Top,Pressure,Temperature,Density,Sound;
        public readonly double3 Wind,Velocity;
        public bool Supported=>Top>0;
        public bool Vacuum=>Density==0;
        public bool InProfile=>Supported && Altitude>=0 && Altitude<Top;

        internal AtmosphericSample(double h,double top,double pressure,double temperature,
            double density,double sound,double3 wind,double3 velocity)
        {
            Altitude=h;Top=top;Pressure=pressure;Temperature=temperature;
            Density=density;Sound=sound;Wind=wind;Velocity=velocity;
        }
    }

    public static class PhysicalAir
    {
        public static AtmosphericSample Sample(BodyEnvironment environment,double3 position,bool wind=true)
        {
            var s=environment.State;
            return Relative(s.Body,position-s.Position,environment.Instant,wind,s.Velocity);
        }

        // Analytic derivatives of the two kilometre offsets in WeatherState.
        public static double3 Wind(double3 n,double h,SimulationInstant time)
        {
            const double tau=2*Math.PI;
            double a=tau*time.PhaseSeconds(70883)/70883,b=tau*time.PhaseSeconds(42751)/42751;
            double c=tau*time.PhaseSeconds(100103)/100103;
            double3 low=new double3(118*Math.Cos(a)/70883,48*Math.Cos(c)/100103,-70*Math.Sin(a)/70883);
            double3 high=new double3(-164*Math.Cos(b)/42751,48*Math.Cos(a)/70883,-140*Math.Sin(b)/42751);
            double3 drift=math.lerp(low,high,math.smoothstep(3900,13000,h))*(1000*tau);
            double region=math.sin(math.dot(n,new double3(11,7,-13))+b);
            double gust=math.sin(math.dot(n,new double3(781,-425,912))+tau*time.PhaseSeconds(37)/37);
            double3 v=drift*(1+.23*region)+math.cross(n,drift)*(.29*region+.12*gust);
            return (v-n*math.dot(n,v))*(.44+.56*math.smoothstep(0,1250,h))*(1-math.smoothstep(16000,60000,h));
        }

        // Geopotential height converts inverse-square gravity to constant g0.
        static void Layer(ref double z,ref double t,ref double p,double top,double lapse,double gOverR)
        {
            if(z<=0) return;
            double dz=math.min(z,top);
            double next=t+dz*lapse;
            p*=lapse==0?math.exp(-gOverR*dz/t):math.pow(next/t,-gOverR/lapse);
            t=next;
            z-=dz;
        }

        public static AtmosphericSample Relative(BodyDefinition body,double3 r,SimulationInstant time,
            bool wind=true,double3 translation=default)
        {
            double h=math.length(r)-body.Radius;
            var profile=AtmosphereProfile.For(body.Id);
            if(h>=profile.Top || profile.Top==0)
                return new AtmosphericSample(h,profile.Top,0,0,0,0,default,default);
            double gas=8.31446261815324/profile.MolarMass;
            double k=body.Mu/(body.Radius*body.Radius*gas);
            double alt=math.max(h,0);
            double z=alt*body.Radius/(body.Radius+alt);
            double p=profile.Pressure,t=profile.Temperature;
            Layer(ref z,ref t,ref p,11000,-profile.LapseRate,k);
            Layer(ref z,ref t,ref p,9000,0,k);
            Layer(ref z,ref t,ref p,27000,.002,k);
            Layer(ref z,ref t,ref p,24000,-.0024,k);
            Layer(ref z,ref t,ref p,z,0,k);
            p*=1-math.smoothstep(.78*profile.Top,profile.Top,alt);
            var rot=BodyRotation.At(body,time);
            double3 w=default;
            if(wind && body.Id=="elyria" && alt<60000)
            {
                double3 n=math.mul(math.transpose(rot.Axes),math.normalizesafe(r));
                w=math.mul(rot.Axes,Wind(n,alt,time));
            }
            return new AtmosphericSample(h,profile.Top,p,t,p/(gas*t),
                math.sqrt((body.Id=="elyria"?1.4:1.29)*gas*t),w,translation+math.cross(rot.Spin,r)+w);
        }
    }
}

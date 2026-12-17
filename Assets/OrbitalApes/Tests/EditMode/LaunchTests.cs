using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class LaunchTests
    {
        internal sealed class Flat : IContactSurface
        {
            public double SurfaceHeight(double3 n)=>1300;
            public double SurfaceDistance(double3 p)=>math.length(p)-1201300;
            public double3 SurfaceNormal(double3 p)=>math.normalize(p);
            public bool Prepare(double3 a,double3 b,double radius,bool fine)=>true;
            public bool Raycast(double3 a,double3 b,double length,out GroundHit hit){hit=default;return false;}
            public bool Sweep(double3 a,double3 b,double radius,out GroundHit hit){hit=default;return false;}
        }
        CelestialSystem system;
        CelestialSnapshot zero;
        int e;
        [OneTimeSetUp] public void Load()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            zero=CelestialEphemeris.EvaluateAll(system,default);
            e=system.Index("elyria");
        }
        ProbeFlight Vehicle(double fuel=21000)=>ProbeFlight.OnPad(zero,e,new Flat(),new double3(1201308,0,0),fuel);
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [Test] public void MassAndLimits()
        {
            var a=new MassProperties(21000);
            var b=new MassProperties(9000);
            Assert.AreEqual(24000,a.Mass);
            Assert.AreEqual(3000,new MassProperties(0).Mass);
            Assert.Greater(a.Centre,b.Centre);
            Assert.Greater(a.Side,b.Side);
            Assert.Greater(a.Roll,b.Roll);
            var m=RocketEngine.R1;
            Assert.AreEqual(337,m.Isp(101325));
            Assert.AreEqual(370,m.Isp(0));
            Assert.Greater(m.Thrust(0,1),m.Thrust(100000,1));
            Assert.AreEqual(140*337*9.80665,m.Thrust(101325,1),1e-7);
            Assert.AreEqual(370*9.80665*System.Math.Log(8),m.DeltaV(21000,0),1e-7);
            var burn=new Burn(m,new MotorState{Fuel=1,Spool=1},default,default,1,.02);
            Assert.AreEqual(1d/140,burn.Duration,1e-10);
            Assert.Zero(burn.At(burn.Duration,true).Spool);
            var dry=Vehicle(0);
            Assert.Throws<System.InvalidOperationException>(()=>dry.Command(zero,dry.Orders,LaunchPhase.Climb));
            var orders=dry.Orders;orders.Ignition=true;
            dry.Command(zero,orders);
            Assert.True(dry.Advance(Date(2)));
            Assert.Zero(dry.Thrust);
            Assert.False(dry.Motor.Released);
            Assert.AreEqual(3000,dry.State.Kilograms);
        }

        [Test] public void PadAndThrustVector()
        {
            var p=Vehicle();
            var cmd=p.Orders;cmd.Ignition=true;cmd.Throttle=.2;
            p.Command(zero,cmd);
            Assert.True(p.Advance(Date(2)));
            Assert.False(p.Motor.Released);
            Assert.Less(p.Thrust,p.Weight);
            Assert.Less(p.State.Kilograms,24000);
            Assert.False(p.Switch(PhysicsMode.Rails,Date(2)));
            var b=new Burn(p.Engine,p.Motor,cmd,p.AirState.Axes.c0,1,.02);
            var control=new Steering(p.AirState,p.Motor.Mass,b,p.Thrust);
            Assert.AreEqual(p.Thrust,math.length(control.Force),.0001);
            Assert.Greater(math.dot(control.Torque,p.AirState.Axes.c1),0);
            cmd.Throttle=1;p.Command(Date(2),cmd);
            Assert.True(p.Advance(Date(5)));
            Assert.True(p.Motor.Released);
            Assert.Greater(p.Thrust,p.Weight);
        }

        [Test] public void StableOrbitAndRails()
        {
            var p=Vehicle();
            var powered=p.Orders;
            Assert.Greater(math.dot(p.Working.Velocity,p.State.Attitude.c0),0);
            p.Command(zero,powered,LaunchPhase.Climb);
            double peak=0,hot=0;
            bool crossed=false;
            LaunchPhase phase=LaunchPhase.Hand;
            int t;
            for(t=1;t<=700;t++)
            {
                Assert.True(p.Advance(Date(t)),"contact at "+t);
                var a=p.CurrentOrbit;
                peak=math.max(peak,p.Loads.Dynamic);
                hot=math.max(hot,p.AirState.Heat.Surface);
                if(p.Motor.Phase!=phase || t%30==0)
                    Debug.Log($"R1 {t} {p.Motor.Phase} h={p.Loads.Air.Altitude:F1} speed={math.length(p.Working.Velocity):F1} fuel={p.Motor.Fuel:F1} pe={a.Periapsis-1200000:F1} ap={a.Apoapsis-1200000:F1} Q={peak:F1} T={hot:F1}");
                phase=p.Motor.Phase;
                if(p.Loads.Air.Vacuum) crossed=true;
                Assert.True(math.all(math.isfinite(p.Working.Velocity)));
                Assert.GreaterOrEqual(p.Motor.Fuel,0);
                if(phase==LaunchPhase.Abort || p.CanDrift) break;
            }
            Assert.True(crossed);
            Assert.AreEqual(LaunchPhase.Orbit,phase);
            Assert.True(p.CanDrift);
            Assert.Greater(p.CurrentOrbit.Periapsis,1350000);
            Assert.Less(p.CurrentOrbit.Apoapsis,1450000);
            Assert.Zero(p.Thrust);
            double remaining=p.Motor.Fuel;
            var at=p.Working;
            Assert.True(p.Switch(PhysicsMode.Rails,Date(t)));
            var later=Date(t+(decimal)(3*p.Arc.Period));
            Assert.True(p.Advance(later));
            Assert.Less(math.distance(p.Working.Position,at.Position),.001);
            Assert.Less(math.distance(p.Working.Velocity,at.Velocity),1e-5);
            Assert.AreEqual(remaining,p.Motor.Fuel);
            Assert.True(p.Switch(PhysicsMode.Active,later));
            Assert.True(p.Advance(Date(later.Instant.Total+.12m)));
            Assert.AreEqual(remaining,p.Motor.Fuel);
        }

        [Test] public void PayloadAndPoweredAtmosphereExit()
        {
            var a=Vehicle();
            var b=Vehicle(15500);
            var o=a.Orders;
            o.Ignition=true;
            a.Command(zero,o);
            b.Command(zero,o);
            Assert.True(a.Advance(Date(5)));
            Assert.True(b.Advance(Date(5)));
            Assert.Greater(b.Loads.Air.Altitude,a.Loads.Air.Altitude);
            bool crossed=false;
            for(int i=6;i<145;i++)
            {
                var t=Date(i);
                Assert.True(a.Advance(t));
                if(!a.Loads.Air.Vacuum) continue;
                Assert.Greater(a.Thrust,0);
                Assert.False(a.Switch(PhysicsMode.Rails,t));
                crossed=true;
                break;
            }
            Assert.True(crossed);
        }

        [Test] public void FractionalFuelAndFrameIndependence()
        {
            var a=Vehicle();var b=Vehicle();
            a.Command(zero,a.Orders,LaunchPhase.Climb);
            b.Command(zero,b.Orders,LaunchPhase.Climb);
            Assert.True(a.Advance(Date(4)));
            for(int i=1;i<=120;i++) Assert.True(b.Advance(Date(i/30m)));
            Assert.AreEqual(a.Motor.Fuel,b.Motor.Fuel);
            Assert.AreEqual(a.Working.Position,b.Working.Position);
            Assert.AreEqual(a.State.Attitude.c2,b.State.Attitude.c2);
            var d=Vehicle(.03);
            var o=d.Orders;o.Ignition=true;
            d.Command(zero,o);
            Assert.True(d.Advance(Date(.1m)));
            Assert.Zero(d.Motor.Fuel);
            Assert.Zero(d.Motor.Spool);
            Assert.AreEqual(MassProperties.Dry,d.State.Kilograms);
        }
    }
}

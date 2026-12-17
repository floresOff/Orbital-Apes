using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class RecoveryTests
    {
        internal sealed class Sphere:IContactSurface,ISeaLevel
        {
            public bool Water;
            public bool Ocean(double3 n)=>Water;
            public double SurfaceHeight(double3 n)=>Water?0:1300;
            public double SurfaceDistance(double3 p)=>math.length(p)-1200000-SurfaceHeight(p);
            public double3 SurfaceNormal(double3 p)=>math.normalize(p);
            public bool Prepare(double3 a,double3 b,double radius,bool fine)=>true;
            public bool Raycast(double3 p,double3 d,double length,out GroundHit hit)
            {
                hit=new GroundHit(SurfaceDistance(p),math.normalize(p));
                return hit.Distance>=0 && hit.Distance<=length;
            }
            public bool Sweep(double3 a,double3 b,double radius,out GroundHit hit){hit=default;return false;}
        }
        CelestialSystem system;
        int e;
        [OneTimeSetUp] public void Load()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            e=system.Index("elyria");
        }
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [TestCase(false),TestCase(true)] public void FiniteBurnToAtmosphere(bool bare)
        {
            var s=ProbeFlight.OnPad(Date(0),e,new Sphere(),new double3(1201308,0,0));
            Assert.False(s.BeginReturn(Date(0)));
            s.Command(Date(0),s.Orders,LaunchPhase.Climb);
            Assert.True(s.Advance(Date(330),18000));
            var plan=new ReturnForecast(s,system[e],20000,ForecastLevel.Recovery);
            Assert.AreEqual(1220000,plan.Arc.Periapsis,.01);
            Assert.True(plan.Valid);
            Assert.Greater(plan.TouchTime,plan.EntryTime);
            var v=s.Working.Velocity;
            Assert.True(s.BeginReturn(Date(330),20000,bare));
            Assert.AreEqual(v,s.Working.Velocity);
            double kg=s.Motor.Fuel;
            Assert.True(s.Advance(Date(370),2500));
            Assert.AreEqual(PhysicsMode.Rails,s.Mode);
            Assert.Greater(kg,s.Motor.Fuel);
            Assert.AreEqual(1220000,s.CurrentOrbit.Periapsis,3000);
            Assert.AreEqual(s.Motor.Mass.Mass,s.Recovery.DiscardMass+s.State.Kilograms,1e-8);
            Assert.AreEqual(Hazard.Atmosphere,s.Boundary.Kind);
            Assert.False(s.Advance(Date(3500)));
            Assert.AreEqual(PhysicsMode.Active,s.Mode);
            Assert.Less(s.PositionJump,.001);
            Assert.Less(s.VelocityJump,.00001);
            Assert.Less(s.LaunchLimit,100);
            Assert.True(s.Advance(Date(1300),30000));
            Assert.Greater(s.Recovery.PeakFlux,10000);
            Assert.Less(s.Recovery.Shield,18);
            Assert.True(double.IsFinite(s.AirState.Heat.Surface) && s.AirState.Heat.Surface>0);
            Assert.AreEqual(bare,s.Recovery.Hull.Failed);
            if(!bare) Assert.Less(s.Recovery.Attack,5);
            Assert.True(math.all(math.isfinite(s.Working.Position)));
        }

        [Test] public void OffAxisAndUnshieldedAttitude()
        {
            var gas=PhysicalAir.Relative(system[e],new double3(1250000,0,0),default,true);
            var tilt=new double3(.5,0,-.8660254037844386);
            var f=new AirLoads(gas,ProbeFlight.C1(),gas.Velocity+tilt*2500,double3x3.identity,default);
            Assert.Less(f.Torque.y,0);
            Assert.Less(math.dot(tilt,f.Force),0);
            var fast=new AirLoads(gas,ProbeFlight.C1(),gas.Velocity+tilt*2500,double3x3.identity,new double3(0,0,12));
            Assert.Less(fast.Torque.z,0);
            var a=new RecoveryState{Shield=18};
            var b=a;
            var good=ThermalState.Initial;
            var bad=good;
            for(int i=0;i<8000;i++)
            {
                good=a.Heat(good,130000,240,1,.02);
                bad=b.Heat(bad,130000,240,-1,.02);
            }
            Assert.False(a.Hull.Failed);
            Assert.True(b.Hull.Failed);
            Assert.AreEqual(18,b.Shield);
        }

        [Test] public void FreeFallAndWaterFlooding()
        {
            var world=new Sphere{Water=true};
            var s=ProbeFlight.OnPad(Date(0),e,world,new double3(1200008,0,0));
            var m=new MotorState{Released=true};
            var attitude=s.State.Attitude;
            var v=s.Working.Velocity;
            var start=new AirNode(s.Working.Position,v,attitude,s.AirState.Spin,ThermalState.Initial);
            var r=new RecoveryState{DiscardMass=1750,Shield=18,Phase=ReturnPhase.Entry};
            s.ResumePowered(Date(0),default,0,1,PhysicsMode.Active,start,m,s.Orders,ContactPhase.Free,default,r);
            Assert.True(s.Advance(Date(8),500));
            Assert.Greater(s.Recovery.Depth,.1);
            Assert.True(math.all(math.isfinite(s.Local.Position)));
            Assert.Greater(s.Recovery.ImpactEnergy,100000);
            Assert.Greater(s.Recovery.Flood,0);
        }

        [Test] public void BalanceAndBurnThrough()
        {
            var r=new RecoveryState{Shield=18};
            var x=new ThermalState(1190,300,0);
            double radiation=x.Radiation(HeatLayer.For(Skin.Shield),Math.PI,250);
            var y=r.Heat(x,240000,250,1,.02);
            Assert.Less(r.Shield,18);
            Assert.AreEqual(y.Absorbed,r.LostHeat+(y.Core-300)*1232*700+.02*radiation+
                (y.Surface-1190)*(3000+18*1150),.0001);
            for(int i=0;i<5000;i++) y=r.Heat(y,400000,250,1,.02);
            Assert.Less(r.Shield,.01);
            Assert.True(r.Hull.Failed);
        }

        [Test] public void FabricAndLimits()
        {
            var air=PhysicalAir.Relative(system[e],new double3(1201000,0,0),default,true);
            AirLoads Flow(double speed)=>new(air,ProbeFlight.C1(),air.Velocity+new double3(0,0,-speed),
                double3x3.identity,default);
            Assert.False(Canopy.Safe(true,1000,Flow(100),300));
            Assert.False(Canopy.Safe(false,1000,Flow(40),850));
            Assert.True(Canopy.Safe(true,1000,Flow(10),300));
            RecoveryCue ev=0;
            var main=new Canopy();
            for(int i=0;i<1000;i++)
            {
                main.Step(true,true,false,Flow(10),.01,ref ev);
                if(i==100) Assert.That(main.Fill,Is.InRange(.001,.2));
            }
            Assert.AreEqual(Fabric.Open,main.Stage);
            Assert.AreEqual(540*Flow(10).Dynamic,main.Force,.001);
            main.Step(true,false,false,Flow(150),.01,ref ev);
            Assert.AreEqual(Fabric.Lost,main.Stage);
            Assert.Zero(main.Force);
        }

        [Test] public void ReactionTorqueSlidingAndImpact()
        {
            var leg=new Strut();
            var n=new double3(0,0,1);
            var f=leg.Reaction(.15,n,new double3(3,0,-2),.004);
            Assert.Greater(f.z,.15*63000);
            Assert.Less(f.x,0);
            Assert.LessOrEqual(-f.x,.82*f.z);
            Assert.Greater(math.length(math.cross(ProbeFlight.Foot(0),f)),5000);
            Assert.AreEqual(0,leg.Reaction(-1,n,default,.004).z);
            leg.Reaction(1,n,-n*20,.004);
            Assert.True(leg.Condition.Failed);
            var s=new RecoveryState{Shield=18};
            s.Strike(-n*5,n,false,0);
            Assert.Zero(s.Hull.Damage);
            s.Strike(new double3(40,0,-5),n,false,0);
            Assert.True(s.Hull.Failed);
            Assert.True((s.Cues&RecoveryCue.Hard)!=0);
        }
    }
}

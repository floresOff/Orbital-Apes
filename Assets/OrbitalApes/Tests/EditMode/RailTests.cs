using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class RailTests
    {
        CelestialSystem system;
        CelestialSnapshot zero;
        int e;
        double mu,v,t;
        const double R=1400000;
        Cartesian Start(double ratio)=>new(new double3(R,0,0),new double3(0,ratio*v,0));
        CelestialSnapshot At(double seconds)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds((decimal)seconds));
        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            e=system.Index("elyria");zero=At(0);
            mu=system[e].Mu;v=Math.Sqrt(mu/R);t=2*Math.PI*R/v;
        }

        ProbeFlight Launch(double k,int centre=-1)
        {
            if(centre<0) centre=e;
            var x=Start(k);
            if(centre!=e) x=new Cartesian(new double3(500000,0,0),new double3(0,Math.Sqrt(system[centre].Mu/500000),0));
            return new ProbeFlight(new ProbeState("test",260,default,x.ToUniverse(zero[centre].Inertial),double3x3.identity,centre),zero);
        }

        [TestCase(1)]
        [TestCase(1.15)]
        [TestCase(1.4142135623730951)]
        [TestCase(1.52)]
        public void Conics(double k)
        {
            var init=Start(k);
            var arc=new UniversalArc(init,mu,default);
            Assert.AreEqual(k*k-1,arc.Eccentricity,1e-12);
            foreach(double seconds in new[]{-7400d,-1,.1,127,900,5700,12000})
            {
                var date=At(seconds).Instant;
                Assert.IsTrue(arc.TryAt(date,out var a));
                Assert.AreEqual((k*k/2-1)*mu/R,math.lengthsq(a.Velocity)/2-mu/math.length(a.Position),1e-6);
                Assert.AreEqual(R*v*k,math.length(math.cross(a.Position,a.Velocity)),.005);
                Assert.IsTrue(new UniversalArc(a,mu,date).TryAt(default,out var back));
                Assert.Less(math.distance(init.Position,back.Position),.001);
                if(k<1.4)
                {
                    var classic=new KeplerOrbit(1/arc.Alpha,k*k-1,0,0,0,0,mu,double3x3.identity);
                    Assert.Less(math.distance(classic.Evaluate(date).Position,a.Position),1e-4);
                }
                else if(seconds==900)
                {
                    var x=init;
                    var field=new GravityField(e);
                    for(int i=0;i<1800;i++) x=OrbitStep.RK4(x,.5,field,system[e]);
                    Assert.Less(math.distance(x.Position,a.Position),.001);
                }
            }
        }

        [TestCase(1,false)]
        [TestCase(1.15,false)]
        [TestCase(1.52,false)]
        [TestCase(1,true)]
        public void Transitions(double k,bool lunar)
        {
            int id=lunar?system.Index("selena"):e;
            var sim=Launch(k,id);
            double instant=0,dx=0,dv=0,de=0,dh=0;
            for(int i=0;i<40;i++)
            {
                var s=At(instant);
                var a=sim.State;
                var r=sim.Working;
                bool coast=i%2==0;
                Assert.IsTrue(sim.Switch(coast?PhysicsMode.Rails:PhysicsMode.Active,s));
                var b=sim.State;
                Assert.AreEqual(a.Instant,b.Instant);
                Assert.AreEqual(a.Frame,b.Frame);
                Assert.AreEqual(id,b.Primary);
                dx=Math.Max(dx,sim.PositionJump);dv=Math.Max(dv,sim.VelocityJump);
                double Energy(Cartesian x)=>math.lengthsq(x.Velocity)*.5-system[id].Mu/math.length(x.Position);
                var after=b.RelativeTo(s,id);
                de=Math.Max(de,Math.Abs(Energy(r)-Energy(after)));
                dh=Math.Max(dh,math.distance(math.cross(r.Position,r.Velocity),math.cross(after.Position,after.Velocity)));
                instant+=coast?(k==1.15?Math.PI*Math.Sqrt(Math.Pow(1/sim.Arc.Alpha,3)/mu):k==1.52?39:1450):.375;
                var next=At(instant);
                Assert.True(sim.Advance(next));
                Assert.Less(math.distance(sim.Working.Velocity+next[id].Velocity,sim.State.Barycentric.Velocity),1e-8);
            }
            TestContext.WriteLine(FormattableString.Invariant($"switch k={k} moon={lunar} max_dx={dx:R} dv={dv:R} de={de:R} dh={dh:R}"));
            Assert.Less(dx,.0001);Assert.Less(dv,1e-7);
            Assert.Less(de,.0002);Assert.Less(dh,.1);
        }

        [Test]
        public void WarpEvents()
        {
            var sim=Launch(.7);
            Assert.AreEqual(Hazard.Surface,sim.Boundary.Kind);
            Assert.AreEqual(332.974014,sim.Boundary.Seconds,.00001);
            Assert.Less(WarpSafety.Ceiling(3),WarpSafety.Ceiling(300));
            sim.Switch(PhysicsMode.Rails,zero);
            Assert.True(sim.Advance(At(1000000)));
            Assert.AreEqual(FlightStatus.SphereContact,sim.State.Status);
            Assert.AreEqual(system[e].Radius,math.length(sim.Working.Position),.0001);
            var open=Launch(1.52);
            Assert.AreEqual(Hazard.MoonCorridor,open.Boundary.Kind);
            open.Switch(PhysicsMode.Rails,zero);
            Assert.False(open.Advance(At(1000000)));
            Assert.AreEqual(open.Boundary.Radius,math.length(open.Working.Position),.001);
        }

        [Test]
        public void FleetAndReverse()
        {
            var end=At(10000000);
            for(int i=0;i<100;i++)
            {
                var sim=Launch(1+i*.001);
                sim.Switch(PhysicsMode.Rails,zero);
                Assert.True(sim.Advance(end,1));
                var expected=sim.State;
                Assert.True(sim.Advance(At(1)));
                Assert.True(sim.Advance(end,1));
                Assert.AreEqual(expected,sim.State);
                Assert.AreEqual(0,sim.Steps);
                Assert.True(sim.Switch(PhysicsMode.Active,end));
                Assert.True(sim.Advance(At(10000001)));
                Assert.AreEqual(2,sim.Steps);
            }
        }

        [Test]
        public void SweepOtherMovingBody()
        {
            int m=system.Index("selena");
            double r=system[m].Radius;
            // Deliberately pass through the entire moon between two external samples.
            var x=new Cartesian(new double3(-r-1000,0,0),new double3(60000,0,0));
            var state=new ProbeState("sweep",1,default,x.ToUniverse(zero[m].Inertial),double3x3.identity,e);
            var sim=new ProbeFlight(state,zero,true,8);
            Assert.True(sim.Advance(At(8)));
            Assert.AreEqual(m,sim.ContactBody);
            Assert.AreEqual(FlightStatus.SphereContact,sim.State.Status);
            Assert.AreEqual(1d/60,sim.Elapsed,1e-6);
        }

        [Test]
        public void MillionRevolutions()
        {
            var arc=new UniversalArc(Start(1),mu,default);
            Assert.True(arc.TryAt(At(1000000*t).Instant,out var p));
            Assert.Less(math.distance(p.Position,arc.Initial.Position),.05);
            Assert.Throws<ArgumentOutOfRangeException>(()=>new Cartesian(new double3(double.NaN),default));
            Assert.Throws<ArgumentException>(()=>new UniversalArc(Start(1),double.PositiveInfinity,default));
        }
    }
}

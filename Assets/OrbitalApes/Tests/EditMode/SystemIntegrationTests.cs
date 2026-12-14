using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class SystemIntegrationTests
    {
        CelestialSystem system;
        [OneTimeSetUp]
        public void Setup()=>system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);

        // Independent Euler matrix, no Rodrigues rotation, no production Kepler iteration.
        static double3x3 Plane(BodyDefinition b, double3x3 basis)
        {
            var o=b.Orbit;
            double n=o.Node,i=o.Inclination,w=o.Argument;
            var u=new double3(Math.Cos(n),Math.Sin(n),0);
            var v=new double3(-Math.Sin(n)*Math.Cos(i),Math.Cos(n)*Math.Cos(i),Math.Sin(i));
            return math.mul(basis,new double3x3(u*Math.Cos(w)+v*Math.Sin(w),
                v*Math.Cos(w)-u*Math.Sin(w),math.cross(u,v)));
        }

        [TestCase(-3155760000L)]
        [TestCase(-17001L)]
        [TestCase(0L)]
        [TestCase(17001L)]
        [TestCase(3155760000L)]
        public void IndependentOrbits(long seconds)
        {
            var t=new SimulationInstant(seconds);
            var frame=CelestialEphemeris.EvaluateAll(system,t);
            var basis=new double3x3(new double3(1,0,0),new double3(0,0,-1),new double3(0,1,0));
            double3 centre=0,speed=0;
            Assert.AreEqual(15,system.Count);
            for(int j=0;j<system.Count;j++)
            {
                var a=frame[j];
                var b=a.Body;
                centre+=a.Position*(b.Mass/system.Mass);
                speed+=a.Velocity*(b.Mass/system.Mass);
                if(j==0) continue;
                var parent=system[b.Parent];
                var axes=basis;
                if(b.Parent!=0)
                {
                    double c=Math.Cos(parent.Tilt),s=Math.Sin(parent.Tilt);
                    axes=math.mul(Plane(parent,basis),new double3x3(1,0,0,0,c,-s,0,s,c));
                }
                var rotation=Plane(b,axes);
                var o=b.Orbit;
                double mu=parent.Mu+b.Mu,n=Math.Sqrt(mu/Math.Pow(o.A,3));
                Assert.AreEqual(2*Math.PI/n,o.Period,o.Period*1e-14);
                Assert.AreEqual(o.Inclination,Math.Acos(math.clamp(math.dot(axes.c2,o.W),-1,1)),2e-8);
                double m=(seconds*n+o.MeanAtEpoch)%(2*Math.PI);
                double lo=m-1,hi=m+1;
                for(int k=0;k<64;k++)
                {
                    double mid=(lo+hi)/2;
                    if(mid-o.E*Math.Sin(mid)<m) lo=mid; else hi=mid;
                }
                double x=Math.Cos(lo),y=Math.Sin(lo),q=Math.Sqrt(1-o.E*o.E);
                var r=o.A*(rotation.c0*(x-o.E)+rotation.c1*q*y);
                var v=n*o.A/(1-o.E*x)*(rotation.c1*q*x-rotation.c0*y);
                var actual=a.Relative;
                double dr=math.distance(actual.Position,r),dv=math.distance(actual.Velocity,v);
                TestContext.WriteLine(FormattableString.Invariant($"{b.Id} {seconds} dr={dr:E5} m dv={dv:E5} m/s"));
                Assert.Less(dr,.5,b.Id);
                Assert.Less(dv,.0001,b.Id);
                Assert.Less(math.distance(a.Position-frame[b.Parent].Position,r),.501);
                double energy=.5*math.lengthsq(actual.Velocity)-mu/actual.Radius;
                Assert.AreEqual(-mu/(2*o.A),energy,Math.Abs(energy)*1e-12);
                Assert.Less(math.distance(math.cross(actual.Position,actual.Velocity)/Math.Sqrt(mu*o.A*(1-o.E*o.E)),rotation.c2),1e-12);
                var peri=SimulationInstant.FromSeconds((decimal)(-o.MeanAtEpoch/n));
                var apo=SimulationInstant.FromSeconds((decimal)((Math.PI-o.MeanAtEpoch)/n));
                Assert.AreEqual(o.A*(1-o.E),o.Evaluate(peri).Radius,.002);
                Assert.AreEqual(o.A*(1+o.E),o.Evaluate(apo).Radius,.002);
                var later=SimulationInstant.FromSeconds(t.Total+(decimal)o.Period);
                Assert.Less(math.distance(o.Evaluate(later).Position,actual.Position),.1);
            }
            Assert.Less(math.length(centre),.001);
            Assert.Less(math.length(speed),1e-7);
        }

        [Test]
        public void RewindAndRestore()
        {
            long ticks=0;
            var clock=new SimulationClock(()=>ticks,1000);
            foreach(int rate in new[]{1,10,100,1000,10000,100000,1000000,-1000000,0})
            {
                clock.SetRate(rate);
                var start=clock.Now.Total;
                ticks+=500;
                Assert.AreEqual(start+rate*.5m,clock.Now.Total);
            }
            var saved=clock.Save(system.Revision);
            var before=CelestialEphemeris.EvaluateAll(system,clock.Now);
            clock.Jump(.01);
            clock.Restore(saved,system.Revision);
            Assert.AreEqual(2UL,clock.SeekVersion);
            var after=CelestialEphemeris.EvaluateAll(system,clock.Now);
            Assert.AreEqual(before.Instant,after.Instant);
            for(int j=0;j<system.Count;j++) Assert.AreEqual(before[j],after[j]);
        }

        [Test]
        public void EnvironmentAndFrames()
        {
            var snap=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(-2000000000));
            for(int j=0;j<system.Count;j++)
            {
                var env=new BodyEnvironment(snap,j);
                Assert.AreEqual(snap.Instant,env.Instant);
                Assert.Greater(env.Body.Mu,0);
                Assert.Greater(env.Body.Mass,0);
                var site=env.Surface(new double3(1,0,0),25);
                double3 p=site.Centre,velocity=site.Velocity;
                var state=snap[j];
                Assert.Less(math.distance(p,state.Position+(env.Body.Radius+25)*state.Rotation.Axes.c0),.001);
                Assert.Less(math.length(state.FixedFrame.VelocityFromUniverse(p,velocity)),1e-6);
                Assert.Less(math.distance(velocity,state.Velocity+math.cross(state.Rotation.Spin,p-state.Position)),1e-6);
                if(env.Body.Id=="elyria") Assert.AreEqual(101325,env.Atmosphere.Value.Pressure);
                if(j==0) Assert.IsFalse(env.Atmosphere.HasValue);
            }
        }
    }
}

using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class StellarLightTests
    {
        CelestialSystem system;
        [OneTimeSetUp]
        public void Setup() => system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);

        [Test]
        public void CompactStar()
        {
            Assert.AreEqual(389592000,system[0].Radius);
            Assert.AreEqual(3856.582011990729,system.StarTemperature,1e-8);
            Assert.AreEqual(2.3925e25,system.LuminosityWatts,1e12);
            var frame=CelestialEphemeris.EvaluateAll(system,default);
            var a=system[system.Index("elyria")].Orbit.A;
            var atAxis=new StellarLight(frame,frame[0].Position+new double3(0,a,0));
            Assert.AreEqual(1.18,2*math.degrees(atAxis.AngularRadius),.01);
            Assert.AreEqual(1334.346109,atAxis.Flux,.00001);
            Assert.AreEqual(1,atAxis.Visibility);
        }

        [TestCase("elyria")]
        [TestCase("rubis")]
        [TestCase("titanor")]
        public void InverseSquareAndFixedFrame(string id)
        {
            int index=system.Index(id);
            foreach(long t in new[]{-9876543210L,0L,86400L,1000000000L})
            {
                var frame=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t));
                var body=frame[index];
                var s=new StellarLight(frame,body.Position,index);
                double3 relative=body.Relative.Position;
                Assert.Less(math.distance(s.Direction,-math.normalize(relative)),2e-12);
                Assert.AreEqual(system.LuminosityWatts/(4*Math.PI*math.lengthsq(relative)),s.Flux,s.Flux*1e-11);
                var local=math.mul(math.transpose(body.Rotation.Axes),s.Direction);
                Assert.Less(math.distance(s.Direction,math.mul(body.Rotation.Axes,local)),1e-12);
                var tangent=math.normalize(math.cross(s.Direction,new double3(0,1,0)));
                Assert.AreEqual(0,math.dot(tangent,s.Direction),1e-12);
                Assert.AreEqual(system[0].Radius/s.Distance,math.sin(s.AngularRadius),1e-12);
            }
        }

        [Test]
        public void DiscContactsAndPartialArea()
        {
            Assert.AreEqual(1,StellarLight.Uncovered(.01,.02,.031));
            Assert.AreEqual(0,StellarLight.Uncovered(.01,.02,0));
            Assert.AreEqual(.75,StellarLight.Uncovered(.01,.005,0),1e-12);
            Assert.AreEqual(1d/3+Math.Sqrt(3)/(2*Math.PI),StellarLight.Uncovered(.1,.1,.1),1e-12);
            double previous=0;
            for(int i=0;i<=2000;i++)
            {
                double x=StellarLight.Uncovered(.01,.15,.14+i*.00001);
                Assert.That(x,Is.InRange(previous-1e-9,previous+.001));
                previous=x;
            }
        }

        [Test]
        public void RealObserverBehindElyria()
        {
            var frame=CelestialEphemeris.EvaluateAll(system,default);
            var earth=frame["elyria"];
            var sun=math.normalize(frame[0].Position-earth.Position);
            var side=math.normalize(math.cross(sun,new double3(0,1,0)));
            double R=earth.Body.Radius;
            double At(double x) => new StellarLight(frame,earth.Position+R*(side*x-sun*8)).Visibility;
            Assert.AreEqual(0,At(0));
            Assert.That(At(1),Is.InRange(.46,.54));
            Assert.AreEqual(1,At(1.4));
        }
    }
}

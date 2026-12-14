using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class EclipseTests
    {
        CelestialSystem system;
        int e,m;
        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            e=system.Index("elyria"); m=system.Index("selena");
        }

        [Test]
        public void SixMoonsFromOppositeDirections()
        {
            int count=0;
            var frame=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(-82431));
            for(int i=1;i<system.Count;i++)
            {
                if(system[i].Parent<=0) continue;
                count++;
                var p=frame[i].Position;
                var light=math.normalize(frame[0].Position-p);
                var perpendicular=math.normalize(math.cross(light,new double3(0,1,0)));
                var half=new MoonPhase(frame,i,p+1e7*perpendicular);
                Assert.AreEqual(Math.PI/2,half.Angle,1e-9);
                Assert.AreEqual(.5,half.Fraction,1e-9);
                Assert.AreEqual(0,math.dot(half.BrightLimb,half.Observer),1e-10);
                Assert.AreEqual(0,new MoonPhase(frame,i,p-1e7*light).Fraction,1e-10);
                Assert.AreEqual(1,new MoonPhase(frame,i,p+1e7*light).Fraction,1e-10);
                Assert.That(new MoonPhase(frame,i,frame[e].Position).Fraction,Is.InRange(0d,1d));
            }
            Assert.AreEqual(6,count);
        }

        [Test]
        public void UnionOfDiscs()
        {
            double3 a=new(-.2,0,.4),b=new(.2,0,.4);
            Assert.AreEqual(.84,Occultation.VisibleArea(new[]{a,a,new double3(-.2,.1,.1)}),1e-12);
            Assert.AreEqual(.68,Occultation.VisibleArea(new[]{a,new double3(.6,0,.4)}),1e-10);
            double overlap=.16*(2*Math.PI/3-Math.Sqrt(3)/2);
            Assert.AreEqual(.68+overlap/Math.PI,Occultation.VisibleArea(new[]{a,b}),1e-12);
            Assert.AreEqual(0,Occultation.VisibleArea(new[]{a,new double3(0,0,1)}),1e-12);
            double3 edge=new(.94,.1,.2);
            Assert.AreEqual(StellarLight.Uncovered(1,.2,math.length(edge.xy)),
                Occultation.VisibleArea(new[]{edge,edge}),1e-10);
        }

        [TestCase(1,1,0,0)]
        [TestCase(1,.5,0,.75)]
        [TestCase(1,1,2,1)]
        [TestCase(1,1,1,.6089977810442294)]
        public void DiscLimits(double a,double b,double d,double expected)=>
            Assert.AreEqual(expected,StellarLight.Uncovered(a,b,d),1e-10);

        [Test]
        public void RotatingSiteHasFourContactsAndMovingShadow()
        {
            var t=new SimulationInstant(2914865);
            var frame=CelestialEphemeris.EvaluateAll(system,t);
            Assert.True(DiscAlignment.Axis(frame,e,m,out var point));
            Assert.AreEqual(system[e].Radius,math.length(point),.01);
            var offset=point*1.015;
            var solver=new EclipseEventSolver(system,e,m,offset);
            var ev=solver.Search(new SimulationInstant(2910000),new SimulationInstant(2920000)).Single();
            Assert.AreEqual(2913270.099,(double)ev.First.Total,.1);
            Assert.AreEqual(2916461.70,(double)ev.Last.Total,.1);
            Assert.AreEqual(0,solver.At(ev.First).Outer,1e-7);
            Assert.AreEqual(0,solver.At(ev.Last).Outer,1e-7);
            Assert.AreEqual(0,solver.At(ev.Second.Value).Inner,1e-7);
            Assert.AreEqual(0,solver.At(ev.Third.Value).Inner,1e-7);
            Assert.Less(ev.Second.Value.Total,ev.Third.Value.Total);
            Assert.AreEqual("annular",solver.At(t).Kind);
            Assert.AreEqual("partial",solver.At(new SimulationInstant(2913500)).Kind);
            Assert.That(ev.Peak.Obscuration,Is.InRange(.30,.31));
            Assert.Less(ev.Peak.Foreground,ev.Peak.Star);
            var eye=frame[e].Position+math.mul(frame[e].Rotation.Axes,offset);
            Assert.AreEqual(solver.At(t).Obscuration,1-new StellarLight(frame,eye,e).Visibility,1e-9);
            var later=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t.Seconds+200));
            Assert.True(DiscAlignment.Axis(later,e,m,out var moved));
            Assert.Greater(math.distance(point,moved),10000);
        }

        [Test]
        public void LargeClockStepFindsShortTransitBothWays()
        {
            var solver=new EclipseEventSolver(system,e,system.Index("phobris"));
            long ticks=0;
            var clock=new SimulationClock(()=>ticks,1000);
            clock.SetRate(1000000);
            var start=clock.Now;
            ticks+=100;
            var end=clock.Now;
            var forward=solver.Search(start,end).Single();
            Assert.AreEqual(76603.496,(double)forward.First.Total,.05);
            Assert.AreEqual(268.775,forward.Duration,.05);
            Assert.That(forward.Peak.Obscuration,Is.InRange(.02,.04));
            clock.Reverse();
            ticks+=100;
            var reverse=solver.Search(end,clock.Now).Single();
            Assert.AreEqual(forward.Maximum,reverse.Maximum);
            Assert.AreEqual((double)forward.Last.Total,(double)solver.Search(forward.Closest,forward.Last).First().Last.Total,.01);
        }

        [Test]
        public void PlanetCastsUmbraAtNegativeTime()
        {
            var solver=new EclipseEventSolver(system,m,e);
            var ev=solver.Search(new SimulationInstant(-5000),new SimulationInstant(2000)).Single();
            Assert.AreEqual("total",ev.Peak.Kind);
            Assert.AreEqual(1,ev.Peak.Obscuration);
            Assert.AreEqual(0,solver.At(new SimulationInstant(2000)).Obscuration);
            Assert.AreEqual(0,solver.At(ev.First).Outer,1e-7);
            Assert.AreEqual(0,solver.At(ev.Last).Outer,1e-7);
        }
    }
}

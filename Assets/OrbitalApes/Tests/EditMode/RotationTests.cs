using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class RotationTests
    {
        CelestialSystem system;
        BodyDefinition home;
        SolarCalendar calendar;

        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            home=system[system.Index("elyria")];
            calendar=new SolarCalendar(system);
        }

        static SolarSite Site(double lon,double lat) => new(PlanetAtlas.Direction(lon,lat),1200000);
        static SimulationInstant Time(double t) => SimulationInstant.FromSeconds((decimal)t);

        [Test]
        public void AxesPeriodsAndSpin()
        {
            Assert.AreEqual("OA-CS-001.R1",system.Revision);
            Assert.AreEqual(5662557.567461464,home.Orbit.Period,1e-6);
            Assert.AreEqual(272267.74619747,system[system.Index("ignis")].SpinPeriod,1e-6);
            Assert.AreEqual(42872.9198571908,home.SpinPeriod,1e-6);
            Assert.AreEqual(43200,calendar.MeanDay,1e-7);
            Assert.AreEqual(22,math.degrees(home.Tilt),1e-10);
            for (int i=0;i<system.Count;i++)
            {
                var b=system[i];
                var initial=BodyRotation.At(b,default);
                var axis=initial.Axes.c1;
                Assert.AreEqual(b.Id=="vespera" ? -1 : 1,b.Sense);
                Assert.AreEqual(Math.Cos(b.Tilt),math.dot(axis,b.Orbit?.W??KeplerOrbit.Plane.c2),1e-13);
                Assert.AreEqual(b.Sense*2*Math.PI/b.SpinPeriod,math.dot(axis,initial.Spin),1e-16);
                var quarter=BodyRotation.At(b,Time(b.SpinPeriod*.25));
                Assert.Less(math.length(quarter.Axes.c0+b.Sense*initial.Axes.c2),1e-10);
                foreach(int turns in new[]{-1000,-1,1,1000})
                {
                    var r=BodyRotation.At(b,Time(turns*b.SpinPeriod));
                    Assert.AreEqual(axis,r.Axes.c1);
                    Assert.Less(math.distance(initial.Axes.c0,r.Axes.c0),1e-9);
                }
                var large=new SimulationInstant(-9000000000000000000L,12);
                var a=BodyRotation.At(b,large);
                var c=BodyRotation.At(b,new SimulationInstant(large.Seconds,1000012));
                Assert.Less(math.distance((c.Axes.c0-a.Axes.c0)*1000,math.cross(a.Spin,a.Axes.c0)),2e-10);
            }
        }

        [Test]
        public void ResonancesAndOpticalLibration()
        {
            for(int i=1;i<system.Count;i++)
            {
                var b=system[i];
                if (b.Parent==0 && b.Id!="ignis") continue;
                Assert.AreEqual(b.Id=="ignis"?1.5:1,b.Orbit.Period/b.SpinPeriod,1e-12);
                if (b.Parent==0) continue;
                for(int j=-12;j<=12;j++)
                {
                    var t=Time(j*b.Orbit.Period/12);
                    var s=CelestialEphemeris.EvaluateAll(system,t)[i];
                    var facing=-s.Rotation.Axes.c2;
                    double angle=math.acos(math.clamp(math.dot(facing,-math.normalize(s.Relative.Position)),-1,1));
                    Assert.Less(angle,2.2*b.Orbit.E+1e-7,b.Id);
                }
            }
        }

        [TestCase(-115.00488,-4.96582)]
        [TestCase(-96.02051,4.96582)]
        [TestCase(0,0)]
        public void AtlasPointAndVelocity(double lon,double lat)
        {
            var site=Site(lon,lat);
            var p=site.Radial*site.Radius;
            foreach(long t in new[]{-32123000L,-1,0,80000000,400000000000})
            {
                var s=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t))["elyria"];
                var f=s.FixedFrame;
                var surface=f.Surface(site.Radial,site.Radius);
                var q=f.FromUniverse(surface.Centre);
                Assert.Less(math.distance(p,q),.0001);
                Assert.AreEqual(lon,math.degrees(Math.Atan2(q.x,-q.z)),1e-8);
                Assert.AreEqual(lat,math.degrees(Math.Asin(q.y/math.length(q))),1e-8);
                Assert.AreEqual(2*Math.PI*site.Radius*Math.Cos(site.Latitude)/home.SpinPeriod,
                    math.length(surface.Velocity-s.Velocity),1e-8);
                Assert.Less(math.length(f.VelocityFromUniverse(surface.Centre,surface.Velocity)),1e-7);
                double3 Point(int offset)=>CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t+offset))
                    ["elyria"].FixedFrame.ToUniverse(p);
                Assert.Less(math.distance((Point(1)-Point(-1))*.5,surface.Velocity),.001);
            }
        }

        [Test]
        public void SeasonsAndPolarHorizon()
        {
            var polar=Site(0,78);
            double[] expected={0,1377790.764977038,2831278.783730732,4284766.802484426};
            double last=0;
            for(int i=0;i<4;i++)
            {
                var t=calendar.Quarter(default,i);
                var sun=calendar.At(polar,t);
                Assert.AreEqual(i,sun.Season);
                var day=calendar.Day(polar,t);
                Assert.AreEqual(22*Math.Sin(i*Math.PI/2),math.degrees(sun.Declination),1e-8);
                double elapsed=(double)t.Total;
                if (elapsed<0) elapsed+=home.Orbit.Period;
                Assert.AreEqual(expected[i],elapsed,1e-6);
                if (i==1) Assert.Less(elapsed,home.Orbit.Period*.25);
                if (i==2) Assert.Greater(elapsed-last,home.Orbit.Period*.25);
                last=elapsed;
                if (i%2==1)
                {
                    Assert.IsTrue(day.Polar);
                    Assert.AreEqual(i==1,day.Daylight>43000);
                    Assert.AreEqual(i==3,calendar.Day(Site(0,-78),t).Daylight>43000);
                    Assert.IsNull(calendar.Next(polar,t,true));
                    Assert.IsNull(calendar.Next(polar,t,false));
                }
                TestContext.WriteLine($"Quarter {i}: AE0 {t}, delta {math.degrees(sun.Declination):F6}, light at 78N {day.Daylight:F3} s");
            }
        }

        [Test]
        public void ApparentTimeAndEvents()
        {
            var noon=calendar.At(Site(0,0),default);
            Assert.AreEqual(90,math.degrees(noon.Sun.Altitude),1e-8);
            Assert.AreEqual(.5,noon.LocalDayFraction,1e-12);
            Assert.AreEqual(90,math.degrees(calendar.At(Site(90,0),default).Sun.Azimuth),1e-8);
            Assert.AreEqual(270,math.degrees(calendar.At(Site(-90,0),default).Sun.Azimuth),1e-8);
            Assert.IsFalse(calendar.At(Site(180,0),default).Sun.Above);
            var site=Site(-96.02051,4.96582);
            var day=calendar.Day(site,default);
            var limb=calendar.Day(site,default,true);
            Assert.Less(limb.Rise.Value.Total,day.Rise.Value.Total);
            Assert.Greater(limb.Set.Value.Total,day.Set.Value.Total);
            Assert.AreEqual(0,calendar.At(site,day.Noon).HourAngle,1e-8);
            Assert.AreEqual(0,calendar.At(site,day.Rise.Value).Sun.Altitude,2e-8);
            Assert.AreEqual(0,calendar.At(site,day.Set.Value).Sun.Altitude,2e-8);
            Assert.Greater(calendar.Next(site,day.Set.Value,true).Value.Total,day.End.Total);
            TestContext.WriteLine($"Venets rise {day.Rise}, noon {day.Noon}, set {day.Set}, daylight {day.Daylight:F3} s");
        }

        [Test]
        public void TopocentricSkyAtReverseWarp()
        {
            long ticks=0;
            var clock=new SimulationClock(()=>ticks,1000);
            clock.SetRate(-1000000);
            ticks=31412;
            clock.Toggle();
            var save=clock.Save(system.Revision);
            var site=Site(47,65);
            var snap=CelestialEphemeris.EvaluateAll(system,clock.Now);
            var h=snap["elyria"];
            var eye=h.FixedFrame.ToUniverse(site.Radial*site.Radius);
            foreach(string id in new[]{"aurelis","phobris","selena"})
            {
                var a=site.Observe(h,snap[id]);
                var v=snap[id].Position-eye;
                Assert.Less(math.distance(a.Direction,math.normalize(v)),1e-10);
                Assert.AreEqual(snap[id].Body.Radius/math.length(v),Math.Sin(a.Diameter*.5),1e-10);
            }
            ticks+=12345;
            clock.Seek(default);
            clock.Restore(save,system.Revision);
            Assert.IsTrue(clock.Paused);
            Assert.AreEqual(h.Rotation.Axes,BodyRotation.At(home,clock.Now).Axes);
        }
    }
}

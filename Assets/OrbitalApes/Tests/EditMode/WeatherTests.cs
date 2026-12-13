using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using NUnit.Framework;

namespace OrbitalApes.Tests
{
    public sealed class WeatherTests
    {
        const double Radius=1200000;

        [TestCase("elyria")]
        [TestCase("rubis")]
        [TestCase("vespera")]
        public void PressureAndOpticalDepth(string id)
        {
            var a=AtmosphereProfile.For(id);
            Assert.Greater(a.Pressure,0);
            Assert.Greater(a.Temperature,0);
            Assert.Greater(a.Top,a.RayHeight);
            var prior=new double2(2);
            for(double h=0;h<=a.Top;h+=100)
            {
                var current=a.Density(h);
                Assert.IsTrue(math.all(current<=prior) && math.all(current>=0));
                prior=current;
            }
            Assert.AreEqual(double2.zero,a.Density(a.Top));
            var zenith=a.Column(Radius,0,1);
            Assert.AreEqual(a.RayHeight,zenith.x,a.RayHeight*.015);
            Assert.IsTrue(math.all(a.Column(Radius,0,0)>zenith));
            var day=a.Transmission(zenith);
            Assert.IsTrue(math.all(day>0) && math.all(day<1));
            Assert.IsTrue(math.all(a.Transmission(zenith*2)<day));
            Assert.AreEqual(double3.zero,math.abs(a.Transmission(0)-1));
            Assert.Greater(AtmosphereProfile.Phase(.98,a.Asymmetry),AtmosphereProfile.Phase(0,a.Asymmetry));
        }

        [Test]
        public void ElyriaColourAndBoundary()
        {
            var a=AtmosphereProfile.For("elyria");
            Assert.AreEqual(90000,a.Top);
            Assert.AreEqual(101325,a.Pressure);
            Assert.AreEqual(Math.Pow(680.0/450,4),a.Rayleigh.z/a.Rayleigh.x,1e-10);
            var t=a.Transmission(a.Column(Radius,0,0));
            Assert.Greater(t.x,t.z);
            Assert.AreEqual(null,AtmosphereProfile.For("ignis").Id);
        }

        [TestCase(0L)]
        [TestCase(-23000000L)]
        [TestCase(8100000000000L)]
        public void WindIsAnalytic(long seconds)
        {
            long ticks=0;
            var clock=new SimulationClock(()=>ticks,1000);
            clock.Seek(new SimulationInstant(seconds,4623));
            clock.SetRate(1000000);
            var a=new WeatherState(clock.Now,19);
            var data=WeatherState.Save(clock,19,"R1","elyria");
            ticks+=123;
            var later=new WeatherState(clock.Now,19);
            Assert.AreNotEqual(a.Low,later.Low);
            Assert.AreNotEqual(a.High,later.High);
            Assert.AreNotEqual(a.Storm,later.Storm);
            clock.Reverse();
            ticks+=123;
            Assert.AreEqual(a.Low,new WeatherState(clock.Now,19).Low);
            clock.Jump(6000);
            int seed=WeatherState.Restore(clock,data,"R1","elyria");
            var b=new WeatherState(clock.Now,seed);
            Assert.AreEqual(a.High,b.High);
            Assert.AreEqual(a.Spiral,b.Spiral);
            Assert.AreEqual(1,math.length(a.Storm),1e-10);
            Assert.AreNotEqual(b.SeedOffset,new WeatherState(clock.Now,42).SeedOffset);
            Assert.Throws<FormatException>(()=>WeatherState.Restore(clock,data,"R1","rubis"));
            Assert.Throws<FormatException>(()=>WeatherState.Restore(clock,"old"+data,"R1","elyria"));
        }
    }
}

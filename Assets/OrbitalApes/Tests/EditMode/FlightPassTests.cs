using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class FlightPassTests
    {
        CelestialSystem system;
        int e;
        static readonly double3 Base=new(0,0,-1);
        [OneTimeSetUp] public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            e=system.Index("elyria");
        }

        UniversalArc Circle(double altitude,double tilt,SimulationInstant start)
        {
            var body=system[e];
            var basis=BodyRotation.At(body,start).Axes;
            double radius=body.Radius+altitude;
            var across=math.mul(basis,new double3(math.cos(tilt),math.sin(tilt),0));
            return new UniversalArc(new Cartesian(-basis.c2*radius,across*Math.Sqrt(body.Mu/radius)),body.Mu,start);
        }

        [TestCase(-17353,0)]
        [TestCase(0,1.05)]
        [TestCase(174321123,1.49)]
        public void ElyriaTraceMatchesIndependentSensorCoordinates(long seconds,double tilt)
        {
            var time=new SimulationInstant(seconds,717);
            var arc=Circle(190000,tilt,time);
            var pass=new FlightPass(system,e,arc,time,Base);
            Assert.AreEqual(time,pass[0].Date);
            Assert.True(pass[0].Sight);
            Assert.Greater(pass.Closest,0);
            Assert.True(pass[pass.Closest].Sight);
            Assert.False(pass[FlightPass.Steps/2].Sight);
            Assert.AreEqual(arc.Period,pass.Offset(FlightPass.Steps),1e-8);
            Assert.Greater(Math.Abs(pass[FlightPass.Steps].Longitude),10);
            bool seam=false;
            for(int i=0;i<=FlightPass.Steps;i++)
            {
                var point=pass[i];
                if(i!=0 && Math.Abs(point.Longitude-pass[i-1].Longitude)>180)seam=true;
                Assert.AreEqual(i,pass.Nearest(point.U+1,point.V));
                if(i%13!=0)continue;
                Assert.True(arc.TryAt(point.Date,out var state));
                var sky=CelestialEphemeris.EvaluateAll(system,point.Date);
                var site=new ScienceSite(sky,e,state,double3x3.identity);
                Assert.AreEqual(site.Latitude,point.Latitude,1e-9);
                Assert.AreEqual(site.Longitude,point.Longitude,1e-9);
                Assert.AreEqual(190000,point.Altitude,1e-5);
                Assert.AreEqual(site.Light.DirectFlux,point.Flux,1e-9);
                Assert.AreEqual(point.Sunlit,site.Light.DirectFlux>0);
            }
            Assert.True(seam);
            if(pass.LightChange>=0)Assert.AreNotEqual(pass[0].Sunlit,pass[pass.LightChange].Sunlit);
        }

        [Test] public void RefuseAtmosphereMoonAndInvalidReceiverBeforePlanning()
        {
            var t=new SimulationInstant(1);
            Assert.Throws<ArgumentException>(()=>new FlightPass(system,e,Circle(80000,0,t),t,Base));
            Assert.Throws<ArgumentException>(()=>new FlightPass(system,e,Circle(18000000,0,t),t,Base));
            Assert.Throws<ArgumentException>(()=>new FlightPass(system,e,Circle(240000,0,t),t,default));
            Assert.Throws<ArgumentException>(()=>new FlightPass(system,e,Circle(240000,0,t),default,Base));
        }
    }
}

using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class CelestialTests
    {
        CelestialSystem system;
        string json;
        [OneTimeSetUp]
        public void Setup()
        {
            json=Resources.Load<TextAsset>("Aurelis").text;
            system=CelestialSystem.Aurelis(json);
        }

        [Test]
        public void CatalogueSourceAndPhysics()
        {
            Assert.AreEqual(CelestialSystem.SourceSha,CelestialSystem.Hash(File.ReadAllText("Docs/CelestialSystem/inputs.json")));
            Assert.AreEqual(CelestialSystem.SystemSha,CelestialSystem.Hash(File.ReadAllText("Docs/CelestialSystem/system.json")));
            Assert.Throws<InvalidDataException>(()=>CelestialSystem.Aurelis(json+" "));
            Assert.AreEqual(15,system.Count);
            var e=system[system.Index("elyria")];
            Assert.AreEqual(1200000,e.Radius);
            Assert.AreEqual(1.3536e13,e.Mu,.01);
            Assert.AreEqual(9.4,e.Mu/e.Radius/e.Radius,1e-12);
            Assert.AreEqual(28018.977,e.Mass*3/(4*Math.PI*Math.Pow(e.Radius,3)),.001);
            Assert.AreEqual(system.Index("elyria"),system[system.Index("phobris")].Parent);
            for (int i=1;i<system.Count;i++)
            {
                var b=system[i];
                Assert.Less(b.Parent,i);
                Assert.AreEqual(system[b.Parent].Mu+b.Mu,b.Orbit.PairMu,1e-14*b.Orbit.PairMu);
                Assert.Greater(b.Orbit.Periapsis,system[b.Parent].Radius+b.Radius);
            }
        }

        [Test]
        public void CompactOrbitsAndMoonClearance()
        {
            var old=JObject.Parse(File.ReadAllText("Docs/Reports/OA-CS-001/R1/baseline.json"));
            Assert.AreEqual("OA-CS-001.R1",system.Revision);
            Assert.AreEqual(.25,system.PlanetaryOrbitScale);
            Assert.AreEqual(9.94235e29,system[0].Mass,1e15);
            foreach (var row in old["bodies"].Skip(1))
            {
                var body=system[system.Index((string)row["id"])];
                Assert.AreEqual((double)row["radius_m"],body.Radius);
                Assert.AreEqual((double)row["orbit"][0]*(body.Parent==0 ? .25 : 1),body.Orbit.A);
                if (body.Parent==0) continue;
                var parent=system[body.Parent];
                double hill=parent.Orbit.Periapsis*Math.Pow(parent.Mass/(3*system[0].Mass),1d/3);
                double roche=2.44*body.Radius*Math.Pow(parent.Mass/body.Mass,1d/3);
                Assert.Less(body.Orbit.Apoapsis,.30*hill,body.Id);
                Assert.Greater(body.Orbit.Periapsis,roche,body.Id);
            }
        }

        [Test]
        public void CompactSolarClockFluxAndSaveBoundary()
        {
            var home=system[system.Index("elyria")];
            Assert.AreEqual(5662557.567461464,home.Orbit.Period,1e-6);
            Assert.AreEqual(42872.91985719,home.SpinPeriod,1e-6);
            Assert.AreEqual(43200,1/(1/home.SpinPeriod-1/home.Orbit.Period),1e-8);
            double flux=5.670374419e-8*Math.Pow(system.StarTemperature,4)*
                Math.Pow(system[0].Radius/home.Orbit.A,2);
            Assert.AreEqual(1334.346109,flux,.00001);
            var clock=new SimulationClock(()=>0,1000);
            string legacy=clock.Save("OA-CS-001.A");
            Assert.Throws<FormatException>(()=>clock.Restore(legacy,system.Revision));
        }

        [TestCase("cycle")][TestCase("missing")][TestCase("duplicate")][TestCase("parent")]
        [TestCase("units")][TestCase("mass")][TestCase("schema")][TestCase("hash")]
        public void RejectInvalidCatalogue(string problem)
        {
            var root=JObject.Parse(json);
            var b=root["bodies"][1];
            switch (problem)
            {
                case "cycle": b["parent"]="vespera"; root["bodies"][2]["parent"]="ignis"; break;
                case "parent": b["parent"]="none"; break;
                case "missing": ((JObject)b).Remove("orbit"); break;
                case "duplicate": b["id"]="aurelis"; break;
                case "units": root["units"]["radius_m"]="km"; break;
                case "mass": b["mass_kg"]=10; break;
                case "hash": root["sourceSHA256"]="bad"; break;
                case "schema": root["schema"]=2; break;
            }
            Assert.Throws<InvalidDataException>(()=>CelestialSystem.Load(root.ToString(),system.Revision,CelestialSystem.SourceSha));
        }

        static double3 V(JToken v) => new((double)v[0],(double)v[1],(double)v[2]);

        [Test]
        public void AllBodiesMatchIndependentEpochAndOrder()
        {
            var root=JObject.Parse(json);
            var original=CelestialEphemeris.EvaluateAll(system,default);
            root["bodies"]=new JArray(root["bodies"].Children().Reverse());
            var reordered=CelestialSystem.Load(root.ToString(),system.Revision,CelestialSystem.SourceSha);
            var second=CelestialEphemeris.EvaluateAll(reordered,default);
            double p=0,v=0;
            double3 centre=0,velocity=0;
            for (int i=0;i<system.Count;i++)
            {
                var s=original[i];
                var expected=root["epochStates"][s.Body.Id];
                p=math.max(p,math.distance(s.Position,V(expected[0])));
                v=math.max(v,math.distance(s.Velocity,V(expected[1])));
                Assert.AreEqual(s.Position,second[s.Body.Id].Position);
                centre+=s.Position*(s.Body.Mass/system.Mass);
                velocity+=s.Velocity*(s.Body.Mass/system.Mass);
                var frame=s.Inertial;
                var target=original["selena"];
                Assert.Less(math.distance(target.Position,frame.ToUniverse(frame.FromUniverse(target.Position))),.002);
                Assert.Less(math.distance(target.Velocity,frame.VelocityToUniverse(frame.FromUniverse(target.Position),
                    frame.VelocityFromUniverse(target.Position,target.Velocity))),1e-8);
            }
            TestContext.WriteLine($"AE0 15 bodies: max m {p:R}, m/s {v:R}, barycentre m {math.length(centre):R}");
            Assert.Less(math.length(centre),1e-4);
            Assert.Less(math.length(velocity),1e-9);
            Assert.Less(p,.03);
            Assert.Less(v,1e-7);
        }

        [TestCase(0d)][TestCase(.16)][TestCase(.95)][TestCase(.9999)]
        public void ApsidesAndCircular(double e)
        {
            var o=new KeplerOrbit(1e8,e,.29,1,2,0,1e13,KeplerOrbit.Plane);
            var near=o.Evaluate(default);
            Assert.AreEqual(o.Periapsis,near.Radius,.0001);
            Assert.AreEqual(o.Apoapsis,o.Evaluate(SimulationInstant.FromSeconds((decimal)o.Period/2)).Radius,.0001);
            if (e==0) Assert.AreEqual(Math.Sqrt(o.PairMu/o.A),math.length(near.Velocity),1e-9);
        }

        [Test]
        public void InvariantsAndNoFrameHistory()
        {
            double en=0,h=0,closure=0;
            for(int j=1;j<system.Count;j++)
            {
                var o=system[j].Orbit;
                var epoch=o.Evaluate(default);
                for(int k=-100;k<=100;k++)
                {
                    var cycle=o.Evaluate(SimulationInstant.FromSeconds((decimal)o.Period*k));
                    closure=math.max(closure,math.distance(epoch.Position,cycle.Position)/o.A);
                    var t=SimulationInstant.FromSeconds((decimal)o.Period*k/79);
                    var s=o.Evaluate(t);
                    var energy=math.lengthsq(s.Velocity)/2-o.PairMu/s.Radius;
                    en=math.max(en,math.abs(energy/(-o.PairMu/(2*o.A))-1));
                    h=math.max(h,math.abs(math.length(math.cross(s.Position,s.Velocity))/
                        Math.Sqrt(o.PairMu*o.A*(1-o.E*o.E))-1));
                    var fd=(o.Evaluate(SimulationInstant.FromSeconds(t.Total+1)).Position-
                        o.Evaluate(SimulationInstant.FromSeconds(t.Total-1)).Position)*.5;
                    Assert.Less(math.distance(fd,s.Velocity)/math.length(s.Velocity),1e-6);
                }
                Assert.AreEqual(epoch.Position,o.Evaluate(default).Position);
            }
            TestContext.WriteLine($"2814 samples: energy {en:R}, angular momentum {h:R}, closure {closure:R}");
            Assert.Less(en,1e-11); Assert.Less(h,1e-11); Assert.Less(closure,1e-10);
        }

        [Test]
        public void VeryLargeDatesRetainSecondsAndFraction()
        {
            var o=system[system.Index("phobris")].Orbit;
            foreach(long d in new[]{long.MinValue, long.MaxValue-2, -100000000000L,100000000000L})
            {
                var a=o.Evaluate(new SimulationInstant(d));
                var b=o.Evaluate(new SimulationInstant(d,1000000));
                var c=o.Evaluate(new SimulationInstant(d+1));
                Assert.Less(math.distance((b.Position-a.Position)*1000,a.Velocity),.001);
                Assert.Less(math.distance(c.Position-a.Position,a.Velocity),.1);
            }
        }

        [Test]
        public void AnchorPauseSeekWarpReverseSaveAndRestore()
        {
            long ticks=0;
            var clock=new SimulationClock(()=>ticks,1000);
            clock.Seek(SimulationInstant.FromSeconds(-.25m));
            Assert.AreEqual(-1,clock.Now.Seconds);
            Assert.AreEqual(750000000,clock.Now.Nanos);
            foreach(int rate in new[]{1,2,5,10,50,100,1000,10000,100000,1000000})
            {
                clock.SetRate(rate);
                for(int i=0;i<1000;i++) { ticks++; _=clock.Now; }
                Assert.AreEqual(rate-.25m,clock.Now.Total);
                clock.Reverse(); ticks+=1000;
                Assert.AreEqual(-.25m,clock.Now.Total);
            }
            clock.Toggle(); ticks+=1234567;
            var save=clock.Save(system.Revision);
            clock.Seek(default);clock.SetRate(1);ticks+=77;
            clock.Restore(save,system.Revision);ticks+=100000;
            Assert.AreEqual(-.25m,clock.Now.Total);
            Assert.IsTrue(clock.Paused);
            clock.Toggle(); ticks++;
            Assert.AreEqual(-1000.25m,clock.Now.Total);
            Assert.Throws<FormatException>(()=>clock.Restore(save,"other"));
        }
    }
}

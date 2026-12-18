using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class WorldSurveyTests
    {
        CelestialSnapshot origin;
        VehicleStage stage;
        [OneTimeSetUp] public void Setup()
        {
            var catalogue=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            origin=CelestialEphemeris.EvaluateAll(catalogue,new SimulationInstant(-120));
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.Shield);
            int tank=w.Add(K.TankL);
            w.Add(K.MotorL);
            void Install(K kind,int angle){w.Selected=tank;w.Add(kind,Mount.Side,1,angle);}
            Install(K.Battery,0);Install(K.Gravimeter,180);Install(K.Recorder,90);Install(K.Radar,270);
            stage=VehiclePlan.Compile(w.Drawing).Stages[0];
        }

        [TestCase("ignis")][TestCase("vespera")][TestCase("elyria")][TestCase("rubis")]
        [TestCase("titanor")][TestCase("kronos")][TestCase("nerea")][TestCase("nox")]
        [TestCase("selena")][TestCase("phobris")][TestCase("cryona")][TestCase("pyros")]
        [TestCase("entar")][TestCase("mira")]
        public void OwnedOrbitAndGravityUseTheActualPrimary(string world)
        {
            var body=origin[world].Body;
            var pass=new SurveyPass(origin,origin.System.Index(world),stage,K.Gravimeter,new SurveyWorlds(),VenetsRelief.Up);
            Assert.IsNull(pass.Reason);
            pass.Advance(144);
            Assert.IsTrue(pass.Done);
            Assert.AreEqual(body.Mu,pass.Arc.Mu);
            Assert.AreEqual(body.Radius+pass.Low,pass.Arc.Periapsis,.001);
            Assert.AreEqual(body.Radius+pass.High,pass.Arc.Apoapsis,.001);
            Assert.That(pass.Rig.Records.Count,Is.GreaterThan(8));
            var map=new PlanetSurvey(world,K.Gravimeter);
            map.Rebuild(pass.Rig.Archive,pass.Rig);
            Assert.AreEqual(map.Total,map.Occupied.Count);
            Assert.AreEqual(pass.Rig.Records.Count,map.OnBoard);
            Assert.Greater(map.High,map.Low);
            Assert.AreEqual(body.Mu/math.square(body.Radius+map.HighAltitude),map.Low,1e-8);
            Assert.AreEqual(body.Mu/math.square(body.Radius+map.LowAltitude),map.High,1e-8);
            foreach(var p in pass.Rig.Records)
            {
                var r=p.data;
                Assert.AreEqual(world,r.body);
                Assert.AreEqual(body.Mu/math.square(body.Radius+r.altitude),r.value,1e-8);
                Assert.IsFalse(r.surveyed);
            }
            Assert.IsEmpty(pass.Rig.Archive.Items);
        }

        [Test] public void UnknownFloorIsNotAReadingAndMissingPatchIsNotSea()
        {
            var third=origin.System.Index("selena");
            var providers=new SurveyWorlds().WithSurface("elyria",n=>throw new Exception("Leaked home map"));
            var moon=new SurveyPass(origin,third,stage,K.Radar,providers,VenetsRelief.Up);
            Assert.IsNotNull(moon.Reason);
            Assert.False(moon.Rig.Capture(K.Radar));
            Assert.IsEmpty(moon.Rig.Records);
            providers.WithSurface("selena",n=>default);
            Assert.False(moon.Rig.Capture(K.Radar));
            Assert.IsEmpty(moon.Rig.Records);
        }

        [Test] public void ForeignHeightsAreSuppliedOnlyByTheMatchingProvider()
        {
            var providers=new SurveyWorlds().WithSurface("elyria",n=>new Survey(2,1,1,1,2,27,1))
                .WithSurface("rubis",n=>new Survey(0,0,1,0,0,140,11));
            var a=new ResearchArchive();
            foreach(string world in new[]{"elyria","rubis"})
            {
                var x=new SurveyPass(origin,origin.System.Index(world),stage,K.Radar,providers,VenetsRelief.Up);
                Assert.IsNull(x.Reason);
                Assert.Less(x.High,ScienceSite.RadarRange);
                Assert.Greater(x.Low,AtmosphereProfile.For(world).Top);
                Assert.True(x.Rig.Capture(K.Radar));
                var r=x.Rig.Records.Single().data;
                Assert.True(a.Receive(r,false));
                Assert.AreEqual(world=="elyria"?27:140,r.aux);
            }
            var other=a.Items[1].Data;
            var chart=new RadarSurvey(a,other.id,origin[other.body].Body.Radius);
            Assert.AreEqual(other.id,chart.Points.Single().Data.id);
            Assert.True(a.Notebook.Mark(other.id));
            Assert.AreEqual("rubis",a.Notebook.Waypoint.body);
        }

        [Test] public void OneArchiveOneSensorButDifferentWorldsDoNotBlockEachOther()
        {
            var shared=new ResearchArchive();
            var size=0;
            foreach(string world in new[]{"elyria","rubis","nox","selena","phobris"})
            {
                var b=origin[world];
                var loc=math.mul(b.Rotation.Axes,VenetsRelief.Up)*(b.Body.Radius+100000);
                var site=new ScienceSite(origin,origin.System.Index(world),new Cartesian(loc,double3.zero),double3x3.identity);
                var next=new SciencePayload(shared,VenetsRelief.Up,null,site,stage);
                Assert.IsFalse(next.Visited(K.Gravimeter));
                Assert.True(next.Capture(K.Gravimeter));
                Assert.True(shared.Receive(next.Records.Single().data,false));
                Assert.AreEqual(++size,shared.Items.Count);
                Assert.True(next.Visited(K.Gravimeter));
            }
        }
    }
}

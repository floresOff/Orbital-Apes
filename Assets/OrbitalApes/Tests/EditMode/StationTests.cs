using System;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class StationTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string folder;
        CelestialSystem system;
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [SetUp] public void Setup()
        {
            folder=Path.Combine(Path.GetTempPath(),"OA-stations-"+Guid.NewGuid().ToString("N"));
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        }

        [TearDown] public void Clear()
        {
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }

        static VehicleDrawing Orbiter()
        {
            var w=new VehicleWorkshop();
            int id=w.Add(K.FlightComputer);
            void Install(int part,K kind,int angle)
            {
                w.Selected=part;w.Add(kind,Mount.Side,1,angle);
            }
            Install(id,K.Recorder,0);Install(id,K.Gravimeter,180);
            Install(id,K.Whip,90);Install(id,K.Battery,270);
            w.Selected=id;
            id=w.Add(K.Truss);
            Install(id,K.SolarTile,0);Install(id,K.SolarTile,180);
            Install(id,K.Barometer,90);Install(id,K.Densimeter,270);
            w.Selected=id;
            w.Add(K.Decoupler);w.Add(K.TankS);w.Add(K.MotorS);
            w.Add(K.Decoupler);w.Edit(p=>p.automatic=true);
            w.Add(K.TankL);w.Add(K.MotorL);
            return w.Drawing;
        }

        ProbeFlight Fly(SpaceProgram agency,decimal t,out string ticket,OrbitBerth previous=null)
        {
            var drawing=Orbiter();
            var ship=ProbeFlight.OnPad(Date(t),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:VehiclePlan.Prepare(drawing));
            ticket=Guid.NewGuid().ToString("N");
            Assert.True(agency.Purchase(new LaunchQuote(drawing),"port","ship",ticket:ticket,keep:previous));
            Assert.False(OrbitBerth.Safe(ship));
            Assert.Null(agency.Park(ticket,ship,"not orbit"));
            ship.Command(Date(t),ship.Orders,LaunchPhase.Climb);
            for(int step=1;step<=700 && !ship.CanDrift;step++)
            {
                Assert.True(ship.Advance(Date(t+step)));
                if(ship.Motor.Waiting)Assert.Fail("stage waiting");
            }
            Assert.True(OrbitBerth.Safe(ship),ship.Motor.Phase.ToString());
            Assert.True(agency.Review(ticket,ship,false,ship.State.Instant.Seconds));
            Assert.True(agency.Current.Has(FlightFeat.Orbit));
            Assert.False(agency.CanStandBy("other",ship));
            return ship;
        }

        [Test] public void ChargesOnlyAtThePadAndPreservesBothOrbitHistories()
        {
            var c=TechnologyTests.OpenSix(folder);
            var first=Fly(c,0,out var a);
            var incoming=c.Park(a,first,"A");
            Assert.True(incoming.Matches(first));
            var second=Fly(c,800,out var b,incoming);
            Assert.False(incoming.Matches(second));
            Assert.False(c.TakeCommand(incoming,null,"hub","A"));
            var outgoing=c.Park(b,second,"B");
            long bank=c.Balance;
            Assert.True(c.TakeCommand(incoming,outgoing,"hub","A"));
            Assert.AreEqual(2,c.Launches);
            Assert.False(c.TakeCommand(incoming,outgoing,"hub","A"));
            var active=SpaceProgram.Open(folder,1,Revision);
            Assert.True(active.OwnsFlight(a));
            Assert.AreEqual(0,active.CommandIndex);
            Assert.False(active.AwaitingReturn(a));
            Assert.AreEqual(bank,active.Balance);
            Assert.AreEqual(1,active.InReserve);
            Assert.True(active.Station(0).Matches(second));
            Assert.True(first.Switch(PhysicsMode.Rails,Date(first.State.Instant.Total)));
            var target=Date(6000);
            Assert.True(first.Advance(target));
            Assert.True(incoming.Orbit(system).TryAt(target.Instant,out var tracking));
            Assert.Less(math.distance(tracking.Position,first.Working.Position),.001);
            Assert.Less(math.distance(tracking.Velocity,first.Working.Velocity),1e-5);
            Assert.True(active.Review(a,first,false,6000));
            Assert.True(active.Current.Has(FlightFeat.LongOrbit));
            Assert.False(active.Flight(1).Has(FlightFeat.LongOrbit));
            Assert.Greater(active.Profile(0).Elapsed,5000);
            Assert.Less(active.Profile(1).Elapsed,800);
            long sum=active.Balance;
            Assert.True(active.TakeCommand(active.Station(0),active.Park(a,first,"A2"),"hub","B"));
            Assert.True(active.OwnsFlight(b));
            Assert.AreEqual(1,active.CommandIndex);
            Assert.False(active.Review(b,second,false,6000));
            Assert.AreEqual(sum,active.Balance);
            var reload=SpaceProgram.Open(folder,1,Revision);
            Assert.AreEqual("A2",reload.Berthed(1).Ship);
            Assert.True(reload.Berthed(1).Matches(first));
            Assert.AreEqual("B",reload.Probe);
            Assert.AreEqual(2,reload.Launches);
        }

        [Test] public void StaleWriterCannotOverwriteTheActiveStationOrChargeAgain()
        {
            var c=TechnologyTests.OpenSix(folder);
            var first=Fly(c,0,out var a);
            var second=Fly(c,800,out var b,c.Park(a,first,"A"));
            long sum=c.Balance;
            var owner=SpaceProgram.Open(folder,1,Revision);
            Assert.True(owner.Save("owner","B2"));
            Assert.False(c.TakeCommand(c.Berthed(1),c.Park(b,second,"B"),"old","A"));
            Assert.True(c.OwnsFlight(b));
            Assert.IsNotNull(c.Berthed(1));
            Assert.False(c.Purchase(new LaunchQuote(Orbiter()),"old","C",keep:c.Park(b,second,"B")));
            Assert.AreEqual(2,c.Launches);
            owner=SpaceProgram.Open(folder,1,Revision);
            Assert.AreEqual(sum,owner.Balance);
            Assert.AreEqual(1,owner.InReserve);
            Assert.AreEqual("B2",owner.Probe);
            Assert.True(owner.OwnsFlight(b));
            Assert.True(owner.Berthed(1).Matches(first));
        }
    }
}

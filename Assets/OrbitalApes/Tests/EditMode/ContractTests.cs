using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Tests
{
    public sealed class ContractTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        SpaceProgram p;
        string root;
        string FileName=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        CelestialSystem system;
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [SetUp] public void Setup()
        {
            root=Path.Combine(Path.GetTempPath(),"OA-order-"+Guid.NewGuid().ToString("N"));
            p=SpaceProgram.Create(root,1,"Нить",Revision);
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        }

        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        static ScienceReading Pressure(double altitude=0)=>new()
        {
            id=Guid.NewGuid().ToString("N"),flight=Guid.NewGuid().ToString("N"),revision=Revision,
            kind=K.Barometer,body="elyria",name="Элирия",value=81000,altitude=altitude,
            mode=altitude==0?SiteMode.Stand:SiteMode.Flight
        };

        [Test] public void NoAdvanceOrRetrospectivePaymentAndBonusRequiresTheSameResult()
        {
            var archive=p.Fund.Archive;
            var old=Pressure();
            Assert.True(archive.Receive(old,false));
            long before=p.Balance;
            Assert.False(p.Accept("pay-me",0));
            Assert.True(p.Accept("baro",10));
            Assert.False(p.Accept("baro",11));
            Assert.False(p.Review(null,null,false,12));
            Assert.AreEqual(before,p.Balance);
            var fresh=Pressure();
            Assert.True(archive.Receive(fresh,false));
            Assert.True(p.Review(null,null,false,20));
            Assert.AreEqual(ContractState.Complete,p.Contract(0).state);
            Assert.AreEqual(1100,p.Earned);
            Assert.False(p.Withdraw(0,40));
            Assert.True(archive.Study(old.id));
            p.Review(null,null,false,41);
            Assert.AreEqual(1100,p.Earned);
            Assert.True(archive.Study(fresh.id));
            p=Read();
            p.Review(null,null,false,-100);
            Assert.AreEqual(ContractState.WithBonus,p.Contract(0).state);
            Assert.AreEqual(1550,p.Earned);
            Assert.AreEqual(450,p.Sum(AccountKind.Bonus));
            Assert.False(p.Review(null,null,false,999));
            Assert.False(p.Accept("baro",99));
            Assert.AreEqual(p.Balance,Read().Balance);
        }

        [Test] public void MultipleIndependentResearchTracksWithoutSigningAnything()
        {
            var a=p.Fund.Archive;
            void Deliver(ScienceReading data){Assert.True(a.Receive(data,false));Assert.True(a.Study(data.id));}
            foreach(var name in new[]{"phobris","selena","nox"})
            {
                var shot=Pressure();
                shot.kind=K.Telescope;shot.target=shot.targetName=name;shot.range=12500000;
                Deliver(shot);
            }
            foreach(double h in new[]{500,1200,1201})Deliver(Pressure(h));
            Assert.True(p.Review(null,null,false,-22));
            Assert.AreEqual(3,p.Done(Programme.Moons));
            Assert.AreEqual(1,p.Done(Programme.Planets));
            Assert.AreEqual(1,p.Done(Programme.Planet));
            Assert.AreEqual(2,p.StudiedLayers);
            Deliver(Pressure(7000));
            Assert.True(p.Review(null,null,false,-20));
            Assert.AreEqual(2,p.Done(Programme.Planet));
            Assert.AreEqual(1,p.Done(Programme.Infrastructure));
            Assert.Zero(p.ContractCount);
            Assert.AreEqual(2400+2400+3700+3800+2200+1250,p.Earned);
            p=Read();
            Assert.False(p.Review(null,null,false,-24));
            Assert.AreEqual(7,p.AchievementCount);
            Assert.AreEqual(3,p.StudiedLayers);
        }

        [Test] public void WithdrawalReplacementAndRetryLeaveAnHonestHistory()
        {
            Assert.True(p.Accept("return",0));
            Assert.True(p.Accept("baro",0));
            Assert.True(p.Withdraw(1,1));
            Assert.False(p.Withdraw(1,1));
            Assert.True(p.Accept("baro",1));
            var cost=new LaunchQuote(Rocket());
            Assert.True(p.Purchase(cost,"port","pad"));
            Assert.True(p.Purchase(cost,"port","pad2"));
            p=Read();
            Assert.AreEqual(ContractState.Replaced,p.Contract(0).state);
            Assert.AreEqual(ContractState.Withdrawn,p.Contract(1).state);
            Assert.AreEqual(1,p.ActiveContracts);
            Assert.True(p.Accept("return",10));
            Assert.AreEqual(2,p.Contract(3).first);
            Assert.Zero(p.Earned);
            Assert.AreEqual(2,p.Flights);
        }

        [Test] public void BrokenSaveAndStaleWritersCannotDetachProofFromPayment()
        {
            Assert.True(p.Accept("baro",0));
            var a=p.Fund.Archive;
            Assert.True(a.Receive(Pressure(),false));
            using(var guard=File.Open(FileName+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
                Assert.False(p.Review(null,null,false,1));
            Assert.True(Read().Contract(0).Active);
            Assert.Zero(p.Earned);
            var stale=Read();
            Assert.True(p.Review(null,null,false,2));
            Assert.False(stale.Review(null,null,false,3));
            Assert.Zero(stale.Earned);
            Assert.AreEqual(1100,Read().Earned);
            string json=File.ReadAllText(FileName).Substring(65);
            string forged=json.Replace("\"reward\":1100","\"reward\":1101");
            Assert.AreNotEqual(json,forged);
            File.WriteAllText(FileName,CelestialSystem.Hash(forged)+" "+forged);
            Assert.Throws<InvalidDataException>(()=>Read());
        }

        [Test] public void V2RolloutsMigrateWithoutInventingAccomplishments()
        {
            var cost=new LaunchQuote(Rocket());
            Assert.True(p.Purchase(cost,"port","ship","Скакун"));
            string json=File.ReadAllText(FileName).Substring(65);
            json=json.Substring(0,json.IndexOf(",\"missions\":",StringComparison.Ordinal))+"}";
            json=json.Replace("\"format\":"+SpaceProgram.Format,"\"format\":2");
            string old=CelestialSystem.Hash(json)+" "+json;
            File.WriteAllText(FileName,old);
            p=Read();
            Assert.AreEqual(1,p.Flights);
            Assert.AreEqual("Скакун",p.Current.name);
            Assert.Zero(p.AchievementCount);
            Assert.AreEqual(SpaceProgram.Seed-cost.Total,p.Balance);
            Assert.AreEqual(old,File.ReadAllText(FileName));
            Assert.True(p.Accept("climb",1));
            Assert.AreEqual(old,File.ReadAllText(FileName+".bak"));
            Assert.AreEqual(1,Read().ContractCount);
        }

        static VehicleDrawing Rocket()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);w.Add(K.TankS);w.Add(K.MotorS);
            w.Add(K.Decoupler);w.Add(K.TankL);w.Add(K.MotorL);
            return w.Drawing;
        }

        ProbeFlight Launch(out string ticket)
        {
            ticket=Guid.NewGuid().ToString("N");
            var rocket=Rocket();
            Assert.True(p.Purchase(new LaunchQuote(rocket),"port","ship","Каскад",ticket));
            return ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),new double3(1201308,0,0),
                vehicle:VehiclePlan.Compile(rocket));
        }

        [Test] public void SameFlightCanSetRecordsAndFulfilMultipleOrdersOnActualTouchdown()
        {
            Assert.True(p.Accept("cut",-1));
            Assert.True(p.Accept("return",-1));
            var sim=Launch(out string id);
            var order=sim.Orders;order.Ignition=true;
            sim.Command(Date(0),order);
            Assert.True(sim.Advance(Date(7),400));
            Assert.True(sim.Stage(Date(7)));
            Assert.False(p.Review("other",sim,false,7));
            Assert.True(p.Review(id,sim,false,7));
            Assert.True(p.Contract(0).Succeeded);
            Assert.True(p.Accept("climb",8));
            Assert.AreEqual(2,p.Contract(2).first);
            Assert.True(sim.Advance(Date(12),300));
            Assert.True(sim.Stage(Date(12),true));
            for(int i=13;i<=360 && !sim.Recovery.Success;i++)
            {
                Assert.True(sim.Advance(Date(i),128));
                p.Review(id,sim,false,i);
            }
            Assert.True(sim.Recovery.Success);
            Assert.True(p.Current.Has(F.Ascent|F.Crew|F.Separation|F.Recovered|F.CrewReturn));
            Assert.False(p.Current.Has(F.Orbit));
            Assert.AreEqual(ContractState.Complete,p.Contract(1).state);
            Assert.True(p.Contract(2).Active);
            Assert.True(p.ReturnEquipment(id,sim,"centre","returned"),p.Error);
            long balance=p.Balance;
            p=Read();
            p.Review(id,sim,false,1);
            Assert.AreEqual(balance,p.Balance);
            Assert.AreEqual(2,p.Done(Programme.Crew));
            Assert.Greater(p.Sum(AccountKind.Reuse),0);
            Assert.AreEqual(2350+3400,p.Sum(AccountKind.Contract));
        }

        [TestCase(0.7,false)]
        [TestCase(1.0,true)]
        [TestCase(1.6,false)]
        public void OrbitRequiresBoundTrajectoryWithSafePericentre(double factor,bool stable)
        {
            var sim=Launch(out string id);
            double distance=1400000;
            double v=math.sqrt(system[sim.Launch.Primary].Mu/distance)*factor;
            var knot=sim.AirState;
            knot=knot.WithMotion(new Cartesian(new double3(distance,0,0),new double3(0,0,v)));
            var motor=sim.Motor;motor.Released=true;
            var t=Date(200);
            sim.ResumePowered(t,t.Instant,0,0,PhysicsMode.Active,knot,motor,sim.Orders,ContactPhase.Free,default);
            Assert.True(p.Review(id,sim,false,200));
            Assert.True(p.Current.Has(F.Space));
            Assert.AreEqual(stable,p.Current.Has(F.Orbit));
            Assert.False(p.Current.Has(F.LongOrbit));
            if(!stable)return;
            Assert.True(sim.Switch(PhysicsMode.Rails,t));
            decimal period=(decimal)sim.CurrentOrbit.Period;
            Assert.True(sim.Advance(Date(200+period-.1m)));
            p=Read();
            p.Review(id,sim,false,2500);
            Assert.False(p.Current.Has(F.LongOrbit));
            Assert.True(sim.Advance(Date(200+period+.1m)));
            p.Review(id,sim,false,3000);
            Assert.True(p.Current.Has(F.LongOrbit));
        }
    }
}

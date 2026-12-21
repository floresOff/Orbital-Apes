using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class AccountTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        string FileName=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Start()=>SpaceProgram.Create(root,1,"Аврора",Revision);
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);

        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-ledger-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clean()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        static VehicleDrawing TestRocket()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);w.Add(K.TankS);w.Add(K.MotorS);
            w.Add(K.Decoupler);w.Add(K.TankL);w.Add(K.MotorL);
            return w.Drawing;
        }

        static void Reconciles(SpaceProgram p)
        {
            long sum=0;
            for(int i=0;i<p.Payments;i++)
            {
                var b=p.Payment(i);
                sum+=b.amount;
                Assert.AreEqual(sum,b.remaining,i.ToString());
                Assert.GreaterOrEqual(sum,0);
            }
            Assert.AreEqual(p.Balance,sum);
            Assert.AreEqual(p.Receipts-p.Expenses,p.Balance);
        }

        [Test] public void ReadOnlyV1MigrationAndFirstWriteKeepsOriginalBackup()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            var json="{\"format\":1,\"id\":\""+Guid.NewGuid().ToString("N")+"\",\"name\":\"Первый\","+
                "\"revision\":\""+Revision+"\",\"slot\":1,\"sequence\":40,\"launches\":5,\"lastCost\":6300,"+
                "\"paid\":31500,\"support\":5000,\"minimumIncome\":0,\"centre\":\"port\",\"probe\":\"flight\"}";
            string line=CelestialSystem.Hash(json)+" "+json;
            File.WriteAllText(FileName,line);
            var p=Read();
            Assert.AreEqual(line,File.ReadAllText(FileName));
            Assert.True(p.Imported);
            Assert.AreEqual("flight",p.Probe);
            Assert.AreEqual(3500,p.Balance);
            Assert.AreEqual(5,p.Launches);
            Assert.AreEqual(3,p.Payments);
            Assert.AreEqual(AccountKind.LegacyRollouts,p.Payment(2).kind);
            Assert.AreEqual(-31500,p.Payment(2).amount);
            Assert.True(p.Refill());
            Assert.AreEqual(line,File.ReadAllText(FileName+".bak"));
            p=Read();
            Assert.AreEqual(41,p.Sequence);
            Assert.AreEqual(4,p.Payments);
            Assert.AreEqual(SpaceProgram.Reserve,p.Balance);
            Assert.True(p.Purchase(new LaunchQuote(TestRocket()),"port","ship"));
            Assert.AreEqual(6,Read().Launches);
            Reconciles(Read());
        }

        [Test] public void ScienceIsAvailableBeforeCheckpointAndNeverPaysTwice()
        {
            var p=Start();
            var a=p.Fund.Archive;
            var r=new ScienceReading{flight=Guid.NewGuid().ToString("N"),id=Guid.NewGuid().ToString("N"),kind=K.Barometer,body="elyria",
                revision=Revision,mode=SiteMode.Flight,latitude=2,longitude=5,value=2,altitude=1150};
            Assert.True(a.Receive(r,false));
            Assert.True(a.Study(r.id));
            Assert.AreEqual(0,p.BookedResearch);
            long first=p.Fund.Total;
            Assert.Greater(first,0);
            Assert.AreEqual(first,p.Payment(1).amount);
            var initial=Read();
            Assert.AreEqual(first,initial.Payment(1).amount);
            Reconciles(initial);
            var quote=new LaunchQuote(TestRocket());
            Assert.True(p.Purchase(quote,"port","ship","Север"));
            Assert.AreEqual(first,p.BookedResearch);
            var bill=p.Payment(2);
            Assert.AreEqual(-quote.Total,bill.amount);
            Assert.AreEqual(8*18,bill.assembly);
            Assert.AreEqual(quote.Total,bill.hardware+bill.assembly+bill.fuel+bill.pad);
            Assert.True(p.Save("other","ship"));
            var after=Read();
            Assert.AreEqual(3,after.Payments);
            Assert.AreEqual("Север",after.Payment(2).name);
            Assert.AreEqual(p.Balance,after.Balance);
            Assert.False(initial.Save("past","old"));
            Assert.AreEqual(0,initial.BookedResearch);
            Reconciles(after);
        }

        [Test] public void AbortedRealTwoStageTestFlightReturnsOnlyCapsuleHardwareOnce()
        {
            var rocket=TestRocket();
            var ticket=Guid.NewGuid().ToString("N");
            var p=Start();
            var cost=new LaunchQuote(rocket);
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot Date(int t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),new double3(1201308,0,0),
                vehicle:VehiclePlan.Compile(rocket));
            Assert.True(p.Purchase(cost,"port","pad","Прыжок",ticket));
            Assert.False(p.Purchase(cost,"port","pad","Дубликат",ticket));
            Assert.False(p.ReturnEquipment(ticket,sim,"port","pad"));
            var orders=sim.Orders;orders.Ignition=true;
            sim.Command(Date(0),orders);
            Assert.True(sim.Advance(Date(7),400));
            Assert.True(sim.Stage(Date(7)));
            Assert.True(sim.Advance(Date(12),300));
            Assert.True(sim.Stage(Date(12),true));
            Assert.False(p.ReturnEquipment(ticket,sim,"port","abort"));
            for(int i=13;i<=360 && !sim.Recovery.Success;i++)Assert.True(sim.Advance(Date(i),128));
            Assert.True(sim.Recovery.Success);
            Assert.False(p.ReturnEquipment("other",sim,"port","returned"));
            using(var locked=File.Open(FileName+".lock",FileMode.Open,FileAccess.Write,FileShare.None))
                Assert.False(p.ReturnEquipment(ticket,sim,"port","returned"));
            Assert.AreEqual(0,p.Earned);
            Assert.AreEqual("pad",Read().Probe);
            Assert.True(p.ReturnEquipment(ticket,sim,"port","returned"),p.Error);
            long subtotal=sim.Stack.Parts.Where(sim.Stack.IsReturned).Sum(LaunchQuote.PartPrice);
            Assert.AreEqual(subtotal*45/100,p.Earned);
            Assert.Less(p.Earned,cost.Hardware*.45);
            var again=Read();
            Assert.AreEqual("returned",again.Probe);
            Assert.False(again.ReturnEquipment(ticket,sim,"port","another"));
            Assert.AreEqual(3,again.Payments);
            Assert.AreEqual(AccountKind.Reuse,again.Payment(2).kind);
            Reconciles(again);
        }

        [Test] public void RejectsRehashedButUnbalancedLedger()
        {
            var p=Start();
            Assert.True(p.Purchase(new LaunchQuote(TestRocket()),"port","probe"));
            var json=File.ReadAllText(FileName).Substring(65);
            string invalid=json.Replace("\"pad\":300","\"pad\":301");
            Assert.AreNotEqual(json,invalid);
            File.WriteAllText(FileName,CelestialSystem.Hash(invalid)+" "+invalid);
            Assert.Throws<InvalidDataException>(()=>Read());
        }
    }
}

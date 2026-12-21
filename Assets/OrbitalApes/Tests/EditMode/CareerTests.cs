using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class CareerTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-program-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clean()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        SpaceProgram Start(int n=1)=>SpaceProgram.Create(root,n,"Лиана "+n,Revision);
        static ScienceReading Reading(string world="elyria",double lat=2,K k=K.Gravimeter)=>new()
        {
            flight=Guid.NewGuid().ToString("N"),id=Guid.NewGuid().ToString("N"),kind=k,body=world,
            revision=Revision,mode=SiteMode.Flight,latitude=lat,longitude=5,value=2,altitude=400000
        };

        static VehicleDrawing Ship()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.TankS);w.Add(K.MotorS);
            return w.Drawing;
        }

        [Test] public void OnlyDeliveredResultsPayAndSameAreaPaysOnce()
        {
            var p=Start();
            var a=p.Fund.Archive;
            var raw=Reading();
            Assert.AreEqual(SpaceProgram.Seed,p.Balance);
            Assert.True(a.Receive(raw,false));
            long initial=p.Balance;
            Assert.AreEqual(SpaceProgram.Seed+ScienceFund.PerPoint*a.Points+ScienceFund.PerSector,initial);
            Assert.True(a.Receive(raw,false)); // delivery acknowledgement is idempotent
            Assert.AreEqual(initial,p.Balance);
            Assert.True(a.Receive(Reading(),false));
            Assert.AreEqual(1,p.Fund.Areas);
            Assert.True(a.Receive(Reading("selena"),false));
            Assert.True(a.Receive(Reading("selena",20),false));
            Assert.True(a.Receive(Reading("selena",20,K.Radiometer),false));
            Assert.AreEqual(4,p.Fund.Areas);
            long prior=p.Balance;
            Assert.True(a.Study(raw.id));
            Assert.Greater(p.Balance,prior);
            Assert.False(a.Study(raw.id));
            Assert.IsTrue(p.Save("centre","ship"));
            var next=SpaceProgram.Open(root,1,Revision);
            Assert.AreEqual(p.Balance,next.Balance);
            Assert.AreEqual(p.Fund.Areas,next.Fund.Areas);
            Assert.AreEqual(p.Fund.Total,a.Items.Sum(f=>p.Fund.Contribution(f)));
            Assert.Zero(p.Fund.Contribution(a.Items[1]));
            Assert.AreEqual(p.Fund.Total,next.Fund.Archive.Items.Sum(f=>next.Fund.Contribution(f)));
            Assert.Zero(p.Fund.Contribution(next.Fund.Archive.Items[0]));
            Assert.AreEqual("centre",next.Centre);
            Assert.AreEqual("ship",next.Probe);
        }

        [Test] public void FuelAndEveryPhysicalCopyAreCharged()
        {
            var ship=Ship();
            var full=new LaunchQuote(ship);
            ship.parts.First(p=>p.kind==K.TankS).fill=0;
            var dry=new LaunchQuote(ship);
            Assert.Greater(full.Total,dry.Total);
            Assert.AreEqual(0,dry.Fuel);
            Assert.AreEqual(full.Hardware,dry.Hardware);
            var part=ship.parts.Last().Copy();
            ship.parts.Add(part);
            Assert.Greater(new LaunchQuote(ship).Hardware,dry.Hardware);
            var p=Start();
            Assert.False(p.Purchase(default,"centre","flight"));
            Assert.True(p.Purchase(full,"centre","flight"));
            Assert.AreEqual(full.Total,p.LastPrice);
            var paid=SpaceProgram.Open(root,1,Revision);
            Assert.AreEqual("flight",paid.Probe);
            Assert.AreEqual("centre",paid.Centre);
            Assert.AreEqual(SpaceProgram.Seed-full.Total,p.Balance);
            Assert.AreEqual(1,SpaceProgram.Open(root,1,Revision).Launches);
        }

        [Test] public void SupportCoversOneSmallRestartButCannotAccumulate()
        {
            var p=Start();
            var q=new LaunchQuote(Ship());
            Assert.False(p.Refill());
            Assert.That(q.Total,Is.InRange(500L,(long)SpaceProgram.Reserve));
            int i=0;
            while(p.Balance>=q.Total && ++i<100)Assert.True(p.Purchase(q,"centre","flight"));
            long old=p.Sequence;
            Assert.False(p.Purchase(q,"centre","flight"));
            Assert.AreEqual(old,p.Sequence);
            Assert.True(p.Refill());
            Assert.AreEqual(SpaceProgram.Reserve,p.Balance);
            Assert.False(p.Refill());
            Assert.True(p.Purchase(q,"centre","flight"));
            Assert.AreEqual(p.Balance,SpaceProgram.Open(root,1,Revision).Balance);
        }

        [Test] public void SlotScopeAndBackupAreIndependent()
        {
            Assert.Null(SpaceProgram.Open(root,2,Revision));
            var a=Start();var b=Start(2);
            Assert.AreNotEqual(a.Scope("ship"),b.Scope("ship"));
            Assert.True(a.Fund.Archive.Receive(Reading(),false));
            Assert.AreEqual(0,b.Fund.Archive.Items.Count);
            Assert.AreEqual(SpaceProgram.Seed,b.Balance);
            Assert.True(a.Save("port","rocket"));
            Assert.True(a.Save("later","ship"));
            string path=Path.Combine(root,"Program-1","program.json");
            StringAssert.Contains("rocket",File.ReadAllText(path+".bak"));
            Assert.Throws<IOException>(()=>Start());
            Assert.Throws<InvalidDataException>(()=>SpaceProgram.Open(root,1,"other"));
            File.AppendAllText(path,"x");
            Assert.Throws<InvalidDataException>(()=>SpaceProgram.Open(root,1,Revision));
            Assert.True(b.Save("healthy",null));
            Assert.AreEqual("healthy",SpaceProgram.Open(root,2,Revision).Centre);
        }

        [Test] public void EarlierWriterCannotReplaceNewerProgress()
        {
            var p=Start();
            var old=SpaceProgram.Open(root,1,Revision);
            Assert.True(p.Purchase(new LaunchQuote(Ship()),"centre","flight"));
            Assert.False(old.Purchase(new LaunchQuote(Ship()),"centre","flight"));
            Assert.Zero(old.Expenses);
            Assert.Null(old.Centre);
            Assert.AreEqual(p.Expenses,SpaceProgram.Open(root,1,Revision).Expenses);
        }

        [Test] public void LockedSlotFailsBeforeDebitAndInterruptedTempCanBeReplaced()
        {
            var p=Start();
            Assert.True(p.Save("hangar",null));
            var ship=new LaunchQuote(Ship());
            string file=Path.Combine(root,"Program-1","program.json");
            File.WriteAllText(file+".tmp","unfinished");
            using(var held=File.Open(file+".lock",FileMode.Open,FileAccess.Write,FileShare.None))
            {
                Assert.False(p.Purchase(ship,"launch","flight"));
                Assert.AreEqual(0,p.Expenses);
                Assert.AreEqual("hangar",SpaceProgram.Open(root,1,Revision).Centre);
                Assert.AreEqual("unfinished",File.ReadAllText(file+".tmp"));
            }
            Assert.True(p.Purchase(ship,"launch","flight"));
            var after=SpaceProgram.Open(root,1,Revision);
            Assert.AreEqual("flight",after.Probe);
            Assert.AreEqual(ship.Total,after.Expenses);
            Assert.False(File.Exists(file+".tmp"));
        }

        [Test] public void MissingFundedJournalBlocksFurtherSpending()
        {
            var p=Start();
            Assert.True(p.Fund.Archive.Receive(Reading(),false));
            Assert.True(p.Save("centre",null));
            File.Move(p.ArchivePath,p.ArchivePath+".held");
            var loaded=SpaceProgram.Open(root,1,Revision);
            Assert.False(loaded.Ready);
            Assert.False(loaded.Save("other",null));
            Assert.False(loaded.Purchase(new LaunchQuote(Ship()),"centre","flight"));
            Assert.AreEqual("centre",loaded.Centre);
        }

        [TestCase("")][TestCase("   ")][TestCase("<b>test")][TestCase("a\nb")][TestCase("1234567890123456789012345")]
        public void InvalidNameDoesNotCreateSlot(string name)
        {
            Assert.Throws<ArgumentException>(()=>SpaceProgram.Create(root,1,name,Revision));
            Assert.IsNull(SpaceProgram.Open(root,1,Revision));
        }
    }
}

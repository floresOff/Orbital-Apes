using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class ProgrammeBalanceTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        string Account=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-funding-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        [TestCase(StartFunding.Small,12000)]
        [TestCase(StartFunding.Standard,30000)]
        [TestCase(StartFunding.Large,50000)]
        public void InitialCapitalIsTheFirstReceiptAndCannotBuyDiscovery(StartFunding grant,int amount)
        {
            var c=SpaceProgram.Create(root,1,"Полёт",Revision,grant);
            Assert.AreEqual(amount,c.Balance);
            Assert.AreEqual(amount,c.InitialGrant);
            Assert.AreEqual(amount,c.Payment(0).amount);
            Assert.AreEqual(4,c.Technology.Available);
            Assert.AreEqual(0,c.Shortfall);
            Assert.False(c.Refill());
            Assert.AreEqual(amount-SpaceProgram.Reserve,c.ConstructionBudget);
            Assert.True(c.Recruit(4));
            var copy=Read();
            Assert.AreEqual(amount,copy.Receipts);
            Assert.AreEqual(amount-CrewRoster.HiringCost,copy.Balance);
            Assert.AreEqual(4,copy.Technology.Available);
            Assert.AreEqual(2,copy.Payments);
        }

        [Test] public void InvalidGrantLeavesSlotFreeAndChangingItLaterBreaksReconciliation()
        {
            Assert.Throws<ArgumentOutOfRangeException>(()=>SpaceProgram.Create(root,1,"Венец",Revision,(StartFunding)17));
            Assert.IsNull(Read());
            SpaceProgram.Create(root,1,"Рассвет",Revision,StartFunding.Large);
            string json=File.ReadAllText(Account).Substring(65),forged=json.Replace("\"funding\":2","\"funding\":1");
            Assert.AreNotEqual(json,forged);
            File.WriteAllText(Account,CelestialSystem.Hash(forged)+" "+forged);
            Assert.Throws<InvalidDataException>(()=>Read());
        }

        [Test] public void MigratingAPaidPilotFlightRetainsOnlyPreviouslyEarnedDesigns()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Account));
            string old=File.ReadAllText("Assets/OrbitalApes/Tests/EditMode/CareerV8.txt").TrimEnd('\r','\n');
            File.WriteAllText(Account,old);
            var c=Read();
            Assert.AreEqual(old,File.ReadAllText(Account));
            Assert.True(c.Ready);
            Assert.AreEqual(31198,c.Balance);
            Assert.AreEqual(SpaceProgram.Seed,c.InitialGrant);
            Assert.AreEqual(16,c.Technology.Available);
            Assert.IsFalse(c.InheritedCatalogue);
            Assert.AreEqual(4,c.Assigned.Id);
            Assert.AreEqual(1,c.Assigned.Returns);
            Assert.True(c.Technology.Project(K.Thermometer).Inherited);
            Assert.AreEqual(1,c.Technology.Nodes.Count(n=>n.Inherited));
            Assert.False(c.Technology.Known(K.PowerBank));
            Assert.False(c.Technology.Known(K.MotorL));
            Assert.True(c.Save("port",null));
            Assert.AreEqual(old,File.ReadAllText(Account+".bak"));
            var copy=Read();
            Assert.AreEqual(c.Technology.Parts,copy.Technology.Parts);
            Assert.AreEqual(c.Payments,copy.Payments);
            Assert.AreEqual(4,copy.Current.pilot);
            Assert.IsFalse(copy.Refill());
        }
    }
}

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class CareerBackupTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        string Slot=>Path.Combine(root,"Program-1");
        string Account=>Path.Combine(Slot,"program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        SpaceProgram.PreviousGeneration Preview()=>SpaceProgram.Previous(root,1,Revision);
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-repair-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        SpaceProgram Initial(string dir=null)
        {
            var c=SpaceProgram.Create(dir??root,1,"Аврора",Revision,StartFunding.Small);
            Assert.True(c.Save("port",null));
            return c;
        }

        static ScienceReading Point()=>new()
        {
            flight=Guid.NewGuid().ToString("N"),id=Guid.NewGuid().ToString("N"),kind=K.Gravimeter,
            revision=Revision,body="elyria",mode=SiteMode.Flight,latitude=2,longitude=5,value=2,altitude=400000
        };

        [Test] public void RecoveryQuarantinesTheExactTornFileAndDoesNotReplayScience()
        {
            var c=Initial();
            var prior=Read();
            var observation=Point();
            Assert.True(c.Fund.Archive.Receive(observation,false));
            Assert.True(c.Save("pad","probe"));
            var log=File.ReadAllBytes(c.ArchivePath);
            var expected=c.Balance;
            byte[] damage={0x80,0xc0,0x81};
            File.WriteAllBytes(Account,damage);
            var preview=Preview();
            Assert.AreEqual(c.Name,preview.Name);
            Assert.AreEqual(expected,preview.Balance);
            Assert.AreEqual(1,preview.Sequence);
            Assert.AreEqual(1,preview.Observations);
            Assert.False(preview.Missing);
            CollectionAssert.AreEqual(damage,File.ReadAllBytes(Account));
            Assert.True(preview.Restore());
            Assert.False(preview.Restore());
            Assert.IsNull(Preview());
            Assert.False(prior.Save("before crash",null));
            var p=Read();
            Assert.AreEqual(expected,p.Balance);
            Assert.AreEqual("port",p.Centre);
            Assert.Null(p.Probe);
            Assert.AreEqual(2,p.Payments);
            Assert.AreEqual(AccountKind.Science,p.Payment(1).kind);
            CollectionAssert.AreEqual(damage,File.ReadAllBytes(Directory.GetFiles(Slot,"*.damaged.*").Single()));
            Assert.True(p.Save("port again",null));
            Assert.AreEqual(expected,Read().Balance);
            Assert.AreEqual(2,Read().Payments);
            CollectionAssert.AreEqual(log,File.ReadAllBytes(c.ArchivePath));
        }

        [Test] public void NoRestoreWithoutTheRightAccountRevisionAndArchive()
        {
            var c=Initial();
            Assert.IsNull(Preview());
            Assert.True(c.Fund.Archive.Receive(Point(),false));
            Assert.True(c.Save("invoice",null) && c.Save("air",null));
            string archive=c.ArchivePath;
            File.AppendAllText(Account,"x");
            Assert.IsNull(SpaceProgram.Previous(root,1,"other"));
            Assert.IsNotNull(Preview());
            File.Move(archive,archive+".missing");
            Assert.IsNull(Preview());
            File.Move(archive+".missing",archive);
            var other=Path.Combine(root,"other");
            Initial(other);
            File.Copy(Path.Combine(other,"Program-1","program.json.bak"),Account+".bak",true);
            Assert.IsNull(Preview());
            File.WriteAllText(Account+".bak","bad backup");
            Assert.IsNull(Preview());
            Assert.IsNotEmpty(File.ReadAllText(Account));
        }

        [Test] public void ConfirmationCannotOverwriteAConcurrentRepairOrAChangedSlot()
        {
            Initial();
            string good=File.ReadAllText(Account);
            File.WriteAllText(Account,"damaged");
            var p=Preview();
            using(var writer=File.Open(Account+".lock",FileMode.Open,FileAccess.Write,FileShare.None))
                Assert.False(p.Restore());
            File.WriteAllText(Account,"someone else");
            Assert.False(p.Restore());
            Assert.AreEqual("someone else",File.ReadAllText(Account));
            File.WriteAllText(Account,good);
            Assert.IsNull(Preview());
            Assert.False(p.Restore());
            string future=good.Substring(65).Replace("\"format\":"+SpaceProgram.Format,"\"format\":5678");
            Assert.AreNotEqual(good.Substring(65),future);
            File.WriteAllText(Account,CelestialSystem.Hash(future)+" "+future);
            Assert.IsNull(Preview());
            Assert.Throws<InvalidDataException>(()=>Read());
            File.Move(Account,Account+".held");
            Assert.True(Preview().Missing);
            Assert.True(Preview().Restore());
            Assert.True(Read().Ready);
            Assert.AreEqual(12000,Read().Balance);
        }
    }
}

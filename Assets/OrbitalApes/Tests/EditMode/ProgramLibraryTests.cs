using System;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class ProgramLibraryTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        string Account=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-library-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        static VehicleWorkshop Rocket()
        {
            var w=new VehicleWorkshop();
            w.Add(K.Cabin);
            w.Add(K.TankS);
            w.Add(K.MotorS);
            return w;
        }

        [Test] public void OldPreferencesAreStagedOnceAndTravelWithTheAccount()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Account));
            string old=File.ReadAllText("Assets/OrbitalApes/Tests/EditMode/CareerV8.txt").TrimEnd('\r','\n');
            File.WriteAllText(Account,old);
            var p=Read();
            int requested=0;
            var w=Rocket();
            var design=w.Drawing.Encode();
            var part=w.CaptureBranch().Encode();
            p.ImportDesigns((i,branch)=>
            {
                requested++;
                return i==4?new ProgramDesign(branch?part:design,"Крылья"):default;
            });
            Assert.AreEqual(10,requested);
            Assert.AreEqual(old,File.ReadAllText(Account));
            Assert.AreEqual(design,p.Design(4).Data);
            Assert.AreEqual(part,p.Design(4,true).Data);
            Assert.IsFalse(p.Design(0).Present);
            Assert.True(p.Save("порт",null));
            var copy=Read();
            copy.ImportDesigns((_,_)=>throw new InvalidOperationException());
            Assert.AreEqual("Крылья",copy.Design(4).Title);
            Assert.AreEqual(design,copy.Design(4).Data);
            Assert.AreEqual(part,copy.Design(4,true).Data);
            Assert.AreEqual(p.Balance,copy.Balance);
            var second=SpaceProgram.Create(root,2,"Облако",Revision);
            second.ImportDesigns((_,_)=>throw new InvalidOperationException());
            Assert.False(second.Design(4).Present);
            Assert.False(second.Design(4,true).Present);
            Assert.AreNotEqual(p.Scope("file"),second.Scope("file"));
        }

        [Test] public void OneBadOrStaleDrawingCannotOverwriteTheOtherVersions()
        {
            var p=SpaceProgram.Create(root,1,"Крыло",Revision);
            var w=Rocket();
            var branch=w.CaptureBranch().Encode();
            var body=w.Drawing.Encode();
            var old=Read();
            Assert.True(p.SaveDesign(1,"Носитель",body));
            Assert.True(p.SaveDesign(1,"Сопло",branch,true));
            Assert.False(old.SaveDesign(1,"Чужой",branch));
            Assert.IsFalse(old.Design(1).Present);
            Assert.IsFalse(p.SaveDesign(-1,"1",branch));
            Assert.IsFalse(p.SaveDesign(5,"2",body));
            Assert.Throws<ArgumentOutOfRangeException>(()=>p.Design(5));
            Assert.False(p.SaveDesign(1,"",body));
            Assert.False(p.SaveDesign(1,"Лишний",new VehicleDrawing().Encode(),true));
            Assert.False(p.SaveDesign(1,"Сломан","{}"));
            Assert.False(p.SaveDesign(1,"Без деталей","{\"version\":1}"));
            Assert.False(p.SaveDesign(1,"Нет списка","{\"version\":1,\"parts\":null}"));
            Assert.False(p.SaveDesign(1,"Без версии","{\"parts\":[]}"));
            Assert.IsEmpty(VehicleDrawing.Decode(new VehicleDrawing().Encode()).parts);
            Assert.AreEqual(body,p.Design(1).Data);
            Assert.AreEqual(branch,p.Design(1,true).Data);
            var newer=Read();
            Assert.True(newer.SaveDesign(1,"Новое имя",body));
            Assert.False(p.SaveDesign(1,"Носитель",body));
            Assert.True(newer.SaveDesign(1,"Новое имя",body));
            Assert.AreEqual(3,Read().Sequence);
            Assert.AreEqual("Новое имя",Read().Design(1).Title);
            Assert.AreEqual("Сопло",Read().Design(1,true).Title);
            Assert.Zero(Read().Expenses);
        }
    }
}

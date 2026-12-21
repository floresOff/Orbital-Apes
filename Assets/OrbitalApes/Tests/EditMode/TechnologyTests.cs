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
    public sealed class TechnologyTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        const string Fixture="Assets/OrbitalApes/Tests/EditMode/CareerV6.txt";
        string root;
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-tree-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        // Real pre-tree receipt. Run the existing full-stock contracts, billing
        // and site tests on an imported programme, not an unrestricted test flag.
        internal static SpaceProgram OpenSix(string directory)
        {
            var slot=Directory.CreateDirectory(Path.Combine(directory,"Program-1"));
            File.WriteAllText(Path.Combine(slot.FullName,"program.json"),File.ReadAllText(Fixture).TrimEnd('\r','\n'));
            var a=SpaceProgram.Open(directory,1,Revision);
            Assert.True(a.InheritedCatalogue && a.Ready);
            return a;
        }

        SpaceProgram Start()=>SpaceProgram.Create(root,1,"Кора",Revision);
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        static VehicleWorkshop Rocket()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.TankS);w.Add(K.MotorS);
            return w;
        }

        [Test] public void EveryDesignIsReachableAndUniquelyMapped()
        {
            var a=Start();
            var tree=a.Technology;
            Assert.AreSame(tree,a.Technology);
            Assert.False(a.InheritedCatalogue);
            Assert.AreEqual(31,tree.Nodes.Count);
            Assert.AreEqual(4,tree.Available);
            Assert.AreEqual(6,TechnologyTree.Branches.Count);
            CollectionAssert.AreEquivalent(new[]{K.Cabin,K.Chute,K.MotorS,K.TankS},
                PartSpec.All.Where(k=>tree.Known(k.Kind)).Select(k=>k.Kind));
            CollectionAssert.AreEquivalent(PartSpec.All.Select(s=>s.Kind),
                tree.Nodes.SelectMany(n=>n.Parts));
            Assert.AreEqual(tree.Nodes.Count,tree.Nodes.Select(n=>n.Title).Distinct().Count());
            Assert.Greater(tree.Nodes.Count(n=>n.Alternative!=null),5);
            foreach(var n in tree.Nodes.Skip(1))
            {
                Assert.Less(n.Parent.Index,n.Index);
                if(n.Alternative!=null)
                {
                    Assert.Less(n.Alternative.Index,n.Index);
                    Assert.AreNotEqual(n.Branch,n.Alternative.Branch);
                }
                Assert.False(n.Known);
                Assert.IsNotEmpty(n.Routes);
                Assert.True(n.Routes.All(r=>!string.IsNullOrEmpty(r.Task) && !r.Met));
                Assert.True(tree.Step(n).Accessible);
                foreach(var k in n.Parts)Assert.AreSame(n,tree.Project(k));
            }
            Assert.False(tree.Known((K)255));
            Assert.False(a.Accept("baro",1) || a.Accept("cut",1));
            Assert.AreEqual(4,Read().Technology.Available);
            Assert.IsFalse(a.Technology.Known(K.DeepDish));
            Assert.True(a.Upgrade(GroundService.Production));
            Assert.IsFalse(Read().EquipmentAvailable(K.DeepDish));
            Assert.AreEqual(4,a.Technology.Available);
        }

        [Test] public void UnknownPartsBlockImportedRocketsButDoNotTaxTheBench()
        {
            var a=Start();
            var w=Rocket();
            int tank=w.Drawing.parts.Single(p=>p.kind==K.TankS).id;
            w.Selected=tank;
            int id=w.Add(K.Barometer,Mount.Side);
            var incoming=VehicleDrawing.Decode(w.Drawing.Encode());
            var bill=new LaunchQuote(incoming);
            Assert.AreEqual("Телеметрия",a.Technology.Missing(bill).Title);
            Assert.False(a.Purchase(bill,"port","ship"));
            Assert.Zero(a.Launches);
            Assert.AreEqual(SpaceProgram.Seed,Read().Balance);
            w.Selected=id;w.Park(new Vector3(30,2,0));
            var clear=new LaunchQuote(w.Drawing);
            Assert.IsNull(a.Technology.Missing(clear));
            Assert.False(clear.Contains(K.Barometer));
            Assert.True(a.Purchase(clear,"port","ship"));
            Assert.AreEqual(4,Read().Technology.Available);
            Assert.IsFalse(a.Purchase(bill,"new","ship"));
        }

        [Test] public void PaidFlightAndSafeReturnOpenDifferentBranchesWithoutSigningAnything()
        {
            var a=Start();
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot Date(int t)=>CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t));
            var w=Rocket();
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:VehiclePlan.Compile(w.Drawing));
            string ticket=Guid.NewGuid().ToString("N");
            Assert.True(a.Purchase(new LaunchQuote(w.Drawing),"port","ship","Прыжок",ticket));
            var o=sim.Orders;o.Ignition=true;
            sim.Command(Date(0),o);
            Assert.True(sim.Advance(Date(1),1800));
            a.Review(ticket,sim,false,1);
            Assert.AreEqual(4,a.Technology.Available);
            Assert.True(sim.Advance(Date(6),1800));
            a.Review("other",sim,false,6);
            Assert.AreEqual(4,a.Technology.Available);
            Assert.True(a.Review(ticket,sim,false,6));
            Assert.AreEqual(10,a.Technology.Available);
            Assert.True(a.Technology.Known(K.Decoupler) && a.Technology.Known(K.FlightComputer));
            Assert.True(a.Notices.Any(c=>c.id=="baro"));
            Assert.False(a.Technology.Known(K.Shield));
            Assert.True(sim.Stage(Date(6),true));
            for(int t=7;t<=140 && !sim.Recovery.Success;t++)Assert.True(sim.Advance(Date(t),128));
            Assert.True(sim.Recovery.Success);
            Assert.True(a.Review(ticket,sim,false,sim.State.Instant.Seconds));
            Assert.True(a.Technology.Known(K.Shield) && a.Technology.Known(K.LandingLeg));
            Assert.AreEqual(14,a.Technology.Available);
            Assert.False(a.Technology.Known(K.Thermometer));
            Assert.False(a.Technology.Known(K.MotorL));
            Assert.AreEqual(a.Technology.Parts,Read().Technology.Parts);
            Assert.Zero(a.ActiveContracts);
            Assert.Zero(a.Fund.Archive.Points);
        }

        [Test] public void ReceiptStudyAndLabConclusionUseTheSameHistoryInAnyOrder()
        {
            var a=Start();
            var archive=a.Fund.Archive;
            string flight=Guid.NewGuid().ToString("N");
            var before=a.Technology;
            ScienceReading Add(double h,double density)
            {
                var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
                var snap=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(1));
                var el=snap["elyria"];
                var pos=math.mul(el.Rotation.Axes,new double3(el.Body.Radius+h,0,0));
                var site=new ScienceSite(snap,system.Index("elyria"),
                    new Cartesian(pos,math.cross(el.Rotation.Spin,pos)),double3x3.identity,SiteMode.Flight);
                var r=ScienceReading.Measure(K.Densimeter,site,default);
                r.id=Guid.NewGuid().ToString("N");r.flight=flight;
                Assert.AreEqual(density,r.value,.08);
                Assert.True(archive.Receive(r,false));
                return r;
            }
            var high=Add(3100,.91);
            Assert.AreNotSame(before,a.Technology);
            Assert.True(a.Technology.Known(K.SolarTile));
            Assert.False(a.Technology.Known(K.Radiometer));
            var low=Add(10,1.22);
            Assert.True(archive.Study(low.id) && archive.Study(high.id));
            var now=a.Technology;
            Assert.True(now.Known(K.Radiometer));
            Assert.False(now.Known(K.Decoupler));
            Assert.True(now.Known(K.Thermometer));
            var plates=now.Project(K.MotorL);
            var topic=plates.Routes.Single(r=>r.Source!=null).Source;
            Assert.AreEqual(Inquiry.Uniform,topic.Kind);
            Assert.True(topic.Ready);
            Assert.False(now.Known(K.ImpactProbe));
            int score=archive.Points;
            Assert.True(archive.Test(topic.Id));
            Assert.AreEqual(Verdict.Refuted,topic.Result);
            Assert.True(a.Technology.Known(K.ImpactProbe));
            Assert.False(a.Technology.Known(K.MotorL));
            Assert.True(a.Technology.Project(K.MotorL).Routes.Any(r=>r.Met));
            Assert.GreaterOrEqual(archive.Points,score);
            Assert.AreEqual(a.Technology.Parts,Read().Technology.Parts);
            Assert.AreEqual(4,SpaceProgram.Create(root,2,"Ветка",Revision).Technology.Available);
        }

        [Test] public void SixKeepsTheEntireStockButNeverGrantsUpgrades()
        {
            var a=OpenSix(root);
            string file=Path.Combine(root,"Program-1","program.json");
            var initial=File.ReadAllText(Fixture).TrimEnd('\r','\n');
            Assert.AreEqual(initial,File.ReadAllText(file));
            Assert.True(PartSpec.All.All(p=>a.Technology.Known(p.Kind)));
            Assert.False(a.EquipmentAvailable(K.Observatory));
            Assert.AreEqual(Kit.None,a.Certified);
            Assert.True(a.Save("port","ship"));
            Assert.AreEqual(initial,File.ReadAllText(file+".bak"));
            Assert.AreEqual(a.Technology.Parts,Read().Technology.Parts);
            Assert.True(Read().InheritedCatalogue);
        }
    }
}

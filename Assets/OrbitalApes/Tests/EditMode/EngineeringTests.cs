using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;
using G=OrbitalApes.Celestial.GroundService;

namespace OrbitalApes.Tests
{
    public sealed class EngineeringTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        SpaceProgram p;
        ResearchArchive A=>p.Fund.Archive;
        CelestialSystem system;
        string root;
        string FileName=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        readonly string mission=Guid.NewGuid().ToString("N");

        [SetUp] public void Setup()
        {
            root=Path.Combine(Path.GetTempPath(),"OA-engineering-"+Guid.NewGuid().ToString("N"));
            p=SpaceProgram.Create(root,1,"Квант",Revision);
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        }

        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        ScienceSite Site(int step,bool day=true,string world="elyria")
        {
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(10L*step));
            var body=date[world];
            var up=math.normalize(date["aurelis"].Position-body.Position)*(day?1:-1);
            var r=up*(body.Body.Radius+100+2000*step);
            return new ScienceSite(date,system.Index(world),
                new Cartesian(r,math.cross(body.Rotation.Spin,r)+up*240),double3x3.identity,
                SiteMode.Flight,new ThermalState(step==3?520:300,290),step==2?1050000:220000);
        }

        ScienceReading Report(K kind,int step=0,bool day=true,string world="elyria",bool study=true)
        {
            var data=ScienceReading.Measure(kind,Site(step,day,world),default);
            data.flight=mission;data.id=Guid.NewGuid().ToString("N");
            Assert.True(A.Receive(data,false));
            if(study)Assert.True(A.Study(data.id));
            return data;
        }

        Discovery Resolve(Q q)
        {
            var node=A.Graph.Programs.Single(d=>d.Kind==q);
            Assert.True(A.Test(node.Id),node.Progress);
            return node;
        }
        BenchTrial Run(Kit id=Kit.Recorder,int load=1)=>BenchTrial.Run(A.Graph,id,load);

        static VehicleWorkshop Computer(bool option=false)
        {
            var w=new VehicleWorkshop();
            int id=w.Add(K.FlightComputer);
            if(option)Assert.True(w.FitOption(true));
            w.Add(K.Densimeter,Mount.Side);
            w.Selected=id;w.Add(K.TankS);w.Add(K.MotorS);
            return w;
        }

        [Test] public void OnlyTestedEvidenceCanFundEngineeringAndAnOverloadedRigCannotPass()
        {
            Assert.Null(Run());
            Assert.False(p.Certify(null));
            Report(K.Densimeter);var b=Report(K.Densimeter,2,study:false);
            Assert.Null(Run());
            Assert.True(A.Study(b.id));
            Assert.Null(Run());
            Assert.AreEqual(Verdict.Refuted,Resolve(Q.Uniform).Result);
            long balance=p.Balance;
            int samples=A.Items.Count,points=A.Points;
            var over=Run(load:2);
            Assert.False(over.Passed);
            Assert.False(p.Certify(over));
            Assert.AreEqual(balance,p.Balance);
            var bench=Run();
            Assert.True(bench.Passed);
            Assert.AreEqual(72,bench.Fitted);Assert.AreEqual(24,bench.Stock);
            var other=SpaceProgram.Create(root,2,"Маяк",Revision);
            Assert.False(other.Certify(bench));
            Assert.True(p.Certify(bench));
            Assert.False(p.Certify(bench));
            Assert.AreEqual(balance-bench.Part.TestCost,p.Balance);
            Assert.AreEqual(samples,A.Items.Count);Assert.AreEqual(points,A.Points);
            Assert.AreEqual(-bench.Part.TestCost,p.Sum(AccountKind.Trial));
            p=Read();
            Assert.True(p.Ready && p.Qualified(Kit.Recorder));
            Assert.AreEqual(b.id,Run().Source.WitnessB.id);
            Assert.False(other.Qualified(Kit.Recorder));
        }

        [Test] public void AnIndependentGravitySeriesQualifiesTheSameComputerOnlyOnce()
        {
            Report(K.Gravimeter);Report(K.Gravimeter,18);
            string proof=Resolve(Q.Gravity).Id;
            Assert.True(p.Certify(Run()));
            Report(K.Densimeter);Report(K.Densimeter,3);Resolve(Q.Density);
            p=Read();
            Assert.True(p.Ready);
            Assert.AreEqual(proof,Run().Source.Id);
            Assert.False(p.Certify(Run()));
        }

        [Test] public void NoPaperLaunchWithAnUnqualifiedBlueprintOrAnUnpaidTest()
        {
            var ready=Computer(true);
            var quote=new LaunchQuote(ready.Drawing);
            Assert.Greater(quote.Total,new LaunchQuote(Computer().Drawing).Total);
            Assert.AreEqual(Kit.Recorder,p.Missing(quote));
            Assert.False(p.Purchase(quote,"centre","flight"));
            Assert.IsTrue(p.Upgrade(G.Assembly));
            Assert.IsTrue(p.Upgrade(G.Pad));
            Assert.IsTrue(p.Upgrade(G.Production));
            Report(K.Densimeter);Report(K.Densimeter,3);Resolve(Q.Density);
            Assert.True(p.Purchase(new LaunchQuote(Computer().Drawing),"stock","flight"));
            Assert.Less(p.ConstructionBudget,Run().Part.TestCost);
            Assert.False(p.Certify(Run()));
            Assert.AreEqual(Kit.None,Read().Certified);
            Assert.AreEqual(1,Read().Launches);
        }

        [TestCase(false,24)] [TestCase(true,96)]
        public void ActualAcquisitionSaturatesTheSelectedStoreAndSurvivesResume(bool upgraded,int expected)
        {
            var source=Computer(upgraded).Drawing;
            var plan=VehiclePlan.Prepare(source);
            var stage=plan.Stages[0];
            var manifest=new ScienceManifest(source,plan,0,500,0);
            Assert.AreEqual(expected,manifest.Slots);
            var lab=new SciencePayload(A,Site(0).FixedUp,null,Site(0),stage);
            for(int i=0;i<expected;i++)
                Assert.True(lab.Capture(K.Densimeter),lab.Message+" "+i);
            Assert.False(lab.Capture(K.Densimeter));
            Assert.AreEqual(expected*Experiment.For(K.Densimeter).Joules,lab.Bus.Capacity-lab.Bus.Charge,1e-5);
            var after=new SciencePayload(A,Site(0).FixedUp,null,Site(0),stage,saved:lab.Save());
            Assert.AreEqual(expected,after.Records.Count);
            Assert.AreEqual(lab.Bus.Charge,after.Bus.Charge,1e-7);
            Assert.Null(after.Carrier(K.Densimeter));
            if(upgraded)Assert.Throws<InvalidDataException>(()=>new SciencePayload(A,Site(0).FixedUp,null,
                Site(0),VehiclePlan.Prepare(Computer().Drawing).Stages[0],saved:lab.Save()));
        }

        [Test] public void FluxUsesOccultationAcrossTheSameWorldAndOnlyStudiedData()
        {
            var a=Report(K.Radiometer);
            Assert.Greater(a.third,90);
            Report(K.Radiometer,day:false,world:"rubis");
            Assert.False(A.Graph.Programs.Any(q=>q.Ready));
            var b=Report(K.Radiometer,day:false,study:false);
            Assert.Less(b.third,10);
            Assert.False(A.Graph.Programs.Any(q=>q.Ready));
            Assert.True(A.Study(b.id));
            var node=A.Graph.Programs.Single(q=>q.Ready);
            Assert.AreEqual(Q.Sunlight,node.Kind);
            Assert.True(A.Test(node.Id));
            var normal=Run(Kit.Buffer);
            Assert.True(normal.Passed);
            Assert.AreEqual(20,normal.Fitted,1e-5);
            Assert.AreEqual(0,normal.Stock,1e-5);
            Assert.False(Run(Kit.Buffer,2).Passed);
            Assert.True(p.Certify(normal));
            var w=Computer();w.Selected=w.Drawing.parts.First(q=>q.kind==K.TankS).id;
            w.Add(K.SolarStrip,Mount.Side);
            Assert.True(w.FitOption(true));
            var invoice=new LaunchQuote(w.Drawing);
            Assert.AreEqual(G.Production,p.Needs(invoice));
            Assert.False(p.Purchase(invoice,"bay","probe"));
            Assert.True(p.Upgrade(G.Production));
            Assert.True(p.Purchase(invoice,"bay","probe"));
            p=Read();
            Assert.True(p.Ready && p.Qualified(Kit.Buffer));
            Assert.AreEqual(a.id,Run(Kit.Buffer).Source.WitnessB.id);
            Assert.AreEqual(b.id,Run(Kit.Buffer).Source.WitnessA.id);
        }

        [Test] public void PowerAssemblyStoresOnlyAttachedEnergyAndForecastIncludesTheSmallerArea()
        {
            var w=Computer();
            w.Selected=w.Drawing.parts.Single(q=>q.kind==K.TankS).id;
            w.Add(K.SolarStrip,Mount.Side,2);
            string before=w.Drawing.Encode();
            Assert.True(w.FitOption(true));
            Assert.AreEqual(2,w.Drawing.parts.Count(q=>q.upgraded));
            var d=VehicleDrawing.Decode(w.Drawing.Encode());
            var plan=VehiclePlan.Prepare(d);
            var manifest=new ScienceManifest(d,plan,0,1000,0);
            var lab=new SciencePayload(A,Site(0).FixedUp,null,Site(0),plan.Stages[0]);
            Assert.AreEqual(168,manifest.BatteryWh,1e-8);
            Assert.AreEqual(168*3600,lab.Bus.Capacity,1e-7);
            Assert.AreEqual(2*.98*.26*1000,manifest.PeakWatts,1e-7);
            var saved=new SciencePayload(A,Site(0).FixedUp,null,Site(0),plan.Stages[0],saved:lab.Save());
            Assert.AreEqual(lab.Bus.Capacity,saved.Bus.Charge);
            w.History(false);Assert.AreEqual(before,w.Drawing.Encode());
        }

        [Test] public void PairedReadingsAtSubsonicSpeedExplainWhyTheHeatTestIsUnavailable()
        {
            for(int i=0;i<4;i++)
            {
                var site=Site(i);
                var cool=new ScienceSite(site.Frame,site.Primary,site.Local,site.Attitude,SiteMode.Flight,ThermalState.Initial);
                foreach(var k in new[]{K.ImpactProbe,K.Pyrometer})
                {
                    var r=ScienceReading.Measure(k,cool,default);
                    r.flight=mission;r.id=Guid.NewGuid().ToString("N");
                    Assert.True(A.Receive(r,false) && A.Study(r.id));
                }
            }
            var question=A.Graph.Programs.Single(d=>d.Kind==Q.MaxLoads);
            Assert.False(question.Ready);
            StringAssert.Contains("нет нагрева",question.Progress);
            Assert.Null(Run(Kit.Composite));
        }

        [Test] public void PeakFollowupUsesHeatModelAndChangesFlightMassAndShieldOnlyWhenFitted()
        {
            for(int i=0;i<4;i++){Report(K.ImpactProbe,i);Report(K.Pyrometer,i);}
            Resolve(Q.MaxLoads);
            Assert.Null(Run(Kit.Composite));
            Resolve(Q.ThermalLag);
            var hot=Run(Kit.Composite);
            Assert.True(hot.Passed,hot.Fitted.ToString());
            Assert.Greater(hot.Fitted,hot.Stock);
            Assert.False(Run(Kit.Composite,2).Passed);
            Assert.True(p.Certify(hot));
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;int shield=w.Add(K.Shield);
            w.Add(K.TankS);w.Add(K.MotorS);
            var baseline=VehiclePlan.Compile(w.Drawing);
            double mass=w.Drawing.InitialMass;
            w.Selected=shield;Assert.True(w.FitOption(true));
            var newPlan=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(18,baseline.Ablator);Assert.AreEqual(30,newPlan.Ablator);
            Assert.AreEqual(12,w.Drawing.InitialMass-mass,1e-8);
            Assert.True(VehicleDrawing.Decode(newPlan.Blueprint).Find(shield).upgraded);
        }

        [Test] public void BranchCopiesKeepEngineeringButParkedOptionsAreNeverBilled()
        {
            var w=Computer(true);
            w.Selected=w.Drawing.LaunchRoot;
            var part=w.CaptureBranch();
            var another=Computer();
            var stock=new LaunchQuote(another.Drawing);
            another.PlaceBranch(part,Mount.Free,1,0,Vector3.right*12,0);
            var d=another.Drawing;
            Assert.AreEqual(1,d.parts.Count(q=>q.upgraded));
            var invoice=new LaunchQuote(d);
            Assert.AreEqual(Kit.None,invoice.Kits);
            Assert.AreEqual(stock.Total,invoice.Total);
            d.parts.First(q=>q.kind==K.TankS).upgraded=true;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(d.Encode()));
        }

        [Test] public void VersionFiveKeepsItsDraftAndCertificatesNeedTheOriginalWitnesses()
        {
            Assert.True(p.Save("drawing",""));
            string json=File.ReadAllText(FileName).Substring(65)
                .Replace("\"format\":"+SpaceProgram.Format,"\"format\":5").Replace("\"kits\":0,","").Replace(",\"assigned\":1,\"naming\":1,\"crewSince\":0","");
            File.WriteAllText(FileName,CelestialSystem.Hash(json)+" "+json);
            p=Read();
            Assert.AreEqual("drawing",p.Centre);
            Assert.AreEqual(Kit.None,p.Certified);
            Report(K.Densimeter);var b=Report(K.Densimeter,3);Resolve(Q.Density);
            Assert.True(p.Certify(Run()));
            Assert.True(Read().Ready);
            json=File.ReadAllText(FileName).Substring(65);
            string altered=json.Replace(b.id,Guid.NewGuid().ToString("N"));
            Assert.AreNotEqual(json,altered);
            File.WriteAllText(FileName,CelestialSystem.Hash(altered)+" "+altered);
            var missing=Read();
            Assert.False(missing.Ready);
            Assert.False(missing.Save("wrong",""));
        }
    }
}

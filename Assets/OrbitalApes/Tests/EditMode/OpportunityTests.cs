using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using OrbitalApes.Planets;

namespace OrbitalApes.Tests
{
    public sealed class OpportunityTests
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
            root=Path.Combine(Path.GetTempPath(),"OA-opportunities-"+Guid.NewGuid().ToString("N"));
            p=SpaceProgram.Create(root,1,"Нить",Revision);
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        }

        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        ResearchArchive A=>p.Fund.Archive;
        bool Offers(string id)=>p.Notices.Any(t=>t.id==id);
        string[] List(SpaceProgram agency)=>agency.Notices.Select(t=>JsonUtility.ToJson(t)).ToArray();
        readonly string mission=Guid.NewGuid().ToString("N");

        ScienceReading Report(K kind,double height=0,double longitude=0,bool study=true,
            string flight=null,string world="elyria")
        {
            var date=Date(0);
            var body=date[world];
            var up=new double3(math.sin(math.radians(longitude)),0,-math.cos(math.radians(longitude)));
            var r=math.mul(body.Rotation.Axes,up)*(body.Body.Radius+height);
            var site=new ScienceSite(date,system.Index(world),
                new Cartesian(r,math.cross(body.Rotation.Spin,r)),double3x3.identity,SiteMode.Flight);
            var data=ScienceReading.Measure(kind,site,new Survey(2,1,1,2,6,27,6));
            data.flight=flight??mission;
            data.id=Guid.NewGuid().ToString("N");
            Assert.True(A.Receive(data,false));
            if(study)Assert.True(A.Study(data.id));
            return data;
        }

        [Test] public void ReadingTheBoardDoesNotGrantOrShuffleAnything()
        {
            Assert.False(Offers("orbit") || Offers("node") || Offers("airmass") || Offers("sky/nox"));
            Assert.False(p.Accept("scan/H2/3",0));
            Assert.True(Offers("climb") && !Offers("baro") && Offers("return"));
            Report(K.Barometer,500);
            Assert.True(Offers("baro") && Offers("airmass"));
            Report(K.Densimeter,500);
            Assert.False(Offers("airmass"));
            Assert.AreEqual(1,p.Notices.Count(t=>t.instrument==K.Densimeter && t.Question));
            var a=File.ReadAllText(FileName);
            CollectionAssert.AreEqual(List(p),List(Read()));
            CollectionAssert.AreEqual(List(p),List(p));
            Assert.AreEqual(p.Notices.Count,p.Notices.Select(t=>t.id).Distinct().Count());
            Assert.AreEqual(a,File.ReadAllText(FileName));
            Assert.Zero(p.ContractCount);
            Assert.Zero(p.Earned);
        }

        [Test] public void NegativeResultIsFundedAndASecondSortieIsIndependent()
        {
            var seed=Report(K.Densimeter,100);
            var d=A.Graph.Programs.First(t=>t.Kind==Inquiry.Uniform);
            Assert.True(A.Choose(d.Id));
            var grant=p.Notices.First();
            Assert.AreEqual("review/"+d.Id,grant.id);
            Assert.True(p.Accept(grant.id,1));
            Assert.False(A.Test(d.Id));
            p.Review(null,null,false,2);
            Assert.True(p.Contract(0).Active);
            Report(K.Densimeter,3600);
            p.Review(null,null,false,3);
            Assert.True(p.Contract(0).Active,"Collecting two samples does not decide the hypothesis.");
            Assert.True(A.Test(d.Id));
            Assert.AreEqual(Verdict.Refuted,d.Result);
            Assert.True(p.Review(null,null,false,4));
            Assert.AreEqual(seed.id,p.Contract(0).source);
            Assert.AreEqual(2200,p.Contract(0).Paid);
            Assert.False(Offers(grant.id));
            string other=Guid.NewGuid().ToString("N");
            Report(K.Barometer,4000,flight:other);
            var sample=Report(K.Densimeter,4000,study:false,flight:other);
            Report(K.Densimeter,4400);
            p.Review(null,null,false,5);
            Assert.Zero(p.Sum(AccountKind.Bonus));
            Assert.True(A.Study(sample.id));
            p=Read();
            p.Review(null,null,false,-1);
            Assert.AreEqual(3300,p.Contract(0).Paid);
            Assert.AreEqual(ContractState.WithBonus,p.Contract(0).state);
            Assert.AreEqual(grant.goal,p.Contract(0).terms.goal);
            Assert.False(p.Accept(grant.id,13));
            long balance=p.Balance;
            p=Read();
            Assert.False(p.Review(null,null,false,12345));
            Assert.AreEqual(balance,p.Balance);
        }

        [Test] public void FollowUpChangesWithKnowledgeAndClosedQuestionsNeverReappear()
        {
            Report(K.Densimeter,100);
            Report(K.Densimeter,5100);
            var d=A.Graph.Programs.First(t=>t.Kind==Inquiry.Density);
            Assert.True(A.Choose(d.Id));
            Assert.True(d.Ready);
            Assert.True(p.Accept("review/"+d.Id,0));
            Assert.True(A.Test(d.Id));
            Assert.AreEqual(Verdict.Confirmed,d.Result);
            p.Review(null,null,false,1);
            Assert.True(p.Contract(0).Succeeded);
            var follow=A.Graph.Programs.First(t=>t.Kind==Inquiry.Scale);
            Assert.True(A.Choose(follow.Id));
            Assert.AreEqual(follow.Id,p.Notices[0].question);
            Assert.False(p.Notices.Any(t=>t.question==d.Id));
            CollectionAssert.AreEqual(List(p),List(Read()));
        }

        void Orbit()
        {
            var w=new VehicleWorkshop();
            int cabin=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cabin;
            w.Add(K.TankS);w.Add(K.MotorS);
            string ticket=Guid.NewGuid().ToString("N");
            Assert.True(p.Purchase(new LaunchQuote(w.Drawing),"port","ship","Ладья",ticket));
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:VehiclePlan.Compile(w.Drawing));
            const double distance=1400000;
            double v=math.sqrt(system[sim.Launch.Primary].Mu/distance);
            var knot=sim.AirState.WithMotion(new Cartesian(new double3(distance,0,0),new double3(0,0,v)));
            var motor=sim.Motor;motor.Released=true;
            var t=Date(200);
            sim.ResumePowered(t,t.Instant,0,0,PhysicsMode.Active,knot,motor,sim.Orders,ContactPhase.Free,default);
            Assert.True(p.Review(ticket,sim,false,200));
            Assert.True(p.Achieved("orbit"));
        }

        [Test] public void OpenSurveyRequiresNewCellsOnTheRightWorldAndInstrument()
        {
            Orbit();
            Assert.True(Offers("node"));
            Assert.False(p.Technology.Known(K.Radar));
            Assert.False(Offers("scan/H2/3"));
            Report(K.Barometer,500);
            Report(K.Thermometer,2100);
            Report(K.VacuumGauge,120000);
            Assert.True(p.Technology.Known(K.Radar));
            Report(K.Radar,120000,-170);
            Assert.False(p.Notices.Any(t=>t.sectors>3));
            Assert.True(p.Accept("scan/H2/3",200));
            Report(K.Radar,120000,-170);
            Report(K.Radar,120000,20,world:"phobris");
            Report(K.Gravimeter,120000,20);
            Assert.Zero(p.Sectors(p.Contract(0)));
            var first=Report(K.Radar,120000,32,study:false);
            Report(K.Radar,120000,33);
            Report(K.Radar,120000,-50);
            p.Review(null,null,false,201);
            Assert.AreEqual(2,p.Sectors(p.Contract(0)));
            Assert.True(p.Contract(0).Active);
            p=Read();
            var third=Report(K.Radar,200000,123);
            Assert.True(p.Review(null,null,false,203));
            Assert.AreEqual(third.id,p.Contract(0).source);
            Assert.AreEqual(4800,p.Contract(0).Paid);
            Assert.AreEqual(2,p.Inspected(p.Contract(0)));
            Assert.True(A.Study(first.id));
            Assert.True(p.Review(null,null,false,204));
            Assert.AreEqual(7200,p.Contract(0).Paid);
            p=Read();
            Assert.False(Offers("scan/H2/3"));
            Assert.AreEqual(3,p.Sectors(p.Contract(0)));
            Assert.False(p.Review(null,null,false,204));
        }

        [Test] public void RecognizedTargetsUnlockOneNewComparisonAtATime()
        {
            void Take(string name)
            {
                var data=new ScienceReading{kind=K.Telescope,body="elyria",target=name,targetName=name,
                    name="Элирия",id=Guid.NewGuid().ToString("N"),flight=mission,revision=Revision,
                    value=.12,range=12500000,mode=SiteMode.Flight};
                Assert.True(A.Receive(data,false));
                if(name=="phobris")Assert.True(A.Study(data.id));
                p.Review(null,null,false,1);
            }
            Take("phobris");
            Assert.False(Offers("sky/phobris"));
            Assert.True(Offers("sky/selena"));
            Assert.True(Offers("sky/vespera"));
            Assert.False(Offers("sky/rubis"));
            Assert.True(p.Accept("sky/selena",1));
            Take("vespera");
            Assert.True(p.Contract(0).Active);
            Assert.True(Offers("sky/rubis"));
            Take("selena");
            Assert.AreEqual(2800,p.Contract(0).Paid);
            Assert.False(Offers("sky/selena"));
            Assert.True(A.Study(A.Items.Single(x=>x.Data.target=="selena").Data.id));
            Assert.True(p.Review(null,null,false,3));
            Assert.AreEqual(ContractState.WithBonus,p.Contract(0).state);
            Assert.AreEqual(3733,Read().Contract(0).Paid);
        }

        [Test] public void SignedV3TermsSurviveChangesToTheBoard()
        {
            Report(K.Gravimeter,100);
            Assert.True(p.Accept("baro",42));
            string json=File.ReadAllText(FileName).Substring(65)
                .Replace("\"format\":"+SpaceProgram.Format,"\"format\":3").Replace(",\"assigned\":1,\"naming\":1,\"crewSince\":0","");
            string old=CelestialSystem.Hash(json)+" "+json;
            File.WriteAllText(FileName,old);
            p=Read();
            Assert.AreEqual(old,File.ReadAllText(FileName));
            Assert.False(Offers("baro"));
            Report(K.Barometer,100);
            Assert.True(p.Review(null,null,false,50));
            Assert.AreEqual(1550,p.Contract(0).Paid);
            Assert.AreEqual(old,File.ReadAllText(FileName+".bak"));
            Assert.AreEqual(1550,Read().Contract(0).Paid);
        }
    }
}

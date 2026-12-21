using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using OrbitalApes.Planets;
using G=OrbitalApes.Celestial.GroundService;

namespace OrbitalApes.Tests
{
    public sealed class InfrastructureTests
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
            root=Path.Combine(Path.GetTempPath(),"OA-works-"+Guid.NewGuid().ToString("N"));
            p=TechnologyTests.OpenSix(root);
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        }

        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        ResearchArchive A=>p.Fund.Archive;
        static readonly double3 Station=VenetsRelief.Up;
        VehicleDrawing Stack()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            int tank=w.Add(K.TankS);
            w.Add(K.MotorS);
            void Add(K kind,int angle)
            {
                w.Selected=tank;
                w.Add(kind,Mount.Side,1,angle);
            }
            Add(K.Barometer,0);Add(K.Densimeter,90);Add(K.Whip,180);Add(K.Battery,270);
            return w.Drawing;
        }

        ScienceSite Site(int seconds=0,double h=100,double sign=1)
        {
            var date=Date(seconds);
            var body=date["elyria"];
            var r=math.mul(body.Rotation.Axes,Station)*(body.Body.Radius+h)*sign;
            return new ScienceSite(date,system.Index("elyria"),
                new Cartesian(r,math.cross(body.Rotation.Spin,r)),double3x3.identity,SiteMode.Flight);
        }

        [Test] public void LaunchReserveIsNotAConstructionSubsidy()
        {
            var stale=Read();
            Assert.False(p.Upgrade(G.None));
            Assert.False(p.Upgrade(G.Assembly|G.Pad));
            Assert.True(p.Upgrade(G.Pad));
            Assert.False(stale.Upgrade(G.Science));
            Assert.True(p.Upgrade(G.Production));
            Assert.True(p.Upgrade(G.Tracking));
            Assert.AreEqual(9000,p.Balance);
            Assert.AreEqual(1000,p.ConstructionBudget);
            Assert.False(p.Upgrade(G.Training));
            Assert.False(p.Upgrade(G.Pad));
            Assert.False(p.Refill());
            Assert.Zero(p.Launches);
            Assert.AreEqual(21000,p.Expenses);
            Assert.AreEqual(-21000,p.Sum(AccountKind.Facility));
            Assert.True(p.Purchase(new LaunchQuote(Stack()),"port","ship"));
            p=Read();
            Assert.True(p.Refill());
            Assert.AreEqual(SpaceProgram.Reserve,p.Balance);
            Assert.Zero(p.ConstructionBudget);
            Assert.False(p.Upgrade(G.Science));
            Assert.AreEqual(3,Read().Installed);
        }

        [Test] public void AQuoteCarriesEveryLimitEvenOutsideTheWorkshop()
        {
            var d=Stack();
            Assert.AreEqual(G.None,p.Needs(new LaunchQuote(d)));
            var big=new VehicleWorkshop();
            big.Add(K.TankL);big.Add(K.TankL);
            var q=new LaunchQuote(big.Drawing);
            Assert.Greater(q.Mass,PortProject.BaseMass);
            Assert.AreEqual(G.Pad,p.Needs(q));
            Assert.False(p.Purchase(q,"port","ship"));
            Assert.Zero(p.Launches);
            Assert.True(p.Upgrade(G.Pad));
            Assert.AreEqual(G.None,p.Needs(q));
            var tall=new VehicleWorkshop();
            for(int i=0;i<9;i++)tall.Add(K.TankS);
            foreach(var part in tall.Drawing.parts)part.fill=0;
            Assert.AreEqual(G.Assembly,p.Needs(new LaunchQuote(tall.Drawing)));
            var busy=new VehicleWorkshop();
            for(int i=0;i<=PortProject.BaseParts;i++)busy.Add(K.Decoupler);
            Assert.AreEqual(G.Assembly,p.Needs(new LaunchQuote(busy.Drawing)));
            Assert.True(p.Upgrade(G.Assembly));
            Assert.AreEqual(G.None,p.Needs(new LaunchQuote(tall.Drawing)));
            Assert.AreEqual(G.None,p.Needs(new LaunchQuote(busy.Drawing)));
            foreach(var kind in new[]{K.Spectrograph,K.Observatory,K.DeepDish})
                Assert.False(p.EquipmentAvailable(kind));
            Assert.True(p.EquipmentAvailable(K.Telescope));
            Assert.True(p.Upgrade(G.Production));
            Assert.True(Read().EquipmentAvailable(K.Observatory));
        }

        [Test] public void GroundGainChangesLinkAndManifestButDoesNotIgnoreOccultationOrBuyKnowledge()
        {
            var source=Stack();
            var plan=VehiclePlan.Compile(source);
            var stage=plan.Stages[0];
            var site=Site(0,12500000);
            Assert.AreEqual(LinkState.Range,new Downlink(site,Station,stage.Parts).State);
            Assert.False(new ScienceManifest(source,plan,0,0,12500000).Connected);
            Assert.True(p.Upgrade(G.Tracking));
            Assert.AreEqual(EngineeringCapability.None,A.Graph.Capabilities);
            var tech=Read().Fund.Archive.LinkEquipment;
            var channel=new Downlink(site,Station,stage.Parts,tech);
            var manifest=new ScienceManifest(source,plan,0,0,channel.Distance,tech);
            Assert.AreEqual(LinkState.Ready,channel.State);
            Assert.Greater(channel.Distance,12000000);
            Assert.AreEqual(24,channel.Watts);
            Assert.AreEqual(manifest.Rate,channel.Rate,1e-10);
            Assert.AreEqual(LinkState.Occulted,new Downlink(Site(0,12500000,-1),Station,stage.Parts,tech).State);
            Assert.AreEqual(LinkState.Range,new Downlink(Site(0,17000000),Station,stage.Parts,tech).State);
            Assert.False(new ScienceManifest(source,plan,0,0,12500000).Connected);
        }

        [Test] public void AutomaticProfileChargesEveryShotSkipsMissingLayersAndDoesNotRepeatOnReload()
        {
            var stage=VehiclePlan.Compile(Stack()).Stages[0];
            SciencePayload New(int t,double h,string restore=null)=>new(A,Station,null,Site(t,h),stage,saved:restore);
            var payload=New(0,20);
            void Fly(int sec,double h)=>payload.Advance(Site(sec,h),stage,false,false,false);
            double charge=payload.Bus.Charge;
            Assert.False(p.SetProfiling(true));
            Fly(1,80);
            Assert.Zero(payload.Records.Count);
            Assert.True(p.Upgrade(G.Control));
            Assert.False(A.Profile);
            Assert.True(p.SetProfiling(true));
            Fly(2,120);
            Fly(3,700);
            Assert.AreEqual(2,payload.Records.Count);
            Assert.AreEqual(234,charge-payload.Bus.Charge,1e-5);
            Fly(4,7500);
            Assert.AreEqual(4,payload.Records.Count);
            Assert.False(payload.Records.Any(item=>Experiment.Layer(item.data)==2));
            p=Read();
            Assert.True(p.Profiling && A.Profile);
            payload=New(4,7500,payload.Save());
            Fly(5,400);Fly(6,2500);
            Assert.AreEqual(6,payload.Records.Count);
            Assert.Zero(A.Items.Count);
            Assert.True(p.SetProfiling(false));
            Fly(7,27000);
            Assert.AreEqual(6,payload.Records.Count);
        }

        [Test] public void CrossFlightProcessingIsExplicitAndLeavesHypothesesAndMaterialForThePlayer()
        {
            void Take(K k,SiteMode mode,int t)
            {
                var r=k==K.Densimeter?ScienceReading.Measure(k,Site(0,t),default):
                    new ScienceReading{revision=Revision,kind=k,value=10,mode=mode,altitude=t,body="elyria",name="Элирия"};
                r.id=Guid.NewGuid().ToString("N");r.flight=Guid.NewGuid().ToString("N");
                Assert.True(A.Receive(r,false));
            }
            Take(K.Densimeter,SiteMode.Flight,200);Take(K.Densimeter,SiteMode.Flight,4600);
            Take(K.Sampler,SiteMode.Ground,0);
            Assert.AreEqual(2,A.PendingTelemetry);
            Assert.Zero(p.ProcessTelemetry());
            Assert.True(p.Upgrade(G.Science));
            Assert.AreEqual(2,p.ProcessTelemetry());
            Assert.Zero(p.ProcessTelemetry());
            p=Read();
            Assert.AreEqual(2,A.Items.Count(i=>i.Studied));
            Assert.False(A.Items.Last().Studied);
            Assert.False(A.Graph.Programs.Any(q=>q.Resolved));
            Assert.True(A.Graph.Programs.Any(q=>q.Ready));
        }

        [Test] public void V4MigratesAndServicesHaveReceiptsAndIndependentOrders()
        {
            Assert.True(p.Accept("baro",1));
            string json=File.ReadAllText(FileName).Substring(65).Replace("\"format\":"+SpaceProgram.Format,"\"format\":4")
                .Replace(",\"inheritedCatalogue\":true","").Replace(",\"assigned\":1,\"naming\":1,\"crewSince\":0","");
            string old=CelestialSystem.Hash(json)+" "+json;
            File.WriteAllText(FileName,old);
            p=Read();
            Assert.AreEqual(old,File.ReadAllText(FileName));
            Assert.False(p.Accept("school",10));
            Assert.True(p.Upgrade(G.Training));
            Assert.AreEqual(old,File.ReadAllText(FileName+".bak"));
            Assert.True(p.Accept("school",10));
            Assert.True(p.Upgrade(G.Control));
            Assert.True(p.Accept("profile",10));
            p=Read();
            Assert.AreEqual(3,p.ActiveContracts);
            Assert.AreEqual(2,p.Installed);
            json=File.ReadAllText(FileName).Substring(65);
            string changed=json.Replace("\"facilities\":96","\"facilities\":97");
            Assert.AreNotEqual(json,changed);
            File.WriteAllText(FileName,CelestialSystem.Hash(changed)+" "+changed);
            Assert.Throws<InvalidDataException>(()=>Read());
        }
    }
}

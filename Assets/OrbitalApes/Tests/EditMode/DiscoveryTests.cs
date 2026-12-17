using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;
using E=OrbitalApes.Celestial.EngineeringCapability;

namespace OrbitalApes.Tests
{
    public sealed class DiscoveryTests
    {
        CelestialSystem system;
        readonly string mission=Guid.NewGuid().ToString("N");
        [OneTimeSetUp] public void Setup()=>system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);

        ScienceSite Site(double h,double lon=0,string id="elyria",SiteMode mode=SiteMode.Flight,long t=0)
        {
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t));
            var body=date[id];
            var up=new double3(math.sin(math.radians(lon)),0,-math.cos(math.radians(lon)));
            var r=math.mul(body.Rotation.Axes,up)*(body.Body.Radius+h);
            return new ScienceSite(date,system.Index(id),new Cartesian(r,math.cross(body.Rotation.Spin,r)),
                double3x3.identity,mode);
        }

        ScienceReading Record(ResearchArchive a,K kind,double h,double lon=0,string world="elyria",
            bool analyze=true,SiteMode mode=SiteMode.Flight,bool returned=false)
        {
            var r=ScienceReading.Measure(kind,Site(h,lon,world,mode),new Survey(2,1,1,2,6,27,6));
            r.flight=mission;
            r.id=Guid.NewGuid().ToString("N");
            Assert.True(a.Receive(r,returned));
            if(analyze)Assert.True(a.Study(r.id));
            return r;
        }

        static Discovery Program(ResearchArchive a,Q q)=>a.Graph.Programs.FirstOrDefault(d=>d.Kind==q);
        static void Resolve(ResearchArchive a,Q q,bool pass=true)
        {
            var d=Program(a,q);
            Assert.NotNull(d,q.ToString());
            Assert.True(a.Test(d.Id),q.ToString());
            Assert.AreEqual(pass?Verdict.Confirmed:Verdict.Refuted,d.Result,d.Conclusion);
            Assert.IsFalse(a.Test(d.Id));
        }

        [Test] public void ForkRejectsUniformityAndTestsCrossDisciplinePrediction()
        {
            var a=new ResearchArchive();
            var first=Record(a,K.Densimeter,10,analyze:false);
            var d=Program(a,Q.Density);
            Assert.AreEqual(NodeKind.Lead,d.State);
            Assert.IsNull(Program(a,Q.Scale));
            Assert.False(a.Test(d.Id));
            a.Study(first.id);
            Assert.AreEqual(NodeKind.Hypothesis,d.State);
            for(int i=0;i<20;i++)Record(a,K.Densimeter,10);
            Assert.AreEqual(1,d.Source.Coverage);
            Assert.False(d.Ready);
            Record(a,K.Densimeter,3200);
            Assert.AreEqual(NodeKind.Experiment,d.State);
            Resolve(a,Q.Uniform,false);
            Resolve(a,Q.Density);
            Assert.False(Program(a,Q.Scale).Ready);
            Record(a,K.Densimeter,7600);
            Resolve(a,Q.Scale);
            Resolve(a,Q.Gas);
            Assert.True(Program(a,Q.Habitat).Fields.HasFlag(Discipline.Biology));
            Resolve(a,Q.Habitat);
            int balance=a.Points;
            Resolve(a,Q.Telemetry);
            Assert.AreEqual(balance,a.Points);
            Assert.AreEqual(E.PacketCoding,a.Graph.Capabilities);
        }

        [Test] public void NoPlanetTreeOrSharedEvidenceAcrossWorlds()
        {
            var a=new ResearchArchive();
            Assert.IsEmpty(a.Graph.Programs);
            Record(a,K.Densimeter,12);
            Record(a,K.Densimeter,5000,world:"rubis");
            Assert.False(a.Graph.Programs.Any(x=>x.Ready));
            Assert.NotNull(Site(90,id:"selena").Blocked(K.Densimeter,false));
            Assert.NotNull(Site(200000,id:"rubis").Blocked(K.Magnetometer,false));
            Assert.IsNull(Site(200000).Blocked(K.Magnetometer,false));
        }

        [Test] public void PhysicalChainRequiresReviewedIntactSpecimen()
        {
            var a=new ResearchArchive();
            var r=Record(a,K.Sampler,20,mode:SiteMode.Ground);
            var d=Program(a,Q.Sample);
            Assert.False(d.Ready);
            Assert.True(a.Receive(r,true));
            Assert.False(d.Ready);
            Assert.True(a.Study(r.id));
            Resolve(a,Q.Sample);
            var next=Program(a,Q.Transect);
            Assert.False(next.Ready);
            Record(a,K.Sampler,60,35,mode:SiteMode.Ground,returned:true);
            Resolve(a,Q.Transect);
        }

        [Test] public void VersionOneReplayAndDecisionReplayPreserveResults()
        {
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".log");
            try
            {
                var old=new ResearchArchive(path);
                var first=Record(old,K.Gravimeter,120,analyze:false);
                Record(old,K.Gravimeter,45000,analyze:false);
                Assert.AreEqual(2,old.StudySeries(first.id));
                string raw=File.ReadAllText(path);
                var a=new ResearchArchive(path);
                var g=Program(a,Q.Gravity);
                Assert.True(a.Choose(g.Id));
                Resolve(a,Q.Gravity);
                Resolve(a,Q.Telemetry);
                Assert.True(File.ReadAllText(path).StartsWith(raw,StringComparison.Ordinal));
                var replay=new ResearchArchive(path);
                Assert.Null(replay.Error);
                Assert.AreEqual(2,replay.Graph.Reviewed);
                Assert.AreEqual(g.Id,replay.Graph.Active.Id);
                Assert.AreEqual(g.Conclusion,replay.Graph.Active.Conclusion);
                Assert.AreEqual(E.PacketCoding,replay.Graph.Capabilities);
                Assert.AreEqual(old.Points,replay.Points);
                Assert.False(replay.Test(g.Id));
                File.AppendAllText(path,"truncated");
                var corrupt=new ResearchArchive(path);
                Assert.NotNull(corrupt.Error);
                Assert.False(corrupt.Choose(Program(corrupt,Q.Telemetry).Id));
                Assert.AreEqual(2,corrupt.Graph.Reviewed);
            }
            finally{File.Delete(path);}
        }

        [Test] public void DifferentMethodsStackOnExistingRadioWithoutReplacingParts()
        {
            var a=new ResearchArchive();
            foreach(var k in new[]{K.Gravimeter,K.Densimeter})
                foreach(double h in new[]{10,3000,35000})Record(a,k,h);
            Resolve(a,Q.Gravity);
            Assert.IsNull(Program(a,Q.Economy));
            Resolve(a,Q.Density);
            Resolve(a,Q.Economy);
            Resolve(a,Q.Telemetry);
            var site=Site(50000);
            foreach(var k in new[]{K.Whip,K.Dish,K.DeepDish})
            {
                var parts=new[]{new VehiclePart{kind=k}};
                var initial=new Downlink(site,site.FixedUp,parts);
                var next=new Downlink(site,site.FixedUp,parts,a.Graph.Capabilities);
                Assert.Greater(next.Rate,initial.Rate);
                Assert.Less(next.Watts,initial.Watts);
            }
        }
    }
}

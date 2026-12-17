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

        [Test] public void StudioIntersectsInstrumentTextStatusWorldAndFieldWithoutChangingThePlan()
        {
            var a=new ResearchArchive();
            Record(a,K.Densimeter,10);
            var density=Program(a,Q.Density);
            var uniform=Program(a,Q.Uniform);
            Assert.True(a.Choose(uniform.Id));
            var index=new DiscoveryIndex(a.Graph);
            Assert.True(index.Current(a.Graph));
            Assert.AreEqual("SC-0001",index.Code(density));
            Assert.AreSame(uniform,index.Links(density).Single());
            Assert.AreEqual(DiscoveryIndex.Relation.SharedMeasurements,DiscoveryIndex.Connection(uniform,density));
            var f=new DiscoveryIndex.Filter("elyria",Discipline.Physics,DiscoveryIndex.Phase.Waiting," м3 ");
            Assert.AreEqual(2,index.Select(f).Count,"Cyrillic part code alias");
            f=new DiscoveryIndex.Filter("elyria",Discipline.Physics,DiscoveryIndex.Phase.Waiting," m3  ВоздУХ ");
            Assert.AreSame(density,index.Select(f).Single());
            Assert.IsEmpty(index.Select(new DiscoveryIndex.Filter("rubis")));
            Assert.IsEmpty(index.Select(new DiscoveryIndex.Filter(field:Discipline.Biology)));
            Assert.IsEmpty(index.Select(default,true));
            Record(a,K.Densimeter,3050);
            Assert.False(index.Current(a.Graph));
            index=new DiscoveryIndex(a.Graph);
            Assert.IsEmpty(index.Select(f));
            Assert.AreSame(density,index.Select(new DiscoveryIndex.Filter(status:DiscoveryIndex.Phase.Ready,search:"sc-0001")).Single());
            Assert.AreSame(uniform,a.Graph.Active);
            Assert.AreEqual(0,a.Graph.Reviewed);
        }

        [Test] public void StudioReviewOrderAndSourcesSurviveReloadWithoutCreditingASecondTime()
        {
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".log");
            try
            {
                var a=new ResearchArchive(path);
                foreach(double h in new[]{10,3200,7400})Record(a,K.Densimeter,h);
                Resolve(a,Q.Uniform,false);
                Resolve(a,Q.Density);
                Resolve(a,Q.Scale);
                var b=new ResearchArchive(path);
                var book=new DiscoveryIndex(b.Graph);
                var rows=book.Select(default,true);
                CollectionAssert.AreEqual(new[]{Q.Scale,Q.Density,Q.Uniform},rows.Select(x=>x.Kind));
                var links=book.Links(Program(b,Q.Density));
                Assert.True(links.Contains(Program(b,Q.Scale)));
                Assert.True(links.Contains(Program(b,Q.Uniform)));
                Assert.AreEqual(DiscoveryIndex.Relation.Origin,DiscoveryIndex.Connection(rows[0],rows[1]));
                Assert.AreEqual(DiscoveryIndex.Relation.FollowUp,DiscoveryIndex.Connection(rows[1],rows[0]));
                Assert.AreEqual("SC-0001",book.Code(rows[1]));
                var refuted=book.Select(new DiscoveryIndex.Filter(status:DiscoveryIndex.Phase.Refuted),true);
                Assert.AreEqual(Q.Uniform,refuted.Single().Kind);
                Assert.False(b.Test(rows[1].Id));
                Assert.AreEqual(a.Points,b.Points);
                Assert.AreEqual(a.Graph.Reviewed,b.Graph.Reviewed);
                Assert.False(book.Current(a.Graph));
            }
            finally{File.Delete(path);File.Delete(path+".before-discovery");}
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
                Assert.AreEqual(raw,File.ReadAllText(path+".before-discovery"));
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
                Assert.True(replay.Unpin());
                Assert.False(replay.Unpin());
                Assert.Null(new ResearchArchive(path).Graph.Active);
                File.AppendAllText(path,"truncated");
                var corrupt=new ResearchArchive(path);
                Assert.NotNull(corrupt.Error);
                Assert.False(corrupt.Choose(Program(corrupt,Q.Telemetry).Id));
                Assert.AreEqual(2,corrupt.Graph.Reviewed);
            }
            finally{File.Delete(path);File.Delete(path+".before-discovery");}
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
        [Test] public void TelescopeInvertsAngularSizeFromActualObserverGeometry()
        {
            var a=new ResearchArchive();
            int target=system.Index("selena");
            var snapshot=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(0));
            var body=snapshot["elyria"];
            var aim=math.normalize(snapshot[target].Position-body.Position);
            foreach(double h in new[]{100000d,500000d,1000000d})
            {
                var state=new Cartesian(aim*(body.Body.Radius+h),double3.zero);
                var site=new ScienceSite(snapshot,system.Index("elyria"),state,double3x3.identity);
                var r=ScienceReading.Measure(K.Telescope,site,default,target);
                Assert.AreEqual(snapshot[target].Body.Radius,r.range*Math.Sin(math.radians(r.value)*.5),.01);
                r.flight=mission;
                r.id=Guid.NewGuid().ToString("N");
                Assert.True(a.Receive(r,false));
                Assert.True(a.Study(r.id));
            }
            Resolve(a,Q.Disk);
            var book=new DiscoveryIndex(a.Graph);
            CollectionAssert.AreEqual(new[]{"selena"},book.Worlds);
            Assert.AreEqual(2,book.Select(new DiscoveryIndex.Filter("selena")).Count);
            Assert.AreEqual("elyria",Program(a,Q.Disk).Source.First.body);
            Resolve(a,Q.Diameter);
            Resolve(a,Q.Telemetry);
        }

        [Test] public void FieldCoverageRejectsBadAttitudeAndDuplicatesAcrossDateline()
        {
            var a=new ResearchArchive();
            foreach(int lon in new[]{180,-180,-90,-60,0,45,95,130})
            {
                var site=Site(190000,lon,t:-1100);
                var r=ScienceReading.Measure(K.Magnetometer,site,default);
                r.flight=mission;
                r.id=Guid.NewGuid().ToString("N");
                Assert.True(a.Receive(r,false));
                a.Study(r.id);
                Assert.AreEqual(0,Program(a,Q.Field).Source.Coverage);
            }
            foreach(int lon in new[]{180,-180,-90,-60,0,45,95,130})
            {
                var pos=Site(190000,lon,t:1000000);
                var radius=math.length(pos.Local.Position);
                var v=math.normalize(math.cross(pos.Local.Position,new double3(0,1,0)))*math.sqrt(pos.Body.Mu/radius);
                var site=new ScienceSite(pos.Frame,pos.Primary,new Cartesian(pos.Local.Position,v),double3x3.identity);
                var r=ScienceReading.Measure(K.Magnetometer,site,default);
                r.flight=mission;
                r.id=Guid.NewGuid().ToString("N");
                r.third=100;
                a.Receive(r,false);
                a.Study(r.id);
            }
            Assert.AreEqual(7,Program(a,Q.Field).Source.Coverage);
            Resolve(a,Q.Field);
            Resolve(a,Q.Polarity);
        }

        [Test] public void ProbePlacementChangesAssessmentWithoutBlockingLaunch()
        {
            var a=new ResearchArchive();
            Record(a,K.Magnetometer,190000);
            var d=Program(a,Q.Field);
            var sketch=new VehicleDrawing();
            foreach(var k in new[]{K.Cabin,K.Battery,K.Whip,K.Magnetometer})
                sketch.parts.Add(new VehiclePart{kind=k,id=sketch.parts.Count+1});
            ResearchMissionPlanner Assess()=>new(d,new ScienceManifest(sketch,null,0,1300,220000));
            Assert.False(Assess().Quiet);
            sketch.parts.Last().position=Vector3.up*2;
            Assert.True(Assess().Prepared);
            sketch.parts.RemoveAll(p=>p.kind==K.Battery);
            Assert.False(Assess().Powered);
        }

        [Test] public void ArchivedMeasurementsWithNoScienceVersionRemainEligible()
        {
            var a=new ResearchArchive();
            foreach(double h in new[]{10,5000})
            {
                var r=ScienceReading.Measure(K.Densimeter,Site(h),default);
                r.flight=mission;
                r.id=Guid.NewGuid().ToString("N");
                string v1=JsonUtility.ToJson(r).Replace("\"model\":1,","");
                var restored=JsonUtility.FromJson<ScienceReading>(v1);
                Assert.AreEqual(0,restored.model);
                Assert.True(a.Receive(restored,false));
                Assert.True(a.Study(restored.id));
            }
            Resolve(a,Q.Density);
        }

        [Test] public void RejectionOpensLocalFitAndConclusionsKeepTheirWitnesses()
        {
            var a=new ResearchArchive();
            for(int i=0;i<80;i++)Record(a,K.Densimeter,10+i*1000);
            Resolve(a,Q.Density);
            var pair=Program(a,Q.Density).Witnesses();
            Resolve(a,Q.Scale,false);
            Assert.AreEqual(Program(a,Q.Scale),Program(a,Q.Layers).Parent);
            Resolve(a,Q.Layers);
            Record(a,K.Densimeter,85500);
            Assert.AreEqual(pair,Program(a,Q.Density).Witnesses());
        }
        [Test] public void ThermalPairsNeedSameFlightPositionAndClock()
        {
            var a=new ResearchArchive();
            string other=Guid.NewGuid().ToString("N");
            for(int i=0;i<5;i++)
            {
                var r=Record(a,K.ImpactProbe,2000*i+50,analyze:false);
                // The source is frozen on delivery. Use a fresh id for the timed pass.
                r.seconds=i*10;
                r.value=i==1?1400:200;
                r.id=Guid.NewGuid().ToString("N");
                a.Receive(r,false);
                a.Study(r.id);
                r.kind=K.Pyrometer;
                r.third=i==2?7000:3000;
                r.value=i==3?400:350;
                r.flight=other;
                r.id=Guid.NewGuid().ToString("N");
                a.Receive(r,false);
                a.Study(r.id);
                r.flight=mission;
                r.latitude+=5;
                r.id=Guid.NewGuid().ToString("N");
                a.Receive(r,false);
                a.Study(r.id);
            }
            var d=Program(a,Q.MaxLoads);
            Assert.False(d.Ready);
            for(int i=0;i<5;i++)
            {
                var r=ScienceReading.Measure(K.ImpactProbe,Site(2000*i+50,t:i*10),default);
                r.kind=K.Pyrometer;
                r.third=i==2?7000:3000;
                r.value=i==3?400:350;
                r.flight=mission;
                r.id=Guid.NewGuid().ToString("N");
                a.Receive(r,false);
                a.Study(r.id);
            }
            Resolve(a,Q.MaxLoads,false);
            // A delayed transmission must not replace the peak in the follow-up.
            foreach(var kind in new[]{K.ImpactProbe,K.Pyrometer})
            {
                var late=ScienceReading.Measure(K.ImpactProbe,Site(12050,t:60),default);
                late.kind=kind;
                late.third=50000;
                late.value=1200;
                late.flight=mission;
                late.id=Guid.NewGuid().ToString("N");
                Assert.True(a.Receive(late,false));
                Assert.True(a.Study(late.id));
            }
            Assert.AreEqual(20,Program(a,Q.ThermalLag).Witnesses().Item1.seconds);
            Resolve(a,Q.ThermalLag);
            Assert.AreEqual(30,Program(a,Q.ThermalLag).WitnessB.seconds);
        }

        [Test] public void MultipleRoutesShareOnePrototype()
        {
            var a=new ResearchArchive();
            foreach(double h in new[]{10,3200,7800,35000})Record(a,K.Gravimeter,h);
            Resolve(a,Q.Gravity);
            Resolve(a,Q.Telemetry);
            foreach(double h in new[]{10,3200,7800})Record(a,K.Densimeter,h);
            Resolve(a,Q.Density);
            Resolve(a,Q.Scale);
            Assert.AreEqual(1,a.Graph.Programs.Count(d=>d.Kind==Q.Telemetry));
            Assert.AreEqual(1,a.Graph.Programs.Count(d=>d.Kind==Q.Economy));
            var sources=new DiscoveryIndex(a.Graph).Links(Program(a,Q.Economy));
            CollectionAssert.AreEquivalent(new[]{Q.Gravity,Q.Density},sources.Select(d=>d.Kind));
        }
        [Test] public void RadioPassMakesEachPacketVisibleAndReleasesHandle()
        {
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".log");
            try
            {
                var a=new ResearchArchive(path);
                int FlushedLines()
                {
                    using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                    using var reader=new StreamReader(stream);
                    return reader.ReadToEnd().Count(c=>c=='\n');
                }
                using(a.Delivery())
                {
                    var r=Record(a,K.Densimeter,200,analyze:false);
                    Assert.True(a.Receive(r,false));
                    Assert.AreEqual(1,FlushedLines());
                    using(a.Delivery()) Record(a,K.Densimeter,5300,analyze:false);
                    Assert.AreEqual(2,FlushedLines());
                }
                Assert.AreEqual(2,new ResearchArchive(path).Items.Count);
                using var handle=File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
            }
            finally{File.Delete(path);}
        }
        [Test] public void IncrementalReaderHidesPartialArchiveAndHonoursInterruptedLoad()
        {
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".log");
            try
            {
                var a=new ResearchArchive(path);
                foreach(int h in new[]{500,3300,6500,11000,26000})Record(a,K.Densimeter,h);
                Resolve(a,Q.Density);
                using(var interrupted=new ResearchArchive.Reader(path))
                {
                    interrupted.Step(3,500);
                    Assert.AreEqual(3,interrupted.Processed);
                    interrupted.Dispose();
                    var refused=interrupted.Finish();
                    Assert.NotNull(refused.Error);
                    Assert.False(refused.Receive(a.Items.Last().Data,false));
                }
                using(var loader=new ResearchArchive.Reader(path))
                {
                    loader.Step(1);
                    Assert.AreEqual(1,loader.Processed);
                    Assert.False(loader.Done);
                    var ready=loader.Finish();
                    Assert.Null(ready.Error);
                    Assert.AreEqual(a.Graph.Reviewed,ready.Graph.Reviewed);
                    Assert.AreEqual(a.Points,ready.Points);
                    Assert.AreEqual(a.Items.Count,ready.Items.Count);
                    Assert.AreEqual(Program(a,Q.Density).Conclusion,Program(ready,Q.Density).Conclusion);
                }
                using var handle=File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
            }
            finally{File.Delete(path);}
        }

        [Test] public void ForecastMustBeBlindToAnIndependentFlightAndSurviveReload()
        {
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".log");
            try
            {
                var a=new ResearchArchive(path);
                foreach(int h in new[]{10,3200,7500})Record(a,K.Densimeter,h);
                Resolve(a,Q.Density);
                Resolve(a,Q.Scale);
                var validation=Program(a,Q.RepeatProfile);
                var forecast=validation.Forecast;
                double before=forecast.Predict(3900);
                Assert.That(before,Is.GreaterThan(0));
                Assert.True(double.IsNaN(forecast.Predict(7800)));
                Record(a,K.Densimeter,1100);
                Assert.Zero(forecast.Count);
                string independent=Guid.NewGuid().ToString("N");
                foreach(int h in new[]{9000,1100,1150,2600,4200})
                {
                    var r=ScienceReading.Measure(K.Densimeter,Site(h,t:h),default);
                    r.flight=independent;
                    r.id=Guid.NewGuid().ToString("N");
                    Assert.True(a.Receive(r,false));
                    Assert.False(validation.Ready);
                    Assert.True(a.Study(r.id));
                }
                Assert.AreEqual(3,forecast.Count);
                Assert.AreEqual(before,forecast.Predict(3900));
                Resolve(a,Q.RepeatProfile);
                var replay=new ResearchArchive(path);
                Assert.Null(replay.Error);
                var copy=Program(replay,Q.RepeatProfile);
                Assert.AreEqual(validation.Conclusion,copy.Conclusion);
                Assert.AreEqual(validation.WitnessA.id,copy.WitnessA.id);
                Assert.AreEqual(before,copy.Forecast.Predict(3900));
                Assert.AreEqual(3,copy.Forecast.Count);
            }
            finally{File.Delete(path);}
        }

        [Test] public void IsolationUsesActualTransmissionThrustAndAcceptedTime()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            int truss=w.Add(K.Truss);
            int tank=w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Add(K.Decoupler);
            w.Add(K.TankL);
            w.Add(K.MotorL);
            w.Selected=truss;w.Add(K.Magnetometer,Mount.Side,1,0,height:.47f);
            w.Selected=truss;w.Add(K.Gravimeter,Mount.Side,1,180,height:.47f);
            w.Selected=tank;w.Add(K.Battery,Mount.Side);
            w.Selected=tank;w.Add(K.Recorder,Mount.Side,1,180);
            w.Selected=tank;w.Add(K.Whip,Mount.Side,1,90);
            var stage=VehiclePlan.Compile(w.Drawing).Stages[0];
            ScienceSite Sample(int t,bool firing=false)
            {
                var place=Site(190000,t:t);
                double3 pos=place.Local.Position;
                var vel=math.normalize(math.cross(pos,new double3(0,1,0)))*math.sqrt(place.Body.Mu/math.length(pos));
                return new ScienceSite(place.Frame,place.Primary,new Cartesian(pos,vel),double3x3.identity,engineFiring:firing);
            }
            var lab=new SciencePayload(new ResearchArchive(),Sample(0).FixedUp,null,Sample(0),stage);
            void Step(int t,bool thrust=false)=>lab.Advance(Sample(t,thrust),stage,false,false,false);
            Step(2);
            Assert.Less(lab.MagneticQuality,75);
            Step(3,true);
            Assert.Less(lab.MagneticQuality,75);
            Step(4);
            Assert.True(lab.Capture(K.Magnetometer),lab.Message);
            Assert.True(lab.Records.Last().data.UsableField);
            lab.QueueAll();
            Step(5);
            Assert.Greater(lab.RadioLoad,0);
            Assert.Less(lab.MagneticQuality,75);
            Step(5);
            Assert.Less(lab.MagneticQuality,75);
            Assert.True(lab.Capture(K.Magnetometer));
            Assert.False(lab.Records.Last().data.UsableField);
            Assert.False(lab.LoadSeries(5));
        }
        [Test] public void IncompleteLegacyPacketCannotMaskLaterEvidenceOrConfuseSubjects()
        {
            var a=new ResearchArchive();
            var legacy=ScienceReading.Measure(K.Sampler,Site(20,mode:SiteMode.Ground),default);
            legacy.flight=mission;
            legacy.id=Guid.NewGuid().ToString("N");
            Assert.True(a.Receive(legacy,true));
            Assert.True(a.Study(legacy.id));
            Assert.IsNull(Program(a,Q.Sample));
            var source=Record(a,K.Sampler,26,mode:SiteMode.Ground,returned:true);
            var project=Program(a,Q.Sample);
            Assert.AreEqual(source.id,project.Source.First.id);
            Assert.AreSame(project,a.Graph.Relevant(source));
            var other=source.Copy();
            other.mode=SiteMode.Water;
            Assert.IsNull(a.Graph.Relevant(other,project.Id));
            Resolve(a,Q.Sample);
            var prior=Record(a,K.Densimeter,200,analyze:false);
            var current=prior.Copy();
            current.target=string.IsNullOrEmpty(prior.target) && prior.target==null?"":null;
            current.id=Guid.NewGuid().ToString("N");
            Assert.True(a.Receive(current,false));
            Assert.AreEqual(2,a.StudySeries(prior.id));
            Assert.AreEqual(Q.Density,a.Graph.Relevant(prior,project.Id).Kind);
        }
    }
}

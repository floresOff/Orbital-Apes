using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class ScienceTests
    {
        CelestialSystem system;
        VehiclePlan plan;
        static readonly double3 Station=VenetsRelief.Up;

        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            plan=Ship();
        }

        static VehiclePlan Ship(bool battery=true)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            int k=w.Add(K.Sampler,Mount.Top);
            w.Add(K.Densimeter,Mount.Side);
            w.Selected=k;
            w.Add(K.Whip,Mount.Side,1,180);
            w.Selected=cab;
            w.Add(K.Shield);
            int t=w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Add(K.Decoupler);
            int b=w.Add(K.TankL);
            w.Add(K.MotorL);
            void Side(int id,K kind,int angle)
            {
                w.Selected=id;w.Add(kind,Mount.Side,1,angle);
            }
            if(battery)Side(t,K.Battery,0);
            w.Selected=t;w.Add(K.SolarWing,Mount.Side,2,90);
            Side(t,K.Gravimeter,180);
            Side(b,K.Recorder,0);
            Side(b,K.Dish,180);
            return VehiclePlan.Compile(w.Drawing);
        }

        [Test] public void PlannerRespectsPhysicalStagingAndActualRadioCurve()
        {
            var d=VehicleDrawing.Decode(plan.Blueprint);
            var first=new ScienceManifest(d,plan,0,1000,12.5e6);
            Assert.AreEqual(K.Dish,first.Radio);
            Assert.AreEqual(2688,first.PeakWatts,1e-8);
            Assert.AreEqual(68,first.BatteryWh);
            Assert.AreEqual(140,first.Slots);
            Assert.AreEqual(12,first.ReturningSlots);
            Assert.AreEqual(180+96d/first.Rate*95,first.Cost(K.Densimeter),1e-8);
            var next=new ScienceManifest(d,plan,1,1000,12.5e6);
            Assert.False(next.Connected);
            Assert.AreEqual(12,next.Slots);
            var pod=new ScienceManifest(d,plan,plan.Stages.Count,1000,2e5);
            Assert.AreEqual(K.Whip,pod.Radio);
            Assert.AreEqual(8,pod.BatteryWh);
            Assert.AreEqual(0,pod.PeakWatts);
            Assert.AreEqual(1,pod.Canisters);
            CollectionAssert.AreEquivalent(new[]{K.Sampler,K.Densimeter},pod.Sensors);
        }

        [Test] public void EquipmentSearchFindsAnotherBandWithoutEditingTheSelection()
        {
            var w=new VehicleWorkshop();
            int host=w.Add(K.TankL);
            w.Add(K.SolarWing,Mount.Side,12);
            w.Selected=host;
            var before=w.Drawing.Encode();
            Assert.True(w.FindEquipmentSeat(PartSpec.Get(K.SolarWing),2,0,out var angle,out var y));
            Assert.GreaterOrEqual(Math.Abs(y),1.375f);
            Assert.AreEqual(before,w.Drawing.Encode());
            Assert.AreEqual(0,angle);
            Assert.AreEqual(host,w.Selected);
            Assert.False(w.FindEquipmentSeat(PartSpec.Get(K.Decoupler),1,0,out _,out _));
        }

        ScienceSite Site(int seconds=0,double h=100,double3? ray=null,string id="elyria",SiteMode mode=SiteMode.Flight)
        {
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(seconds));
            var body=date[id];
            var r=math.mul(body.Rotation.Axes,ray??Station)*(body.Body.Radius+h);
            return new ScienceSite(date,system.Index(id),new Cartesian(r,math.cross(body.Rotation.Spin,r)),
                double3x3.identity,mode);
        }

        SciencePayload Lab(ResearchArchive archive=null,string saved=null,VehiclePlan ship=null)=>
            new(archive??new ResearchArchive(),Station,n=>new Survey(2,1,1,2,6,27,1),Site(),(ship??plan).Stages[0],saved:saved);

        [Test] public void PhysicalChannelsComeFromSameState()
        {
            var a=Site(-30,1325);
            Assert.AreEqual(VenetsRelief.Lon,a.Longitude,1e-8);
            Assert.AreEqual(VenetsRelief.Lat,a.Latitude,1e-8);
            Assert.AreEqual(a.Body.Mu/math.lengthsq(a.Local.Position),a.Gravity,1e-11);
            var expected=PhysicalAir.Relative(a.Body,a.Local.Position,a.Frame.Instant);
            var d=ScienceReading.Measure(K.Densimeter,a,default);
            Assert.AreEqual(expected.Density,d.value,1e-10);
            Assert.AreEqual(expected.Pressure,d.aux,1e-9);
            Assert.AreEqual(expected.Temperature,d.third,1e-9);
            Assert.Greater(d.value,ScienceReading.Measure(K.Densimeter,Site(0,8000),default).value);
            Assert.AreEqual(math.length(expected.Wind),ScienceReading.Measure(K.Anemometer,a,default).value,1e-8);
            Assert.AreEqual(a.DynamicPressure,ScienceReading.Measure(K.ImpactProbe,a,default).value,1e-8);
            Assert.AreEqual(1298,ScienceReading.Measure(K.Radar,a,new Survey(2,1,1,2,6,27,1)).value,1e-6);
            Assert.IsNotNull(a.Blocked(K.VacuumGauge,true));
            Assert.IsNotNull(a.Blocked(K.Sampler,true));
        }

        [Test] public void ThermalGaugeRejectsStaleHeatAndSeparatesGasAndHull()
        {
            var a=Site(0,2000);
            Assert.IsNotNull(a.Blocked(K.Pyrometer,false));
            var hot=new ScienceSite(a.Frame,a.Primary,a.Local,a.Attitude,heat:new ThermalState(536,312),heatFlux:13600);
            var shot=ScienceReading.Measure(K.Pyrometer,hot,default);
            Assert.AreEqual(536,shot.value);
            Assert.AreEqual(312,shot.aux);
            Assert.AreEqual(13600,shot.third);
            Assert.AreNotEqual(ScienceReading.Measure(K.Thermometer,hot,default).value,shot.value);
        }

        [Test] public void StudySetOnlyProcessesReceivedPacketsFromSameFlightAndInstrument()
        {
            string file=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".log");
            try
            {
                var history=new ResearchArchive(file);
                var a=Lab(history);
                a.Capture(K.Densimeter);a.Capture(K.Gravimeter);
                a.Advance(Site(1,600),plan.Stages[0],false,false,false);
                a.Capture(K.Densimeter);a.QueueAll();
                a.Advance(Site(8),plan.Stages[0],false,false,false);
                var b=Lab(history);
                b.Capture(K.Densimeter);b.QueueAll();
                b.Advance(Site(5),plan.Stages[0],false,false,false);
                string id=a.Records[0].data.id;
                Assert.AreEqual(2,history.StudySeries(id));
                Assert.Zero(history.StudySeries(id));
                a.Capture(K.Densimeter);a.QueueAll();
                a.Advance(Site(12),plan.Stages[0],false,false,false);
                var replay=new ResearchArchive(file);
                Assert.IsNull(replay.Error);
                Assert.AreEqual(5,replay.Items.Count);
                Assert.AreEqual(history.Points,replay.Points);
                Assert.AreEqual(2,replay.Items.Count(t=>t.Studied));
                Assert.IsFalse(replay.Lookup(b.Records[0].data.id).Studied);
                Assert.IsFalse(replay.Lookup(a.Records[1].data.id).Studied);
                Assert.IsFalse(replay.Lookup(a.Records[3].data.id).Studied);
            }
            finally{if(File.Exists(file))File.Delete(file);}
        }

        [Test] public void VacuumIsNotZeroKelvin()
        {
            var a=Site(0,100000);
            Assert.AreEqual(0,ScienceReading.Measure(K.VacuumGauge,a,default).value);
            Assert.Throws<InvalidOperationException>(()=>ScienceReading.Measure(K.Thermometer,a,default));
            Assert.IsNotNull(a.Blocked(K.Densimeter,true));
            var b=Site(0,1000,id:"selena");
            Assert.AreEqual(0,ScienceReading.Measure(K.VacuumGauge,b,default).value);
            Assert.IsNotNull(Site(id:"titanor").Blocked(K.VacuumGauge,false));
            foreach(string id in new[]{"rubis","vespera"})
                Assert.Greater(ScienceReading.Measure(K.Densimeter,Site(id:id),default).value,0);
        }

        [Test] public void CompleteFlightKitIsPartOfReturningMass()
        {
            var s=plan.Stages[0];
            Assert.AreEqual(24+1.5+1.8,plan.ReturnKit,1e-6);
            Assert.IsTrue(s.IsReturned(s.Parts.First(p=>p.kind==K.Densimeter)));
            Assert.IsFalse(s.IsReturned(s.Parts.First(p=>p.kind==K.Gravimeter)));
        }

        [Test] public void AntennaUsesLineOfSightDistancePowerAndSimulatedTime()
        {
            var lab=Lab();
            Assert.AreEqual(LinkState.Ready,lab.Bus.Link.State);
            double j=lab.Bus.Charge;
            Assert.IsTrue(lab.Capture(K.Gravimeter));
            Assert.AreEqual(j-420,lab.Bus.Charge,1e-7);
            lab.QueueAll();
            lab.Advance(Site(),plan.Stages[0],false,false,false);
            Assert.AreEqual(0,lab.Active.uploaded);
            lab.Advance(Site(1),plan.Stages[0],false,false,false);
            Assert.AreEqual(112,lab.Active.uploaded,1e-5);
            Assert.AreEqual(j-420-95,lab.Bus.Charge,1e-6);
            lab.Advance(Site(2,100,-Station),plan.Stages[0],false,false,false);
            Assert.AreEqual(LinkState.Occulted,lab.Bus.Link.State);
            Assert.AreEqual(112,lab.Active.uploaded,1e-5);
            lab.Advance(Site(3,3e9),plan.Stages[0],false,false,false);
            Assert.AreEqual(LinkState.Range,lab.Bus.Link.State);
            Assert.AreEqual(0,lab.Archive.Points);
            lab.Advance(Site(4),plan.Stages[0],false,false,false);
            Assert.IsNull(lab.Active);
            Assert.AreEqual(4,lab.Archive.Points);
            Assert.AreEqual(1,lab.Sent);
        }

        [Test] public void PhysicalSampleRequiresReturnForFullScience()
        {
            var lab=Lab();
            lab.Advance(Site(1,10,id:"selena",mode:SiteMode.Ground),plan.Stages[0],false,false,false);
            Assert.True(lab.Capture(K.Sampler));
            Assert.False(lab.Capture(K.Sampler));
            var p=lab.Records[0];
            Assert.False(lab.Move(p));
            Assert.AreEqual(0,lab.Archive.Points);
            // Return to a clear communication window over the home world.
            lab.QueueAll();
            lab.Advance(Site(10),plan.Stages[0],false,false,false);
            var f=lab.Archive.Lookup(p.data.id);
            Assert.IsFalse(f.Material);
            Assert.True(lab.Archive.Study(p.data.id));
            Assert.AreEqual(16,lab.Archive.Points);
            lab.Advance(Site(11,60,mode:SiteMode.Water),plan.Stages[0],true,false,false);
            Assert.IsTrue(f.Material);
            Assert.False(f.Studied);
            Assert.True(lab.Archive.Study(p.data.id));
            Assert.False(lab.Archive.Study(p.data.id));
            Assert.AreEqual(64,lab.Archive.Points);
            Assert.AreEqual(1,lab.Archive.Items.Count);
        }

        [Test] public void EvacuationUsesOnlyFreeReturningSlotsAndPreservesRadioOffset()
        {
            var a=Lab();
            a.PreferRecorder=true;
            for(int i=0;i<14;i++)Assert.True(a.Capture(K.Gravimeter));
            a.QueueAll();
            a.Advance(Site(1),plan.Stages[0],false,false,false);
            var first=a.Records[0];
            double offset=first.uploaded;
            Assert.Greater(offset,0);
            Assert.AreEqual(14,a.Exposed);
            Assert.AreEqual(12,a.Secure());
            Assert.AreEqual(2,a.Exposed);
            Assert.AreEqual(0,a.Secure());
            a.Advance(Site(1),plan.Stages[1],true,false,false);
            Assert.AreEqual(2,a.Lost);
            Assert.AreEqual(12,a.Records.Count);
            Assert.AreEqual(0,a.Exposed);
            Assert.AreSame(first,a.Active);
            Assert.AreEqual(offset,a.Active.uploaded);
            Assert.AreEqual(K.Cabin,a.Bus.Find(first.carrier).kind);
        }

        [Test] public void IntactCarrierRequired()
        {
            var lab=Lab();
            lab.PreferRecorder=true;
            lab.Capture(K.Gravimeter);
            lab.Capture(K.Densimeter);
            Assert.AreEqual(K.Recorder,lab.Bus.Find(lab.Records[0].carrier).kind);
            Assert.True(lab.Move(lab.Records[1]));
            double fraction=lab.Bus.Charge/lab.Bus.Capacity;
            lab.Advance(Site(1),plan.Stages[1],false,false,false);
            Assert.AreEqual(1,lab.Lost);
            Assert.AreEqual(1,lab.Records.Count);
            lab.Advance(Site(2),plan.Stages[1],true,false,false);
            Assert.AreEqual(8*3600*fraction,lab.Bus.Charge,1e-6);
            Assert.IsNull(lab.Bus.First(K.Gravimeter));
            Assert.IsNotNull(lab.Bus.First(K.Densimeter));
            lab.Advance(Site(3,60,mode:SiteMode.Water),plan.Stages[1],true,true,false);
            Assert.AreEqual(2,lab.Lost);
            Assert.AreEqual(0,lab.Archive.Points);
            Assert.False(lab.Capture(K.Sampler));
        }

        [Test] public void SurvivingWaterLandingReturnsDataAndNewWaterSample()
        {
            var lab=Lab();
            lab.Capture(K.Gravimeter);
            lab.Advance(Site(30,2,mode:SiteMode.Water),plan.Stages[1],true,false,false);
            Assert.True(lab.Archive.Items[0].Returned);
            Assert.True(lab.Capture(K.Sampler));
            Assert.True(lab.Archive.Items[1].Material);
            Assert.AreEqual(20,lab.Archive.Points);
            Assert.AreEqual(2,lab.Recovered);
        }

        [Test] public void DayNightAndWingTracking()
        {
            var lab=Lab();
            var b=Site();
            var n=math.mul(math.transpose(b.Frame["elyria"].Rotation.Axes),b.Light.Direction);
            lab.Advance(Site(1,200000,n),plan.Stages[0],false,false,false);
            Assert.True(lab.Extend(true));
            Assert.Zero(lab.Bus.Generation);
            lab.Advance(Site(6,200000,n),plan.Stages[0],false,false,false);
            Assert.Greater(lab.Bus.Generation,0);
            Assert.LessOrEqual(lab.Bus.Generation,2*4.8*.28*lab.Site.Light.Flux);
            lab.Advance(Site(7,200000,-n),plan.Stages[0],false,false,false);
            Assert.AreEqual(0,lab.Bus.Generation,1e-7);
            Assert.AreEqual(0,ScienceReading.Measure(K.Radiometer,lab.Site,default).value,1e-7);
            var fast=new ScienceSite(b.Frame,system.Index("elyria"),
                new Cartesian(b.Local.Position,b.Local.Velocity+new double3(500,0,0)),b.Attitude);
            var flight=Lab();
            Assert.True(flight.Extend(true));
            flight.Advance(fast,plan.Stages[0],false,false,false);
            Assert.IsFalse(flight.Bus.Deployed);
            Assert.False(flight.Extend(true));
        }

        [Test] public void BatteryEmptyStopsAcquisitionAndTransmission()
        {
            var lab=Lab(ship:Ship(false));
            for(int i=0;i<160;i++)
            {
                Assert.True(lab.Capture(K.Densimeter));
                if(i<159)lab.Discard(lab.Records[0]);
            }
            Assert.False(lab.Capture(K.Densimeter));
            lab.QueueAll();
            Assert.AreEqual(0,lab.Bus.Charge,1e-6);
            lab.Advance(Site(30),plan.Stages[0],false,false,false);
            Assert.AreEqual(0,lab.Active.uploaded,1e-6);
            Assert.Zero(lab.Archive.Points);
        }

        [Test] public void SaveResumeOneTransmissionNoDoubleCredit()
        {
            string file=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".test");
            try
            {
                var lab=Lab(new ResearchArchive(file));
                lab.Relay=true;
                lab.Capture(K.Gravimeter);
                lab.Series(K.Gravimeter,10);
                lab.Advance(Site(1),plan.Stages[0],false,false,false);
                string json=lab.Save();
                Assert.Throws<InvalidDataException>(()=>Lab(saved:json+"x"));
                for(int attempt=0;attempt<2;attempt++)
                {
                    var copy=new SciencePayload(new ResearchArchive(file),Station,null,Site(1),plan.Stages[0],saved:json);
                    Assert.IsTrue(copy.Automatic);
                    Assert.AreEqual(lab.Active.uploaded,copy.Active.uploaded,1e-5);
                    Assert.AreEqual(lab.Bus.Charge,copy.Bus.Charge,1e-5);
                    copy.Advance(Site(2),plan.Stages[0],false,false,false);
                    copy.Archive.Study(copy.Records[0].data.id);
                    Assert.AreEqual(8,copy.Archive.Points);
                }
                var history=new ResearchArchive(file);
                Assert.IsNull(history.Error);
                Assert.AreEqual(1,history.Items.Count);
                Assert.AreEqual(8,history.Points);
                var other=Lab(history);
                other.Capture(K.Gravimeter);
                other.QueueAll();
                other.Advance(Site(5),plan.Stages[0],false,false,false);
                history.Study(other.Records[0].data.id);
                Assert.AreEqual(2,history.Items.Count);
                Assert.AreEqual(8,history.Points);
                File.AppendAllText(file,"cut");
                Assert.IsNotNull(new ResearchArchive(file).Error);
            }
            finally{if(File.Exists(file))File.Delete(file);}
        }


        [Test] public void SkyMatchesEphemerisForEveryTargetAndRejectsOcclusion()
        {
            var a=Site(-17000,200);
            for(int i=0;i<system.Count;i++)
            {
                if(i==a.Primary)continue;
                var body=a.Frame[i];
                var vector=body.Position-a.Frame[a.Primary].Position-a.Local.Position;
                var sky=new ScienceSky(a,i);
                var site=new SolarSite(a.FixedUp,math.length(a.Local.Position));
                var reference=site.Observe(a.Frame[a.Primary],body);
                Assert.AreEqual(math.length(vector),sky.Range,1e-4);
                Assert.AreEqual(reference.Diameter,sky.Direction.Diameter,1e-12);
                Assert.AreEqual(reference.Azimuth,sky.Direction.Azimuth,1e-12);
                if(sky.Obstacle!=null)
                {
                    Assert.Throws<InvalidOperationException>(()=>ScienceReading.Measure(K.Telescope,a,default,i));
                    continue;
                }
                var shot=ScienceReading.Measure(K.Telescope,a,default,i);
                Assert.AreEqual(body.Body.Id,shot.target);
                Assert.AreEqual(2*math.degrees(math.asin(body.Body.Radius/sky.Range)),shot.value,1e-9);
            }
            int target=ScienceSky.Next(a,-1,1,true);
            Assert.IsNull(new ScienceSky(a,target).Obstacle);
            var night=Site(-17000,90000,math.mul(math.transpose(a.Frame[a.Primary].Rotation.Axes),-a.Light.Direction));
            Assert.AreEqual(a.Body.Name,new ScienceSky(night,0).Obstacle);
        }

        [Test] public void PairedInvestigationNeedsStudyAndKeepsEvidence()
        {
            var lab=Lab();
            lab.Advance(Site(0,40),plan.Stages[0],false,false,false);
            lab.Relay=true;
            lab.Capture(K.Densimeter);
            lab.Advance(Site(5,400),plan.Stages[0],false,false,false);
            lab.Capture(K.Densimeter);
            lab.Advance(Site(10,500),plan.Stages[0],false,false,false);
            lab.Capture(K.Densimeter);
            lab.Advance(Site(15,600),plan.Stages[0],false,false,false);
            var book=lab.Archive;
            var question=book.Projects.Single(x=>x.Sensor==K.Densimeter);
            Assert.AreEqual(0,question.Progress);
            Assert.IsTrue(book.Study(book.Items[1].Data.id));
            Assert.AreEqual(1,question.Progress);
            Assert.IsTrue(book.Study(book.Items[0].Data.id));
            Assert.IsTrue(question.Complete);
            Assert.AreEqual(6+question.Reward,book.Points);
            Assert.IsTrue(book.Study(book.Items[2].Data.id));
            Assert.AreEqual(6+question.Reward,book.Points);
            Assert.AreEqual(book.Items[1].Data.id,question.Second.id);
            Assert.AreEqual(book.Points,book.Items.Sum(x=>x.Total));
            Assert.IsNotEmpty(question.Conclusion);
        }

        [Test] public void NewSiteSameHeightKeepsDensityAndMeasuresRealWind()
        {
            var a=Site(500,1325);
            var b=Site(500,1325,PlanetAtlas.Direction(42,-30));
            var da=ScienceReading.Measure(K.Densimeter,a,default);
            var db=ScienceReading.Measure(K.Densimeter,b,default);
            Assert.AreEqual(da.value,db.value,1e-10);
            Assert.AreNotEqual(Experiment.Topic(da),Experiment.Topic(db));
            var w=ScienceReading.Measure(K.Anemometer,b,default);
            var east=new SolarSite(b.FixedUp,math.length(b.Local.Position)).East;
            Assert.AreEqual(math.dot(math.mul(b.Frame["elyria"].Rotation.Axes,east),b.Air.Wind),w.aux,1e-9);
            Assert.Greater(math.length(a.Air.Wind-b.Air.Wind),.01);
        }

        [Test] public void ProgramsOnlyScheduleInstalledInstrumentsAndCanStopWithoutErasingData()
        {
            var a=Lab();
            Assert.AreEqual(1,ScienceProgram.Air.Apply(a,false));
            a.Advance(Site(5),plan.Stages[0],false,false,false);
            Assert.AreEqual(K.Densimeter,a.Records.Single().data.kind);
            Assert.False(a.Records[0].pending);
            Assert.AreEqual(1,ScienceProgram.Orbit.Apply(a,true));
            Assert.AreEqual(60,a.Interval(K.Gravimeter));
            Assert.AreEqual(0,a.Interval(K.Densimeter));
            Assert.True(a.Relay);
            a.StopAll();
            Assert.False(a.Automatic);
            Assert.AreEqual(1,a.Records.Count);
        }

        [Test] public void IndependentSchedulesSurviveSavesAndDetachSeparately()
        {
            var lab=Lab();
            lab.Series(K.Gravimeter,3);
            lab.Series(K.Densimeter,5);
            for(int i=1;i<=7;i++)lab.Advance(Site(i),plan.Stages[0],false,false,false);
            var resumed=new SciencePayload(lab.Archive,Station,null,Site(7),plan.Stages[0],saved:lab.Save());
            for(int i=8;i<=15;i++)resumed.Advance(Site(i),plan.Stages[0],false,false,false);
            Assert.AreEqual(5,resumed.Records.Count(x=>x.data.kind==K.Gravimeter));
            Assert.AreEqual(3,resumed.Records.Count(x=>x.data.kind==K.Densimeter));
            resumed.Advance(Site(16),plan.Stages[1],true,false,false);
            Assert.AreEqual(5,resumed.Interval(K.Densimeter));
            Assert.Zero(resumed.Interval(K.Gravimeter));
        }

        [Test] public void NeverRecycleUndeliveredOrPhysicalPackets()
        {
            var lab=Lab();
            lab.Advance(Site(1),plan.Stages[1],true,false,false);
            for(int i=0;i<12;i++)Assert.True(lab.Capture(K.Densimeter));
            Assert.IsFalse(lab.Capture(K.Densimeter));
            var first=lab.Records[0];
            var second=lab.Records[1];
            lab.Queue(first,true);
            lab.Advance(Site(7),plan.Stages[1],true,false,false);
            Assert.True(first.sent);
            Assert.True(lab.Capture(K.Densimeter));
            Assert.AreEqual(second,lab.Records[0]);
            Assert.AreEqual(12,lab.Records.Count);
            Assert.NotNull(lab.Archive.Lookup(first.data.id));
            Assert.False(lab.Capture(K.Densimeter));
        }

        [Test] public void InterruptedTransferNeverDeliversAfterDestruction()
        {
            var lab=Lab();
            lab.Relay=true;
            Assert.IsTrue(lab.Capture(K.Gravimeter));
            lab.Advance(Site(1),plan.Stages[0],false,false,false);
            Assert.Greater(lab.Active.uploaded,0);
            lab.Advance(Site(2),plan.Stages[0],false,true,false);
            Assert.AreEqual(0,lab.Archive.Points);
            Assert.IsEmpty(lab.Records);
            Assert.AreEqual(1,lab.Lost);
        }

        [Test] public void SeriesPausesAndTracksChangesInHeight()
        {
            var lab=Lab();
            lab.Series(K.Densimeter,5);
            for(int i=0;i<=30;i++)lab.Advance(Site(i,500*i),plan.Stages[0],false,false,false);
            Assert.AreEqual(6,lab.Records.Count);
            for(int i=1;i<6;i++)Assert.Less(lab.Records[i].data.value,lab.Records[i-1].data.value);
            for(int i=0;i<50;i++)lab.Advance(Site(30,15000),plan.Stages[0],false,false,false);
            Assert.AreEqual(6,lab.Records.Count);
            Assert.AreNotEqual(Experiment.Topic(lab.Records[0].data),Experiment.Topic(lab.Records[5].data));
        }
    }
}

using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class PlanetSurveyTests
    {
        CelestialSystem system;
        VehicleStage stage;
        ResearchArchive history;
        SciencePayload lab;

        [OneTimeSetUp]
        public void Craft()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            int t=w.Add(K.TankL);
            w.Add(K.MotorL);
            void Install(K kind,int angle)
            {
                w.Selected=t;w.Add(kind,Mount.Side,1,angle);
            }
            Install(K.Battery,0);
            Install(K.Radar,180);
            Install(K.Whip,90);
            Install(K.Thermometer,270);
            stage=VehiclePlan.Compile(w.Drawing).Stages[0];
        }

        ScienceSite Site(int seconds,double longitude=0,double h=1500)
        {
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(seconds));
            var body=date["elyria"];
            var axis=new double3(0,1,0);
            var v=VenetsRelief.Up;
            double angle=math.radians(longitude);
            var u=v*math.cos(angle)+math.cross(axis,v)*math.sin(angle)+axis*(v.y*(1-math.cos(angle)));
            var r=math.mul(body.Rotation.Axes,u)*(body.Body.Radius+h);
            return new ScienceSite(date,system.Index("elyria"),new Cartesian(r,math.cross(body.Rotation.Spin,r)),double3x3.identity);
        }

        SciencePayload Vessel(ScienceSite start,string saved=null)=>
            new(history,VenetsRelief.Up,n=>new Survey(2,1,1,2,6,27+14*n.x,3),start,stage,saved:saved);

        [SetUp] public void Reset(){history=new ResearchArchive();lab=Vessel(Site(0));}
        void Fly(int s,double degrees=0,double h=1500)=>lab.Advance(Site(s,degrees,h),stage,false,false,false);

        [Test] public void AllCentresRoundTripAndShareSeamAndPoles()
        {
            double squareDegrees=0;
            for(int i=0;i<SurveyGrid.Count;i++)
            {
                SurveyGrid.Bounds(i,out double a,out double b,out double h,out double w);
                Assert.AreEqual(i,SurveyGrid.Index(a+h/2,b+w/2));
                squareDegrees+=w*h;
            }
            Assert.AreEqual(360*180,squareDegrees,1e-6);
            Assert.AreEqual(SurveyGrid.Index(17,180),SurveyGrid.Index(17,-180));
            Assert.AreEqual(SurveyGrid.Index(90,-85),SurveyGrid.Index(90,85));
            Assert.AreEqual(SurveyGrid.Index(-90,38),SurveyGrid.Index(-90,161));
            Assert.Throws<ArgumentOutOfRangeException>(()=>SurveyGrid.Index(94,57));
        }

        [Test] public void AutomaticScanUsesPowerOnlyForNewGroundAndNeedsNoTarget()
        {
            double charge=lab.Bus.Charge;
            Assert.True(lab.MapNewAreas(K.Radar,true));
            Fly(0);
            Assert.IsEmpty(lab.Records);
            Fly(2);
            Fly(90);
            Assert.AreEqual(1,lab.Records.Count);
            Assert.AreEqual(charge-Experiment.For(K.Radar).Joules,lab.Bus.Charge,1e-6);
            Fly(92,14);
            Fly(94);
            Assert.AreEqual(2,lab.Records.Count);
            Assert.IsEmpty(history.Items);
            Assert.True(lab.MapNewAreas(K.Radar,false));
            Fly(96,42);
            Assert.AreEqual(2,lab.Records.Count);
            Assert.False(lab.Automatic);
        }

        [Test] public void ScanPersistsAndLossReleasesUnsentCell()
        {
            lab.MapNewAreas(K.Radar,true);Fly(3);
            lab=Vessel(Site(3),lab.Save());
            Assert.True(lab.Mapping(K.Radar));
            Fly(9);
            Assert.AreEqual(1,lab.Records.Count);
            lab.Discard(lab.Records.Single());
            Assert.False(lab.Visited(K.Radar));
            Fly(11);
            Assert.AreEqual(1,lab.Records.Count);
            var chart=new PlanetSurvey("elyria",K.Radar);
            chart.Rebuild(history,lab);
            Assert.AreEqual(1,chart.OnBoard);
            Assert.AreEqual(0,chart.Received);
            lab.Advance(Site(12),stage,false,true,false);
            chart.Rebuild(history,lab);
            Assert.Zero(chart.Total);
            Assert.False(lab.Mapping(K.Radar));
        }

        [Test] public void TransmissionMovesEvidenceOnceAndNextVesselSkipsIt()
        {
            lab.Relay=true;
            lab.MapNewAreas(K.Radar,true);Fly(2);Fly(35);
            Assert.AreEqual(1,history.Items.Count);
            var chart=new PlanetSurvey("elyria",K.Radar);
            chart.Rebuild(history,lab);
            Assert.AreEqual(1,chart.Received);
            Assert.Zero(chart.OnBoard);
            Assert.AreEqual(history.Items.Single().Data.aux,chart.High);
            Assert.False(chart[chart.Latest].OnBoard);
            lab=Vessel(Site(36));
            lab.MapNewAreas(K.Radar,true);
            lab.MapNewAreas(K.Thermometer,true);
            Fly(40);
            Assert.AreEqual(K.Thermometer,lab.Records.Single().data.kind);
            chart=new PlanetSurvey("elyria",K.Thermometer);
            chart.Rebuild(history,lab);
            Assert.AreEqual(lab.Site.Air.Temperature-273.15,chart.Low,1e-7);
        }

        [Test] public void MissedAltitudeWindowIsNotPaintedAndDoesNotSpendPower()
        {
            lab.MapNewAreas(K.Radar,true);
            double charge=lab.Bus.Charge;
            Fly(9,35,300000);
            Assert.IsEmpty(lab.Records);
            Assert.AreEqual(charge,lab.Bus.Charge);
            Fly(19,35,150000);
            Assert.AreEqual(1,lab.Records.Count);
            lab.MapNewAreas(K.Thermometer,true);
            Fly(21,36,150000);
            Assert.AreEqual(1,lab.Records.Count);
        }

        [Test] public void ChartNeverInventsReturnsOrConflatesWaterWithSlope()
        {
            var a=ScienceReading.Measure(K.Radar,Site(6),new Survey(0,0,0,0,0,0,0));
            var b=ScienceReading.Measure(K.Radar,Site(3),new Survey(2,1,1,1,6,70,12));
            foreach(var r in new[]{a,b})
            {
                r.id=Guid.NewGuid().ToString("N");r.flight=Guid.NewGuid().ToString("N");
                Assert.True(history.Receive(r,false));
            }
            var h=new PlanetSurvey("elyria",K.Radar);
            var s=new PlanetSurvey("elyria",K.Radar,true);
            h.Rebuild(history);s.Rebuild(history);
            Assert.AreEqual(2,h.Received);
            Assert.AreEqual(1,h.Occupied.Count);
            Assert.Zero(h.Low);
            Assert.AreEqual(1,s.Received);
            Assert.AreEqual(12,s.High);
            var other=new PlanetSurvey("selena",K.Radar);
            other.Rebuild(history);
            Assert.Zero(other.Total);
            Assert.AreEqual(-1,other.Latest);
        }

        [Test] public void FullMemoryIsSafeAndManualSequenceKeepsItsOwnCadence()
        {
            Assert.False(lab.MapNewAreas(K.Sampler,true));
            lab.Series(K.Thermometer,30);
            Assert.False(lab.MapNewAreas(K.Thermometer,true));
            Assert.AreEqual(30,lab.Interval(K.Thermometer));
            lab.StopAll();
            lab.MapNewAreas(K.Radar,true);
            for(int i=1;i<=16;i++)Fly(i*2,9*i);
            Assert.AreEqual(12,lab.Records.Count);
            Assert.True(lab.Records.All(p=>!p.sent));
            Assert.False(lab.Visited(K.Radar));
            lab.Discard(lab.Records[0]);
            Fly(34,144);
            Assert.True(lab.Visited(K.Radar));
        }
    }
}

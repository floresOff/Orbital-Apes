using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class RadarSurveyTests
    {
        const double Radius=1200000;
        const double OneDegree=Radius*Math.PI/180;
        ResearchArchive book;
        string flight;

        [SetUp] public void Start()
        {
            book=new ResearchArchive();
            flight=Guid.NewGuid().ToString("N");
        }

        ScienceReading Spot(double lon,int water=1,double height=5,double slope=2,K kind=K.Radar)
        {
            var r=new ScienceReading{
                id=Guid.NewGuid().ToString("N"),flight=flight,body="elyria",name="Элирия",
                revision=CelestialSystem.AurelisRevision,mode=SiteMode.Flight,model=PlanetScienceProfile.Model,
                surveyed=true,kind=kind,water=water,region=water==1?1:0,waterDepth=-1,
                latitude=0,longitude=lon,value=300-height,aux=height,third=slope,altitude=300
            };
            Assert.True(book.Receive(r,false),book.Error);
            return r;
        }

        [TestCase(0,0,0,1,90)]
        [TestCase(0,0,0,-1,270)]
        [TestCase(-1,15,0,15,0)]
        [TestCase(1,15,0,15,180)]
        [TestCase(0,179.75,0,-179.25,90)]
        [TestCase(0,-179.75,0,179.25,270)]
        public void DegreesFollowIncreasingLongitude(double lat,double lon,double lat2,double lon2,double heading)
        {
            var l=new SurfaceLeg(lat,lon,lat2,lon2,Radius);
            Assert.AreEqual(OneDegree,l.Metres,1e-7);
            Assert.AreEqual(heading,l.AzimuthDegrees.Value,1e-8);
            Assert.AreEqual(l.Metres,Math.Sqrt(l.East*l.East+l.North*l.North),1e-7);
            Assert.True(l.Projectable);
        }

        [Test] public void PolesAntipodesAndRepeatedPositionsHaveNoFalseBearing()
        {
            var same=new SurfaceLeg(0,-180,0,180,Radius);
            Assert.Zero(same.Metres);
            Assert.IsNull(same.AzimuthDegrees);
            Assert.True(same.Projectable);
            var pole=new SurfaceLeg(90,75,60,-104,Radius);
            Assert.AreEqual(30*OneDegree,pole.Metres,1e-7);
            Assert.Null(pole.AzimuthDegrees);
            var otherSide=new SurfaceLeg(34,15,-34,-165,Radius);
            Assert.Null(otherSide.AzimuthDegrees);
            Assert.False(otherSide.Projectable);
            Assert.AreEqual(Radius*Math.PI,otherSide.Metres,1e-6);
            var north=new SurfaceLeg(67,36,90,120,Radius);
            Assert.AreEqual(0,north.AzimuthDegrees.Value,1e-9);
        }

        [Test] public void SubmetreDistanceIsRetained()
        {
            var l=new SurfaceLeg(0,0,0,0.12/OneDegree,Radius);
            Assert.AreEqual(.12,l.Metres,1e-9);
            Assert.AreEqual(.12,l.East,1e-9);
            Assert.AreEqual(0,l.North,1e-9);
        }

        [Test] public void RejectsInvalidCoordinatesAndMissingMeasurements()
        {
            Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceLeg(double.NaN,7,0,0,Radius));
            Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceLeg(90.1,7,0,0,Radius));
            Assert.Throws<ArgumentOutOfRangeException>(()=>new SurfaceLeg(0,0,0,0,-1));
            Assert.Throws<ArgumentException>(()=>new RadarSurvey(book,"none",Radius));
            var other=Spot(0,kind:K.Densimeter);
            Assert.False(book.Notebook.Mark(other.id));
            Assert.False(book.Notebook.Mark("unknown"));
            Assert.Throws<ArgumentException>(()=>new RadarSurvey(book,other.id,Radius));
        }

        [Test] public void MeasuredNeighbourhoodSeparatesSeaLakeAndLand()
        {
            var a=Spot(0);
            Spot(18/OneDegree,1,15,6);
            Spot(38/OneDegree,1,140,21);
            Spot(19/OneDegree,0,0,0);
            Spot(21/OneDegree,2,70,0);
            Spot(1/OneDegree,kind:K.Densimeter);
            var s=new RadarSurvey(book,a.id,Radius);
            Assert.AreEqual(5,s.Points.Count);
            Assert.AreEqual(3,s.Dry);
            Assert.AreEqual(1,s.Ocean);
            Assert.AreEqual(1,s.Lakes);
            var v=new RadarSurvey.Vicinity(s,s.Origin,25);
            Assert.AreEqual(2,v.Dry);
            Assert.AreEqual(2,v.Water);
            Assert.AreEqual(6,v.Steepest);
            Assert.AreEqual(5,v.Lowest);
            Assert.AreEqual(15,v.Highest);
            Assert.AreEqual(21,v.Farthest,1e-6);
            Assert.AreEqual(21,new RadarSurvey.Vicinity(s,1,25).Steepest);
            Assert.Throws<ArgumentOutOfRangeException>(()=>new RadarSurvey.Vicinity(s,0,double.NaN));
        }

        [Test] public void RepeatedSoundingsOverOnePointHaveNoFootprint()
        {
            var a=Spot(-83,0);
            Spot(-83,0);
            var s=new RadarSurvey(book,a.id,Radius);
            var v=new RadarSurvey.Vicinity(s,0,500);
            Assert.Zero(s.Span);
            Assert.Zero(v.Farthest);
            Assert.AreEqual(2,v.Water);
            Assert.Zero(v.Dry);
        }

        [Test] public void PageAndFlightAreIndependentFiltersWithoutCredit()
        {
            var a=Spot(8);Spot(9);
            flight=Guid.NewGuid().ToString("N");
            var c=Spot(11);
            int before=book.Points;
            var page=book.Notebook.Save(null,"Озеро","",firstReading:a.id);
            Assert.True(book.Notebook.Link(page.Id,c.id,true));
            page=book.Notebook.Find(page.Id);
            var one=new RadarSurvey(book,a.id,Radius,true);
            var two=new RadarSurvey(book,a.id,Radius,page:page);
            Assert.AreEqual(2,one.Points.Count);
            Assert.AreEqual(-1,one.IndexOf(c.id));
            Assert.AreEqual(c.id,two.Points.Last().Data.id);
            Assert.AreEqual(2,two.Points.Count);
            Assert.AreEqual(3,two.Points.Last().Number);
            Assert.AreEqual(before,book.Points);
            Assert.True(book.Items.All(f=>!f.Studied));
        }

        [Test] public void WaypointSurvivesPageChangesAndReloadWithoutChangingJournal()
        {
            var dir=Path.Combine(Path.GetTempPath(),"OA-field-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file=Path.Combine(dir,"a.log");
                book=new ResearchArchive(file);
                var a=Spot(8);
                var page=book.Notebook.Save(null,"Маршрут","",firstReading:a.id);
                byte[] original=File.ReadAllBytes(file);
                Assert.True(book.Notebook.Mark(a.id));
                Assert.True(book.Notebook.Pin(page.Id));
                Assert.True(book.Notebook.Remove(page.Id));
                var copy=new ResearchArchive(file);
                Assert.AreEqual(a.id,copy.Notebook.Waypoint.id);
                Assert.False(book.Notebook.Mark("x"));
                Assert.AreEqual(a.id,book.Notebook.Waypoint.id);
                Assert.True(copy.Notebook.Mark(null));
                Assert.False(book.Notebook.Mark(null));
                Assert.True(book.Notebook.ReadOnly);
                Assert.AreEqual(a.id,book.Notebook.Waypoint.id);
                Assert.IsNull(new ResearchArchive(file).Notebook.Waypoint);
                CollectionAssert.AreEqual(original,File.ReadAllBytes(file));
            }
            finally{Directory.Delete(dir,true);}
        }
    }
}

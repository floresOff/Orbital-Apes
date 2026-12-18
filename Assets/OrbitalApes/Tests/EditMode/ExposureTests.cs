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
    // Colour and ID buffers in these unit tests are synthetic. PlayMode
    // exercises the actual URP camera with the cockpit, ground and star.
    public sealed class ExposureTests
    {
        static readonly double3 Station=VenetsRelief.Up;
        static readonly OpticalTrain Train=OpticalTrain.For(K.PanCamera);
        CelestialSystem system;
        VehiclePlan plan;
        int eye,host,sun,moon;
        byte[] jpg;

        [OneTimeSetUp] public void Make()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            host=system.Index("elyria");sun=system.Index("aurelis");moon=system.Index("selena");
            var w=new VehicleWorkshop();
            int computer=w.Add(K.FlightComputer);
            eye=w.Add(K.PanCamera,Mount.Side);
            w.Selected=computer;w.Add(K.Whip,Mount.Side,1,180);
            w.Selected=computer;w.Add(K.TankS);w.Add(K.MotorS);
            plan=VehiclePlan.Prepare(w.Drawing);
            var image=new Texture2D(Train.Width,Train.Height,TextureFormat.RGB24,false);
            var pixels=new Color32[Train.Width*Train.Height];
            Array.Fill(pixels,new Color32(10,36,117,255));
            image.SetPixels32(pixels);image.Apply();
            jpg=image.EncodeToJPG(90);
            UnityEngine.Object.DestroyImmediate(image);
        }

        ScienceSite At(int seconds,SiteMode mode=SiteMode.Flight)
        {
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(seconds));
            var body=date[host];
            var r=math.mul(body.Rotation.Axes,Station)*(body.Body.Radius+100);
            return new ScienceSite(date,host,new Cartesian(r,math.cross(body.Rotation.Spin,r)),double3x3.identity,mode);
        }
        VehicleStage Deck=>plan.Stages[0];
        SciencePayload Lab(ResearchArchive a=null,string saved=null)=>new(a??new ResearchArchive(),Station,null,At(0),Deck,saved:saved);
        static LensPose Point(SciencePayload p)=>new(p.Site,default,0,-90);
        ExposureMeter Plate(int diameter,int main,int second=-1)
        {
            var m=new ExposureMeter(system.Count,Train);
            for(int y=0;y<Train.Height;y++)
            for(int x=0;x<Train.Width;x++)
            {
                bool inside=math.abs(x-Train.Width/2)*2<=diameter && math.abs(y-Train.Height/2)*2<=diameter;
                m.Add(x,y,inside?main:second,new Color32(10,36,117,255));
            }
            return m;
        }
        bool Shoot(SciencePayload p,int d=90)=>p.Expose(eye,0,Point(p),Plate(d,host),jpg);

        [Test] public void ApertureAndSamplingAcrossFivePhysicalInstruments()
        {
            var all=PartSpec.All.Where(x=>OpticalTrain.Fits(x.Kind)).ToArray();
            Assert.AreEqual(5,all.Length);
            foreach(var spec in all)
            {
                var t=OpticalTrain.For(spec.Kind);
                Assert.AreEqual(t.First,t.Focal(0));
                Assert.AreEqual(t.Last,t.Focal(OpticalTrain.Stops),1e-8);
                Assert.AreEqual(t.Joules,Experiment.For(t.Kind).Joules);
                for(int i=1;i<=OpticalTrain.Stops;i++)
                {
                    Assert.Less(t.WidthRad(i),t.WidthRad(i-1));
                    Assert.Less(t.PixelScale(i),t.PixelScale(i-1));
                    Assert.GreaterOrEqual(t.Limit(i),t.Rayleigh);
                    Assert.GreaterOrEqual(t.Limit(i),2*t.Pitch(i));
                }
            }
        }

        [Test] public void RealPixelEvidenceWinsOverSelectedObject()
        {
            var a=Lab();
            var pose=new LensPose(a.Site,default,0,0,sun);
            var chart=Plate(30,moon,host).Read(pose,eye,0);
            Assert.AreEqual("selena",chart.Main.id);
            Assert.False(chart.Includes("aurelis"));
            Assert.True(chart.Includes("elyria"));
            Assert.False(chart.footprint);
            Assert.That(chart.Main.pixels,Is.EqualTo(961));
            Assert.Greater(chart.Main.distance,0);
            Assert.That(chart.Main.lit,Is.InRange(0,1));
            Assert.Null(Plate(2,sun).Read(pose,eye,0).Main);
            Assert.That(math.dot(pose.Forward,math.normalize(pose.To(sun))),Is.EqualTo(1).Within(1e-12));
            var local=pose.Project(pose.Ray(-.3,.16));
            Assert.AreEqual(-.3,local.x/local.z,1e-9);
            Assert.AreEqual(.16,local.y/local.z,1e-9);
        }

        [Test] public void EmptyFrameKeepsImageButAwardsNoScience()
        {
            var a=Lab();
            Assert.True(a.Expose(eye,0,Point(a),Plate(0,-1),jpg));
            a.QueueAll();
            a.Advance(At(6),Deck,false,false,false);
            Assert.True(a.Archive.Study(a.Records[0].data.id));
            Assert.Zero(a.Archive.Points);
            Assert.True(a.Archive.Items[0].Data.HasImage);
        }

        [Test] public void AFrameConsumesEnergyAndBandwidthAndSurvivesAFlightSave()
        {
            var a=Lab();
            double start=a.Bus.Charge;
            Assert.True(Shoot(a),a.Message);
            var item=a.Records.Single();
            var r=item.data;
            Assert.AreEqual(start-Train.Joules,a.Bus.Charge,1e-6);
            Assert.True(r.Image.footprint);
            Assert.AreEqual(a.Site.Latitude,r.Image.latitude,.00001);
            Assert.AreEqual(a.Site.Longitude,r.Image.longitude,.00001);
            Assert.GreaterOrEqual(item.Size*1024,jpg.Length);
            Assert.AreEqual(Train.Width,r.Image.width);
            Assert.Zero(a.Archive.Items.Count);
            var again=Lab(a.Archive,a.Save());
            var record=again.Records.Single().data;
            Assert.That(again.Archive.Photos.Read(record.Image),Is.EqualTo(jpg));
            Assert.IsFalse(again.Archive.Study(record.id));
            again.QueueAll();
            again.Advance(At(4),Deck,false,false,false);
            Assert.True(again.Records.Single().sent);
            Assert.True(again.Archive.Study(record.id));
            Assert.Greater(again.Archive.Points,0);
        }

        [Test] public void FreshDetailsImproveCreditRepeatedShuttersCannotFarmIt()
        {
            var a=Lab();
            int Take(int n)
            {
                Assert.True(Shoot(a,n),a.Message);
                var r=a.Records.Last().data;
                Assert.True(a.Archive.Receive(r,false));
                Assert.True(a.Archive.Study(r.id));
                return a.Archive.Points;
            }
            int low=Take(10);
            Assert.Greater(low,0);
            Assert.AreEqual(low,Take(12));
            int high=Take(92);
            Assert.Greater(high,low);
            Assert.AreEqual(high,Take(92));
            Assert.AreEqual(1,a.Archive.Topics);
            Assert.AreEqual(0,a.Archive.Projects.Sum(f=>f.Progress));
        }

        [Test] public void StaleOrInvalidExposuresDoNotSpendOrWrite()
        {
            var a=Lab();
            double start=a.Bus.Charge;
            Assert.False(a.Expose(eye,0,Point(Lab()),Plate(6,sun),jpg));
            Assert.False(a.Expose(eye,0,Point(a),Plate(6,sun),new byte[]{1,2,3}));
            Assert.False(a.Expose(eye,9,Point(a),Plate(6,sun),jpg));
            Assert.False(a.Expose(83493,0,Point(a),Plate(6,sun),jpg));
            Assert.AreEqual(start,a.Bus.Charge);
            Assert.Zero(a.Records.Count);
        }

        [Test] public void MeasuringAcrossACroppedFieldUsesRaysAndNotAFixedPixelMultiplier()
        {
            var left=new double2(0,.5);
            var right=new double2(1,.5);
            var across=new OpticalRuler(Train,0,left,right);
            Assert.AreEqual(Train.Width,across.Pixels);
            Assert.AreEqual(Train.WidthRad(0),across.Angle,1e-12);
            Assert.AreEqual(2*math.sin(Train.WidthRad(0)*.5)*100,across.LimbDiameter(100),1e-11);
            double centre=new OpticalRuler(Train,0,new double2(.4,.5),new double2(.6,.5)).Angle;
            double offset=new OpticalRuler(Train,0,left,new double2(.2,.5)).Angle;
            Assert.Less(offset,centre);
            Assert.IsFalse(new OpticalRuler(Train,2,left,left).Resolved);
            Assert.Throws<ArgumentOutOfRangeException>(()=>new OpticalRuler(Train,0,new double2(-1,0),left));
            Assert.Throws<ArgumentOutOfRangeException>(()=>across.LimbDiameter(double.NaN));
        }

        [Test] public void VisibleBodyIndexIncludesSecondaryAndDeduplicatesDeliveredFrames()
        {
            var a=Lab();
            Assert.True(a.Expose(eye,0,Point(a),Plate(32,moon,host),jpg));
            var first=a.Records.Single().data;
            Assert.True(a.Archive.Receive(first,false));
            a.Advance(At(1),Deck,false,false,false);
            Assert.True(a.Expose(eye,1,Point(a),Plate(0,-1),jpg));
            var empty=a.Records.Last().data;
            var index=new ExposureIndex(a.Archive,a);
            Assert.AreEqual(2,index.All.Count);
            Assert.AreEqual(empty.id,index.All[0].Reading.id);
            Assert.AreEqual(first.id,index.Select(null,null,false,true)[0].Reading.id);
            Assert.AreEqual(first.id,index.Select("selena",K.PanCamera,false,false).Single().Reading.id);
            Assert.AreEqual(first.id,index.Select("elyria",null,false,false).Single().Reading.id);
            Assert.AreEqual(empty.id,index.Select("",null,false,false).Single().Reading.id);
            Assert.AreEqual(empty.id,index.Select(null,null,true,false).Single().Reading.id);
            Assert.IsEmpty(index.Select(null,K.Telescope,false,false));
            Assert.AreEqual(1,new ExposureIndex(a.Archive,null).All.Count);
            Assert.IsFalse(first.SameChannel(new ScienceReading{kind=first.kind,body=first.body,target=first.target}));
        }

        [Test] public void FileChecksumsAndIndependentProgrammes()
        {
            var file=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")+".test");
            string picture=null;
            try
            {
                var lab=Lab(new ResearchArchive(file));
                Assert.True(Shoot(lab),lab.Message);
                var r=lab.Records.Single().data;
                picture=Path.Combine(file+".frames",r.Image.digest+".jpg");
                Assert.True(File.Exists(picture));
                Assert.IsNull(new ResearchArchive().Photos.Read(r.Image));
                lab.Advance(At(1,SiteMode.Water),Deck,false,false,false);
                var copy=new ResearchArchive(file);
                Assert.True(copy.Lookup(r.id).Returned);
                var same=copy.Lookup(r.id).Data;
                Assert.IsNotNull(copy.Photos.Read(same.Image));
                var corrupt=(byte[])jpg.Clone();
                corrupt[corrupt.Length/2]^=127;
                File.WriteAllBytes(picture,corrupt);
                Assert.False(copy.Study(r.id));
                Assert.IsNull(copy.Photos.Read(same.Image));
                Assert.IsNotNull(copy.Photos.Error);
                Assert.IsNull(copy.Error,"Media error must not lock other research");
                var another=new ResearchArchive(file);
                Assert.IsNotNull(another.Lookup(r.id));
                File.WriteAllBytes(picture,jpg);
                Assert.True(another.Study(r.id));
            }
            finally
            {
                if(picture!=null && File.Exists(picture))File.Delete(picture);
                if(Directory.Exists(file+".frames"))Directory.Delete(file+".frames");
                if(File.Exists(file))File.Delete(file);
            }
        }
    }
}

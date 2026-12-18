#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator FlightPlateGalleryStudyAndReturn()
        {
            yield return PrepareMeridian();
            var lab=view.Payload;
            var p=lab.Bus.First(K.Telescope);
            view.OpenScience(false);yield return null;
            Tap("Прибор O1");yield return null;
            Tap("Видоискатель");yield return null;
            Assert.AreEqual(p.id,view.InstrumentId);
            view.SetPointing(0,0,1,0);
            yield return InterfaceReview("DiscFinder",4);
            Tap("Сделать снимок");yield return null;yield return null;
            var saved=view.LastFrame;
            Assert.NotNull(saved,view.OpticsStatus);
            KeepPlate("Sun");
            Assert.AreEqual("aurelis",saved.Image.Main?.id,view.OpticsStatus);
            Assert.False(saved.Image.Main.edge);
            Tap("Снимки");yield return null;yield return null;
            Assert.IsNull(view.LiveImage);
            yield return InterfaceReview("OnboardImage");
            Tap("Управлять записью");yield return null;
            yield return InterfaceReview("PhotoCargo");
            Tap("Снимки");yield return null;yield return null;
            Assert.That(lab.Bus.Link.State,Is.EqualTo(LinkState.Ready));
            Tap("Передать в Венец");yield return null;
            Assert.True(lab.Records.First().pending);
            yield return RunDrive((decimal)lab.Records.First().Size/(decimal)lab.Bus.Link.Rate+.5m);
            Assert.True(lab.Records.First().sent,lab.Message);
            var receipt=view.Research.Lookup(saved.id);
            Assert.IsNotNull(receipt);
            int gain=view.Research.Possible(saved,false,true);
            Assert.Greater(gain,0);
            int points=view.Research.Points;
            yield return null;
            Tap($"Изучить    +{gain} науки");
            yield return null;
            Assert.True(receipt.Studied);
            Assert.AreEqual(points+gain,view.Research.Points);
            yield return InterfaceReview("Gallery",2);
            Tap("Во весь экран");yield return null;
            Assert.True(GameObject.Find("Фотография").GetComponent<UnityEngine.UI.RawImage>().texture.width==960);
            Tap("Вернуть описание");yield return null;
            Tap("В архив");yield return null;
            yield return InterfaceReview("GalleryReceipt");
            Tap("Открыть снимок");yield return null;
            Tap("X");yield return null;yield return null;
            Assert.False(view.ScienceOpen);
            Assert.False(Object.FindObjectsByType<Camera>().Any(c=>c.name=="Фотоприёмник"));
            Assert.False(Resources.FindObjectsOfTypeAll<Texture2D>().Any(t=>t.name=="Кадр наблюдений"));
        }

        void KeepPlate(string title)
        {
            if(!SessionState.GetBool("OrbitalApes.CaptureInterface",false) || view.LastFrame==null)return;
            File.WriteAllBytes("Build/SCUI/Lens"+title+".jpg",view.Research.Photos.Read(view.LastFrame.Image));
        }

        [UnityTest] public IEnumerator ExposureWithARealFlightAndTwoLenses()
        {
            yield return PrepareMeridian();
            var lab=view.Payload;
            var bay=lab.Bus.First(K.Reflector);
            var camera=lab.Bus.First(K.PanCamera);
            Assert.False(view.OpenOptics(bay.id));
            Assert.True(view.OpenOptics(camera.id));
            var paused=view.Snapshot.Instant;
            yield return null;
            Assert.NotNull(view.LiveImage);
            var elevation=lab.Site.SolarElevation;
            var site=lab.Site;
            var stage=view.ContactFlight.Stack;
            var p=camera.position-stage.AxisOrigin-Vector3.up*(float)view.ContactFlight.Motor.Mass.Centre;
            var normal=math.mul(site.Attitude,new double3(p.x,-p.z,0));
            var outboard=new LensPose(site,default,0,0,direction:normal);
            view.SetPointing(outboard.Bearing,1,0);
            yield return InterfaceReview("Finder",4);
            var before=lab.Bus.Charge;
            Assert.True(view.TakePhoto());
            Assert.False(view.TakePhoto(),"No duplicate exposure in the same frame");
            yield return null;
            Assert.NotNull(view.LastFrame,view.OpticsStatus);
            var first=view.LastFrame;
            KeepPlate("Horizon");
            Assert.True(first.HasImage);
            Assert.AreEqual(768,first.Image.width);
            Assert.AreEqual(before-96,lab.Bus.Charge,1e-4);
            Assert.True(first.Image.Includes("elyria"),"A low sightline from the launch pad must see the ground");
            Assert.AreEqual(paused,view.Snapshot.Instant);
            Assert.AreEqual(first.Image.bearing,view.Sight.Bearing,1e-5);
            // The chosen target lies behind the planet. The sensor must not report it.
            int hidden=Enumerable.Range(0,site.Frame.System.Count).First(i=>i!=site.Primary &&
                new ScienceSky(site,i).Obstacle==site.Body.Name);
            view.SetPointing(0,0,1,hidden);
            Assert.True(view.TakePhoto());
            yield return null;
            Assert.AreNotSame(first,view.LastFrame,view.OpticsStatus);
            Assert.False(view.LastFrame.Image.Includes(site.Frame[hidden].Body.Id));
            KeepPlate("Occluded");
            Tap("X");yield return null;yield return null;
            Assert.IsNull(view.LiveImage);
            Assert.True(lab.MoveBay(bay.id,BayStop.Working));
            yield return RunDrive(5.1m);
            Assert.True(view.OpenOptics(bay.id));
            Assert.Greater(elevation,0,"Daylight launch scene");
            view.SetPointing(0,0,0,0);
            yield return null;
            Assert.True(view.TakePhoto());
            yield return null;
            var star=view.LastFrame;
            Assert.NotNull(star,view.OpticsStatus);
            KeepPlate("Disc");
            Assert.AreEqual(K.Reflector,star.kind);
            Assert.AreEqual("aurelis",star.Image.Main?.id,$"Solar elevation {elevation}, {view.OpticsStatus}");
            Assert.True(star.Image.Main.central);
            var tube=GameObject.Find("O4 • Каретка").transform.Find("O4 • Tube");
            Assert.Less(Vector3.Angle(tube.up,(Vector3)(float3)view.Sight.Forward),.05f);
            Assert.AreEqual(3,lab.Records.Count);
            yield return InterfaceReview("Star",2);
            Tap("X");yield return null;yield return null;
            Assert.IsNull(view.LiveImage);
            var state=view.CaptureFlight();
            Assert.True(view.RestoreFlight(state));
            yield return null;
            Assert.AreEqual(3,view.Payload.Records.Count);
            Assert.AreEqual(star.Image.digest,view.Payload.Records[2].data.Image.digest);
            Assert.AreEqual(star.Image.bytes,view.Research.Photos.Read(star.Image).Length);
        }
    }
}
#endif

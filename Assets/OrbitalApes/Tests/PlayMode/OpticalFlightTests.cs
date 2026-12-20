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
            Tap("Линейка");yield return null;
            var scale=Object.FindAnyObjectByType<OrbitalApes.Demo.ImageCaliper>();
            Assert.NotNull(scale);
            var screen=scale.rectTransform;
            Vector2 PointAt(float x)=>RectTransformUtility.WorldToScreenPoint(null,screen.TransformPoint(
                Rect.NormalizedToPoint(screen.rect,new Vector2(x,.5f))));
            var click=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            float span=(float)saved.Image.Main.Span/saved.Image.width;
            click.position=PointAt(.5f-span/2);scale.OnPointerDown(click);
            click.position=PointAt(.5f+span/2);scale.OnDrag(click);
            yield return InterfaceReview("Caliper",1);
            Assert.True(Object.FindObjectsByType<UnityEngine.UI.Text>().Any(t=>t.text.Contains("края диска")));
            Tap("Линейка");yield return null;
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

        // Isolated fixture: start a saved, physically detached C0/O5 already
        // in a circular orbit. No direct pose edits are available to gameplay.
        [UnityTest] public IEnumerator AxialSightUsesReactionTorqueAndResolvesPhobris()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Обсерватория");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var ship=view.ContactFlight;
            var date=view.Snapshot;
            int home=view.Catalogue.Index("elyria");
            int moon=view.Catalogue.Index("phobris");
            var host=date[home];
            var up=math.normalize(date[moon].Position-host.Position);
            var along=math.normalize(math.cross(up,new double3(0,1,0)));
            var centre=up*(host.Body.Radius+180000d);
            var velocity=along*math.sqrt(host.Body.Mu/math.length(centre));
            var forward=math.normalize(up+along*.12);
            var y=math.normalize(math.cross(forward,along));
            var axes=new double3x3(math.cross(y,forward),y,forward);
            var node=new AirNode(centre,velocity,axes,double3.zero,ship.AirState.Heat);
            var motor=ship.Motor;
            motor.Released=true;
            var orders=ship.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Hold;orders.Hold=axes;
            ship.ResumePowered(date,date.Instant,0,1,PhysicsMode.Active,node,motor,orders,ContactPhase.Free,default);
            Assert.True(ship.ExecuteEvent(date));
            Assert.True(ship.ExecuteEvent(date));
            yield return null;
            Assert.True(ship.IsSatellite);
            Assert.IsFalse(ship.Orders.Ignition);
            var instrument=view.Payload.Bus.First(K.Observatory);
            Assert.True(view.OpenOptics(instrument.id));
            view.SetPointing(0,0,0,moon);
            yield return null;yield return null;
            Assert.Greater(math.distance(up,view.Sight.Forward),.1);
            Assert.Less(math.distance(view.Sight.Forward,ship.State.Attitude.c2),.00001);
            var paused=ship.State.Attitude;
            Tap("Навести аппарат");yield return null;
            Assert.AreEqual(paused,ship.State.Attitude);
            Assert.AreEqual(Sas.Track,ship.Orders.Assist);
            Assert.AreEqual(moon,ship.Orders.TargetBody);
            var t=view.Snapshot.Instant.Total;
            for(int i=1;i<=8;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(t+i));
                yield return null;
            }
            Assert.That(math.distance(math.normalize(view.Sight.To(moon)),view.Sight.Forward),Is.LessThan(.0001));
            Assert.Zero(ship.Thrust);
            Tap("Сделать снимок");yield return null;yield return null;
            Assert.NotNull(view.LastFrame,view.OpticsStatus);
            var observation=view.LastFrame.Image;
            KeepPlate("Phobris");
            Assert.AreEqual("phobris",observation.Main?.id,view.OpticsStatus);
            Assert.Greater(observation.Main.pixels,4096);
            Assert.IsFalse(observation.Main.edge);
            Tap("Снимки");yield return InterfaceReview("Phobris",2);
            var json=view.CaptureFlight();
            Assert.True(view.RestoreFlight(json));
            yield return null;
            Assert.That(math.distance(view.ContactFlight.State.Attitude.c2,ship.State.Attitude.c2),Is.LessThan(.000001));
            Assert.AreEqual(observation.digest,view.Payload.Records.Single().data.Image.digest);
            var resumed=view.ContactFlight;
            Assert.AreEqual(Sas.Track,resumed.Orders.Assist);
            Assert.AreEqual(moon,resumed.Orders.TargetBody);
            for(int i=9;i<=16;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(t+i));
                yield return null;
            }
            var direction=math.normalize(view.Snapshot[moon].Position-resumed.State.Barycentric.Position);
            Assert.That(math.distance(direction,resumed.State.Attitude.c2),Is.LessThan(.0001));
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
            var terrain=first.Image.bodies.Single(b=>b.id=="elyria");
            Assert.AreEqual(0,terrain.y0,"Mask must start at the foot of the frame");
            Assert.Less(terrain.y1,first.Image.height-1,"Sky on top");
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
            Tap("Сменить");yield return null;yield return null;
            Assert.AreNotEqual(camera.id,view.InstrumentId);
            Assert.AreNotEqual(bay.id,view.InstrumentId);
            Assert.AreEqual(hidden,view.TrackingBody);
            Assert.IsNotNull(view.LiveImage);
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

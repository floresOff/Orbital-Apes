#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        bool FindRadio(K kind,out Vector2 pixel)
        {
            var lens=view.GetComponent<Camera>();
            var anchor=GameObject.Find("S8 • Луч").transform.parent;
            var stage=view.ContactFlight.Stack;
            foreach(var p in stage.Parts.Where(p=>p.kind==kind))
            {
                var centre=p.position-stage.AxisOrigin;
                foreach(float d in new[]{0f,-.5f,.5f,-.75f,.15f})
                {
                    var q=centre+p.rotation*(Vector3.right*(d*p.Spec.Radius));
                    pixel=lens.WorldToScreenPoint(anchor.TransformPoint(q));
                    if(view.PartUnderPointer(pixel)==p.id)return true;
                }
            }
            pixel=default;
            return false;
        }

        static void ValidateContactUi()
        {
            var p=GameObject.Find("Сеанс Венца");
            Assert.NotNull(p);
            foreach(var cell in p.GetComponentsInChildren<Text>())
            {
                if(string.IsNullOrEmpty(cell.text))continue;
                Assert.Greater(cell.cachedTextGenerator.characterCountVisible,0,cell.text);
                var corners=new Vector3[4];
                cell.rectTransform.GetWorldCorners(corners);
                Assert.That(corners[0].x,Is.GreaterThanOrEqualTo(0),cell.text);
                Assert.That(corners[0].y,Is.GreaterThanOrEqualTo(0),cell.text);
                Assert.That(corners[2].x,Is.LessThanOrEqualTo(Screen.width),cell.text);
                Assert.That(corners[2].y,Is.LessThanOrEqualTo(Screen.height),cell.text);
            }
        }

        [UnityTest,Timeout(90000)] public IEnumerator ContactPassWithRealCameraAndPriority()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Обсерватория");yield return null;yield return null;
            view.Workbench.Selected=view.Workbench.Drawing.parts.First(x=>x.kind==K.Truss).id;
            view.FrameVehicle(true);
            yield return InterfaceReview("RadioWorkshop",2);
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var ship=view.ContactFlight;
            var date=view.Snapshot;
            int home=view.Catalogue.Index("elyria");
            var host=date[home];
            var up=-math.normalize(ship.Working.Position);
            var east=math.normalize(math.cross(host.Rotation.Spin,up));
            var pos=up*(host.Body.Radius+187000);
            var velocity=east*math.sqrt(host.Body.Mu/math.length(pos));
            var forward=-up;
            var axes=new double3x3(east,math.cross(forward,east),forward);
            var node=new AirNode(pos,velocity,axes,double3.zero,ship.AirState.Heat);
            var motor=ship.Motor;
            motor.Released=true;
            var orders=ship.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Hold;orders.Hold=axes;
            ship.ResumePowered(date,date.Instant,0,1,PhysicsMode.Active,node,motor,orders,ContactPhase.Free,default);
            Assert.True(ship.ExecuteEvent(date));
            Assert.True(ship.ExecuteEvent(date));
            yield return null;
            Assert.True(ship.IsSatellite && ship.CanDrift);
            var lab=view.Payload;
            lab.PreferRecorder=true;
            Assert.AreEqual(LinkState.Occulted,lab.Bus.Link.State);
            var sensor=lab.Bus.First(K.Observatory);
            Assert.True(view.OpenOptics(sensor.id));
            view.SetPointing(0,0,0,home);
            yield return null;yield return null;
            Assert.True(view.TakePhoto(),view.OpticsStatus);
            yield return null;
            view.SetPointing(0,0,1,home);
            yield return null;yield return null;
            Assert.True(view.TakePhoto(),view.OpticsStatus);
            yield return null;
            Assert.AreEqual(2,lab.Records.Count);
            var requested=lab.Records[1];
            Assert.AreEqual(K.Recorder,lab.Bus.Find(requested.carrier).kind);
            Tap("X");yield return null;yield return null;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.AreEqual(1,UnityEngine.Object.FindObjectsByType<Button>().Count(b=>b.name=="Наука    N"));
                Assert.True(FindRadio(K.Dish,out var point),"A9");
                yield return RightPress(mouse,point);
                Assert.AreEqual(K.Dish,lab.Bus.Find(view.InspectedId)?.kind);
                ModuleButton("Приблизить");
                yield return InterfaceReview("RadioDish",4);
                ModuleButton("Связь с Венцом");yield return null;yield return null;
                ValidateContactUi();
                Tap("Добавить все");yield return null;
                Assert.AreSame(lab.Records[0],lab.Active);
                Tap("В начало");yield return null;
                Assert.AreSame(requested,lab.Active);
                Assert.That(GameObject.Find("Сеанс Венца").GetComponentsInChildren<Text>()
                    .Where(x=>x.text.Contains("Фото")).Select(x=>x.text).Distinct().Count(),Is.EqualTo(2));
                yield return InterfaceReview("RadioHorizon",3);
                ValidateContactUi();
                Assert.True(view.Clock.Paused);
                Tap("Дождаться связи");yield return null;
                Assert.AreEqual(100,view.Clock.Rate);
                Tap("Прервать ожидание");yield return null;yield return null;
                Assert.True(view.Clock.Paused);
                Assert.AreEqual(0,lab.Sent);
                var pass=lab.NextContact();
                double expected=pass.Open;
                Tap("Дождаться связи");yield return null;
                for(int i=0;i<320 && !view.Clock.Paused;i++)yield return null;
                Assert.True(view.Clock.Paused);
                yield return null;yield return null;
                double waited=pass.Elapsed(lab.Site);
                TestContext.WriteLine(System.FormattableString.Invariant(
                    $"contact wait {expected:F5} s actual={waited:F5} state={lab.Bus.Link.State} radio={lab.Bus.Link.Rate:F4} KiB/s first={requested.Size} KiB sent={requested.uploaded:F4} KiB"));
                Assert.That(waited,Is.EqualTo(expected).Within(.05));
                Assert.AreEqual(LinkState.Ready,lab.Bus.Link.State);
                Assert.Less(requested.uploaded,lab.Bus.Link.Rate*.05);
                Assert.Zero(lab.Records[0].uploaded);
                yield return InterfaceReview("RadioAcquired",3);
                ValidateContactUi();
                Tap("Память аппарата");yield return null;yield return null;
                Tap("Сеанс");yield return null;
                Tap("Play-Bold");yield return null;
                Assert.AreEqual(1,view.Clock.Rate);
                for(int i=0;i<150 && lab.Sent<2;i++)yield return null;
                Assert.AreEqual(2,lab.Sent);
                Assert.AreEqual(requested.data.id,lab.Archive.Items[0].Data.id);
                yield return InterfaceReview("RadioSent",2);
                ValidateContactUi();
                Tap("X");yield return null;
                Assert.True(view.ScienceOpen);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator ContactHardwareAssemblyAndStationaryCarrier()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Меридиан");yield return null;
            var w=view.Workbench;
            int tank=w.Drawing.parts.First(x=>x.kind==K.TankS).id;
            w.Selected=tank;
            int dish=w.Add(K.DeepDish,Mount.Side,2,90);
            w.Selected=tank;
            w.Add(K.Whip,Mount.Side,2,0,height:1.04f);
            w.Selected=tank;
            view.PlaceModule(K.Battery);
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            w.Selected=dish;
            view.FrameVehicle(true);
            yield return InterfaceReview("RadioMast",3);
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var lab=view.Payload;
            Assert.AreEqual(2,lab.Bus.Parts.Count(p=>p.kind==K.DeepDish));
            Assert.AreEqual(3,lab.Bus.Parts.Count(p=>p.kind==K.Whip));
            Assert.False(lab.NextContact().Available);
            Assert.AreEqual(K.DeepDish,lab.Bus.Link.Antenna);
            bool Hit(K k)
            {
                if(!FindRadio(k,out var pixel))return false;
                return view.InspectModule(pixel);
            }
            Assert.True(Hit(K.DeepDish),"A30");
            yield return null;
            ModuleButton("Приблизить");
            yield return InterfaceReview("RadioMirror",3);
            int inspected=view.InspectedId;
            ModuleButton("Отключить антенну");yield return null;
            Assert.IsFalse(lab.Bus.Connected(inspected));
            Assert.AreNotEqual(inspected,lab.Bus.Link.Transmitter);
            Assert.AreEqual(K.DeepDish,lab.Bus.Link.Antenna);
            ModuleButton("X");yield return null;yield return null;
            foreach(var p in lab.Bus.Parts.Where(p=>p.kind==K.DeepDish))lab.ConnectRadio(p.id,false);
            Assert.AreEqual(K.Whip,lab.Bus.Link.Antenna);
            Assert.True(Hit(K.Whip),"A2");
            yield return null;
            ModuleButton("Приблизить");yield return InterfaceReview("RadioWhip",3);
            ModuleButton("X");yield return null;yield return null;
            Assert.True(Hit(K.Recorder),"Q1");
            yield return null;
            ModuleButton("Приблизить");yield return InterfaceReview("RadioMemory",3);
            ModuleButton("Связь с Венцом");yield return InterfaceReview("RadioPad",3);
            ValidateContactUi();
            Assert.IsNull(GameObject.Find("Дождаться связи"));
            Tap("Обновить прогноз");yield return null;
            Tap("X");yield return null;
            Assert.False(view.ScienceOpen);
            Assert.True(view.Clock.Paused);
        }
    }
}
#endif

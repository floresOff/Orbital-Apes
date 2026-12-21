#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator PrepareMeridian()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Меридиан");yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            view.FrameVehicle(true);
            yield return InterfaceReview("PortOptics",2);
            Tap("На стартовую А");yield return null;yield return null;
            Assert.True(view.LaunchLab);
            Assert.NotNull(view.Payload);
            view.Clock.SetRate(0);
        }

        static IEnumerator RightPress(Mouse mouse,Vector2 position,Vector2 drag=default)
        {
            void Send(Vector2 at,ushort b,Vector2 d=default)=>
                InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=b,delta=d});
            yield return PositionTestMouse(mouse,position);
            Send(position,2);yield return null;
            if(drag!=default)
            {
                Send(position+drag,2,drag);yield return null;
                Send(position,2,-drag);yield return null;
            }
            Send(position,0);yield return null;yield return null;
        }

        static void ModuleButton(string name)
        {
            var b=GameObject.Find("Управление модулем").GetComponentsInChildren<Button>().Single(x=>x.name==name);
            Assert.True(b.IsInteractable(),name);
            b.onClick.Invoke();
        }

        IEnumerator RunDrive(decimal duration)
        {
            var t=view.Snapshot.Instant.Total;
            for(decimal d=0;d<duration;)
            {
                d=System.Math.Min(duration,d+.25m);
                view.Clock.Seek(SimulationInstant.FromSeconds(t+d));
                yield return null;
            }
            yield return null;
        }

        [UnityTest] public IEnumerator FlightContextBayAndWings()
        {
            yield return PrepareMeridian();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var lens=view.GetComponent<Camera>();
                var lab=view.Payload;
                var bay=lab.Bus.First(K.Reflector);
                var b=lab.Bus.Bay(bay.id);
                var root=GameObject.Find("O4 • Каретка").transform;
                Vector2 Target()=>lens.WorldToScreenPoint(root.position);
                Assert.AreEqual(bay.id,view.PartUnderPointer(Target()),$"Bay at {Target()}");
                yield return RightPress(mouse,Target(),new Vector2(18,0));
                Assert.Zero(view.InspectedId,"Drag must not open a menu");
                int layouts=view.PageBuilds;
                yield return RightPress(mouse,Target());
                Assert.AreEqual(bay.id,view.InspectedId,"Right mouse release selects the physical part");
                Assert.AreEqual(layouts,view.PageBuilds,"A module card must not rebuild the flight HUD");
                ModuleButton("Приблизить");yield return null;
                Assert.True(view.InspectClose);
                yield return InterfaceReview("DoorStowed",2);
                ModuleButton("Открыть створки");yield return null;
                Assert.True(b.Stowed,"Paused simulation");
                yield return RunDrive(.95m);
                Assert.That(b.Shutter,Is.InRange(.10,.99));
                Assert.Zero(b.Rail);
                yield return InterfaceReview("DoorSlides");
                ModuleButton("Выдвинуть телескоп");yield return null;
                yield return RunDrive(4.5m);
                Assert.True(b.Working);
                var tube=root.Find("O4 • Tube");
                Assert.AreEqual(1.30f,tube.localPosition.x,1e-5);
                Assert.AreEqual(29f,Vector3.Angle(tube.up,root.up),.01f);
                yield return InterfaceReview("DoorReady",2);
                Assert.AreEqual(bay.id,view.PartUnderPointer(lens.WorldToScreenPoint(tube.position)));
                Assert.AreEqual(bay.id,view.PartUnderPointer(lens.WorldToScreenPoint(tube.TransformPoint(Vector3.up*.59f))));
                ModuleButton("Закрепить");yield return null;
                Assert.True(view.InspectorPinned);
                ModuleButton("Весь аппарат");yield return null;
                ModuleButton("X");yield return null;
                Assert.Zero(view.InspectedId);
                var panels=lab.Bus.Parts.Where(p=>p.kind==K.SolarWing).ToArray();
                var stage=view.ContactFlight.Stack;
                Assert.AreEqual(2,panels.Length);
                var wing=panels.First(p=>view.PartUnderPointer(
                    lens.WorldToScreenPoint(root.parent.TransformPoint(p.position-stage.AxisOrigin)))==p.id);
                Vector2 pixel=lens.WorldToScreenPoint(root.parent.TransformPoint(wing.position-stage.AxisOrigin));
                yield return RightPress(mouse,pixel);
                Assert.AreEqual(wing.id,view.InspectedId);
                ModuleButton("Раскрыть панель");yield return null;
                Assert.True(lab.Bus.Extended(wing.id));
                Assert.False(lab.Bus.Extended(panels.Single(p=>p!=wing).id));
                var drive=lab.Bus.Wing(wing.id);
                Assert.True(drive.Stowed,"Paused after order");
                ModuleButton("Приблизить");yield return InterfaceReview("WingLocks",2);
                yield return RunDrive(1.6m);
                Assert.That(drive.Spread,Is.InRange(.45,.55));
                yield return InterfaceReview("WingHalf",2);
                var framing=lens.transform.rotation;
                var leaf=GameObject.Find("S8 • Секция 5").transform;
                Assert.AreEqual(wing.id,view.PartUnderPointer(lens.WorldToScreenPoint(leaf.position)));
                var between=view.CaptureFlight();
                ModuleButton("Сложить панель");yield return null;
                yield return RunDrive(.6m);
                Assert.Less(drive.Spread,.4);
                ModuleButton("Раскрыть панель");yield return null;
                yield return RunDrive(4.1m);
                Assert.True(drive.Ready);
                Assert.False(leaf.gameObject.activeInHierarchy,"Joined mesh resumes tracking");
                Assert.Less(Quaternion.Angle(framing,lens.transform.rotation),.1f,"A tracking array does not roll the observer");
                yield return InterfaceReview("WingSteady",2);
                ModuleButton("Ячейки");yield return null;
                Assert.Greater(Quaternion.Angle(framing,lens.transform.rotation),.1f);
                yield return InterfaceReview("WideWing",2);
                Assert.AreEqual(1,Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length);
                var card=GameObject.Find("Управление модулем").GetComponentsInChildren<RectTransform>().First(t=>t.name.StartsWith("Модуль "));
                var corners=new Vector3[4];card.GetWorldCorners(corners);
                Assert.That(corners.All(v=>v.x>0 && v.x<Screen.width && v.y>0 && v.y<Screen.height));
                var saved=view.CaptureFlight();
                Assert.True(view.RestoreFlight(saved));
                yield return null;
                Assert.Zero(view.InspectedId);
                Assert.True(view.Payload.Bus.Extended(wing.id));
                Assert.True(view.Payload.Bus.Bay(bay.id).Working);
                Assert.True(view.Payload.Bus.Wing(wing.id).Ready);
                Assert.True(view.RestoreFlight(between));
                yield return null;yield return null;
                var restored=view.Payload.Bus.Wing(wing.id);
                Assert.That(restored.Spread,Is.InRange(.45,.55));
                Assert.NotNull(GameObject.Find("S8 • Секция 5"));
                yield return RunDrive(3.6m);
                Assert.True(restored.Ready);
                Assert.Zero(Object.FindObjectsByType<MeshFilter>().Count(m=>m.name.StartsWith("S8 • Секция ")));
                Assert.AreEqual(2,Object.FindObjectsByType<MeshFilter>().Count(m=>m.name=="S8 • Секции"));
                yield return InterfaceReview("Asymmetric",2);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif

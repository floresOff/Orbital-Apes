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
using UnityEngine.EventSystems;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static IEnumerator PullAcrossRoom(Mouse mouse,Vector2 from,Vector2 to,bool release=true)
        {
            yield return PositionTestMouse(mouse,from);
            void Move(Vector2 p,ushort held=1)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=held});
            Move(from);yield return null;yield return null;
            Move(Vector2.Lerp(from,to,.16f));yield return null;yield return null;
            Move(to);yield return null;yield return null;
            if(release){Move(to,0);yield return null;yield return null;}
        }

        [UnityTest] public IEnumerator BlankWorkshopToSeparateAssemblyDeleteUndoDockAndLaunch()
        {
            yield return EnterBay(false);
            var w=view.Workbench;
            Assert.IsEmpty(w.Drawing.parts);
            Assert.IsNull(view.BuildPlan);
            Assert.False(view.RollOut());
            CheckBayTarget("Образцы и сохранения");
            var camera=view.GetComponent<Camera>();
            var frame=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            Vector2 ScreenAt(Vector3 p)=>camera.WorldToScreenPoint(frame.TransformPoint(p));
            Vector2 Pixel(float x,float y)=>new Vector2(Screen.width*x,Screen.height*y);
            Vector2 Target(string code)=>BayPoint(BayButton("Взять "+code));
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return PullAcrossRoom(mouse,Target("C1"),Pixel(.515f,.68f));
                Assert.AreEqual(1,w.Drawing.parts.Count);
                var pod=w.Active;
                var first=ScreenAt(pod.position);
                var basePrice=new LaunchQuote(w.Drawing);
                yield return PullAcrossRoom(mouse,Target("T4"),Pixel(.362f,.51f));
                Assert.AreEqual(2,w.Drawing.parts.Count);
                var tank=w.Active;
                Assert.Zero(tank.parent);
                yield return PullAcrossRoom(mouse,Target("E9"),ScreenAt(tank.Bottom));
                Assert.AreEqual(3,w.Drawing.parts.Count);
                Assert.AreEqual(tank.id,w.Active.parent);
                Assert.Less(Vector2.Distance(first,ScreenAt(pod.position)),.25f);
                Assert.AreEqual(basePrice.Total,new LaunchQuote(w.Drawing).Total);
                CheckBayTarget("Сделать основной");
                Tap("Сделать основной");yield return null;yield return null;
                Assert.AreEqual(tank.id,w.Drawing.LaunchRoot);
                Assert.AreEqual(2,new LaunchQuote(w.Drawing).Parts);
                Assert.AreEqual(2,view.BuildPlan.Stages[0].Parts.Count);
                Tap("Undo2");yield return null;yield return null;
                var side=w.Drawing;
                yield return PullAcrossRoom(mouse,ScreenAt(tank.position),ScreenAt(pod.Bottom));
                Assert.AreEqual(pod.id,w.Drawing.Find(tank.id).parent);
                var attached=w.Drawing;
                Assert.AreEqual(3,new LaunchQuote(attached).Parts);
                yield return PullAcrossRoom(mouse,ScreenAt(attached.Find(tank.id).position),Target("C0"));
                Assert.AreEqual(1,w.Drawing.parts.Count);
                Assert.IsNotNull(w.Drawing.Find(pod.id));
                Tap("Undo2");yield return null;
                Assert.AreSame(attached,w.Drawing);
                Tap("Redo2");yield return null;
                Assert.AreEqual(1,w.Drawing.parts.Count);
                Tap("Undo2");yield return null;
                Tap("Undo2");yield return null;yield return null;
                Assert.AreSame(side,w.Drawing);
                view.PortBack();view.CompleteTransition();yield return null;
                yield return EnterBay(false);
                Assert.AreEqual(side.Encode(),view.Workbench.Drawing.Encode());
                Assert.True(view.RollOut());
                Assert.AreEqual(1,VehicleDrawing.Decode(view.ContactFlight.Vehicle.Blueprint).parts.Count);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator CatalogueDropChecksTopmostPanelEscapeAndOrigin()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();

            try
            {
                var draft=view.Workbench.Drawing;
                var rect=BayButton("Взять T4");
                Vector2 target=BayPoint(rect);
                var lens=view.GetComponent<Camera>();
                var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
                Vector2 from=lens.WorldToScreenPoint(root.TransformPoint(draft.Find(7).position));
                void Release(Vector2 point)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=point});
                yield return PullAcrossRoom(mouse,BayPoint(BayButton("Взять C1")),target);
                Assert.AreSame(draft,view.Workbench.Drawing,"catalogue to catalogue");
                Tap("Камера");yield return null;yield return null;
                var panel=GameObject.Find("Камера сборки").GetComponent<RectTransform>();
                UseTool(panel,"Закрепить");
                var start=BayPoint(ClickTarget(panel,"Перенести"));
                yield return PointerDrag(mouse,start,target-start+Vector2.up*74);
                var hits=new System.Collections.Generic.List<RaycastResult>();
                var events=EventSystem.current;
                void CheckTool()
                {
                    events.RaycastAll(new PointerEventData(events){position=target},hits);
                    Assert.IsNotEmpty(hits);
                    Assert.True(hits[0].gameObject.transform.IsChildOf(panel),hits[0].gameObject.name);
                }
                CheckTool();
                yield return PullAcrossRoom(mouse,from,target,false);
                CheckTool();
                Release(target);yield return null;yield return null;
                Assert.AreSame(draft,view.Workbench.Drawing,"covered by a tool");
                Tap("Камера");yield return null;yield return null;
                CheckBayTarget("Взять T4");
                yield return PullAcrossRoom(mouse,from,target,false);
                Assert.IsTrue(FlightLabel("Отпусти, чтобы удалить"));
                InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.Escape));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                Release(target);yield return null;
                Assert.AreSame(draft,view.Workbench.Drawing,"cancel");
                yield return PullAcrossRoom(mouse,from,target,false);
                Release(new Vector2(-1,15));yield return null;yield return null;
                Assert.AreSame(draft,view.Workbench.Drawing,"outside screen");
                yield return PullAcrossRoom(mouse,from,target);
                Assert.AreEqual(6,view.Workbench.Drawing.parts.Count);
            }
            finally
            {

                InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest] public IEnumerator PickThenPlaceInOpenAirAndParkWithoutAHotkey()
        {
            yield return EnterBay(false);
            var w=view.Workbench;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Tap("C1");yield return null;yield return null;
                yield return BayClick(mouse,"Взять D2");
                Vector2 point=new Vector2(Screen.width*.38f,Screen.height*.54f);
                yield return PositionTestMouse(mouse,point);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});
                yield return null;yield return null;
                Assert.AreEqual(2,w.Drawing.parts.Count);
                Assert.Zero(w.Active.parent);
                Assert.AreEqual(ModuleKind.Radial,w.Active.kind);
                string json=w.Drawing.Encode();
                Assert.AreEqual(1,new LaunchQuote(w.Drawing).Parts);
                yield return PullAcrossRoom(mouse,point,BayPoint(BayButton("Взять T4")));
                Assert.AreEqual(1,w.Drawing.parts.Count);
                Tap("Undo2");yield return null;
                Assert.AreEqual(json,w.Drawing.Encode());
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif

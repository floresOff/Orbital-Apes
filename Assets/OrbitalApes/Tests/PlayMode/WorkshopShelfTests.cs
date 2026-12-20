#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static RectTransform Paper(string code)
        {
            var desk=GameObject.Find("Технические карточки");
            Assert.True(desk);
            var paper=desk.GetComponentsInChildren<RectTransform>().Single(x=>x.name=="Паспорт "+code);
            InsideScreen(paper);
            return paper;
        }

        [UnityTest] public IEnumerator WorkshopCardsMoveCompareAndTakeWithoutLeavingTheBay()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                yield return BayClick(mouse,"Flame");
                var pages=view.PageBuilds;
                yield return BayClick(mouse,"Сравнить E9");
                var small=Paper("E9");
                UseTool(small,"Закрепить");
                var grip=(RectTransform)ClickTarget(small,"Перенести").transform;
                var origin=BayPoint(grip);
                var rotation=view.GetComponent<Camera>().transform.rotation;
                var shift=new Vector2(Screen.width*.016f,0);
                yield return PointerDrag(mouse,origin,shift);
                Assert.Less(Vector2.Distance(origin+shift,BayPoint(grip)),1.6f);
                Assert.Less(Quaternion.Angle(rotation,view.GetComponent<Camera>().transform.rotation),.01f);
                yield return BayClick(mouse,"Сравнить E46");
                var large=Paper("E46");
                Assert.AreSame(small,Paper("E9"));
                CheckPointerAccess(large);CheckPointerAccess(small);
                Assert.AreSame(before,view.Workbench.Drawing);
                Assert.AreEqual(pages,view.PageBuilds,"changing filters and comparing must not rebuild the bay");
                void CheckValues(RectTransform panel,ModuleKind kind)
                {
                    var m=PartSpec.Get(kind).Engine;
                    var text=panel.GetComponentsInChildren<Text>().Select(x=>x.text).ToArray();
                    CollectionAssert.Contains(text,$"{m.Thrust(101325,1)/1000:N1} кН");
                    CollectionAssert.Contains(text,$"{m.Thrust(0,1)/1000:N1} кН");
                    CollectionAssert.Contains(text,$"{m.Flow:N1} кг/с");
                }
                CheckValues(small,ModuleKind.MotorS);
                CheckValues(large,ModuleKind.MotorL);
                yield return InterfaceReview("RackCompare",3);
                UseTool(small,"Свернуть");yield return null;
                yield return BayClick(mouse,"Со стола E46");
                Assert.True(BayButton("Отмена").IsInteractable());
                Assert.False(small.gameObject.activeInHierarchy);
                yield return BayClick(mouse,"Отмена");
                Assert.AreSame(before,view.Workbench.Drawing);
                Assert.AreSame(small,Paper("E9"));
                Assert.False(large);
                yield return BayClick(mouse,"Сравнить E9");
                Assert.Greater(small.rect.height,200);
                yield return BayClick(mouse,"Ступени");
                Assert.False(small.gameObject.activeInHierarchy);
                yield return BayClick(mouse,"К сборке");
                Assert.AreSame(small,Paper("E9"));
                Assert.AreSame(before,view.Workbench.Drawing);
                view.PortBack();view.CompleteTransition();yield return null;yield return null;
                Assert.False(small);
                Assert.False(GameObject.Find("Технические карточки"));
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopFavouriteAndGroupsKeepTheSameDrawing()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            const string key="OA.UI.workshop.favourite.E9";
            bool existed=PlayerPrefs.HasKey(key);
            int previous=PlayerPrefs.GetInt(key);
            try
            {
                var before=view.Workbench.Drawing;
                yield return BayClick(mouse,"LayoutGrid");
                CheckBayTarget("Раздел 1");
                CheckBayTarget("Взять C1");
                yield return BayClick(mouse,"Раздел 1");
                Assert.False(GameObject.Find("Взять C1"));
                Assert.True(GameObject.Find("Взять E9"));
                yield return BayClick(mouse,"Раздел 1");
                CheckBayTarget("Взять C1");
                yield return InterfaceReview("RackAll",2);
                yield return BayClick(mouse,"Flame");
                yield return BayClick(mouse,"Сравнить E9");
                var paper=Paper("E9");
                if(previous!=1)yield return BayClick(mouse,"Подборка E9");
                Assert.AreEqual(1,PlayerPrefs.GetInt(key));
                UseTool(paper,"X");yield return null;
                yield return BayClick(mouse,"Мои");
                Assert.True(GameObject.Find("Взять E9"));
                Assert.True(FlightLabel("Мои детали"));
                CatalogInput().text="щит";yield return null;yield return null;
                CheckBayTarget("Взять H1");
                CatalogInput().text="";yield return null;yield return null;
                Assert.True(GameObject.Find("Взять E9"));
                Assert.AreSame(before,view.Workbench.Drawing);
                Tap("Сравнить E9");yield return null;
                UseTool(Paper("E9"),"Подборка E9");yield return null;yield return null;
                Assert.False(GameObject.Find("Взять E9"));
                UseTool(Paper("E9"),"X");yield return null;
                yield return BayClick(mouse,"Детали");
                CheckBayTarget("Взять C1");
                Assert.AreSame(before,view.Workbench.Drawing);
            }
            finally
            {
                if(existed)PlayerPrefs.SetInt(key,previous);else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest] public IEnumerator WorkshopQuickStackHoverDropAndUndo()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var w=view.Workbench;
                var before=w.Drawing;
                var order=new StageSequence(before);
                var group=order[order.At(5)];
                Assert.Greater(group.Count,1);
                var meshes=GameObject.Find("Сборка").GetComponentsInChildren<MeshRenderer>();
                int Lit()
                {
                    var block=new MaterialPropertyBlock();
                    int n=0;
                    foreach(var r in meshes)
                    {
                        r.GetPropertyBlock(block);
                        if(block.GetFloat("_Selected")==2)n++;
                    }
                    return n;
                }
                CheckBayTarget("Ступень 1");
                CheckBayTarget("Действие 5");
                void Hover(Vector2 screen)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=screen});
                Hover(BayPoint(BayButton("Ступень 1")));yield return null;yield return null;
                Assert.AreEqual(group.Count,Lit());
                Assert.True(Resources.FindObjectsOfTypeAll<Material>().Any(m=>m.name=="Цех • команда ступени"));
                Hover(BayPoint(BayButton("Действие 5")));yield return null;yield return null;
                Assert.AreEqual(1,Lit());
                yield return InterfaceReview("RackMotorOnly",2);
                Hover(Vector2.one);yield return null;yield return null;
                Assert.Zero(Lit());
                Assert.AreSame(before,w.Drawing);
                var start=BayPoint(BayButton("Действие 5"));
                var plus=BayPoint(BayButton("Вставить перед 0"));
                yield return PointerDrag(mouse,start,plus-start);
                Assert.AreEqual(4,w.Drawing.sequenceSize);
                Assert.AreEqual(2,new StageSequence(w.Drawing).At(5));
                Assert.True(view.BuildPlan.Stages[1].WaitForIgnition);
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(before,w.Drawing);
                Assert.False(view.BuildPlan.Stages[1].WaitForIgnition);
                view.PortBack();view.CompleteTransition();yield return null;yield return null;
                Assert.False(Resources.FindObjectsOfTypeAll<Material>().Any(m=>m.name=="Цех • команда ступени"));
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopPointAtMotorReadsItsCommandWithoutSelecting()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                var selected=view.Workbench.Selected;
                var commands=new StageSequence(before);
                var motor=commands[0].First(item=>item.Spec.Motor);
                var lens=view.GetComponent<Camera>();
                var root=GameObject.Find("Сборка").transform;
                var pixel=(Vector2)lens.WorldToScreenPoint(root.TransformPoint(motor.position));
                string caption=$"{commands.Number(0):00}    /    Зажигание    {motor.Spec.Code}";
                void Move(Vector2 at)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=at});
                int pages=view.PageBuilds;
                Move(pixel);
                yield return null;yield return null;yield return null;
                Assert.True(FlightLabel(caption),caption);
                Assert.AreEqual(selected,view.Workbench.Selected);
                Assert.AreSame(before,view.Workbench.Drawing);
                yield return InterfaceReview("RackLink",2);
                Move(BayPoint(BayButton("Ступень 1")));
                yield return null;yield return null;
                Assert.False(FlightLabel(caption));
                Move(BayPoint(BayButton("Камера")));
                yield return null;yield return null;
                Assert.True(FlightLabel("Старт внизу   ·   Тяни номер или деталь"));
                Assert.AreEqual(pages,view.PageBuilds);
                Assert.AreEqual(selected,view.Workbench.Selected);
                Assert.AreSame(before,view.Workbench.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopCanOrbitAndSetASideMountWithTwoPinnedTools()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                var lens=view.GetComponent<Camera>();
                var start=lens.transform.position;
                int pages=view.PageBuilds;
                yield return BayClick(mouse,"Обзор ближе");
                Assert.Greater(Vector3.Distance(start,lens.transform.position),.1f);
                yield return BayClick(mouse,"Обзор дальше");
                Assert.Less(Vector3.Distance(start,lens.transform.position),.01f);
                yield return BayClick(mouse,"Камера");
                var cameraPanel=GameObject.Find("Камера сборки").GetComponent<RectTransform>();
                InsideScreen(cameraPanel);
                UseTool(cameraPanel,"Закрепить");
                var bar=ClickTarget(cameraPanel,"Перенести");
                var origin=BayPoint(bar);
                var shift=Vector2.up*Screen.height*.04f;
                yield return PointerDrag(mouse,origin,shift);
                Assert.Less(Vector2.Distance(origin+shift,BayPoint(bar)),1.6f);
                Assert.Less(Vector3.Distance(start,lens.transform.position),.01f);
                CatalogInput().text="Д2";yield return null;yield return null;
                yield return BayClick(mouse,"Взять D2");
                yield return BayClick(mouse,"Поворот");
                var turn=GameObject.Find("Ориентация детали").GetComponent<RectTransform>();
                UseTool(turn,"Закрепить");
                InsideScreen(turn);CheckPointerAccess(turn);CheckPointerAccess(cameraPanel);
                yield return BayClick(mouse,"15°");
                yield return BayClick(mouse,"Поворот Y +");
                yield return BayClick(mouse,"Сбоку");
                Assert.Greater(Vector3.Distance(start,lens.transform.position),.1f);
                Assert.True(FlightLabel("X 0°      Y 15°      Z 0°"));
                Assert.AreEqual(pages,view.PageBuilds);
                Assert.AreSame(before,view.Workbench.Drawing);
                yield return InterfaceReview("RackTools",3);
                yield return BayClick(mouse,"Отмена");
                Assert.False(turn.gameObject.activeInHierarchy);
                Assert.True(cameraPanel.gameObject.activeInHierarchy);
                yield return BayClick(mouse,"Взять D2");
                Assert.True(turn.gameObject.activeInHierarchy);
                Assert.True(FlightLabel("X 0°      Y 0°      Z 0°"));
                yield return BayClick(mouse,"Отмена");
                UseTool(cameraPanel,"X");yield return null;yield return null;
                Assert.False(cameraPanel);
                Assert.AreSame(before,view.Workbench.Drawing);
                view.PortBack();view.CompleteTransition();yield return null;yield return null;
                Assert.False(turn);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopTanksShowFuelAndLensCardsFollowRealOptics()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                yield return BayClick(mouse,"Cylinder");
                foreach(var tank in PartSpec.All.Where(p=>p.Capacity>0))
                {
                    var id="Взять "+tank.Code;
                    CheckBayTarget(id);
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=BayPoint(BayButton(id))});
                    yield return null;
                    yield return new WaitForSecondsRealtime(.26f);
                    yield return null;
                    Assert.True(FlightLabel($"Топливо {tank.Capacity/1000:0.##} т"),id);
                }
                string Caption(int stop,OpticalTrain lens)=>(lens.WidthRad(stop)*180/System.Math.PI).ToString("0.###");
                foreach(var part in PartSpec.All.Where(p=>OpticalTrain.Fits(p.Kind)))
                {
                    CatalogInput().text=part.Code;
                    yield return null;yield return null;
                    yield return BayClick(mouse,"Сравнить "+part.Code);
                    var card=Paper(part.Code);
                    CheckPointerAccess(card);
                    var labels=card.GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                    var optic=OpticalTrain.For(part.Kind);
                    CollectionAssert.Contains(labels,$"{optic.First}–{optic.Last} мм");
                    CollectionAssert.Contains(labels,$"{Caption(0,optic)}–{Caption(OpticalTrain.Stops,optic)}°");
                    CollectionAssert.Contains(labels,$"{optic.Width} × {optic.Height}");
                    CollectionAssert.Contains(labels,$"{optic.Joules:N0} Дж");
                    if(part.Kind==ModuleKind.PanCamera)UseTool(card,"Закрепить");
                }
                yield return InterfaceReview("RackOptics",2);
                Assert.AreSame(before,view.Workbench.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopRightClickInspectsCurrentPartAndRejectsAnOldDeletePrompt()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                var cabin=before.parts.First(p=>p.kind==ModuleKind.Cabin);
                var motor=new StageSequence(before)[0].First(p=>p.Spec.Motor);
                var camera=view.GetComponent<Camera>();
                var root=GameObject.Find("Сборка").transform;
                Vector2 Project(VehiclePart p)=>camera.WorldToScreenPoint(root.TransformPoint(p.position));
                void Move(Vector2 at,ushort buttons=0,Vector2 delta=default)=>
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=delta});
                IEnumerator Right(VehiclePart p)
                {
                    var screen=Project(p);
                    Move(screen);yield return null;
                    Move(screen,2);yield return null;
                    Move(screen);yield return null;yield return null;
                    Assert.AreEqual(p.id,view.Workbench.Selected);
                }

                var rotation=camera.transform.rotation;
                yield return Right(cabin);
                var card=GameObject.Find("Инспектор сборки").GetComponent<RectTransform>();
                InsideScreen(card);CheckPointerAccess(card);
                Assert.Less(Quaternion.Angle(rotation,camera.transform.rotation),.01f);
                UseTool(card,"Закрепить");
                yield return BayClick(mouse,"Удалить ветвь");
                Assert.True(FlightLabel("Удалить ветвь целиком?"));
                var stale=BayButton("Удалить").onClick;
                yield return Right(motor);
                Assert.AreSame(card,GameObject.Find("Инспектор сборки").transform);
                Assert.False(FlightLabel("Удалить ветвь целиком?"));
                Assert.True(FlightLabel($"Выбор   /   {motor.Spec.Code}   № {motor.id}"));
                stale.Invoke();
                yield return null;
                Assert.AreSame(before,view.Workbench.Drawing);
                Assert.AreEqual(motor.id,view.Workbench.Selected);
                yield return InterfaceReview("RackInspect",2);
                UseTool(card,"X");yield return null;yield return null;

                var start=Project(cabin);
                var delta=new Vector2(90,20);
                Move(start);yield return null;
                Move(start,2);yield return null;
                Move(start+delta,2,delta);yield return null;
                Move(start+delta);yield return null;yield return null;
                Assert.Greater(Quaternion.Angle(rotation,camera.transform.rotation),.5f);
                Assert.False(GameObject.Find("Инспектор сборки"));
                Assert.AreSame(before,view.Workbench.Drawing);
                Assert.AreEqual(motor.id,view.Workbench.Selected);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif

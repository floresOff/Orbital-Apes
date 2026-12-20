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

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static RectTransform ToolFrame(string name)
        {
            var desk=GameObject.Find("Окна полёта");
            Assert.True(desk,"missing window desk");
            var panel=desk.GetComponentsInChildren<RectTransform>().SingleOrDefault(t=>t.name==name);
            Assert.True(panel,"missing "+name);
            return panel;
        }

        static Button ClickTarget(RectTransform panel,string name)
        {
            var b=panel.GetComponentsInChildren<Button>().SingleOrDefault(t=>t.name==name);
            Assert.True(b && b.IsInteractable(),name+" on "+panel.name);
            return b;
        }

        static void UseTool(RectTransform panel,string key)=>ClickTarget(panel,key).onClick.Invoke();

        static Vector2 ScreenPoint(RectTransform rt)=>rt.TransformPoint(rt.rect.center);

        static IEnumerator PointerDrag(Mouse mouse,Vector2 from,Vector2 delta)
        {
            InputSystem.QueueStateEvent(mouse,new MouseState{position=from});
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=from,buttons=1});
            yield return null;
            for(int i=1;i<=5;i++)
            {
                InputSystem.QueueStateEvent(mouse,new MouseState{position=from+delta*i/5,buttons=1,delta=delta/5});
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse,new MouseState{position=from+delta});
            yield return null;yield return null;
        }

        static void InsideScreen(RectTransform panel)
        {
            var corners=new Vector3[4];
            panel.GetWorldCorners(corners);
            Assert.That(corners.All(p=>p.x>0 && p.y>0 && p.x<Screen.width && p.y<Screen.height),panel.name);
        }

        [UnityTest] public IEnumerator FlightWindowsDragWithoutTurningShipAndReturnFromMap()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var sim=view.ContactFlight;
                var initial=sim.State.Instant;
                int next=sim.NextEvent;
                int layouts=view.PageBuilds;
                Tap("Батарея");yield return null;yield return null;
                var energy=ToolFrame("Энергия борта");
                var pin=(RectTransform)ClickTarget(energy,"Закрепить").transform;
                yield return PointerDrag(mouse,ScreenPoint(pin),Vector2.zero);
                var handle=(RectTransform)ClickTarget(energy,"Перенести").transform;
                Vector2 a=ScreenPoint(handle);
                var rotation=view.GetComponent<Camera>().transform.rotation;
                float zoom=view.Dolly;
                var delta=new Vector2(-Screen.width*.135f,-Screen.height*.094f);
                yield return PointerDrag(mouse,a,delta);
                Assert.Less(Vector2.Distance(a+delta,ScreenPoint(handle)),1.6f,"header follows whole gesture");
                Assert.Less(Quaternion.Angle(rotation,view.GetComponent<Camera>().transform.rotation),.01f);
                Assert.AreEqual(zoom,view.Dolly,.001);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=ScreenPoint(energy),scroll=new Vector2(0,120)});
                yield return null;
                Assert.AreEqual(zoom,view.Dolly,.001,"scroll over readout must never move the camera");
                Tap("Приборы");yield return null;yield return null;
                var info=ToolFrame("Перед стартом");
                UseTool(info,"Закрепить");
                Tap("Камера");yield return InterfaceReview("DockWindows",3);
                Assert.True(energy && energy.gameObject.activeInHierarchy,"the mouse pinned power");
                Assert.AreEqual(layouts,view.PageBuilds,"no flight page rebuild");
                var cameraTool=ToolFrame("Камера");
                InsideScreen(cameraTool);InsideScreen(energy);InsideScreen(info);
                CheckPointerAccess(energy);CheckPointerAccess(cameraTool);CheckPointerAccess(info);
                UseTool(cameraTool,"Свернуть");
                Assert.True(cameraTool.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("Камера   ")),"distance on the click");
                UseTool(cameraTool,"X");UseTool(energy,"Свернуть");UseTool(info,"Свернуть");
                Assert.True(energy.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("АКБ")),"charge on the click");
                yield return InterfaceReview("DockRows",3);
                Assert.Less(energy.rect.height,60);
                Assert.True(energy.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("АКБ")));
                Assert.True(info.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("Тяга / вес")));
                var spot=ScreenPoint(energy);
                Tap("Map");yield return null;yield return null;
                Assert.False(energy.gameObject.activeInHierarchy);
                Assert.False(GameObject.Find("Окна полёта"));
                Tap("К ракете    M");yield return null;yield return null;
                Assert.AreSame(energy,ToolFrame("Энергия борта"));
                Assert.Less(Vector2.Distance(spot,ScreenPoint(energy)),.5f);
                UseTool(energy,"Свернуть");yield return null;
                Assert.True(FlightLabel("Баланс"));
                UseTool(info,"X");
                Tap("Камера");yield return null;yield return null;
                var loose=ToolFrame("Камера");
                Tap("Наука    N");yield return null;yield return null;
                Assert.True(view.ScienceOpen);
                Assert.False(loose,"temporary readout closes outside flight");
                Assert.False(energy.gameObject.activeInHierarchy);
                Tap("X");yield return null;yield return null;
                Assert.True(energy.gameObject.activeInHierarchy);
                Assert.AreSame(sim,view.ContactFlight);
                Assert.True(view.Clock.Paused);
                Assert.AreEqual(next,sim.NextEvent);
                Assert.AreEqual(initial,sim.State.Instant);
                Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;yield return null;
                Assert.False(GameObject.Find("Энергия борта"));
                Assert.False(GameObject.Find("Окна полёта"));
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator FlightWindowsKeepTheirControlsInsideAndHandleOverlap()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Tap("Приборы");yield return null;
                var info=ToolFrame("Перед стартом");
                UseTool(info,"Закрепить");
                Tap("Камера");yield return null;yield return null;
                var cameraTool=ToolFrame("Камера");
                Vector2 grip=ScreenPoint((RectTransform)ClickTarget(cameraTool,"Перенести").transform);
                var cross=ScreenPoint((RectTransform)ClickTarget(info,"Перенести").transform)+Vector2.right*112;
                yield return PointerDrag(mouse,grip,cross-grip);
                Assert.Less(info.parent.GetSiblingIndex(),cameraTool.parent.GetSiblingIndex());
                var edge=ScreenPoint((RectTransform)ClickTarget(info,"Перенести").transform)-Vector2.right*35;
                yield return PointerDrag(mouse,edge,Vector2.zero);
                Assert.Greater(info.parent.GetSiblingIndex(),cameraTool.parent.GetSiblingIndex());
                yield return PointerDrag(mouse,edge,new Vector2(Screen.width*1.1f,-Screen.height));
                InsideScreen(info);
                UseTool(info,"Свернуть");yield return null;
                var far=ScreenPoint((RectTransform)ClickTarget(info,"Перенести").transform);
                yield return PointerDrag(mouse,far,new Vector2(230,-Screen.height*.6f));
                InsideScreen(info);
                UseTool(info,"Свернуть");yield return null;
                InsideScreen(info);
                Assert.Zero(view.InspectedId);
                Assert.False(view.ContactFlight.Motor.Released);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator PartCardsDriveSeparateWingsAcrossFocusAndMap()
        {
            yield return PrepareMeridian();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var sim=view.ContactFlight;
                var lab=view.Payload;
                var bus=lab.Bus;
                var lens=view.GetComponent<Camera>();
                var root=GameObject.Find("O4 • Каретка").transform.parent;
                var wings=bus.Parts.Where(p=>p.kind==ModuleKind.SolarWing).ToArray();
                Assert.AreEqual(2,wings.Length);
                var panels=new RectTransform[2];
                for(int i=0;i<2;i++)
                {
                    var p=wings[i];
                    Vector2 Pixel()=>lens.WorldToScreenPoint(root.TransformPoint(p.position-sim.Stack.AxisOrigin));
                    for(int trial=0;trial<10 && view.PartUnderPointer(Pixel())!=p.id;trial++)
                        yield return PointerDrag(mouse,new Vector2(Screen.width*.48f,Screen.height*.72f),new Vector2(Screen.height*.2f,0));
                    Assert.AreEqual(p.id,view.PartUnderPointer(Pixel()),$"panel {i} must be visible");
                    yield return RightPress(mouse,Pixel());
                    yield return null;
                    Assert.AreEqual(p.id,view.InspectedId);
                    panels[i]=ToolFrame("Модуль "+p.id+" • "+p.Spec.Code);
                    UseTool(panels[i],"Закрепить");
                }
                CheckPointerAccess(panels[0]);CheckPointerAccess(panels[1]);
                var first=wings[0].id;
                var second=wings[1].id;
                var stale=ClickTarget(panels[0],"Раскрыть панель").onClick;
                UseTool(panels[0],"Раскрыть панель");yield return null;
                Assert.True(bus.Extended(first));
                Assert.False(bus.Extended(second));
                yield return RunDrive(1.6m);
                Assert.Greater(lab.DriveLoad,0);
                Assert.True(bus.Wing(second).Stowed);
                Tap("Батарея");yield return InterfaceReview("DockWings",3);
                var power=ToolFrame("Энергия борта");
                CheckPointerAccess(power);
                UseTool(power,"Закрепить");
                CheckPointerAccess(panels[0]);CheckPointerAccess(panels[1]);
                Tap("Map");yield return null;yield return null;
                Assert.False(panels[0].gameObject.activeInHierarchy);
                Assert.False(panels[1].gameObject.activeInHierarchy);
                Tap("К ракете    M");yield return null;yield return null;
                Assert.AreSame(panels[1],ToolFrame(panels[1].name));
                Assert.AreSame(power,ToolFrame("Энергия борта"));
                UseTool(panels[1],"Раскрыть панель");yield return null;
                Assert.True(bus.Extended(first));Assert.True(bus.Extended(second));
                UseTool(panels[0],"Сложить панель");yield return null;
                stale.Invoke();
                Assert.False(bus.Extended(first));Assert.True(bus.Extended(second));
                yield return RunDrive((decimal)WingDrive.Duration+.2m);
                Assert.True(bus.Wing(first).Stowed);Assert.True(bus.Wing(second).Ready);
                UseTool(panels[1],"Приблизить");yield return InterfaceReview("DockDetail",3);
                var saved=view.CaptureFlight();
                var old=ClickTarget(panels[1],"Сложить панель").onClick;
                Assert.True(view.RestoreFlight(saved));
                old.Invoke();yield return null;yield return null;
                Assert.True(view.Payload.Bus.Extended(second));
                Assert.False(view.Payload.Bus.Extended(first));
                Assert.False(panels[0]);Assert.False(panels[1]);
                Assert.Zero(view.InspectedId);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator FlightForecastAndEngineKeepShipAndOrders()
        {
            yield return SectionFlight(true);
            var s=view.ContactFlight;
            var o=s.Orders;o.Ignition=false;
            s.Command(view.Snapshot,o);
            yield return RunDrive(1m);
            Assert.True(s.CanDrift);
            var t=s.State.Instant;
            int next=s.NextEvent;
            Tap("Спуск");yield return null;yield return null;
            var plan=ToolFrame("План спуска");
            UseTool(plan,"Закрепить");
            UseTool(plan,"+5 км");yield return null;yield return null;
            var high=plan.GetComponentsInChildren<Text>().Select(x=>x.text).ToArray();
            UseTool(plan,"−5 км");yield return null;yield return null;
            Assert.False(high.SequenceEqual(plan.GetComponentsInChildren<Text>().Select(x=>x.text)));
            Tap("Расчёт тяги");yield return InterfaceReview("DockOrbit",3);
            var engine=ToolFrame("Двигатель");
            InsideScreen(engine);InsideScreen(plan);
            CheckPointerAccess(engine);CheckPointerAccess(plan);
            UseTool(engine,"Свернуть");UseTool(plan,"Свернуть");
            Assert.True(engine.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("Δv")),"speed reserve on the click");
            yield return InterfaceReview("DockSummary",3);
            Assert.True(engine.GetComponentsInChildren<Text>().Any(x=>x.text.StartsWith("Δv")));
            Assert.True(plan.GetComponentsInChildren<Text>().Any(x=>x.text.StartsWith("Возврат")));
            Assert.AreSame(s,view.ContactFlight);
            Assert.AreEqual(next,s.NextEvent);
            Assert.AreEqual(t,s.State.Instant);
            Assert.False(s.Orders.Ignition);
            Assert.True(s.CanDrift);
        }

        [UnityTest] public IEnumerator FlightWindowsReleaseWhenCanvasUnloadsFirst()
        {
            yield return BoardSpectrum();
            Tap("Батарея");yield return null;yield return null;
            var power=ToolFrame("Энергия борта");
            UseTool(power,"Закрепить");
            Tap("Приборы");yield return null;yield return null;
            var desk=GameObject.Find("Окна полёта");
            Assert.True(desk);
            // The order of root destruction differs between scene replacement
            // and leaving Play Mode. Reproduce the desk disappearing first.
            view.enabled=false;
            Object.Destroy(desk);yield return null;
            Assert.False(power);
            Object.Destroy(view.gameObject);yield return null;yield return null;
            Assert.False(view);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif

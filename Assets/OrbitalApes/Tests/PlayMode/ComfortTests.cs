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
        IEnumerator BoardSpectrum()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;
            view.Clock.SetRate(0);
            yield return null;
        }

        [UnityTest] public IEnumerator FlightInstrumentAndPad()
        {
            yield return BoardSpectrum();
            yield return InterfaceReview("Instrument",3);
            var ball=GameObject.Find("Horizon").GetComponent<Graphic>();
            var display=ball.GetComponent<CanvasRenderer>();
            Assert.IsNotNull(display);
            var mesh=display.GetMesh();
            int faces=mesh?mesh.vertexCount:0;
            Assert.IsFalse(display.cull);
            Assert.AreEqual(1,display.materialCount);
            Assert.IsTrue(mesh.colors32.Any(t=>t.b>t.r+90 && t.a==255),"sky");
            Assert.IsTrue(mesh.colors32.Any(t=>t.r>225 && t.g>225),"grid");
            Assert.Greater(faces,100);
        }

        [UnityTest] public IEnumerator FlightMouseOrbitZoomAndReturn()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            var lens=view.GetComponent<Camera>();
            Vector2 a=new(Screen.width*.24f,Screen.height*.6f);
            Vector2 b=a+new Vector2(Screen.height*.64f,-Screen.height*.17f);
            bool raw=InputSystem.settings.scrollDeltaBehavior==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
            void Move(Vector2 at,ushort buttons=0,Vector2 delta=default,float wheel=0)=>
                InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=delta,
                    scroll=new Vector2(0,raw?wheel*120:wheel)});
            try
            {
                Move(a);yield return null;
                var flight=view.ContactFlight;
                var instant=flight.State.Instant;
                var orientation=lens.transform.rotation;
                float initial=view.Dolly;
                int layouts=view.PageBuilds;
                Move(a,wheel:-1);yield return null;yield return null;
                Assert.That(view.Dolly/initial,Is.InRange(1.13f,1.3f),"one wheel detent");
                Move(a,wheel:1);yield return null;yield return null;
                Assert.AreEqual(initial,view.Dolly,.001f);
                Move(a,2);yield return null;
                Move(b,2,b-a);yield return null;
                Move(b);yield return null;yield return null;
                Assert.Greater(view.CameraPitch,.45);
                Assert.Greater(Mathf.Abs(view.ArcTilt),1.65,"full orbit past the previous stop");
                Assert.Greater(Quaternion.Angle(orientation,lens.transform.rotation),45);
                Assert.Zero(view.InspectedId);
                yield return InterfaceReview("OrbitDrag",2);
                float from=view.ArcTilt;
                Move(a);yield return null;
                Move(a,1);yield return null;
                Move(b,1,b-a);yield return null;
                Move(b);yield return null;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(from*Mathf.Rad2Deg,view.ArcTilt*Mathf.Rad2Deg)),Is.GreaterThan(45));
                Move(a,wheel:-3);yield return null;yield return null;
                Assert.Greater(view.Dolly,initial*1.5f);
                Assert.AreEqual(layouts,view.PageBuilds);
                var aim=new Vector3(view.ArcTilt,view.CameraPitch,view.Dolly);
                Tap("Map");yield return null;
                Assert.IsTrue(view.IsMap);
                Tap("К ракете    M");yield return null;yield return null;
                Assert.AreEqual(aim,new Vector3(view.ArcTilt,view.CameraPitch,view.Dolly));
                Assert.AreSame(flight,view.ContactFlight);
                Assert.AreEqual(instant,flight.State.Instant);
                Assert.IsTrue(view.Clock.Paused);
                yield return InterfaceReview("OrbitWide",2);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        static bool FlightLabel(string value)=>Object.FindObjectsByType<Text>().Any(t=>t.isActiveAndEnabled && t.text==value);

        // Calling onClick alone cannot detect an invisible panel which
        // swallows the player's click. Test the actual GraphicRaycaster first.
        static void CheckPointerAccess(Transform layer)
        {
            Canvas.ForceUpdateCanvases();
            var events=UnityEngine.EventSystems.EventSystem.current;
            Assert.IsTrue(events);
            var results=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            var pointer=new UnityEngine.EventSystems.PointerEventData(events);
            int checkedCount=0;
            foreach(var item in layer.GetComponentsInChildren<Selectable>())
            {
                if(!item.IsInteractable() || !item.isActiveAndEnabled)continue;
                var area=(RectTransform)item.transform;
                pointer.Reset();
                pointer.position=area.TransformPoint(area.rect.center);
                events.RaycastAll(pointer,results);
                Assert.IsNotEmpty(results,item.name+" has no pointer target");
                var top=results[0].gameObject;
                Assert.AreSame(item,top.GetComponentInParent<Selectable>(),
                    item.name+" blocked at its centre by "+top.name+" / "+top.transform.parent?.name);
                checkedCount++;
            }
            Assert.Positive(checkedCount);
            Debug.Log("OA pointer check "+layer.name+" "+checkedCount);
        }

        static void CheckFlightSurface()
        {
            Canvas.ForceUpdateCanvases();
            var root=GameObject.Find("Horizon").GetComponentInParent<Canvas>().transform;
            CheckPointerAccess(root);
            var corners=new Vector3[4];
            foreach(var button in root.GetComponentsInChildren<Button>())
            {
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Assert.IsTrue(corners.All(v=>v.x>=-1 && v.y>=-1 && v.x<=Screen.width+1 && v.y<=Screen.height+1),
                    "Control outside viewport "+button.name);
            }
            foreach(var label in root.GetComponentsInChildren<Text>())
            {
                if(!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text))continue;
                Assert.Greater(label.cachedTextGenerator.characterCountVisible,0,label.text);
                if(label.cachedTextGenerator.lineCount>1 || label.cachedTextGenerator.characterCountVisible<label.text.Length)
                    Debug.Log($"OA type check: {label.text} at {label.cachedTextGenerator.fontSizeUsedForBestFit} in {label.rectTransform.rect}");
            }
            Assert.AreEqual(1,Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length);
            Assert.AreEqual(1,Object.FindObjectsByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().Length);
        }

        [UnityTest] public IEnumerator FlightConsoleCanFlyWithoutShortcuts()
        {
            yield return BoardSpectrum();
            var sim=view.ContactFlight;
            var lab=view.Payload;
            view.ReplayRate="";
            yield return InterfaceReview("CalmPad",2);
            Assert.True(FlightLabel("Пауза"));
            view.ReplayRate="0,5×";
            yield return new WaitForSecondsRealtime(.18f);
            Assert.True(FlightLabel("0,5×"));
            view.ReplayRate=" ";
            yield return new WaitForSecondsRealtime(.18f);
            Assert.True(FlightLabel("Пауза"));
            view.ReplayRate=null;
            CheckFlightSurface();
            Assert.True(FlightLabel("Спектр-03"));
            Assert.True(FlightLabel("Старт"));
            Assert.True(FlightLabel("Курс —    Нос +90°"));
            Assert.False(FlightLabel("Новый старт"));
            Assert.False(FlightLabel("Апоцентр"));
            Assert.True(FlightLabel($"{lab.Bus.Charge/lab.Bus.Capacity:P0}"));
            Tap("Батарея");
            yield return InterfaceReview("CalmPower",2);
            CheckFlightSurface();
            Assert.True(FlightLabel("Энергия борта"));
            Assert.True(FlightLabel($"{lab.Bus.Charge/3600:N1} / {lab.Bus.Capacity/3600:N1} Вт·ч"));
            Tap("Камера");yield return null;
            Assert.False(FlightLabel("Энергия борта"));
            Tap("Дальше");yield return null;
            Assert.Greater(view.Dolly,1.15);
            Tap("В центр");yield return null;
            Assert.AreEqual(1,view.Dolly,.001);
            yield return InterfaceReview("CalmCamera",2);
            CheckFlightSurface();
            Tap("X");yield return null;
            Tap("SAS");yield return InterfaceReview("CalmSteering",2);
            Assert.AreEqual(Sas.Manual,sim.Orders.Assist);
            Assert.True(GameObject.Find("Направления SAS"));
            Assert.False(FlightLabel("Отключит автопилот"));
            CheckFlightSurface();
            Tap("Удерживать");yield return null;
            Assert.AreEqual(Sas.Hold,sim.Orders.Assist);
            var lever=Object.FindObjectsByType<Slider>().Single(l=>l.name=="Заданная тяга");
            lever.value=.57f;yield return null;
            Assert.AreEqual(.57,sim.Orders.Throttle,.0001);
            Assert.False(sim.Orders.Ignition);
            lever.value=1;
            Tap("Приборы");yield return InterfaceReview("CalmFull",2);
            CheckFlightSurface();
            Assert.True(FlightLabel("Апоцентр"));
            Assert.False(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("-1198")));
            Tap("Приборы");yield return null;
            Assert.True(lab.Capture(ModuleKind.Densimeter));
            yield return null;yield return null;
            Tap("Передать");yield return null;
            Assert.True(lab.Records.First().pending);
            string save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));yield return null;yield return null;
            Assert.True(FlightLabel("Спектр-03"));
            sim=view.ContactFlight;
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return RunDrive(7m);
            Assert.True(sim.Motor.Released);
            Assert.False(FlightLabel("Автостарт"));
            yield return InterfaceReview("CalmClimb",2);
            CheckFlightSurface();
            Assert.False(FlightLabel("Выполнить шаг"));
            var guidance=sim.Motor.Phase;
            Assert.AreNotEqual(LaunchPhase.Hand,guidance);
            Assert.True(GameObject.Find("Направления SAS"));
            Assert.True(FlightLabel("Автопилот"));
            CheckFlightSurface();
            yield return null;
            Assert.AreEqual(guidance,sim.Motor.Phase);
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Vector2 a=new(Screen.width*.64f,Screen.height*.54f);
                Vector2 b=a+new Vector2(Screen.height*.21f,-Screen.height*.12f);
                void Drag(Vector2 at,ushort buttons=0,Vector2 d=default,float wheel=0)=>
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=d,
                        scroll=new Vector2(0,wheel)});
                var lens=view.GetComponent<Camera>();
                var initial=lens.transform.rotation;
                float zoom=view.Dolly;
                Drag(a);yield return null;
                Drag(a,2);yield return null;
                Drag(b,2,b-a);yield return null;
                Drag(b,wheel:-2);yield return null;
                yield return null;
                Assert.Greater(Quaternion.Angle(initial,lens.transform.rotation),25);
                Assert.Greater(view.Dolly,zoom);
                Assert.Zero(view.InspectedId);
                Assert.AreSame(sim,view.ContactFlight);
                Assert.AreEqual(0,sim.StageIndex);
                yield return InterfaceReview("CalmOrbit",2);
                Tap("Камера");yield return null;
                Tap("В центр");yield return null;
                Tap("X");yield return null;
                Assert.AreEqual(1,view.Dolly,.001);
            }
            finally{InputSystem.RemoveDevice(mouse);}
            Tap("Защитить");yield return null;
            view.TriggerStage(true);yield return null;
            Assert.False(sim.Recovery.Detached);
            Tap("Снять защиту");yield return null;
            Tap("Menu");yield return InterfaceReview("CalmPause",1);
            CheckPointerAccess(GameObject.Find("Продолжить полёт").GetComponentInParent<Canvas>().transform);
            Tap("Новый старт");yield return InterfaceReview("CalmRestart",1);
            CheckPointerAccess(GameObject.Find("Продолжить полёт").GetComponentInParent<Canvas>().transform);
            Tap("Продолжить полёт");yield return null;
            Assert.AreSame(sim,view.ContactFlight);
            Assert.True(view.Clock.Paused);
            view.Clock.SetRate(1);yield return null;
            Tap("Menu");yield return null;
            Assert.True(view.Clock.Paused);
            Tap("Новый старт");yield return null;
            Tap("X");yield return null;
            Assert.AreEqual(1,view.Clock.Rate);
            Assert.AreSame(sim,view.ContactFlight);
            Tap("Menu");yield return null;
            Tap("Новый старт");yield return null;
            Tap("Начать заново");yield return null;yield return null;
            Assert.AreNotSame(sim,view.ContactFlight);
            Assert.False(view.ContactFlight.Motor.Released);
            Assert.True(view.Clock.Paused);
            Assert.True(FlightLabel("Спектр-03"));
        }

        [UnityTest] public IEnumerator FlightLargeTypeAndPowerControls()
        {
            yield return PrepareMeridian();
            // The test changes only the running view, never the saved preference.
            void Set(string key,object value)=>typeof(AurelisView).GetField(key,
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view,value);
            Set("uiScale",1.1f);Set("bigText",true);Set("compact",false);
            view.FocusInterface=false;
            yield return InterfaceReview("CalmLarge",2);
            CheckFlightSurface();
            Tap("Батарея");yield return null;
            Tap("Панели");yield return null;
            Assert.True(view.Payload.Bus.Deployed);
            yield return RunDrive(1.7m);
            Assert.Greater(view.Payload.DriveLoad,0);
            yield return InterfaceReview("CalmWing",2);
            CheckFlightSurface();
            Tap("Панели");yield return null;
            Assert.False(view.Payload.Bus.Deployed);
            Assert.False(view.ScienceOpen);
            Assert.True(view.Clock.Paused);
        }

        [UnityTest] public IEnumerator FlightMouseSteeringReleasesAndNeverStealsCamera()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var sim=view.ContactFlight;
                var normal=sim.State.Attitude.c2;
                void Send(Vector2 at,ushort buttons,Vector2 d=default)=>
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=d});
                Vector2 Centre()
                {
                    var r=GameObject.Find("Horizon").GetComponent<RectTransform>();
                    return r.TransformPoint(r.rect.center);
                }
                Tap("E46    J");view.Clock.SetRate(0);
                yield return RunDrive(4m);
                Assert.IsTrue(sim.Motor.Released);
                var a=Centre();
                var dy=new Vector2(0,Screen.height*.046f);
                Send(a,0);yield return null;
                Send(a,1);yield return null;
                Send(a+dy,1,dy);yield return null;yield return null;
                Assert.AreEqual(Sas.Vertical,sim.Orders.Assist);
                Assert.Zero(sim.Orders.Stick.x);
                Send(a+dy,0);yield return null;yield return null;
                Assert.False(FlightLabel("Стабилизация"));
                Assert.True(GameObject.Find("Направления SAS"));
                Tap("SAS");yield return null;yield return null;
                Assert.AreEqual(Sas.Manual,sim.Orders.Assist);
                a=Centre();
                Vector3 aim()=>new(view.ArcTilt,view.CameraPitch,view.Dolly);
                var original=aim();
                Send(a,0);yield return null;
                Send(a,1);yield return null;
                Send(a+dy,1,dy);yield return null;yield return null;
                Assert.Less(sim.Orders.Stick.x,-.4);
                Assert.Zero(sim.Orders.Stick.y);
                Assert.AreEqual(original,aim());
                yield return RunDrive(1.75m);
                Assert.Less(Unity.Mathematics.math.dot(normal,sim.State.Attitude.c2),.9999,"physical attitude responds");
                yield return InterfaceReview("CalmStick",2);
                Send(a+dy,0);yield return null;yield return null;
                Assert.Zero(Unity.Mathematics.math.lengthsq(sim.Orders.Stick));
                var dx=new Vector2(dy.y,0);
                Send(a,0);yield return null;
                Send(a,2);yield return null;
                Send(a+dx,2,dx);yield return null;yield return null;
                Assert.Greater(sim.Orders.Stick.z,.4);
                Assert.Zero(view.InspectedId);
                Assert.AreEqual(original,aim());
                Tap("Наука    N");yield return null;yield return null;
                Assert.Zero(Unity.Mathematics.math.lengthsq(sim.Orders.Stick));
                Send(a+dx,0);yield return null;
                Tap("X");yield return null;yield return null;
                Assert.Zero(Unity.Mathematics.math.lengthsq(sim.Orders.Stick));
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator FlightFindCraftAfterPanAndZoomAndPause()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                var sim=view.ContactFlight;
                bool raw=InputSystem.settings.scrollDeltaBehavior==
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                    Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
                void Send(Vector2 at,ushort buttons=0,Vector2 d=default,float wheel=0)=>
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=d,
                        scroll=Vector2.up*(raw?120*wheel:wheel)});
                void KeyPress(params UnityEngine.InputSystem.Key[] codes)=>InputSystem.QueueStateEvent(keys,new KeyboardState(codes));
                Vector2 a=new(Screen.width*.37f,Screen.height*.6f);
                Send(a);KeyPress();yield return null;
                int layouts=view.PageBuilds;
                Assert.IsNull(GameObject.Find("К аппарату"));
                Send(a,4);yield return null;
                var delta=new Vector2(-Screen.width*.14f,-Screen.height*.12f);
                Send(a+delta,4,delta);yield return null;
                Send(a+delta);yield return null;
                for(int i=0;i<5;i++){Send(a,wheel:-4);yield return null;}
                yield return null;yield return null;
                Assert.Greater(view.Dolly,22);
                Assert.AreEqual(layouts,view.PageBuilds);
                Assert.True(GameObject.Find("К аппарату"));
                var loc=GameObject.Find("Ориентир аппарата").GetComponent<RectTransform>();
                float x=loc.transform.position.x/Screen.width;
                Assert.That(x,Is.InRange(.25f,.42f));
                yield return InterfaceReview("CalmLocator",6);
                var rect=GameObject.Find("К аппарату").GetComponent<RectTransform>();
                Vector2 tap=rect.TransformPoint(rect.rect.center);
                Send(tap);yield return null;
                Send(tap,1);yield return null;
                Send(tap);yield return null;yield return null;
                Assert.AreEqual(1,view.Dolly);
                Assert.IsNull(GameObject.Find("К аппарату"));
                Assert.IsTrue(view.Clock.Paused);
                Tap("Map");yield return null;
                Assert.IsTrue(view.IsMap);
                KeyPress(UnityEngine.InputSystem.Key.Escape);yield return null;
                KeyPress();yield return null;
                Assert.IsTrue(view.CloseProbe);
                Assert.AreSame(sim,view.ContactFlight);
                KeyPress(UnityEngine.InputSystem.Key.Escape);yield return null;
                KeyPress();yield return null;
                Assert.IsTrue(FlightLabel("Полёт на паузе"));
                Tap("Продолжить полёт");yield return null;
                Assert.AreSame(sim,view.ContactFlight);
                Assert.IsTrue(view.Clock.Paused);
                Assert.AreEqual(1,view.Dolly);
            }
            finally
            {
                InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
#endif

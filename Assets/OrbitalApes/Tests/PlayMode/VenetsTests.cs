#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        const string Key="OA.Venets.Session.1";
        string previous;
        AurelisView view;
        InputSettings runtimeInput,sourceInput;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousFocus;
        Mouse[] nativePointers;
        [UnitySetUp] public IEnumerator Load()
        {
            // The test runner can be behind another window. Keep synthetic
            // pointer events in the player without dirtying the input asset.
            sourceInput=InputSystem.settings;
            previousBackground=sourceInput.backgroundBehavior;
            previousFocus=sourceInput.editorInputBehaviorInPlayMode;
            // InputManager destroys the transient default when its settings object is replaced.
            // Retain that instance across scene loads. Clone only the user's persistent asset.
            runtimeInput=UnityEditor.EditorUtility.IsPersistent(sourceInput)?Object.Instantiate(sourceInput):sourceInput;
            if(runtimeInput!=sourceInput)InputSystem.settings=runtimeInput;
            runtimeInput.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            runtimeInput.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            // Do not let an actual movement of the desktop pointer replace
            // the virtual test device mid-gesture. Only filter Unity input.
            nativePointers=InputSystem.devices.OfType<Mouse>().Where(m=>m.native && m.enabled).ToArray();
            foreach(var m in nativePointers)InputSystem.DisableDevice(m,keepSendingEvents:true);
            previous=PlayerPrefs.HasKey(Key)?PlayerPrefs.GetString(Key):null;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);view.Clock.Seek(default);
            yield return null;
            view.MainMenu();
            yield return null;
            Tap("Космодром «Венец»");
            view.Clock.SetRate(0);
            yield return null;
            yield return null;
        }
        [TearDown] public void Restore()
        {
            if(nativePointers!=null)foreach(var m in nativePointers)if(m.added)InputSystem.EnableDevice(m);
            if(sourceInput && runtimeInput==sourceInput)
            {
                sourceInput.backgroundBehavior=previousBackground;
                sourceInput.editorInputBehaviorInPlayMode=previousFocus;
            }
            else
            {
                if(sourceInput)InputSystem.settings=sourceInput;
                if(runtimeInput)Object.Destroy(runtimeInput);
            }
            if(previous==null) PlayerPrefs.DeleteKey(Key); else PlayerPrefs.SetString(Key,previous);
            PlayerPrefs.Save();
        }
        // The editor can resolve UI actions a frame after adding the synthetic mouse.
        // Settle the pointer before the first down event. Never replay a click or drag.
        static IEnumerator PositionTestMouse(Mouse mouse,Vector2 pixel)
        {
            InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel});
            yield return null;
            for(int i=0;i<4 && (Mouse.current!=mouse ||
                (mouse.position.ReadValue()-pixel).sqrMagnitude>.25f);i++)yield return null;
            yield return null;
            Assert.AreSame(mouse,Mouse.current,"Unexpected input device before gesture");
            Assert.LessOrEqual((mouse.position.ReadValue()-pixel).sqrMagnitude,.25f,"Initial pointer position");
        }

        static void Tap(string title)
        {
            var options=Object.FindObjectsByType<Button>().Where(x=>x.name==title).ToArray();
            Assert.AreEqual(1,options.Length,"Активная кнопка «"+title+"»");
            var b=options[0];
            Assert.True(b.IsInteractable(),title);b.onClick.Invoke();
        }

        [UnityTest] public IEnumerator PlaceRailOffCentreAndKeepCamera()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var lens=view.GetComponent<Camera>();
            var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                var tank=w.Drawing.Find(7);
                Vector2 OnScreen(Vector3 p)=>lens.WorldToScreenPoint(root.TransformPoint(p));
                var reference=OnScreen(w.Drawing.Find(1).position);
                Vector2 pixel=OnScreen(tank.position+Vector3.up*1.72f+Vector3.forward*.4f+Vector3.right*.3f);
                void Move(Vector2 p,short button=0)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=(ushort)button});
                void KeyPress(params Key[] key)=>InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                Move(pixel);KeyPress(UnityEngine.InputSystem.Key.X);yield return null;KeyPress();yield return null;
                Tap("Взять D2");yield return null;
                Move(pixel);yield return null;
                Assert.AreEqual(8,w.Drawing.parts.Count,"preview must not mutate the drawing");
                Move(pixel,1);yield return null;Move(pixel);yield return null;
                var rail=w.Active;
                Assert.AreEqual(10,w.Drawing.parts.Count);
                Assert.AreEqual(tank.id,rail.parent);
                Assert.That(rail.position.y-tank.position.y,Is.InRange(1.35f,2.1f));
                Assert.Greater(Mathf.Abs(rail.position.z-tank.position.z),.15f);
                Assert.AreEqual(2,w.Partners);
                Assert.Less(Vector2.Distance(reference,OnScreen(w.Drawing.Find(1).position)),.2f);
                Tap("Взять T4");yield return null;
                Vector2 socket=OnScreen(rail.position+rail.rotation*Vector3.right*.16f);
                Move(socket);yield return null;
                Move(socket,1);yield return null;Move(socket);yield return null;
                Assert.AreEqual(12,w.Drawing.parts.Count);
                Assert.AreEqual(rail.id,w.Active.parent);
                Assert.AreEqual(2,w.Partners);
                Tap("E9");yield return null;
                Assert.AreEqual(14,w.Drawing.parts.Count);
                Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
                Assert.AreEqual(3,view.BuildPlan.Stages.Count);
                string original=w.Drawing.Encode();
                Tap("Взять D2");yield return null;
                Move(pixel+Vector2.right*Screen.width*.11f);yield return null;
                KeyPress(UnityEngine.InputSystem.Key.Escape);yield return null;KeyPress();yield return null;
                Assert.AreEqual(original,w.Drawing.Encode());
                KeyPress(UnityEngine.InputSystem.Key.LeftCtrl,UnityEngine.InputSystem.Key.Z);yield return null;KeyPress();yield return null;
                Assert.AreEqual(12,w.Drawing.parts.Count);
                KeyPress(UnityEngine.InputSystem.Key.LeftCtrl,UnityEngine.InputSystem.Key.Y);yield return null;KeyPress();yield return null;
                Assert.AreEqual(original,w.Drawing.Encode());
                Assert.Less(Vector2.Distance(reference,OnScreen(w.Drawing.Find(1).position)),.2f);
            }
            finally{InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);}
        }

        [UnityTest] public IEnumerator AxisGestureEditsOnceAndEscRestoresBranch()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                void Press(params Key[] key)=>InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                void Move(Vector2 at,ushort b)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=b});
                w.Selected=7;
                string original=w.Drawing.Encode();
                var engine=w.Drawing.Find(8).position;
                Press(UnityEngine.InputSystem.Key.Digit2);yield return null;Press();yield return null;
                Vector2 Tip(string axis)
                {
                    var r=(RectTransform)Object.FindObjectsByType<Button>().Single(b=>b.name=="Ось "+axis).transform;
                    return r.TransformPoint(r.rect.center);
                }
                var from=Tip("Y");
                var end=from+Vector2.up*(Screen.height*.04f);
                Move(from,0);yield return null;Move(from,1);yield return null;
                Move(end,1);yield return null;yield return null;
                Assert.AreEqual(original,w.Drawing.Encode(),"preview only");
                Move(end,0);yield return null;yield return null;
                var delta=w.Drawing.Find(8).position-engine;
                Assert.Greater(delta.y,.01f,"move entire subtree");
                Assert.That(delta.x,Is.Zero.Within(.0001));
                Assert.That(delta.z,Is.Zero.Within(.0001));
                Tap("Undo2");yield return null;
                Assert.AreEqual(original,w.Drawing.Encode());
                w.Selected=7;
                Press(UnityEngine.InputSystem.Key.Digit3);yield return null;Press();yield return null;
                from=Tip("X");
                Move(from,0);yield return null;Move(from,1);yield return null;
                Move(end,1);yield return null;Press(UnityEngine.InputSystem.Key.Escape);yield return null;
                Press();Move(end,0);yield return null;
                Assert.AreEqual(original,w.Drawing.Encode(),"releasing after cancel must not edit");
            }
            finally{InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);}
        }

        [UnityTest] public IEnumerator StoreAndPlaceBoosterInOneUndoStep()
        {
            const string file="OA.Workshop.Drawing.1.0.subassembly.1";
            string backup=PlayerPrefs.HasKey(file)?PlayerPrefs.GetString(file):null;
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                PlayerPrefs.DeleteKey(file);
                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                yield return LoadVector();
                var w=view.Workbench;
                var lens=view.GetComponent<Camera>();
                var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
                Vector2 pixel=lens.WorldToScreenPoint(root.TransformPoint(w.Drawing.Find(7).position+Vector3.right*.42f));
                void Move(ushort b)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel,buttons=b});
                Move(0);InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.X));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                Tap("Сборки");yield return null;
                Tap("Большой блок");yield return null;
                Move(1);yield return null;Move(0);yield return null;
                Assert.AreEqual(16,w.Drawing.parts.Count);
                Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
                Assert.AreEqual(ModuleKind.Radial,w.Active.kind);
                Tap("01    Сохранить ветвь");yield return null;
                var saved=VehicleWorkshop.ReadBranch(PlayerPrefs.GetString(file));
                Assert.AreEqual(4,saved.parts.Count);
                Tap("Undo2");yield return null;
                Assert.AreEqual(8,w.Drawing.parts.Count);
                Tap("01   Боковой разделитель");yield return null;
                Move(1);yield return null;Move(0);yield return null;
                Assert.AreEqual(16,w.Drawing.parts.Count);
                Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
                Assert.AreEqual(2,w.Partners);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);
                if(backup==null)PlayerPrefs.DeleteKey(file);else PlayerPrefs.SetString(file,backup);
                PlayerPrefs.Save();
            }
        }

        [UnityTest] public IEnumerator TallStackFitsBetweenTheBayControls()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            w.Selected=7;
            for(int i=0;i<11;i++)view.PlaceModule(ModuleKind.TankL);
            view.FrameVehicle();
            yield return null;yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            Assert.AreEqual(107.21,view.BuildPlan.Stages[0].Height,.001);
            var camera=view.GetComponent<Camera>();
            var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            foreach(var part in w.Drawing.parts)
                foreach(var local in new[]{part.Bottom,part.Top})
                {
                    var screen=camera.WorldToViewportPoint(root.TransformPoint(local));
                    Assert.Greater(screen.z,0);
                    Assert.That(screen.y,Is.InRange(.10f,.90f),part.Spec.Code);
                }
            view.PlaceModule(ModuleKind.TankL);
            Assert.IsFalse(VehiclePlan.TryCompile(w.Drawing,out _,out _),"Legacy report still warns above 110 m");
            Assert.NotNull(view.BuildPlan);
            Assert.IsNotEmpty(view.BuildIssue);
            Assert.IsTrue(view.RollOut(),"An advisory must not prevent roll-out in the sandbox");
            yield return null;
            Assert.IsTrue(view.LaunchLab);
            Assert.Greater(view.ContactFlight.Stack.Height,110);
        }

        [UnityTest] public IEnumerator DropOnPlusCreatesSeparateRowInOneGesture()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Tap("Ступени");yield return null;
                string original=w.Drawing.Encode();
                Vector2 Centre(string label)
                {
                    var r=(RectTransform)Object.FindObjectsByType<Button>().Single(b=>b.name==label).transform;
                    return r.TransformPoint(r.rect.center);
                }
                var from=Centre("Действие 5");
                var to=Centre("Вставить перед 0");
                void Drag(Vector2 at,ushort b)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=b});
                Drag(from,0);yield return null;Drag(from,1);yield return null;
                Drag(Vector2.Lerp(from,to,.5f),1);yield return null;
                Drag(to,1);yield return null;Drag(to,0);yield return null;yield return null;
                Assert.AreEqual(4,w.Drawing.sequenceSize);
                Assert.AreEqual(2,new StageSequence(w.Drawing).At(5));
                Assert.AreEqual(5,w.Selected);
                Assert.True(view.BuildPlan.Stages[1].WaitForIgnition);
                Tap("Undo2");yield return null;
                Assert.AreEqual(original,w.Drawing.Encode());
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator DragIgnitionToNewEventThenCoastAndRestore()
        {
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Tap("Очередь");yield return null;
                Tap("Вставить перед 0");yield return null;
                Assert.AreEqual(4,w.Drawing.sequenceSize);
                Assert.IsNotNull(view.BuildPlan);
                Vector2 Centre(string label)
                {
                    var r=Object.FindObjectsByType<Button>().Single(b=>b.name==label).transform as RectTransform;
                    return r.TransformPoint(r.rect.center);
                }
                var from=Centre("Действие 5");
                var to=Centre("Ступень 1");
                void Drag(Vector2 at,short buttons)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=(ushort)buttons});
                Drag(from,0);yield return null;Drag(from,1);yield return null;
                Drag(Vector2.Lerp(from,to,.5f),1);yield return null;
                Drag(to,1);yield return null;Drag(to,0);yield return null;yield return null;
                Assert.AreEqual(2,new StageSequence(w.Drawing).At(5),"dragged motor");
                Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
                Assert.True(view.BuildPlan.Stages[1].WaitForIgnition);
                Tap("Undo2");yield return null;
                Assert.False(view.BuildPlan.Stages[1].WaitForIgnition);
                Tap("Redo2");yield return null;
                Assert.True(view.BuildPlan.Stages[1].WaitForIgnition);
                Tap("На стартовую А");yield return null;yield return null;
                var start=view.Snapshot.Instant.Total;
                Tap("Автостарт");view.Clock.SetRate(0);
                for(int i=1;i<=26;i++){view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.2m));yield return null;}
                Tap("D1    J");yield return null;
                Assert.True(view.ContactFlight.Motor.Waiting);
                var save=view.CaptureFlight();
                Assert.True(view.RestoreFlight(save));yield return null;
                Assert.True(view.ContactFlight.Motor.Waiting);
                view.Clock.Seek(SimulationInstant.FromSeconds(start+5.4m));yield return null;
                Assert.Zero(view.ContactFlight.Thrust);
                Tap("E9    J");yield return null;
                view.Clock.Seek(SimulationInstant.FromSeconds(start+5.6m));yield return null;
                Assert.Greater(view.ContactFlight.Thrust,0);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator ProgramFromDeskAndEditWhileAirborne()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            Tap("Ступени");yield return null;
            Tap("Действие 5");yield return null;
            Tap("Отдельно");yield return null;
            Assert.True(view.BuildPlan.Stages[1].WaitForIgnition);
            Tap("По схеме");yield return null;
            Assert.False(view.BuildPlan.Stages[1].WaitForIgnition);
            Tap("К сборке");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            decimal start=view.Snapshot.Instant.Total;
            Tap("Автостарт");view.Clock.SetRate(0);
            for(int i=1;i<=26;i++){view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.2m));yield return null;}
            var sim=view.ContactFlight;
            Assert.True(sim.Motor.Released);
            double kg=sim.Motor.Fuel;
            Tap("Ступень   01");yield return null;
            Assert.True(view.Clock.Paused);
            Tap("Действие 5");yield return null;
            Tap("Отдельно");yield return null;
            Assert.False(sim.Vehicle.Stages[1].WaitForIgnition,"editing is provisional");
            Tap("Применить");yield return null;
            Assert.True(sim.Vehicle.Stages[1].WaitForIgnition);
            Assert.AreEqual(kg,sim.Motor.Fuel,1e-6);
            Tap("D1    J");yield return null;
            Assert.True(sim.Motor.Waiting);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            Assert.True(view.ContactFlight.Motor.Waiting);
            Tap("E9    J");yield return null;
            Assert.False(view.ContactFlight.Motor.Waiting);
        }

        [UnityTest] public IEnumerator RehearsalDoesNotDetachHardwareAndLockProtectsManualStage()
        {
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var original=w.Drawing.Encode();
            var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            int Visible()=>root.GetComponentsInChildren<MeshRenderer>().Count(r=>r.enabled);
            Assert.AreEqual(8,Visible());
            Tap("Ступени");yield return null;
            Tap("Проверить по шагам");yield return null;
            Tap("Далее");yield return null;
            Tap("Далее");yield return null;
            Assert.AreEqual(5,Visible());
            Tap("Готово");yield return null;
            Assert.AreEqual(8,Visible());
            Tap("К сборке");yield return null;
            Assert.AreEqual(original,w.Drawing.Encode());
            Tap("На стартовую А");yield return null;yield return null;
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                var sim=view.ContactFlight;
                void Press(params UnityEngine.InputSystem.Key[] codes)=>InputSystem.QueueStateEvent(keys,new KeyboardState(codes));
                Press(UnityEngine.InputSystem.Key.LeftAlt,UnityEngine.InputSystem.Key.L);yield return null;Press();yield return null;
                Press(UnityEngine.InputSystem.Key.Space);yield return null;Press();yield return null;
                Assert.False(sim.Orders.Ignition);
                Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;yield return null;
                sim=view.ContactFlight;
                Press(UnityEngine.InputSystem.Key.Space);yield return null;Press();yield return null;
                Assert.False(sim.Orders.Ignition,"lock must survive save");
                Press(UnityEngine.InputSystem.Key.LeftCtrl,UnityEngine.InputSystem.Key.Space);yield return null;Press();yield return null;
                Assert.False(view.Clock.Paused);
                Assert.False(sim.Orders.Ignition);
                Press(UnityEngine.InputSystem.Key.LeftCtrl,UnityEngine.InputSystem.Key.Space);yield return null;Press();yield return null;
                Assert.True(view.Clock.Paused);
                Press(UnityEngine.InputSystem.Key.LeftAlt,UnityEngine.InputSystem.Key.L);yield return null;Press();yield return null;
                Press(UnityEngine.InputSystem.Key.Space);yield return null;
                Assert.True(sim.Orders.Ignition);
                view.Clock.SetRate(0);
                var t=view.Snapshot.Instant.Total;
                for(int i=1;i<=23;i++){view.Clock.Seek(SimulationInstant.FromSeconds(t+i*.2m));yield return null;}
                Assert.True(sim.Motor.Released);
                Assert.AreEqual(0,sim.StageIndex,"holding Space must not fire two actions");
                Press();yield return null;
                Press(UnityEngine.InputSystem.Key.Space);yield return null;Press();yield return null;
                Assert.AreEqual(1,sim.StageIndex);
                Assert.False(sim.Recovery.Detached);
            }
            finally{InputSystem.RemoveDevice(keys);}
        }

        [UnityTest] public IEnumerator VehicleFromCatalogToUpperStage()
        {
            view.FocusInterface=true;
            const string file="OA.Workshop.Drawing.1.0";
            string backup=PlayerPrefs.HasKey(file)?PlayerPrefs.GetString(file):null;
            string title=PlayerPrefs.HasKey(file+".title")?PlayerPrefs.GetString(file+".title"):null;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                PlayerPrefs.DeleteKey(file);
                PlayerPrefs.DeleteKey(file+".title");
                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                yield return LoadVector();
                var w=view.Workbench;
                Assert.AreEqual(8,w.Drawing.parts.Count);
                var mesh=view.Center.Root.GetComponentsInChildren<MeshFilter>().First(r=>r.sharedMesh.name=="Венец · C1").sharedMesh;
                Assert.Greater(mesh.vertexCount,500);
                var camera=view.GetComponent<Camera>();
                var before=camera.transform.rotation;
                float mouseX=Screen.width/2f;
                void MouseFrame(short keys,float dx)=>InputSystem.QueueStateEvent(mouse,new MouseState{
                    position=new Vector2(mouseX+=dx,Screen.height/2f),delta=new Vector2(dx,0),buttons=(ushort)keys});
                MouseFrame(0,0);yield return null;MouseFrame(2,31);yield return null;
                MouseFrame(2,31);yield return null;MouseFrame(0,0);yield return null;
                Assert.Greater(Quaternion.Angle(before,camera.transform.rotation),1);
                Tap("FolderOpen");yield return null;Tap("Новый чертёж");yield return null;
                Assert.IsEmpty(w.Drawing.parts);
                foreach(var id in new[]{"C1","P1","H1","T4","E9","D1","T16","E46"})
                {
                    Tap(id);yield return null;
                }
                Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
                Assert.AreEqual(2,view.BuildPlan.Stages.Count);
                Tap("Очередь");yield return null;
                yield return InterfaceReview("CalmQueue");
                int builds=view.PageBuilds;
                Tap("Ступень 1");yield return null;
                Assert.AreEqual(ModuleKind.Decoupler,w.Active.kind);
                Assert.AreEqual(builds,view.PageBuilds);
                Tap("Вручную   /   по команде");yield return null;
                Assert.True(view.BuildPlan.Stages[0].Automatic);
                Tap("Авто   /   пустой бак");yield return null;
                Assert.False(view.BuildPlan.Stages[0].Automatic);
                Tap("Save");yield return null;
                Assert.AreEqual(18,view.BuildPlan.Ablator);
                string original=PlayerPrefs.GetString(file);
                Assert.IsNotEmpty(original);
                Tap("FolderOpen");yield return null;
                Tap("Новый чертёж");yield return null;
                Tap("FolderOpen");yield return null;
                Tap("01     Проект-01");yield return null;
                Tap("Сохранить");yield return null;
                Assert.AreEqual(original,PlayerPrefs.GetString(file));
                Assert.True(view.ReadDrawing(0));yield return null;
                Tap("Menu");yield return null;
                Tap("Copy");yield return null;
                Assert.IsNotNull(view.BuildPlan,"the copy should still be held");
                Assert.AreEqual(8,w.Drawing.parts.Count);
                Assert.True(view.ReadDrawing(0));yield return null;
                Assert.AreEqual(8,w.Drawing.parts.Count);
                Tap("На стартовую А");yield return null;yield return null;
                Assert.False(mesh);
                var s=view.ContactFlight;
                Assert.AreEqual(15750,s.Motor.Fuel);
                Assert.AreEqual(2,s.Vehicle.Stages.Count);
                Assert.Less(math.distance(view.Center.Pad,s.Stand),.001);
                decimal start=view.Snapshot.Instant.Total;
                Tap("Автостарт");view.Clock.SetRate(0);
                for(int i=1;i<=21;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.2m));yield return null;
                }
                Assert.True(s.Motor.Released);
                Tap("D1 + E9    J");yield return null;
                Assert.AreEqual(1,s.StageIndex);
                view.Clock.Seek(SimulationInstant.FromSeconds(start+4.41m));yield return null;
                var saved=view.CaptureFlight();
                var current=s.Working;
                Assert.Greater(s.Thrust,0);
                Assert.False(view.RestoreFlight(saved.Replace("OA-VE.1","OA-VE.0")));
                Assert.True(view.RestoreFlight(saved));yield return null;
                var restored=view.ContactFlight;
                Assert.AreEqual(1,restored.StageIndex);
                Assert.Less(math.distance(current.Position,restored.Working.Position),.0001);
                Assert.AreEqual(s.Motor.Fuel,restored.Motor.Fuel,.0001);
                view.TriggerStage(true);yield return null;
                Assert.True(restored.Recovery.Detached);
                Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
                Assert.True(view.ContactFlight.Recovery.Detached);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                void RestoreValue(string key,string value)
                {
                    if(value==null)PlayerPrefs.DeleteKey(key);else PlayerPrefs.SetString(key,value);
                }
                RestoreValue(file,backup);RestoreValue(file+".title",title);
                PlayerPrefs.Save();
            }
        }

        [UnityTest] public IEnumerator SurveyAndOrigin()
        {
            var c=view.Center;
            Assert.True(view.AtCenter && view.Near);
            Assert.AreEqual(7,c.Root.GetComponentsInChildren<BoxCollider>().Length);
            Assert.AreEqual(8,c.Root.GetComponentsInChildren<LODGroup>().Length);
            Assert.AreEqual(1200027,math.length(c.Origin),.001);
            Assert.AreEqual(1,math.determinant(Venets.Basis),1e-10);
            Assert.Greater(c.SunHeight,.3);
            var position=c.Root.localPosition;
            var date=view.Snapshot.Instant;
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(50000,5000,-4000));
            view.Clock.Seek(SimulationInstant.FromSeconds(date.Total+21600));
            yield return null;
            Assert.Less(c.SunHeight,-.3);
            Assert.Less(Vector3.Distance(position,c.Root.localPosition),.02);
            Assert.AreEqual(0,math.distance(math.normalize(c.Origin),Venets.Up),1e-12);
            var atlas=UnityEditor.AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            Assert.AreEqual(1,(int)atlas.At(Venets.Up).Biome);
            Assert.AreEqual(2,(int)atlas.At(math.normalize(c.Pad)).Landmass);
            Assert.AreEqual(0,(int)atlas.At(math.normalize(c.Origin+Venets.Basis.c2*540)).Landmass);
            foreach(var site in Venets.Sites)
            {
                double3 d=math.normalize(c.Planet(site.At));
                Assert.AreEqual(2,(int)atlas.At(d).Landmass);
                Assert.Less(atlas.Sample(d,1200000,out _),1.6);
            }
        }

        static void Roads(Venets center,TerrainColliders terrain)
        {
            int bridges=0,points=0;
            for(int j=0;j<center.RoadCount;j++)
            {
                var route=center.Road(j,out bool elevated);
                if(elevated){bridges++;continue;}
                for(int i=0;i<route.Length;i++)
                {
                    points++;
                    double distance=terrain.SurfaceDistance(center.Planet(route[i]));
                    Assert.That(distance,Is.InRange(.29,.48),"Road "+j+" node "+i);
                    if(i>0) Assert.Less(Vector3.Distance(route[i-1],route[i]),5);
                }
            }
            Assert.AreEqual(1,bridges);
            Assert.Greater(points,800);
        }

        [Test] public void RoadGeometryAndConnections()
        {
            var links=VenetsPlan.Roads;
            Assert.AreEqual(15,links.Count);
            bool Connects(Vector3 at,int other)=>links[other].Nodes.Any(n=>(at-n).sqrMagnitude<.01f);
            for(int i=1;i<=5;i++)
            {
                var left=links[i-1].Nodes;
                var right=links[i].Nodes;
                Assert.AreEqual(left[^1],right[0]);
                Assert.Less(Vector3.Angle(left[^1]-left[^2],right[1]-right[0]),2);
            }
            foreach(var pair in new[]{(6,0),(7,0),(8,1),(9,2),(10,1),(12,2)})
                Assert.True(Connects(links[pair.Item1].Nodes[0],pair.Item2));
            Assert.True(Connects(links[12].Nodes[^1],11));
            Assert.True(Connects(links[14].Nodes[^1],13));
            foreach(var link in links)
            {
                bool freight=link.Use==VenetsPlan.Type.Haul;
                Assert.GreaterOrEqual(link.MinRadius,freight?80:30,link.Name);
                Assert.Less(link.Grade,freight?.035:link.Use==VenetsPlan.Type.Access?.1:.07,link.Name);
                Assert.That(link.Crossfall,Is.InRange(.005,.02));
                Assert.GreaterOrEqual(link.Width,freight?16:5);
                if(!freight) continue;
                foreach(var n in link.Nodes){
                    Assert.Greater(n.y+27.36-VenetsRelief.Bed(n.x,n.z),.14,"Deck "+n);
                    foreach(var site in Venets.Sites.Skip(1).Take(4)){
                        var d=n-site.At;
                        float dx=Mathf.Max(0,Mathf.Abs(d.x)-site.Span.x*.5f);
                        float dz=Mathf.Max(0,Mathf.Abs(d.z)-site.Span.z*.5f);
                        Assert.Greater(dx*dx+dz*dz,64,"Haul width near "+site.Name);
                    }
                }
            }
        }

        [UnityTest] public IEnumerator PortLightingFollowsStarAndQuality()
        {
            var c=view.Center;
            var cinema=c.Cinema;
            var time=view.Snapshot.Instant;
            foreach(var tier in new[]{SpaceQuality.Performance,SpaceQuality.High,SpaceQuality.Ultra,SpaceQuality.High}){
                view.SetSpaceQuality(tier);
                yield return null;
                yield return null;
                Assert.AreEqual(tier,cinema.Tier);
                var dir=(Vector3)Shader.GetGlobalVector("_PortSun");
                Assert.AreEqual(c.SunHeight,dir.y,1e-4);
                Assert.AreEqual(1,dir.magnitude,1e-4);
                Assert.AreEqual(7,Shader.GetGlobalVector("_PortOptions").y);
                Assert.AreEqual(1,Shader.GetGlobalVector("_PortOptions").z);
                var depth=Shader.GetGlobalTexture("_PortDepth") as RenderTexture;
                var field=Shader.GetGlobalTexture("_PortField") as RenderTexture;
                Assert.True(depth && depth.IsCreated() && field && field.IsCreated());
                Assert.AreEqual(tier==SpaceQuality.Performance?1536:tier==SpaceQuality.High?3072:4096,depth.width);
                Assert.AreEqual(RenderTextureFormat.ARGBHalf,field.format);
                Assert.AreEqual(tier==SpaceQuality.Performance?384:tier==SpaceQuality.High?1024:1536,field.width);
            }
            float before=cinema.Exposure;
            view.Clock.Seek(SimulationInstant.FromSeconds(time.Total+21600));
            yield return null;
            yield return null;
            Assert.Less(c.SunHeight,0);
            Assert.AreEqual(1,Shader.GetGlobalFloat("_PortActive"));
            Assert.Greater(cinema.Exposure,before);
            Assert.Less(cinema.Exposure-before,.5f);
            Assert.IsTrue(Shader.GetGlobalTexture("_PortLamps"));

        }

        [Test] public void AdaptationIsMonotoneAndIndependentOfStep()
        {
            float whole=VenetsCinematic.Adapt(.3f,1.4f,1);
            float small=.3f;
            for(int i=0;i<60;i++)small=VenetsCinematic.Adapt(small,1.4f,1f/60);
            Assert.That(small,Is.InRange(.31f,1.39f));
            Assert.AreEqual(whole,small,.00001);
            Assert.AreEqual(small,VenetsCinematic.Adapt(small,0,0));
            Assert.Greater(small,VenetsCinematic.Adapt(small,.2f,.1f));
        }

        [UnityTest] public IEnumerator TropicalLibrary()
        {
            int sum=0;
            for(int i=0;i<12;i++)
            {
                int count=view.Center.Population(i);
                Assert.Positive(count);
                sum+=count;
            }
            Assert.AreEqual(view.Center.Plants,sum);
            Assert.GreaterOrEqual(view.Center.MinClearance,1);
            var models=Resources.FindObjectsOfTypeAll<Mesh>().Where(m=>m.name.StartsWith("Canopy ")).ToArray();
            Assert.GreaterOrEqual(models.Length,36);
            for(int i=0;i<6;i++)
            {
                int Vertices(int id)=>models.First(m=>m.name=="Canopy "+id).vertexCount;
                Assert.Greater(Vertices(i),Vertices(i+12));
                Assert.Greater(Vertices(i+12),Vertices(i+24));
            }
            yield return null;
        }

        [UnityTest] public IEnumerator DistrictAndPhysics()
        {
            var c=view.Center;
            var raw=UnityEditor.AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            Assert.False(raw.HasVenets);
            Assert.Greater(c.Plants,10000);
            Assert.True(view.elyria.Atlas.HasVenets);
            Assert.AreEqual(TerrainStyle.R2Balanced,view.elyria.Atlas.Style);
            var reference=raw.WithDetail(DetailMode.Full);
            using(var terrain=new TerrainColliders(view.elyria.Atlas))
            {
                Roads(c,terrain);
                double3 Point(double x,double z)=>math.normalize(c.Origin+Venets.Basis.c0*x+Venets.Basis.c2*z);
                foreach(var site in Venets.Sites)
                {
                    var p=c.Planet(site.At);
                    Assert.AreEqual(0,terrain.SurfaceDistance(p),.012,site.Name);
                    Assert.Greater(math.dot(Venets.Up,terrain.SurfaceNormal(p)),.9999);
                    Assert.False(terrain.Ocean(math.normalize(p)),site.Name);
                }
                Assert.True(terrain.Ocean(Point(0,452)));
                Assert.False(terrain.Ocean(Point(-89,652)));
                for(int i=0;i<32;i++)
                {
                    var ray=Point(3900*math.cos(i),3900*math.sin(i));
                    Assert.AreEqual(reference.Elevation(ray),terrain.SurfaceHeight(ray),1e-8);
                    var a=Point(3799*math.cos(i),3799*math.sin(i));
                    Assert.Less(math.abs(reference.Elevation(a)-terrain.SurfaceHeight(a)),.01);
                }
                var above=c.Pad+Venets.Up*6;
                for(int i=0;i<10 && !terrain.Prepare(above,c.Pad-Venets.Up*2,.2,true);i++) yield return null;
                Assert.True(terrain.Raycast(above,-Venets.Up,10,out _));
                for(int i=-300;i<300;i+=3){
                    double x=i,z=63*math.cos(i*.01);
                    Assert.AreEqual(0,terrain.SurfaceDistance(c.Planet(new Vector3(i,(float)VenetsRelief.Local(x,z),(float)z))),.024);
                }
            }
            Object.Destroy(reference);
            yield return null;
        }

        [UnityTest] public IEnumerator PickingAndOverlays()
        {
            var c=view.Center;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var point=c.Root.TransformPoint(Vector3.up*35);
                var lens=view.GetComponent<Camera>();
                Vector2 pixel=lens.WorldToScreenPoint(point);
                Assert.AreEqual(0,c.Pick(lens.ScreenPointToRay(pixel)));
                void Move(bool down)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel,buttons=(ushort)(down?1:0)});
                Move(false);yield return null;Move(false);yield return null;
                Assert.AreEqual(0,c.Hover);
                Move(true);yield return null;Move(false);yield return null;
                Assert.AreEqual(0,view.PortState.selected);
                Assert.Less(view.PortState.distance,180);
                // Mouse release selects in Update. Let LateUpdate build the selected card.
                yield return null;
                Tap("Войти");view.CompleteTransition();yield return null;
                Assert.AreEqual(AurelisView.Place.Assembly,view.PortState.mode);
                view.PortBack();view.CompleteTransition();yield return null;
                Tap("Здания");yield return null;
                var list=Object.FindObjectsByType<Button>().Last(x=>x.name=="Центр управления");
                pixel=list.transform.TransformPoint(((RectTransform)list.transform).rect.center);
                Move(false);yield return null;Move(false);yield return null;
                Assert.AreEqual(-1,c.Hover);
                list.onClick.Invoke();yield return null;
                Assert.AreEqual(1,view.PortState.selected);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator RoomsAndMap()
        {
            for(int i=0;i<7;i++)
            {
                view.SelectFacility(i);yield return null;
                view.EnterFacility();view.CompleteTransition();yield return null;
                if(i==6){Assert.False(view.InRoom);break;}
                Assert.AreEqual(math.min(4,i),view.Center.RoomId);
                if(i==3){Tap("OA-C1");yield return null;Assert.True(view.PortState.capsule);}
                view.PortMap();yield return null;
                Assert.True(view.IsMap);
                Assert.False(view.Center.Root.gameObject.activeSelf);
                view.ReturnToPort();yield return null;
                Assert.AreEqual(math.min(4,i),view.Center.RoomId);
                view.SaveCenter();
                view.Overview();yield return null;
                Assert.True(view.LoadCenter());yield return null;
                Assert.AreEqual(i,view.PortState.selected);
                Assert.AreEqual(math.min(4,i),view.Center.RoomId);
                view.PortBack();view.CompleteTransition();yield return null;
                Assert.False(view.InRoom);
            }
            view.PortOrbit(55,150,3000,Vector3.one*900);
            Assert.AreEqual(950,view.PortState.distance);
            Assert.Less(view.PortState.elevation,90);
            Assert.AreEqual(470,view.PortState.target.z);
        }

        [UnityTest] public IEnumerator LaunchSaveAndUnload()
        {
            view.SelectFacility(5);view.EnterFacility();view.CompleteTransition();yield return null;
            var center=view.Center;
            var emitters=Shader.GetGlobalTexture("_PortField") as RenderTexture;
            Assert.True(emitters && emitters.IsCreated());
            var mesh=center.Root.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var mat=center.Root.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            Tap("OA-R1   /   На старт");yield return null;
            var s=view.ContactFlight;
            Assert.True(view.LaunchLab);
            Assert.Less(math.distance(center.Pad,s.Stand),.0001);
            decimal epoch=view.Snapshot.Instant.Total;
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=12;i++){
                view.Clock.Seek(SimulationInstant.FromSeconds(epoch+i*.25m));yield return null;
            }
            Assert.True(s.Motor.Released);
            Assert.Greater(s.Clearance,8);
            view.ReturnToPort();yield return null;
            Assert.True(view.AtCenter);
            Assert.AreSame(s,view.ContactFlight);
            view.SaveCenter();
            var pos=s.Working.Position;
            view.EndTrial();yield return null;yield return null;
            Assert.False(emitters && emitters.IsCreated());
            Assert.False(center.Root);Assert.False(mesh);Assert.False(mat);
            Assert.True(view.LoadCenter());yield return null;
            Assert.Less(math.distance(pos,view.ContactFlight.Working.Position),.001);
            view.PortLaunch();yield return null;
            Assert.True(view.CloseProbe);
            view.EndTrial();
        }
    }
}
#endif

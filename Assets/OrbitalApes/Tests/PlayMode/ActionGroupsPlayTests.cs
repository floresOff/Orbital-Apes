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
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator OutfitForLanding()
        {
            yield return EnterBay();
            var w=view.Workbench;
            Tap("Установить 4 опоры");
            yield return null;
            w.Selected=w.Drawing.parts.First(x=>x.kind==K.TankL).id;
            w.Add(K.Floodlight,Mount.Side,4,0,height:-.68f);
            w.Selected=w.Drawing.parts.First(x=>x.kind==K.TankS).id;
            view.PlaceModule(K.WorkLamp);
            yield return null;
            Assert.NotNull(view.BuildPlan,view.BuildIssue);
        }

        [UnityTest] public IEnumerator AssignBothBanksChangeOnlyTwoLampsAndRestoreFlight()
        {
            yield return OutfitForLanding();
            var w=view.Workbench;
            var ids=w.Drawing.parts.Where(p=>p.Spec.Lamp).Select(p=>p.id).OrderBy(n=>n).ToArray();
            Assert.AreEqual(5,ids.Length);
            Tap("Группы  1–8");yield return null;
            Tap("Ячейка 3");Tap("Посадка");yield return null;
            var slot=w.Drawing.actions.At(3);
            Assert.AreEqual(3,slot.orders.Count);
            Tap("Правка 2");yield return null;
            Tap("синий");Tap("Снять");
            Tap("Деталь №"+ids[0]);Tap("Деталь №"+ids[2]);
            Tap("Применить");yield return null;
            Tap("Добавить команду");Tap("Наклон луча");Tap("60°");
            Tap("В группу 3");yield return null;
            var saved=w.Drawing.Encode();
            Assert.AreEqual(4,w.Drawing.actions.At(3).orders.Count);
            CollectionAssert.AreEqual(new[]{ids[0],ids[2]},w.Drawing.actions.At(3).orders[1].targets);
            Assert.True(view.RollOut());
            view.Clock.SetRate(0);
            yield return null;yield return null;
            var lab=view.Payload;
            lab.SetLights(LampMode.Off);
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.Digit3));
                yield return null;yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return null;
                Assert.AreEqual(16,view.AcceptedActions);
                Assert.Zero(view.SkippedActions);
                for(int i=0;i<5;i++)
                {
                    Assert.AreEqual(i==0 || i==2?LampTint.Blue:LampTint.Factory,lab.Lamp(ids[i]).Tint);
                    Assert.AreEqual(LampMode.On,lab.Lamp(ids[i]).Mode);
                    Assert.AreEqual(60,lab.Lamp(ids[i]).Pitch);
                }
                for(int i=0;i<4;i++)Assert.AreEqual(GearMode.Lower,view.ContactFlight.Recovery.Support(i).Mode);
                Tap("Группа 8");yield return null;
                Tap("Добавить команду");Tap("Свет");Tap("Выключить");Tap("В группу 8");yield return null;
                Assert.IsNotNull(view.FlightActions.At(8));
                Assert.AreEqual(saved,w.Drawing.Encode(),"the editor modified the hangar vehicle");
                InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.Numpad8));
                yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return null;
                Assert.True(lab.Lamps.All(l=>l.Mode==LampMode.Off));
            }
            finally{InputSystem.RemoveDevice(keys);}
            var state=view.CaptureFlight();
            var old=view.ContactFlight;
            var invalid=state.Replace("\\\"number\\\":8","\\\"number\\\":99");
            Assert.AreNotEqual(state,invalid);
            Assert.False(view.RestoreFlight(invalid));
            Assert.AreSame(old,view.ContactFlight);
            Assert.True(view.RestoreFlight(state));
            yield return null;yield return null;
            Assert.NotNull(view.FlightActions.At(8));
            Tap("Группа 3");yield return null;
            Assert.True(view.Payload.Lamps.All(l=>l.Mode==LampMode.On));
            Tap("Группа 8");yield return null;
            Assert.True(view.Payload.Lamps.All(l=>l.Mode==LampMode.Off));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator ConfirmBeforeTogglingAndSkipDroppedHardware()
        {
            yield return OutfitForLanding();
            var w=view.Workbench;
            var lamps=w.Drawing.parts.Where(p=>p.Spec.Lamp).Select(p=>p.id).ToArray();
            w.SetAction(new ActionSlot{number=2,orders={
                new ActionOrder{code=Op.Lamp,value=0,targets=lamps},
                new ActionOrder{code=Op.Stage}
            }});
            w.SetAction(new ActionSlot{number=6,orders={new ActionOrder{code=Op.Lamp,value=2,targets=lamps}}});
            view.RefreshDrawing();
            Assert.True(view.RollOut());
            yield return null;yield return null;
            view.Clock.SetRate(0);
            var s=view.ContactFlight;
            view.Payload.SetLights(LampMode.Off);
            Assert.False(view.UseAction(2));
            Assert.True(view.Payload.Lamps.All(l=>l.Mode==LampMode.Off));
            Assert.False(s.Orders.Ignition);
            Assert.True(view.UseAction(2));
            Assert.True(s.Orders.Ignition);
            Assert.True(view.Payload.Lamps.All(l=>l.Mode==LampMode.On));
            view.Clock.SetRate(0);
            yield return RunDrive(4.6m);
            Assert.True(s.Motor.Released);
            Assert.False(view.UseAction(2));
            Assert.AreEqual(0,s.StageIndex);
            Assert.True(view.UseAction(2));
            yield return null;yield return null;
            Assert.AreEqual(1,s.StageIndex);
            Assert.True(view.UseAction(6));
            Assert.AreEqual(1,view.AcceptedActions);
            Assert.AreEqual(4,view.SkippedActions);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;yield return null;
            Assert.True(view.UseAction(6));
            Assert.AreEqual(1,view.AcceptedActions);
            Assert.AreEqual(4,view.SkippedActions);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator SelectAnActualLampByRayAndProtectStaging()
        {
            yield return OutfitForLanding();
            Assert.True(view.RollOut());
            view.Clock.SetRate(0);
            yield return null;yield return null;
            var mouse=InputSystem.AddDevice<Mouse>();
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                var stage=view.ContactFlight.Stack;
                var root=GameObject.Find(view.ContactFlight.Launch.Id).transform;
                var lens=view.GetComponent<Camera>();
                Vector2 Point(VehiclePart p)=>lens.WorldToScreenPoint(root.TransformPoint(p.position-stage.AxisOrigin));
                var lamp=stage.Parts.First(p=>p.Spec.Lamp && view.PartUnderPointer(Point(p))==p.id);
                Tap("Группа 5");yield return null;
                Tap("Добавить команду");Tap("Оттенок");Tap("красный");Tap("Снять");
                yield return null;
                var screen=Point(lamp);
                yield return RightPress(mouse,screen);
                Assert.Zero(view.InspectedId);
                Tap("В группу 5");yield return null;
                Assert.NotNull(view.FlightActions.At(5));
                CollectionAssert.AreEqual(new[]{lamp.id},view.FlightActions.At(5).orders[0].targets);
                Tap("Группа 5");yield return null;
                Assert.AreEqual(LampTint.Red,view.Payload.Lamp(lamp.id).Tint);
                Assert.AreEqual(1,view.Payload.Lamps.Count(l=>l.Tint==LampTint.Red));
                Tap("Ячейка 6");Tap("Добавить команду");Tap("Следующая ступень");Tap("В группу 6");
                yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState(UnityEngine.InputSystem.Key.LeftAlt,UnityEngine.InputSystem.Key.L));
                yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return null;
                Assert.False(view.UseAction(6));
                Assert.False(view.UseAction(6));
                Assert.False(view.ContactFlight.Orders.Ignition);
                Assert.AreEqual(1,view.SkippedActions);
            }
            finally{InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);}
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator ScienceGroupStoresActualSamplesAndPreservesSchedules()
        {
            yield return BoardSpectrum();
            var lab=view.Payload;
            int Id(K k)=>lab.Bus.First(k).id;
            lab.Relay=true;
            var slot=new ActionSlot{number=7,title="Исследование",orders={
                new ActionOrder{code=Op.Relay,value=2},
                new ActionOrder{code=Op.Storage,value=1},
                new ActionOrder{code=Op.Reading,targets=new[]{Id(K.Gravimeter),Id(K.Barometer)}},
                new ActionOrder{code=Op.Send},
                new ActionOrder{code=Op.Program,value=30,targets=new[]{Id(K.Densimeter)}},
                new ActionOrder{code=Op.Survey,value=1,targets=new[]{Id(K.Thermometer)}}
            }};
            int recorder=Id(K.Recorder);
            var initial=lab.Bus.Charge;
            Assert.True(view.BindInFlight(slot));
            slot.orders.Clear();
            Assert.True(view.UseAction(7));
            Assert.AreEqual(0,view.SkippedActions,lab.Message);
            Assert.AreEqual(7,view.AcceptedActions);
            Assert.AreEqual(2,lab.Records.Count);
            Assert.True(lab.Records.All(r=>r.pending && r.carrier==recorder && !r.sent));
            Assert.That(lab.Bus.Charge,Is.LessThan(initial));
            var readings=lab.Records.Select(r=>r.data.id).ToArray();
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;yield return null;
            Assert.False(view.Payload.Relay);
            Assert.True(view.Payload.PreferRecorder);
            Assert.AreEqual(30,view.Payload.Interval(K.Densimeter));
            Assert.True(view.Payload.Mapping(K.Thermometer));
            CollectionAssert.AreEqual(readings,view.Payload.Records.Select(r=>r.data.id).ToArray());
            Assert.AreEqual("Исследование",view.FlightActions.At(7).title);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator OrbitalGroupStartsTwoRealDrivesAndAntenna()
        {
            LogAssert.Expect(LogType.Log,new System.Text.RegularExpressions.Regex("^OA interface PortOptics: "));
            yield return PrepareMeridian();
            var lab=view.Payload;
            var wings=lab.Bus.Parts.Where(p=>p.kind==K.SolarWing).ToArray();
            var antenna=lab.Bus.Parts.First(p=>ScienceSpec.For(p.kind).Antenna);
            lab.ConnectRadio(antenna.id,false);
            Tap("Группа 1");yield return null;
            Tap("На орбите");yield return null;
            Tap("Выполнить   1");yield return null;
            Assert.AreEqual(2,wings.Length);
            Assert.True(wings.All(p=>lab.Bus.Extended(p.id)));
            Assert.True(wings.All(p=>lab.Bus.Wing(p.id).Stowed));
            Assert.True(lab.Bus.Connected(antenna.id));
            yield return RunDrive(1.6m);
            foreach(var p in wings)Assert.That(lab.Bus.Wing(p.id).Spread,Is.InRange(.45,.55));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif

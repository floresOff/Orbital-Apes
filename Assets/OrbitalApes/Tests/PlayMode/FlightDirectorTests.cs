#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static void ValidateCockpit()
        {
            CheckFlightSurface();
            var canvas=GameObject.Find("Horizon").GetComponentInParent<Canvas>();
            foreach(var key in new[]{"Блок ориентации","Картушка","Тяга и вертикальная скорость","Отсчёт высоты","Velocity"})
            {
                var r=GameObject.Find(key).GetComponent<RectTransform>();
                Assert.Greater(r.rect.width,0,key);
                Assert.Greater(r.rect.height,0,key);
            }
            foreach(var t in canvas.GetComponentsInChildren<Text>())
            {
                if(!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text))continue;
                Assert.That(t.text,Does.Not.Contain("NaN").And.Not.Contain("Infinity"),t.text);
            }
            var dial=GameObject.Find("Тяга и вертикальная скорость").GetComponent<CanvasRenderer>();
            Assert.Greater(dial.GetMesh().vertexCount,200);
        }

        [UnityTest] public IEnumerator FlightReadoutsChangeDatumAndCarryAcrossMap()
        {
            yield return BoardSpectrum();
            var s=view.ContactFlight;
            var now=s.State.Instant;
            int builds=view.PageBuilds;
            Assert.True(FlightLabel("Над землёй"));
            Assert.True(FlightLabel("Хватит для отрыва"));
            Assert.False(GameObject.Find("Передать"));
            Assert.True(GameObject.Find("Сеанс связи"));
            Assert.False(FlightLabel("Апоцентр"));
            Tap("Отсчёт высоты");Tap("Velocity");yield return null;yield return null;
            Assert.AreEqual(builds,view.PageBuilds);
            Assert.True(FlightLabel("Над морем"));
            Assert.True(FlightLabel($"{math.length(s.Working.Velocity):N1} м/с"));
            Assert.True(FlightLabel($"{s.Loads.Air.Altitude:N1} м"));
            ValidateCockpit();
            Tap("Map");yield return InterfaceReview("ScopeMap",3);
            Assert.True(view.IsMap);
            Assert.True(FlightLabel("Над морем"));
            Assert.False(GameObject.Find("Horizon").GetComponent<Graphic>().raycastTarget);
            Assert.False(GameObject.Find("Заданная тяга"));
            Assert.False(GameObject.Find("Reverse"));
            Assert.False(GameObject.Find("AE0"));
            Assert.AreEqual(1,Object.FindObjectsByType<Text>().Count(t=>t.text.StartsWith("К ракете")));
            ValidateCockpit();
            Tap("Velocity");Tap("Отсчёт высоты");yield return null;
            Tap("К ракете    M");yield return null;yield return null;
            Assert.AreSame(s,view.ContactFlight);
            Assert.AreEqual(now,s.State.Instant);
            Assert.True(FlightLabel("Над землёй"));
            Assert.True(FlightLabel("Поверхность"));
            Assert.True(view.Clock.Paused);
            ValidateCockpit();
        }

        [UnityTest] public IEnumerator FlightQueuePreviewsRowsWithoutFiringThem()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            int row=ship.NextEvent;
            string Number(int i)=>ship.Vehicle.Sequence.Number(i).ToString("00");
            string next=Number(row);
            string later=Number(ship.Vehicle.Sequence.After(row));
            Assert.Greater(GameObject.Find("Команда "+later).transform.position.y,
                GameObject.Find("Команда "+next).transform.position.y);
            string original=ship.Vehicle.Blueprint;
            Tap("Команда "+later);yield return InterfaceReview("ScopeSelect",2);
            Assert.True(view.Clock.Paused);
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Ступень "+later+"    /")));
            Tap("Отмена");yield return null;
            Assert.False(ship.Motor.Released);
            Assert.AreEqual(original,ship.Vehicle.Blueprint);
            Assert.AreEqual(row,ship.NextEvent);
            Tap("Защитить");yield return null;
            Tap("Команда "+next);yield return null;
            Tap("Отмена");yield return null;
            Assert.True(FlightLabel("Защищено"));
            Tap("Снять защиту");yield return null;
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return RunDrive(6m);
            Assert.True(ship.Motor.Released);
            Assert.AreEqual(later,Number(ship.NextEvent));
            Assert.False(GameObject.Find("Команда "+next));
            Assert.True(FlightLabel("Апоцентр"));
            var burn=ship.Motor;
            Tap("Команда "+later);yield return null;
            Assert.True(view.Clock.Paused);
            Tap("Отмена");yield return null;
            Assert.AreEqual(burn.Fuel,ship.Motor.Fuel,1e-8);
            Assert.AreEqual(burn.Phase,ship.Motor.Phase);
            ValidateCockpit();
        }

        [UnityTest] public IEnumerator FlightAssistKeepsRocketAndSteeringVisible()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            foreach(bool brief in new[]{true,false})
            {
                view.FocusInterface=brief;yield return null;yield return null;
                int builds=view.PageBuilds;
                var wheel=GameObject.Find("Направления SAS").GetComponent<RectTransform>();
                var corners=new Vector3[4];
                wheel.GetWorldCorners(corners);
                Assert.Less(corners[2].x,Screen.width*.45f,"Keep the middle of the view open");
                Assert.AreEqual(7,wheel.GetComponentsInChildren<Button>().Length);
                Assert.False(FlightLabel("Стабилизация"));
                foreach(var target in new[]{("Север",Sas.North),("Юг",Sas.South),("Вертикаль",Sas.Vertical),
                    ("Вниз",Sas.Nadir),("По скорости",Sas.SurfacePrograde),("Против скорости",Sas.SurfaceRetrograde)})
                {
                    Tap(target.Item1);Assert.AreEqual(target.Item2,ship.Orders.Assist);
                }
                Tap("Velocity");yield return null;yield return null;
                Assert.True(FlightLabel("Ориентация по скорости включится после начала движения"));
                Assert.AreEqual(Sas.SurfaceRetrograde,ship.Orders.Assist);
                foreach(var target in new[]{("Нормаль",Sas.Normal),("Антинормаль",Sas.AntiNormal),
                    ("По орбите",Sas.Prograde),("Против орбиты",Sas.Retrograde),
                    ("Радиально",Sas.Radial),("К планете",Sas.RadialIn)})
                {
                    Tap(target.Item1);Assert.AreEqual(target.Item2,ship.Orders.Assist);
                }
                yield return InterfaceReview(brief?"WheelOrbit":"WheelFull",2);
                Assert.False(FlightLabel("Ориентация по скорости включится после начала движения"));
                ValidateCockpit();
                Tap("Velocity");yield return null;yield return null;
                Assert.AreEqual(Sas.RadialIn,ship.Orders.Assist);
                Tap("SAS");Assert.AreEqual(Sas.Manual,ship.Orders.Assist);
                Tap("SAS");Assert.AreEqual(Sas.Hold,ship.Orders.Assist);
                Tap("Вертикаль");yield return null;
                Assert.AreEqual(builds,view.PageBuilds);
                Assert.AreEqual(!brief,FlightLabel("Напор"));
            }
            Assert.False(ship.Motor.Released);
            Assert.True(view.Clock.Paused);
            Tap("Север");yield return null;
            string checkpoint=view.CaptureFlight();
            Tap("Юг");yield return null;yield return null;
            Assert.True(FlightLabel("SAS   Юг"));
            Assert.True(view.RestoreFlight(checkpoint));yield return null;yield return null;
            Assert.True(FlightLabel("SAS   Север"));
            Assert.AreEqual(Sas.North,view.ContactFlight.Orders.Assist);
            Tap("Вертикаль");
            Assert.AreEqual(Sas.Vertical,view.ContactFlight.Orders.Assist);
            Assert.AreEqual(Sas.South,ship.Orders.Assist,"old inactive craft must keep its last command");
        }

        [UnityTest] public IEnumerator FlightRateControlsRespectActiveLimits()
        {
            yield return BoardSpectrum();
            Assert.True(view.Clock.Paused);
            yield return InterfaceReview("ScopeLimit",3);
            ValidateCockpit();
            Assert.True(FlightLabel("до 1×"));
            Assert.False(GameObject.Find("Шкала времени").GetComponent<Button>());
            Assert.True(GameObject.Find("Скорость 1").GetComponent<Button>().IsInteractable());
            Assert.False(GameObject.Find("Скорость 2").GetComponent<Button>().IsInteractable());
            int builds=view.PageBuilds;
            Tap("Plus");Assert.AreEqual(1,view.Clock.Rate);
            Tap("Plus");Assert.AreEqual(1,view.Clock.Rate);
            Tap("Minus");Assert.True(view.Clock.Paused);
            yield return null;
            Assert.AreEqual(builds,view.PageBuilds,"changing speed must not rebuild the cockpit");
            Tap("Map");yield return null;yield return null;
            Tap("Pause");Assert.AreEqual(1,view.Clock.Rate);
            Tap("Pause");Assert.True(view.Clock.Paused);
            Tap("К ракете    M");yield return null;yield return null;
            Assert.False(view.ContactFlight.Motor.Released);
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return RunDrive(5m);
            yield return null;
            int cap=view.ContactFlight.LaunchLimit;
            foreach(int rate in SimulationClock.ForwardRates.Where(n=>n<=ProbeFlight.RailsLaunchLimit))
                Assert.AreEqual(rate<=cap,GameObject.Find("Скорость "+rate).GetComponent<Button>().IsInteractable(),rate.ToString());
            Tap("Скорость 1");Assert.AreEqual(1,view.Clock.Rate);
            view.Clock.SetRate(0);yield return null;
            Assert.False(FlightLabel("Скорость времени"));
            ValidateCockpit();
        }

        [UnityTest] public IEnumerator FlightInOrbitShowsRealApsidesAndRailRates()
        {
            yield return SectionFlight(true);
            var s=view.ContactFlight;
            var o=s.Orders;o.Ignition=false;
            s.Command(view.Snapshot,o);
            yield return RunDrive(1m);
            Assert.True(s.CanDrift);
            Assert.True(FlightLabel("Орбита"));
            Assert.True(GameObject.Find("Антинормаль"));
            Assert.Greater(s.CurrentOrbit.Periapsis,view.Snapshot[s.State.Primary].Body.Radius);
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Перицентр   ")));
            yield return InterfaceReview("ScopeOrbit",3);
            ValidateCockpit();
            yield return InterfaceReview("ScopeRails",3);
            ValidateCockpit();
            Tap("Скорость 1000");
            Assert.AreEqual(1000,view.Clock.Rate);
            yield return null;yield return null;
            Assert.AreEqual(PhysicsMode.Rails,s.Mode);
            view.Clock.SetRate(0);
            yield return null;
            Tap("Map");yield return InterfaceReview("ScopeOrbitMap",3);
            Assert.True(view.IsMap);
            ValidateCockpit();
        }
    }
}
#endif

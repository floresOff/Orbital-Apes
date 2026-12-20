#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static Text ReadInstrument(Transform block,string caption)=>
            block.GetComponentsInChildren<Text>().Single(t=>t.enabled && t.text==caption);

        [UnityTest] public IEnumerator CockpitShowsBothDatumsAndKeepsTheSpeedReadable()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            var speed=GameObject.Find("Velocity").transform.parent;
            var height=GameObject.Find("Отсчёт высоты").transform.parent;
            Assert.AreSame(height.GetComponent<Image>().sprite,speed.GetComponent<Image>().sprite);
            Assert.That(speed.GetComponent<Image>().sprite.name,Does.Contain("Strip_Dark"));
            Assert.True(ReadInstrument(speed,"Поверхность"));
            var ground=ReadInstrument(height,"Над землёй");
            var sea=ReadInstrument(height,"Над морем");
            var a=ground.color;
            var b=sea.color;
            Assert.AreNotEqual(a,b);
            var assist=ship.Orders.Assist;
            int builds=view.PageBuilds;
            Tap("Отсчёт высоты");Tap("Velocity");yield return null;yield return null;
            Assert.AreEqual(b,ground.color);
            Assert.AreEqual(a,sea.color);
            Assert.True(ReadInstrument(speed,"Орбита"));
            Assert.AreEqual(assist,ship.Orders.Assist);
            Assert.AreEqual(builds,view.PageBuilds);
            Assert.False(ship.Motor.Released);
            ValidateCockpit();
        }

        [UnityTest] public IEnumerator CockpitBusAndLoadShowTheirActualFractions()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            var bus=view.Payload.Bus;
            var resources=GameObject.Find("Ресурсы");
            Image[] Track(GameObject block)=>block.GetComponentsInChildren<Image>()
                .Where(i=>i.type==Image.Type.Filled && i.fillMethod==Image.FillMethod.Horizontal).ToArray();
            Assert.AreEqual(2,Track(resources).Length);
            Assert.True(ReadInstrument(resources.transform,"ЗАРЯД"));
            Assert.True(ReadInstrument(resources.transform,"ТОПЛИВО"));
            Assert.AreEqual((float)(bus.Charge/bus.Capacity),Track(resources)[1].fillAmount,.0001);
            Assert.AreEqual((float)(ship.Motor.Fuel/ship.FuelCapacity),Track(resources)[0].fillAmount,.0001);
            // Support force at Venets is slightly below one standard g.
            var g=Track(GameObject.Find("Управление аппаратом")).Single();
            Assert.That(g.fillAmount,Is.InRange(.09f,.10f));
            var dial=GameObject.Find("Тяга и вертикальная скорость");
            Assert.AreEqual(2,dial.GetComponentsInChildren<Image>().Count(i=>
                i.fillMethod==Image.FillMethod.Radial360 && i.type==Image.Type.Filled));
            var lever=GameObject.Find("Заданная тяга").GetComponent<Slider>();
            lever.value=.37f;
            yield return null;yield return null;
            Assert.AreEqual(.37,ship.Orders.Throttle,.001);
            Assert.False(ship.Motor.Released);
            Tap("Запас топлива");yield return null;yield return null;
            Assert.True(ToolFrame("Двигатель"));
            Tap("Перегрузка");yield return null;yield return null;
            Assert.True(ToolFrame("Перед стартом"));
            Assert.True(view.Clock.Paused);
        }

        [UnityTest] public IEnumerator CockpitOpticsAreDirectAndPreserveTheFlight()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            var position=ship.State.Instant;
            var initial=view.Dolly;
            var eye=view.GetComponent<Camera>().transform;
            var viewAtPad=eye.rotation;
            Tap("Отдалить аппарат");yield return null;
            Assert.Greater(view.Dolly,initial);
            Tap("Приблизить аппарат");yield return null;
            Assert.AreEqual(initial,view.Dolly,.001);
            var centre=view.Snapshot[ship.State.Primary].Position+ship.Working.Position;
            double Distance()=>Unity.Mathematics.math.distance(view.Eye.Global,centre);
            var baseline=Distance();
            Tap("Ракурс");yield return null;yield return null;
            Assert.Less(Distance(),baseline*.9,"Close tracks the engine skirt along the same line of sight");
            Tap("Ракурс");yield return null;yield return null;
            Assert.Greater(Quaternion.Angle(viewAtPad,eye.rotation),1);
            Tap("Центр аппарата");yield return null;
            Assert.AreEqual(baseline,Distance(),.1);
            Assert.AreSame(ship,view.ContactFlight);
            Assert.AreEqual(position,ship.State.Instant);
            Assert.False(ship.Motor.Released);
            Assert.False(GameObject.Find("Окна полёта"));
            Assert.True(view.Clock.Paused);
            ValidateCockpit();
        }
    }
}
#endif

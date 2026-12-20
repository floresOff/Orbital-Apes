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
        static Button ScienceControl(string name)=>Object.FindObjectsByType<Button>()
            .Single(b=>b.isActiveAndEnabled && b.name==name);

        // These checks use the scene's GraphicRaycaster, not just onClick.
        static void UseScience(string name)
        {
            var b=ScienceControl(name);
            CheckPointerAccess(b.transform);
            Tap(name);
        }

        [UnityTest] public IEnumerator ScienceDeskFromLiveDensityToOneReceipt()
        {
            yield return ResearchSetup();
            view.Clock.SetRate(0);
            UseScience("Прибор M3");yield return null;
            Assert.IsFalse(GameObject.Find("Динамика"));
            Assert.IsFalse(GameObject.Find("Доставка"));
            var lab=view.Payload;
            double charge=lab.Bus.Charge;
            UseScience("Снять показания");yield return null;yield return null;
            var p=lab.Records.Single();
            var r=p.data;
            Assert.Less(lab.Bus.Charge,charge);
            Assert.AreEqual(lab.Site.Air.Density,r.value,1e-9);
            Assert.True(FlightLabel($"{r.value:N3} кг/м³"));
            Assert.True(FlightLabel($"{r.aux:N1} Па"));
            Assert.True(FlightLabel($"{r.third:N1} К"));
            Assert.IsFalse(GameObject.Find("Динамика"));
            Assert.IsEmpty(view.Research.Items);
            UseScience("Передать в Венец");yield return null;yield return null;
            Assert.AreSame(p,lab.Active);
            Assert.True(view.Clock.Paused);
            Assert.Zero(p.uploaded);
            Assert.Zero(view.Research.Points);
            Assert.True(FlightLabel("В очереди    ·    Пауза. Продолжи время вверху"));
            UseScience("Сеанс связи");yield return null;
            Assert.True(FlightLabel("Связь с Венцом"));
            UseScience("X");yield return null;
            decimal start=view.Snapshot.Instant.Total;
            for(int i=1;i<=5;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;yield return null;
            }
            Assert.IsNull(lab.Active);
            Assert.AreEqual(r.id,view.Research.Items.Single().Data.id);
            Assert.AreEqual(3,view.Research.Points);
            Assert.False(view.Research.Lookup(r.id).Studied);
            // A second instrument must not take over the first one's receipt.
            UseScience("Прибор G1");yield return null;
            UseScience("Снять показания");yield return null;
            Assert.AreEqual(2,lab.Records.Count);
            UseScience("Прибор M3");yield return null;
            UseScience("Открыть в архиве");yield return null;
            Assert.True(FlightLabel("Место замера"));
            Assert.True(FlightLabel("M3    /    Плотномер"));
            Assert.False(lab.Records.Last().pending);
            var map=Object.FindObjectsByType<RawImage>().Single(t=>t.name=="Поверхность").texture;
            Assert.NotNull(map);
            UseScience("Место замера");yield return null;
            Assert.True(FlightLabel("Точка наблюдения"));
            Assert.AreSame(map,Object.FindObjectsByType<RawImage>().Single(t=>t.name=="Поверхность").texture);
            UseScience("Открыть запись");yield return null;
            Assert.AreEqual(3,view.Research.Points);
            UseScience("Провести анализ    +3 науки");yield return null;
            Assert.AreEqual(6,view.Research.Points);
            Assert.True(view.Research.Lookup(r.id).Studied);
            Assert.IsFalse(view.Research.Study(r.id));
            Assert.AreEqual(6,view.Research.Points);
        }

        [UnityTest] public IEnumerator ScienceDeskRetainsOfflineDataAndUsesRealTimeAxis()
        {
            yield return ResearchSetup();
            view.Clock.SetRate(0);
            var lab=view.Payload;
            var radios=lab.Bus.Parts.Where(p=>ScienceSpec.For(p.kind).Antenna).Select(p=>p.id).ToArray();
            Assert.IsNotEmpty(radios);
            foreach(int id in radios)Assert.True(lab.ConnectRadio(id,false));
            UseScience("Прибор M3");yield return null;
            UseScience("Снять показания");yield return null;
            var first=lab.Records.Single();
            UseScience("В очередь связи");yield return null;
            var start=view.Snapshot.Instant.Total;
            for(int i=1;i<=8;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;yield return null;
            }
            Assert.Greater(lab.Site.Frame.Instant.Total-start,1.8m);
            Assert.True(FlightLabel("В очереди    ·    Антенна выключена"));
            Assert.AreSame(first,lab.Active);
            Assert.Zero(first.uploaded);
            Assert.IsEmpty(view.Research.Items);
            foreach(int id in radios)Assert.True(lab.ConnectRadio(id,true));
            for(int i=1;i<=5;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+2+i*.25m));
                yield return null;yield return null;
            }
            Assert.AreEqual(first.data.id,view.Research.Items.Single().Data.id);
            UseScience("Снять показания");yield return null;yield return null;
            Assert.IsTrue(GameObject.Find("Динамика"));
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("в пределах округления")));
            Assert.AreEqual(2,lab.Records.Count);
            UseScience("Ещё");yield return null;
            Assert.True(FlightLabel("Инструменты"));
            Assert.True(ScienceControl("Блокнот").IsInteractable());
            Assert.True(ScienceControl("Снимки").IsInteractable());
            Assert.True(ScienceControl("Идеи").IsInteractable());
            Assert.False(ScienceControl("Снять показания").IsInteractable());
            Assert.False(ScienceControl("Передать в Венец").IsInteractable());
            UseScience("Закрыть инструменты");yield return null;
            UseScience("К записи");yield return null;
            Assert.True(ScienceControl("Передать запись").IsInteractable());
            Assert.IsNull(lab.Active);
            Assert.AreEqual(3,view.Research.Points);
        }

        [UnityTest] public IEnumerator ScienceDeskBigTypeToolsAndContainer()
        {
            yield return ResearchSetup();
            void Set(string key,object value)=>typeof(AurelisView).GetField(key,
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view,value);
            Set("uiScale",1.1f);Set("bigText",true);Set("compact",false);
            view.FocusInterface=false;
            Tap("Прибор K1");yield return null;yield return null;
            Assert.True(FlightLabel("Стартовый стол закрывает грунт"));
            Assert.False(ScienceControl("Взять пробу").IsInteractable());
            Assert.False(GameObject.Find("Запустить серию"));
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("Для полного анализа верни контейнер K1")));
            UseScience("Прибор M3");yield return null;
            UseScience("Снять показания");yield return null;yield return null;
            var root=ScienceControl("Передать в Венец").GetComponentInParent<Canvas>().transform;
            CheckPointerAccess(root);
            var corners=new Vector3[4];
            foreach(var button in root.GetComponentsInChildren<Button>())
            {
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Assert.True(corners.All(p=>p.x>=-1 && p.y>=-1 && p.x<=Screen.width+1 && p.y<=Screen.height+1),button.name);
            }
            UseScience("На борту");yield return null;
            UseScience("Ещё");yield return null;
            Assert.True(FlightLabel("Карта измерений и съёмка по пути"));
            Assert.False(ScienceControl("Передать запись").IsInteractable());
            UseScience("Съёмка");yield return null;
            Assert.IsNull(view.Research.Graph.Active);
            Assert.IsNull(view.Research.Notebook.Waypoint);
            UseScience("ArrowLeft");yield return null;
            Assert.AreEqual(1,view.Payload.Records.Count);
            Assert.IsNull(view.Payload.Active);
        }

        [UnityTest] public IEnumerator ScienceDeskOffersTheLatestPendingReport()
        {
            var a=new ResearchArchive();
            view.ReviewArchive(a);
            var frame=view.Snapshot;
            foreach(double altitude in new[]{100d,4000d,9000d})
            {
                var place=new ScienceSite(frame,view.Catalogue.Index("elyria"),
                    new Cartesian(new double3(frame["elyria"].Body.Radius+altitude,0,0),double3.zero),double3x3.identity);
                var r=ScienceReading.Measure(ModuleKind.Densimeter,place,default);
                r.flight=System.Guid.NewGuid().ToString("N");
                r.id=System.Guid.NewGuid().ToString("N");
                Assert.True(a.Receive(r,false));
                if(altitude==9000)Assert.True(a.Study(r.id));
            }
            int balance=a.Points;
            view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("Лаборатория");yield return null;yield return null;
            Assert.True(FlightLabel("Ждёт анализа    ·    Плотномер"));
            UseScience("Открыть M3");yield return null;
            Assert.True(FlightLabel($"{a.Items[1].Data.altitude:N1} м"));
            Assert.False(a.Items[1].Studied);
            Assert.AreEqual(balance,a.Points);
            Assert.True(FlightLabel("Место замера"));
            UseScience("По высоте");yield return null;
            Assert.True(FlightLabel("Профиль измерений"));
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("3 из 3")));
            UseScience("Лаборатория");yield return null;
            UseScience("Ещё");yield return null;
            Assert.True(FlightLabel("Все связи между наблюдениями"));
            Assert.False(ScienceControl("Открыть M3").IsInteractable());
            UseScience("Закрыть инструменты");yield return null;
            UseScience("Архив");yield return null;
            Assert.True(FlightLabel($"{a.Items[2].Data.altitude:N1} м"));
            Assert.AreEqual(balance,a.Points);
            Assert.IsNull(a.Graph.Active);
        }
    }
}
#endif

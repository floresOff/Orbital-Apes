#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        // Explicit editor review only. Normal test runs do not capture or write frames.
        static IEnumerator InterfaceReview(string page,int settle=0)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            var labels=Object.FindObjectsByType<Text>().Count(t=>!string.IsNullOrEmpty(t.text));
            var buttons=Object.FindObjectsByType<Button>().Count(b=>b.IsInteractable());
            Debug.Log($"OA interface {page}: {labels} labels, {buttons} controls");
            if(!SessionState.GetBool("OrbitalApes.CaptureInterface",false))yield break;
            for(int i=0;i<settle;i++)yield return null;
            const string dir="Build/SCUI";
            Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(dir,"Focus"+page+".png")));
            yield return null;
            yield return null;
        }


        [UnityTest] public IEnumerator NotebookFreeExpeditionFromPageToFlightAndBack()
        {
            var a=new ResearchArchive();
            view.ReviewArchive(a);
            view.FocusInterface=true;
            view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("Лаборатория");
            yield return InterfaceReview("Freedom");
            Tap("Записать замысел");yield return null;
            InputField Field(string name)=>Object.FindObjectsByType<InputField>().Single(f=>f.name==name);
            const string title="Где начинается берег?";
            Field("Название экспедиции").text=title;
            Field("Заметки экспедиции").text="Пролететь над бухтой к востоку от Венца.\n\nСопоставить высоту над водой с показаниями при выходе на сушу. Изменится ли плотность воздуха на той же высоте?";
            Tap("В комплект H2");Tap("В комплект M3");
            yield return InterfaceReview("Writing");
            Tap("Сохранить запись");yield return null;
            Tap("Закрепить");yield return null;
            Assert.AreEqual(title,a.Notebook.Pinned.Title);
            Assert.AreEqual(2,a.Notebook.Pinned.Sensors.Count);
            Assert.IsNull(a.Graph.Active);
            Assert.Zero(a.Points);
            Tap("Собрать с нуля");yield return null;
            Assert.IsEmpty(view.Workbench.Drawing.parts);
            Tap("Расчёт");yield return null;
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Из моего списка на этом этапе нет")));
            Tap("К чертежу");yield return null;
            Tap("FolderOpen");yield return null;Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            Assert.True(view.Payload.Capture(ModuleKind.Densimeter));
            Assert.AreEqual(1,view.Payload.QueueAll());
            for(int i=0;i<8;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.ContactFlight.State.Instant.Total+.25m));
                yield return null;
            }
            Assert.AreEqual(1,a.Items.Count);
            var shot=a.Items[0];
            int points=a.Points;
            Tap("Наука    N");yield return null;
            Tap("Архив");yield return null;
            Tap("В блокнот");yield return null;
            Tap("Прикрепить замер");
            yield return InterfaceReview("Evidence");
            Assert.AreEqual(shot.Data.id,a.Notebook.Pinned.Links.Single());
            Tap("Замер "+shot.Data.id);yield return null;
            Assert.False(shot.Studied);
            Assert.AreEqual(points,a.Points);
            Assert.IsNull(a.Graph.Active);
            Assert.IsTrue(view.LaunchLab);
            Tap("X");yield return null;
            Assert.False(view.ScienceOpen);
        }

        [UnityTest] public IEnumerator FocusFromMapToPlanetAndSurface()
        {
            try
            {
                view.FocusInterface=true;
                view.PortMap();yield return null;
                view.Focus("elyria");yield return null;
                var when=view.Snapshot.Instant;
                yield return InterfaceReview("World");
                Assert.IsTrue(view.Clock.Paused);
                int builds=view.PageBuilds;
                yield return null;
                Assert.AreEqual(builds,view.PageBuilds);
                Tap("Инерциально    B");yield return null;
                Assert.True(view.Mounted);
                Tap("Поверхность");
                Assert.True(view.Near);
                Assert.Greater(view.Site.Radius,0,"The first label needs the clicked site before LateUpdate");
                var altitude=view.Sky.Sun.Altitude;
                yield return InterfaceReview("Horizon",16);
                Assert.AreEqual(altitude,view.Sky.Sun.Altitude,1e-10,"Paused site changed during display");
                if(view.Sky.Sun.Altitude>1 && !view.Day.Polar)
                    Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("День    ·") ||
                                                                         t.text.StartsWith("Полдень    ·")));
                Assert.AreEqual(ObservatoryMode.Surface,view.Mode);
                Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Высота Аурелиса")));
                Tap("Время над горизонтом");yield return null;
                Assert.False(view.FocusInterface);
                view.FocusInterface=true;yield return null;
                Tap("Облёт    F6");yield return null;
                Assert.True(view.Exploring);
                Tap("Координаты    Tab");yield return null;
                Assert.IsTrue(view.Exploring);
                view.Focus("selena");yield return null;
                Tap("Map");yield return null;
                Assert.True(view.IsMap);
                Assert.AreEqual(when,view.Snapshot.Instant);
                Tap("Назад в «Венец»");yield return null;
                Assert.IsTrue(view.AtCenter);
            }
            finally{SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }

        [UnityTest] public IEnumerator FocusAcrossVenetsMapAssemblyFlightAndScience()
        {
            bool Has(string label)=>Object.FindObjectsByType<Text>().Any(t=>t.text==label);
            int Count()=>Object.FindObjectsByType<Text>().Count(t=>!string.IsNullOrEmpty(t.text));
            try
            {
                view.ReviewArchive(new ResearchArchive());
                view.FocusInterface=true;
                view.Overview();
                yield return InterfaceReview("Port",16);
                Assert.False(Has("Нет активных полётов"));
                Tap("Здания");yield return null;
                Assert.True(Has("Центр управления"));
                Tap("Здания");yield return null;

                view.PortMap();yield return null;
                view.SelectBody(view.Catalogue.Index("elyria"));
                view.ShowInfo();
                yield return InterfaceReview("Map");
                Assert.True(Has("До родителя"));
                int small=Count();
                Tap("Подробнее");yield return null;
                Assert.True(Has("Гравитация"));
                Assert.Greater(Count(),small);
                Tap("Orbit");yield return null;
                Assert.True(Has("Эксцентриситет"));
                view.ClosePopups();
                view.ReturnToPort();yield return null;

                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");
                yield return InterfaceReview("Bay");
                var sketch=view.Workbench.Drawing.Encode();
                small=Count();
                view.FocusInterface=false;
                yield return InterfaceReview("BayFull");
                Assert.Greater(Count(),small);
                Assert.AreEqual(sketch,view.Workbench.Drawing.Encode());
                view.FocusInterface=true;yield return null;
                Tap("Ступени");yield return null;
                Assert.True(Has("Без пустых"));
                Tap("К сборке");yield return null;
                Assert.AreEqual(sketch,view.Workbench.Drawing.Encode());

                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                yield return InterfaceReview("Pad");
                Assert.True(Has("Над землёй"));
                Assert.False(Has("Апоцентр"));
                Assert.NotNull(GameObject.Find("Horizon"));
                var flight=view.ContactFlight;
                int next=flight.NextEvent;
                small=Count();
                Tap("Приборы");
                yield return InterfaceReview("PadFull");
                Assert.True(Has("Апоцентр"));
                Assert.AreEqual(next,flight.NextEvent);
                Assert.AreSame(flight,view.ContactFlight);
                Assert.Greater(Count(),small+8);
                view.FocusInterface=true;yield return null;
                Tap("Наука    N");
                yield return InterfaceReview("Lab");
                Assert.True(view.ScienceOpen);
                Assert.IsNull(GameObject.Find("Динамика"));
                Tap("Снять показания");yield return null;
                Assert.AreEqual(1,view.Payload.Records.Count);
                Assert.IsTrue(GameObject.Find("Паспорт замера"));
                Assert.IsTrue(GameObject.Find("Доставка"));
                Assert.IsNull(GameObject.Find("Динамика"));
                view.Clock.Seek(SimulationInstant.FromSeconds(flight.State.Instant.Total+.25m));
                yield return null;yield return null;
                Tap("Снять показания");yield return null;
                Assert.AreEqual(2,view.Payload.Records.Count);
                Assert.IsNotNull(GameObject.Find("Динамика"));
                Assert.IsNull(GameObject.Find("Паспорт замера"));
                Tap("X");yield return null;
                Assert.False(view.ScienceOpen);
                // The compact cockpit uses an icon. Reopen it by its stable command
                // and verify the actual readout, even after switching panels.
                Assert.False(Has("Апоцентр"));
                Tap("Приборы");yield return null;
                Assert.True(Has("Апоцентр"));
                Tap("Приборы");yield return null;
                Assert.False(Has("Апоцентр"));
                Assert.AreSame(flight,view.ContactFlight);
                Assert.AreEqual(next,flight.NextEvent);
            }
            finally{SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }
    }
}
#endif

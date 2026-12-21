#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        // Two controlled passes over actual signed coastal terrain. The observation
        // geometry and readings come from the game. No campaign or saved vessel is touched.
        void CoastalPasses(ResearchArchive a)
        {
            using var ground=new TerrainColliders(view.elyria.Atlas);
            int earth=view.Catalogue.Index("elyria");
            double radius=view.Catalogue[earth].Radius;
            for(int i=0;i<32;i++)
            {
                double x=i<16?-390+52*i:74*math.sin(i*.27)+85;
                double z=i<16?178+78*math.sin(i*.33):465-31*(i-16);
                var dir=math.normalize(VenetsRelief.Up+(x*VenetsRelief.Basis.c0+z*VenetsRelief.Basis.c2)/radius);
                var survey=AurelisView.SurveyPoint(ground,dir);
                var date=CelestialEphemeris.EvaluateAll(view.Catalogue,SimulationInstant.FromSeconds(i+(i/16)*1000));
                var loc=math.mul(date[earth].Rotation.Axes,dir)*(radius+310);
                var site=new ScienceSite(date,earth,new Cartesian(loc,double3.zero),double3x3.identity);
                var record=ScienceReading.Measure(ModuleKind.Radar,site,survey);
                record.id=(i+1).ToString("x32");
                record.flight=(100+i/16).ToString("x32");
                Assert.True(a.Receive(record,false),a.Error);
            }
            Assert.True(a.Items.Any(item=>item.Data.water==0));
            Assert.True(a.Items.Any(item=>item.Data.water==1));
        }

        [UnityTest] public IEnumerator RadarArchiveOnLaterVehicleWithoutLaboratory()
        {
            var a=new ResearchArchive();
            view.ReviewArchive(a);
            view.FocusInterface=true;
            CoastalPasses(a);
            a.Notebook.Mark(a.Items[2].Data.id);
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            Tap("На стартовую А");view.Clock.SetRate(0);
            yield return null;yield return null;
            Assert.IsNull(view.Payload);
            Tap("Ориентир H2");yield return null;
            Assert.True(view.ScienceOpen);
            Tap("Снять ориентир");yield return null;
            Tap("ArrowLeft");yield return null;
            Assert.IsFalse(view.ScienceOpen);
            Assert.IsNull(a.Notebook.Waypoint);
        }

        [UnityTest] public IEnumerator RadarArchiveToChartToNavigation()
        {
            try
            {
                var a=new ResearchArchive();
                view.ReviewArchive(a);
                view.FocusInterface=true;
                CoastalPasses(a);
                int start=a.Points;
                bool Has(string value)=>Object.FindObjectsByType<Text>().Any(t=>t.text==value);
                view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("Лаборатория");yield return null;
                Tap("Архив");yield return null;
                Tap("Сравнить");yield return null;
                Assert.True(Has("Замеры    32"));
                Tap("Все полёты");yield return null;
                Assert.True(Has("Замеры    16"));
                Tap("Полёт А");yield return null;
                Tap("Пункт 26");yield return null;
                Tap("Сделать опорой");yield return null;
                Tap("Вся серия");yield return null;
                Tap("Пункт 30");
                yield return null;
                int builds=view.PageBuilds;
                Tap("Plus");yield return null;
                Assert.AreEqual(builds,view.PageBuilds);
                yield return InterfaceReview("Radar");
                Assert.True(Has("А 26    →    Б 30"));
                Tap("Ориентир в полёте");yield return null;
                var waypoint=a.Items[29].Data;
                Assert.AreEqual(waypoint,a.Notebook.Waypoint);
                Tap("На карте мира");yield return null;
                Assert.True(Has("Точка наблюдения"));
                Tap("Открыть запись");yield return null;
                Tap("В блокнот");yield return null;
                var title=Object.FindObjectsByType<InputField>().Single(f=>f.name=="Название экспедиции");
                title.text="Граница отмели";
                Tap("Сохранить запись");yield return null;
                Assert.AreEqual(waypoint.id,a.Notebook.Pages.Single().Links.Single());
                Tap("Сравнить H2");yield return null;
                Assert.True(Has("Замеры    1"));
                Tap("ArrowLeft");yield return null;
                Assert.True(Has("Граница отмели"));
                Tap("Собрать с нуля");yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");yield return null;
                Tap("На стартовую А");view.Clock.SetRate(0);
                yield return InterfaceReview("Bearing");
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("До точки")));
                var vessel=view.ContactFlight;
                var when=view.Snapshot.Instant;
                Tap("Ориентир H2");yield return null;
                Tap("Снять ориентир");yield return null;
                Tap("ArrowLeft");yield return null;
                Assert.IsFalse(view.ScienceOpen);
                Assert.IsNull(GameObject.Find("Ориентир H2"));
                Assert.IsNull(a.Notebook.Waypoint);
                Assert.AreSame(vessel,view.ContactFlight);
                Assert.AreEqual(when,view.Snapshot.Instant);
                Assert.AreEqual(start,a.Points);
                Assert.IsTrue(a.Items.All(f=>!f.Studied));
                Assert.IsNull(a.Graph.Active);
            }
            finally{SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }
    }
}
#endif

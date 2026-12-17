#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator ResearchSetup()
        {
            view.ReviewArchive(new ResearchArchive());
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Спектр");yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            Assert.AreEqual(30,view.Workbench.Drawing.parts.Count);
            Tap("Расчёт");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="План исследований"));
            Tap("К чертежу");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            Assert.IsNotNull(view.Payload);
            Tap("Наука    N");yield return null;
            Assert.IsTrue(view.ScienceOpen);
        }

        [UnityTest] public IEnumerator ScienceRecoveryOfPendingTransmissionAfterSave()
        {
            yield return ResearchSetup();
            Tap("Прибор M3");yield return null;
            Tap("Снять показания");yield return null;
            Assert.AreEqual(1,view.Payload.Records.Count);
            var first=view.Payload.Records[0].data;
            Assert.IsTrue(first.surveyed);
            Assert.AreEqual(2,first.region);
            Assert.AreEqual("elyria",first.body);
            Assert.AreEqual(view.Payload.Site.Air.Density,first.value,1e-9);
            Tap("На борту");yield return null;
            Tap("Передать запись");yield return null;
            decimal start=view.Snapshot.Instant.Total;
            view.Clock.Seek(SimulationInstant.FromSeconds(start+.25m));
            yield return null;yield return null;
            Assert.AreEqual(0,view.Research.Points);
            var sent=view.Payload.Active.uploaded;
            Assert.Greater(sent,0);
            string save=view.CaptureFlight();
            Assert.IsFalse(view.RestoreFlight(save.Replace(first.id,"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")));
            Assert.NotNull(view.Payload.Active);
            Assert.True(view.RestoreFlight(save));
            yield return null;yield return null;
            Assert.AreEqual(sent,view.Payload.Active.uploaded,1e-5);
            for(int i=2;i<=4;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;
            }
            yield return null;
            Assert.AreEqual(3,view.Research.Points);
            Tap("Наука    N");yield return null;
            Tap("Архив");yield return null;
            var packet=view.Research.Items.Single().Data;
            string CopyText()=>OrbitalApes.Demo.ScienceTable.Tsv(new[]{packet},view.Research);
            StringAssert.DoesNotContain("кубометре",CopyText());
            Tap("Канал   1 / 3");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Давление, Па"));
            Tap("Канал   2 / 3");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Температура, К"));
            Tap("Канал   3 / 3");yield return null;
            Assert.AreEqual(3,view.Research.Points);
            Tap("Провести анализ    +3 науки");yield return null;
            var tsv=CopyText().TrimEnd().Split('\n');
            Assert.AreEqual(2,tsv.Length);
            var row=tsv[1].Split('\t');
            Assert.AreEqual(tsv[0].Split('\t').Length,row.Length);
            Assert.AreEqual(first.value,double.Parse(row[9],System.Globalization.CultureInfo.InvariantCulture),1e-12);
            Assert.AreEqual(first.aux,double.Parse(row[10],System.Globalization.CultureInfo.InvariantCulture),1e-6);
            Assert.AreEqual(first.third,double.Parse(row[11],System.Globalization.CultureInfo.InvariantCulture),1e-8);
            StringAssert.Contains("кубометре",row.Last());
            Assert.AreEqual(6,view.Research.Points);
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("кубометре")));
            Tap("На карте");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Точка наблюдения"));
            Assert.IsTrue(Object.FindObjectsByType<RawImage>().Any(t=>t.texture && t.texture.width==1024));
            int page=view.PageBuilds;
            var zoom=Object.FindObjectsByType<Button>().Where(b=>b.name=="Plus").OrderBy(b=>b.transform.position.y).First();
            zoom.onClick.Invoke();yield return null;
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text=="4×"));
            Tap("Открыть запись");yield return null;
            Assert.AreEqual(page,view.PageBuilds);
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("кубометре")));
            Assert.IsTrue(view.RestoreFlight(save));
            yield return null;
            for(int i=2;i<=4;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;
            }
            Assert.AreEqual(6,view.Research.Points);
            Assert.AreEqual(1,view.Research.Items.Count);
        }

        [UnityTest] public IEnumerator ScienceRecorderCanTransferUnsentReadingToCapsule()
        {
            yield return ResearchSetup();
            Tap("На борту");yield return null;
            Tap("Писать сначала в C1");yield return null;
            Tap("Приборы");yield return null;
            Tap("Прибор G1");yield return null;
            Tap("Снять показания");yield return null;
            Tap("На борту");yield return null;
            Assert.AreEqual(1,view.Payload.Exposed);
            Tap("На капсулу");yield return null;
            Assert.Zero(view.Payload.Exposed);
            Assert.AreEqual(ModuleKind.Cabin,view.Payload.Bus.Find(view.Payload.Records.Single().carrier).kind);
        }

        [UnityTest] public IEnumerator ScienceAirProgramAndStudyAcrossMeasurements()
        {
            yield return ResearchSetup();
            Tap("Программы");yield return null;
            Tap("Хранить на борту");yield return null;
            Tap("Запустить    ·    5 из 5");yield return null;
            Assert.IsTrue(view.Payload.Relay);
            Assert.AreEqual(5,view.Payload.Interval(ModuleKind.Densimeter));
            Assert.AreEqual(10,view.Payload.Interval(ModuleKind.Anemometer));
            Tap("Программы");yield return null;
            Tap("Остановить все серии");yield return null;
            Assert.False(view.Payload.Automatic);
            Tap("Прибор M3");yield return null;
            Tap("Снять показания");yield return null;
            Tap("Снять показания");yield return null;
            decimal start=view.Snapshot.Instant.Total;
            for(int i=1;i<=9;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;
            }
            Tap("Архив");yield return null;
            Tap("Анализ серии   ·   2");yield return null;
            Assert.True(view.Research.Items.All(i=>i.Studied));
            Assert.AreEqual(6,view.Research.Points);
        }

        [UnityTest] public IEnumerator ScienceCenterArchiveFromBuilding()
        {
            view.ReviewArchive(new ResearchArchive());
            view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();
            yield return null;
            Tap("Научный архив");yield return null;
            Assert.True(view.ScienceOpen);
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("Как получить первые данные")));
            Tap("X");yield return null;
            Assert.False(view.ScienceOpen);
            Assert.True(view.InRoom);
        }

        [UnityTest] public IEnumerator ScienceSeriesSurvivesFirstStageAndCapsule()
        {
            yield return ResearchSetup();
            Tap("Прибор M3");yield return null;
            Tap("Запустить серию");yield return null;
            Tap("X");yield return null;
            decimal start=view.Snapshot.Instant.Total;
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=44;i++)
            {
                if(i==25)view.TriggerStage();
                if(i==39)view.TriggerStage(true);
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.25m));
                yield return null;
            }
            Assert.IsTrue(view.ContactFlight.Recovery.Detached);
            Assert.AreEqual(2,view.Payload.Records.Count);
            Assert.IsNull(view.Payload.Bus.First(ModuleKind.Recorder));
            Assert.IsNotNull(view.Payload.Bus.First(ModuleKind.Densimeter));
            Assert.AreEqual(68,view.Payload.Bus.Capacity/3600,1e-7);
            Assert.Less(view.Payload.Records[1].data.value,view.Payload.Records[0].data.value);
            Assert.IsTrue(view.Payload.Automatic);
            Assert.IsTrue(view.Payload.Capture(ModuleKind.Pyrometer));
            var pyro=view.Payload.Records.Last().data;
            Assert.AreEqual(view.ContactFlight.AirState.Heat.Surface,pyro.value,1e-6);
            Assert.AreEqual(view.ContactFlight.Loads.Flux,pyro.third,1e-5);
            string save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));
            yield return null;
            Assert.IsTrue(view.Payload.Automatic);
            Assert.AreEqual(3,view.Payload.Records.Count);
            Assert.AreEqual(view.ContactFlight.Vehicle.ReturnKit,view.ContactFlight.Recovery.ReturnKit);
            Assert.AreEqual(pyro.value,view.Payload.Records.Last().data.value,1e-7);
        }
    }
}
#endif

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
            Assert.AreEqual(29,view.Workbench.Drawing.parts.Count);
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
            Tap("Провести анализ    +3 науки");yield return null;
            Assert.AreEqual(6,view.Research.Points);
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("кубометре")));
            Tap("На карте");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Точка наблюдения"));
            Assert.IsTrue(Object.FindObjectsByType<RawImage>().Any(t=>t.texture && t.texture.width==1024));
            Tap("Открыть запись");yield return null;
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
            string save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));
            yield return null;
            Assert.IsTrue(view.Payload.Automatic);
            Assert.AreEqual(2,view.Payload.Records.Count);
        }
    }
}
#endif

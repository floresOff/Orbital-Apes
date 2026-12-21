#if UNITY_EDITOR
using System.Collections;
using System.IO;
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
        [UnityTest] public IEnumerator AgencyFromTwoMeasuredHeightsToALargerRecorderAndActualLaunch()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-qualify-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            IEnumerator Downlink()
            {
                var radio=view.Payload;
                Assert.True(radio.Capture(ModuleKind.Densimeter),radio.Message);
                var shot=radio.Records.Last();
                Assert.True(radio.Queue(shot,true));
                for(int i=0;i<65 && !shot.sent;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.12m));
                    yield return null;
                }
                Assert.True(shot.sent,radio.Message);
            }
            try
            {
                view.MainMenu();yield return null;
                Tap("Новая программа");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Квант";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                Tap("Собрать аппарат");view.CompleteTransition();yield return null;
                Tap("Образцы и сохранения");yield return null;
                Tap("Спектр");yield return null;
                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                yield return Downlink();
                view.AutoLaunch();view.Clock.SetRate(0);
                for(int i=0;i<180 && view.ContactFlight.Loads.Air.Altitude<3100;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.2m));
                    yield return null;
                }
                yield return Downlink();
                view.ReturnToPort();yield return null;
                Tap("Бюджет");yield return null;
                Tap("Наука");yield return null;
                Assert.AreEqual(2,view.Research.PendingTelemetry);
                Tap("Изучить показания");yield return null;
                Tap("Изучить показания");yield return null;
                Assert.AreEqual(0,view.Research.PendingTelemetry);
                Tap("Проверить гипотезу");yield return null;yield return null;
                Assert.AreEqual(1,view.Research.Graph.Reviewed);
                int points=view.Research.Points;
                long balance=view.Career.Balance;
                Tap("К стенду C0-R");yield return null;
                Tap("Предельный");yield return null;
                Tap("Запустить стенд");yield return null;
                Button Buy()=>Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Внедрить "));
                Assert.False(Buy().IsInteractable());
                Tap("Штатный");yield return null;
                Tap("Запустить стенд");yield return null;
                Assert.True(Buy().IsInteractable());
                Tap(Buy().name);yield return null;
                Assert.AreEqual(balance-PartUpgrade.For(Kit.Recorder).TestCost,view.Career.Balance);
                Assert.AreEqual(points,view.Research.Points);
                Tap("Найти C0 в цехе");yield return null;
                Assert.AreEqual("C0",Object.FindObjectsByType<InputField>().Single(t=>t.name=="Поиск деталей").text);
                Tap("FolderOpen");yield return null;
                Tap("Новый чертёж");yield return null;
                Tap("C0");yield return null;
                var w=view.Workbench;
                Assert.False(w.Active.upgraded);
                Tap("Установить C0-R");yield return null;
                Assert.True(w.Active.upgraded);
                Tap("Undo2");yield return null;
                Assert.False(w.Active.upgraded);
                Tap("Redo2");yield return null;
                Assert.True(w.Active.upgraded);
                Tap("Очистить поиск");yield return null;
                Tap("T4");yield return null;
                Tap("E9");yield return null;
                var invoice=new LaunchQuote(w.Drawing);
                Assert.AreEqual(Kit.Recorder,invoice.Kits);
                Tap("На стартовую А");yield return null;
                Assert.AreEqual(1,view.Career.Launches);
                Tap("Заменить полёт");yield return null;
                view.Clock.SetRate(0);
                Assert.AreEqual(2,view.Career.Launches);
                Assert.True(view.ContactFlight.Vehicle.SatelliteBus);
                Assert.AreEqual(96,ScienceSpec.For(view.Payload.Bus.First(ModuleKind.FlightComputer).Spec).Slots);
                Assert.True(view.CheckpointProgram());
                var saved=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.True(saved.Qualified(Kit.Recorder) && saved.Ready);
                Assert.AreEqual(invoice.Total,saved.LastPrice);
                view.EndTrial();yield return null;
                Assert.True(view.LoadCenter());yield return null;
                Assert.IsTrue(view.Payload.Bus.First(ModuleKind.FlightComputer).upgraded);
                Assert.AreEqual(72*3600,view.Payload.Bus.Capacity,1e-6);
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }

        [UnityTest] public IEnumerator SandboxCanFitAndRemoveUpgradesFromTheSelectionCard()
        {
            yield return EnterBay(false);
            Tap("C0");yield return null;
            var w=view.Workbench;
            Assert.Null(view.Career);
            string baseCraft=w.Drawing.Encode();
            Tap("Установить C0-R");yield return null;
            Assert.AreEqual("C0-R",w.Active.Spec.Code);
            Assert.AreEqual(96,ScienceSpec.For(w.Active.Spec).Slots);
            Tap("Вернуть C0");yield return null;
            Assert.AreEqual(baseCraft,w.Drawing.Encode());
        }
    }
}
#endif

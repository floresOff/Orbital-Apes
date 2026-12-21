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
        [UnityTest] public IEnumerator DiscoveryFundsARealFlightAndRefutation()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-profile-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            IEnumerator Study()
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
                Assert.True(view.Research.Study(shot.data.id));
                yield return null;
            }
            try
            {
                view.MainMenu();yield return null;
                Tap("Новая программа");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Рассвет";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                Tap("Собрать аппарат");view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");yield return null;
                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                yield return Study();
                var d=view.Research.Graph.Programs.First(q=>q.Kind==Inquiry.Uniform);
                Assert.True(view.Research.Choose(d.Id));
                view.ReturnToPort();yield return null;
                Tap("Бюджет");yield return null;
                Tap("Обзор");yield return null;
                Tap("Найти контракт");yield return null;
                Tap("Принять контракт");yield return null;
                Assert.AreEqual(d.Id,view.Career.Contract(0).terms.question);
                Tap("План экспедиции");yield return null;
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text=="План исследования"));
                Tap("ArrowLeft");yield return null;
                view.PortLaunch();yield return null;
                view.AutoLaunch();view.Clock.SetRate(0);
                for(int i=0;i<180 && view.ContactFlight.Loads.Air.Altitude<3100;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.2m));
                    yield return null;
                }
                yield return Study();
                Assert.True(d.Ready);
                Assert.True(view.Career.Contract(0).Active);
                view.ReturnToPort();yield return null;
                Tap("Бюджет");yield return null;
                Tap("Контракты");yield return null;
                Tap("В лабораторию");yield return null;
                Tap("Открыть находку");yield return null;
                Tap("Проверить гипотезу");yield return null;yield return null;
                Assert.AreEqual(Verdict.Refuted,d.Result);
                Assert.AreEqual(2200,view.Career.Contract(0).Paid);
                var saved=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.AreEqual(ContractState.Complete,saved.Contract(0).state);
                Assert.AreEqual(view.Career.Balance,saved.Balance);
                Assert.False(saved.Review(null,null,false,0));
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
#endif

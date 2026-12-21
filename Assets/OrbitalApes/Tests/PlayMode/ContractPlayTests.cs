#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator AgencyPaysForAltitudeAndResumesAtTheSameIgnition()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-launch-order-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                view.MainMenu();yield return null;
                Tap("Загрузить игру");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Лана";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                Tap("Бюджет");yield return null;
                Tap("Контракты");yield return null;
                Tap("Пробный подъём");yield return null;
                Tap("Принять контракт");yield return null;
                Tap("Готово");yield return null;
                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");yield return null;
                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                yield return null;yield return null;
                Assert.Zero(view.Career.Earned);
                view.AutoLaunch();view.Clock.SetRate(0);
                decimal t=view.Snapshot.Instant.Total;
                for(int i=1;i<=88 && !view.Career.Achieved("first");i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(t+i*.125m));
                    yield return null;
                }
                yield return null;
                Assert.True(view.Career.Contract(0).Succeeded);
                Assert.True(view.Career.Achieved("first"));
                Assert.True(view.Career.Achieved("crew"));
                Assert.AreEqual(3650,view.Career.Earned);
                var state=view.ContactFlight.State;
                view.EndTrial();yield return null;yield return null;
                Assert.True(view.LoadCenter());
                yield return null;
                Assert.True(view.LaunchLab);
                Assert.AreEqual(state.Instant,view.ContactFlight.State.Instant);
                Assert.Less(Unity.Mathematics.math.distance(state.Barycentric.Position,
                    view.ContactFlight.State.Barycentric.Position),.001);
                Assert.AreEqual(3650,view.Career.Earned);
                Assert.AreEqual(2,view.Career.AchievementCount);
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }

        [UnityTest] public IEnumerator OptionalOrderAndFirstStudyShareAnActualRadioPacket()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-order-live-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                view.MainMenu();yield return null;
                Tap("Загрузить игру");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Курьер";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                Tap("Бюджет");yield return null;
                Tap("Контракты");yield return null;
                Tap("Сводка с берега");yield return null;
                Tap("Принять контракт");yield return null;
                Assert.AreEqual(1,view.Career.ActiveContracts);
                Assert.AreEqual(SpaceProgram.Seed,view.Career.Balance);
                Tap("Готово");yield return null;

                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");yield return null;
                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                Assert.True(view.Payload.Capture(ModuleKind.Barometer));
                var item=view.Payload.Records.Last();
                yield return null;
                Assert.AreEqual(0,view.Career.Earned);
                Assert.True(view.Payload.Queue(item,true));
                for(int i=0;i<60 && !item.sent;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.12m));
                    yield return null;
                }
                yield return null;
                Assert.True(item.sent);
                Assert.AreEqual(1100,view.Career.Earned);
                Assert.True(view.Research.Study(item.data.id));
                yield return null;
                Assert.AreEqual(1550,view.Career.Earned);
                Assert.True(view.Career.Achieved("lab"));
                view.ReturnToPort();yield return null;
                Tap("Бюджет");yield return null;
                Tap("Контракты");yield return null;
                Tap("История");yield return null;
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text=="Выполнен с премией"));
                Tap("Достижения");yield return null;
                Tap("Достижение lab");yield return null;
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text=="Первая работа"));
                var saved=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.AreEqual(1,saved.AchievementCount);
                Assert.AreEqual(ContractState.WithBonus,saved.Contract(0).state);
                Assert.AreEqual(view.Career.Balance,saved.Balance);
                Assert.False(saved.Review(null,null,false,0));
            }
            finally
            {
                SessionState.EraseBool("OrbitalApes.CaptureInterface");
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
#endif

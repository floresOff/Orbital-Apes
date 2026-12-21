#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator ResumeSix(string root)
        {
            var slot=Directory.CreateDirectory(Path.Combine(root,"Program-1"));
            const string sample="Assets/OrbitalApes/Tests/EditMode/CareerV6.txt";
            File.WriteAllText(Path.Combine(slot.FullName,"program.json"),File.ReadAllText(sample).TrimEnd('\r','\n'));
            view.MainMenu();yield return null;
            Tap("Загрузить игру");yield return null;
            Tap("Мои программы");yield return null;
            Tap("Программа 1");yield return null;
            Tap("Продолжить карьеру");yield return null;
            Assert.IsTrue(view.Career?.InheritedCatalogue==true);
            Assert.AreEqual(PartSpec.All.Count,view.Career.Technology.Available);
        }

        IEnumerator FirstLift()
        {
            Tap("Собрать аппарат");view.CompleteTransition();yield return null;
            Assert.IsEmpty(view.Workbench.Drawing.parts);
            Tap("Образцы и сохранения");yield return null;
            Tap("Прыжок");yield return null;
            Assert.AreEqual(4,view.Workbench.Drawing.parts.Count);
            Tap("На стартовую А");yield return null;
            view.Clock.SetRate(0);
            yield return null;yield return null;
            Assert.AreEqual(4,view.Career.Technology.Available);
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=30;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.2m));
                yield return null;
            }
            Assert.True(view.Career.Achieved("first"));
            Assert.AreEqual(10,view.Career.Technology.Available);
        }

        IEnumerator AirLab()
        {
            yield return FirstLift();
            view.ReturnToPort();yield return null;
            Tap("Цех");view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Воздух");yield return null;
            Tap("На стартовую А");yield return null;
            Tap("Заменить полёт");yield return null;
            view.Clock.SetRate(0);
            yield return null;yield return null;
            Assert.AreEqual(2,view.Career.Launches);
            Assert.NotNull(view.Payload);
        }

        IEnumerator CreateSeed()
        {
            view.MainMenu();yield return null;
            Tap("Новая программа");yield return null;
            Tap("Мои программы");yield return null;
            Tap("Программа 1");yield return null;
            Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Первые шаги";
            Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
            yield return null;
            Assert.AreEqual(4,view.Career.Technology.Available);
        }

        [UnityTest] public IEnumerator TechnologyLinksPanAndReturnToTheSameEmptyWorkshop()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-tree-ui-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                yield return CreateSeed();
                Tap("Мои разработки");yield return null;
                RectTransform frame=(RectTransform)GameObject.Find("Область дерева").transform;
                RectTransform map=(RectTransform)GameObject.Find("Карта разработок").transform;
                Assert.AreEqual(Vector3.one,map.localScale);
                var center=RectTransformUtility.WorldToScreenPoint(null,frame.TransformPoint(frame.rect.center));
                var e=new PointerEventData(EventSystem.current){position=center,scrollDelta=Vector2.up*3};
                ExecuteEvents.Execute(frame.gameObject,e,ExecuteEvents.scrollHandler);
                Assert.Greater(map.localScale.x,1.1f);
                Assert.Less(map.anchoredPosition.x,-10);
                Vector2 before=map.anchoredPosition;
                ExecuteEvents.Execute(frame.gameObject,e,ExecuteEvents.beginDragHandler);
                e.position-=Vector2.right*200;
                ExecuteEvents.Execute(frame.gameObject,e,ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(frame.gameObject,e,ExecuteEvents.endDragHandler);
                Assert.Less(map.anchoredPosition.x,before.x);
                Assert.IsFalse(e.eligibleForClick);
                Tap("Вписать дерево");yield return null;
                Assert.AreEqual(Vector2.zero,map.anchoredPosition);
                Assert.AreEqual(Vector3.one,map.localScale);
                Tap("Регистратор");yield return null;
                Tap("Или   ·   Метеостанция");yield return null;
                Tap("Сначала   ·   Телеметрия");yield return null;
                Tap("Ветви исследований");yield return null;
                Tap("Телеметрия");yield return null;
                Tap("Первый пуск");yield return null;
                Tap("Деталь C1");yield return null;
                Assert.True(view.InRoom);
                Assert.IsEmpty(view.Workbench.Drawing.parts);
                Assert.AreEqual("C1",Object.FindObjectsByType<InputField>().Single(t=>t.name=="Поиск деталей").text);
                view.PlaceModule(ModuleKind.Radar);yield return null;
                Assert.IsEmpty(view.Workbench.Drawing.parts);
                Assert.NotNull(GameObject.Find("Дерево технологий"));
                Tap("X");yield return null;
                Tap("FolderOpen");yield return null;
                var hidden=Object.FindObjectsByType<Button>().Single(b=>b.name=="FolderOpen");
                Assert.IsFalse(hidden.IsInteractable());
                Tap("Вектор");yield return null;
                var invoice=new LaunchQuote(view.Workbench.Drawing);
                Assert.NotNull(view.Career.Technology.Missing(invoice));
                Assert.False(view.RollOut());
                Assert.Zero(view.Career.Launches);
                Assert.IsTrue(view.InRoom);
                Assert.AreEqual(SpaceProgram.Seed,view.Career.Balance);
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }

        [UnityTest] public IEnumerator FirstFourPartsLiftAndBringThePilotBackFromTheSea()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-tree-sea-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                yield return CreateSeed();
                yield return FirstLift();
                var f=view.ContactFlight;
                Tap(Object.FindObjectsByType<Button>().Single(b=>b.name.EndsWith("    J")).name);
                yield return null;
                Assert.True(f.Recovery.Detached);
                for(int i=0;i<500 && !f.Wrecked && !f.Recovery.Success;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.2m));
                    yield return null;
                }
                yield return null;
                Assert.True(f.Recovery.Success && view.Career.Achieved("home"));
                Assert.True(view.Career.Technology.Known(ModuleKind.LandingLeg));
                Assert.Zero(view.Career.ActiveContracts);
                var file=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.AreEqual(file.Technology.Parts,view.Career.Technology.Parts);
                Assert.AreEqual(file.Balance,view.Career.Balance);
                Assert.Greater(file.Balance,SpaceProgram.Seed);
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

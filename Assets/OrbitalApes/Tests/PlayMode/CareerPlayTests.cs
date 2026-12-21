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
        [UnityTest] public IEnumerator CareerPaysForDeliveredReadingAndResumesWithoutRebilling()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-run-"+System.Guid.NewGuid().ToString("N"));
            string old=PlayerPrefs.GetString(Key,"");
            view.ReviewProgramRoot=root;
            view.FocusInterface=true;
            view.ReviewArchive(new ResearchArchive());
            IEnumerator Choose(int number,string name)
            {
                view.MainMenu();yield return null;
                Tap("Загрузить игру");yield return null;
                Tap("Мои программы");yield return null;
                if(number==2)yield return InterfaceReview("ProgramList");
                Tap("Программа "+number);yield return null;
                if(name!=null)
                {
                    var input=Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы");
                    input.text=name;
                    var enter=Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с "));
                    Tap(enter.name);
                }
                else Tap("Продолжить карьеру");
                yield return null;
                Assert.AreEqual(number,view.Career?.Slot);
                if(name!=null)Assert.AreEqual(name,view.Career.Name);
            }
            try
            {
                yield return Choose(1,"Первые витки");
                Assert.True(view.AtCenter);
                Assert.AreEqual(SpaceProgram.Seed,view.Career.Balance);
                Assert.IsTrue(view.HasCenterSave);
                Assert.AreSame(view.Research,view.Career.Fund.Archive);
                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");yield return null;
                var blueprint=view.Workbench.Drawing.Encode();
                var quote=new LaunchQuote(view.Workbench.Drawing);
                yield return InterfaceReview("CareerBay");
                Tap("Смета");yield return InterfaceReview("CaQuote",3);
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Сборка    ·")));
                Assert.Zero(view.Career.Expenses);
                Tap("Готово");yield return null;
                string guard=Path.Combine(root,"Program-1","program.json.lock");
                using(var held=File.Open(guard,FileMode.Open,FileAccess.Write,FileShare.None))
                    Assert.IsFalse(view.RollOut());
                yield return null;
                Assert.IsTrue(view.InRoom);
                Assert.AreEqual(blueprint,view.Workbench.Drawing.Encode());
                Assert.IsFalse(view.LaunchLab);
                Assert.AreEqual(SpaceProgram.Seed,view.Career.Balance);
                Assert.Zero(view.Career.Expenses);
                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                Assert.True(view.LaunchLab);
                Assert.NotNull(view.Payload);
                long before=SpaceProgram.Seed-quote.Total;
                Assert.AreEqual(before,view.Career.Balance);
                Assert.AreEqual(1,view.Career.Launches);
                Assert.True(view.Payload.Capture(ModuleKind.Barometer));
                var packet=view.Payload.Records.Last();
                Assert.AreEqual(before,view.Career.Balance);
                Assert.True(view.Payload.Queue(packet,true));
                // Let the first pad frame finish at the normal launch pause.
                // Starting the clock in the loading frame can trip the active
                // physics step guard (0.32 s on the stand) before the HUD opens.
                yield return null;yield return null;yield return null;
                Assert.AreSame(packet,view.Payload.Active);
                Assert.Zero(packet.uploaded);
                Assert.AreEqual(before,view.Career.Balance);
                var start=view.Snapshot.Instant.Total;
                view.Clock.SetRate(1);
                for(int i=0;i<60 && !packet.sent && !view.Clock.Paused;i++)yield return null;
                int rate=view.Clock.Rate;
                view.Clock.SetRate(0);
                Assert.True(packet.sent,$"{view.Payload.Message} dt={view.Snapshot.Instant.Total-start} rate={rate} " +
                    $"upload={packet.uploaded} link={view.Payload.Bus.Link.State}");
                Assert.AreEqual(1,rate);
                Assert.Greater(view.Snapshot.Instant.Total,start);
                view.OpenScience(false);yield return null;
                Tap("Архив");yield return null;
                var study=Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Провести анализ"));
                Tap(study.name);yield return InterfaceReview("CaGrant",3);
                Assert.IsTrue(view.Research.Lookup(packet.data.id).Studied);
                Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.StartsWith("Вклад в бюджет")));
                Tap("X");yield return null;
                long balance=before+view.Research.Points*ScienceFund.PerPoint+ScienceFund.PerSector;
                Assert.AreEqual(balance,view.Career.Balance);
                view.MainMenu();yield return null;
                Tap("Счёт и сохранение");yield return InterfaceReview("CaBudget",3);
                Tap("Операция 2");yield return InterfaceReview("CaReceipt",3);
                Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text=="Площадка"));
                Tap("Доходы");yield return null;
                Assert.False(GameObject.Find("Проводка 2"));
                Assert.True(GameObject.Find("Проводка 1"));
                Tap("Расходы");yield return null;
                Assert.True(GameObject.Find("Проводка 2"));
                Tap("К финансам");yield return null;
                Tap("История операций");yield return null;
                Assert.True(GameObject.Find("Проводка 3"));
                Tap("Обзор");yield return InterfaceReview("CaOverview",3);
                Tap("Финансы");yield return null;
                Assert.AreEqual(balance,view.Career.Balance);
                Tap("Сохранить программу");yield return null;
                Assert.NotNull(view.Career.Probe);
                Tap("Готово");yield return null;
                yield return Choose(2,"Дальний свет");
                Assert.Zero(view.Career.Launches);
                Assert.IsEmpty(view.Research.Items);
                Assert.AreEqual(SpaceProgram.Seed,view.Career.Balance);
                Assert.False(view.LaunchLab);
                yield return Choose(1,null);
                Assert.IsTrue(view.LaunchLab);
                Assert.AreEqual(1,view.Career.Launches);
                Assert.AreEqual(balance,view.Career.Balance);
                Assert.AreEqual(blueprint,view.Workbench.Drawing.Encode());
                Assert.IsTrue(view.Research.Lookup(packet.data.id).Studied);
                Assert.AreSame(view.Payload.Archive,view.Career.Fund.Archive);

                // Put the existing slot below the support threshold, without launching extra scenes.
                var account=view.Career;
                for(int i=0;i<3;i++)Assert.IsTrue(account.Purchase(quote,account.Centre,account.Probe));
                Assert.Greater(account.Shortfall,0);
                long low=account.Balance,version=account.Sequence;
                view.MainMenu();yield return null;
                Tap("Счёт и сохранение");yield return InterfaceReview("CaReserve",3);
                Tap("Сохранить программу");yield return null;
                Assert.Greater(account.Sequence,version);
                Assert.AreEqual(low,SpaceProgram.Open(root,1,view.Catalogue.Revision).Balance);
                Assert.Zero(account.Support);
                var refill=Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Пополнить до"));
                Tap(refill.name);yield return null;
                Assert.AreEqual(SpaceProgram.Reserve,account.Balance);
                Assert.AreEqual(SpaceProgram.Reserve-low,account.Support);
                Assert.IsFalse(Object.FindObjectsByType<Button>().Any(t=>t.name.StartsWith("Пополнить до")));
                Tap("Готово");yield return null;
                Assert.AreEqual(old,PlayerPrefs.GetString(Key,""));
                view.MainMenu();yield return null;
                Tap("Новая программа");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Вернуться в песочницу");yield return null;
                Tap("В песочницу");yield return null;
                Assert.IsNull(view.Career);
                Assert.IsTrue(view.AtCenter);
                Assert.AreEqual(old,PlayerPrefs.GetString(Key,""));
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

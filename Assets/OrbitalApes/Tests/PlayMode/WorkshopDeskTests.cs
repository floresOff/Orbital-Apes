#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static Button BayButton(string key)=>Object.FindObjectsByType<Button>().Single(b=>b.name==key);
        static Vector2 BayPoint(Component c)
        {
            Canvas.ForceUpdateCanvases();
            var rect=(RectTransform)c.transform;
            return RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
        }
        static void CheckBayTarget(string id)
        {
            var button=BayButton(id);
            var events=EventSystem.current;
            var hits=new System.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events){position=BayPoint(button)},hits);
            Assert.IsNotEmpty(hits,id);
            Assert.AreSame(button,hits[0].gameObject.GetComponentInParent<Button>(),id);
        }
        IEnumerator EnterBay()
        {
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return null;
        }

        [UnityTest] public IEnumerator WorkshopDeskDraftHistoryAndSaveAs()
        {
            // Real persistence path in an isolated career. Never overwrite sandbox slots.
            string root=Path.Combine(Path.GetTempPath(),"OA-drafts-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            view.ReviewArchive(new ResearchArchive());
            string prefix=null;
            try
            {
                view.MainMenu();yield return null;
                Tap("Загрузить игру");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Первые витки";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                prefix=view.Career.Scope("OA.Workshop.Drawing.1.");
                yield return EnterBay();
                string vector=view.Workbench.Drawing.Encode();
                CheckBayTarget("FolderOpen");
                Tap("FolderOpen");yield return null;
                foreach(string id in new[]{"Новый чертёж","Вектор","Стрела","Спектр","Компас","Меридиан",
                    "Обсерватория","Носитель","Сохранить","03     Свободно"})CheckBayTarget(id);
                Tap("03     Свободно");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Имя чертежа").text="На заре";
                Tap("Сохранить");yield return null;
                Assert.AreEqual(vector,PlayerPrefs.GetString(prefix+2));
                Tap("FolderOpen");yield return null;
                yield return InterfaceReview("HangarLibrary",3);
                Tap("Спектр");yield return null;
                string spectr=view.Workbench.Drawing.Encode();
                Assert.AreNotEqual(vector,spectr);
                Assert.IsTrue(FlightLabel("Спектр-03"));
                Tap("Undo2");yield return null;
                Assert.AreEqual(vector,view.Workbench.Drawing.Encode());
                Assert.IsTrue(FlightLabel("На заре"));
                Assert.IsTrue(FlightLabel("Сохранено"));
                Tap("Save");yield return null;
                Assert.IsFalse(PlayerPrefs.HasKey(prefix+0),"undo lost current slot");
                Tap("Redo2");yield return null;
                Assert.AreEqual(spectr,view.Workbench.Drawing.Encode());
                Assert.IsTrue(FlightLabel("Спектр-03"));
                Tap("Save");yield return null;
                Assert.AreEqual(spectr,PlayerPrefs.GetString(prefix+0));
                Assert.AreEqual("На заре",PlayerPrefs.GetString(prefix+"2.title"));
                Tap("FolderOpen");yield return null;Tap("Новый чертёж");yield return null;
                Tap("FolderOpen");yield return null;Tap("01     Спектр-03");yield return null;
                Tap("Сохранить");yield return null;
                Assert.AreEqual(spectr,PlayerPrefs.GetString(prefix+0));
                CheckBayTarget("Заменить");
                Tap("Закрыть чертежи");yield return null;
                Assert.IsTrue(view.ReadDrawing(2));yield return null;
                Tap("Undo2");yield return null;Assert.IsEmpty(view.Workbench.Drawing.parts);
                Tap("Redo2");yield return null;Assert.IsTrue(FlightLabel("На заре"));
                // Another window has renamed the slot without altering the part data.
                PlayerPrefs.SetString(prefix+"2.title","Другой проект");
                Tap("Save");yield return null;CheckBayTarget("Заменить");
                Assert.AreEqual("Другой проект",PlayerPrefs.GetString(prefix+"2.title"));
            }
            finally
            {
                view.EndTrial();
                if(prefix!=null)
                {
                    for(int i=0;i<5;i++)
                    {
                        PlayerPrefs.DeleteKey(prefix+i);
                        PlayerPrefs.DeleteKey(prefix+i+".title");
                    }
                    PlayerPrefs.Save();
                }
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
#endif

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

        static InputField CatalogInput()=>Object.FindObjectsByType<InputField>().Single(t=>t.name=="Поиск деталей");

        [UnityTest] public IEnumerator WorkshopDeskCatalogueSearchAndScroll()
        {
            yield return EnterBay();
            var field=CatalogInput();
            int pages=view.PageBuilds;
            var scroll=BayButton("Взять C1").GetComponentInParent<ScrollRect>();
            Assert.IsNotNull(scroll);
            int Previews()=>scroll.content.GetComponentsInChildren<RawImage>().Count(t=>
                t.texture is RenderTexture rt && rt.IsCreated() && rt.name.EndsWith(" • каталог"));
            int initial=Previews();
            Assert.Greater(initial,3);
            Assert.Less(initial,PartSpec.All.Count/2);
            foreach(var part in PartSpec.All)
            {
                field.text=part.Code;
                Assert.IsTrue(BayButton("Взять "+part.Code));
                Assert.Greater(Previews(),0);
            }
            field.text="";
            yield return null;
            scroll.verticalNormalizedPosition=0;
            yield return null;yield return null;
            CheckBayTarget("Осмотреть L6");
            Assert.IsTrue(FlightLabel("Спектрометр «Призма»"));
            Tap("Flame");yield return null;
            Assert.IsTrue(FlightLabel("Двигатели"));
            void Search(string query,params string[] codes)
            {
                field.text=query;
                var buttons=Object.FindObjectsByType<Button>().Where(b=>b.name.StartsWith("Взять "))
                    .Select(b=>b.name.Substring(6)).ToArray();
                CollectionAssert.AreEquivalent(codes,buttons,query);
            }
            Search("разделитель","D1","D2");
            Search("  БоковОЙ  раздел ","D2");
            Search("С-0","C0");
            Search("щит","H1");
            Search("О5","O5");
            Search("Н1","H1");
            Search("Шелк","P1");
            Search("батарея","B1","B8");
            Search("панель","S1","S3","S8");
            Search("антенна","A2","A9","A30");
            Search("телескоп","O1","O4","O5");
            Search("температура","M2","T1");
            Search("бак","T4","T16");
            Search("плотность","M3");
            Search("лунный трактор");
            yield return null;CheckBayTarget("Показать все детали");Tap("Показать все детали");
            yield return null;
            Assert.AreEqual("",field.text);
            CheckBayTarget("Взять C1");
            Tap("Flame");yield return null;
            Search("батарея","B1","B8");
            yield return InterfaceReview("HangarSearch",2);
            CheckBayTarget("Очистить поиск");
            Tap("Очистить поиск");yield return null;
            Assert.IsTrue(FlightLabel("Двигатели"));
            CheckBayTarget("Взять E9");
            Assert.AreEqual(pages,view.PageBuilds,"a search needs only a local refresh");
        }

        static IEnumerator BayClick(Mouse mouse,string id,bool right=false)
        {
            CheckBayTarget(id);
            Vector2 point=BayPoint(BayButton(id));
            void State(int buttons)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)buttons});
            State(0);yield return null;
            State(right?2:1);yield return null;
            State(0);yield return null;yield return null;
        }

        [UnityTest] public IEnumerator WorkshopDeskInspectAndReturnToFilter()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterBay();
                string drawing=view.Workbench.Drawing.Encode();
                CatalogInput().text="Д2";yield return null;
                yield return BayClick(mouse,"Осмотреть D2");
                Assert.IsTrue(FlightLabel("Осмотр детали"));
                yield return BayClick(mouse,"ArrowLeft");
                Assert.AreEqual("Д2",CatalogInput().text);
                yield return BayClick(mouse,"Взять D2",true);
                Assert.IsTrue(FlightLabel("Осмотр детали"));
                Tap("ArrowLeft");yield return null;
                Assert.AreEqual(drawing,view.Workbench.Drawing.Encode());
                yield return BayClick(mouse,"Очистить поиск");
                Assert.IsEmpty(CatalogInput().text);
                yield return BayClick(mouse,"FolderOpen");
                yield return BayClick(mouse,"Новый чертёж");
                yield return BayClick(mouse,"C1");
                Assert.AreEqual(ModuleKind.Cabin,view.Workbench.Active.kind);
                Assert.AreEqual(1,view.Workbench.Drawing.parts.Count);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif

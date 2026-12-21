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
        static Button BayButton(string key)
        {
            var found=Object.FindObjectsByType<Button>().Where(b=>b.name==key).ToArray();
            Assert.AreEqual(1,found.Length,"Кнопка "+key);
            return found[0];
        }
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
        IEnumerator EnterBay(bool example=true)
        {
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return null;
            if(example)yield return LoadVector();
        }

        static IEnumerator LoadVector()
        {
            Tap("FolderOpen");yield return null;
            Tap("Вектор");yield return null;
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
                foreach(string id in new[]{"Новый чертёж","Вектор","Прыжок","Стриж","Воздух","Маяк",
                    "Сохранить","03     Свободно","Экспедиции"})CheckBayTarget(id);
                Tap("Экспедиции");yield return null;
                foreach(string id in new[]{"Стрела","Спектр","Компас","Меридиан",
                    "Обсерватория","Носитель","Первые полёты"})CheckBayTarget(id);
                Tap("03     Свободно");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Имя чертежа").text="На заре";
                Tap("Сохранить");yield return null;
                Assert.AreEqual(vector,PlayerPrefs.GetString(prefix+2));
                Tap("FolderOpen");yield return null;
                yield return InterfaceReview("HangarLibrary",3);
                Tap("Экспедиции");yield return null;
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
                Tap("Menu");yield return null;
                Tap("Copy");yield return null;
                Assert.IsFalse(view.ReadDrawing(-1));
                Assert.IsFalse(view.ReadDrawing(5));
                CheckBayTarget("Отмена");
                Assert.IsTrue(view.ReadDrawing(2));yield return null;
                CheckBayTarget("В кадр");
                Assert.IsFalse(Object.FindObjectsByType<Button>().Any(b=>b.name=="Отмена"));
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
            CheckBayTarget("Сравнить L6");
            Tap("Сравнить L6");yield return null;
            Assert.IsTrue(FlightLabel("Спектрометр «Призма»"));
            UseTool(Paper("L6"),"X");yield return null;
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
            var target=BayButton(id);
            Assert.IsTrue(target.IsInteractable(),id);
            bool seen=false;
            void Record()=>seen=true;
            target.onClick.AddListener(Record);
            Vector2 point=BayPoint(target);
            void State(int buttons)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)buttons});
            State(0);yield return null;
            CheckBayTarget(id);
            State(right?2:1);yield return null;
            State(0);yield return null;yield return null;
            if(target)target.onClick.RemoveListener(Record);
            if(!right)Assert.True(seen,"Нет нажатия "+id+" в "+point+" цель "+(target?target.name:"перестроена"));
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

        [UnityTest] public IEnumerator WorkshopDeskCameraButtonsAndAnchoredWheel()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterBay();
                var lens=view.GetComponent<Camera>();
                var drawing=view.Workbench.Drawing;
                var root=view.Center.Root.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
                var centre=root.TransformPoint(drawing.Bounds().center);
                float Distance()=>Vector3.Distance(centre,lens.transform.position);
                float start=Distance();
                var orientation=lens.transform.rotation;
                yield return BayClick(mouse,"Камера");
                yield return InterfaceReview("HangarCamera",2);
                foreach(var id in new[]{"Весь аппарат","К детали","Сверху","Сбоку","Спереди","Ближе","Дальше",
                    "Сдвиг влево","Сдвиг вверх","Сдвиг вправо","Сдвиг вниз","Влево","Вправо","Выше","Ниже"})CheckBayTarget(id);
                yield return BayClick(mouse,"Ближе");
                Assert.AreEqual(start*Mathf.Exp(-.17f),Distance(),.02);
                yield return BayClick(mouse,"Дальше");
                Assert.AreEqual(start,Distance(),.02);
                yield return BayClick(mouse,"Сбоку");
                Assert.Greater(Quaternion.Angle(orientation,lens.transform.rotation),65);
                yield return BayClick(mouse,"Сверху");
                Assert.Greater(Quaternion.Angle(orientation,lens.transform.rotation),67);
                yield return BayClick(mouse,"Спереди");
                var front=lens.transform.rotation;
                Tap("Вправо");yield return null;yield return null;
                Assert.AreEqual(15,Quaternion.Angle(front,lens.transform.rotation),.03);
                Tap("Влево");yield return null;
                var pos=lens.transform.position;
                Tap("Сдвиг вверх");yield return null;yield return null;
                Assert.Greater(Vector3.Distance(pos,lens.transform.position),.1f);
                yield return BayClick(mouse,"Весь аппарат");
                Assert.Less(Vector3.Distance(pos,lens.transform.position),.01f);
                yield return BayClick(mouse,"Камера");
                bool raw=InputSystem.settings.scrollDeltaBehavior==InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                    Application.platform==RuntimePlatform.WindowsEditor;
                void Move(Vector2 pixel,int buttons=0,float wheel=0,float dx=0)=>InputSystem.QueueStateEvent(mouse,new MouseState{
                    position=pixel,buttons=(ushort)buttons,delta=Vector2.right*dx,scroll=Vector2.up*(raw?120*wheel:wheel)});
                var bar=BayPoint(BayButton("FolderOpen"));
                Move(bar,0,1);yield return null;
                Move(bar,2);yield return null;
                Vector2 pixel=new(Screen.width*.45f,Screen.height*.54f);
                Move(pixel,2,0,158);yield return null;
                Move(pixel);yield return null;yield return null;
                Assert.Less(Vector3.Distance(pos,lens.transform.position),.01f,"gesture started over the toolbar");
                var focus=lens.ScreenToWorldPoint(new Vector3(pixel.x,pixel.y,Distance()));
                Move(pixel,0,-1);yield return null;
                Move(pixel);yield return null;yield return null;
                var projected=lens.WorldToScreenPoint(focus);
                Assert.Less(Vector2.Distance(pixel,projected),1f,"mouse aim drifted");
                Assert.AreEqual(start*Mathf.Exp(.17f),projected.z,.02);
                Move(pixel,2);yield return null;
                Move(pixel+Vector2.right*80,2,0,80);yield return null;
                Move(pixel+Vector2.right*80);yield return null;yield return null;
                Assert.Greater(Quaternion.Angle(front,lens.transform.rotation),4);
                Assert.AreSame(drawing,view.Workbench.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopDeskCarryTurnCancelAndFreePlacement()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterBay();
                var original=view.Workbench.Drawing;
                CatalogInput().text="Д2";yield return null;
                yield return BayClick(mouse,"Взять D2");
                Assert.IsTrue(FlightLabel("Наведи на стенку бака"));
                CheckBayTarget("Свободно");CheckBayTarget("Поворот");CheckBayTarget("Отмена");
                yield return BayClick(mouse,"Поворот");
                yield return BayClick(mouse,"Поворот Y +");
                yield return InterfaceReview("HangarTurn",3);
                yield return BayClick(mouse,"Сбросить");
                yield return BayClick(mouse,"Готово");
                yield return BayClick(mouse,"Отмена");
                Assert.AreSame(original,view.Workbench.Drawing);
                yield return BayClick(mouse,"Взять D2");
                yield return BayClick(mouse,"Свободно");
                yield return BayClick(mouse,"Поворот");
                yield return BayClick(mouse,"Поворот X +");
                yield return BayClick(mouse,"Готово");
                Vector2 point=new(Screen.width*.39f,Screen.height*.55f);
                void Down(bool value)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)(value?1:0)});
                Down(false);yield return null;yield return null;
                Down(true);yield return null;
                Down(false);yield return null;yield return null;
                Assert.AreEqual(original.parts.Count+1,view.Workbench.Drawing.parts.Count);
                var added=view.Workbench.Active;
                Assert.AreEqual(ModuleKind.Radial,added.kind);
                Assert.Zero(added.parent);
                Assert.Less(Quaternion.Angle(added.rotation,Quaternion.AngleAxis(90,Vector3.right)),.05f);
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(original,view.Workbench.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopDeskBranchActionsAndUndo()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var stage=view.Workbench;
                var before=stage.Drawing;
                yield return BayClick(mouse,"Действия детали");
                yield return InterfaceReview("HangarActions",2);
                CheckBayTarget("Copy");
                yield return BayClick(mouse,"Удалить ветвь");
                Assert.AreSame(before,stage.Drawing);
                yield return BayClick(mouse,"Назад");
                Assert.AreSame(before,stage.Drawing);
                yield return BayClick(mouse,"Удалить ветвь");
                yield return BayClick(mouse,"Удалить");
                Assert.IsEmpty(stage.Drawing.parts);
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(before,stage.Drawing);
                yield return BayClick(mouse,"FolderOpen");
                yield return BayClick(mouse,"Стрела");
                var original=stage.Drawing;
                Assert.Greater(stage.Partners,1);
                yield return BayClick(mouse,"Menu");
                yield return BayClick(mouse,"Удалить всю группу");
                Assert.AreSame(original,stage.Drawing);
                yield return BayClick(mouse,"Удалить");
                Assert.IsFalse(stage.Drawing.parts.Any(p=>p.kind==ModuleKind.Radial));
                Assert.AreEqual(before.parts.Count,stage.Drawing.parts.Count);
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(original,stage.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopDeskReadableSequenceAndMultipleSelection()
        {
            yield return EnterBay();
            // The desktop pointer can move between press and release in the shared Editor.
            // Restrict only this UI action asset during the synthetic multi-step gesture.
            var module=(UnityEngine.InputSystem.UI.InputSystemUIInputModule)EventSystem.current.currentInputModule;
            var actions=module.actionsAsset;
            var previous=actions.devices;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                actions.devices=new InputDevice[]{mouse};
                yield return null;
                var w=view.Workbench;
                var before=w.Drawing;
                yield return BayClick(mouse,"Очередь");
                Assert.IsTrue(FlightLabel("Кабина и автоматика купола"));
                Assert.IsTrue(FlightLabel("Сброс и запуск   ·   авто"));
                Assert.IsTrue(FlightLabel("Зажигание"));
                Assert.IsTrue(FlightLabel("Тяга / вес"));
                yield return BayClick(mouse,"Ступени");
                yield return BayClick(mouse,"Несколько");
                yield return BayClick(mouse,"Действие 5");
                yield return BayClick(mouse,"Действие 6");
                Assert.IsTrue(FlightLabel("Выбрано команд   2"));
                yield return InterfaceReview("HangarMultiple",3);
                yield return BayClick(mouse,"Действие 5");
                Assert.AreEqual(6,w.Selected);
                yield return BayClick(mouse,"Действие 5");
                yield return BayClick(mouse,"Отдельно");
                Assert.AreNotSame(before,w.Drawing);
                var order=new StageSequence(w.Drawing);
                Assert.AreEqual(order.At(5),order.At(6));
                Assert.AreNotEqual(new StageSequence(before).At(6),order.At(6));
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(before,w.Drawing);
                yield return BayClick(mouse,"К сборке");
                yield return BayClick(mouse,"FolderOpen");
                yield return BayClick(mouse,"Спектр");
                CheckBayTarget("Расчёт");
                double energy=w.Drawing.parts.Sum(p=>ScienceSpec.For(p.kind).BatteryJ)/3600;
                Assert.Greater(energy,0);
                Assert.IsTrue(FlightLabel($"{energy:N0} Вт·ч"));
                yield return BayClick(mouse,"Расчёт");
                Assert.IsTrue(FlightLabel("Батареи"));
            }
            finally
            {
                if(actions)actions.devices=previous;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest] public IEnumerator WorkshopDeskPointerGripAndLargeHint()
        {
            // Accessibility review must not write the player's preferences.
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            void Set(string key,object value)=>typeof(AurelisView).GetField(key,flags).SetValue(view,value);
            Set("uiScale",1.1f);Set("bigText",true);Set("compact",false);
            var kit=typeof(AurelisView).GetField("ui",flags).GetValue(view);
            kit.GetType().GetField("Tips",flags).SetValue(kit,true);
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterBay();
                yield return null;
                void Move(Vector2 pixel,ushort buttons=0)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel,buttons=buttons});
                var w=view.Workbench;
                var before=w.Drawing;
                var scroll=BayButton("C1").GetComponentInParent<ScrollRect>();
                var bar=scroll.verticalScrollbar;
                Assert.IsTrue(bar && bar.gameObject.activeInHierarchy);
                var from=BayPoint(bar.handleRect);
                var to=BayPoint(bar)-Vector2.up*((RectTransform)bar.transform).rect.height*bar.GetComponentInParent<Canvas>().scaleFactor*.49f;
                Move(from);yield return null;
                Move(from,1);yield return null;
                Move((to+from)*.5f,1);yield return null;
                Move(to,1);yield return null;
                Move(to);yield return null;yield return null;
                Assert.Less(scroll.verticalNormalizedPosition,.01f);
                CheckBayTarget("L6");
                Assert.AreSame(before,w.Drawing);
                CatalogInput().text="щит";
                yield return null;yield return null;
                Assert.IsFalse(bar.gameObject.activeInHierarchy,"No grip for one result");
                CheckBayTarget("H1");
                Move(BayPoint(BayButton("Камера")));
                yield return new WaitForSecondsRealtime(.6f);
                yield return null;
                var label=Object.FindObjectsByType<Text>().Single(t=>t.text.StartsWith("Правая кнопка — обзор, средняя"));
                var box=(RectTransform)label.transform.parent;
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(box,label.transform);
                Assert.That(bounds.max.y,Is.LessThanOrEqualTo(box.rect.yMax));
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(box.rect.yMin));
                Assert.Less(Vector2.Distance(BayPoint(label),BayPoint(box)),.1f);
                yield return InterfaceReview("HangarLarge",2);
                yield return BayClick(mouse,"Камера");
                Assert.IsFalse(label && label.isActiveAndEnabled);
                CheckBayTarget("Сдвиг вниз");
                yield return BayClick(mouse,"Камера");
                yield return BayClick(mouse,"FolderOpen");
                yield return BayClick(mouse,"Спектр");
                foreach(var key in new[]{"Map","FolderOpen","Save","Расчёт","Ступени","Состав","Камера","В кадр"})
                    CheckBayTarget(key);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif

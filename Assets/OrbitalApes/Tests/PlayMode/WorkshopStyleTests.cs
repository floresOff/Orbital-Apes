#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator WorkshopApprovedArtAppearsInTheRunningScene()
        {
            yield return EnterBay();
            var kit=OaKit.Shared;
            Assert.AreEqual("Panel_Navy",kit.Art(OaTheme.Sheet).name);
            Assert.AreEqual(new Vector4(62,24,24,24),kit.Art(OaTheme.Sheet).border);
            Assert.AreSame(kit.Art("Icons/Camera"),kit.Art("Icons/Flight/Camera"));
            Assert.AreSame(kit.Art("Icons/Box"),kit.Art("Icons/Common/Box"));
            Assert.AreEqual(15,kit.photos.Length);
            Assert.AreEqual(15,kit.photos.Distinct().Count());
            Assert.False(kit.keys.Any(k=>k.StartsWith("Widgets/") || k.StartsWith("Worlds/") || k=="Flight/Horizon"));
            var launch=BayButton("На стартовую А");
            Assert.AreSame(kit.Art("Buttons/Launch_Normal"),launch.image.sprite);
            Assert.AreEqual(Image.Type.Sliced,launch.image.type);
            Assert.AreEqual(Selectable.Transition.SpriteSwap,launch.transition);
            Assert.AreSame(kit.Art("Buttons/Launch_Pressed"),launch.spriteState.pressedSprite);
            Assert.AreSame(kit.Art("Buttons/Launch_Hover"),launch.spriteState.highlightedSprite);
            Assert.AreSame(kit.Art("Buttons/Launch_Disabled"),launch.spriteState.disabledSprite);
            var mark=kit.Art("Brand/OrbitalApes");
            Assert.AreEqual("Monogram03",mark.name);
            Assert.AreEqual(mark.rect.width,mark.rect.height);
            Assert.Greater(mark.texture.mipmapCount,1);
            var symbols=Object.FindObjectsByType<Image>().Where(im=>im.sprite==mark).ToArray();
            Assert.IsNotEmpty(symbols);
            foreach(var im in symbols)
            {
                Assert.True(im.preserveAspect);
                Assert.False(im.raycastTarget);
                Assert.AreEqual(Color.white,im.color);
                Assert.AreEqual(im.rectTransform.rect.width,im.rectTransform.rect.height,.01f);
            }
            foreach(string id in new[]{"На стартовую А","Характеристики","Крепление","Камера","В кадр","Ступени"})
                CheckBayTarget(id);
        }

        [UnityTest] public IEnumerator WorkshopSymbolsIdentifyPhysicalPartsAndTheirStageActions()
        {
            yield return EnterBay();
            var kit=OaKit.Shared;
            Sprite Art(string key)=>kit.Art("Icons/"+key);
            foreach(ModuleKind kind in System.Enum.GetValues(typeof(ModuleKind)))
            {
                var icon=Art(OaSymbols.Part(kind));
                Assert.True(icon,kind.ToString());
                Assert.AreNotSame(Art("Umbrella"),icon,kind.ToString());
                Assert.True(Art(OaSymbols.Action(kind)));
            }
            Assert.AreEqual("Fairing",OaSymbols.Part(ModuleKind.Fairing));
            Assert.AreEqual("FairingJettison",OaSymbols.Action(ModuleKind.Fairing));
            Assert.AreEqual("Decouple",OaSymbols.Action(ModuleKind.Decoupler));
            Assert.AreEqual("RadialDecoupler",OaSymbols.Action(ModuleKind.Radial));
            Assert.AreEqual("Engine",OaSymbols.Action(ModuleKind.MotorS));
            Assert.AreEqual("Pressure",OaSymbols.Part(ModuleKind.Barometer));
            Assert.AreEqual("Gravimeter",OaSymbols.Part(ModuleKind.Gravimeter));
            Assert.AreEqual("Spectrometer",OaSymbols.Part(ModuleKind.Spectrograph));
            Assert.AreEqual("HeatShield",OaSymbols.Part(ModuleKind.Shield));
            var drawing=view.Workbench.Drawing;
            var order=new StageSequence(drawing);
            var chute=drawing.parts.First(p=>p.kind==ModuleKind.Chute);
            var step=order.At(chute.id);
            Assert.AreEqual("Parachute",OaSymbols.Step(order[step]));
            Assert.AreEqual("Parachute",OaSymbols.Step(order[step].Reverse().ToArray()));
            Assert.False(Object.FindObjectsByType<Image>().Any(im=>im.sprite==Art("Umbrella")));
            Tap("Настроить ступень "+order.Number(step));yield return null;
            var panel=GameObject.Find("Команды ступени").GetComponent<RectTransform>();
            bool Visible(string key)=>panel.GetComponentsInChildren<Image>().Any(im=>im.sprite==Art(key));
            Assert.True(Visible("Parachute"));
            Assert.False(Visible("PinOff"));
            Assert.True(Visible("Pin"));
            UseTool(panel,"Закрепить");
            Assert.True(Visible("PinOff"));
            Assert.False(Visible("Pin"));
            UseTool(panel,"Закрепить");
            Assert.True(Visible("Pin"));
            Assert.AreSame(drawing,view.Workbench.Drawing);
        }

        [UnityTest] public IEnumerator WorkshopSizeTagCombinesWithSearchAndPreservesThePlan()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                yield return BayClick(mouse,"Flame");
                int pages=view.PageBuilds;
                yield return BayClick(mouse,"Размер E9");
                Assert.False(GameObject.Find("Взять E46"));
                CheckBayTarget("Сравнить E9");
                yield return BayClick(mouse,"Размер E9");
                CheckBayTarget("Сравнить E46");
                Assert.AreEqual(pages,view.PageBuilds);
                yield return BayClick(mouse,"Фильтр размеров");
                yield return BayClick(mouse,"Класс M");
                CheckBayTarget("Взять E46");
                Assert.False(GameObject.Find("Взять E9"));
                var field=CatalogInput();
                field.text="бак";yield return null;
                CheckBayTarget("Взять T16");
                Assert.False(GameObject.Find("Взять T4"));
                yield return BayClick(mouse,"Класс S");
                CheckBayTarget("Взять T4");
                yield return BayClick(mouse,"Класс XS");
                CheckBayTarget("Показать все детали");
                yield return BayClick(mouse,"Показать все детали");
                CheckBayTarget("Взять C1");
                Assert.AreEqual("",field.text);
                Assert.AreSame(before,view.Workbench.Drawing);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopGearMovesTheWholeStepAndRejectsAnOldPanel()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var before=view.Workbench.Drawing;
                var seq=new StageSequence(before);
                var items=seq[1].Select(a=>a.id).ToArray();
                Assert.Greater(items.Length,1);
                string id="Настроить ступень "+seq.Number(1);
                yield return BayClick(mouse,id);
                var panel=GameObject.Find("Команды ступени").GetComponent<RectTransform>();
                InsideScreen(panel);
                var stale=ClickTarget(panel,"Ниже").onClick;
                yield return BayClick(mouse,"Выше");
                var after=view.Workbench.Drawing;
                Assert.AreNotSame(before,after);
                CollectionAssert.AreEquivalent(items,new StageSequence(after)[2].Select(a=>a.id).ToArray());
                Assert.False(GameObject.Find("Команды ступени"));
                stale.Invoke();
                Assert.AreSame(after,view.Workbench.Drawing);
                yield return BayClick(mouse,"Undo2");
                Assert.AreSame(before,view.Workbench.Drawing);
                yield return BayClick(mouse,id);
                yield return BayClick(mouse,"Все ступени");
                CheckBayTarget("Проверить по шагам");
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopTopmostToolOwnsClicksOverTheDock()
        {
            yield return EnterBay();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                CatalogInput().text="Д2";yield return null;
                yield return BayClick(mouse,"Взять D2");
                yield return BayClick(mouse,"Поворот");
                foreach(string key in new[]{"Поворот Z +","Сбросить","Готово","Отмена","Поворот"})CheckBayTarget(key);
                var turn=GameObject.Find("Ориентация детали").GetComponent<RectTransform>();
                var reset=BayButton("Сбросить");
                var shift=BayPoint(BayButton("Свободно"))-BayPoint(reset);
                yield return PointerDrag(mouse,BayPoint(ClickTarget(turn,"Перенести")),shift);
                Assert.Less(Vector2.Distance(BayPoint(BayButton("Свободно")),BayPoint(reset)),3);
                CheckBayTarget("Сбросить");
                yield return BayClick(mouse,"Сбросить");
                Assert.True(BayButton("Свободно"));
                yield return BayClick(mouse,"Готово");
                CheckBayTarget("Свободно");
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator WorkshopDestinationsPreserveTheDrawingAndTime()
        {
            yield return EnterBay();
            var before=view.Workbench.Drawing;
            var speed=view.Clock.Rate;
            Tap("Переходы по центру    Tab");yield return null;
            Assert.True(view.Clock.Paused);
            foreach(string id in new[]{"Цех сборки","Карта орбит","Ступени","Сборки","Вернуться в цех"})
                CheckBayTarget(id);
            Tap("Сборки");yield return null;
            CheckBayTarget("Малый блок");
            Tap("Детали");yield return null;
            CheckBayTarget("Взять C1");
            Assert.AreSame(before,view.Workbench.Drawing);
            Assert.AreEqual(speed,view.Clock.Rate);
        }
    }
}
#endif

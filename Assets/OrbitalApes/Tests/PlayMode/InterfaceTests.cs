#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed class InterfaceTests
    {
        [TestCase(1280,720)]
        [TestCase(1920,1080)]
        [TestCase(2560,1440)]
        [TestCase(3840,2160)]
        [TestCase(1440,900)]
        [TestCase(1680,720)]
        public void DocksAndSidebarsFit(int w,int h)
        {
            foreach(float scale in new[]{.8f,1f,1.1f})
            {
                float unit=OaTheme.Scale(w,h,scale);
                Assert.Greater(w/unit/2-327,446);
                Assert.Greater(h/unit-106,111+OaTheme.TreeHeight(h/unit));
                Assert.Greater((OaTheme.TreeHeight(h/unit)-97)/15,42);
                Assert.Greater(h/unit,(h/unit-1080)*.5f+1054+OaTheme.FooterOffset(h/unit));
                Assert.Greater(h/unit-244,468);
                Assert.Greater(h/unit,962);
            }
        }

        [Test] public void ArtworkAndType()
        {
            var kit=OaKit.Shared;
            Assert.NotNull(kit);
            Assert.AreEqual(15,kit.photos.Select(t=>t.name).Distinct().Count());
            Assert.AreEqual(kit.keys.Length,kit.keys.Distinct().Count());
            Assert.IsFalse(kit.keys.Any(s=>s.StartsWith("Bodies/")));
            foreach(string k in kit.keys) Assert.IsNotNull(kit.Art(k),k);
            var shadow=kit.Art("Icons/"+OaSymbols.Eclipse);
            Assert.AreEqual("Eclipse",shadow.name);
            Assert.AreNotSame(kit.Art("Icons/Sun"),shadow);
            foreach(int weight in new[]{500,600,700,900})
            {
                var face=kit.Face(weight);
                string chars=weight==900?"ORBITAL APES":"АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABC0123456789°×²%";
                foreach(char ch in chars) Assert.True(face.HasCharacter(ch),weight+" "+ch);
            }
        }

        static Button Find(string name)=>Object.FindObjectsByType<Button>().Single(b=>b.name==name);
        static void Tap(string name)
        {
            var b=Find(name);
            Assert.True(b.IsInteractable(),name);
            b.onClick.Invoke();
        }

        [UnityTest] public IEnumerator MenuSettingsCatalogueAndRealLaunch()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var view=Object.FindAnyObjectByType<AurelisView>();
            view.MainMenu();
            yield return null;
            Assert.True(view.AtMenu);
            Tap("Настройки");yield return null;
            Tap("Интерфейс");yield return null;
            Assert.NotNull(Object.FindAnyObjectByType<Slider>());
            Tap("Готово");yield return null;
            Assert.True(view.AtMenu);
            Tap("Новая программа");yield return null;
            Tap("Открыть карту");yield return null;
            Assert.True(view.IsMap);
            Tap("ListTree");yield return null;
            Assert.AreEqual(15,Object.FindObjectsByType<RawImage>().Count(t=>t.texture && OaKit.Shared.photos.Contains(t.texture)));
            Tap("selena");yield return null;
            Assert.AreEqual(view.Catalogue.Index("selena"),view.Selected);
            Tap("ListTree");yield return null;
            Tap("elyria");yield return null;
            Assert.AreEqual(view.Catalogue.Index("elyria"),view.Selected);
            Tap("Pause");yield return null;
            Assert.True(view.Clock.Paused);
            view.RunLaunch();yield return null;
            Assert.True(view.LaunchLab);
            Assert.NotNull(GameObject.Find("Horizon"));
            int initial=view.PageBuilds;
            Tap("Velocity");yield return null;
            Assert.AreEqual(initial,view.PageBuilds);
            Tap("Map");yield return null;
            Assert.True(view.IsMap);
            Tap("К ракете    M");yield return null;
            Assert.False(view.IsMap);
            view.EndTrial();
        }
    }
}
#endif

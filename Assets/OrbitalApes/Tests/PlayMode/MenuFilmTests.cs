#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.Video;

namespace OrbitalApes.PlayTests
{
    public sealed partial class MenuFilmTests
    {
        const string Motion="OA.UI.motion",Comfort="OA.FlightFeel.1";
        bool hadMotion,hadComfort;
        int previous;
        string original;

        [SetUp] public void SavePreferences()
        {
            hadMotion=PlayerPrefs.HasKey(Motion);
            hadComfort=PlayerPrefs.HasKey(Comfort);
            previous=PlayerPrefs.GetInt(Motion);
            original=PlayerPrefs.GetString(Comfort);
        }

        [TearDown] public void Restore()
        {
            if(hadMotion)PlayerPrefs.SetInt(Motion,previous);else PlayerPrefs.DeleteKey(Motion);
            if(hadComfort)PlayerPrefs.SetString(Comfort,original);else PlayerPrefs.DeleteKey(Comfort);
            PlayerPrefs.Save();
        }

        static RawImage Background()=>Object.FindObjectsByType<RawImage>().Single(t=>t.name=="Аурелис");
        static VideoPlayer[] Players()=>Object.FindObjectsByType<VideoPlayer>().Where(p=>p.name=="Селена • заставка").ToArray();
        static IEnumerator Open(bool motion,bool reduced)
        {
            PlayerPrefs.SetInt(Motion,motion?1:0);
            PlayerPrefs.SetString(Comfort,reduced?"{\"Reduced\":true}":"{\"Reduced\":false}");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Object.FindAnyObjectByType<AurelisView>().MainMenu();
            yield return null;
        }

        [UnityTest] public IEnumerator ReducedMotionAndStillHaveNoDecoder()
        {
            foreach(bool reduce in new[]{true,false})
            {
                yield return Open(reduce,reduce);
                var panel=Background();
                Assert.IsFalse(panel.raycastTarget);
                Assert.False(Object.FindAnyObjectByType<AurelisView>().Parade.Mounted);
                Assert.IsNull(GameObject.Find("Камера • попутчики"));
                Assert.IsEmpty(Players());
                Assert.NotNull(panel.texture);
                Assert.AreEqual("SelenaGate",panel.texture.name);
                Assert.AreEqual(1920,panel.texture.width);
                Assert.AreEqual(1080,panel.texture.height);
            }
        }

        [UnityTest] public IEnumerator SettingsRetainOneMovieAndFlightReleasesIt()
        {
            if(Application.isBatchMode)Assert.Ignore("Interactive Game View required");
            yield return Open(true,false);
            var view=Object.FindAnyObjectByType<AurelisView>();
            Assert.IsTrue(view.AtMenu);
            var instant=view.Clock.Now;
            float setup=Time.realtimeSinceStartup+4;
            while(Players().Length==0 && Time.realtimeSinceStartup<setup)yield return null;
            var film=Players().Single();
            Assert.IsTrue(film.isLooping);
            Assert.AreEqual(VideoAudioOutputMode.None,film.audioOutputMode);
            Assert.AreEqual(VideoTimeUpdateMode.UnscaledGameTime,film.timeUpdateMode);
            Assert.IsTrue(File.Exists(Path.Combine(Application.streamingAssetsPath,"SelenaDrift.webm")));
            float limit=Time.realtimeSinceStartup+15;
            while((film.frame<1 || !film.texture || Background().texture!=film.texture) &&
                  Time.realtimeSinceStartup<limit)yield return null;
            Assert.IsTrue(film.isPlaying);
            Assert.AreSame(film.texture,Background().texture);
            Assert.AreEqual(1920,film.texture.width);
            Assert.AreEqual(1080,film.texture.height);
            Assert.AreEqual(24,film.frameRate,.01);
            Assert.AreEqual(16,film.length,.06);
            Assert.AreEqual(0,film.audioTrackCount);
            view.SettingsMenu();yield return null;
            Assert.AreSame(film,Players().Single());
            Assert.AreSame(film.texture,Background().texture);
            view.MainMenu();yield return null;
            Assert.AreSame(film,Players().Single());
            Assert.IsTrue(view.Clock.Paused);
            Assert.AreEqual(instant,view.Clock.Now);
            view.PlayWorld();yield return null;yield return null;
            Assert.IsEmpty(Players());
            Assert.IsTrue(film==null);
        }
    }
}
#endif

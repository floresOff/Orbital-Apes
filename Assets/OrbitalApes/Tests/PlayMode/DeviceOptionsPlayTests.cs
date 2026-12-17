#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator QuietProfilePreservesSessionAndExternalLimit()
        {
            string key=DeviceOptions.Key;
            string initial=PlayerPrefs.HasKey(key)?PlayerPrefs.GetString(key):null;
            int ceiling=Application.targetFrameRate;
            float volume=AudioListener.volume;
            bool silence=AudioListener.pause;
            var terrain=view.GroundQuality;
            var weather=view.Weather;
            bool original=view.QuietRendering;
            var centre=view.Center;
            try
            {
                view.MainMenu();yield return null;
                Tap("Настройки");yield return null;
                if(!original){Tap("Тихий режим");yield return null;}
                yield return InterfaceReview("Quiet");
                Assert.True(view.QuietRendering);
                Assert.AreEqual(SpaceQuality.Performance,view.GroundQuality);
                Assert.Zero((int)(view.Weather&WeatherLayers.Clouds));
                Assert.LessOrEqual(Application.targetFrameRate,20);
                if(ceiling>0)Assert.LessOrEqual(Application.targetFrameRate,ceiling);
                Assert.AreEqual(0,QualitySettings.vSyncCount);
                var fps=UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>();
                var limit=System.Array.Find(fps,b=>b.name.StartsWith("Частота кадров"));
                Assert.NotNull(limit);
                Assert.False(limit.name.EndsWith("Без лимита"));
                Tap(limit.name);yield return null;
                Tap("30 FPS");yield return null;
                Assert.AreEqual(30,DeviceOptions.Decode(PlayerPrefs.GetString(key),null).limit);
                Assert.LessOrEqual(Application.targetFrameRate,20);
                Tap("Качество и эффекты");yield return null;
                Tap("Назад к графике");yield return null;
                Tap("Звук");yield return null;
                Tap("Без звука");yield return null;
                var copy=DeviceOptions.Decode(PlayerPrefs.GetString(key),null);
                Assert.IsNotNull(copy);
                Assert.True(copy.quiet);
                if(copy.muted)Assert.AreEqual(0,AudioListener.volume);
                Assert.AreEqual(silence,AudioListener.pause);
                Tap("Без звука");yield return null;
                Assert.AreEqual(volume,AudioListener.volume);
                Tap("Графика");yield return null;
                int was=DeviceOptions.Decode(initial,new DeviceOptions()).limit;
                Tap("Частота кадров    /    30 FPS");yield return null;
                Tap(was==0?"Без лимита":was+" FPS");yield return null;
                if(!original){Tap("Тихий режим");yield return null;}
                Tap("Готово");yield return null;
                Assert.True(view.AtMenu);
                Tap("Continue");yield return null;
                Assert.AreSame(centre,view.Center);
                Assert.AreEqual(terrain,view.GroundQuality);
                Assert.AreEqual(weather,view.Weather);
                Assert.AreEqual(ceiling,Application.targetFrameRate);
                Assert.AreEqual(silence,AudioListener.pause);
            }
            finally
            {
                UnityEditor.SessionState.EraseBool("OrbitalApes.CaptureInterface");
                if(initial==null)PlayerPrefs.DeleteKey(key);else PlayerPrefs.SetString(key,initial);
                PlayerPrefs.Save();
            }
        }
    }
}
#endif

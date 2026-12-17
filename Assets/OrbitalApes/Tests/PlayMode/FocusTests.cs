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
        // Explicit editor review only. Normal test runs do not capture or write frames.
        static IEnumerator InterfaceReview(string page)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            var labels=Object.FindObjectsByType<Text>().Count(t=>!string.IsNullOrEmpty(t.text));
            var buttons=Object.FindObjectsByType<Button>().Count(b=>b.IsInteractable());
            Debug.Log($"OA interface {page}: {labels} labels, {buttons} controls");
            if(!SessionState.GetBool("OrbitalApes.CaptureInterface",false))yield break;
            const string dir="Build/SCUI";
            Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(dir,"Focus"+page+".png")));
            yield return null;
            yield return null;
        }

        [UnityTest] public IEnumerator FocusAcrossVenetsMapAssemblyFlightAndScience()
        {
            bool Has(string label)=>Object.FindObjectsByType<Text>().Any(t=>t.text==label);
            int Count()=>Object.FindObjectsByType<Text>().Count(t=>!string.IsNullOrEmpty(t.text));
            try
            {
                view.ReviewArchive(new ResearchArchive());
                view.FocusInterface=true;
                view.Overview();
                yield return InterfaceReview("Port");
                Assert.False(Has("Нет активных полётов"));
                Tap("Здания");yield return null;
                Assert.True(Has("Центр управления"));
                Tap("Здания");yield return null;

                view.PortMap();yield return null;
                view.SelectBody(view.Catalogue.Index("elyria"));
                view.ShowInfo();
                yield return InterfaceReview("Map");
                Assert.True(Has("До родителя"));
                int small=Count();
                Tap("Подробнее");yield return null;
                Assert.True(Has("Гравитация"));
                Assert.Greater(Count(),small);
                Tap("Orbit");yield return null;
                Assert.True(Has("Эксцентриситет"));
                view.ClosePopups();
                view.ReturnToPort();yield return null;

                view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Спектр");
                yield return InterfaceReview("Bay");
                var sketch=view.Workbench.Drawing.Encode();
                small=Count();
                view.FocusInterface=false;
                yield return InterfaceReview("BayFull");
                Assert.Greater(Count(),small);
                Assert.AreEqual(sketch,view.Workbench.Drawing.Encode());
                view.FocusInterface=true;yield return null;
                Tap("Ступени");yield return null;
                Assert.True(Has("Без пустых"));
                Tap("К сборке");yield return null;
                Assert.AreEqual(sketch,view.Workbench.Drawing.Encode());

                Tap("На стартовую А");yield return null;
                view.Clock.SetRate(0);
                yield return InterfaceReview("Pad");
                Assert.True(Has("Над землёй"));
                Assert.False(Has("Апоцентр"));
                Assert.NotNull(GameObject.Find("Horizon"));
                var flight=view.ContactFlight;
                int next=flight.NextEvent;
                small=Count();
                Tap("Приборы");
                yield return InterfaceReview("PadFull");
                Assert.True(Has("Апоцентр"));
                Assert.AreEqual(next,flight.NextEvent);
                Assert.AreSame(flight,view.ContactFlight);
                Assert.Greater(Count(),small+8);
                view.FocusInterface=true;yield return null;
                Tap("Наука    N");
                yield return InterfaceReview("Lab");
                Assert.True(view.ScienceOpen);
                Assert.IsNull(GameObject.Find("Динамика"));
                Tap("Снять показания");yield return null;
                Assert.AreEqual(1,view.Payload.Records.Count);
                Assert.IsNotNull(GameObject.Find("Динамика"));
                Tap("X");yield return null;
                Assert.True(Has("Приборы"));
                Assert.False(Has("Апоцентр"));
                Assert.AreSame(flight,view.ContactFlight);
                Assert.AreEqual(next,flight.NextEvent);
            }
            finally{SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }
    }
}
#endif

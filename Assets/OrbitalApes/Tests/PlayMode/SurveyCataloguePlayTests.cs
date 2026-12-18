#if UNITY_EDITOR
using System.Collections;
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
        [UnityTest] public IEnumerator CatalogueSurveyAllWorldsAndNoTrialCredit()
        {
            try
            {
                var a=new ResearchArchive();
                view.ReviewArchive(a);
                view.FocusInterface=true;
                view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();yield return null;
                var epoch=view.Snapshot.Instant;
                Tap("Съёмка");yield return null;
                Tap("Выбрать мир");yield return InterfaceReview("SurveyWorlds");
                var names=Object.FindObjectsByType<Button>().Where(b=>b.name.StartsWith("Мир ")).Select(b=>b.name).ToArray();
                Assert.AreEqual(14,names.Distinct().Count());
                Tap("Мир rubis");yield return null;
                Tap("Пробный виток");
                for(int i=0;i<17;i++)yield return null;
                Assert.True(view.PreviewingSurvey);
                Assert.Greater(view.PreviewSamples,30);
                Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("Высота замеров")));
                yield return InterfaceReview("SurveyPass");
                Tap("К реальным данным");yield return null;
                Assert.False(view.PreviewingSurvey);
                Tap("Выбрать мир");yield return null;
                Tap("Мир selena");yield return null;
                Tap("Гравитация");yield return null;
                Tap("Высота поверхности");yield return null;
                Assert.False(Object.FindObjectsByType<Button>().Single(b=>b.name=="Пробный виток").IsInteractable());
                Tap("ArrowLeft");yield return null;
                Assert.False(view.ScienceOpen);
                Assert.IsEmpty(a.Items);
                Assert.Zero(a.Points);
                Assert.AreEqual(epoch,view.Snapshot.Instant);
            }
            finally {SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }
    }
}
#endif

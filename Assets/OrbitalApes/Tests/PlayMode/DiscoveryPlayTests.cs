#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator DiscoveryFromLiveProbeToPlan()
        {
            yield return ResearchSetup();
            var lab=view.Payload;
            Assert.True(lab.Capture(ModuleKind.Densimeter));
            Assert.AreEqual(1,lab.QueueAll());
            for(int i=0;i<8;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.ContactFlight.State.Instant.Total+.25m));
                yield return null;
            }
            Assert.AreEqual(1,lab.Archive.Items.Count);
            Tap("Открытия");yield return null;
            Tap("Физика");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Воздух по высоте"));
            Tap("Выбрать программу");yield return null;
            Assert.AreEqual(Inquiry.Density,view.Research.Graph.Active.Kind);
            Tap("Перейти к анализу");yield return null;
            Tap("Провести анализ    +3 науки");yield return null;
            Assert.AreEqual(NodeKind.Hypothesis,view.Research.Graph.Active.State);
            Tap("К исследованию    /    Воздух по высоте");yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>().Any(t=>t.text=="Карта знаний"));
            Assert.AreEqual(0,view.Research.Graph.Reviewed);
        }

        [UnityTest] public IEnumerator DiscoveryCompassHasIsolatedRetainedMagnetometer()
        {
            view.ReviewArchive(new ResearchArchive());
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Компас");yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            Tap("Расчёт");yield return null;
            Tap("К чертежу");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            var lab=view.Payload;
            Assert.NotNull(lab);
            Assert.GreaterOrEqual(lab.MagneticClearance,1);
            Assert.False(lab.Capture(ModuleKind.Sampler));
            Assert.True(lab.Capture(ModuleKind.Magnetometer),lab.Message);
            var shot=lab.Records.Last().data;
            Assert.Greater(shot.value,0);
            Assert.True(Experiment.Valid(shot));
            Assert.True(lab.Archive.Receive(shot,false));
            Assert.True(lab.Archive.Study(shot.id));
            Assert.AreEqual(0,lab.Archive.Graph.Programs.Single().Source.Coverage);
        }

        [UnityTest] public IEnumerator DiscoveryReturnsToSameFlightHudWithoutDuplicateControls()
        {
            yield return ResearchSetup();
            Tap("X");yield return null;yield return null;
            Button Control()=>Object.FindObjectsByType<Button>().Single(b=>b.name=="Наука    N");
            var first=Control();
            for(int i=0;i<3;i++)
            {
                Tap("Наука    N");yield return null;
                Tap("Открытия");yield return null;
                Assert.IsFalse(first.gameObject.activeInHierarchy);
                var count=view.PageBuilds;
                Tap("X");yield return null;yield return null;
                Assert.AreEqual(first,Control());
                Assert.AreEqual(count,view.PageBuilds);
                Assert.False(view.ScienceOpen);
            }
        }

        [UnityTest] public IEnumerator DiscoveryPairsStartTogetherAndResumeAfterSave()
        {
            yield return ResearchSetup();
            var lab=view.Payload;
            Assert.True(lab.Series(ModuleKind.Gravimeter,60));
            Assert.True(lab.Series(ModuleKind.ImpactProbe,19));
            Tap("Прибор T1");yield return null;
            Tap("Связать D3 и T1");yield return null;
            int seconds=lab.Interval(ModuleKind.Pyrometer);
            Assert.Greater(seconds,0);
            Assert.AreEqual(seconds,lab.Interval(ModuleKind.ImpactProbe));
            Assert.AreEqual(60,lab.Interval(ModuleKind.Gravimeter));
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;
            Assert.AreEqual(seconds,view.Payload.Interval(ModuleKind.Pyrometer));
            Assert.AreEqual(seconds,view.Payload.Interval(ModuleKind.ImpactProbe));
        }
    }
}
#endif

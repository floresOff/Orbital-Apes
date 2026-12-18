#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator OpticalBaySatelliteToFreeFlight()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return InterfaceReview("OpticsFiles");
            Tap("Меридиан");yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            Assert.AreEqual(4,view.Workbench.Drawing.parts.Select(p=>p.kind).Where(OpticalTrain.Fits).Distinct().Count());
            view.FrameVehicle(true);
            yield return InterfaceReview("OpticsBay",3);
            Tap("FolderOpen");yield return null;Tap("Обсерватория");yield return null;
            var plan=view.BuildPlan;
            Assert.NotNull(plan,view.BuildIssue);
            Assert.IsFalse(plan.Crewed);
            Assert.True(plan.SatelliteBus);
            Assert.IsTrue(plan.Stages.Last().Passive);
            Assert.IsFalse(view.Workbench.Drawing.parts.Any(p=>p.Spec.Returns));
            yield return InterfaceReview("SatelliteBay",2);
            view.FrameVehicle(true);
            yield return InterfaceReview("SatOptics",2);
            Tap("На стартовую А");yield return null;yield return null;
            Assert.True(view.LaunchLab);
            Assert.NotNull(view.Payload);
            Assert.NotNull(view.Payload.Bus.First(K.Observatory));
            Assert.AreEqual(K.FlightComputer,view.Payload.Memory);
            Assert.False(Object.FindObjectsByType<Button>().Any(b=>b.name.StartsWith("Отделить кабину")));
            var epoch=view.Snapshot.Instant.Total;
            Tap("Автостарт");view.Clock.SetRate(0);
            for(int i=1;i<=21;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(epoch+i*.2m));
                yield return null;
            }
            Assert.True(view.ContactFlight.Motor.Released);
            view.TriggerStage();yield return null;
            Assert.AreEqual(1,view.ContactFlight.StageIndex);
            view.TriggerStage();yield return null;
            Assert.True(view.ContactFlight.IsSatellite);
            Assert.Zero(view.ContactFlight.Thrust);
            var expected=view.ContactFlight.State.Kilograms;
            var saved=view.CaptureFlight();
            Assert.True(view.RestoreFlight(saved));
            yield return null;
            Assert.AreEqual(expected,view.ContactFlight.State.Kilograms,.0001);
            Assert.True(view.ContactFlight.IsSatellite);
            Assert.NotNull(view.Payload.Bus.First(K.FlightComputer));
            Assert.NotNull(view.Payload.Bus.First(K.Observatory));
            Assert.Zero(view.ContactFlight.Thrust);
            yield return InterfaceReview("SatelliteFlight");
        }
    }
}
#endif

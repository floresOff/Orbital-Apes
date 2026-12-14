#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class AirLabTests
    {
        AurelisView view;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
        }

        [UnityTest] public IEnumerator AirKnotRestoresHeatSpinAndFraction()
        {
            view.RunAir(AirTrial.Shields);
            view.Clock.SetRate(0);
            for(int i=1;i<=86;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(i*.5m+.007m));
                yield return null;
            }
            var hot=view.ContactFlight.AirState;
            Assert.Greater(hot.Heat.Surface,300);
            Assert.Greater(hot.Heat.Surface,view.AirProbe(1).AirState.Heat.Surface);
            string save=view.CaptureFlight();
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(90000,0,500));
            view.Clock.Seek(SimulationInstant.FromSeconds(43.107m));
            yield return null;
            var expected=view.ContactFlight.AirState;
            Assert.True(view.RestoreFlight(save));
            yield return null;
            Assert.AreEqual(hot.Heat.Surface,view.ContactFlight.AirState.Heat.Surface);
            view.Clock.Seek(SimulationInstant.FromSeconds(43.107m));
            yield return null;
            var actual=view.ContactFlight.AirState;
            Assert.AreEqual(expected.Position,actual.Position);
            Assert.AreEqual(expected.Spin,actual.Spin);
            Assert.AreEqual(expected.Heat.Core,actual.Heat.Core);
            Assert.False(view.RestoreFlight(save.Replace("\"airVersion\":1","\"airVersion\":7")));
            view.EndTrial();
        }

        [UnityTest] public IEnumerator ContactWarpAndLegacyLabs()
        {
            view.RunAir(AirTrial.Rotation);
            view.Clock.SetRate(0);
            for(int i=1;i<=25;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(i*.08m));
                yield return null;
            }
            Assert.AreEqual(2,view.ProbeElapsed,1e-6);
            Assert.Less(math.abs(view.ContactFlight.Clearance),.2);
            Assert.Less(view.ContactFlight.Loads.Speed,1);
            Assert.Greater(view.AirProbe(1).Loads.Speed,50);
            view.Clock.SetRate(1000000);
            yield return null;
            Assert.True(view.Clock.Paused);
            Assert.AreEqual(2,view.ProbeElapsed,1e-6);
            view.RunLanding(LandingTest.Drop);
            view.Clock.SetRate(0);
            yield return null;
            Assert.False(view.AirLab);
            Assert.Null(view.ContactFlight.Aircraft);
            view.RunTrial(Trial.Circle);
            view.Clock.SetRate(0);
            yield return null;
            Assert.False(view.GroundTrial);
            Assert.False(view.AirLab);
            view.EndTrial();
        }
    }
}
#endif

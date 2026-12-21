#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class RecoveryPlayTests
    {
        AurelisView view;
        ProbeFlight Ship=>view.ContactFlight;

        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.PlayWorld();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            view.RunLaunch();
            view.AutoLaunch();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
        }

        IEnumerator Seek(decimal goal)
        {
            for(int i=0;i<2000 && view.Snapshot.Instant.Total<goal;i++)
            {
                var old=view.Snapshot.Instant.Total;
                decimal dt=Ship.Mode==PhysicsMode.Rails?500m:System.Math.Min(4m,.29m*Ship.LaunchLimit);
                view.Clock.Seek(SimulationInstant.FromSeconds(System.Math.Min(goal,old+dt)));
                yield return null;
                Assert.False(Ship.SurfaceBlocked);
                Assert.Greater(view.Snapshot.Instant.Total,old);
                Assert.True(math.all(math.isfinite(Ship.Working.Velocity)));
            }
            Assert.AreEqual(goal,view.Snapshot.Instant.Total);
        }

        void RoundTrip()
        {
            var before=Ship;
            Assert.True(view.RestoreFlight(view.CaptureFlight()),"checkpoint "+before.Elapsed);
            Assert.LessOrEqual(math.distance(before.Working.Position,Ship.Working.Position),before.Recovery.Feet>0?.001:0);
            Assert.LessOrEqual(math.distance(before.Working.Velocity,Ship.Working.Velocity),before.Recovery.Feet>0?.001:0);
            Assert.AreEqual(before.Recovery.Phase,Ship.Recovery.Phase);
            Assert.AreEqual(before.Recovery.Main.Fill,Ship.Recovery.Main.Fill,1e-10);
            Assert.AreEqual(before.Recovery.Shield,Ship.Recovery.Shield,1e-10);
            Assert.AreEqual(before.State.Kilograms,Ship.State.Kilograms,1e-8);
        }

        [Test] public void ReturnLightEnvelope()
        {
            float Light(float sun,double height) => AurelisView.RecoveryLightWeight(sun,height);
            Assert.AreEqual(0,Light(.06f,10));
            Assert.AreEqual(1,Light(-.9f,10));
            Assert.AreEqual(0,Light(-.9f,18600));
            Assert.AreEqual(.5f,Light(-.9f,12500),1e-5f);
            for(int i=0;i<100;i++)
            {
                float s=-.2f+.0025f*i;
                Assert.That(Light(s,0)-Light(s+.0025f,0),Is.InRange(-1e-6f,.02f));
            }
        }

        IEnumerator StartReturn(int wait)
        {
            yield return Seek(330);
            Assert.True(Ship.CanDrift);
            RoundTrip();
            Assert.True(Ship.Switch(PhysicsMode.Rails,view.Snapshot));
            yield return Seek(330+wait);
            Assert.True(Ship.BeginReturn(view.Snapshot));
            yield return Seek(368+wait);
            Assert.AreEqual("OA-C1",Ship.State.Id);
            RoundTrip();
            view.CentreTrial();
            yield return null;
            Assert.True(view.IsMap);
            view.WatchProbe();
            yield return null;
            yield return Seek(1280+wait);
            Assert.AreEqual(PhysicsMode.Active,Ship.Mode);
            Assert.Greater(Ship.Recovery.LostHeat,0);
            RoundTrip();
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(50000,5000,10000));
            yield return Seek(1690+wait);
            Assert.AreEqual(Fabric.Open,Ship.Recovery.Main.Stage);
            yield return null;
            var canopy=GameObject.Find("OA-C1 / 6");
            Assert.IsNotNull(canopy);
            var mesh=canopy.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.vertexCount,6000);
            Assert.That(mesh.GetIndexCount(0)/3,Is.InRange(5000u,7000u));
            if(wait==240 && !Application.isBatchMode)
            {
                Assert.True(view.ReturnLampActive);
                // Update places the rig, beginCameraRendering then queues the pass.
                // Observe both switches after a complete camera frame.
                view.CentreTrial();
                yield return null;
                yield return null;
                Assert.False(view.ReturnLampActive);
                view.WatchProbe();
                yield return null;
                yield return null;
                Assert.True(view.ReturnLampActive);
            }
            RoundTrip();
        }

        [UnityTest,Timeout(300000)] public IEnumerator RecoveryOnRealTerrain()
        {
            yield return StartReturn(240);
            yield return Seek(2135);
            Assert.AreEqual(ReturnPhase.Landed,Ship.Recovery.Phase);
            Assert.GreaterOrEqual(Ship.Recovery.Feet,3);
            Assert.Greater(Ship.Recovery.ImpactEnergy,0);
            RoundTrip();
            yield return Seek(2136);
            Assert.True(Ship.Recovery.Success);
            view.EndTrial();
        }

        [UnityTest,Timeout(300000)] public IEnumerator SplashAndFloat()
        {
            yield return StartReturn(960);
            yield return Seek(2865);
            Assert.AreEqual(ReturnPhase.Floating,Ship.Recovery.Phase);
            Assert.That(Ship.Recovery.Depth,Is.InRange(.35,.55));
            RoundTrip();
            yield return Seek(2866);
            Assert.True(Ship.Recovery.Success);
            view.EndTrial();
        }
    }
}
#endif

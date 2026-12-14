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
    public sealed class SurfaceLibrarySceneTests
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

        void StartTest(LandingTest t)
        {
            view.RunLanding(t);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
        }

        [UnityTest] public IEnumerator QualityLeavesBodyFixedContactIntact()
        {
            StartTest(LandingTest.Rotation);
            view.Clock.Jump(1.11);
            yield return null;
            var surface=view.Ground;
            var radial=math.normalize(view.ContactFlight.Local.Position);
            var height=surface.SurfaceHeight(radial);
            var normal=surface.SurfaceNormal(radial);
            var lib=Resources.Load<SurfaceLibrary>("ElyriaGround");
            int count=Resources.FindObjectsOfTypeAll<Texture2DArray>().Length;
            foreach(var tier in new[]{SpaceQuality.Performance,SpaceQuality.Ultra,SpaceQuality.High})
            {
                view.SetGroundQuality(tier);
                view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(100000,15,-26));
                view.Clock.Jump(1);
                yield return null;
                Assert.AreEqual(tier,view.GroundQuality);
                Assert.AreSame(lib,Resources.Load<SurfaceLibrary>("ElyriaGround"));
                Assert.AreEqual(height,surface.SurfaceHeight(radial));
                Assert.AreEqual(normal,surface.SurfaceNormal(radial));
                Assert.AreEqual(ContactPhase.Resting,view.ContactFlight.Phase);
                Assert.That(math.abs(view.ContactFlight.Clearance),Is.LessThan(.03));
            }
            Assert.AreEqual(count,Resources.FindObjectsOfTypeAll<Texture2DArray>().Length);
            view.EndTrial();
        }
    }
}
#endif

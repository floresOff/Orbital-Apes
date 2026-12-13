#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Coordinates;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class CoordinateSceneTests
    {
        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            // OA-PE-003 regression fixture uses its original fixed 4x4 layout.
            var sphere = Object.FindAnyObjectByType<ElyriaCamera>().planet;
            sphere.SetAtlas(null);
            sphere.SetChunks(2,16);
        }

        [System.Serializable]
        class SurfaceSamples
        {
            public double[] heights = { 10000, 1000, 100, 10, 1 };
            public double[] altitudeErrorM = new double[5], renderErrorM = new double[5], driftPixels = new double[5];
            public double maxMovementErrorM;
        }

        [UnityTest]
        public IEnumerator SurfaceStability()
        {
            var rig = Object.FindAnyObjectByType<ElyriaCamera>();
            var camera = rig.GetComponent<Camera>();
            var samples = new SurfaceSamples();
            Assert.AreEqual(49152, rig.planet.TriangleCount);
            Assert.AreEqual(2, rig.Space.Count);
            for (int i = 0; i < samples.heights.Length; i++)
            {
                rig.NearSurface(samples.heights[i]);
                yield return null;
                var start = rig.Eye.Global;
                var point = start + new double3(.25, 4, .45);
                var screen = camera.WorldToScreenPoint(RenderSpace.Local(point, rig.Space.Origin));
                Assert.Greater(screen.z, 0);
                for (int j = 0; j < 24; j++)
                {
                    rig.ForceShift();
                    yield return null;
                    var pixel = camera.WorldToScreenPoint(RenderSpace.Local(point, rig.Space.Origin));
                    samples.driftPixels[i] = math.max(samples.driftPixels[i], Vector2.Distance(screen, pixel));
                    samples.altitudeErrorM[i] = math.max(samples.altitudeErrorM[i], math.abs(rig.Altitude - samples.heights[i]));
                    samples.renderErrorM[i] = math.max(samples.renderErrorM[i],
                        math.abs(Vector3.Distance(rig.transform.position, rig.planet.transform.position) - rig.Distance));
                    Assert.Less(math.distance(start, rig.Eye.Global), 1e-6);
                }
                Assert.Less(samples.driftPixels[i], .1);
                Assert.Less(samples.altitudeErrorM[i], .0001);
                Assert.Less(samples.renderErrorM[i], .2);
                for (int k = 0; k < 1000; k++) rig.Move(new double3(.00001, 0, 0));
                samples.maxMovementErrorM = math.max(samples.maxMovementErrorM, math.abs((rig.Eye.Global.x - start.x) - .01));
                Assert.Less(samples.maxMovementErrorM, .00002);
            }
            Directory.CreateDirectory("Temp/OA-PE-002");
            File.WriteAllText("Temp/OA-PE-002/Surface.json", JsonUtility.ToJson(samples, true));
        }

        [UnityTest]
        public IEnumerator TravelAndRegistration()
        {
            var rig = Object.FindAnyObjectByType<ElyriaCamera>();
            var planet = rig.Body.Global;
            var extra = new GameObject("Probe").AddComponent<UniversePosition>();
            extra.Bind(rig.Space, planet + new double3(0, 0, -1200001));
            Assert.AreEqual(3, rig.Space.Count);
            extra.enabled = false;
            Assert.AreEqual(2, rig.Space.Count);
            extra.enabled = true;
            rig.FarView();
            yield return null;
            Assert.Less(math.abs(rig.Distance - 1e12), .0002);
            Assert.Less(rig.transform.position.magnitude, 1);
            rig.LowOrbit();
            yield return null;
            Assert.Less(math.abs(rig.Altitude - 100000), .0001);
            rig.NearSurface();
            yield return null;
            Assert.Less(Vector3.Distance(extra.transform.position, rig.transform.position), .0001f);
            var before = rig.Space.ShiftCount;
            rig.Move(new double3(1500, 0, 0));
            yield return null;
            Assert.Greater(rig.Space.ShiftCount, before);
            Assert.Less(rig.transform.position.magnitude, 1);
            Assert.Less(math.distance(planet, rig.Body.Global), 1e-6);
            Object.Destroy(extra.gameObject);
            rig.FramePlanet();
            yield return null;
            Assert.AreEqual(2, rig.Space.Count);
        }
    }
}
#endif

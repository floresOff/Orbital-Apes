#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class ChunkSceneTests
    {
        ElyriaCamera rig;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            rig = Object.FindAnyObjectByType<ElyriaCamera>();
            Assert.AreEqual(96, rig.planet.Chunks.Count);
            Assert.IsNull(rig.planet.GetComponent<MeshFilter>().sharedMesh);
        }

        [UnityTest]
        public IEnumerator RebuildRemoveAndRecreate()
        {
            var m = rig.planet.Chunks;
            var key = new ChunkKey(CubeFace.Top, 2, 0, 0);
            var neighbour = m.Find(key.Neighbour(ChunkEdge.West));
            var other = neighbour.Mesh;
            var chunk = m.Find(key);
            var old = chunk.Mesh;
            int builds = m.Generations;
            m.Select(key);
            m.Diagnostics(1, true, true);
            Assert.AreSame(old, chunk.Mesh);
            m.Rebuild(key);
            Assert.AreEqual(builds + 1, m.Generations);
            Assert.AreNotSame(old, chunk.Mesh);
            CollectionAssert.AreEqual(old.vertices, chunk.Mesh.vertices);
            yield return null;
            Assert.IsTrue(old == null);
            Assert.AreSame(other, neighbour.Mesh);
            var replacement = chunk.Mesh;
            Assert.IsTrue(m.Remove(key));
            Assert.IsFalse(m.Remove(key));
            Assert.IsNull(m.Find(key));
            Assert.AreEqual(ChunkState.Released, chunk.State);
            var next = m.Create(key);
            yield return null;
            Assert.IsTrue(replacement == null && chunk.Renderer == null);
            Assert.AreEqual(96, m.Count);
            Assert.AreEqual(ChunkState.Active, next.State);
            Assert.AreSame(other, neighbour.Mesh);
            Assert.AreEqual(chunk.Centre, next.Centre);
        }

        [UnityTest]
        public IEnumerator ShiftDistantPlanetWithoutRegeneration()
        {
            rig.Body.Global = new double3(1e12, -9e10, 4e11);
            rig.NearSurface(1);
            yield return null;
            var m = rig.planet.Chunks;
            var chunk = m.Find(m.Selected);
            var body = rig.Body.Global;
            var global = body + chunk.Centre;
            var mesh = chunk.Mesh;
            int builds = m.Generations;
            var shifts = rig.Space.ShiftCount;
            for (int i = 0; i < 128; i++)
            {
                rig.ForceShift();
                var expected = (float3)((body - rig.Space.Origin) + chunk.Centre);
                Assert.AreEqual(expected, (float3)chunk.Renderer.transform.position);
                Assert.AreEqual(global, rig.Body.Global + chunk.Centre);
                Assert.AreSame(mesh, chunk.Mesh);
            }
            Assert.GreaterOrEqual(rig.Space.ShiftCount - shifts, 128);
            Assert.AreEqual(builds, m.Generations);
            var pos = mesh.vertices;
            for (int i = 0; i < pos.Length; i++)
            {
                int n = chunk.Cells;
                var exact = chunk.Key.Patch.Direction64(i % (n+1), i / (n+1), n) * m.Radius;
                Assert.Less(math.distance(global + (double3)(float3)pos[i], body + exact), .028);
            }
        }

        [UnityTest]
        public IEnumerator LayoutAndRelease()
        {
            var p = rig.planet;
            for (int level = 0; level < 4; level++)
            {
                var old = p.Chunks.Find(p.Chunks.Selected);
                p.SetChunks(level, 64 >> level);
                yield return null;
                Assert.IsTrue(old.Renderer == null);
                Assert.AreEqual(6 << (2 * level), p.Chunks.Count);
                Assert.AreEqual(49152, p.TriangleCount);
                int vertices = 0;
                foreach (var chunk in p.Chunks.Active) vertices += chunk.Mesh.vertexCount;
                Assert.AreEqual(vertices, p.Chunks.Vertices);
            }
            p.SetChunks(2, 9);
            Assert.AreEqual(96 * 9 * 9 * 2, p.TriangleCount);
            var manager = p.Chunks;
            p.SetSingleMesh();
            yield return null;
            Assert.AreEqual(0, manager.Count);
            Assert.AreEqual(49152, p.TriangleCount);
            Assert.IsTrue(p.GetComponent<MeshFilter>().sharedMesh);
        }
    }
}
#endif

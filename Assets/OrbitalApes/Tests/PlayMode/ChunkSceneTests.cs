#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using OrbitalApes.Coordinates;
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
            // OA-PE-003 regression fixture uses its original fixed 4x4 layout.
            var sphere = Object.FindAnyObjectByType<ElyriaCamera>().planet;
            sphere.SetAtlas(null);
            sphere.SetChunks(2,16);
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

        [System.Serializable]
        class Projection
        {
            public int level, cells, shifts, samples, duplicates;
            public double maxSeamM, maxProjectionM, maxRawTransformSeamM;
        }

        // Check the actual Unity mesh and the block bound to each draw. Reconstruct the
        // shader inputs independently from C# world-space transforms.
        void CheckEdges(Projection stats)
        {
            var m = rig.planet.Chunks;
            var samples = new Dictionary<int3, (double3 planet, int3 ticks, Vector3 raw)>();
            var properties = new MaterialPropertyBlock();
            var relative = rig.Body.Global - rig.Space.Origin;
            var frame = new ReferenceFrame(relative, m.Axes);
            Vector4 pivot = default;
            int n = m.Cells;
            foreach (var chunk in m.Active)
            {
                var vertices = chunk.Mesh.vertices;
                var correction = chunk.Mesh.colors32;
                var tr = chunk.Renderer.transform;
                Assert.AreEqual((float3)frame.ToUniverse(chunk.Centre), (float3)tr.position);
                Assert.Less(Quaternion.Angle(rig.planet.transform.rotation, tr.rotation), .1);
                chunk.Renderer.GetPropertyBlock(properties);
                var high = properties.GetVector("_OffsetHigh");
                var low = properties.GetVector("_OffsetLow");
                var current = properties.GetVector("_Pivot");
                if (samples.Count > 0) Assert.AreEqual(pivot, current);
                pivot = current;
                Assert.AreEqual(BoundarySampler.Tick(m.Radius), pivot.w);
                int3 anchor = (int3)(float3)(Vector3)high * 4096 + (int3)(float3)(Vector3)low;
                for (int i = 0; i < vertices.Length; i++)
                {
                    int x = i % (n+1), y = i / (n+1);
                    if (x != n && y != n && x != 0 && y != 0) continue;
                    var id = BoundarySampler.Id(BoundarySampler.Cube(chunk.Key,x,y,n));
                    var local = vertices[i];
                    var planet = chunk.Centre + ChunkGenerator.Decode(local, correction[i], high.w);
                    var ticks = anchor + (int3)math.round((float3)local / pivot.w);
                    var raw = tr.TransformPoint(local);
                    var projected = (double3)(float3)(Vector3)pivot + math.mul(m.Axes, (double3)ticks * pivot.w);
                    stats.maxProjectionM = math.max(stats.maxProjectionM,
                        math.distance(projected, frame.ToUniverse(planet)));
                    stats.samples++;
                    if (!samples.TryGetValue(id, out var first))
                    {
                        samples.Add(id, (planet,ticks,raw));
                        continue;
                    }
                    stats.duplicates++;
                    stats.maxSeamM = math.max(stats.maxSeamM, math.distance(planet,first.planet));
                    stats.maxRawTransformSeamM = math.max(stats.maxRawTransformSeamM, Vector3.Distance(raw,first.raw));
                    if (!ticks.Equals(first.ticks)) Assert.Fail("Projected boundary mismatch " + id);
                }
            }
        }

        [UnityTest]
        public IEnumerator SharedVerticesAcrossOriginsAndRotations()
        {
            Directory.CreateDirectory("Temp/OA-PE-003-R1");
            foreach (int level in new[] {0,1,2,3})
            foreach (int n in new[] {64 >> level, (64 >> level) - 1})
            {
                rig.planet.SetChunks(level,n);
                var stats = new Projection {level=level,cells=n};
                var m = rig.planet.Chunks;
                var sample = m.Find(m.Selected);
                var mesh = sample.Mesh;
                int builds = m.Generations;
                foreach (double x in new[] {0d, 1200000d, 1e9, 1e11, 1e12})
                foreach (var rotation in new[] {Quaternion.identity, Quaternion.Euler(23,-51,17)})
                {
                    var body = new double3(x,0,0);
                    rig.Body.Global = body;
                    rig.planet.transform.rotation = rotation;
                    rig.NearSurface(1);
                    var origin = math.round(rig.Eye.Global);
                    rig.Space.ShiftTo(origin);
                    rig.Space.ShiftTo(origin + new double3(32,0,0));
                    var first = sample.Renderer.transform.position;
                    int shifts = rig.Space.ShiftCount;
                    for (int k = 0; k < 8; k++)
                    {
                        rig.Space.ShiftTo(origin + new double3(k,-k,3*k));
                        if (k == 0 || k == 7) CheckEdges(stats);
                    }
                    rig.Space.ShiftTo(origin + new double3(32,0,0));
                    stats.shifts += rig.Space.ShiftCount - shifts;
                    Assert.AreEqual(first, sample.Renderer.transform.position);
                    Assert.AreEqual(body, rig.Body.Global);
                    Assert.AreEqual(builds, m.Generations);
                    Assert.AreSame(mesh, sample.Mesh);
                    var rotated = rotation * Vector3.forward;
                    Assert.Less(math.distance((double3)(float3)rotated, m.Axes.c2), 1e-6);
                    yield return null;
                }
                var neighbour = m.Find(m.Selected.Neighbour(ChunkEdge.South));
                var keep = neighbour.Mesh;
                m.Rebuild(m.Selected);
                Assert.AreSame(keep,neighbour.Mesh);
                Assert.AreEqual(builds+1,m.Generations);
                CheckEdges(stats);
                Assert.Greater(stats.duplicates,0);
                Assert.AreEqual(90,stats.shifts);
                Assert.AreEqual(0,stats.maxSeamM);
                Assert.Less(stats.maxProjectionM,1e-6);
                File.WriteAllText($"Temp/OA-PE-003-R1/Projection-{level}-{n}.json",JsonUtility.ToJson(stats,true));
                yield return null;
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

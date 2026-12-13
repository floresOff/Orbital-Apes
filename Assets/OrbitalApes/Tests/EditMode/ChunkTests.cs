using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class ChunkTests
    {
        const double Radius = 1200000;

        static ChunkMeshData Build(FacePatch p, int n) =>
            ChunkGenerator.Generate(p, Radius, n, ChunkGenerator.Centre(p, Radius));

        static double3 Point(ChunkKey key, ChunkMeshData data, int index) =>
            ChunkGenerator.Centre(key.Patch, Radius) + (double3)(float3)data.Positions[index];

        static int Index(ChunkEdge e, int i, int n) => e switch
        {
            ChunkEdge.West => i * (n + 1),
            ChunkEdge.East => i * (n + 1) + n,
            ChunkEdge.South => i,
            _ => n * (n + 1) + i
        };

        [System.Serializable]
        class ErrorSample
        {
            public int level, cells, directedEdges, corners, vertices;
            public double maxLocalM, maxAbsoluteFloatM, maxPairM, maxSplitM;
        }

        [TestCase(0, 64)]
        [TestCase(1, 32)]
        [TestCase(2, 16)]
        [TestCase(3, 8)]
        [TestCase(3, 7)]
        public void CompleteSurface(int level, int n)
        {
            var stats = new ErrorSample { level = level, cells = n };
            var tiles = new Dictionary<ChunkKey, ChunkMeshData>();
            var corners = new Dictionary<Vector3, HashSet<CubeFace>>();
            int side = 1 << level;
            for (int face = 0; face < 6; face++)
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                var key = new ChunkKey((CubeFace)face, level, x, y);
                var mesh = Build(key.Patch, n);
                tiles.Add(key, mesh);
                Assert.AreEqual((n + 1) * (n + 1), mesh.Positions.Length);
                Assert.AreEqual(6 * n * n, mesh.Indices.Length);
                for (int i = 0; i < mesh.Positions.Length; i++)
                {
                    int u = i % (n + 1), v = i / (n + 1);
                    // Independent full-face lattice, including reversed edges and all corners.
                    var dir = FacePatch.Full(key.Face).Direction64(x * n + u, y * n + v, n * side);
                    var exact = dir * Radius;
                    stats.vertices++;
                    stats.maxLocalM = math.max(stats.maxLocalM, math.distance(exact, Point(key, mesh, i)));
                    stats.maxAbsoluteFloatM = math.max(stats.maxAbsoluteFloatM, math.distance(exact, (double3)(float3)exact));
                    if (math.distance((double3)(float3)mesh.Normals[i], dir) > 1e-7 ||
                        !mesh.UV[i].Equals(new Vector2(u / (float)n, v / (float)n)))
                        Assert.Fail($"Normal/UV {key} {i}");
                    if (u != 0 && u != n && v != 0 && v != n) continue;
                    var edge = (double3)(float3)mesh.EdgeHigh[i] + (double3)(float3)mesh.EdgeLow[i];
                    stats.maxSplitM = math.max(stats.maxSplitM, math.distance(exact, edge));
                    if ((x * n + u) % (side * n) != 0 || (y * n + v) % (side * n) != 0) continue;
                    if (!corners.TryGetValue(mesh.EdgeHigh[i], out var faces))
                        corners.Add(mesh.EdgeHigh[i], faces = new HashSet<CubeFace>());
                    Assert.IsTrue(faces.Add(key.Face));
                }
                for (int t = 0; t < mesh.Indices.Length; t += 3)
                {
                    int a = mesh.Indices[t], b = mesh.Indices[t+1], c = mesh.Indices[t+2];
                    var p = mesh.Positions;
                    if (!(Vector3.Dot(Vector3.Cross(p[b] - p[a], p[c] - p[a]), mesh.Normals[a]) > 0))
                        Assert.Fail($"Winding {key} {t}");
                }
            }
            Assert.AreEqual(8, corners.Count);
            foreach (var faces in corners.Values) Assert.AreEqual(3, faces.Count);
            stats.corners = corners.Count;

            foreach (var pair in tiles)
            for (ChunkEdge edge = 0; edge <= ChunkEdge.North; edge++)
            {
                var key = pair.Key;
                var other = key.Neighbour(edge);
                var a = pair.Value;
                var b = tiles[other];
                ChunkEdge back = 0;
                while (back <= ChunkEdge.North && !other.Neighbour(back).Equals(key)) back++;
                Assert.LessOrEqual((int)back, 3);
                bool flip = !a.EdgeHigh[Index(edge, 0, n)].Equals(b.EdgeHigh[Index(back, 0, n)]);
                stats.directedEdges++;
                for (int i = 0; i <= n; i++)
                {
                    int s = Index(edge, i, n), d = Index(back, flip ? n - i : i, n);
                    if (!a.EdgeHigh[s].Equals(b.EdgeHigh[d]) || !a.EdgeLow[s].Equals(b.EdgeLow[d]) ||
                        !a.Normals[s].Equals(b.Normals[d]))
                        Assert.Fail($"Shared sample {key} {edge} / {other} {back} at {i}");
                    stats.maxPairM = math.max(stats.maxPairM, math.distance(Point(key, a, s), Point(other, b, d)));
                }
            }
            Assert.AreEqual(24 * side * side, stats.directedEdges);
            Assert.Less(stats.maxSplitM, 1e-7);
            Assert.Less(stats.maxLocalM, .11 / side);
            Assert.Less(stats.maxPairM, .22 / side);
            if (level >= 2) Assert.Less(stats.maxLocalM, stats.maxAbsoluteFloatM / 2);
            Directory.CreateDirectory("Temp/OA-PE-003");
            File.WriteAllText($"Temp/OA-PE-003/Errors-{level}-{n}.json", JsonUtility.ToJson(stats, true));
        }

        [Test]
        public void RectangleIsIndependentOfBuildOrder()
        {
            var patch = new FacePatch(CubeFace.Left, new Rect(-1, .25f, .5f, .25f));
            var a = Build(patch, 9);
            Build(FacePatch.Full(CubeFace.Right), 4);
            var b = Build(patch, 9);
            CollectionAssert.AreEqual(a.Positions, b.Positions);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            CollectionAssert.AreEqual(a.UV, b.UV);
            CollectionAssert.AreEqual(a.Indices, b.Indices);
            CollectionAssert.AreEqual(a.EdgeHigh, b.EdgeHigh);
            CollectionAssert.AreEqual(a.EdgeLow, b.EdgeLow);
            Assert.Less(math.distance((double3)(float3)b.Normals[99],
                math.normalize(FacePatch.CubePoint(CubeFace.Left, -.5, .5))), 1e-7);
        }

        [Test]
        public void AddressHierarchyPartitionsParent()
        {
            var root = new ChunkKey(CubeFace.Top, 2, 3, 0);
            for (int i = 0; i < 4; i++)
            {
                var child = root.Child(i);
                Assert.AreEqual(root, child.Parent);
                Assert.IsTrue(root.Patch.Domain.Contains(child.Patch.Domain.center));
                Assert.AreEqual(root.Patch.Domain.size / 2, child.Patch.Domain.size);
                Assert.AreEqual(6 + i % 2, child.X);
                Assert.AreEqual(i / 2, child.Y);
            }
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new ChunkKey(CubeFace.Top, 1, 2, 0));
        }
    }
}

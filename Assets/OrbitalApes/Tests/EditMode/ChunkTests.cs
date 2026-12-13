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
            public double maxLocalM, maxAbsoluteFloatM, maxPairM, maxEdgeM, maxMathM, oldInteriorMax, newInteriorMax, rawMax, rawRms, oldInteriorRms, newInteriorRms, oldPairM;
            public int interiors;
        }

        [TestCase(0, 64)]
        [TestCase(1, 32)]
        [TestCase(2, 16)]
        [TestCase(3, 8)]
        [TestCase(0, 63)]
        [TestCase(1, 31)]
        [TestCase(2, 15)]
        [TestCase(3, 7)]
        public void CompleteSurface(int level, int n)
        {
            var stats = new ErrorSample { level = level, cells = n };
            var tiles = new Dictionary<ChunkKey, ChunkMeshData>();
            var corners = new Dictionary<int3, HashSet<CubeFace>>();
            int side = 1 << level;
            int3 Ray(ChunkKey k, int i) =>
                BoundarySampler.Id(BoundarySampler.Cube(k, i % (n+1), i / (n+1), n));
            double3 Old(ChunkKey k, int i)
            {
                var c = k.Patch.Direction64(1,1,2) * Radius;
                var p = k.Patch.Direction64(i % (n+1), i / (n+1), n) * Radius;
                return c + (double3)(float3)(p - c);
            }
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
                    if (u != 0 && u != n && v != 0 && v != n)
                    {
                        double before = math.distance(Old(key, i), exact);
                        double raw = math.distance(Point(key, mesh, i), exact);
                        double unit = ChunkGenerator.ResidualUnit(BoundarySampler.Tick(Radius), side);
                        double after = math.distance(ChunkGenerator.Centre(key.Patch, Radius)
                            + ChunkGenerator.Decode(mesh.Positions[i], mesh.Residual[i], unit), exact);
                        stats.rawMax = math.max(stats.rawMax, raw);
                        stats.rawRms += raw * raw;
                        stats.oldInteriorMax = math.max(stats.oldInteriorMax, before);
                        stats.newInteriorMax = math.max(stats.newInteriorMax, after);
                        stats.oldInteriorRms += before * before;
                        stats.newInteriorRms += after * after;
                        stats.interiors++;
                        continue;
                    }
                    stats.maxEdgeM = math.max(stats.maxEdgeM, math.distance(exact, Point(key,mesh,i)));
                    var packed = mesh.Residual[i];
                    if (packed.r != 128 || packed.g != 128 || packed.b != 128) Assert.Fail("Unwelded sample.");
                    var edge = math.normalize((double3)Ray(key, i)) * Radius;
                    stats.maxMathM = math.max(stats.maxMathM, math.distance(exact, edge));
                    if ((x * n + u) % (side * n) != 0 || (y * n + v) % (side * n) != 0) continue;
                    if (!corners.TryGetValue(Ray(key, i), out var faces))
                        corners.Add(Ray(key, i), faces = new HashSet<CubeFace>());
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
                bool flip = !Ray(key, Index(edge, 0, n)).Equals(Ray(other, Index(back, 0, n)));
                stats.directedEdges++;
                for (int i = 0; i <= n; i++)
                {
                    int s = Index(edge, i, n), d = Index(back, flip ? n - i : i, n);
                    if (!SameSample(Ray(key, s), Point(key, a, s), a.Normals[s],
                                    Ray(other, d), Point(other, b, d), b.Normals[d]))
                        Assert.Fail($"Shared sample {key} {edge} / {other} {back} at {i}");
                    stats.oldPairM = math.max(stats.oldPairM, math.distance(Old(key,s), Old(other,d)));
                    stats.maxPairM = math.max(stats.maxPairM, math.distance(Point(key, a, s), Point(other, b, d)));
                }
            }
            Assert.AreEqual(24 * side * side, stats.directedEdges);
            Assert.Less(stats.maxMathM, 1e-7);
            Assert.AreEqual(0, stats.maxPairM);
            stats.rawRms = math.sqrt(stats.rawRms / stats.interiors);
            stats.oldInteriorRms = math.sqrt(stats.oldInteriorRms / stats.interiors);
            stats.newInteriorRms = math.sqrt(stats.newInteriorRms / stats.interiors);
            Assert.Less(stats.newInteriorMax, stats.oldInteriorMax);
            Assert.Less(stats.newInteriorRms, stats.oldInteriorRms);
            Assert.Less(stats.maxLocalM, .11 / side);

            if (level >= 2) Assert.Less(stats.maxLocalM, stats.maxAbsoluteFloatM / 2);
            Directory.CreateDirectory("Temp/OA-PE-003-R1");
            File.WriteAllText($"Temp/OA-PE-003-R1/Errors-{level}-{n}.json", JsonUtility.ToJson(stats, true));
        }

        static bool SameSample(int3 a, double3 p, Vector3 normal, int3 b, double3 q, Vector3 other) =>
            a.Equals(b) && p.Equals(q) && normal.Equals(other);

        [Test]
        public void BadAddressAndDamagedMeshAreRejected()
        {
            var k = new ChunkKey(CubeFace.Right, 2, 0, 0);
            var neighbour = k.Neighbour(ChunkEdge.East);
            var a = Build(k.Patch, 7);
            var b = Build(neighbour.Patch, 7);
            var ray = BoundarySampler.Id(BoundarySampler.Cube(k, 7, 0, 7));
            bool Matches(int x) => SameSample(ray, Point(k,a,7), a.Normals[7],
                BoundarySampler.Id(BoundarySampler.Cube(neighbour,x,0,7)), Point(neighbour,b,0), b.Normals[0]);
            Assert.IsTrue(Matches(0));
            Assert.IsFalse(Matches(1));
            b.Positions[0].x += .125f;
            Assert.IsFalse(Matches(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => BoundarySampler.Cube(k,8,0,7));
            Assert.Throws<System.ArgumentException>(() => ChunkGenerator.Generate(k.Patch,Radius,7,default));
        }

        [TestCase(0,64)]
        [TestCase(1,32)]
        [TestCase(2,16)]
        [TestCase(3,8)]
        [TestCase(0,63)]
        [TestCase(1,31)]
        [TestCase(2,15)]
        [TestCase(3,7)]
        public void OrderAndCommonRefinement(int level, int n)
        {
            var k = new ChunkKey(CubeFace.Back, level, 0, 0);
            var other = k.Neighbour(ChunkEdge.North);
            var a = Build(k.Patch,n);
            var b = Build(other.Patch,n);
            var repeated = Build(other.Patch,n);
            var last = Build(k.Patch,n);
            CollectionAssert.AreEqual(a.Positions, last.Positions);
            CollectionAssert.AreEqual(b.Positions, repeated.Positions);
            CollectionAssert.AreEqual(a.Normals, last.Normals);
            CollectionAssert.AreEqual(a.Residual, last.Residual);
            for (int x = 0; x <= n/2; x++)
                Assert.AreEqual(BoundarySampler.Id(BoundarySampler.Cube(k,x,0,n)),
                    BoundarySampler.Id(BoundarySampler.Cube(k.Child(0),2*x,0,n)));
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

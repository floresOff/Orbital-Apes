using System;
using System.Collections.Generic;
using NUnit.Framework;
using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace OrbitalApes.Tests
{
    public sealed class CubeSphereTests
    {
        Mesh mesh;
        [SetUp] public void Setup() => mesh = new Mesh();
        [TearDown] public void Cleanup() => Object.DestroyImmediate(mesh);

        [TestCase(1, 1f)]
        [TestCase(7, 42.5f)]
        [TestCase(64, 1200000f)]
        [TestCase(105, 1200000f)]
        [TestCase(256, 1e9f)]
        public void GeometryHasExpectedRadiusUnitNormalsAndOutwardWinding(int cells, float radius)
        {
            CubeSphere.Build(mesh, radius, cells);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var indices = mesh.triangles;
            int faceSize = (cells + 1) * (cells + 1);
            Assert.AreEqual(6 * faceSize, vertices.Length);
            Assert.AreEqual(vertices.Length, normals.Length);
            Assert.AreEqual(36 * cells * cells, indices.Length);
            Assert.AreEqual(vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, mesh.indexFormat);
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                var n = normals[i];
                // Positive checks also reject NaN and infinity.
                if (!(Mathf.Abs(p.magnitude - radius) <= radius * 3e-7f &&
                      Mathf.Abs(n.magnitude - 1f) <= 3e-7f && (p.normalized - n).magnitude <= 4e-7f))
                    Assert.Fail($"Invalid position/normal at {i}: {p}, {n}");
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                int start = i / (6 * cells * cells) * faceSize;
                for (int j = i; j < i + 3; j++)
                    if (indices[j] < start || indices[j] >= start + faceSize)
                        Assert.Fail($"Index outside its face at {j}");
                var a = vertices[indices[i]];
                var b = vertices[indices[i + 1]];
                var c = vertices[indices[i + 2]];
                if (!(Vector3.Dot(Vector3.Cross(b - a, c - a), a) > 0))
                    Assert.Fail($"Degenerate or reversed triangle at {i / 3}");
            }
        }

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(64)]
        [TestCase(127)]
        public void EveryBoundaryVertexHasExactPartnersAndAllEdgesClose(int cells)
        {
            CubeSphere.Build(mesh, 1200000f, cells);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            int stride = cells + 1;
            var ids = new Dictionary<Vector3, int>();
            var copies = new Dictionary<int, int>();
            var welded = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                int x = i % stride, y = i / stride % stride;
                int expected = (x == 0 || x == cells ? 1 : 0) + (y == 0 || y == cells ? 1 : 0) + 1;
                // Dictionary uses Vector3.Equals (exact), not Unity's approximate ==.
                if (!ids.TryGetValue(vertices[i], out int id))
                {
                    ids.Add(vertices[i], id = i);
                    copies.Add(id, expected);
                }
                if (!normals[i].Equals(normals[id]) || --copies[id] < 0)
                    Assert.Fail($"Wrong seam multiplicity or split normal at {i}");
                welded[i] = id;
            }
            Assert.AreEqual(6 * cells * cells + 2, ids.Count);
            foreach (var pair in copies)
                if (pair.Value != 0) Assert.Fail($"Missing boundary copy at {pair.Key}");

            // Each geometric edge, including diagonals, must occur once each way.
            var directed = new HashSet<(int, int)>();
            var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            for (int j = 0; j < 3; j++)
            {
                var edge = (welded[indices[i + j]], welded[indices[i + (j + 1) % 3]]);
                if (!directed.Add(edge)) Assert.Fail($"Duplicate directed edge {edge}");
            }
            foreach (var (a, b) in directed)
                if (!directed.Contains((b, a))) Assert.Fail($"Hole at edge {a} -> {b}");
        }

        [Test]
        public void RebuildRestoresIdenticalDataAfterChangingIndexSize()
        {
            CubeSphere.Build(mesh, 25f, 9);
            var p = mesh.vertices;
            var n = mesh.normals;
            var t = mesh.triangles;
            var uv = mesh.uv;
            CubeSphere.Build(mesh, 1f, 128);
            CubeSphere.Build(mesh, 25f, 9);
            CollectionAssert.AreEqual(p, mesh.vertices);
            CollectionAssert.AreEqual(n, mesh.normals);
            CollectionAssert.AreEqual(t, mesh.triangles);
            CollectionAssert.AreEqual(uv, mesh.uv);
        }

        [TestCase(0f, 8)]
        [TestCase(float.NaN, 8)]
        [TestCase(float.PositiveInfinity, 8)]
        [TestCase(1f, 0)]
        [TestCase(1f, 257)]
        public void InvalidSettingsAreRejectedBeforeMutation(float radius, int cells)
        {
            CubeSphere.Build(mesh, 12, 4);
            Assert.Throws<ArgumentOutOfRangeException>(() => CubeSphere.Build(mesh, radius, cells));
            Assert.AreEqual(150, mesh.vertexCount);
        }

        [Test]
        public void SurfaceOwnsItsMeshAndUsesPlanetRelativeAltitude()
        {
            var go = new GameObject("Test body");
            try
            {
                go.transform.position = new Vector3(15, 20, -8);
                var body = go.AddComponent<PlanetSurface>();
                var filter = go.GetComponent<MeshFilter>();
                Assert.AreEqual(12 * body.CellsPerEdge * body.CellsPerEdge, body.TriangleCount);
                Assert.AreEqual(12, body.AltitudeMetres(go.transform.position + Vector3.up * (body.RadiusMetres + 12)));
                var original = filter.sharedMesh;
                body.enabled = false;
                Assert.IsTrue(original == null);
                body.enabled = true;
                Assert.IsNotNull(filter.sharedMesh);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}

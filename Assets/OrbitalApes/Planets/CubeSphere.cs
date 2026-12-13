using System;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.Rendering;

namespace OrbitalApes.Planets
{
    public enum CubeFace { Right, Left, Top, Bottom, Front, Back }

    // One independent sampling domain in cube coordinates [-1, 1].
    // No camera, world origin, mesh ownership or LOD policy here.
    public readonly struct FacePatch
    {
        public readonly CubeFace Face;
        public readonly Rect Domain;
        public readonly ChunkKey? Address;

        internal FacePatch(ChunkKey key)
        {
            Address = key;
            Face = key.Face;
            Domain = new Rect(2f * key.X / key.Side - 1, 2f * key.Y / key.Side - 1,
                              2f / key.Side, 2f / key.Side);
        }

        public FacePatch(CubeFace face, Rect domain)
        {
            Address = null;
            Face = face;
            Domain = domain;
        }

        public static FacePatch Full(CubeFace face) => new(face, new Rect(-1, -1, 2, 2));

        public Vector3 Direction(int x, int y, int cells)
        {
            // Centre the integer numerator first so reversing an edge gives exact opposites.
            float u = Domain.center.x + Domain.width * 0.5f * ((2 * x - cells) / (float)cells);
            float v = Domain.center.y + Domain.height * 0.5f * ((2 * y - cells) / (float)cells);
            // Each basis satisfies cross(d/du, d/dv) = outward.
            var p = CubePoint(Face, u, v);
            return new Vector3((float)p.x, (float)p.y, (float)p.z).normalized;
        }

        // Shared by the original full sphere, patch sampling and integer neighbour mapping.
        public static double3 CubePoint(CubeFace face, double u, double v) =>
            face switch
            {
                CubeFace.Right  => new double3(1, v, -u),
                CubeFace.Left   => new double3(-1, v, u),
                CubeFace.Top    => new double3(u, 1, -v),
                CubeFace.Bottom => new double3(u, -1, v),
                CubeFace.Front  => new double3(u, v, 1),
                CubeFace.Back   => new double3(-u, v, -1),
                _ => throw new ArgumentOutOfRangeException(nameof(face))
            };

        public double3 Direction64(int x, int y, int cells)
        {
            // Centre the integer numerator before division so reversed edges agree bit-for-bit.
            double u = Domain.center.x + Domain.width * 0.5 * ((2 * x - cells) / (double)cells);
            double v = Domain.center.y + Domain.height * 0.5 * ((2 * y - cells) / (double)cells);
            return math.normalize(CubePoint(Face, u, v));
        }
    }

    public static class CubeSphere
    {
        public const int FaceCount = 6;
        public const int MaxCells = 256;
        public const float MaxRadius = 1e9f;

        public static void Build(Mesh target, float radius, int cells)
        {
            if (!target) throw new ArgumentNullException(nameof(target));
            if (!(radius >= 1 && radius <= MaxRadius)) throw new ArgumentOutOfRangeException(nameof(radius));
            if (cells < 1 || cells > MaxCells) throw new ArgumentOutOfRangeException(nameof(cells));

            int stride = cells + 1;
            int count = FaceCount * stride * stride;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var indices = new int[FaceCount * cells * cells * 6];
            for (int face = 0; face < FaceCount; face++)
                WritePatch(FacePatch.Full((CubeFace)face), radius, cells, face, positions, normals, uv, indices);

            target.Clear();
            target.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            target.vertices = positions;
            target.normals = normals;
            target.uv = uv;
            target.SetTriangles(indices, 0, false);
            target.bounds = new Bounds(Vector3.zero, Vector3.one * (2 * radius));
        }

        // Six disjoint vertex ranges allow independent UVs and radial normals at shared edges.
        static void WritePatch(FacePatch patch, float radius, int cells, int slot,
            Vector3[] positions, Vector3[] normals, Vector2[] uv, int[] indices)
        {
            int stride = cells + 1;
            int first = slot * stride * stride;
            int t = slot * cells * cells * 6;
            for (int y = 0; y <= cells; y++)
            for (int x = 0; x <= cells; x++)
            {
                int i = first + y * stride + x;
                Vector3 n = patch.Direction(x, y, cells);
                positions[i] = n * radius; // planet-local metres only
                normals[i] = n;
                uv[i] = new Vector2((float)x / cells, (float)y / cells);
                if (x == cells || y == cells) continue;
                indices[t++] = i;
                indices[t++] = i + 1;
                indices[t++] = i + stride;
                indices[t++] = i + 1;
                indices[t++] = i + stride + 1;
                indices[t++] = i + stride;
            }
        }
    }
}

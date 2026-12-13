using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Planets
{
    // Plain buffers; uploading to a Unity Mesh is the only main-thread stage here.
    public sealed class ChunkMeshData
    {
        public readonly Vector3[] Positions, Normals, EdgeHigh, EdgeLow;
        public readonly Vector2[] UV;
        public readonly int[] Indices;

        internal ChunkMeshData(int cells)
        {
            int length = (cells + 1) * (cells + 1);
            Positions = new Vector3[length];
            Normals = new Vector3[length];
            EdgeHigh = new Vector3[length];
            EdgeLow = new Vector3[length];
            UV = new Vector2[length];
            Indices = new int[cells * cells * 6];
        }

        public Mesh Upload()
        {
            var mesh = new Mesh { name = "Surface patch", hideFlags = HideFlags.DontSave,
                indexFormat = Positions.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = Positions;
            mesh.normals = Normals;
            mesh.uv = UV;
            mesh.SetUVs(1, EdgeHigh);
            mesh.SetUVs(2, EdgeLow);
            mesh.SetTriangles(Indices, 0);
            return mesh;
        }
    }

    public static class ChunkGenerator
    {
        internal static Vector3 Float(double3 p) => new((float)p.x, (float)p.y, (float)p.z);
        public static double3 Centre(FacePatch patch, double radius) => patch.Direction64(1, 1, 2) * radius;

        public static ChunkMeshData Generate(FacePatch patch, double radius, int cells, double3 centre)
        {
            Rect d = patch.Domain;
            if (!(d.width > 0 && d.height > 0 && d.xMin >= -1 && d.yMin >= -1 && d.xMax <= 1 && d.yMax <= 1))
                throw new ArgumentOutOfRangeException(nameof(patch));
            if (!(radius >= 1 && radius <= CubeSphere.MaxRadius)) throw new ArgumentOutOfRangeException(nameof(radius));
            if (cells < 1 || cells > CubeSphere.MaxCells) throw new ArgumentOutOfRangeException(nameof(cells));
            if (!math.all(math.isfinite(centre)) || math.length(centre) > 2 * radius)
                throw new ArgumentOutOfRangeException(nameof(centre));

            var data = new ChunkMeshData(cells);
            int stride = cells + 1, t = 0;
            for (int y = 0; y <= cells; y++)
            for (int x = 0; x <= cells; x++)
            {
                int i = y * stride + x;
                var n = patch.Direction64(x, y, cells);
                var point = n * radius; // Future shared height sampling belongs here, before changing space.
                data.Positions[i] = Float(point - centre);
                data.Normals[i] = Float(n);
                data.UV[i] = new Vector2((float)x / cells, (float)y / cells);
                if (x == 0 || y == 0 || x == cells || y == cells)
                {
                    // Both renderers must send identical edge points to the GPU, even if their
                    // independently rounded local positions and translations differ by a few cm.
                    var high = (float3)point;
                    data.EdgeHigh[i] = high;
                    data.EdgeLow[i] = Float(point - (double3)high);
                }
                if (x == cells || y == cells) continue;
                data.Indices[t++] = i;
                data.Indices[t++] = i + 1;
                data.Indices[t++] = i + stride;
                data.Indices[t++] = i + 1;
                data.Indices[t++] = i + stride + 1;
                data.Indices[t++] = i + stride;
            }
            return data;
        }
    }
}

using System;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Planets
{
    public enum ChunkEdge { West, East, South, North }

    public readonly struct ChunkKey : IEquatable<ChunkKey>
    {
        public readonly CubeFace Face;
        public readonly int Level, X, Y;
        public int Side => 1 << Level;
        public FacePatch Patch => new(Face, new Rect(2f * X / Side - 1, 2f * Y / Side - 1, 2f / Side, 2f / Side));

        public ChunkKey(CubeFace face, int level, int x, int y)
        {
            if ((uint)face >= 6 || (uint)level > 20 || (uint)x >= (1 << level) || (uint)y >= (1 << level))
                throw new ArgumentOutOfRangeException(nameof(level), "Invalid face, level or tile coordinates.");
            Face = face;
            Level = level;
            X = x;
            Y = y;
        }

        public ChunkKey Parent => new(Face, Level - 1, X / 2, Y / 2);
        public ChunkKey Child(int quadrant)
        {
            if ((uint)quadrant > 3) throw new ArgumentOutOfRangeException(nameof(quadrant));
            return new ChunkKey(Face, Level + 1, 2 * X + (quadrant & 1), 2 * Y + (quadrant >> 1));
        }

        // Cube bases are signed permutations of integer unit axes.
        static void Basis(CubeFace face, out int3 n, out int3 u, out int3 v)
        {
            n = (int3)FacePatch.CubePoint(face, 0, 0);
            u = (int3)FacePatch.CubePoint(face, 1, 0) - n;
            v = (int3)FacePatch.CubePoint(face, 0, 1) - n;
        }

        public ChunkKey Neighbour(ChunkEdge edge)
        {
            if ((uint)edge > 3) throw new ArgumentOutOfRangeException(nameof(edge));
            int dx = edge == ChunkEdge.West ? -1 : edge == ChunkEdge.East ? 1 : 0;
            int dy = edge == ChunkEdge.South ? -1 : edge == ChunkEdge.North ? 1 : 0;
            int size = Side;
            if ((uint)(X + dx) < size && (uint)(Y + dy) < size)
                return new ChunkKey(Face, Level, X + dx, Y + dy);

            Basis(Face, out var n, out var u, out var v);
            int3 next = u * dx + v * dy;
            // Fold one half-cell onto the other face. Dot products recover odd cell centres.
            int3 p = n * (size - 1) + u * (2 * X + 1 - size + dx) + v * (2 * Y + 1 - size + dy);
            for (int i = 0; i < CubeSphere.FaceCount; i++)
            {
                Basis((CubeFace)i, out var normal, out var a, out var b);
                if (normal.Equals(next))
                    return new ChunkKey((CubeFace)i, Level, (math.dot(p, a) + size) / 2, (math.dot(p, b) + size) / 2);
            }
            throw new InvalidOperationException("Missing cube face.");
        }

        public bool Equals(ChunkKey other) => Face == other.Face && Level == other.Level && X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is ChunkKey key && Equals(key);
        public override int GetHashCode() => HashCode.Combine((int)Face, Level, X, Y);
        public override string ToString() => $"{Face}  L{Level}  [{X}, {Y}]";
    }
}

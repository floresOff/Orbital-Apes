using System;
using System.Collections.Generic;

namespace OrbitalApes.Planets
{
    // Bit order matches ChunkEdge. Use an eight-triangle fan for each 2x2 block.
    // Omitting the odd outer midpoint replaces two triangles by a single one.
    public sealed class StitchPatterns
    {
        readonly int[][] patterns = new int[16][];
        public int[] this[int mask] => patterns[mask];

        public StitchPatterns(int n)
        {
            if (n < 2 || n > CubeSphere.MaxCells || (n & 1) != 0)
                throw new ArgumentOutOfRangeException(nameof(n));
            int stride = n + 1;
            var indices = new List<int>(6*n*n);
            for (int mask = 0; mask < 16; mask++)
            {
                indices.Clear();
                for (int y = 0; y < n; y += 2)
                for (int x = 0; x < n; x += 2)
                {
                    int a = y*stride+x, b = a+2, d = a+2*stride, c = d+2;
                    int mid = a+stride+1;
                    Side(indices,mid,a,b,y == 0 && (mask & 4) != 0);
                    Side(indices,mid,b,c,x+2 == n && (mask & 2) != 0);
                    Side(indices,mid,c,d,y+2 == n && (mask & 8) != 0);
                    Side(indices,mid,d,a,x == 0 && (mask & 1) != 0);
                }
                patterns[mask] = indices.ToArray();
            }
        }

        static void Side(List<int> list, int mid, int a, int b, bool stitch)
        {
            list.Add(mid);
            list.Add(a);
            if (!stitch)
            {
                list.Add((a+b)/2);
                list.Add(mid);
                list.Add((a+b)/2);
            }
            list.Add(b);
        }
    }
}

using System;
using Unity.Mathematics;

namespace OrbitalApes.Planets
{
    // One directed integer ray per point, including reversed edges and cube corners.
    public static class BoundarySampler
    {
        public static int3 Cube(ChunkKey key, int x, int y, int cells)
        {
            if (cells < 1 || cells > CubeSphere.MaxCells || (uint)x > cells || (uint)y > cells)
                throw new ArgumentOutOfRangeException(nameof(cells));
            int d = key.Side * cells;
            int u = 2 * (key.X * cells + x) - d;
            int v = 2 * (key.Y * cells + y) - d;
            return (int3)FacePatch.CubePoint(key.Face, u, v)
                + (d - 1) * (int3)FacePatch.CubePoint(key.Face, 0, 0);
        }

        static int Gcd(int a, int b)
        {
            while (b != 0) { int r = a % b; a = b; b = r; }
            return a;
        }

        public static int3 Id(int3 cube)
        {
            var a = math.abs(cube);
            int divisor = Gcd(a.x, Gcd(a.y, a.z));
            if (divisor == 0) throw new ArgumentException("A ray cannot be zero.");
            return cube / divisor;
        }

        public static double3 Direction(int3 cube) => math.normalize((double3)Id(cube));

        // Binary unit with room for two opposing radii in a signed shader int.
        public static double Tick(double radius) => Math.Pow(2, Math.Floor(Math.Log(radius * 1.125, 2)) - 29);

        static double3 Anchor(double3 direction, double radius, double step) =>
            math.round(direction * (radius / step)) * step;

        static double AnchorStep(double tick, int side) => math.max(tick, 128 * tick / side);

        public static double3 Centre(ChunkKey key, double radius) =>
            Anchor(Direction(Cube(key, 1, 1, 2)), radius, AnchorStep(Tick(radius), key.Side));

        // All auto-LOD anchors must be multiples of every permitted edge step.
        public static double3 TreeCentre(ChunkKey key, double radius) =>
            Anchor(Direction(Cube(key, 1, 1, 2)), radius, 128 * Tick(radius));

        // Use the first dyadic sampling grid containing this ray at the configured
        // resolution. A parent and its refined edge therefore choose the same step.
        public static double3 TreePoint(int3 cube, double3 point, int side, double radius, double tick, double margin = 0)
        {
            while (side > 1 && ((cube.x | cube.y | cube.z) & 1) == 0)
            {
                cube /= 2;
                side /= 2;
            }
            double extent = radius * math.sqrt(2d) / side + margin + 64 * tick;
            double step = tick;
            while (extent > 16777216d * step) step *= 2;
            return math.round(point / step) * step;
        }

        // Inclusive cell interval touching one integer grid coordinate.
        static void Range(int coordinate, int side, int cells, out int first, out int last)
        {
            int t = coordinate + side * cells;
            first = math.max(0, (t - 1) / (2 * cells));
            last = math.min(side - 1, t / (2 * cells));
        }

        // Enumerate the 2, 3 or 4 incident domains, never loaded objects. Find the
        // finest shared binary step per component with <= 24 significant bits.
        public static double3 Weld(int3 cube, double3 point, int side, int cells, double radius, double tick)
        {
            if (!(tick > 0) || !math.all(math.isfinite(point)) || !double.IsFinite(radius) ||
                side < 1 || side > (1 << 20) || cells < 1 || cells > CubeSphere.MaxCells)
                throw new ArgumentOutOfRangeException();
            int d = side * cells;
            double anchorStep = AnchorStep(tick, side);
            double3 extent = default;
            for (int axis = 0; axis < 3; axis++)
            {
                if (math.abs(cube[axis]) != d) continue;
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                Range(cube[a], side, cells, out int x0, out int x1);
                Range(cube[b], side, cells, out int y0, out int y1);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int3 c = default;
                    c[axis] = cube[axis] / cells;
                    c[a] = 2 * x + 1 - side;
                    c[b] = 2 * y + 1 - side;
                    var centre = Anchor(Direction(c), radius, anchorStep);
                    extent = math.max(extent, math.abs(point - centre));
                }
            }
            double3 step = new double3(tick);
            for (int axis = 0; axis < 3; axis++)
                while (extent[axis] > 16777216d * step[axis]) step[axis] *= 2;
            return math.round(point / step) * step;
        }
    }
}

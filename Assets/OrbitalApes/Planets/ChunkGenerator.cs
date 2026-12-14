using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Planets
{
    // Plain buffers; uploading to a Unity Mesh is the only main-thread stage here.
    public sealed class ChunkMeshData
    {
        public readonly Vector3[] Positions, Normals;
        public readonly Vector2[] UV;
        public readonly Vector4[] Detail;
        public readonly Vector3[] ParentDelta, BroadNormals;
        public readonly Color32[] Residual;
        public readonly int[] Indices;

        internal ChunkMeshData(int cells,bool detail=false)
        {
            int length = (cells + 1) * (cells + 1);
            if (detail)
            {
                Detail=new Vector4[length];
                ParentDelta=new Vector3[length];
                BroadNormals=new Vector3[length];
            }
            Positions = new Vector3[length];
            Normals = new Vector3[length];
            UV = new Vector2[length];
            Residual = new Color32[length];
            Indices = new int[cells * cells * 6];
        }

        public Mesh Upload()
        {
            var mesh = new Mesh { name = "Surface patch", hideFlags = HideFlags.DontSave,
                indexFormat = Positions.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = Positions;
            mesh.normals = Normals;
            mesh.uv = UV;
            if (Detail!=null)
            {
                mesh.SetUVs(1,Detail);
                mesh.SetUVs(2,ParentDelta);
                mesh.SetUVs(3,BroadNormals);
            }
            mesh.colors32 = Residual;
            mesh.SetTriangles(Indices, 0);
            return mesh;
        }
    }

    public static class ChunkGenerator
    {
        internal static Vector3 Float(double3 p) => new((float)p.x, (float)p.y, (float)p.z);
        public static double3 Centre(FacePatch patch, double radius) => patch.Address.HasValue
            ? BoundarySampler.Centre(patch.Address.Value, radius) : patch.Direction64(1, 1, 2) * radius;

        // COLOR.rgb is a signed correction to the nearest float, not a tint.
        // 128 represents exactly zero. The same decode is used in PlanetVertex.hlsl.
        public static double ResidualUnit(double tick, int side) => tick * math.max(1, 128 / side) / 254d;

        public static double3 Decode(Vector3 position, Color32 packed, double unit) =>
            (double3)(float3)position + new double3(packed.r - 128, packed.g - 128, packed.b - 128) * unit;

        public static ChunkMeshData Generate(FacePatch patch, double radius, int cells, double3 centre, PlanetAtlas atlas = null)
        {
            Rect d = patch.Domain;
            if (!(d.width > 0 && d.height > 0 && d.xMin >= -1 && d.yMin >= -1 && d.xMax <= 1 && d.yMax <= 1))
                throw new ArgumentOutOfRangeException(nameof(patch));
            if (!(radius >= 1 && radius <= CubeSphere.MaxRadius)) throw new ArgumentOutOfRangeException(nameof(radius));
            if (cells < 1 || cells > CubeSphere.MaxCells) throw new ArgumentOutOfRangeException(nameof(cells));
            if (!math.all(math.isfinite(centre)) || math.length(centre) > 2 * radius)
                throw new ArgumentOutOfRangeException(nameof(centre));

            var address = patch.Address;
            if (address.HasValue && !centre.Equals(Centre(patch, radius)))
                throw new ArgumentException("An addressed patch requires its aligned anchor.", nameof(centre));
            var builder = new Builder(patch, radius, cells, centre, false, null, atlas);
            while (!builder.Complete) builder.Row();
            return builder.Data;
        }

        // Scoped to one scheduler (one radius, atlas view and preset). Cache only
        // samples, never welded positions or Mesh references. A collision is a miss.
        internal sealed class RayCache
        {
            struct Entry
            {
                public double Height;
                public int3 Ray;
                public Vector3 Normal,Broad;
                public Vector4 Diagnostic;
                public byte Rough;
            }
            readonly Entry[] entries;
            public long Hits { get; private set; }
            public long Misses { get; private set; }
            public RayCache(int count) { entries=new Entry[count]; }
            public int Capacity => entries.Length;
            public void Reset()
            {
                Array.Clear(entries,0,entries.Length);
                Hits=Misses=0;
            }

            public double Sample(int3 ray,double3 n,double radius,PlanetAtlas atlas,
                out Vector3 normal,out Vector3 broad,out Vector4 diagnostics,out byte rough)
            {
                uint h=math.hash(ray);
                h=unchecked((h^(h>>16))*0x7feb352d);
                ref var item=ref entries[(int)(h^(h>>15))&(entries.Length-1)];
                if (!item.Ray.Equals(ray))
                {
                    Misses++;
                    item.Height=atlas.Sample(n,radius,out var a,out item.Diagnostic,out var b,out double r);
                    item.Normal=Float(a);
                    item.Broad=Float(b);
                    item.Rough=(byte)math.round(255*math.saturate(r));
                    item.Ray=ray;
                }
                else Hits++;
                normal=item.Normal;
                broad=item.Broad;
                diagnostics=item.Diagnostic;
                rough=item.Rough;
                return item.Height;
            }
        }

        // The fixed and dynamic modes share sampling and storage. No Mesh API here.
        public sealed class Builder
        {
            readonly FacePatch patch;
            readonly double radius, tick, unit;
            readonly int cells;
            readonly double3 centre;
            readonly bool tree;
            readonly PlanetAtlas atlas;
            readonly RayCache cache;
            readonly bool terrain;
            int y, t;
            public ChunkMeshData Data { get; }
            public bool Complete => y > cells;

            public Builder(ChunkKey key, double radius, int cells, PlanetAtlas atlas = null)
                : this(key.Patch, radius, cells, BoundarySampler.TreeCentre(key, radius), true, null, atlas) { }

            internal Builder(FacePatch patch, double radius, int cells, double3 centre, bool tree,
                             ChunkMeshData reusable = null, PlanetAtlas atlas = null, RayCache cache = null)
            {
                if (cells < 1 || cells > CubeSphere.MaxCells || !(radius >= 1 && radius <= CubeSphere.MaxRadius))
                    throw new ArgumentOutOfRangeException();
                this.patch = patch;
                this.radius = radius;
                this.cells = cells;
                this.centre = centre;
                this.tree = tree;
                this.atlas = atlas;
                this.cache=cache;
                terrain = atlas != null;
                if (terrain) atlas.Prepare();
                tick = BoundarySampler.Tick(radius);
                unit = ResidualUnit(tick, patch.Address?.Side ?? 1);
                if (reusable != null && reusable.Indices.Length != cells*cells*6)
                    throw new ArgumentException("Incompatible scratch resolution",nameof(reusable));
                Data = reusable ?? new ChunkMeshData(cells,terrain && atlas.Mode!=DetailMode.Canonical);
            }

            public void Row()
            {
                if (Complete) throw new InvalidOperationException();
                var address = patch.Address;
                var data = Data;
                int stride = cells + 1;
                for (int x = 0; x <= cells; x++)
                {
                    int i = y * stride + x;
                    bool edge = address.HasValue && (x == 0 || y == 0 || x == cells || y == cells);
                    bool canonical = edge || (terrain && address.HasValue);
                    var cube = canonical ? BoundarySampler.Cube(address.Value, x, y, cells) : default;
                    var ray=canonical ? BoundarySampler.Id(cube) : default;
                    var n=canonical ? math.normalize((double3)ray) : patch.Direction64(x,y,cells);
                    double height;
                    byte rough=255;
                    Vector3 normal,broad;
                    Vector4 diagnostic=default;
                    if (cache!=null)
                        height=cache.Sample(ray,n,radius,atlas,out normal,out broad,out diagnostic,out rough);
                    else
                    {
                        double3 a=n,b=n;
                        double r=0;
                        height=terrain ? atlas.Sample(n,radius,out a,out diagnostic,out b,out r) : 0;
                        normal=Float(a);
                        broad=Float(b);
                        if (terrain && atlas.Extra>0) rough=(byte)math.round(255*math.saturate(r));
                    }
                    if (data.Detail!=null)
                    {
                        data.Detail[i]=diagnostic;
                        data.BroadNormals[i]=broad;
                    }
                    var point = n * (radius + height);
                    if (edge) point = tree
                        ? BoundarySampler.TreePoint(cube, point, address.Value.Side, radius, tick, !terrain ? 0 : PlanetAtlas.MaxHeight)
                        : BoundarySampler.Weld(cube, point, address.Value.Side, cells, radius, tick);
                    data.Positions[i] = Float(point - centre);
                    var error = point - centre - (double3)(float3)data.Positions[i];
                    var rgb = math.clamp(math.round(error / unit), -127, 127) + 128;
                    data.Residual[i] = new Color32((byte)rgb.x, (byte)rgb.y, (byte)rgb.z, rough);
                    data.Normals[i] = normal;
                    data.UV[i] = new Vector2((float)x / cells, (float)y / cells);
                    if (x == cells || y == cells) continue;
                    data.Indices[t++] = i;
                    data.Indices[t++] = i + 1;
                    data.Indices[t++] = i + stride;
                    data.Indices[t++] = i + 1;
                    data.Indices[t++] = i + stride + 1;
                    data.Indices[t++] = i + stride;
                }
                y++;
                if (Complete && tree && data.ParentDelta!=null) ParentOffsets();
            }

            // Even child samples coincide with the parent lattice. Interpolate
            // along the parent's alternating fan diagonals. Never move a seam.
            void ParentOffsets()
            {
                int s=cells+1;
                for (int j=1;j<cells;j++)
                for (int i=1;i<cells;i++)
                {
                    bool oddX=(i&1)!=0, oddY=(j&1)!=0;
                    if (!oddX && !oddY) continue;
                    int d=oddX ? 1 : s;
                    if (oddX && oddY) d=((i^j)&2)==0 ? s+1 : s-1;
                    int k=j*s+i;
                    Data.ParentDelta[k]=(Data.Positions[k-d]+Data.Positions[k+d])*.5f-Data.Positions[k];
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace OrbitalApes.Planets
{
    public enum ChunkState { Active, Released }

    public sealed class PlanetChunk
    {
        public ChunkKey Key { get; }
        public double3 Centre { get; }
        public int Cells { get; }
        public Rect Domain => Key.Patch.Domain;
        public Mesh Mesh { get; internal set; }
        public MeshRenderer Renderer { get; }
        public ChunkState State { get; private set; }
        internal readonly MeshFilter Filter;
        internal float MorphStart, MergeWeight;
        internal int Mask;
        internal int IndexCount;

        internal PlanetChunk(ChunkKey key, double3 centre, int cells, Material material, Mesh mesh, int layer)
        {
            Key = key;
            Centre = centre;
            Cells = cells;
            var go = new GameObject(key.ToString()) { hideFlags = HideFlags.DontSave, layer = layer };
            Filter = go.AddComponent<MeshFilter>();
            Renderer = go.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial = material;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
            Renderer.lightProbeUsage = LightProbeUsage.Off;
            Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Filter.sharedMesh = Mesh = mesh;
            IndexCount = (int)mesh.GetIndexCount(0);
        }

        internal static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        internal void Retire()
        {
            State = ChunkState.Released;
            if (Renderer)
            {
                Renderer.enabled = false;
                Filter.sharedMesh = null;
                Release(Renderer.gameObject);
            }
            Release(Mesh);
            Mesh = null;
        }
    }

    // One instance per surface. Positions are planet-relative until Project().
    public sealed class ChunkManager : IDisposable
    {
        readonly Dictionary<ChunkKey, PlanetChunk> chunks = new();
        readonly MaterialPropertyBlock block = new();
        readonly Material material;
        readonly int layer;
        double3 relativeCentre;
        Quaternion orientation = Quaternion.identity;
        double3 pivot, pivotWorld;
        double3x3 axes = double3x3.identity;
        double tick;
        int view;
        public double3x3 Axes => axes;
        bool boundaries = true, colours;
        public int Count => chunks.Count;
        public int Level { get; private set; }
        public int Side => 1 << Level;
        public int Cells { get; private set; }
        public double Radius { get; private set; }
        public int Vertices => Count * (Cells + 1) * (Cells + 1);
        int treeIndices;
        public bool Automatic { get; private set; }
        public int Triangles => Automatic ? treeIndices / 3 : Count * Cells * Cells * 2;
        public int Generations { get; private set; }
        public double LastBuildMs { get; private set; }
        public double LastSingleMs { get; private set; }
        public ChunkKey Selected { get; private set; }
        public Dictionary<ChunkKey, PlanetChunk>.ValueCollection Active => chunks.Values;

        public PlanetAtlas Atlas { get; }
        public ChunkManager(Material material, int layer = 0, PlanetAtlas atlas = null)
        {
            Atlas = atlas;
            if (atlas)
            {
                atlas.Prepare();
                boundaries=false;
                view=3;
                if(Application.isPlaying)
                {
                    var library=Resources.Load<SurfaceLibrary>("ElyriaGround");
                    if(!library) throw new InvalidOperationException("Missing ElyriaGround import");
                    block.SetTexture("_GroundPigment",library.pigment);
                    block.SetTexture("_GroundShape",library.structure);
                }
                block.SetTexture("_Atlas",atlas.map);
            }
            this.material = material;
            this.layer = layer;
        }

        static double Elapsed(long start) => (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;

        public void Configure(int level, int cells, double radius)
        {
            if ((uint)level > 3) throw new ArgumentOutOfRangeException(nameof(level));
            if (cells < 1 || cells > 64) throw new ArgumentOutOfRangeException(nameof(cells));
            if (!(radius >= 1 && radius <= CubeSphere.MaxRadius)) throw new ArgumentOutOfRangeException(nameof(radius));
            long start = Stopwatch.GetTimestamp();
            Clear();
            Automatic = false;
            LastSingleMs = 0;
            Level = level;
            Cells = cells;
            Radius = radius;
            UpdatePivot();
            Selected = new ChunkKey(CubeFace.Back, level, (Side - 1) / 2, Side / 2);
            for (int face = 0; face < 6; face++)
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
                Create(new ChunkKey((CubeFace)face, level, x, y));
            LastBuildMs = Elapsed(start);
        }

        internal void BeginTree(double radius, int cells)
        {
            Clear();
            Automatic = true;
            Radius = radius;
            Cells = cells;
            Level = 0;
            treeIndices = 0;
            UpdatePivot();
        }

        internal PlanetChunk Prepare(ChunkKey key, Mesh mesh)
        {
            var c = new PlanetChunk(key, BoundarySampler.TreeCentre(key,Radius), Cells, material, mesh, layer);
            c.Renderer.enabled = false;
            Generations++;
            return c;
        }

        internal void Activate(PlanetChunk c)
        {
            Project(c);
            chunks.Add(c.Key,c);
            treeIndices += c.IndexCount;
            c.Renderer.enabled = true;
        }

        internal void Stitch(ChunkKey key, int mask, StitchPatterns patterns)
        {
            var c = chunks[key];
            if (mask == c.Mask) return;
            var indices = patterns[mask];
            c.Mesh.SetTriangles(indices,0,false);
            treeIndices += indices.Length - c.IndexCount;
            c.IndexCount = indices.Length;
            c.Mask = mask;
        }

        internal void Drop(ChunkKey key)
        {
            var c = chunks[key];
            treeIndices -= c.IndexCount;
            chunks.Remove(key);
            c.Retire();
        }

        void RequireFixed()
        {
            if (Automatic) throw new InvalidOperationException("The scheduler owns dynamic chunks.");
        }

        public PlanetChunk Find(ChunkKey key) => chunks.TryGetValue(key, out var chunk) ? chunk : null;

        public PlanetChunk Create(ChunkKey key)
        {
            RequireFixed();
            if (key.Level != Level || Cells == 0 || chunks.ContainsKey(key))
                throw new InvalidOperationException("Expected a vacant key on the configured level.");
            var centre = ChunkGenerator.Centre(key.Patch, Radius);
            var mesh = ChunkGenerator.Generate(key.Patch, Radius, Cells, centre, Atlas).Upload();
            var chunk = new PlanetChunk(key, centre, Cells, material, mesh, layer);
            chunks.Add(key, chunk);
            Project(chunk);
            Generations++;
            return chunk;
        }

        public void Rebuild(ChunkKey key)
        {
            RequireFixed();
            long start = Stopwatch.GetTimestamp();
            var chunk = chunks[key];
            var next = ChunkGenerator.Generate(key.Patch, Radius, Cells, chunk.Centre, Atlas).Upload();
            var old = chunk.Mesh;
            chunk.Filter.sharedMesh = chunk.Mesh = next;
            PlanetChunk.Release(old);
            Generations++;
            LastSingleMs = Elapsed(start);
        }

        public bool Remove(ChunkKey key)
        {
            RequireFixed();
            if (!chunks.TryGetValue(key, out var item)) return false;
            chunks.Remove(key);
            item.Retire();
            return true;
        }

        public void Select(ChunkKey key)
        {
            if (!chunks.ContainsKey(key)) throw new KeyNotFoundException();
            var prior = Find(Selected);
            Selected = key;
            if (prior != null) Style(prior);
            Style(chunks[key]);
        }

        public void Diagnostics(int mode, bool edges, bool tint)
        {
            view = mode;
            boundaries = edges;
            colours = tint;
            foreach (var chunk in chunks.Values) Style(chunk);
        }

        internal void ApproachParent(PlanetChunk chunk,float weight)
        {
            if (chunk.MergeWeight==weight) return;
            chunk.MergeWeight=weight;
            Style(chunk);
        }

        void Style(PlanetChunk chunk)
        {
            var key = chunk.Key;
            // Each pair of opposing faces owns two colours. Adjacent faces never share a pair.
            int palette = Automatic ? key.Level % 6 : ((int)key.Face / 2) * 2 + ((key.X + key.Y) & 1);
            block.SetFloat("_Cells", Cells);
            block.SetFloat("_View", view);
            block.SetFloat("_MorphStart",chunk.MorphStart);
            block.SetFloat("_MergeWeight",chunk.MergeWeight);
            block.SetFloat("_Chunk", 1);
            if (Atlas)
            {
                Vector4 anchor=ChunkGenerator.Float(chunk.Centre);
                anchor.w=Atlas.Mode==DetailMode.Canonical ? 0 : 1;
                block.SetVector("_Anchor",anchor);
                block.SetVector("_GroundPhase",ChunkGenerator.Float(SurfaceLibrary.Phase(chunk.Centre)));
            }
            block.SetFloat("_Boundaries", boundaries ? 1 : 0);
            block.SetFloat("_Selected", !Automatic && key.Equals(Selected) && (colours || boundaries) ? 1 : 0);
            block.SetFloat("_Colour", colours || view==8 ? palette + 1 : 0);
            // Transfer signed ticks without losing integer bits to float property storage.
            double3 offset = (chunk.Centre - pivot) / tick;
            double3 high = math.floor(offset / 4096);
            block.SetVector("_OffsetHigh", new Vector4((float)high.x, (float)high.y, (float)high.z,
                (float)ChunkGenerator.ResidualUnit(tick, key.Side)));
            block.SetVector("_OffsetLow", ChunkGenerator.Float(offset - high * 4096));
            block.SetVector("_Pivot", new Vector4((float)pivotWorld.x, (float)pivotWorld.y,
                (float)pivotWorld.z, (float)tick));
            chunk.Renderer.SetPropertyBlock(block);
        }

        public void Project(double3 bodyMinusOrigin, Quaternion rotation, double3x3? preciseAxes=null)
        {
            if ((!preciseAxes.HasValue || axes.Equals(preciseAxes.Value)) && relativeCentre.Equals(bodyMinusOrigin) && orientation.Equals(rotation)) return;
            relativeCentre = bodyMinusOrigin;
            orientation = rotation;
            axes = preciseAxes ?? Rotation(rotation);
            if (Radius > 0) UpdatePivot();
            foreach (var item in chunks.Values) Project(item);
        }

        public static double3x3 Rotation(Quaternion rotation)
        {
            var q = math.normalize(new double4(rotation.x, rotation.y, rotation.z, rotation.w));
            double3 Rotate(double3 p) => p + 2 * math.cross(q.xyz, math.cross(q.xyz, p) + q.w * p);
            return new double3x3(Rotate(new double3(1,0,0)), Rotate(new double3(0,1,0)), Rotate(new double3(0,0,1)));
        }

        void UpdatePivot()
        {
            tick = BoundarySampler.Tick(Radius);
            // Close to the surface, rotate only small displacements about a common
            // planet-space pivot. For distant views keep the pivot at the planet centre.
            pivot = math.length(relativeCentre) <= 1.1 * Radius
                ? math.round(math.mul(math.transpose(axes), -relativeCentre) / tick) * tick : default;
            pivotWorld = relativeCentre + math.mul(axes, pivot);
        }

        void Project(PlanetChunk item)
        {
            var rotated = math.mul(axes, item.Centre);
            item.Renderer.transform.SetPositionAndRotation(ChunkGenerator.Float(relativeCentre + rotated), orientation);
            Style(item);
        }

        void Clear()
        {
            foreach (var chunk in chunks.Values) chunk.Retire();
            chunks.Clear();
        }

        public void Dispose() => Clear();
    }
}

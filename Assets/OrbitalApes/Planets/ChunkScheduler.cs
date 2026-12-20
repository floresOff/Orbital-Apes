using System;
using System.Diagnostics;
using Unity.Mathematics;

namespace OrbitalApes.Planets
{
    // One writer, one staged replacement. The bounded priority queue is revalidated
    // against the committed tree every frame. No worker owns Unity objects.
    public sealed class ChunkScheduler : IDisposable
    {
        public const int Cells = 16;
        // CPU + graphics buffer estimate, one temporary managed copy and object allowance.
        const int BytesPerChunk = 3*36*(Cells+1)*(Cells+1) + 8*6*Cells*Cells + 8192;
        readonly ChunkManager manager;
        readonly StitchPatterns patterns = new(Cells);
        readonly PlanetChunk[] staged = new PlanetChunk[4];
        readonly Request[] queue;
        int length, ready;
        Request current;
        ChunkGenerator.Builder builder;
        // Only a completed upload returns its buffers. The single writer fills
        // every array again before upload; no active Mesh references these arrays.
        ChunkMeshData scratch;
        ChunkGenerator.RayCache samples;
        public long SampleHits=>samples?.Hits??0;
        public long SampleMisses=>samples?.Misses??0;
#if OA_GEOM_REVIEW && !UNITY_EDITOR
        public static bool BypassCache;
#endif
        public int CacheBytes { get; private set; }
        internal bool RetainVenets;
        public double BootstrapMs {get;}
        public int BootstrapLeaves {get;}
        public PlanetQuadtree Tree { get; }
        public LODSettings Settings { get; }
        public int Pending { get; private set; }
        public int Staged => ready;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || OA_R1_STRESS || OA_DETAIL_BENCH
        public PlanetChunk Prepared(int index) => staged[index];
        public ChunkMeshData InProgress => builder?.Data;
#endif
        public int Visible { get; private set; }
        public int MinLevel { get; private set; }
        public int MaxLevel { get; private set; }
        public int Splits { get; private set; }
        public int Merges { get; private set; }
        public int Cancelled { get; private set; }
        public int Uploads { get; private set; }
        public double SelectionMs { get; private set; }
        public double GenerationMs { get; private set; }
        public double UploadMs { get; private set; }
        // UploadMs includes the entire atomic swap. The following subphases
        // are reported separately so the soft budget can be audited.
        public double MeshMs { get; private set; }
        public double StitchMs { get; private set; }
        public double ReleaseMs { get; private set; }
        public double MaxRowMs { get; private set; }
        public double MaxCreateMs { get; private set; }
        public double MaxUploadMs { get; private set; }
        public double CommitMs { get; private set; }
        public double CancelMs { get; private set; }
        int Allocation => BytesPerChunk+(manager.Atlas && manager.Atlas.Mode!=DetailMode.Canonical ? 3*40*(Cells+1)*(Cells+1) : 0);
        public double GeometryMiB => ((Tree.Leaves + ready + (builder == null ? 0 : 1))*Allocation+CacheBytes)/1048576d;
        public string Reason { get; private set; } = "ROOTS";
        // Diagnostic inspection holds topology only. Projection and culling remain live.
        public bool Hold { get; set; }
        public bool Busy => current.Node != null;
        public ChunkKey? Target => current.Node?.Key;

        readonly struct Request
        {
            public readonly QuadtreeNode Node, Source;
            public readonly bool Split;
            public readonly double Priority;
            public int Cost => Split ? 4 : 1;
            public Request(QuadtreeNode node, QuadtreeNode source, bool split, double priority)
            {
                Node = node;
                Source = source;
                Split = split;
                Priority = priority;
            }
        }

        public ChunkScheduler(ChunkManager manager, double radius, LODSettings settings)
            : this(manager,radius,settings,null) {}

        internal ChunkScheduler(ChunkManager manager,double radius,LODSettings settings,
            ChunkGenerator.RayCache reusable,bool district=false)
        {
            long started=Stopwatch.GetTimestamp();
            settings.Validate();
            this.manager = manager;
            Settings = settings;
            Tree = new PlanetQuadtree(radius,Cells,manager.Atlas);
            queue = new Request[settings.maxPending];
            // Use only budget left over after the full leaf cap and staging.
#if OA_GEOM_REVIEW && !UNITY_EDITOR
            if (!BypassCache)
#endif
            if (manager.Atlas && manager.Atlas.Extra>0)
            {
                long spare=settings.memoryMiB*1048576L-(settings.maxActive+4L)*Allocation;
                int count=32768;
                while (count>=4096 && count*64+128>spare) count/=2;
                if (count>=4096)
                {
                    if(reusable?.Capacity==count)
                    {
                        reusable.Reset();
                        samples=reusable;
                    }
                    else samples=new ChunkGenerator.RayCache(count);
                    CacheBytes=count*64+128;
                }
            }
            manager.BeginTree(radius,Cells);
            RetainVenets=district && manager.Atlas && manager.Atlas.HasVenets;
            if(RetainVenets)
            {
                int budget=(int)((Settings.memoryMiB*1048576L-CacheBytes)/Allocation)-4;
                VenetsFootprint.Seed(Tree,Settings.maxLevel,math.min(Settings.maxActive,budget));
            }
            // Only materialise the final leaves of the initial topology.
            // No intermediate parent meshes and no seam opened between ticks.
            foreach(var node in Tree.Nodes)
            {
                if(!node.Leaf)continue;
                var key=node.Key;
                var job=new ChunkGenerator.Builder(key.Patch,radius,Cells,
                    BoundarySampler.TreeCentre(key,radius),true,scratch,manager.Atlas,RetainVenets?samples:null);
                while(!job.Complete)job.Row();
                manager.Activate(Upload(key,job.Data));
                if(RetainVenets)Restitch(node);
                scratch=job.Data;
            }
            BootstrapLeaves=Tree.Leaves;
            BootstrapMs=Ms(started);
        }

        PlanetChunk Upload(ChunkKey key, ChunkMeshData data)
        {
            var mesh = data.Upload();
            mesh.SetTriangles(patterns[0],0,false);
            return manager.Prepare(key,mesh);
        }

        static double Ms(long start) => (Stopwatch.GetTimestamp()-start)*1000d/Stopwatch.Frequency;

        void Offer(Request r)
        {
            if (r.Node == current.Node) return;
            int index = 0;
            while (index < length && queue[index].Priority >= r.Priority)
            {
                if (queue[index].Node == r.Node) return;
                index++;
            }
            int old = index;
            while (old < length && queue[old].Node != r.Node) old++;
            if (old < length)
            {
                Pending -= queue[old].Cost;
                Array.Copy(queue,old+1,queue,old,length-old-1);
                length--;
            }
            int keep = length, total = Pending + r.Cost;
            while (keep > index && total > Settings.maxPending) total -= queue[--keep].Cost;
            if (total > Settings.maxPending) return;
            Array.Copy(queue,index,queue,index+1,keep-index);
            queue[index] = r;
            length = keep+1;
            Pending = total;
        }

        // Do not collapse the very support ring that a more detailed neighbour needs.
        bool MergeWanted(QuadtreeNode n)
        {
            if (n.Required || !n.WantsMerge(Settings) || !Tree.CanMerge(n)) return false;
            foreach (var child in n.Children)
            foreach (var key in child.Adjacent)
            {
                var other = Tree.Find(key);
                if (other != null && other.Parent != n && other.WantsSplit(Settings)) return false;
            }
            return true;
        }

        bool Capacity => Tree.Leaves+3 <= Settings.maxActive &&
            (Tree.Leaves+4L)*Allocation + CacheBytes <= Settings.memoryMiB*1048576L;

        void Evaluate(LODView view)
        {
            Tree.Evaluate(view,Settings.heightMargin);
            if(RetainVenets)VenetsFootprint.Retain(Tree,Settings.maxLevel);
        }

        void Select(LODView view)
        {
            Evaluate(view);
            if (manager.Atlas)
                foreach (var node in Tree.Nodes)
                    if (node.WantsSplit(Settings)) Tree.ProtectSupport(node);
            if (Busy && !(current.Split ? current.Source.WantsSplit(Settings) : MergeWanted(current.Node)))
                Cancel();
            length = 0;
            Pending = Busy ? current.Cost-ready : 0;
            bool capacity = Capacity, limited = false;
            foreach (var node in Tree.Nodes)
            {
                if (node.Leaf)
                {
                    if (!node.WantsSplit(Settings)) continue;
                    if (!capacity) { limited = true; continue; }
                    var target = Tree.Prerequisite(node);
                    Offer(new Request(target,node,true,2 + node.Priority(view)/Settings.splitPixels));
                }
                else if (MergeWanted(node))
                    Offer(new Request(node,node,false,1 + (node.Visible ? 0 : 1) + node.Key.Level*.01));
            }
            if (!Busy && length > 0)
            {
                current = queue[0];
                current.Node.Phase = current.Split ? NodePhase.SplitRequested : NodePhase.MergeRequested;
                Reason = current.Split ? current.Source == current.Node ? "SSE HIGH" : "BALANCE 2:1"
                    : current.Node.Visible ? "SSE LOW" : "CULLED";
            }
            else if (!Busy) Reason = limited ? "LIMIT" : "STABLE";
            Array.Clear(queue,0,queue.Length);
        }

        public void Tick(LODView view)
        {
            long start = Stopwatch.GetTimestamp();
            GenerationMs = UploadMs = MeshMs = StitchMs = ReleaseMs = CancelMs = 0;
            MaxRowMs = MaxCreateMs = MaxUploadMs = CommitMs = 0;
            bool advanced = false;
            Uploads = 0;
            if (Hold)
            {
                Cancel();
                Pending = 0;
                Reason = "HOLD";
                Evaluate(view);
            }
            else Select(view);
            SelectionMs = Ms(start) - CancelMs;
            if (Busy)
            {
                current.Node.Phase = NodePhase.Generating;
                while (ready < current.Cost && GenerationMs < Settings.generationMs && Uploads < Settings.maxUploads &&
                       UploadMs < Settings.uploadMs)
                {
                    var key = current.Split ? current.Node.Key.Child(ready) : current.Node.Key;
                    start = Stopwatch.GetTimestamp();
                    if (builder == null)
                    {
                        builder = new ChunkGenerator.Builder(key.Patch,Tree.Radius,Cells,
                            BoundarySampler.TreeCentre(key,Tree.Radius),true,scratch,manager.Atlas,samples);
                        scratch = null;
                        MaxCreateMs = Math.Max(MaxCreateMs,Ms(start));
                    }
                    // A sub-timer budget must still advance one row per tick.
                    while (!builder.Complete && (!advanced || GenerationMs + Ms(start) < Settings.generationMs))
                    {
                        long row = Stopwatch.GetTimestamp();
                        builder.Row();
                        MaxRowMs = Math.Max(MaxRowMs,Ms(row));
                        advanced = true;
                    }
                    GenerationMs += Ms(start);
                    if (!builder.Complete) break;
                    start = Stopwatch.GetTimestamp();
                    staged[ready++] = Upload(key,builder.Data);
                    scratch = builder.Data;
                    builder = null;
                    Uploads++;
                    Pending--;
                    double cost = Ms(start);
                    UploadMs += cost;
                    MeshMs += cost;
                    MaxUploadMs = Math.Max(MaxUploadMs,cost);
                }
                if (ready == current.Cost)
                {
                    current.Node.Phase = NodePhase.Ready;
                    if (UploadMs < Settings.uploadMs)
                    {
                        start = Stopwatch.GetTimestamp();
                        Commit();
                        CommitMs = Ms(start);
                        UploadMs += CommitMs;
                        start = Stopwatch.GetTimestamp();
                        Evaluate(view);
                        SelectionMs += Ms(start);
                    }
                }
            }
            start = Stopwatch.GetTimestamp();
            MinLevel = 20;
            MaxLevel = Visible = 0;
            foreach (var node in Tree.Nodes)
            {
                if (!node.Leaf) continue;
                MinLevel = math.min(MinLevel,node.Key.Level);
                MaxLevel = math.max(MaxLevel,node.Key.Level);
                if (node.Visible) Visible++;
                var chunk=manager.Find(node.Key);
                var renderer = chunk.Renderer;
                // Reverse only the interior offset over the parent hysteresis band.
                // Do not contract support leaves adjacent to finer terrain.
                if (manager.Atlas && manager.Atlas.Extra>0 && node.Parent!=null && node.Visible)
                {
                    var p=node.Parent;
                    float weight=p.Pixels>=Settings.splitPixels || p.Required || !Tree.CanMerge(p) ? 0 :
                        1-math.smoothstep(Settings.mergePixels,Settings.splitPixels,(float)p.Pixels);
                    manager.ApproachParent(chunk,math.round(weight*128)/128);
                }
                if (renderer.enabled != node.Visible) renderer.enabled = node.Visible;
            }
            SelectionMs += Ms(start);
        }

        void Restitch(QuadtreeNode node) => manager.Stitch(node.Key,Tree.StitchMask(node),patterns);

        void Commit()
        {
            var root = current.Node;
            var ring = root.Children;
            if (current.Split)
            {
                Tree.Split(root);
                ring = root.Children;
                Splits++;
            }
            else
            {
                Tree.Merge(root);
                Merges++;
            }
            // No yield between installing the incoming meshes, updating the one-ring
            // indices and retiring the old coverage. Staged poses may predate a shift.
            for (int i=0;i<ready;i++)
            {
                if (current.Split && manager.Atlas && manager.Atlas.Extra>0)
                    staged[i].MorphStart=UnityEngine.Time.time;
                manager.Activate(staged[i]);
                staged[i] = null;
            }
            long start = Stopwatch.GetTimestamp();
            if (!current.Split) Restitch(root);
            foreach (var child in ring)
            {
                if (current.Split) Restitch(child);
                foreach (var key in child.Adjacent)
                {
                    var adjacent = Tree.Find(key);
                    if (adjacent != null && adjacent.Leaf && adjacent.Parent != root) Restitch(adjacent);
                }
            }
            StitchMs = Ms(start);
            start = Stopwatch.GetTimestamp();
            if (current.Split) manager.Drop(root.Key);
            else foreach (var child in ring) manager.Drop(child.Key);
            ReleaseMs = Ms(start);
            ready = 0;
            current = default;
        }

        void Cancel()
        {
            if (!Busy) return;
            long start = Stopwatch.GetTimestamp();
            for (int i=0;i<ready;i++)
            {
                staged[i].Retire();
                staged[i] = null;
            }
            current.Node.Phase = current.Node.Leaf ? NodePhase.Leaf : NodePhase.Branch;
            ready = 0;
            builder = null;
            scratch = null;
            current = default;
            Cancelled++;
            CancelMs = Ms(start);
        }

        internal ChunkGenerator.RayCache DetachCache()
        {
            var storage=samples;
            samples=null;
            CacheBytes=0;
            return storage;
        }

        public void Dispose()
        {
            Cancel();
            scratch = null;
            samples=null;
            CacheBytes=0;
            Pending = length = 0;
        }
    }
}

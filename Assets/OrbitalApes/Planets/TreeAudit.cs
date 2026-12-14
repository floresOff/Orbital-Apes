#if UNITY_EDITOR || DEVELOPMENT_BUILD || OA_R1_STRESS || OA_DETAIL_BENCH
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OrbitalApes.Planets
{
    // Test-only. Independently validate the renderer set after each scheduler tick.
    public sealed class TreeAudit
    {
        readonly HashSet<Mesh> meshes = new();
        readonly HashSet<ChunkKey> keys = new();
        readonly HashSet<ChunkKey> verified = new();
        readonly List<int> indices = new(1536);
        readonly StitchPatterns patterns = new(ChunkScheduler.Cells);
        ChunkKey? last;
        int age;
        public int Longest { get; private set; }

        static void Require(bool ok,string detail)
        {
            if (!ok) throw new InvalidOperationException(detail);
        }

        public void Check(ChunkManager manager, ChunkScheduler scheduler, bool full = false)
        {
            var tree = scheduler.Tree;
            var settings = scheduler.Settings;
            meshes.Clear();
            keys.Clear();
            int leaves=0, roots=0, rendering=0, work=0, triangles=0;
            double area=0;
            foreach(var n in tree.Nodes)
            {
                var k=n.Key;
                Require(keys.Add(k) && tree.Find(k)==n,"duplicate node");
                if (k.Level==0)
                {
                    Require(n.Parent==null,"root parent");
                    roots++;
                }
                else Require(n.Parent!=null && tree.Find(k.Parent)==n.Parent &&
                    n.Parent.Children[(k.X&1)+2*(k.Y&1)]==n,"orphan");
                if (n.Phase==NodePhase.Generating || n.Phase==NodePhase.Ready)
                {
                    Require(scheduler.Target.HasValue && scheduler.Target.Value.Equals(k),"stale phase");
                    work++;
                }
                else Require(n.Phase==(n.Leaf ? NodePhase.Leaf : NodePhase.Branch),"stuck transition");

                var c=manager.Find(k);
                if (!n.Leaf)
                {
                    Require(c==null && n.Children.Length==4,"branch overlap");
                    for(int i=0;i<4;i++) Require(tree.Find(k.Child(i))==n.Children[i] &&
                        n.Children[i].Parent==n,"wrong child");
                    continue;
                }
                leaves++;
                area+=1d/((double)k.Side*k.Side);
                Require(c!=null && c.State==ChunkState.Active && c.Mesh && meshes.Add(c.Mesh)
                    && c.Filter.sharedMesh==c.Mesh && c.Renderer.enabled==n.Visible,"active Mesh");
                if (n.Visible) rendering++;
                bool first=verified.Add(k);
                int mask=0;
                for(int e=0;e<4;e++)
                {
                    var next=n.Adjacent[e];
                    if (first || full)
                    {
                        bool back=false;
                        for(int b=0;b<4;b++) back |= next.Neighbour((ChunkEdge)b).Equals(k);
                        Require(back && k.Neighbour((ChunkEdge)e).Equals(next),"neighbour reciprocity");
                    }
                    if (tree.Find(next)!=null) continue;
                    Require(k.Level>0 && tree.Find(next.Parent)?.Leaf==true,"unbalanced edge");
                    mask|=1<<e;
                }
                var expected=patterns[mask];
                Require(mask==c.Mask && c.Mesh.GetIndexCount(0)==expected.Length,"stale seam");
                triangles+=expected.Length/3;
                if (full || first)
                {
                    c.Mesh.GetTriangles(indices,0);
                    for(int i=0;i<indices.Count;i++) Require(indices[i]==expected[i],"index mismatch");
                }
            }
            Require(area==6 && roots==6 && leaves==tree.Leaves && leaves==manager.Count &&
                rendering==scheduler.Visible && manager.Triangles==triangles,"coverage");
            Require(work==(scheduler.Busy?1:0) && scheduler.Pending>=0 &&
                scheduler.Pending<=settings.maxPending && leaves<=settings.maxActive &&
                scheduler.GeometryMiB<=settings.memoryMiB && scheduler.Uploads<=settings.maxUploads,"limits");
            for(int i=0;i<scheduler.Staged;i++)
            {
                var c=scheduler.Prepared(i);
                Require(c.Mesh && meshes.Add(c.Mesh) && !c.Renderer.enabled &&
                    manager.Find(c.Key)==null && c.Filter.sharedMesh==c.Mesh,"invalid staging");
            }
            age=scheduler.Busy ? (Nullable.Equals(last,scheduler.Target)?age+1:1) : 0;
            Longest=Math.Max(Longest,age);
            Require(age<256,"generation watchdog");
            last=scheduler.Target;
        }
    }
}
#endif

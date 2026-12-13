using System.Collections.Generic;
using NUnit.Framework;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class QuadtreeTests
    {
        const double R = 1200000;
        const int N = ChunkScheduler.Cells;

        static void CheckTree(PlanetQuadtree tree)
        {
            double area = 0;
            int leaves = 0;
            foreach (var node in tree.Nodes)
            {
                if (!node.Leaf)
                {
                    Assert.AreEqual(4,node.Children.Length);
                    for (int i=0;i<4;i++)
                    {
                        Assert.AreSame(node,node.Children[i].Parent);
                        Assert.AreEqual(node.Key.Child(i),node.Children[i].Key);
                    }
                    continue;
                }
                Assert.AreSame(node,tree.Find(node.Key));
                leaves++;
                area += 1d/(node.Key.Side*(double)node.Key.Side);
                for (int e=0;e<4;e++)
                {
                    var key = node.Key.Neighbour((ChunkEdge)e);
                    if (tree.Find(key)==null) Assert.IsTrue(tree.Find(key.Parent).Leaf);
                }
            }
            Assert.AreEqual(6,area);
            Assert.AreEqual(tree.Leaves,leaves);
        }

        [Test]
        public void SixRootsAndBalancedRoundTrip()
        {
            var tree = new PlanetQuadtree(R,N);
            var first = tree.Find(new ChunkKey(CubeFace.Top,0,0,0));
            tree.Split(first);
            var corner = first.Children[0];
            Assert.Throws<System.InvalidOperationException>(()=>tree.Split(corner));
            while (tree.Prerequisite(corner)!=corner) tree.Split(tree.Prerequisite(corner));
            tree.Split(corner);
            CheckTree(tree);
            Assert.IsFalse(tree.CanMerge(first));
            tree.Merge(corner);
            for (int i=0;i<6;i++)
            {
                var root = tree.Find(new ChunkKey((CubeFace)i,0,0,0));
                if (!root.Leaf) tree.Merge(root);
            }
            Assert.AreEqual(6,tree.Leaves);
            CheckTree(tree);
        }

        static LODView View(double altitude,double fov=60,int pixels=1080) =>
            new(new double3(0,0,-R-altitude),new double3(0,0,1),new double3(0,1,0),fov,pixels,16d/9);

        [Test]
        public void CurvatureProjectionAndHysteresis()
        {
            var settings = LODSettings.Preset(LODPreset.Balanced);
            var tree = new PlanetQuadtree(R,N);
            var back = tree.Find(new ChunkKey(CubeFace.Back,0,0,0));
            double a = back.ScreenError(View(1e6),R);
            Assert.Greater(back.ScreenError(View(1e5),R),a);
            Assert.Greater(back.ScreenError(View(1e6,35),R),a);
            Assert.AreEqual(2*a,back.ScreenError(View(1e6,60,2160),R),1e-8);
            for (int i=0;i<200;i++)
            {
                tree.Evaluate(View(3e6+i%2),0);
                Assert.IsTrue(back.Visible);
                Assert.IsFalse(back.WantsSplit(settings));
                Assert.IsFalse(back.WantsMerge(settings));
            }
            tree.Evaluate(View(100),0);
            Assert.IsTrue(back.WantsSplit(settings));
            tree.Evaluate(View(1e10),0);
            Assert.IsTrue(back.WantsMerge(settings));
        }

        [Test]
        public void VisibilityIsConservative()
        {
            var v = View(100000);
            Assert.IsTrue(v.Visible(new double3(0,0,-R),500,R,R*.96,0));
            Assert.IsFalse(v.Visible(new double3(0,0,R),500,R,R*.96,0));
            Assert.IsFalse(v.Visible(new double3(0,0,-R-200000),500,R,0,0));
            Assert.IsTrue(v.Visible(new double3(0,0,-R),500,R,0,1e5));
        }

        static void CheckWinding(ChunkMeshData data,int[] indices)
        {
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var v=data.Positions;
                if (!(Vector3.Dot(Vector3.Cross(v[b]-v[a],v[c]-v[a]),data.Normals[a])>0))
                    Assert.Fail("Inverted or degenerate fan");
            }
        }

        [Test]
        public void AllMasksAndLevels()
        {
            var patterns = new StitchPatterns(N);
            for(int level=0;level<=16;level++)
            {
                var key = new ChunkKey(CubeFace.Top,level,0,0);
                var b = new ChunkGenerator.Builder(key,R,N);
                while (!b.Complete) b.Row();
                for(int mask=0;mask<16;mask++)
                {
                    int edges=math.countbits((uint)mask);
                    Assert.AreEqual(6*N*N-3*edges*N/2,patterns[mask].Length);
                    CheckWinding(b.Data,patterns[mask]);
                }
            }
            Assert.Throws<System.ArgumentOutOfRangeException>(()=>new StitchPatterns(7));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ClosedManifoldAcrossEveryFaceAndCorner(int face)
        {
            var tree = new PlanetQuadtree(R,N);
            var target = tree.Find(new ChunkKey((CubeFace)face,0,0,0));
            tree.Split(target);
            for(int i=0;i<3;i++)
            {
                target = target.Children[0];
                while(tree.Prerequisite(target)!=target) tree.Split(tree.Prerequisite(target));
                tree.Split(target);
            }
            CheckSurface(tree);
        }

        [TestCase(410041)]
        [TestCase(410042)]
        [TestCase(410043)]
        public void SeededRoundTrips(int seed)
        {
            var random=new System.Random(seed);
            var tree=new PlanetQuadtree(R,N);
            var choices=new List<QuadtreeNode>();
            int merges=0,splits=0;
            for(int step=0;step<40;step++)
            {
                bool split=step<6 || step%3!=0;
                choices.Clear();
                foreach(var n in tree.Nodes)
                    if(split ? n.Leaf && n.Key.Level<7 : tree.CanMerge(n)) choices.Add(n);
                choices.Sort((a,b) =>
                {
                    var x=a.Key;
                    var y=b.Key;
                    return (x.Face,x.Level,x.X,x.Y).CompareTo((y.Face,y.Level,y.X,y.Y));
                });
                var chosen=choices[random.Next(choices.Count)];
                if(split)
                {
                    while(tree.Prerequisite(chosen)!=chosen) tree.Split(tree.Prerequisite(chosen));
                    tree.Split(chosen);
                    splits++;
                }
                else
                {
                    tree.Merge(chosen);
                    merges++;
                }
                CheckTree(tree);
                if (step%4==0 || step==39) CheckSurface(tree);
            }
            Assert.Greater(merges,0);
            Assert.Greater(splits,0);
        }

        static void CheckSurface(PlanetQuadtree tree)
        {
            CheckTree(tree);
            var patterns = new StitchPatterns(N);
            var points = new Dictionary<double3,int>();
            var normals = new Dictionary<int,Vector3>();
            var edges = new HashSet<(int,int)>();
            int triangles=0;
            foreach(var node in tree.Nodes)
            {
                if(!node.Leaf) continue;
                var b = new ChunkGenerator.Builder(node.Key,R,N);
                while(!b.Complete) b.Row();
                var centre=BoundarySampler.TreeCentre(node.Key,R);
                var data=b.Data;
                var indices=patterns[tree.StitchMask(node)];
                CheckWinding(data,indices);
                var map=new int[data.Positions.Length];
                foreach(int i in indices)
                {
                    if(map[i]!=0) continue;
                    var point=centre+(double3)(float3)data.Positions[i];
                    if(!points.TryGetValue(point,out int id))
                    {
                        id=points.Count+1;
                        points.Add(point,id);
                        normals.Add(id,data.Normals[i]);
                    }
                    if(!normals[id].Equals(data.Normals[i])) Assert.Fail("Normal mismatch");
                    map[i]=id;
                }
                for(int i=0;i<indices.Length;i+=3)
                {
                    triangles++;
                    for(int e=0;e<3;e++)
                    {
                        var pair=(map[indices[i+e]],map[indices[i+(e+1)%3]]);
                        if(!edges.Add(pair)) Assert.Fail("Duplicate directed edge");
                    }
                }
            }
            foreach(var edge in edges)
                if(!edges.Contains((edge.Item2,edge.Item1))) Assert.Fail("Open edge or T-junction");
            Assert.AreEqual(2,points.Count-edges.Count/2+triangles);
        }
    }
}

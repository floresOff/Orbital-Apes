using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class DetailTests
    {
        const double R=PlanetAtlas.ReferenceRadius;
        PlanetAtlas source, full, regional;

        [OneTimeSetUp]
        public void Setup()
        {
            source=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            full=source.WithDetail(DetailMode.Full);
            regional=source.WithDetail(DetailMode.Regional);
        }

        [OneTimeTearDown]
        public void Release()
        {
            Object.DestroyImmediate(full);
            Object.DestroyImmediate(regional);
        }

        [Test]
        public void ProfilesAndProtectedSites()
        {
            foreach (var site in source.sites)
                if (site.id.StartsWith("EL-S") || site.kind=="range")
                    Assert.AreEqual(source.Elevation(site.Direction),full.Elevation(site.Direction),site.name);
            string json=System.IO.File.ReadAllText("Docs/WorldDesign/Elyria/Data/Rivers.geojson");
            int count=0;
            foreach (Match m in Regex.Matches(json,@"\[(-?[\d.]+),\s*(-?[\d.]+)\]"))
            {
                double Read(int i)=>double.Parse(m.Groups[i].Value,CultureInfo.InvariantCulture);
                var n=PlanetAtlas.Direction(Read(1),Read(2));
                Assert.AreEqual(source.Elevation(n),full.Elevation(n),1e-8,m.Value);
                count++;
            }
            Assert.AreEqual(797,count);
        }

        [Test]
        public void WaterCoastAndIslands()
        {
            var bytes=source.map.GetRawTextureData();
            const int w=PlanetAtlas.Width;
            int Region(int i)=>bytes[i*4+1]>>4;
            int[] totals=new int[8];
            var visited=new bool[bytes.Length/4];
            var queue=new Queue<int>();
            int shores=0;
            for (int i=0;i<visited.Length;i++)
            {
                int region=Region(i);
                if (region==0 || region==7)
                {
                    if ((full.protection[i]&1)==0) Assert.Fail("Unprotected water");
                    continue;
                }
                int x=i%w,y=i/w;
                bool Water(int k)=>Region(k)==0 || Region(k)==7;
                if (x<w-1 && Water(i+1) || y<2047 && Water(i+w) || x>0 && Water(i-1) || y>0 && Water(i-w))
                {
                    var n=PlanetAtlas.Direction((x+.5)*360/w-180,90-(y+.5)*360/w);
                    if (math.abs(source.Elevation(n)-full.Elevation(n))>1e-7) Assert.Fail("Coast "+i);
                    shores++;
                }
                if (visited[i] || region!=5 && region!=6) continue;
                totals[region]++;
                void Visit(int k)
                {
                    if (k<0 || k>=visited.Length || visited[k] || Region(k)!=region) return;
                    visited[k]=true;
                    queue.Enqueue(k);
                }
                Visit(i);
                while (queue.Count>0)
                {
                    int k=queue.Dequeue();
                    Visit(k-w); Visit(k+w);
                    Visit(k%w==0?k+w-1:k-1); Visit(k%w==w-1?k-w+1:k+1);
                }
            }
            Assert.Greater(shores,10000);
            Assert.AreEqual(48,totals[5]);
            Assert.AreEqual(35,totals[6]);
        }

        [TestCase(-148.51,9.42)]
        [TestCase(-122.56,-5.64)]
        [TestCase(76,-12)]
        [TestCase(112.53,-23)]
        [TestCase(66.55,63.8)]
        [TestCase(.42,-71.1)]
        [TestCase(-15.27,-5.24)]
        [TestCase(-96,4.14)]
        public void DisplacementNormalsAndBounds(double lon,double lat)
        {
            var centre=PlanetAtlas.Direction(lon,lat);
            full.Range(centre,.001,out double lo,out double hi);
            double fine=0, broad=0;
            for (int i=0;i<301;i++)
            {
                var n=PlanetAtlas.Direction(lon+i*.00012,lat-i*.00008);
                var h=full.Sample(n,R,out var normal,out var info);
                double baseline=source.Elevation(n), mid=regional.Elevation(n);
                fine=math.max(fine,math.abs(h-mid));
                broad=math.max(broad,math.abs(mid-baseline));
                Assert.AreEqual(h-mid,info.x,.00001);
                Assert.IsTrue(math.all(math.isfinite(normal)) && math.dot(n,normal)>0);
                Assert.IsTrue(h>=lo && h<=hi && h>=0 && h<=6000 && math.abs(h-baseline)<=full.Extra);
                var tangent=math.normalize(math.cross(n,i%2==0?new double3(0,1,0):new double3(1,0,0)));
                var a=math.normalize(n+tangent*1e-9);
                var b=math.normalize(n-tangent*1e-9);
                var diff=a*(R+full.Elevation(a))-b*(R+full.Elevation(b));
                Assert.Less(math.abs(math.dot(normal,math.normalize(diff))),.0002);
            }
            Assert.Greater(fine,.001);
            Assert.Greater(broad,.001);
        }

        [Test]
        public void MeridiansAndPoles()
        {
            for (int i=-900;i<=900;i++)
            {
                double a=full.Sample(PlanetAtlas.Direction(180-1e-10,i*.1),R,out var na);
                double b=full.Sample(PlanetAtlas.Direction(-180+1e-10,i*.1),R,out var nb);
                Assert.AreEqual(a,b,.001);
                Assert.Less(math.distance(na,nb),.0001);
            }
            foreach (double lat in new[]{90d,-90d})
            for (int i=-180;i<=180;i++)
            {
                var n=PlanetAtlas.Direction(i,lat);
                Assert.AreEqual(source.Elevation(n),full.Sample(n,R,out var normal));
                Assert.Less(math.distance(n,normal),1e-10);
            }
        }

        [Test]
        public void RebuildAndMorphLeaveSharedEdgesPinned()
        {
            var key=ChunkKey.Locate(PlanetAtlas.Direction(76,-12),14,out _);
            ChunkMeshData Build(ChunkKey k,PlanetAtlas atlas)
            {
                var job=new ChunkGenerator.Builder(k,R,16,atlas);
                while (!job.Complete) job.Row();
                return job.Data;
            }
            var child=key.Child(0);
            var fine=Build(child,full);
            var parent=Build(key,full);
            var flat=Build(child,source);
            var again=Build(child,full);
            CollectionAssert.AreEqual(fine.Positions,again.Positions);
            CollectionAssert.AreEqual(fine.Normals,again.Normals);
            CollectionAssert.AreNotEqual(flat.Positions,fine.Positions);
            int moving=0;
            for (int i=0;i<289;i++)
            {
                int x=i%17,y=i/17;
                if (fine.ParentDelta[i].sqrMagnitude>0) moving++;
                if (x!=0 && y!=0 && y!=16 && x!=16) continue;
                Assert.AreEqual(Vector3.zero,fine.ParentDelta[i]);
                if ((x%2+y%2)!=0 || x*y!=0) continue;
                int j=x/2+17*(y/2);
                Assert.AreEqual(parent.Normals[j],fine.Normals[i]);
                Assert.AreEqual(BoundarySampler.TreeCentre(key,R)+(double3)(float3)parent.Positions[j],
                    BoundarySampler.TreeCentre(child,R)+(double3)(float3)fine.Positions[i]);
            }
            Assert.Greater(moving,100);
        }

        [Test]
        public void HorizonAndIntensity()
        {
            var zero=source.WithDetail(DetailMode.Full,0);
            try
            {
                var n=PlanetAtlas.Direction(76,-12);
                Assert.AreEqual(source.Elevation(n),zero.Elevation(n));
                var tree=new PlanetQuadtree(R,16,full);
                var key=ChunkKey.Locate(n,0,out _);
                var view=new LODView(n*(R+full.Elevation(n)+10),-n,new double3(0,1,0),60,720,1.77);
                tree.Evaluate(view,0);
                Assert.IsTrue(tree.Find(key).Visible);
                Assert.Greater(tree.Find(key).ErrorCeiling,full.Extra);
                Assert.IsFalse(view.Visible(-n*R,100,R+6000,R-100,0));
            }
            finally { Object.DestroyImmediate(zero); }
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using OrbitalApes.Planets;
using OrbitalApes.Coordinates;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class AtlasTests
    {
        const double R=1200000;
        PlanetAtlas atlas;
        [OneTimeSetUp]
        public void Load()
        {
            atlas=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            Assert.IsNotNull(atlas);
            atlas.Prepare();
        }

        [Test]
        public void ManifestAndPayload()
        {
            Assert.AreEqual(92,atlas.sites.Length);
            var ids=new HashSet<string>();
            foreach (var site in atlas.sites) Assert.IsTrue(ids.Add(site.id),site.id);
            Assert.AreEqual("08263E2B2E2901E5F00A718FCC43C7CAF956520142706F6DA728FDA9F84816AD",atlas.checksum);
            foreach (string line in System.IO.File.ReadAllLines("Assets/OrbitalApes/Demo/Elyria.planetatlas"))
            {
                if (line=="1") continue;
                var entry=line.Split(' ');
                string path="Docs/WorldDesign/Elyria/"+entry[0];
                var bytes=path.EndsWith(".png") ? System.IO.File.ReadAllBytes(path)
                    : System.Text.Encoding.UTF8.GetBytes(System.IO.File.ReadAllText(path).Replace("\r\n","\n"));
                Assert.AreEqual(entry[1],PlanetAtlas.Digest(bytes),path);
            }
            var copy=ScriptableObject.CreateInstance<PlanetAtlas>();
            try
            {
                copy.version=atlas.version;
                copy.map=atlas.map;
                Assert.Throws<System.InvalidOperationException>(copy.Prepare);
                copy.checksum=atlas.checksum;
                copy.Prepare();
                Assert.AreEqual(atlas.Elevation(atlas.sites[0].Direction),copy.Elevation(atlas.sites[0].Direction));
            }
            finally { Object.DestroyImmediate(copy); }
        }

        [TestCase("EL-S01",-115.00488,-4.96582,2,7,1)]
        [TestCase("EL-S02",-96.02051,4.96582,2,6,1)]
        [TestCase("EL-S12",93.03223,-12.96387,4,6,5)]
        public void Landmarks(string id,double lon,double lat,int region,int relief,int biome)
        {
            var n=System.Array.Find(atlas.sites,x=>x.id==id).Direction;
            var expected=PlanetAtlas.Direction(lon,lat);
            Assert.Less(math.distance(n,expected),1e-12);
            var cell=atlas.At(n);
            Assert.AreEqual(region,cell.Landmass);
            Assert.AreEqual(relief,cell.Relief);
            Assert.AreEqual(biome,cell.Biome);
            var frame=new ReferenceFrame(new double3(1e12,-1e10,0),ChunkManager.Rotation(Quaternion.Euler(33,65,-21)));
            var point=n*(R+atlas.Elevation(n));
            Assert.Less(math.distance(frame.FromUniverse(frame.ToUniverse(point)),point),.0002);
            for (int level=0;level<=16;level++)
            {
                var key=ChunkKey.Locate(n,level,out var uv);
                var p=(new double2(key.X,key.Y)+uv)*2/key.Side-1;
                var actual=math.normalize(FacePatch.CubePoint(key.Face,p.x,p.y));
                Assert.Less(math.distance(actual,expected),1e-12);
                Assert.AreEqual(atlas.Elevation(n),atlas.Elevation(actual),1e-6);
            }
        }

        [TestCase(-122.65137,21.22559,98)]
        [TestCase(94.43848,-16.30371,225)]
        [TestCase(51.72363,-15.16113,312)]
        public void InlandWater(double lon,double lat,double level)
        {
            var n=PlanetAtlas.Direction(lon,lat);
            Assert.AreEqual(2,atlas.At(n).Water);
            Assert.AreEqual(level,atlas.Elevation(n),1e-6);
        }

        [Test]
        public void SeamPolesAndPrimeMeridian()
        {
            Assert.AreEqual(new double2(.5,.5),PlanetAtlas.UV(new double3(0,0,-1)));
            for (int i=0;i<2048;i++)
            {
                double lat=90-(i+.5)*180/2048;
                double left=atlas.Sample(PlanetAtlas.Direction(-180+1e-9,lat),R,out var a);
                double right=atlas.Sample(PlanetAtlas.Direction(180-1e-9,lat),R,out var b);
                if (math.abs(left-right)>1e-3 || !(math.distance(a,b)<1e-5)) Assert.Fail("seam "+i);
            }
            foreach (double lat in new[]{90d,-90d})
            for (int lon=-180;lon<=180;lon+=5)
            {
                var n=PlanetAtlas.Direction(lon,lat);
                Assert.AreEqual(atlas.Elevation(PlanetAtlas.Direction(0,lat)),atlas.Sample(n,R,out var normal),1e-6);
                Assert.Less(math.distance(n,normal),1e-9);
            }
        }

        [Test]
        public void ArchipelagoShoreAndSlope()
        {
            int islands=0, coasts=0;
            double peak=0;
            for (int y=840;y<1190;y++)
            for (int x=1100;x<2480;x++)
            {
                var n=PlanetAtlas.Direction((x+.5)*360/4096-180,90-(y+.5)*180/2048);
                var code=atlas.At(n);
                if (code.Landmass==5) islands++;
                var h=atlas.Sample(n,R,out var normal);
                peak=math.max(h,peak);
                if (!(h>=0 && h<=6000 && math.dot(normal,n)>0 && math.abs(math.length(normal)-1)<1e-10))
                    Assert.Fail("Invalid surface");
                if (code.Water==0 && h>1e-6) Assert.Fail("Ocean displacement");
                if (code.Water!=0) continue;
                var edge=PlanetAtlas.Direction((x+1d)*360/4096-180,90-(y+.5)*180/2048);
                if (atlas.At(PlanetAtlas.Direction((x+1.5)*360/4096-180,90-(y+.5)*180/2048)).Water==1)
                {
                    coasts++;
                    if (atlas.Elevation(edge)>1e-6) Assert.Fail("Shore");
                }
            }
            Assert.Greater(islands,40000);
            Assert.Greater(coasts,100);
            Assert.Greater(peak,2000);
        }

        [Test]
        public void EnnaProfileBesideShore()
        {
            var n=PlanetAtlas.Direction(-84.0811,-60.3311);
            Assert.AreEqual(1875,atlas.Elevation(n),.13);
        }

        [Test]
        public void MixedEdgesAcrossCubeAndNormals() => VerifyEdges(atlas);

        [Test]
        public void DetailedMixedEdges()
        {
            var full=atlas.WithDetail(DetailMode.Full);
            try { VerifyEdges(full); }
            finally { Object.DestroyImmediate(full); }
        }

        static void VerifyEdges(PlanetAtlas atlas)
        {
            var vertices=new Dictionary<int3,(double3 point,Vector3 normal)>();
            int duplicates=0;
            var patterns=new StitchPatterns(16);
            for (int f=0;f<6;f++)
            for (int child=-1;child<4;child++)
            {
                var key=new ChunkKey((CubeFace)f,0,0,0);
                if (child>=0) key=key.Child(child);
                var job=new ChunkGenerator.Builder(key,R,16,atlas);
                while (!job.Complete) job.Row();
                var data=job.Data;
                foreach (int i in patterns[child<0?0:15])
                {
                    int x=i%17,y=i/17;
                    if (x!=0 && x!=16 && y!=0 && y!=16) continue;
                    var id=BoundarySampler.Id(BoundarySampler.Cube(key,x,y,16));
                    var point=BoundarySampler.TreeCentre(key,R)+(double3)(float3)data.Positions[i];
                    if (vertices.TryGetValue(id,out var first))
                    {
                        Assert.AreEqual(first.point,point);
                        Assert.AreEqual(first.normal,data.Normals[i]);
                        duplicates++;
                    }
                    else vertices.Add(id,(point,data.Normals[i]));
                }
            }
            Assert.Greater(duplicates,500);
        }

        [Test]
        public void HeightAwareVisibilityAndGradient()
        {
            var tree=new PlanetQuadtree(R,16,atlas);
            var view=new LODView(new double3(0,0,-R-5000),new double3(0,0,1),new double3(0,1,0),60,1080,1.8);
            tree.Evaluate(view,0);
            var root=tree.Find(new ChunkKey(CubeFace.Back,0,0,0));
            Assert.IsTrue(root.Visible);
            Assert.Greater(root.Error,R/256);
            Assert.IsFalse(view.Visible(new double3(0,0,R),200,R+6000,R-100,0));
            Assert.IsTrue(view.Visible(new double3(0,0,-R-4000),200,R+6000,R-100,0));
            for (int i=0;i<500;i++)
            {
                var n=PlanetAtlas.Direction(40+i*.15,12);
                atlas.Sample(n,R,out var normal);
                var tangent=math.normalize(math.cross(n,new double3(0,1,0)));
                var a=math.normalize(n+tangent*1e-7);
                var b=math.normalize(n-tangent*1e-7);
                var diff=a*(R+atlas.Elevation(a))-b*(R+atlas.Elevation(b));
                Assert.Less(math.abs(math.dot(normal,math.normalize(diff))),1e-5);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Watch=System.Diagnostics.Stopwatch;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // Query-only PhysX scene. Tiles have disjoint local slots. Cast endpoints are
    // translated by the same anchor as vertices, independently of Render Space.
    public sealed class TerrainColliders : IContactSurface, ISeaLevel, ISeabed, ISectionFloor, IDisposable
    {
        public const int Level=17, Capacity=192;
        const double R=PlanetAtlas.ReferenceRadius;
        const int Cells=32;
        static readonly StitchPatterns Fine=new(Cells),Coarse=new(Cells/2);
        sealed class Tile
        {
            public ChunkKey Key;
            public double3 Centre;
            public Vector3 Slot;
            public MeshCollider Collider;
            public Mesh Mesh;
            public bool Fine;
            public long Last;
            public Vector3 Local(double3 p)=>Slot+(Vector3)(float3)(p-Centre);
        }
        readonly Scene scene;
        readonly PhysicsScene physics;
        readonly Dictionary<ChunkKey,Tile> cache=new(Capacity);
        readonly Tile[] slots=new Tile[Capacity], active=new Tile[48];
        int count,used;
        long serial;
        bool dirty,disposed;
        public PlanetAtlas Atlas {get;}
        public int Count=>used;
        public int FineCount {get;private set;}
        public int Generated {get;private set;}
        public int CookLimit=12;
        public double GenerationMs {get;private set;}
        public double CookingMs {get;private set;}
        public double LodMs {get;private set;}

        public TerrainColliders(PlanetAtlas source,bool includeVenets=false)
        {
            Atlas=source.WithDetail(DetailMode.Full,style:TerrainStyle.R2Balanced,includeVenets:includeVenets);
            scene=SceneManager.CreateScene("Terrain queries "+Atlas.GetEntityId(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics=scene.GetPhysicsScene();
        }

        public double BedHeight(double3 n)=>LocalBed(Atlas,n);
        internal static double LocalBed(PlanetAtlas atlas,double3 n)
        {
            if(!atlas.HasVenets || math.distancesq(n,VenetsRelief.Up)>6e-6)return double.NegativeInfinity;
            var q=VenetsRelief.Project(n);
            return math.lengthsq(q)<=2750*2750?VenetsRelief.Bed(q.x,q.y):double.NegativeInfinity;
        }
        // Solid support for detached hardware only. The apron, deck and
        // recessed channel sit above the unmodified geographical height.
        public double SupportHeight(double3 direction,double surface)
        {
            if(!Atlas.HasVenets || math.distancesq(direction,Venets.Up)>2.3e-7)return surface;
            var at=Venets.Sites[5].At;
            var local=VenetsRelief.Project(direction);
            double x=math.abs(local.x-at.x),z=local.y-at.z;
            if(x>40 || math.abs(z)>40)return surface;
            double top=.20;
            if(x<=21 && math.abs(z)<=21)
            {
                top=.39;
                if(x>=3.15 && x<6.35 && math.abs(z)<6.1)top=2.42;
                else if(x<3.36 && x>3 && z<20 && z> -8)top=1.72;
                else if(x<3.2)top=.5;
            }
            double distance=(R+VenetsRelief.Datum+at.y+top)/math.dot(direction,Venets.Up);
            return math.max(surface,distance-R);
        }

        public bool Ocean(double3 direction)=>Atlas.Ocean(direction);
        public double SurfaceHeight(double3 direction)=>Atlas.Sample(math.normalize(direction),R,out _);
        public double3 SurfaceNormal(double3 direction)
        {
            Atlas.Sample(math.normalize(direction),R,out var n);
            return n;
        }
        public double SurfaceDistance(double3 p)=>math.length(p)-R-SurfaceHeight(p);
        static double Ms(long t)=>(Watch.GetTimestamp()-t)*1000d/Watch.Frequency;

        void Build(Tile tile,ChunkKey key,bool fine)
        {
            long stamp=Watch.GetTimestamp();
            int cells=fine?Cells:Cells/2;
            var centre=BoundarySampler.Direction(BoundarySampler.Cube(key,1,1,2));
            tile.Centre=math.round(centre*(R+SurfaceHeight(centre)));
            var vertices=new Vector3[(cells+1)*(cells+1)];
            var normals=new Vector3[vertices.Length];
            for(int y=0,k=0;y<=cells;y++)
            for(int x=0;x<=cells;x++,k++)
            {
                var ray=BoundarySampler.Direction(BoundarySampler.Cube(key,x,y,cells));
                double h=Atlas.Sample(ray,R,out var n);
                // Binary sub-millimetre lattice common to all slots and all faces.
                var point=math.round(ray*((R+h)*4096))/4096;
                vertices[k]=(float3)(point-tile.Centre);
                normals[k]=(float3)n;
            }
            // All four rims have 16 segments. A full grid can replace a preview
            // without touching an adjacent tile or changing its support points.
            var mesh=new Mesh{name="R2 contact",vertices=vertices,normals=normals,
                triangles=fine?Fine[15]:Coarse[0]};
            GenerationMs+=Ms(stamp);
            stamp=Watch.GetTimestamp();
            tile.Collider.sharedMesh=mesh;
            CookingMs+=Ms(stamp);
            if(tile.Mesh) Object.Destroy(tile.Mesh);
            tile.Mesh=mesh;
            tile.Key=key;
            tile.Fine=fine;
            if(fine) FineCount++;
            Generated++;
            dirty=true;
        }

        bool Require(ChunkKey key,bool fine,int first)
        {
            if(cache.TryGetValue(key,out var tile) && tile.Last==serial) return true;
            if(count==active.Length) return false;
            if(tile==null || fine && !tile.Fine)
            {
                if(Generated-first>=CookLimit) return false;
                if(tile==null)
                {
                    if(used<Capacity)
                    {
                        var go=new GameObject("Collision island");
                        SceneManager.MoveGameObjectToScene(go,scene);
                        var slot=new Vector3((used%16-8)*256,0,(used/16-6)*256);
                        go.transform.position=slot;
                        slots[used++]=tile=new Tile{Slot=slot,Collider=go.AddComponent<MeshCollider>()};
                    }
                    else
                    {
                        foreach(var entry in slots)
                            if(tile==null || entry.Last<tile.Last) tile=entry;
                        if(tile.Last==serial) return false;
                        cache.Remove(tile.Key);
                        if(tile.Fine) FineCount--;
                    }
                    cache.Add(key,tile);
                }
                Build(tile,key,fine);
            }
            tile.Last=serial;
            active[count++]=tile;
            return true;
        }

        public bool Prepare(double3 from,double3 to,double radius,bool fine)
        {
            if(disposed || !(radius>0 && radius<=2) || !math.all(math.isfinite(from+to))) return false;
            long stamp=Watch.GetTimestamp();
            int first=Generated;
            serial++;
            count=0;
            var up=math.normalize(from);
            var side=math.normalize(math.cross(up,math.abs(up.y)<.8?new double3(0,1,0):new double3(1,0,0)));
            var forward=math.cross(up,side);
            double distance=math.length(math.cross(up,to-from));
            if(distance>80) return false;
            int samples=(int)math.ceil(distance/2);
            bool ready=true;
            // Smallest face cell width exceeds 6 m, including cube corners.
            for(int i=0;i<=samples && ready;i++)
            {
                var p=math.lerp(from,to,samples==0?0:(double)i/samples);
                for(int x=-1;x<=1 && ready;x++)
                for(int y=-1;y<=1 && ready;y++)
                    ready=Require(ChunkKey.Locate(p+(x*side+y*forward)*(radius+1),Level,out _),fine,first);
            }
            if(dirty){Physics.SyncTransforms();dirty=false;}
            if(!ready) count=0;
            LodMs+=Ms(stamp);
            return ready;
        }

        // Query the last prepared corridor. Never combine hits from different
        // physical slots; compare distances in the continuous body-fixed frame.
        public bool Raycast(double3 from,double3 direction,double length,out GroundHit hit)
            =>Cast(from,math.normalize(direction),length,0,out hit);
        public bool Sweep(double3 from,double3 to,double radius,out GroundHit hit)
            =>Cast(from,math.normalizesafe(to-from),math.distance(from,to),radius,out hit);

        bool Cast(double3 from,double3 dir,double length,double radius,out GroundHit hit)
        {
            hit=default;
            if(length<1e-8 || disposed) return false;
            double best=double.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var tile=active[i];
                var origin=tile.Local(from);
                var direction=(Vector3)(float3)dir;
                RaycastHit result;
                bool ok=radius==0?tile.Collider.Raycast(new Ray(origin,direction),out result,(float)length):
                    physics.SphereCast(origin,(float)radius,direction,out result,(float)length,~0,QueryTriggerInteraction.Ignore);
                if(!ok || result.collider!=tile.Collider || result.distance>=best) continue;
                best=result.distance;
                // SphereCast edge normals can point along the seam. Use the
                // common differentiable R2 field at the physical contact point.
                var point=tile.Centre+(double3)(float3)(result.point-tile.Slot);
                hit=new GroundHit(best,SurfaceNormal(point));
            }
            return double.IsFinite(best);
        }

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        internal Mesh Inspect(ChunkKey key,out double3 centre)
        {
            var tile=cache[key];
            centre=tile.Centre;
            return tile.Mesh;
        }
#endif
        public long MeshBytes()
        {
            long bytes=0;
            foreach(var item in cache.Values)
                bytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(item.Mesh);
            return bytes;
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            foreach(var tile in cache.Values)
            {
                if(tile.Collider) tile.Collider.sharedMesh=null;
                if(tile.Mesh) Object.Destroy(tile.Mesh);
            }
            cache.Clear();
            count=used=FineCount=0;
            if(scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            Object.Destroy(Atlas);
        }
    }
}

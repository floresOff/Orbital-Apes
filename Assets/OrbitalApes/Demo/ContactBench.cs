#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class ProbeReview
    {
        // Independent double ray/triangle intersection of the actual buffers.
        static double Elevation(double3 n,double3 centre,Vector3[] points,int[] indices)
        {
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=(double3)(float3)points[indices[i]];
                var u=(double3)(float3)points[indices[i+1]]-a;
                var w=(double3)(float3)points[indices[i+2]]-a;
                var normal=math.cross(u,w);
                double det=math.dot(n,normal);
                if(det<=0) continue;
                var p=centre+a;
                double t=math.dot(p,normal)/det;
                var delta=n*t-p;
                double x=math.dot(math.cross(delta,w),n)/det;
                double y=math.dot(math.cross(u,delta),n)/det;
                if(x>=-1e-5 && y>=-1e-5 && x+y<=1.00001) return t-1200000;
            }
            throw new InvalidOperationException("No triangle");
        }

        void Accuracy(TerrainColliders ground)
        {
            using var log=new StreamWriter("accuracy.csv");
            log.WriteLine("region,x,y,z,atlas_m,collider_m,visual_m,ray_m,sphere_bottom_m,normal_deg");
            var list=new[]{v.LandingSite,PlanetAtlas.Direction(-50,12),PlanetAtlas.Direction(85,10),
                PlanetAtlas.Direction(90,89.999),PlanetAtlas.Direction(158,-66),PlanetAtlas.Direction(179.99,-4),
                PlanetAtlas.Direction(45.0002,19),PlanetAtlas.Direction(-80,36)};
            int region=0;
            foreach(var ray in list)
            {
                var key=ChunkKey.Locate(ray,TerrainColliders.Level,out _);
                var dir=BoundarySampler.Direction(BoundarySampler.Cube(key,16,16,32));
                var p=dir*1200000;
                foreach(bool fine in new[]{false,true})
                {
                    if(!ground.Prepare(p,p,.25,fine)) throw new InvalidOperationException();
                    var mesh=ground.Inspect(key,out var centre);
                    var vertices=mesh.vertices;
                    var triangles=mesh.triangles;
                    var anchor=ChunkGenerator.Centre(key.Patch,1200000);
                    var visual=ChunkGenerator.Generate(key.Patch,1200000,32,anchor,ground.Atlas);
                    for(int y=3;y<=29;y+=3)
                    for(int x=3;x<=29;x+=3)
                    {
                        var n=BoundarySampler.Direction(BoundarySampler.Cube(key,x*4+1,y*4+2,128));
                        double h=ground.SurfaceHeight(n);
                        var origin=n*(1200000+h+5);
                        var c=Elevation(n,centre,vertices,triangles);
                        var hVis=Elevation(n,anchor,visual.Positions,visual.Indices);
                        if(!ground.Raycast(origin,-n,10,out var hit) ||
                           !ground.Sweep(origin,origin-n*10,.25,out var ball)) throw new InvalidOperationException("Physics query miss");
                        double angle=math.degrees(math.acos(math.clamp(math.dot(ground.SurfaceNormal(n),hit.Normal),-1,1)));
                        log.WriteLine($"{region}_{(fine?"fine":"preview")},{n.x:R},{n.y:R},{n.z:R},{h:R},{c:R},{hVis:R},{h+5-hit.Distance:R},{h+4.75-ball.Distance:R},{angle:R}");
                    }
                }
                region++;
            }
        }

        IEnumerator ContactBench()
        {
            v.RunLanding(LandingTest.Mountain);
            v.Clock.SetRate(0);
            Accuracy(v.Ground);
            var seed=v.LandingSite;
            v.EndTrial();
            yield return null;
            v.Clock.SetRate(0);v.Clock.Seek(default);
            yield return null;
            var epoch=v.Snapshot;
            int id=v.Catalogue.Index("elyria");
            var source=FindAnyObjectByType<PlanetSurface>(FindObjectsInactive.Include).Atlas;
            using var log=new StreamWriter("physics.csv");
            log.WriteLine("case,n,steps,tiles,fine,built,gen_ms,cook_ms,lod_ms,total_ms,managed_B,mesh_B,peak_tiles,shifts,max_batch_ms");
            foreach(string test in new[]{"one","ten","hundred","regions","fast","space","lod","origin"})
            {
                using var tiles=new TerrainColliders(source);
                int count=test=="ten"?10:test=="hundred"?100:test=="regions"?24:1;
                var fleet=new ProbeFlight[count];
                int steps=test=="space"?3700:test=="lod"?100:300;
                for(int i=0;i<count;i++)
                {
                    var n=test=="regions"?PlanetAtlas.Direction(i*47,i*5-60):
                        math.normalize(seed*1200000+new double3(i%10*3,0,i/10*3));
                    var vel=test=="space"?-2000*n:test=="fast"?math.normalize(math.cross(n,new double3(0,1,0)))*100:double3.zero;
                    double h=test=="space"?160000:0;
                    var x=new Cartesian(n*(1200000+tiles.SurfaceHeight(n)+.7+h),vel);
                    var state=new ProbeState("B"+i,400,default,x.ToUniverse(epoch[id].FixedFrame),double3x3.identity,id);
                    fleet[i]=new ProbeFlight(state,epoch,false,.02);
                    fleet[i].AttachSurface(tiles,.7,new ContactMaterial(.85,0));
                }
                int shifts=v.Eye.Origin.ShiftCount;
                long bytes=0;
                double total=0,max=0;
                int peak=0;
                for(int j=1;j<=steps;j++)
                {
                    var snap=CelestialEphemeris.EvaluateAll(v.Catalogue,SimulationInstant.FromSeconds(.02m*j));
                    if(test=="origin") v.Eye.Origin.ShiftTo(v.Eye.Global+new double3(j*100,2000,0));
                    long b=GC.GetAllocatedBytesForCurrentThread(),start=Watch.GetTimestamp();
                    if(test=="lod")
                    {
                        var p=PlanetAtlas.Direction(j*137.5,j-50)*1200000;
                        if(!tiles.Prepare(p,p,.7,false) || !tiles.Prepare(p,p,.7,true)) throw new InvalidOperationException();
                    }
                    else foreach(var ship in fleet)
                        if(!ship.Advance(snap)) throw new InvalidOperationException("Blocked "+test+" "+j);
                    double ms=(Watch.GetTimestamp()-start)*1000d/Watch.Frequency;
                    bytes+=GC.GetAllocatedBytesForCurrentThread()-b;
                    total+=ms;max=Math.Max(max,ms);
                    peak=Math.Max(peak,tiles.Count);
                    if(j%25==0) yield return null;
                }
                log.WriteLine($"{test},{count},{steps},{tiles.Count},{tiles.FineCount},{tiles.Generated},{tiles.GenerationMs},{tiles.CookingMs},{tiles.LodMs},{total},{bytes},{tiles.MeshBytes()},{peak},{v.Eye.Origin.ShiftCount-shifts},{max}");
                log.Flush();
                yield return null;
            }
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var file=new StreamWriter("frames.csv");
            file.WriteLine("scene,dt_ms,physics_us,gc_B,total_B,tiles,phase");
            foreach(var type in new[]{LandingTest.Mountain,LandingTest.Rotation,LandingTest.Seam,LandingTest.Entry})
            {
                v.Clock.SetRate(0);v.Clock.Seek(default);
                yield return null;
                v.ProbeFilm=true;
                v.RunLanding(type);
                v.Clock.SetRate(0);
                for(int i=0;i<120;i++) yield return null;
                v.Clock.SetRate(type==LandingTest.Entry?10:1);
                var rows=new (float dt,double cost,long gc,long memory,int tiles,ContactPhase phase)[360];
                for(int i=0;i<rows.Length;i++)
                {
                    yield return end;
                    rows[i]=(Time.unscaledDeltaTime*1000,v.IntegrationUs,gc.Valid?gc.LastValue:-1,
                        Profiler.GetTotalAllocatedMemoryLong(),v.Ground.Count,v.ContactFlight.Phase);
                }
                foreach(var r in rows) file.WriteLine($"{type},{r.dt},{r.cost},{r.gc},{r.memory},{r.tiles},{r.phase}");
                v.EndTrial();
            }
        }
    }
}
#endif

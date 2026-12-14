#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class ContactSceneTests
    {
        AurelisView view;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
        }

        void StartTest(LandingTest t)
        {
            view.RunLanding(t);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
        }

        [UnityTest] public IEnumerator CookedSeamsPolesAndCorners()
        {
            StartTest(LandingTest.Seam);
            var terrain=view.Ground;
            Assert.AreEqual(TerrainStyle.R2Balanced,terrain.Atlas.Style);
            const int level=TerrainColliders.Level;
            for(int i=0;i<6;i++)
            {
                var key=new ChunkKey((CubeFace)i,level,0,1<<(level-1));
                var inside=BoundarySampler.Direction(BoundarySampler.Cube(key,16,16,32))*1200000;
                Assert.True(terrain.Prepare(inside,inside,.3,true));
                foreach(var uv in new[]{new int2(0,0),new int2(0,8),new int2(32,16),new int2(14,0)})
                {
                    var n=BoundarySampler.Direction(BoundarySampler.Cube(key,uv.x,uv.y,32));
                    CheckHit(n,false);
                    CheckHit(n,true);
                }
                CheckHit(math.normalize(FacePatch.CubePoint((CubeFace)i,1,-1)),true);
                CheckHit(FacePatch.CubePoint((CubeFace)i,0,0),true);
                yield return null;
            }
            Assert.LessOrEqual(terrain.Count,TerrainColliders.Capacity);
            view.EndTrial();
        }

        void CheckHit(double3 n,bool fine)
        {
            var g=view.Ground;
            var p=n*(1200000+g.SurfaceHeight(n));
            Assert.True(g.Prepare(p,p,.4,fine));
            Assert.True(g.Sweep(p+3*n,p-3*n,.4,out var hit),n.ToString());
            Assert.That(math.abs(hit.Distance-2.6),Is.LessThan(.06),n.ToString());
            Assert.Greater(math.dot(hit.Normal,g.SurfaceNormal(n)),.98);
            // Exact shared sample on the binary contact lattice.
            Assert.True(g.Raycast(p+n*3,-n,6,out var ray),n.ToString());
            Assert.That(math.abs(ray.Distance-3),Is.LessThan(.003));
        }

        [UnityTest] public IEnumerator CameraWarpSaveAndUnload()
        {
            int before=Resources.FindObjectsOfTypeAll<MeshCollider>().Length;
            StartTest(LandingTest.Rotation);
            view.Clock.Jump(1.11);
            yield return null;
            var sim=view.ContactFlight;
            Assert.AreEqual(ContactPhase.Resting,sim.Phase);
            var local=sim.Local;
            var cache=view.Ground;
            int builds=cache.Generated;
            var json=view.CaptureFlight();
            view.Clock.SetRate(1000000);
            yield return null;
            Assert.True(view.Clock.Paused);
            Assert.AreEqual(PhysicsMode.Active,view.ProbeMode);
            view.CentreTrial();
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(2123478,100,0));
            view.Clock.Jump(3);
            yield return null;
            view.WatchProbe();
            yield return null;
            Assert.That(math.distance(local.Position,sim.Local.Position),Is.LessThan(.001));
            Assert.That(math.length(sim.Local.Velocity),Is.LessThan(.0001));
            Assert.AreEqual(builds,cache.Generated);
            Assert.True(view.RestoreFlight(json));
            Assert.That(math.distance(local.Position,view.ContactFlight.Local.Position),Is.LessThan(.0001));
            Assert.AreEqual(0,cache.Count);
            view.EndTrial();
            for(int i=0;i<6;i++) yield return null;
            Assert.AreEqual(before,Resources.FindObjectsOfTypeAll<MeshCollider>().Length);
            foreach(var mesh in Resources.FindObjectsOfTypeAll<Mesh>()) Assert.AreNotEqual("R2 contact",mesh.name);
        }

        [UnityTest] public IEnumerator MoveAcrossTilesAndBounce()
        {
            StartTest(LandingTest.Seam);
            var s=view.ContactFlight;
            var start=s.Local.Position;
            int impacts=0;
            s.Impact+=hit=>impacts++;
            for(int i=0;i<72;i++)
            {
                view.Clock.Jump(.25);
                yield return null;
                Assert.False(s.SurfaceBlocked);
                Assert.IsTrue(math.all(math.isfinite(s.Local.Position)));
                Assert.Greater(s.Clearance,-.02);
            }
            Assert.Greater(math.distance(start,s.Local.Position),25);
            Assert.Greater(view.Ground.Generated,2);
            Assert.AreEqual(0,impacts,"Repeated support must not emit impacts");
            StartTest(LandingTest.Bounce);
            s=view.ContactFlight;
            view.Clock.Jump(4.95);
            yield return null;
            Assert.Greater(s.LastImpact.NormalSpeed,40);
            Assert.Greater(s.Clearance,2);
            view.EndTrial();
        }

        [UnityTest] public IEnumerator SpaceDescentUsesCookedTerrain()
        {
            StartTest(LandingTest.Entry);
            var sim=view.ContactFlight;
            int contacts=0;
            sim.Impact+=hit=>contacts++;
            for(int i=0;i<19;i++)
            {
                view.Clock.Jump(4);
                yield return null;
                Assert.False(sim.SurfaceBlocked);
                if(i==15) Assert.Greater(view.Ground.Count,0);
            }
            Assert.Greater(contacts,0);
            Assert.Greater(sim.LastImpact.NormalSpeed,2000);
            Assert.AreEqual(ContactPhase.Resting,sim.Phase);
            Assert.That(math.abs(sim.Clearance),Is.LessThan(.03));
            Assert.Greater(view.Ground.FineCount,0);
            view.EndTrial();
        }
    }
}
#endif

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
    public sealed class SurveyTests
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

        [UnityTest] public IEnumerator ExplorationTracksBodyAndMapRoundTrip()
        {
            view.Explore();
            var rig=view.Navigator;
            rig.Go(AurelisView.Preset(3));
            yield return null;
            var p=rig.Position;
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(100000,120,0));
            view.Clock.Jump(-22222);
            yield return null;
            var w=view.Snapshot["elyria"];
            var local=math.mul(math.transpose(w.Rotation.Axes),view.Eye.Global-w.Position);
            Assert.Less(math.distance(p,local),.0001);
            view.ToggleMap();
            yield return null;
            Assert.True(view.IsMap);
            view.ToggleMap();
            yield return null;
            Assert.True(view.Exploring);
            Assert.Less(math.distance(p,rig.Position),.0001);
            view.Focus("selena");
            yield return null;
            Assert.False(view.Exploring);
            Assert.AreEqual("selena",view.SelectedId);
            StartTest(LandingTest.Rotation);
            view.Explore();
            Assert.False(view.Exploring);
            view.EndTrial();
        }

        [UnityTest] public IEnumerator OrbitFlightAndGeographicBookmarks()
        {
            view.Explore();
            var rig=view.Navigator;
            rig.Go(new Viewpoint("Точка",43.01234567,179.987654,22,12,35,49));
            Assert.True(rig.Pick(-math.normalize(rig.Position)));
            Assert.AreEqual(ExploreMode.Orbit,rig.Mode);
            rig.Step(.05,default,new double2(5,-3),default,1);
            Assert.GreaterOrEqual(rig.Clearance,1);
            rig.SetMode(ExploreMode.Flight);
            var first=rig.Position;
            rig.Step(.05,new double3(.2,.3,1),default,default,0);
            Assert.Greater(math.distance(first,rig.Position),.01);
            rig.SetMode(ExploreMode.Surface);
            double clearance=rig.Clearance;
            for(int i=0;i<60;i++) rig.Step(.05,new double3(1,0,1),default,default,0);
            Assert.AreEqual(clearance,rig.Clearance,1e-6);
            var b=new AurelisView.Book();
            b.items.Add(rig.Point("Память"));
            var saved=AurelisView.Book.Parse(JsonUtility.ToJson(b));
            var pos=rig.Position;var f=rig.Forward;
            rig.Go(AurelisView.Preset(0));
            rig.Go(saved.items[0]);
            Assert.AreEqual("Память",saved.items[0].name);
            Assert.AreEqual(49,rig.Fov);
            Assert.Less(math.distance(pos,rig.Position),.0001);
            Assert.Less(math.distance(f,rig.Forward),1e-7);
            Assert.AreEqual(0,AurelisView.Book.Parse("{").items.Count);
            Assert.False(new Viewpoint("bad",91,12,100).Valid);
            yield return null;
        }

        [UnityTest] public IEnumerator AntipodesPolesAndInterrupt()
        {
            view.Explore();
            var rig=view.Navigator;
            rig.Go(new Viewpoint("",15,-180,2));
            rig.Fly(new Viewpoint("",-15,0,2),3);
            var prev=rig.Forward;
            for(int i=0;i<100;i++)
            {
                rig.Step(1d/30,default,default,default,0);
                Assert.Greater(math.dot(prev,rig.Forward),.95);
                Assert.GreaterOrEqual(rig.Clearance,1);
                Assert.Less(math.abs(math.dot(rig.Top,rig.Forward)),1e-6);
                prev=rig.Forward;
            }
            Assert.False(rig.Flying);
            Assert.AreEqual(-15,rig.Point("").lat,1e-7);
            rig.Fly(AurelisView.Preset(6),12);
            rig.Step(.01,default,new double2(10,0),default,0);
            Assert.False(rig.Flying);
            rig.Go(new Viewpoint("Север",90,0,1));
            rig.Step(.1,new double3(0,-1,1),default,default,0);
            Assert.True(rig.Limited);
            Assert.True(math.all(math.isfinite(rig.Forward)));
            yield return null;
        }

        [UnityTest] public IEnumerator IlluminatedTerrainWritesRadiance()
        {
            view.Explore();
            view.SetGroundQuality(SpaceQuality.High);
            view.Navigator.Go(AurelisView.Preset(2));
            for(int i=0;i<180;i++)
            {
                yield return null;
                if(i>50 && view.LocalRadiance && view.elyria.Scheduler.Pending==0) break;
            }
            Assert.True(view.Near);
            var target=view.LocalRadiance;
            Assert.IsNotNull(target);
            Assert.AreEqual(256,target.width);
            var req=UnityEngine.Rendering.AsyncGPUReadback.Request(target,0,TextureFormat.RGBAFloat);
            while(!req.done) yield return null;
            Assert.False(req.hasError);
            int valid=0,lit=0;
            foreach(var p in req.GetData<Color>())
            {
                if(p.a < -8000) continue;
                valid++;
                if(p.r+p.g+p.b>.01) lit++;
            }
            Assert.Greater(valid,256,"Empty height pass");
            Assert.Greater(lit,128,"No diffuse emitters");
            view.Navigator.Go(new Viewpoint("Высокая орбита",5,0,250000000));
            yield return null;
            Assert.False(view.Near);
        }

        [UnityTest] public IEnumerator PresetsUseCanonicalAtlas()
        {
            view.Explore();
            var rig=view.Navigator;
            for(int i=0;i<9;i++)
            {
                var place=AurelisView.Preset(i);
                rig.Go(place);
                var dir=PlanetAtlas.Direction(place.lon,place.lat);
                var region=view.elyria.Atlas.At(dir);
                if(i==1) Assert.AreEqual(5,region.Biome);
                if(i==2) Assert.AreEqual(9,region.Biome);
                if(i==5) Assert.AreEqual(5,region.Landmass);
                Assert.Less(math.distance(math.normalize(rig.Position),dir),1e-9);
                yield return null;
            }
            Assert.AreEqual(TerrainStyle.R2Balanced,view.elyria.Atlas.Style);
        }
    }
}
#endif

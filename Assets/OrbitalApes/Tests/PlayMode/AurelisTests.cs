#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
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
    public sealed class AurelisTests
    {
        AurelisView view;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            Assert.NotNull(view.Snapshot);
            view.Clock.SetRate(0);
        }

        [UnityTest]
        public IEnumerator CompactInnerMapKeepsFourRockyWorlds()
        {
            view.Map(ObservatoryMode.Inner);
            yield return null;
            Assert.AreEqual(5,view.Visible);
            int tracks=0;
            foreach (var line in view.GetComponentsInChildren<LineRenderer>())
                if (line.enabled) tracks++;
            Assert.AreEqual(4,tracks);
            view.Map(ObservatoryMode.System);
            yield return null;
            Assert.AreEqual(9,view.Visible);
        }

        [UnityTest]
        public IEnumerator SurveyAllBodiesAndReverse()
        {
            Assert.AreEqual(9,view.Visible);
            for (int i=0;i<view.Catalogue.Count;i++)
            {
                view.Focus(view.Catalogue[i].Id);
                view.Clock.Seek(new SimulationInstant(i*100000));
                yield return null;
                var target=view.Snapshot[i];
                Assert.AreEqual(i,view.Selected);
                // Both home moons lie inside the detailed globe's angular threshold.
                bool homeSystem=target.Body.Id=="elyria" || target.Body.Parent==view.Catalogue.Index("elyria");
                Assert.AreEqual(homeSystem,view.Near,target.Body.Id);
                Assert.AreEqual(view.Near,view.elyria.Chunks!=null);
                Assert.AreEqual(!view.Near,view.FarVisible(view.Catalogue.Index("elyria")));
                Assert.AreEqual(target.Body.Radius*3.65,math.distance(view.Eye.Global,target.Position),.002);
            }
            view.Focus("phobris");
            view.Clock.SetRate(-1000000);
            yield return null;
            var old=view.Snapshot;
            for (int i=0;i<30;i++) yield return null;
            Assert.Less(view.Snapshot.Instant.Total,old.Instant.Total);
            Assert.AreEqual(ObservatoryMode.Focus,view.Mode);
            Assert.Greater(math.distance(view.Snapshot["phobris"].Position,old["phobris"].Position),1);
            view.Map(ObservatoryMode.Satellites);
            yield return null;
            Assert.AreEqual(3,view.Visible);
            view.Free();
            yield return null;
            Assert.AreEqual(ObservatoryMode.Free,view.Mode);
        }

        [UnityTest]
        public IEnumerator SurfaceAtWarpUsesOriginalGeometry()
        {
            view.Surface(0,2);
            view.Clock.SetRate(1000000);
            var origin=view.Eye.Origin;
            int shifts=origin.ShiftCount;
            yield return null;
            var surface=view.elyria;
            Assert.AreEqual(TerrainStyle.R2Balanced,surface.Style);
            var tree=surface.Scheduler;
            Assert.NotNull(tree);
            var audit=new TreeAudit();
            for(int i=0;i<120;i++)
            {
                yield return null;
                var ray=AtlasGuide.Ray(0);
                var actual=view.Eye.Global-view.Snapshot["elyria"].Position;
                Assert.Less(math.distance(ray*(1200100+surface.Atlas.Elevation(ray)),actual),.001);
                Assert.AreSame(tree,surface.Scheduler);
                audit.Check(surface.Chunks,tree,i%30==0);
            }
            Assert.Greater(origin.ShiftCount,shifts);
        }

        [UnityTest]
        public IEnumerator HysteresisAndResourceRetirement()
        {
            foreach (double d in new[]{140,125,109,115,132,140,109,140})
            {
                bool near=d<(view.Near?135:110);
                view.Focus("elyria",d);
                yield return null;
                Assert.AreEqual(near,view.Near);
                Assert.AreEqual(!near,view.FarVisible(view.Selected));
                if (!near) Assert.IsNull(view.elyria.Chunks);
            }
            view.Focus("elyria");
            for(int i=0;i<42;i++) yield return null;
            var meshes=new List<Mesh>();
            foreach (var chunk in view.elyria.Chunks.Active) meshes.Add(chunk.Mesh);
            Assert.GreaterOrEqual(meshes.Count,6);
            view.Map(ObservatoryMode.System);
            yield return null;
            yield return null;
            foreach (var mesh in meshes) Assert.IsTrue(mesh==null);
            var layer=view.transform.Find("Aurelis • projected space");
            foreach(var filter in layer.GetComponentsInChildren<MeshFilter>(true)) meshes.Add(filter.sharedMesh);
            var materials=new List<Material>();
            foreach(var renderer in layer.GetComponentsInChildren<Renderer>(true)) materials.Add(renderer.sharedMaterial);
            Object.Destroy(view);
            yield return null;
            yield return null;
            Assert.IsTrue(layer==null);
            foreach (var mesh in meshes) Assert.IsTrue(mesh==null);
            foreach (var mat in materials) Assert.IsTrue(mat==null);
        }

        [UnityTest]
        public IEnumerator AllTourLegsAndAngularScale()
        {
            view.ResetSurvey();
            for(int i=0;i<=11;i++)
            {
                view.Tour(i);
                yield return null;
                Assert.AreEqual(15,view.Snapshot.System.Count);
                if (view.Mode==ObservatoryMode.Satellites)
                {
                    int paths=0;
                    float outer=0;
                    foreach (var line in view.GetComponentsInChildren<LineRenderer>())
                    {
                        if (!line.enabled) continue;
                        paths++;
                        for (int j=0;j<line.positionCount;j++)
                            outer=Mathf.Max(outer,((Vector2)line.GetPosition(j)).magnitude);
                    }
                    Assert.AreEqual(2,paths,"Only the two satellites belong on the local chart");
                    Assert.That(outer,Is.InRange(330f,380f),"Outermost moon must fill the chart");
                }
                Assert.IsTrue(math.all(math.isfinite(view.Eye.Global)));
            }
            view.ResetSurvey();
            view.Focus("nox");
            yield return null;
            var star=view.transform.Find("Aurelis • projected space/Аурелис");
            var d=math.distance(view.Eye.Global,view.Snapshot["aurelis"].Position);
            double ratio=star.localScale.x/star.localPosition.magnitude;
            Assert.AreEqual(view.Catalogue[0].Radius/d,ratio,ratio*1e-6);
        }
    }
}
#endif

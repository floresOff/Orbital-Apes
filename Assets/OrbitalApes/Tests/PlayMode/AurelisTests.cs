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
        public IEnumerator DisplayReferenceAndBodyCard()
        {
            view.Clock.Seek(default);
            yield return null;
            var u=view.Units;
            var home=view.Catalogue[view.Selected];
            Assert.AreEqual("elyria",home.Id);
            Assert.AreEqual(2,view.MoonCount);
            Assert.AreEqual(37773462351.75,u.EU);
            Assert.AreEqual(149597870700d,DisplayUnits.Au);
            Assert.AreEqual("1 ЭЕ",u.Distance(home.Orbit.A));
            Assert.AreEqual("0,979 ЭЕ",view.CurrentDistance);
            Assert.AreEqual("1 MЭ",u.Mass(home.Mass));
            Assert.AreEqual(2.0280778508607646e23,u.MassUnit,1e9);
            Assert.AreEqual(9.4,u.GravityUnit,1e-12);
            u.RelativeGravity=u.RelativeRadius=true;
            Assert.AreEqual("1 gЭ",u.Gravity(9.4));
            Assert.AreEqual("1 RЭ",u.Radius(home.Radius));
            u.DistanceMode=DistanceUnit.Au;
            Assert.AreEqual("0,2525 au",u.Distance(home.Orbit.A));
            u.DistanceMode=DistanceUnit.Auto;
            view.SelectBody(view.Catalogue.Index("phobris"));
            Assert.AreNotEqual("0 MЭ",u.Mass(view.Snapshot[view.Selected].Body.Mass));
            Assert.AreEqual("Спутник",view.BodyType);
            Assert.IsTrue(view.CurrentDistance.EndsWith(" км"));
            var snapshot=view.Snapshot;
            foreach (DistanceUnit mode in System.Enum.GetValues(typeof(DistanceUnit)))
            {
                u.DistanceMode=mode;
                u.Kilograms=!u.Kilograms;
                yield return null;
                Assert.AreSame(snapshot,view.Snapshot);
            }
        }

        [UnityTest]
        public IEnumerator MapPickFollowZoomAndProjection()
        {
            view.Map(ObservatoryMode.Satellites);
            view.Clock.Seek(default);
            yield return null;
            int moon=view.Catalogue.Index("selena");
            var chart=view.Chart;
            var pixel=chart.ToChart(chart.Point(view.Snapshot,moon))*(Screen.height/1000d);
            var hit=view.HitBody(new Vector2(Screen.width*.5f+(float)pixel.x,Screen.height*.5f+(float)pixel.y));
            Assert.AreEqual(moon,hit);
            view.SelectBody(hit);
            view.CentreOnSelected(true);
            chart.Physical=true;
            var node=view.transform.Find("Aurelis • projected space/Селена");
            var line=view.transform.Find("Aurelis • projected space/Orbit • selena").GetComponent<LineRenderer>();
            foreach (int rate in new[]{1,100,10000,1000000,-1000000,0})
            {
                view.Clock.SetRate(rate);
                chart.Zoom(rate==0?1e-8:.92,default);
                yield return null;
                Assert.IsTrue(chart.Following);
                Assert.AreEqual(3,view.Visible);
                Assert.Less(((Vector2)node.localPosition).magnitude,.001);
                Assert.AreEqual(view.Catalogue[moon].Radius*500/chart.Range,node.localScale.x,.0001);
                var path=line.transform.TransformPoint(line.GetPosition(0));
                var local=view.transform.InverseTransformPoint(path);
                var peri=chart.ToChart(chart.Project(view.Catalogue[moon].Orbit.Point(0)));
                Assert.AreEqual(peri.x,local.x,.02);
                Assert.AreEqual(peri.y,local.y,.02);
            }
            chart.Pan(new double2(5,-3));
            Assert.IsFalse(chart.Following);
            var cursor=new double2(20,33);
            var anchor=chart.FromChart(cursor);
            chart.Zoom(1.25,cursor);
            Assert.Less(math.distance(anchor,chart.FromChart(cursor)),1e-6);
            chart.Layers=ChartLayers.Labels;
            yield return null;
            Assert.IsFalse(line.enabled);
            Assert.AreEqual(0,view.Visible);
            Assert.AreEqual(-1,view.HitBody(Vector2.zero));
            chart.Layers|=ChartLayers.Bodies|ChartLayers.Orbits;
            view.SelectBody(view.Catalogue.Index("titanor"));
            view.Map(ObservatoryMode.Satellites);
            yield return null;
            Assert.AreEqual("titanor",view.Catalogue[view.MapParent].Id);
            Assert.AreEqual(3,view.Visible);
            view.Map(ObservatoryMode.System);
            yield return null;
            Assert.AreEqual(9,view.Visible);
        }

        [UnityTest]
        public IEnumerator SurfaceRoundTripAndStarRadius()
        {
            view.Observer(-96.02051,4.96582,2);
            yield return null;
            var point=view.Site.Radial*view.Site.Radius;
            view.Map(ObservatoryMode.System);
            view.Clock.Jump(2831278.78);
            yield return null;
            view.ReturnToSurface();
            yield return null;
            var home=view.Snapshot["elyria"];
            Assert.Less(math.distance(point,home.FixedFrame.FromUniverse(view.Eye.Global)),.001);
            var key=view.elyria.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_SunWS");
            Assert.AreEqual(view.Catalogue[0].Radius/home.Relative.Radius,key.w,1e-8);
            Assert.IsTrue(view.Day.Contains(view.Snapshot.Instant));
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
                var actual=view.Snapshot["elyria"].FixedFrame.FromUniverse(view.Eye.Global);
                Assert.IsTrue(surface.Chunks.Axes.Equals(view.Snapshot["elyria"].Rotation.Axes));
                Assert.Less(math.distance(ray*(1200100+surface.Atlas.Elevation(ray)),actual),.001);
                Assert.AreSame(tree,surface.Scheduler);
                audit.Check(surface.Chunks,tree,i%30==0);
            }
            Assert.Greater(origin.ShiftCount,shifts);
        }

        [UnityTest]
        public IEnumerator FirstObserverAfterMapAndAfterUnload()
        {
            foreach (var date in new[]{-1000000000L,9876543210L})
            {
                view.Map(ObservatoryMode.System);
                yield return null;
                Assert.IsFalse(view.Near);
                view.Clock.Seek(new SimulationInstant(date));
                view.Observer(-96.02051,4.96582,2);
                yield return null;
                Assert.IsTrue(view.Near);
                Assert.IsTrue(view.Day.Contains(view.Snapshot.Instant));
                var point=view.Snapshot["elyria"].FixedFrame.FromUniverse(view.Eye.Global);
                Assert.Less(math.distance(point,view.Site.Radial*view.Site.Radius),.001);
                Assert.AreEqual(1200100+view.elyria.Atlas.Elevation(view.Site.Radial),view.Site.Radius,.001);
            }
        }

        [UnityTest]
        public IEnumerator RotatingCameraAndSky()
        {
            view.Clock.Seek(default);
            view.Focus("elyria");
            yield return null;
            var eye=view.Eye.Global-view.Snapshot["elyria"].Position;
            view.Clock.Jump(4000);
            yield return null;
            Assert.Less(math.distance(view.Eye.Global-view.Snapshot["elyria"].Position,eye),.001);
            view.Mounted=true;
            yield return null;
            var point=view.Snapshot["elyria"].FixedFrame.FromUniverse(view.Eye.Global);
            view.Clock.Jump(-9456);
            yield return null;
            Assert.Less(math.distance(view.Snapshot["elyria"].FixedFrame.FromUniverse(view.Eye.Global),point),.001);
            view.Observer(-96.02051,4.96582,2);
            yield return null;
            view.GoToEvent(2);
            yield return null;
            Assert.Less(math.abs(view.Sky.HourAngle),1e-8);
            var layer=view.transform.Find("Aurelis • projected space");
            var sun=layer.Find("Аурелис");
            var look=sun.position-view.transform.position;
            Assert.Less(Vector3.Angle(look,(Vector3)(float3)view.Sky.Sun.Direction),.05);
            var material=view.elyria.GetComponent<MeshRenderer>().sharedMaterial;
            var key=(Vector3)material.GetVector("_SunWS");
            Assert.Less(Vector3.Angle(key,look),.05);
            for (int i=0;i<6;i++)
            {
                view.BeginShow(i);
                yield return null;
                Assert.AreEqual(i,view.Show);
                Assert.IsTrue(math.all(math.isfinite(view.Eye.Global)));
            }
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

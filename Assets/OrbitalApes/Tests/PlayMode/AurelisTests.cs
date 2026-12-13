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
        public IEnumerator WheelModesContinuousGainAndTravelFromEveryWorld()
        {
            yield return null;
            Assert.AreEqual(1,OrbitalMap.Notches(120,true,false,false));
            Assert.AreEqual(.05,OrbitalMap.Notches(.05,false,false,false));
            Assert.AreEqual(4,OrbitalMap.Notches(99999,false,false,false));
            Assert.Greater(OrbitalMap.Notches(1,false,true,false),1);
            Assert.Less(OrbitalMap.Notches(1,false,false,true),1);
            double gain=0;
            for(double h=.0001;h<1e6;h*=1.02)
            {
                double next=OrbitalMap.Sensitivity(h,1);
                if (gain>0) Assert.That(next-gain,Is.InRange(0d,.005));
                gain=next;
            }
            var chart=view.Chart;
            var frame=view.Snapshot;
            for(int i=1;i<view.Catalogue.Count;i++)
            {
                double r=frame[i].Body.Radius;
                view.Approach(i,false,false);
                chart.Fly(frame,i,r+100000,false);
                chart.Wheel(frame,1);
                Assert.That(chart.Goal-r,Is.InRange(60000d,90000d));
                chart.Wheel(frame,-1);
                Assert.Greater(chart.Goal,chart.Range);
                for(int n=0;n<60;n++)
                {
                    chart.Wheel(frame,-1);
                    chart.Advance(frame,.16);
                    Assert.IsTrue(math.all(math.isfinite(chart.Eye)));
                    Assert.AreEqual(i,chart.Selected);
                }
                Assert.Greater(chart.Range,frame["nox"].Body.Orbit.A*2.85);
                Assert.AreEqual(0,chart.ReferenceBody);
                Assert.Less(math.distance(frame[0].Position,chart.Centre),.01);
                for(int n=0;n<80;n++)
                {
                    chart.Wheel(frame,1);
                    chart.Advance(frame,.2);
                    Assert.Greater(math.distance(chart.Eye,frame[i].Position),r);
                }
                Assert.Less(chart.Range-r,5000);
            }
        }

        [UnityTest]
        public IEnumerator CursorRaySelectionInterruptAndNewDestination()
        {
            var chart=view.Chart;
            int home=view.Selected,moon=view.Catalogue.Index("selena");
            view.Map(ObservatoryMode.Satellites);
            yield return null;
            Vector2 p=view.GetComponent<Camera>().WorldToScreenPoint(view.transform.Find("Aurelis • projected space/Селена").position);
            int hit=view.HitBody(p);
            Assert.AreEqual(moon,hit);
            var eye=chart.Eye;
            chart.Wheel(view.Snapshot,1,hit);
            Assert.Less(math.distance(eye,chart.Eye),.001);
            Assert.AreEqual(home,chart.Selected);
            Assert.AreEqual(moon,chart.Target);
            chart.Advance(view.Snapshot,.6);
            Assert.Less(math.distance(chart.Centre,view.Snapshot[moon].Position),300);
            view.ClickMap(moon,1);
            Assert.AreEqual(moon,view.Selected);
            view.ClickMap(moon,2);
            chart.Advance(view.Snapshot,.08);
            Assert.IsTrue(chart.Moving);
            chart.Wheel(view.Snapshot,-1);
            Assert.IsFalse(chart.Moving);
            view.ClickMap(view.Catalogue.Index("phobris"),2);
            Assert.IsTrue(chart.Moving);
            chart.Rotate(2,1);
            Assert.IsFalse(chart.Moving);
            Assert.AreEqual("phobris",view.SelectedId);
        }

        [UnityTest]
        public IEnumerator InertialSkyPixelsIgnoreTranslationAndFollowProjection()
        {
            yield return null;
            var cam=view.GetComponent<Camera>();
            var sky=view.transform.Find("Aurelis • projected space/Survey sky");
            int mask=cam.cullingMask;
            int layer=sky.gameObject.layer;
            var rt=RenderTexture.GetTemporary(640,360,24);
            var tex=new Texture2D(640,360,TextureFormat.RGBA32,false);
            var old=RenderTexture.active;
            var target=cam.targetTexture;
            Color32[] Read()
            {
                cam.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,640,360),0,0);
                return tex.GetPixels32();
            }
            try
            {
                sky.gameObject.layer=31;
                cam.cullingMask=1<<31;
                cam.targetTexture=rt;
                var first=Read();
                view.Approach(view.Catalogue.Index("nox"),true,false);
                yield return null;
                var second=Read();
                int peak=-1,bright=0,changed=0;
                for(int i=0;i<first.Length;i++)
                {
                    if (System.Math.Abs(first[i].g-second[i].g)>3) changed++;
                    if (i%640<160 || i%640>480 || i/640<100 || i/640>260) continue;
                    if (first[i].g>bright) { peak=i; bright=first[i].g; }
                }
                Assert.Less(changed,100);
                Assert.Greater(bright,50);
                var ray=cam.ScreenPointToRay(new Vector3(peak%640+.5f,peak/640+.5f));
                view.Chart.Aim(62,23);
                yield return null;
                var rotated=Read();
                var pixel=cam.WorldToScreenPoint(cam.transform.position+ray.direction*1000);
                int local=0;
                for(int y=-2;y<=2;y++) for(int x=-2;x<=2;x++)
                    local=System.Math.Max(local,rotated[((int)pixel.y+y)*640+(int)pixel.x+x].g);
                Assert.Greater(local,bright*.35);
                Assert.Greater(math.abs(pixel.y-peak/640),15);
            }
            finally
            {
                sky.gameObject.layer=layer;
                cam.cullingMask=mask;
                cam.targetTexture=target;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(tex);
            }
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
            var camera=view.GetComponent<Camera>();
            Assert.IsFalse(camera.orthographic);
            var node=view.transform.Find("Aurelis • projected space/Селена");
            var pixel=camera.WorldToScreenPoint(node.position);
            Assert.AreEqual(moon,view.HitBody(pixel));
            view.SelectBody(moon);
            view.CentreOnSelected(true);
            Assert.IsTrue(chart.Moving);
            for(int i=0;i<80;i++) chart.Advance(view.Snapshot,.02);
            Assert.IsFalse(chart.Moving);
            var line=view.Path(moon);
            foreach (int rate in new[]{1,100,10000,1000000,-1000000,0})
            {
                view.Clock.SetRate(rate);
                chart.Rotate(37,6);
                chart.Zoom(rate==0?1e-8:.92);
                yield return null;
                Assert.IsTrue(chart.Following);
                Assert.IsTrue(line.enabled);
                Assert.Less(((Vector2)node.localPosition).magnitude,.003);
                Assert.AreEqual(view.Catalogue[moon].Radius*view.RenderScale,node.localScale.x,.0001);
                Assert.Less(math.distance(view.Snapshot[moon].Position,chart.Centre),.001);
            }
            chart.Pan(new double2(.05,-.03));
            Assert.IsFalse(chart.Following);
            double distance=chart.Range;
            chart.Advance(view.Snapshot,1);
            Assert.Less(chart.Range,distance);
            chart.Zoom(2);
            chart.Advance(view.Snapshot,1);
            Assert.Greater(chart.Range,1.9*view.Catalogue[moon].Radius);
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
        public IEnumerator MapRoutePoseAndUnitsNeverChangeTheSnapshot()
        {
            yield return null;
            var frame=view.Snapshot;
            int home=view.Catalogue.Index("elyria");
            int moon=view.Catalogue.Index("selena");
            var chart=view.Chart;
            view.Units.Scientific(true);
            Assert.AreEqual("0,2525 au",view.Units.Distance(frame[home].Body.Orbit.A));
            Assert.AreEqual("39000 км",view.Units.Distance(frame[moon].Body.Orbit.A,true));
            view.Units.Scientific(false);
            Assert.AreEqual("1 MЭ",view.Units.Mass(frame[home].Body.Mass));
            Assert.AreEqual("1 ЭЕ",view.Units.Distance(frame[home].Body.Orbit.A));
            chart.Aim(48,22);
            var tilt=chart.Attitude;
            foreach (int index in new[]{0,home,moon,home,0})
            {
                view.Approach(index,index==0);
                Assert.IsTrue(chart.Moving);
                for (int j=0;j<90;j++)
                {
                    chart.Advance(frame,1d/60);
                    Assert.IsTrue(math.all(math.isfinite(chart.Eye)));
                    Assert.Greater(chart.Range,0);
                }
                yield return null;
                Assert.AreSame(frame,view.Snapshot);
                Assert.AreEqual(0,Quaternion.Angle(tilt,chart.Attitude),.05);
                Assert.Less(math.distance(frame[index].Position,chart.Centre),.001);
                Assert.AreEqual(index,chart.Target);
            }
            view.Approach(moon,false,false);
            for(int n=0;n<40 && chart.Range<9*frame[moon].Body.Orbit.A;n++)
            {
                chart.Wheel(frame,-1);
                chart.Advance(frame,.3);
            }
            Assert.AreEqual(home,chart.ReferenceBody);
            for (int i=0;i<20;i++) { chart.Wheel(frame,-1); chart.Advance(frame,.3); }
            Assert.AreEqual(0,chart.ReferenceBody);
            Assert.AreEqual(moon,chart.Selected);
            Assert.AreEqual(moon,chart.Target);
            view.Observer(-96.02051,4.96582,2);
            yield return null;
            var before=view.Eye.Global;
            view.ToggleMap();
            yield return null;
            view.ToggleMap();
            yield return null;
            Assert.AreEqual(ObservatoryMode.Surface,view.Mode);
            Assert.Less(math.distance(before,view.Eye.Global),.001);
        }

        [UnityTest]
        public IEnumerator AllMoonsUseInertialPlanesAndRenderedBasis()
        {
            foreach (int date in new[]{0,71235,-3141592,99194123})
            foreach (string id in new[]{"phobris","selena","pyros","cryona","entar","mira"})
            {
                int i=view.Catalogue.Index(id);
                int parent=view.Catalogue[i].Parent;
                view.Clock.Seek(new SimulationInstant(date));
                view.Approach(parent,true,false);
                view.Chart.Aim(date%360,27);
                yield return null;
                var o=view.Catalogue[i].Orbit;
                var sample=o.Evaluate(new SimulationInstant(date));
                var snapshot=view.Snapshot;
                var relative=snapshot[i].Position-snapshot[parent].Position;
                Assert.Less(math.distance(sample.Position,relative),.001,id);
                Assert.Less(math.distance(sample.Velocity,snapshot[i].Velocity-snapshot[parent].Velocity),1e-7,id);
                Assert.Less(math.abs(math.dot(relative,o.W)),.001,id);
                Assert.Greater(math.dot(math.cross(relative,sample.Velocity),o.W),0);
                Assert.AreEqual(o.Inclination,math.acos(math.dot(view.Catalogue[parent].Equator.c2,o.W)),1e-9);
                var path=view.Path(i);
                Assert.IsTrue(path.enabled);
                var mat=path.sharedMaterial;
                var proxy=view.transform.Find("Aurelis • projected space/"+view.Catalogue[i].Name);
                var angle=AurelisView.Basis(o,snapshot[parent].Position-view.Eye.Global,out _,out _,out _);
                Vector3 Draw(double e)=>(Vector3)mat.GetVector("_Origin")+
                    (Vector3)mat.GetVector("_Major")*(float)(math.cos(e-angle)-1)+
                    (Vector3)mat.GetVector("_Minor")*(float)math.sin(e-angle);
                Assert.Less(Vector3.Distance(Draw(sample.EccentricAnomaly),proxy.localPosition),.002f,id);
                var centre=view.transform.Find("Aurelis • projected space/"+view.Catalogue[parent].Name);
                Assert.AreEqual(o.Periapsis*view.RenderScale,Vector3.Distance(Draw(0),centre.localPosition),.002);
                Assert.AreEqual(o.Apoapsis*view.RenderScale,Vector3.Distance(Draw(math.PI),centre.localPosition),.002);
                Assert.AreEqual(parent,view.Segment(i).Centre);
                Assert.IsTrue(view.Segment(i).At(snapshot.Instant).Velocity.Equals(sample.Velocity));
            }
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
            Assert.AreEqual(4,view.ActivePaths);
            view.Map(ObservatoryMode.System);
            yield return null;
            Assert.AreEqual(9,view.Visible);
        }

        [UnityTest]
        public IEnumerator SurveyAllBodiesAndReverse()
        {
            view.Map(ObservatoryMode.System);
            yield return null;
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
        public IEnumerator PhotospherePoseLodAndWarp()
        {
            var star=view.transform.Find("Aurelis • projected space/Аурелис");
            var shader=star.GetComponent<MeshRenderer>().sharedMaterial.shader;
            Assert.AreEqual("Orbital Apes/Aurelis Star",shader.name);
            Assert.IsTrue(shader.isSupported);
            Assert.IsTrue(view.GetComponent<Camera>().allowHDR);
            foreach (var q in new[]{SpaceQuality.Performance,SpaceQuality.High,SpaceQuality.Ultra})
            {
                view.SetSpaceQuality(q);
                view.Clock.Seek(new SimulationInstant(-330001));
                view.Clock.SetRate(1000000);
                view.Approach(0,false,false);
                float last=0;
                foreach(double ratio in new[]{20000d,200,30,4,1.3})
                {
                    view.Chart.Fly(view.Snapshot,0,ratio*view.Catalogue[0].Radius,false);
                    yield return null;
                    Assert.AreEqual(q,view.Star.Quality);
                    Assert.IsTrue(star.gameObject.activeSelf);
                    Assert.AreEqual(1/ratio,star.localScale.x/star.localPosition.magnitude,2e-6);
                    Assert.Less(Vector3.Angle(star.up,(Vector3)(float3)view.Snapshot[0].Rotation.Axes.c1),.05);
                    Assert.Greater(view.Star.RadiusPixels,last);
                    last=view.Star.RadiusPixels;
                    Assert.IsTrue(float.IsFinite(view.Star.Exposure));
                }
                view.Focus("aurelis",3.42);
                yield return null;
                Assert.Greater(view.Star.RadiusPixels,1);
                Assert.AreEqual(1/3.42,star.localScale.x/star.localPosition.magnitude,1e-6);
            }
        }

        [UnityTest]
        public IEnumerator WeatherHistoryAndResources()
        {
            view.Focus("elyria");
            yield return null;
            yield return null;
            Assert.NotNull(view.Atmosphere);
            var pass=view.Atmosphere;
            var lut=pass.Optical;
            Assert.NotNull(lut);
            Assert.AreEqual(256,lut.width);
            long high=pass.BufferBytes;
            Assert.Greater(high,0);
            var save=view.SaveWeather();
            int seed=view.WeatherSeed;
            int resets=pass.Resets;
            view.Clock.Jump(-7200);
            // The test resumes after Update. Wait for the new snapshot, then for its render.
            yield return null;
            Assert.AreEqual(view.Clock.Now,view.Snapshot.Instant);
            yield return null;
            Assert.IsFalse(pass.Accumulating);
            view.WeatherSeed++;
            view.SetSpaceQuality(SpaceQuality.Ultra);
            yield return null;
            Assert.Greater(pass.BufferBytes,high);
            Assert.IsFalse(pass.Accumulating);
            Assert.Greater(pass.Resets,resets);
            view.LoadWeather(save);
            Assert.AreEqual(seed,view.WeatherSeed);
            Assert.IsTrue(view.Clock.Paused);
            view.Clock.SetRate(1000000);
            yield return null;
            Assert.IsFalse(pass.Accumulating);
            view.Clock.Reverse();
            view.Observer(-50,12);
            yield return null;
            Assert.IsTrue(view.Near);
            Assert.IsFalse(pass.Accumulating);
            view.SetSpaceQuality(SpaceQuality.Performance);
            yield return null;
            Assert.Less(pass.BufferBytes,high);
            var shadow=pass.ShadowTexture;
            var cloud=pass.CloudTexture;
            view.enabled=false;
            yield return null;
            yield return null;
            Assert.IsTrue(cloud==null && shadow==null && lut==null);
        }

        [UnityTest]
        public IEnumerator LensOcclusionOverRealPlanet()
        {
            var frame=view.Snapshot;
            var earth=frame["elyria"];
            var axis=math.normalize(frame[0].Position-earth.Position);
            var side=math.normalize(math.cross(axis,new double3(0,1,0)));
            view.Free();
            view.transform.rotation=Quaternion.LookRotation((Vector3)(float3)axis);
            float last=2;
            foreach(double x in new[]{1.5,1.04,1,.96,0})
            {
                view.Eye.Global=earth.Position+earth.Body.Radius*(side*x-axis*8);
                yield return null;
                Assert.Less(view.Star.Glare,last);
                last=view.Star.Glare;
                if (x==1) Assert.That(view.Star.Observer.Visibility,Is.InRange(.46,.54));
            }
            Assert.AreEqual(0,last);
            Assert.IsFalse(view.transform.Find("Aurelis • projected space/Lens").gameObject.activeSelf);
            view.Eye.Global=earth.Position+earth.Body.Radius*(side*2-axis*8);
            yield return null;
            Assert.Greater(view.Star.Glare,0);
        }

        [UnityTest]
        public IEnumerator ExposureConvergesAndEffectsAreReleased()
        {
            yield return null;
            var layer=view.transform.Find("Aurelis • projected space");
            var corona=layer.Find("Corona").GetComponent<Renderer>().sharedMaterial;
            var lens=layer.Find("Lens").GetComponent<Renderer>().sharedMaterial;
            view.Approach(0,false,false);
            var previous=view.Star.Exposure;
            for(int i=0;i<10;i++)
            {
                yield return null;
                Assert.Greater(view.Star.Exposure,0);
                Assert.LessOrEqual(view.Star.Exposure,previous+.0001f);
                previous=view.Star.Exposure;
            }
            Object.Destroy(view);
            yield return null;
            yield return null;
            Assert.IsTrue(lens==null && corona==null);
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
                    Assert.AreEqual(2,view.ActivePaths);
                    double outer=0;
                    for(int j=1;j<view.Catalogue.Count;j++)
                        if (view.Path(j).enabled) outer=math.max(outer,view.Catalogue[j].Orbit.Apoapsis);
                    Assert.That(outer/view.Chart.Range,Is.InRange(.34,.36));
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

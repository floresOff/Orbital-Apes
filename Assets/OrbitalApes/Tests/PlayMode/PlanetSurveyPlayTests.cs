#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        // Controlled instrument checkout on a two-body arc. The test injects
        // the initial orbit and a final recovery state, not incidental flight data.
        IEnumerator OrbitalPass(ResearchArchive a,double tilt,long start)
        {
            using var ground=new TerrainColliders(view.elyria.Atlas);
            int earth=view.Catalogue.Index("elyria");
            var b=view.Catalogue[earth];
            var epoch=new SimulationInstant(start);
            var frame=CelestialEphemeris.EvaluateAll(view.Catalogue,epoch);
            var centre=frame[earth];
            double d=b.Radius+136000;
            var basis=VenetsRelief.Basis;
            var forward=basis.c0*math.cos(tilt)+basis.c2*math.sin(tilt);
            var p=new Cartesian(math.mul(centre.Rotation.Axes,VenetsRelief.Up)*d,
                math.mul(centre.Rotation.Axes,forward)*math.sqrt(b.Mu/d));
            var orbit=new UniversalArc(p,b.Mu,epoch);
            var stage=VehiclePlan.Compile(AurelisView.ResearchVehicle().Drawing).Stages[0];
            var lab=new SciencePayload(a,VenetsRelief.Up,u=>AurelisView.SurveyPoint(ground,u),
                new ScienceSite(frame,earth,p,double3x3.identity),stage);
            Assert.True(lab.MapNewAreas(ModuleKind.Radar,true));
            for(int i=1;i<=28;i++)
            {
                var t=new SimulationInstant(start+i*100);
                Assert.True(orbit.TryAt(t,out var state));
                var date=CelestialEphemeris.EvaluateAll(view.Catalogue,t);
                lab.Advance(new ScienceSite(date,earth,state,double3x3.identity),stage,false,false,true);
                if(i%6==0)yield return null;
            }
            Assert.That(lab.Records.Count,Is.GreaterThan(35));
            Assert.LessOrEqual(lab.Records.Count,140);
            Assert.True(lab.Records.All(p=>math.abs(p.data.altitude-136000)<.01));
            int count=a.Items.Count;
            lab.StopAll();
            var recovery=CelestialEphemeris.EvaluateAll(view.Catalogue,new SimulationInstant(start+3200));
            var location=math.mul(recovery[earth].Rotation.Axes,VenetsRelief.Up)*(b.Radius+27);
            lab.Advance(new ScienceSite(recovery,earth,new Cartesian(location,double3.zero),double3x3.identity,SiteMode.Ground),
                stage,false,false,false);
            Assert.AreEqual(count+lab.Records.Count,a.Items.Count);
        }

        [TestCase(0,0)]
        [TestCase(-52,179.75)]
        [TestCase(84,-170)]
        [TestCase(90,0)]
        public void SurfaceGlobeGeographicProjection(double lat,double lon)
        {
            var pose=new GlobePose();
            pose.Aim(lat,lon);
            Assert.That((pose.Face(lat,lon)-Vector3.forward).magnitude,Is.LessThan(1e-5f));
            var cursor=new Vector2(.27f,-.2f);
            Assert.True(pose.At(cursor,out double a,out double b));
            Assert.Less(((Vector2)pose.Face(a,b)-cursor).magnitude,1e-5f);
            Assert.False(pose.At(Vector2.one,out _,out _));
            pose.Magnify(80,Vector2.zero);
            Assert.AreEqual(16,pose.Zoom);
            pose.Magnify(.001f,Vector2.zero);
            Assert.AreEqual(1,pose.Zoom);
        }

        [UnityTest] public IEnumerator GlobeSurveyFromEmptyToOrbitWithoutPickingTargets()
        {
            try
            {
                var a=new ResearchArchive();
                view.ReviewArchive(a);
                view.FocusInterface=true;
                view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();yield return null;
                bool Has(string value)=>Object.FindObjectsByType<Text>().Any(t=>t.text==value);
                Tap("Съёмка");yield return null;
                Assert.True(Has("Пока нет замеров"));
                Assert.IsNull(a.Notebook.Waypoint);
                Assert.IsNull(a.Graph.Active);
                Tap("ArrowLeft");yield return null;
                yield return OrbitalPass(a,.65,0);
                yield return OrbitalPass(a,-1.16,12800);
                yield return OrbitalPass(a,1.52,24800);
                int initial=a.Items.Count;
                var map=new PlanetSurvey("elyria",ModuleKind.Radar);
                map.Rebuild(a);
                Assert.AreEqual(initial,map.Occupied.Count);
                Assert.Greater(map.High,map.Low);
                Tap("Лаборатория");yield return null;
                Tap("Глобус");yield return null;
                var sphere=GameObject.Find("Глобус");
                Assert.IsNotNull(sphere);
                int builds=view.PageBuilds;
                Tap("Сетка");yield return InterfaceReview("Survey");
                Assert.IsTrue(GameObject.Find("Результаты").GetComponent<Graphic>().canvasRenderer.materialCount>0);
                Tap("Plus");yield return null;
                Assert.True(Has(1.35f.ToString("0.#")+"×"));
                Tap("Globe");yield return null;
                Assert.AreEqual(builds,view.PageBuilds);
                var rect=(RectTransform)sphere.transform;
                var mouse=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
                ExecuteEvents.Execute(sphere,mouse,ExecuteEvents.pointerClickHandler);yield return null;
                Assert.True(Has("Сравнить участки"));
                Tap("Сравнить участки");yield return null;
                Assert.True(Has("Разведка поверхности"));
                Tap("ArrowLeft");yield return null;
                Tap("X");yield return null;
                Tap("Высота поверхности");yield return InterfaceReview("SurveyLayers");
                Tap("Температура воздуха");yield return null;
                Assert.True(Has("Пока нет замеров"));
                Tap("ArrowLeft");yield return null;
                Assert.True(view.ScienceOpen);
                Assert.AreEqual(initial,a.Items.Count);
                Assert.IsNull(a.Notebook.Waypoint);
                Assert.IsTrue(a.Items.All(f=>!f.Studied));
                Assert.IsNull(a.Graph.Active);
            }
            finally{SessionState.EraseBool("OrbitalApes.CaptureInterface");}
        }

        [UnityTest] public IEnumerator GlobeSurveyRunsWhenClosedOnARealCraft()
        {
            var a=new ResearchArchive();
            view.ReviewArchive(a);
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;Tap("Спектр");yield return null;
            Tap("На стартовую А");view.Clock.SetRate(0);yield return null;yield return null;
            Tap("Наука    N");yield return null;
            Tap("Съёмка");yield return null;
            Tap("Сканировать");yield return null;
            Assert.True(view.Payload.Mapping(ModuleKind.Radar));
            Tap("Высота поверхности");yield return null;
            Tap("Температура воздуха");yield return null;
            Tap("Сканировать");yield return null;
            Assert.True(view.Payload.Mapping(ModuleKind.Thermometer));
            Assert.IsEmpty(view.Payload.Records);
            Tap("ArrowLeft");yield return null;
            Tap("X");yield return null;
            Assert.False(view.ScienceOpen);
            for(int i=0;i<18;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.ContactFlight.State.Instant.Total+.25m));
                yield return null;
            }
            Assert.AreEqual(2,view.Payload.Records.Count);
            Assert.IsEmpty(a.Items);
            Tap("Наука    N");yield return null;
            Tap("Съёмка");yield return null;
            try {yield return InterfaceReview("SurveyFlight");}
            finally {SessionState.EraseBool("OrbitalApes.CaptureInterface");}
            Tap("Остановить съёмку");yield return null;
            Assert.False(view.Payload.Mapping(ModuleKind.Radar));
            Assert.True(view.Payload.Mapping(ModuleKind.Thermometer));
            Assert.IsNull(a.Notebook.Waypoint);
        }
    }
}
#endif

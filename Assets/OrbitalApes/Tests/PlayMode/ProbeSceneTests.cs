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
    public sealed class ProbeSceneTests
    {
        AurelisView view;
        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Focus("elyria");
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            yield return null;
        }

        void StartPaused(Trial trial,bool multi=false)
        {
            view.RunTrial(trial,0,multi);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
        }

        [UnityTest]
        public IEnumerator SelectFollowChangeReferenceAndRelease()
        {
            StartPaused(Trial.Race);
            yield return null;
            Assert.AreEqual(3,view.ProbeCount);
            view.ChooseProbe(2,true);
            view.Clock.Jump(60);
            yield return null;
            yield return null;
            var state=view.ActiveProbe;
            Assert.AreEqual("OA-03",state.Id);
            Assert.IsTrue(view.FollowingProbe);
            Assert.Less(math.distance(view.Chart.Centre,state.Barycentric.Position),.001);
            foreach(string body in new[]{"selena","aurelis","elyria"})
            {
                view.DisplayRelativeTo(body);
                yield return null;
                Assert.AreEqual(state.Barycentric,view.ActiveProbe.Barycentric);
            }
            view.WatchProbe();
            yield return null;
            yield return null;
            Assert.Less(math.distance(view.Eye.Global,state.Barycentric.Position),15);
            var scout=GameObject.Find("Scout • 260 kg");
            Assert.IsNotNull(scout);
            var mesh=scout.GetComponent<MeshFilter>().sharedMesh;
            var material=scout.GetComponent<MeshRenderer>().sharedMaterial;
            view.CentreTrial();
            yield return null;
            var arc=GameObject.Find("Forecast OA-03");
            Assert.IsNotNull(arc);
            view.EndTrial();
            yield return null;
            yield return null;
            Assert.IsTrue(!mesh && !material && !scout && !arc);
            Assert.IsFalse(view.LabOpen);
        }

        [UnityTest]
        public IEnumerator WarpRefusalAndSphereContact()
        {
            StartPaused(Trial.Impact);
            view.Clock.SetRate(1000000);
            yield return null;
            yield return null;
            Assert.IsTrue(view.Clock.Paused);
            Assert.AreEqual(0,view.ProbeElapsed);
            for(int i=0;i<4;i++){view.Clock.Jump(100);yield return null;yield return null;}
            Assert.AreEqual(FlightStatus.SphereContact,view.ActiveProbe.Status);
            Assert.AreEqual(view.ActiveProbe.Instant,view.Snapshot.Instant);
            Assert.AreEqual(332.974,view.ProbeElapsed,.001);
            view.EndTrial();
        }

        [UnityTest]
        public IEnumerator SaveInsideStepThenContinue()
        {
            const string slot="Aurelis.probe.1";
            string original=PlayerPrefs.GetString(slot,null);
            try
            {
                foreach(bool field in new[]{false,true})
                {
                    StartPaused(Trial.Check,field);
                    view.Clock.Jump(55.17);
                    yield return null;
                    yield return null;
                    view.SaveFlight();
                    view.Clock.Jump(91);
                    yield return null;
                    yield return null;
                    var expected=view.ActiveProbe;
                    Assert.IsTrue(view.LoadFlight());
                    view.Clock.Jump(91);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(expected.Instant,view.ActiveProbe.Instant);
                    Assert.Less(math.distance(expected.Barycentric.Position,view.ActiveProbe.Barycentric.Position),.001);
                    Assert.Less(math.distance(expected.Barycentric.Velocity,view.ActiveProbe.Barycentric.Velocity),1e-6);
                    if(!field) Assert.Less(view.ProbeError,.001);
                }
            }
            finally
            {
                if(string.IsNullOrEmpty(original)) PlayerPrefs.DeleteKey(slot);
                else PlayerPrefs.SetString(slot,original);
                PlayerPrefs.Save();
                view.EndTrial();
            }
        }

        [UnityTest]
        public IEnumerator LaunchFromRotatingAxes()
        {
            StartPaused(Trial.Rotation);
            yield return null;
            var craft=view.ActiveProbe;
            var body=view.Snapshot[craft.Primary];
            double v=System.Math.Sqrt(body.Body.Mu/1400000);
            Assert.AreEqual(v,math.length(craft.Barycentric.In(body.FixedFrame).Velocity),1e-7);
            Assert.AreEqual(v+math.length(body.FixedFrame.Spin)*1400000,
                math.length(craft.Barycentric.Velocity-body.Velocity),1e-7);
            view.EndTrial();
        }

        [UnityTest]
        public IEnumerator NumericalForecastAgreesWithFlight()
        {
            foreach(var trial in new[]{Trial.Circle,Trial.Ellipse,Trial.Escape,Trial.Parabola,Trial.Selena})
            {
                StartPaused(trial);
                var state=view.ActiveProbe;
                bool multi=trial==Trial.Selena;
                var copy=new ProbeFlight(state,view.Snapshot,multi,multi?8:.5);
                var path=new ProbePrediction(copy,view.Snapshot,Color.white,multi?27000:0);
                Assert.AreEqual(0,copy.Steps);
                view.Clock.Jump(93.7);
                yield return null;
                yield return null;
                var point=path.Segment.At(view.Snapshot.Instant);
                var actual=view.ActiveProbe.RelativeTo(view.Snapshot,state.Primary);
                Assert.Less(math.distance(point.Position,actual.Position),.1,trial.ToString());
                Assert.Less(math.distance(point.Velocity,actual.Velocity),.05,trial.ToString());
            }
            view.EndTrial();
        }
    }
}
#endif

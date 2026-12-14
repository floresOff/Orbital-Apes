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
    public sealed class RailSceneTests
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
        public IEnumerator FastForwardReverseAndRebase()
        {
            StartPaused(Trial.Fleet);
            view.Clock.SetRate(1000000);
            yield return null;
            yield return null;
            Assert.AreEqual(PhysicsMode.Rails,view.ProbeMode);
            Assert.AreEqual(1000000,view.Clock.Rate);
            view.Clock.SetRate(0);
            yield return null;
            yield return null;
            var state=view.ActiveProbe;
            var instant=state.Instant;
            view.Clock.Jump(-10);
            yield return null;
            yield return null;
            Assert.AreEqual(instant.Total-10,view.ActiveProbe.Instant.Total);
            view.Clock.Seek(instant);
            yield return null;
            yield return null;
            Assert.AreEqual(state,view.ActiveProbe);
            Assert.Less(math.abs(math.distance(view.Snapshot["elyria"].Position,state.Barycentric.Position)-1400000),.005);
            var expected=new ProbeState[3];
            for(int i=0;i<3;i++){view.ChooseProbe(i,true);expected[i]=view.ActiveProbe;}
            string record=view.CaptureFlight();
            Assert.IsFalse(view.RestoreFlight(record.Replace("OA-CS-001.R1","wrong")));
            view.Clock.Jump(1000000);
            yield return null;
            yield return null;
            Assert.True(view.RestoreFlight(record));
            for(int i=0;i<3;i++)
            {
                view.ChooseProbe(i,false);
                Assert.AreEqual(expected[i],view.ActiveProbe);
                Assert.AreEqual(PhysicsMode.Rails,view.ProbeMode);
            }
            view.Clock.SetRate(1);
            yield return null;
            yield return null;
            Assert.AreEqual(PhysicsMode.Active,view.ProbeMode);
            view.Clock.SetRate(-10);
            yield return null;
            yield return null;
            Assert.IsTrue(view.Clock.Paused);
            view.EndTrial();
        }

        [UnityTest]
        public IEnumerator CancelAndRebuild()
        {
            StartPaused(Trial.Selena);
            var snapshot=view.Snapshot;
            var flight=new ProbeFlight(view.ActiveProbe,snapshot,true,8);
            var path=new ProbePrediction(flight,snapshot,Color.white,27000,true);
            for(int i=0;i<10;i++) path.Work();
            path.Cancel();
            int count=path.Count;
            path.Work();
            Assert.AreEqual(count,path.Count);
            Assert.IsFalse(path.Matches(flight));
            StartPaused(Trial.Circle);
            var sim=new ProbeFlight(view.ActiveProbe,snapshot);
            var rebuilt=new ProbePrediction(sim,snapshot,Color.white);
            Assert.True(rebuilt.Ready);
            Assert.True(rebuilt.Matches(sim));
            sim.Switch(PhysicsMode.Rails,snapshot);
            Assert.False(rebuilt.Matches(sim));
            view.Clock.Jump(97);
            yield return null;
            yield return null;
            Assert.IsTrue(view.ReadyPath);
            var prediction=rebuilt.Segment.At(view.Snapshot.Instant);
            var live=view.ActiveProbe.RelativeTo(view.Snapshot,view.ActiveProbe.Primary);
            double error=math.distance(live.Position,prediction.Position);
            double display=math.distance(live.Position,(double3)(float3)live.Position);
            TestContext.WriteLine(System.FormattableString.Invariant($"forecast_m={error:R} float_vertex_m={display:R}"));
            Assert.Less(error,.01);
            Assert.Less(display,.2);
            view.EndTrial();
        }

        [UnityTest]
        public IEnumerator FlybyHasNoArtificialCapture()
        {
            StartPaused(Trial.Flyby);
            double min=double.MaxValue;
            int switches=0,prev=view.ProbeReference;
            for(int i=0;i<162;i++)
            {
                view.Clock.Jump(100);
                yield return null;
                if(prev!=view.ProbeReference){switches++;prev=view.ProbeReference;}
                var current=view.ActiveProbe;
                Assert.AreEqual(PhysicsMode.Active,view.ProbeMode);
                var rel=current.RelativeTo(view.Snapshot,current.Primary);
                min=math.min(min,math.length(rel.Position));
                Assert.AreEqual(FlightStatus.Flying,current.Status);
            }
            TestContext.WriteLine(System.FormattableString.Invariant($"flyby_min_radius_m={min:R} switches={switches}"));
            Assert.AreEqual(2,switches);
            Assert.Greater(min,view.Catalogue[view.ActiveProbe.Primary].Radius);
            Assert.Less(min,700000);
            view.EndTrial();
        }
    }
}
#endif

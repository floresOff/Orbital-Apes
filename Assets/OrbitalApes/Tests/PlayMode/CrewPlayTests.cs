#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class RecoveryPlayTests
    {
        IEnumerator CrewWait(int count)
        {
            for(int i=0;i<count;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.19m));
                yield return null;
            }
        }

        IEnumerator OpenAirlock()
        {
            Assert.True(view.LeaveCabin());
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
            for(int k=0;k<110 && !view.Excursion.HandsFree;k++)yield return CrewWait(1);
            Assert.True(view.Excursion.HandsFree);
            yield return null;
        }

        IEnumerator InsideAgain()
        {
            Assert.True(view.Excursion.CanBoard(view.SuitWorld));
            view.PilotPrimary();
            for(int k=0;k<110 && view.Outside;k++)yield return CrewWait(1);
            Assert.False(view.Outside || view.HatchOpen);
            yield return null;
            Assert.False(GameObject.Find("Чип • выход"));
        }

        [UnityTest,Timeout(160000)] public IEnumerator SpacewalkStaysInOrbitAfterSavingAndReturns()
        {
            view.ReviewArchive(new ResearchArchive());
            Assert.False(view.LeaveCabin(),"autopilot is committed to launch");
            yield return Seek(330);
            Assert.True(Ship.CanDrift);
            Assert.True(Ship.Switch(PhysicsMode.Rails,view.Snapshot));
            yield return OpenAirlock();
            Assert.AreEqual(SuitMode.Rail,view.Excursion.mode);
            Assert.True(GameObject.Find("Поручни люка"));
            Assert.True(view.PackJump());
            yield return CrewWait(14);
            Assert.True(view.Excursion.Floating);
            Assert.True(GameObject.Find("Леер"));
            Assert.False(GameObject.Find("Поручни люка"));
            Assert.True(GameObject.Find("Вид на люк"));
            Assert.False(GameObject.Find("Оттолкнуться"));
            Assert.That(view.Excursion.Distance(view.SuitWorld),Is.InRange(.9,4.0));
            Assert.False(view.WorkOutside(FieldTask.Sample));
            Assert.True(view.UseMeter(ModuleKind.VacuumGauge));
            yield return CrewWait(16);
            var state=view.Excursion;
            var payload=view.SuitRecorder.data.Single();
            Assert.AreEqual(SiteMode.Flight,payload.mode);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;
            Assert.True(view.Excursion.Floating);
            Assert.Less(math.distance(state.boots,view.Excursion.boots),.0001);
            Assert.Less(math.distance(state.velocity,view.Excursion.velocity),1e-6);
            Assert.True(view.Excursion.Recall());
            for(int k=0;k<90 && !view.Excursion.AtHatch;k++)yield return CrewWait(1);
            Assert.True(view.Excursion.AtHatch);
            yield return InsideAgain();
            Assert.True(Ship.CanDrift);
            Assert.Zero(view.Research.Points);
            Assert.AreEqual(1,view.SuitRecorder.stowed);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            Assert.AreEqual(payload.id,view.SuitRecorder.data.Single().id);
            Assert.True(Ship.CanDrift);
            view.EndTrial();
        }

        [UnityTest,Timeout(240000)] public IEnumerator LandedPilotPlantsAFlagAndRecoversOneSample()
        {
            view.ReviewArchive(new ResearchArchive());
            yield return StartReturn(240);
            yield return Seek(2135);
            yield return OpenAirlock();
            Assert.True(view.Excursion.CanWalk);
            Assert.True(view.Excursion.lamp);
            Assert.True(view.WorkOutside(FieldTask.Flag,"Плато Чипа"));
            yield return CrewWait(11);
            var suit=GameObject.Find("Чип • выход").transform;
            var grip=GameObject.Find("Вымпел • Венец").transform;
            var polePosition=grip.position-suit.position;
            var plantedScale=grip.localScale;
            yield return CrewWait(3);
            var marker=GameObject.Find("Вымпел • Венец").transform;
            Assert.Less(Vector3.Distance(polePosition,marker.position-suit.position),.02f,"Pole slipped at handoff");
            Assert.Less(Vector3.Distance(plantedScale,marker.localScale),.001f);
            Assert.AreEqual("Плато Чипа",view.NearestFlag.Title);
            Assert.True(view.WorkOutside(FieldTask.Sample));
            yield return CrewWait(6);
            string save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));
            yield return null;
            Assert.AreEqual(FieldTask.Sample,view.Excursion.task);
            yield return CrewWait(10);
            Assert.AreEqual(SiteMode.Ground,view.SuitRecorder.data.Single().mode);
            Assert.Zero(view.Research.Points);
            yield return InsideAgain();
            Assert.True(view.Research.Points>0);
            var award=view.Research.Points;
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return CrewWait(2);
            Assert.AreEqual(award,view.Research.Points);
            Assert.True(view.Research.Notebook.At(0).Flag.Placed);
            view.EndTrial();
        }

        [UnityTest,Timeout(240000)] public IEnumerator SplashdownKeepsVisorAboveWaterAndReturnsSample()
        {
            view.ReviewArchive(new ResearchArchive());
            yield return StartReturn(960);
            yield return Seek(2865);
            yield return OpenAirlock();
            Assert.AreEqual(SuitMode.Swim,view.Excursion.mode);
            Assert.True(GameObject.Find("Плыть быстрее"));
            Assert.True(GameObject.Find("Вид на трап"));
            Assert.False(GameObject.Find("Бег") || GameObject.Find("Прыжок"));
            Assert.False(view.WorkOutside(FieldTask.Flag,"В море"));
            Assert.Greater(view.SuitSite.Air.Altitude,0);
            Assert.True(view.WorkOutside(FieldTask.Sample));
            var person=GameObject.Find("Чип • выход").transform;
            var head=person.GetComponentsInChildren<Transform>().First(t=>t.name=="Head");
            int active=0;
            for(int i=0;i<16;i++)
            {
                yield return CrewWait(1);
                var above=math.length(view.Excursion.boots)-view.SuitWorld.Radius+
                    Vector3.Dot(head.position-person.position,person.up);
                Assert.Greater(above,.135,"Visor dipped during water sampling at step "+i);
                if(view.SuitAnimation=="Service")active++;
            }
            Assert.Greater(active,10);
            Assert.AreEqual(SiteMode.Water,view.SuitRecorder.data.Single().mode);
            yield return InsideAgain();
            Assert.True(view.Research.Points>0);
            Assert.True(Ship.Recovery.Water);
            view.EndTrial();
        }
    }
}
#endif

#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using KeyCodeEVA=UnityEngine.InputSystem.Key;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator StepsOutside(int count,decimal seconds=.29m)
        {
            for(int i=0;i<count;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+seconds));
                yield return null;
            }
        }

        [UnityTest,Timeout(120000)] public IEnumerator PadWalkResumesAndSpaceCannotIgnite()
        {
            yield return BoardSpectrum();
            var ship=view.ContactFlight;
            Assert.True(ship.Vehicle.Crewed);
            Tap("Выйти из кабины");
            Assert.True(view.Outside);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
            yield return null;yield return null;
            var pilot=GameObject.Find("Чип • выход");
            var rig=pilot.GetComponentInChildren<SkinnedMeshRenderer>();
            var texture=rig.sharedMaterial;
            Assert.False(GameObject.Find("Портрет пилота"));
            Assert.False(view.UseAction(1));
            view.AutoLaunch();
            Assert.AreEqual(0,view.Clock.Rate);
            yield return StepsOutside(11);
            Assert.AreEqual(SuitMode.Descend,view.Excursion.mode);
            var trap=GameObject.Find("Штурмтрап");
            Assert.True(trap);
            var midway=view.CaptureFlight();
            var before=view.Excursion.boots;
            Assert.True(view.RestoreFlight(midway));
            yield return null;yield return null;
            Assert.True(view.Outside);
            Assert.False(pilot || texture || trap);
            Assert.Less(math.distance(before,view.Excursion.boots),.0001);
            ship=view.ContactFlight;
            for(int i=0;i<130 && !view.Excursion.CanWalk;i++)yield return StepsOutside(1);
            Assert.AreEqual(SuitMode.Walk,view.Excursion.mode);
            Assert.True(GameObject.Find("Штурмтрап"));
            void VisibleAboveApron()
            {
                var env=view.SuitWorld;
                var floor=(ISectionFloor)env.Ground;
                var camera=view.Snapshot["elyria"].FixedFrame.FromUniverse(view.Eye.Global);
                var boots=view.Excursion.boots+env.Up*.04;
                for(int sample=1;sample<=60;sample++)
                {
                    var p=math.lerp(boots,camera,sample/60.0);
                    var height=floor.SupportHeight(math.normalize(p),double.NegativeInfinity);
                    Assert.Greater(math.length(p)-env.Radius-height,0,"Apron occludes the suit at "+sample);
                }
            }
            VisibleAboveApron();
            view.SetPilotView(145,9,2.85);
            yield return null;yield return null;
            VisibleAboveApron();
            view.SetPilotView(94,4,2.4);
            yield return null;yield return null;
            Assert.False(GameObject.Find("Старт"));
            var old=view.Excursion.boots;
            var shot=view.CaptureFlight();
            double e=view.Excursion.energy;
            view.Excursion.energy=-5;
            var corrupt=view.CaptureFlight();
            view.Excursion.energy=e;
            Assert.False(view.RestoreFlight(corrupt));
            Assert.AreSame(ship,view.ContactFlight);
            view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(11000,15000,6000));
            view.Clock.SetRate(1000000);
            yield return null;
            Assert.LessOrEqual(view.Clock.Rate,1);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
            yield return null;
            Assert.Less(math.distance(old,view.Excursion.boots),.001);
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keys,new KeyboardState(KeyCodeEVA.Space));
                yield return null;yield return null;
                Assert.AreEqual(SuitMode.Jump,view.Excursion.mode);
                InputSystem.QueueStateEvent(keys,new KeyboardState(KeyCodeEVA.A,KeyCodeEVA.LeftShift));
                yield return StepsOutside(14,.14m);
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return StepsOutside(3);
                Assert.That(math.distance(old,view.Excursion.boots),Is.GreaterThan(.4));
                Assert.Zero(ship.StageIndex);
                Assert.False(ship.Motor.Released || ship.Orders.Ignition);
            }
            finally{InputSystem.RemoveDevice(keys);}
            Assert.True(view.RestoreFlight(shot));
            yield return null;yield return null;
            Assert.IsTrue(view.Excursion.CanBoard(view.SuitWorld));
            Tap("В кабину");
            for(int i=0;i<150 && view.Outside;i++)yield return StepsOutside(1);
            yield return null;yield return null;
            Assert.False(view.Outside || view.HatchOpen);
            Assert.False(GameObject.Find("Чип • выход") || GameObject.Find("Штурмтрап"));
            Assert.True(GameObject.Find("Портрет пилота"));
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            Assert.False(view.Outside);
        }

        [UnityTest] public IEnumerator UncrewedFlightDoesNotOfferSpacewalk()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Меридиан");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            Assert.True(view.LaunchLab);
            Assert.False(view.ContactFlight.Vehicle.Crewed);
            Assert.False(view.LeaveCabin());
            Assert.False(GameObject.Find("Выйти из кабины"));
            Assert.False(view.Outside);
        }
    }
}
#endif

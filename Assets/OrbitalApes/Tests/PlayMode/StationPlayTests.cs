#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest,Timeout(240000)]
        public IEnumerator FourLaunchesTwoSatellitesOneClock()=>CrewVisit(SwitchOrbiters());

        IEnumerator LaunchStation(bool second)
        {
            Tap("Цех");view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;Tap("Маяк");yield return null;
            Tap("На стартовую А");yield return null;
            Tap(second?"Оставить на орбите":"Заменить полёт");
            view.Clock.SetRate(0);
            yield return null;yield return null;
            Assert.AreEqual(second?"Маяк-02":"Маяк-01",view.Career.Current.name);
            if(second)
            {
                Assert.AreEqual(1,view.Career.InReserve);
                Assert.AreEqual(3,view.Career.Berthed(3).Launch);
                view.ReturnToPort();yield return null;
                Tap("Бюджет");yield return null;Tap("Полёты");yield return null;
                Tap("Рейс 3");yield return null;
                Assert.False(Object.FindObjectsByType<Button>().Any(b=>b.name=="Подключиться" && b.IsInteractable()));
                Tap("Готово");yield return null;Tap("К аппарату");yield return null;
            }
            var p=view.ContactFlight;
            Assert.IsFalse(OrbitBerth.Safe(p));
            Tap("Быстрый замер");yield return null;
            yield return CruiseTo(()=>view.Payload.Sent==2,90);
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return CruiseTo(()=>p.CanDrift,630);
            yield return null;
            Tap(Object.FindObjectsByType<Button>().Single(b=>b.name.EndsWith("    J")).name);
            yield return CrewTime(48);
            Assert.True(p.IsSatellite && OrbitBerth.Safe(p));
            Tap("Быстрый замер");yield return null;
            Assert.True(view.Payload.Records.Last().pending);
            Assert.True(view.CheckpointProgram());
        }

        IEnumerator SwitchOrbiters()
        {
            yield return IndependentSounding();
            var c=view.Career;
            Tap("Готово");yield return null;
            yield return LaunchStation(false);
            string a=view.Payload.FlightId;
            double battery=view.Payload.Bus.Charge;
            view.ReturnToPort();yield return null;
            yield return LaunchStation(true);
            string b=view.Payload.FlightId;
            Assert.AreNotEqual(a,b);
            var time=view.Snapshot.Instant;
            var berth=c.Berthed(3);
            Assert.True(berth.Orbit(view.Catalogue).TryAt(time,out var predicted));
            var funds=c.Balance;
            int findings=view.Research.Items.Count;
            view.ReturnToPort();yield return null;
            Tap("Бюджет");yield return null;Tap("Полёты");yield return null;
            Tap("Рейс 3");yield return null;Tap("Подключиться");
            yield return null;yield return null;
            Assert.False(view.AtCenter);
            Assert.AreEqual(a,view.Payload.FlightId);
            Assert.AreEqual(3,c.Current.launch);
            Assert.AreEqual(time,view.Snapshot.Instant);
            Assert.Less(math.distance(view.ContactFlight.Working.Position,predicted.Position),.001);
            Assert.Less(math.distance(view.ContactFlight.Working.Velocity,predicted.Velocity),1e-5);
            Assert.AreEqual(battery,view.Payload.Bus.Charge,.001);
            Assert.True(view.Payload.Records.Last().pending);
            Assert.AreEqual(findings,view.Research.Items.Count);
            Assert.AreEqual(funds,c.Balance);
            var copy=SpaceProgram.Open(view.ReviewProgramRoot,1,view.Catalogue.Revision);
            Assert.True(copy.OwnsFlight(berth.Ticket));
            Assert.True(view.RestoreFlight(copy.Probe));
            Assert.False(view.RestoreFlight(copy.Berthed(4).Ship));
            Assert.AreEqual(a,view.Payload.FlightId);
            yield return null;
            view.ReturnToPort();yield return null;
            Tap("Бюджет");yield return null;Tap("Полёты");yield return null;
            Tap("Рейс 4");yield return null;Tap("Подключиться");
            yield return null;yield return null;
            Assert.AreEqual(4,c.Current.launch);
            Assert.AreEqual(4,c.Launches);
            Assert.AreEqual(b,view.Payload.FlightId);
            Assert.False(c.Berthed(3).Matches(view.ContactFlight));
            Assert.AreEqual(1,c.InReserve);
            Assert.AreEqual(funds,c.Balance);
        }
    }
}
#endif

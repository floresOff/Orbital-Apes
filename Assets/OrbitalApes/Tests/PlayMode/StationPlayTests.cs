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

        [UnityTest,Timeout(190000)]
        public IEnumerator SelectedOrbitTimePausesATrueFlight()=>CrewVisit(SingleRevolution());

        IEnumerator SingleRevolution()
        {
            yield return IndependentSounding();
            var c=view.Career;
            Tap("Готово");yield return null;
            yield return LaunchStation(false);
            var arc=view.ContactFlight.CurrentOrbit;
            var expected=SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+(decimal)arc.Period);
            Tap("Бортжурнал");yield return null;
            Assert.NotNull(GameObject.Find("Путь за виток"));
            long funds=c.Balance;
            Assert.False(c.Achieved("lap"));
            Tap("Полный виток");yield return null;
            Assert.AreEqual(arc.Epoch,view.Snapshot.Instant);
            Assert.AreEqual(funds,c.Balance);
            Tap("До отметки");yield return null;
            int timeout=550;
            while(!view.Clock.Paused && timeout-->0)yield return null;
            Assert.AreEqual(expected,view.Snapshot.Instant);
            Assert.True(view.Clock.Paused);
            Assert.True(view.ContactFlight.IsSatellite);
            Assert.Less(math.distance(view.ContactFlight.Working.Position,arc.Initial.Position),.001);
            Assert.Less(math.distance(view.ContactFlight.Working.Velocity,arc.Initial.Velocity),1e-5);
            Assert.True(c.Achieved("lap"));
            Assert.GreaterOrEqual(c.Balance,funds+5200);
            Tap("Бортжурнал");yield return null;
            Tap("Полный виток");yield return null;
            Tap("До отметки");yield return null;
            view.Clock.SetRate(0);
            yield return null;
            var stopped=view.Snapshot.Instant;
            yield return null;yield return null;
            Assert.AreEqual(stopped,view.Snapshot.Instant);
            Assert.AreEqual(1,view.Clock.ResumeRate);
        }

        [UnityTest,Timeout(245000)]
        public IEnumerator FreeSurveyDoesNotRequireSelectedSites()=>CrewVisit(RadioFromOrbit());

        IEnumerator RadioFromOrbit()
        {
            yield return IndependentSounding();
            var c=view.Career;
            Tap("Готово");yield return null;
            yield return LaunchStation(false);
            var lab=view.Payload;
            var arc=view.ContactFlight.CurrentOrbit;
            var end=SimulationInstant.FromSeconds(arc.Epoch.Total+(decimal)arc.Period);
            const ModuleKind g=ModuleKind.Gravimeter;
            var before=c.Fund.Coverage("elyria",g);
            Tap("Бортжурнал");yield return null;
            Tap("Съёмка");yield return null;
            Assert.IsFalse(lab.Mapping(g));
            Tap("Сканировать");yield return null;
            if(!lab.Relay){Tap("Автосвязь   выкл");yield return null;}
            Assert.True(view.Clock.Paused && lab.Mapping(g) && lab.Relay);
            Tap("Один виток");yield return null;
            Assert.AreEqual(100,view.Clock.Rate);
            int timeout=2300;
            while(!view.Clock.Paused && timeout-->0)yield return null;
            Assert.AreEqual(end,view.Snapshot.Instant);
            Assert.AreEqual(1,view.Clock.ResumeRate);
            Assert.True(c.Achieved("lap"));
            int received=c.Fund.Coverage("elyria",g)-before;
            Assert.Greater(received,2);
            var body=view.Catalogue[view.Catalogue.Index("elyria")];
            var samples=lab.Records.Where(i=>i.data.kind==g).ToList();
            Assert.Greater(samples.Count,30);
            foreach(var p in samples)
            {
                double d=body.Radius+p.data.altitude;
                Assert.AreEqual(body.Mu/(d*d),p.data.value,1e-5);
            }
            Tap("Остановить съёмку");yield return null;
            var money=c.Balance;
            Tap("Связь с Венцом");yield return null;
            Assert.NotNull(GameObject.Find("Сеанс Венца"));
            Tap("X");yield return null;
            Assert.AreEqual(money,c.Balance);
            Assert.AreEqual(received,c.Fund.Coverage("elyria",g)-before);
            Assert.AreEqual(end,view.Snapshot.Instant);
            Assert.False(lab.Mapping(g));
            Assert.True(view.CheckpointProgram());
            var copy=SpaceProgram.Open(view.ReviewProgramRoot,1,view.Catalogue.Revision);
            Assert.True(copy.Ready,copy.Error);
            Assert.AreEqual(received+before,copy.Fund.Coverage("elyria",g));
            Assert.AreEqual(money,copy.Balance);
            Assert.True(view.RestoreFlight(copy.Probe));
            Assert.AreEqual(lab.FlightId,view.Payload.FlightId);
            Assert.AreEqual(lab.Sent,view.Payload.Sent);
            Assert.AreEqual(lab.Records.Count(x=>x.pending),view.Payload.Records.Count(x=>x.pending));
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

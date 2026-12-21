#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using S=OrbitalApes.Celestial.Specialty;
using K=OrbitalApes.Celestial.ModuleKind;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator CrewVisit(IEnumerator scenario)
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-crew-run-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                yield return scenario;
                Assert.True(view.CheckpointProgram());
                var career=view.Career;
                var copy=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.True(copy.Ready,copy.Error);
                Assert.AreEqual(career.Balance,copy.Balance);
                Assert.AreEqual(career.Current.pilot,copy.Current.pilot);
                Assert.AreEqual(career.Current.work,copy.Current.work);
                Assert.AreEqual(career.Assigned.Skills,copy.Assigned.Skills);
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }

        IEnumerator CrewTime(int count)
        {
            for(int i=0;i<count;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+.19m));
                yield return null;
            }
        }

        IEnumerator BoardHopper()
        {
            Tap("Собрать аппарат");view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Прыжок");yield return null;
            Tap("На стартовую А");yield return null;
            view.Clock.SetRate(0);
            yield return null;yield return null;
            Assert.True(view.LaunchLab);
            Tap("Связь с пилотом");yield return null;
        }

        IEnumerator StepOutside()
        {
            Assert.True(view.LeaveCabin());
            view.Clock.SetRate(0);view.Clock.Seek(view.Snapshot.Instant);
            for(int k=0;k<110 && !view.Excursion.HandsFree;k++)yield return CrewTime(1);
            Assert.True(view.Excursion.OnDeck && view.Excursion.HandsFree);
            yield return null;
        }

        void TapByPrefix(string prefix)=>Tap(Object.FindObjectsByType<Button>().Single(
            b=>b.isActiveAndEnabled && b.IsInteractable() && b.name.StartsWith(prefix,System.StringComparison.Ordinal)).name);

        [UnityTest,Timeout(180000)]
        public IEnumerator PilotDelegatesTheFirstHopAndEarnsFieldCredentials()=>CrewVisit(PilotLesson());

        IEnumerator PilotLesson()
        {
            yield return CreateSeed();
            var c=view.Career;
            yield return BoardHopper();
            Assert.AreEqual(S.Pilot,view.FlightSkills);
            Assert.False(view.Delegate(S.Engineer));
            Tap("Возврат с 150 м");yield return null;
            Assert.True(view.Duties.Active(S.Pilot));
            Assert.True(view.CheckpointProgram());
            Assert.True(view.RestoreFlight(c.Probe));
            yield return null;
            Assert.True(view.Duties.Active(S.Pilot));
            Assert.AreEqual(S.None,c.Current.work);
            Assert.False(view.ContactFlight.Motor.Released);
            view.AutoLaunch();view.Clock.SetRate(0);
            yield return CrewTime(38);
            var ship=view.ContactFlight;
            Assert.True(ship.Recovery.Detached);
            Assert.False(view.Duties.Active(S.Pilot));
            Assert.AreEqual(S.Pilot,c.Current.work);
            Assert.False(view.Delegate(S.Pilot));
            for(int i=0;i<580 && !ship.Wrecked && !ship.Recovery.Success;i++)yield return CrewTime(1);
            yield return null;
            Assert.True(ship.Recovery.Success);
            Assert.AreEqual(1,c.Assigned.Returns);
            Assert.AreEqual(33223,c.Balance);
            view.ReturnToPort();yield return null;
            Tap("Отряд Венца");yield return null;
            Tap("Журнал");yield return null;
            Tap("Личное дело");yield return null;
            Tap("Подготовка");yield return null;
            Tap("Курс Геолог");yield return null;
            Tap("Лётная школа");yield return null;
            TapByPrefix("Модернизировать");yield return null;
            TapByPrefix("Вложить ");yield return null;
            Tap("Отряд и подготовка");yield return null;
            foreach(string role in new[]{"Геолог","Учёный"})
            {
                Tap("Подготовка");yield return null;
                Tap("Курс "+role);yield return null;
                TapByPrefix("Пройти курс");yield return null;
                TapByPrefix("Подтвердить ");yield return null;
            }
            Assert.AreEqual(S.Pilot|S.Geologist|S.Scientist,c.Assigned.Skills);
            Assert.AreEqual(S.Pilot,c.Current.skills);
            Assert.AreEqual(26623,c.Balance);
        }

        [UnityTest] public IEnumerator BiologistHiredThroughTheRosterResumesAPairedReading()=>CrewVisit(Habitat());
        IEnumerator Habitat()
        {
            yield return CreateSeed();
            var c=view.Career;
            Tap("Отряд Венца");yield return null;
            Tap("Набор");yield return null;
            var hire=c.Crew.Candidate(4);
            Tap(hire.Name);yield return null;
            TapByPrefix("Нанять ");yield return null;
            TapByPrefix("Подтвердить ");yield return null;
            Assert.AreEqual(1,c.Assigned.Id);
            Tap("Назначить на C1");yield return null;
            Tap("Готово");yield return null;
            yield return BoardHopper();
            Assert.AreEqual(hire.Id,c.Current.pilot);
            Assert.AreEqual(S.Biologist,view.FlightSkills);
            Assert.False(view.Delegate(S.Pilot));
            Assert.True(c.Assign(1));
            Assert.AreEqual(S.Biologist,view.FlightSkills);
            yield return StepOutside();
            Assert.True(view.SuitWorld.Walkway.Enabled && view.SuitRecorder.bridge);
            Assert.AreEqual(SiteMode.Stand,view.SuitSite.Mode);
            Assert.True(GameObject.Find("Crew • Apron"));
            Assert.False(view.WorkOutside(FieldTask.Strata));
            Tap("Температура и давление");yield return CrewTime(4);
            Assert.AreEqual(FieldTask.Habitat,view.Excursion.task);
            Assert.True(GameObject.Find("Crew • Reader").GetComponent<Renderer>().enabled);
            var energy=view.Excursion.energy;
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            Assert.AreEqual(energy,view.Excursion.energy,.0001);
            Assert.True(view.SuitWorld.Walkway.Enabled);
            Assert.That(view.SuitWorld.Walkway.Gap(view.Excursion.boots),Is.EqualTo(0).Within(.0001));
            yield return CrewTime(17);
            var bag=view.SuitRecorder;
            Assert.AreEqual(2,bag.data.Count);
            Assert.False(GameObject.Find("Crew • Reader").GetComponent<Renderer>().enabled);
            Assert.AreEqual(bag.data[0].Instant,bag.data[1].Instant);
            Assert.AreEqual(K.Barometer,bag.data[0].kind);
            Assert.AreEqual(K.Thermometer,bag.data[1].kind);
            Assert.True(bag.data[0].value>50000 && bag.data[1].value>200);
            Assert.AreEqual(S.Biologist,c.Current.work);
            Assert.Zero(c.Crew.Member(hire.Id).Sorties,"An EVA on the pad isn't a launch");
            Assert.True(view.WorkOutside(FieldTask.Link));
            yield return CrewTime(48);
            Assert.True(bag.data.All(r=>view.Research.Lookup(r.id)!=null));
            Assert.True(bag.data.All(r=>!view.Research.Lookup(r.id).Studied));
        }

        [UnityTest] public IEnumerator SafeCrewGroupSurvivesOnlyUnchangedBindingsAndFiresAtAltitude()=>CrewVisit(ObserveAtHeight());
        IEnumerator ObserveAtHeight()
        {
            yield return CreateSeed();
            var c=view.Career;
            Assert.True(c.Recruit(7) && c.Assign(7));
            yield return AirLab();
            Assert.AreEqual(S.Commander,view.FlightSkills);
            int meter=view.Payload.Bus.First(K.Densimeter).id;
            var slot=new ActionSlot{number=view.Duties.slot,title="Утро",orders={
                new ActionOrder{code=Op.Reading,targets=new[]{meter}},
                new ActionOrder{code=Op.Send}}};
            Assert.True(view.BindInFlight(slot));
            Tap("Связь с пилотом");yield return null;
            Tap("Выше");yield return null;
            Assert.AreEqual(100,view.Duties.Threshold);
            Tap("Команда по высоте");yield return null;
            Assert.True(view.Duties.Active(S.Commander));
            slot.orders.Add(new ActionOrder{code=Op.Stage});
            Assert.True(view.BindInFlight(slot));
            Assert.False(view.Duties.Active(S.Commander));
            Assert.False(view.Delegate(S.Commander));
            slot.orders.RemoveAt(2);
            Assert.True(view.BindInFlight(slot));
            Assert.True(view.Delegate(S.Commander));
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            Assert.True(view.Duties.Active(S.Commander));
            Assert.IsEmpty(view.Payload.Records);
            view.AutoLaunch();view.Clock.SetRate(0);
            yield return CrewTime(21);
            Assert.IsEmpty(view.Payload.Records);
            yield return CrewTime(15);
            var packet=view.Payload.Records.Single();
            Assert.False(view.Duties.Active(S.Commander));
            Assert.That(packet.data.altitude,Is.InRange(110d,150d));
            Assert.True(packet.pending || packet.sent);
            Assert.AreEqual(S.Commander,c.Current.work);
            Assert.False(view.ContactFlight.Recovery.Detached);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            yield return CrewTime(20);
            Assert.AreEqual(1,view.Payload.Records.Count);
        }

        [UnityTest,Timeout(180000)]
        public IEnumerator SeaSurveyReturnsTheBottleEvenAfterSendingData()=>CrewVisit(SeaSurvey());

        IEnumerator SeaSurvey()
        {
            yield return CreateSeed();
            var c=view.Career;
            Assert.True(c.Recruit(5) && c.Assign(5));
            yield return FirstLift();
            Assert.AreEqual(S.Geologist,view.FlightSkills);
            view.TriggerStage(true);yield return null;
            var ship=view.ContactFlight;
            for(int i=0;i<580 && !ship.Wrecked && !ship.Recovery.Success;i++)yield return CrewTime(1);
            Assert.True(ship.Recovery.Success && ship.Recovery.Water);
            yield return StepOutside();
            Assert.AreEqual(SuitMode.Swim,view.Excursion.mode);
            Assert.False(view.WorkOutside(FieldTask.Habitat));
            Tap("Проба и гравитация");yield return CrewTime(18);
            var pack=view.SuitRecorder;
            Assert.AreEqual(S.Geologist,c.Current.work);
            Assert.AreEqual(2,pack.data.Count);
            var water=pack.data[0];
            var field=pack.data[1];
            Assert.AreEqual(K.Sampler,water.kind);
            Assert.AreEqual(SiteMode.Water,water.mode);
            Assert.AreEqual(K.Gravimeter,field.kind);
            Assert.True(view.WorkOutside(FieldTask.Link));
            for(int k=0;k<110 && view.Research.Lookup(field.id)==null;k++)yield return CrewTime(1);
            Assert.False(view.Research.Lookup(water.id).Returned);
            Assert.AreEqual(4,view.Research.Lookup(water.id).ReceivedPoints);
            Assert.NotNull(view.Research.Lookup(field.id));
            Assert.True(view.Excursion.CanBoard(view.SuitWorld));
            view.PilotPrimary();
            for(int k=0;k<110 && view.Outside;k++)yield return CrewTime(1);
            Assert.True(view.Research.Lookup(water.id).Returned);
            Assert.AreEqual(16,view.Research.Lookup(water.id).ReceivedPoints);
            Assert.IsEmpty(pack.data);
            Assert.AreEqual(1,c.Assigned.Outside);
        }

        IEnumerator BoardSpectrumAs(int id)
        {
            yield return ResumeSix(view.ReviewProgramRoot);
            Assert.True(view.Career.Recruit(id) && view.Career.Assign(id));
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;
            view.Clock.SetRate(0);
            yield return null;yield return null;
            Tap("Связь с пилотом");yield return null;
        }

        [UnityTest] public IEnumerator EngineerMovesOnlyUnsavedReadingsIntoRealCabinSlots()=>CrewVisit(Guard());
        IEnumerator Guard()
        {
            yield return BoardSpectrumAs(3);
            var lab=view.Payload;
            lab.PreferRecorder=true;
            Assert.True(lab.Capture(K.Barometer));
            Assert.AreEqual(1,lab.Exposed);
            var packet=lab.Records.Single();
            string id=packet.data.id;
            Assert.AreEqual(K.Recorder,lab.Bus.Find(packet.carrier).kind);
            Tap("Страховка записей");yield return null;yield return null;
            Assert.Zero(lab.Exposed);
            Assert.AreEqual(K.Cabin,lab.Bus.Find(packet.carrier).kind);
            Assert.AreEqual(id,packet.data.id);
            Assert.AreEqual(S.Engineer,view.Career.Current.work);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            Assert.True(view.Duties.Active(S.Engineer));
            Assert.True(view.Payload.Capture(K.Gravimeter));
            Assert.AreEqual(1,view.Payload.Exposed);
            yield return null;yield return null;
            Assert.Zero(view.Payload.Exposed);
            Assert.AreEqual(2,view.Payload.Records.Count);
            Assert.Zero(view.Research.Points);
        }

        [UnityTest] public IEnumerator ScientistReadsOwnDownlinkWithoutSpendingOrProvingAHypothesis()=>CrewVisit(StudyOnBoard());
        IEnumerator StudyOnBoard()
        {
            yield return BoardSpectrumAs(4);
            var c=view.Career;
            Tap("Разбирать телеметрию");yield return null;
            var lab=view.Payload;
            Assert.True(lab.Capture(K.Densimeter));
            var record=lab.Records.Single();
            yield return null;
            Assert.Zero(view.Research.Items.Count);
            Assert.AreEqual(S.None,c.Current.work);
            Assert.True(lab.Queue(record,true));
            for(int i=0;i<70 && !record.sent;i++)yield return CrewTime(1);
            Assert.True(record.sent);
            yield return null;
            Assert.True(view.Research.Lookup(record.data.id).Studied);
            Assert.False(c.Built(GroundService.Science));
            Assert.AreEqual(S.Scientist,c.Current.work);
            Assert.False(view.Research.Graph.Programs.Any(t=>t.Resolved));
            var credit=c.Balance;
            Assert.True(view.RestoreFlight(view.CaptureFlight()));yield return null;
            yield return CrewTime(3);
            Assert.AreEqual(credit,c.Balance);
        }
    }
}
#endif

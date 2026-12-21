#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [TestCase(false,8,2076)]
        [TestCase(true,16,4360)]
        public void ScienceExamplesUseStockPartsAndRebindableGroups(bool station,int count,int cost)
        {
            var drawing=AurelisView.ScoutVehicle(station).Drawing;
            var saved=VehicleDrawing.Decode(drawing.Encode());
            var plan=VehiclePlan.Prepare(saved);
            var invoice=new LaunchQuote(saved);
            Assert.AreEqual(cost,invoice.Total);
            Assert.AreEqual(count,invoice.Parts);
            Assert.IsFalse(plan.Crewed);
            Assert.IsTrue(plan.Stages.Last().Passive);
            Assert.AreEqual(station?3:2,plan.Stages.Count);
            var deck=plan.NewActions();
            Assert.AreEqual(station?2:1,deck.slots.Count);
            var pair=deck.At(1);
            Assert.AreEqual(ActionCode.Send,pair.orders.Last().code);
            CollectionAssert.AreEqual(new[]{K.Densimeter,K.Barometer},pair.orders[0].targets.Select(id=>saved.Find(id).kind));
            if(station)Assert.AreEqual(K.Gravimeter,saved.Find(deck.At(2).orders[0].targets.Single()).kind);
            var w=new VehicleWorkshop(saved,saved.parts[0].id);
            pair.orders.Clear();
            w.SetAction(pair);
            Assert.AreEqual(0,w.Drawing.actions.At(1).orders.Count);
            Assert.AreEqual(2,plan.NewActions().At(1).orders.Count);
        }

        [UnityTest,Timeout(150000)]
        public IEnumerator OptionalStartUsesOnlyUnlockedHardware()=>CrewVisit(TryJump());

        [UnityTest]
        public IEnumerator GrantChoiceChangesCashOnly()=>CrewVisit(ChooseGrant());

        IEnumerator ChooseGrant()
        {
            view.MainMenu();yield return null;
            Tap("Новая программа");yield return null;
            Tap("Мои программы");yield return null;
            Tap("Программа 1");yield return null;
            Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Лайт";
            Tap("Грант 50000");yield return null;
            Tap("Грант 12000");yield return null;
            TapByPrefix("Открыть с ");yield return null;
            var c=view.Career;
            Assert.AreEqual("Лайт",c.Name);
            Assert.AreEqual(12000,c.Balance);
            Assert.AreEqual(4,c.Technology.Available);
            Tap("Мои разработки");yield return null;
            Assert.True(GameObject.Find("Дерево технологий"));
        }

        IEnumerator TryJump()
        {
            yield return CreateSeed();
            var c=view.Career;
            Tap("Собрать аппарат");view.CompleteTransition();yield return null;
            Assert.IsEmpty(view.Workbench.Drawing.parts);
            Tap("Образцы и сохранения");yield return null;
            Tap("Экспедиции");yield return null;
            Tap("Носитель");yield return null;
            Assert.IsFalse(view.RollOut());
            yield return null;
            Assert.True(GameObject.Find("Дерево технологий"));
            Assert.AreEqual(SpaceProgram.Seed,c.Balance);
            Assert.AreEqual(0,c.Launches);
            Tap("X");yield return null;
            Tap("Undo2");yield return null;
            Assert.IsEmpty(view.Workbench.Drawing.parts);
            Tap("Пример «Прыжок»");yield return null;
            Assert.AreEqual(4,view.Workbench.Drawing.parts.Count);
            Tap("На стартовую А");view.Clock.SetRate(0);yield return null;
            Tap("Подсказки полёта");yield return null;
            Assert.False(GameObject.Find("Поручение пилоту"));
            Tap("Подсказки полёта");yield return null;
            Tap("Поручение пилоту");yield return null;
            Assert.True(view.Duties.Active(Specialty.Pilot));
            Tap("Поручение пилоту");yield return null;
            Assert.False(view.Duties.Active(Specialty.Pilot));
            Tap("Поручение пилоту");yield return null;
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return CrewTime(43);
            Assert.AreEqual(Specialty.Pilot,c.Current.work);
            Assert.True(view.ContactFlight.Recovery.Detached);
            Assert.False(GameObject.Find("Поручение пилоту"));
            Assert.AreEqual(10,c.Technology.Available);
        }

        // Seek only through the active integrator's admitted frame interval.
        IEnumerator CruiseTo(System.Func<bool> done,int frames)
        {
            while(!done() && frames-->0)
            {
                var sim=view.ContactFlight;
                decimal step=math.min(10,math.max(1,sim.LaunchLimit))*.19m;
                view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+step));
                yield return null;
            }
            Assert.True(done(),$"t={view.ContactFlight.Elapsed:F2}, {view.ContactFlight.Motor.Phase}");
        }

        [UnityTest,Timeout(180000)]
        public IEnumerator VoluntarySoundingFundsResearchAndUnlocksOrbitWithoutJobs()=>CrewVisit(IndependentSounding());

        IEnumerator IndependentSounding()
        {
            yield return CreateSeed();
            yield return FirstLift();
            var agency=view.Career;
            Assert.IsFalse(agency.Technology.Known(K.MotorL));
            view.ReturnToPort();yield return null;
            Tap("Цех");view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;Tap("Стриж");yield return null;
            Assert.IsNull(agency.Technology.Missing(new LaunchQuote(view.Workbench.Drawing)));
            Tap("На стартовую А");yield return null;
            Tap("Заменить полёт");view.Clock.SetRate(0);yield return null;
            yield return null;
            Assert.AreEqual(0,agency.Current.pilot);
            long start=agency.Balance;
            var probe=view.ContactFlight;
            var lab=view.Payload;
            Tap("Быстрый замер");yield return null;
            Assert.AreEqual(2,lab.Records.Count);
            Assert.AreEqual(0,lab.Sent);
            Assert.AreEqual(start,agency.Balance);
            yield return CruiseTo(()=>lab.Sent==2,90);
            Tap("Автостарт");view.Clock.SetRate(0);
            yield return CruiseTo(()=>math.length(probe.Working.Position)-math.length(probe.Stand)>5100,220);
            Tap("Быстрый замер");yield return null;
            yield return CruiseTo(()=>lab.Sent==4,90);
            Assert.True(probe.Loads.Dynamic>=8000);
            yield return CruiseTo(()=>probe.Loads.Dynamic<3500,350);
            Tap(Object.FindObjectsByType<Button>().Single(b=>b.name.EndsWith("    J")).name);
            yield return CrewTime(42);
            Assert.IsFalse(probe.Wrecked);
            Assert.Zero(lab.Lost);
            Assert.IsTrue(agency.Current.Has(FlightFeat.High|FlightFeat.Separation));
            Assert.IsFalse(agency.Current.Has(FlightFeat.Probe));
            Assert.IsNull(agency.Technology.Missing(new LaunchQuote(AurelisView.ExampleVehicle().Drawing)));
            Assert.False(agency.Technology.Known(K.ImpactProbe));
            Assert.False(agency.Technology.Known(K.PowerBank));
            Assert.False(agency.Technology.Known(K.Dish));
            Assert.Greater(agency.Balance,start);
            view.ReturnToPort();yield return null;
            Tap("Бюджет");yield return null;
            Tap("Наука");yield return null;
            for(int i=0;i<4;i++){Tap("Изучить показания");yield return null;}
            Assert.AreEqual(4,view.Research.Items.Count(p=>p.Studied));
            Assert.IsNull(agency.Technology.Missing(new LaunchQuote(AurelisView.ScoutVehicle(true).Drawing)));
            Assert.True(agency.Technology.Known(K.Thermometer));
            Assert.False(agency.Technology.Known(K.ImpactProbe));
            Assert.False(agency.Technology.Known(K.Telescope));
            Assert.LessOrEqual(agency.Technology.Available,26);
            Assert.Zero(agency.ContractCount);
        }
    }
}
#endif

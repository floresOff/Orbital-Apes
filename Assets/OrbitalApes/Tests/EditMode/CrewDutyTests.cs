using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using Op=OrbitalApes.Celestial.ActionCode;
using S=OrbitalApes.Celestial.Specialty;

namespace OrbitalApes.Tests
{
    public sealed class CrewDutyTests
    {
        static ActionDeck Deck(Op order,int value=1)
        {
            var deck=new ActionDeck();
            var slot=new ActionSlot{number=2,title="На подъёме"};
            slot.orders.Add(new ActionOrder{code=order,value=value});
            deck.Put(slot);
            return deck;
        }

        [Test] public void OnlyTheArmedBindingAndDirectionCanCrossOnce()
        {
            var plan=Deck(Op.Relay);
            var duty=new CrewSchedule{slot=2,level=1};
            Assert.True(duty.Arm(plan));
            Assert.False(duty.Arm(plan));
            duty.Step(1);
            Assert.AreEqual(100,duty.Threshold);
            var restored=JsonUtility.FromJson<CrewSchedule>(JsonUtility.ToJson(duty));
            Assert.True(restored.Valid(S.Commander,null,plan));
            Assert.False(restored.Valid(S.Pilot|S.Engineer,null,plan));
            Assert.False(restored.Crossed(99,99.999));
            Assert.True(restored.Crossed(99,100));
            Assert.False(restored.Crossed(100,101));
            Assert.False(restored.Crossed(1500,-120));
            var changed=plan.Copy();
            changed.At(2).orders[0].value=2;
            Assert.False(restored.Valid(S.Commander,null,changed));
            restored.Set(S.Commander,false);
            Assert.Null(restored.signature);
            Assert.False(restored.Crossed(0,200));
            restored.descending=true;
            restored.Step(1);
            Assert.True(restored.Arm(changed));
            Assert.False(restored.Crossed(100,151));
            Assert.True(restored.Crossed(151,149));
            Assert.False(restored.Crossed(150,149));
            restored.level=-1;
            Assert.False(restored.Valid(S.Commander,null,changed));
        }

        [TestCase(Op.Ignition,1)]
        [TestCase(Op.Hatch,1)]
        [TestCase(Op.Stage,0)]
        [TestCase(Op.Fairing,0)]
        [TestCase(Op.Throttle,100)]
        [TestCase(Op.Chute,1)]
        [TestCase(Op.Lamp,9)]
        public void AForbiddenRowDisallowsTheEntireScheduledGroup(Op code,int value)
        {
            var deck=Deck(Op.Relay);
            deck.At(2).orders.Add(new ActionOrder{code=code,value=value});
            var duty=new CrewSchedule{slot=2};
            Assert.False(duty.Arm(deck));
            Assert.Zero((int)duty.enabled);
            duty.enabled=S.Biologist;
            Assert.False(duty.Valid(S.Biologist,null,deck));
        }

        [Test] public void CombinedCapsuleAndChuteCanBeDelegatedBeforeLaunch()
        {
            var craft=new VehicleWorkshop();
            int cab=craft.Add(K.Cabin);
            craft.Add(K.Chute,Mount.Top);
            craft.Selected=cab;craft.Add(K.TankS);craft.Add(K.MotorS);
            var ship=VehiclePlan.Prepare(craft.Drawing);
            Assert.True(CrewSchedule.Suitable(ship));
            var duty=new CrewSchedule{enabled=S.Pilot};
            Assert.True(duty.Valid(S.Pilot,ship,null));
            Assert.False(duty.Valid(S.Engineer,ship,null));
            Assert.False(duty.Valid(S.Pilot,null,null));
        }

        static ScienceSite Shore(SiteMode mode=SiteMode.Ground)
        {
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var date=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(423));
            var home=date["elyria"];
            var r=new double3(0,0,home.Body.Radius+1);
            return new ScienceSite(date,system.Index("elyria"),new Cartesian(r,math.cross(home.Rotation.Spin,r)),
                double3x3.identity,mode);
        }

        static Survey Rock=>new(1,2,0,1,1,0,3);

        [TestCase(FieldTask.Strata,K.Sampler,K.Gravimeter,S.Geologist)]
        [TestCase(FieldTask.Habitat,K.Barometer,K.Thermometer,S.Biologist)]
        public void FieldTeamsUseTwoSlotsAndChargeForBothReadings(FieldTask task,K first,K second,S role)
        {
            Assert.AreEqual(role,CrewExcursion.Required(task));
            var c=new CrewExcursion{mode=SuitMode.Free,energy=1.5,space=true};
            Assert.False(c.BeginTask(task));
            c.space=false;c.mode=SuitMode.Walk;
            double charge=CrewExcursion.Cost(first==K.Sampler?FieldTask.Sample:FieldTask.Observe)+CrewExcursion.Cost(FieldTask.Observe);
            c.energy=charge-.0001;
            Assert.False(c.BeginTask(task));
            c.energy=charge;
            Assert.True(c.BeginTask(task));
            Assert.AreEqual(0,c.energy,1e-10);
            var bag=new FieldBag{tool=K.VacuumGauge};
            var site=Shore();
            Assert.True(bag.Pair(site,Rock,task));
            Assert.AreEqual(first,bag.data[0].kind);
            Assert.AreSame(bag.data[0],bag.Companion(1));
            Assert.AreSame(bag.data[1],bag.Companion(0));
            Assert.Null(bag.Companion(-1));
            Assert.Null(bag.Companion(2));
            Assert.AreEqual(second,bag.data[1].kind);
            Assert.AreEqual(K.VacuumGauge,bag.tool);
            Assert.AreNotEqual(bag.data[0].id,bag.data[1].id);
            Assert.AreEqual(bag.data[0].Instant,bag.data[1].Instant);
            Assert.AreEqual(bag.data[0].latitude,bag.data[1].latitude);
            Assert.AreEqual(bag.data[0].longitude,bag.data[1].longitude);
            Assert.True(bag.data.All(r=>Experiment.Valid(r)));
            bag.tool=K.Gravimeter;
            while(bag.data.Count<FieldBag.Limit-1)Assert.True(bag.Measure(site,Rock,false));
            Assert.False(bag.Pair(site,Rock,task));
            Assert.AreEqual(FieldBag.Limit-1,bag.data.Count);
        }

        [Test] public void StandAndInvalidSurveyNeverIssueAFreeSecondMeasurement()
        {
            var pack=new FieldBag();
            Assert.False(pack.Pair(Shore(SiteMode.Stand),Rock,FieldTask.Strata));
            Assert.False(pack.Pair(Shore(),default,FieldTask.Strata));
            Assert.False(pack.Pair(Shore(),Rock,FieldTask.Sample));
            Assert.IsEmpty(pack.data);
        }

        [Test] public void OnboardResearchIsLimitedToDeliveredTelemetryOfThisShipAndSuit()
        {
            var archive=new ResearchArchive();
            FieldBag ship=new FieldBag(),suit=new FieldBag(),another=new FieldBag();
            var site=Shore();
            Assert.True(ship.Pair(site,Rock,FieldTask.Habitat));
            Assert.True(suit.Pair(site,Rock,FieldTask.Strata));
            Assert.True(another.Pair(site,Rock,FieldTask.Habitat));
            foreach(var bag in new[]{ship,suit,another})
                foreach(var reading in bag.data)Assert.True(archive.Receive(reading,false));
            int cursor=0;
            Assert.AreEqual(3,archive.StudyFlight(ship.flight,suit.flight,ref cursor));
            Assert.AreEqual(6,cursor);
            Assert.True(ship.data.All(t=>archive.Lookup(t.id).Studied));
            Assert.False(archive.Lookup(suit.data[0].id).Studied);
            Assert.True(archive.Lookup(suit.data[1].id).Studied);
            Assert.True(another.data.All(t=>!archive.Lookup(t.id).Studied));
            Assert.Zero(archive.StudyFlight(ship.flight,suit.flight,ref cursor));
            cursor=0;
            Assert.Zero(archive.StudyFlight(ship.flight,suit.flight,ref cursor));
            Assert.True(ship.Measure(site,Rock,false));
            Assert.Zero(archive.StudyFlight(ship.flight,suit.flight,ref cursor));
            Assert.True(archive.Receive(ship.data.Last(),false));
            Assert.AreEqual(1,archive.StudyFlight(ship.flight,suit.flight,ref cursor));
            Assert.Zero(archive.Graph.Programs.Count(d=>d.Resolved));
        }
    }
}

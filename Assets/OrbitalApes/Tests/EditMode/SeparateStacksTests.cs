using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class SeparateStacksTests
    {
        static VehicleWorkshop Ship()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.Shield);
            w.Add(K.TankS);w.Add(K.MotorS);
            return w;
        }

        [Test] public void ParkedStackCannotChangeCostMassCommandDeckOrRequirements()
        {
            var w=Ship();
            var before=new LaunchQuote(w.Drawing);
            var baseline=VehiclePlan.Prepare(w.Drawing);
            var start=w.Drawing.Encode();
            int off=w.Add(K.FlightComputer,Mount.Free,free:new Vector3(9,88,2));
            w.Add(K.Observatory,Mount.Top);
            w.Selected=off;
            int lamp=w.Add(K.Floodlight,Mount.Side);
            w.Selected=off;
            w.Add(K.Decoupler);
            w.Add(K.TankL);w.Add(K.MotorL);
            w.SetAction(new ActionSlot{number=2,orders={new ActionOrder{code=ActionCode.Lamp,targets=new[]{lamp}}}});
            var all=VehicleDrawing.Decode(w.Drawing.Encode());
            var main=all.LaunchStack();
            Assert.AreEqual(start,main.Encode());
            var invoice=new LaunchQuote(all);
            Assert.AreEqual(before.Total,invoice.Total);
            Assert.AreEqual(before.Parts,invoice.Parts);
            Assert.AreEqual(before.Mass,invoice.Mass);
            Assert.AreEqual(before.Height,invoice.Height);
            Assert.False(invoice.Precision);
            var flight=VehiclePlan.Prepare(all);
            Assert.AreEqual(baseline.Blueprint,flight.Blueprint);
            Assert.AreEqual(baseline.DeltaV,flight.DeltaV,1e-8);
            Assert.AreEqual(baseline.Sequence.Count,new StageSequence(all).Count);
            Assert.AreEqual(-1,new StageSequence(all).At(w.Active.id));
            Assert.IsNotNull(all.actions.At(2));
            Assert.IsNull(main.actions.At(2));
        }

        [Test] public void ChoiceSurvivesSavingReRootUndoAndRemoval()
        {
            var w=Ship();
            int pod=w.Add(K.FlightComputer,Mount.Free,free:Vector3.right*5);
            int tank=w.Add(K.TankL);
            w.Add(K.MotorL);
            w.SetLaunchStack(tank);
            string encoded=w.Drawing.Encode();
            var restored=VehicleDrawing.Decode(encoded);
            Assert.AreEqual(pod,restored.LaunchRoot);
            Assert.AreEqual(3,new LaunchQuote(restored).Parts);
            Assert.True(VehiclePlan.Prepare(restored).SatelliteBus);
            w.Root();
            Assert.AreEqual(tank,w.Drawing.LaunchRoot);
            w.Delete();
            Assert.Zero(w.Drawing.launchAnchor);
            Assert.AreEqual(5,w.Drawing.parts.Count);
            Assert.AreEqual(1,w.Drawing.LaunchRoot);
            w.History(false);w.History(false);
            Assert.AreEqual(encoded,w.Drawing.Encode());
            w.History(false);
            Assert.AreEqual(1,w.Drawing.LaunchRoot);
            w.History(true);
            Assert.AreEqual(pod,w.Drawing.LaunchRoot);
        }

        [Test] public void DisconnectedBranchRejoinsWithoutTeleportingSiblingsOrLosingActions()
        {
            var w=Ship();
            w.Selected=4;
            int rack=w.Add(K.Radial,Mount.Side,2);
            w.Add(K.TankS,Mount.Side);
            w.Add(K.MotorS);
            w.Selected=rack;
            var live=w.Drawing;
            var other=live.parts.Single(p=>p.kind==K.Radial && p.id!=rack);
            var moved=live.Branch(rack);
            Assert.AreEqual(3,moved.Count);
            w.Park(Vector3.right*7);
            Assert.Zero(w.Active.parent);
            Assert.AreEqual(8,w.Drawing.LaunchStack().parts.Count);
            Assert.IsTrue(w.Drawing.Branch(other.id).All(p=>p.position==live.Find(p.id).position && p.bank==0));
            foreach(var p in moved)
            {
                Assert.Zero(w.Drawing.Find(p.id).bank);
                Assert.Less(Vector3.Distance(p.position+Vector3.right*7,w.Drawing.Find(p.id).position),1e-4);
            }
            var parked=w.Drawing;
            w.Delete();Assert.AreEqual(8,w.Drawing.parts.Count);
            w.History(false);Assert.AreSame(parked,w.Drawing);
            w.Selected=rack;
            Assert.True(w.Reconnect(4,Mount.Side,30,.1f));
            Assert.AreEqual(4,w.Active.parent);
            Assert.AreEqual(11,w.Drawing.LaunchStack().parts.Count);
            Assert.AreEqual(other.position,w.Drawing.Find(other.id).position);
            w.History(false);w.History(false);
            Assert.AreSame(live,w.Drawing);
        }

        [Test] public void ParkingPreservesAuthoredOrderAndAnExplicitAnchorIsValidated()
        {
            var w=Ship();
            w.InsertEvent(0);
            var plan=VehiclePlan.Prepare(w.Drawing);
            int root=w.Add(K.Decoupler,Mount.Free,free:Vector3.left*8);
            w.Add(K.TankL);w.Add(K.MotorL);
            Assert.AreEqual(plan.Blueprint,VehiclePlan.Prepare(w.Drawing).Blueprint);
            Assert.True(w.CompactEvents());
            var reloaded=VehicleDrawing.Decode(w.Drawing.Encode());
            Assert.AreEqual(-1,new StageSequence(reloaded).At(root));
            reloaded.launchAnchor=100003;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(reloaded.Encode()));
        }

        [Test] public void ALegacyDraftStillChoosesTheFirstCommandSectionEvenWhenAddedLast()
        {
            var w=new VehicleWorkshop();
            w.Add(K.TankL);
            int pod=w.Add(K.Cabin,Mount.Free,free:Vector3.forward*8);
            var d=VehicleDrawing.Decode(w.Drawing.Encode().Replace("\"launchAnchor\":0,",""));
            Assert.AreEqual(pod,d.LaunchRoot);
            Assert.AreEqual(pod,d.LaunchStack().parts.Single().id);
            Assert.AreEqual(2,d.parts.Count);
        }
    }
}

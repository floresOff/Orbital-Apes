using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed partial class SectionTests
    {
        static VehicleWorkshop Carrier(int panels=2,bool radio=false)
        {
            var w=new VehicleWorkshop();
            int computer=w.Add(K.FlightComputer);
            w.Add(K.Observatory,Mount.Top);
            if(radio)
            {
                w.Selected=computer;
                w.Add(K.Dish,Mount.Side);
            }
            w.Selected=computer;
            w.Add(K.Decoupler);
            int baseId=w.Add(K.Fairing);
            Assert.True(w.ShapeFairing(panels,15));
            w.Add(K.TankL);
            w.Add(K.MotorL);
            w.Selected=baseId;
            return w;
        }

        ProbeFlight FlyingCarrier(VehicleWorkshop w)
        {
            var plan=VehiclePlan.Prepare(w.Drawing);
            var sim=ProbeFlight.OnPad(Date(0),home,new DropSurface(),new double3(1201308,0,0),vehicle:plan);
            const double radius=1380000;
            Airborne(sim,new double3(radius,0,0),new double3(0,0,math.sqrt(system[home].Mu/radius)));
            return sim;
        }

        [Test] public void FairingAutoFitFollowsTheCargoPastARerootAndIgnoresParkedParts()
        {
            var w=Carrier(3);
            var src=w.Drawing;
            var id=w.Selected;
            var skin=new FairingProfile(w.Active,src.parts);
            Assert.AreEqual(3,skin.Count);
            Assert.AreEqual(3,skin.Cargo.Count);
            Assert.True(skin.Cargo.All(p=>skin.Covers(p.id)));
            Assert.False(skin.Tight);
            Assert.Greater(skin.Height,5.1f);
            var other=src.Copy();
            other.Reroot(src.parts.Last().id);
            other.parts.Reverse();
            Assert.AreEqual(skin.Key,new FairingProfile(other.Find(id),other.parts).Key);
            w.Add(K.TankL,Mount.Free,free:Vector3.up*25);
            Assert.AreEqual(skin.Key,new FairingProfile(w.Drawing.Find(id),w.Drawing.parts).Key);
            var dish=Carrier(3,true);
            var wide=new FairingProfile(dish.Active,dish.Drawing.parts);
            Assert.Greater(wide.Radius,1.52f);
            Assert.False(wide.Tight);
            Assert.True(wide.Covers(dish.Drawing.parts.Single(p=>p.kind==K.Dish).id));
            var angles=Quaternion.Euler(28,57,18);
            foreach(var p in dish.Drawing.parts)
            {
                p.position=angles*p.position;
                p.rotation=angles*p.rotation;
            }
            Assert.AreEqual(wide.Key,new FairingProfile(dish.Active,dish.Drawing.parts).Key);
        }

        [Test] public void FairingManualSectionsRoundTripUndoAndSignalAClashWithoutBlockingThePad()
        {
            var w=Carrier();
            var outline=new[]{new Vector2(1,0),new Vector2(1,2),new Vector2(0,3)};
            string original=w.Drawing.Encode();
            Assert.True(w.ShapeFairing(4,45,outline));
            var drawing=VehicleDrawing.Decode(w.Drawing.Encode());
            var skin=new FairingProfile(drawing.Find(w.Selected),drawing.parts);
            Assert.False(skin.Automatic);
            Assert.AreEqual(4,skin.Count);
            Assert.AreEqual(45,skin.Deck.seam);
            Assert.True(skin.Tight);
            Assert.False(skin.Covers(drawing.parts.Single(p=>p.kind==K.Observatory).id));
            Assert.That(VehiclePlan.Prepare(drawing).Advisory,Does.Contain("N2"));
            Assert.AreEqual(4*math.PI+math.PI*math.sqrt(2.0),skin.Area,1e-5);
            Assert.AreEqual(skin.Area*FairingProfile.ArealDensity,skin.Leaves.Sum(p=>p.Spec.Dry),1e-6);
            w.History(false);
            Assert.AreEqual(original,w.Drawing.Encode());
            w.History(true);
            Assert.AreEqual(drawing.Encode(),w.Drawing.Encode());
            Assert.False(w.ShapeFairing(5,0));
            Assert.Throws<FormatException>(()=>FairingProfile.Write(new[]{new Vector2(1,0),
                new Vector2(.42f,2),new Vector2(0,1.99f)}));
            foreach(string bad in new[]{"100,0;20,500;0,660","100,0;90,22;30,40",
                "100,0;115,200;x,200","100,0;900,200;0,990","100,0;100,200;0,6001"})
            {
                w.Active.contour=bad;
                Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(w.Drawing.Encode()));
            }
        }

        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void ShellReleaseConservesMassAndMomentumWithoutSeparatingPayloadOrFiringEngine(int count)
        {
            var w=Carrier(count);
            var sim=FlyingCarrier(w);
            var cover=sim.Stack.Shroud(w.Selected);
            var m=sim.Motor.Mass.Mass;
            var remaining=sim.Motor.Fuel;
            var v=sim.Working.Velocity;
            var axis=sim.State.Attitude.c2;
            Assert.True(sim.Stack.ShellOnly);
            Assert.False(sim.Stack.Automatic);
            Assert.True(sim.Stack.Enclosed(1));
            Assert.AreEqual(1,sim.NextEvent);
            Assert.True(sim.ExecuteEvent(Date(0)));
            Assert.AreEqual(count,sim.Debris.Count);
            Assert.False(sim.Stack.Enclosed(1));
            Assert.False(sim.Orders.Ignition);
            Assert.AreEqual(remaining,sim.Motor.Fuel,1e-5);
            Assert.AreEqual(cover.Mass,m-sim.Motor.Mass.Mass,1e-5);
            Assert.AreEqual(sim.Stack.Parts.Count+count,sim.Vehicle.Stages[0].Installed.Count);
            var sum=sim.Working.Velocity*sim.Motor.Mass.Mass;
            foreach(var panel in sim.Debris)
            {
                Assert.NotNull(panel.Parts.Single().Leaf);
                Assert.AreEqual(3.8,math.length(panel.State.Velocity-v),1e-5);
                Assert.AreEqual(0,math.dot(panel.State.Velocity-v,axis),1e-5);
                sum+=panel.State.Velocity*panel.Mass;
            }
            Assert.Less(math.distance(sum,v*m),.01);
            Assert.True(sim.Advance(Date(1)));
            Assert.Zero(sim.CollisionDamage);
            Assert.True(sim.Debris.All(p=>p.Strike.Target==ContactTarget.None));
            var bytes=sim.SaveSections();
            sim.RestoreSections(bytes);
            Assert.AreEqual(bytes,sim.SaveSections());
            Assert.True(sim.ExecuteEvent(Date(1)));
            Assert.AreEqual(count+1,sim.Debris.Count);
            Assert.True(sim.Stack.Parts.Any(p=>p.kind==K.Observatory));
            Assert.False(sim.Stack.Parts.Any(FairingProfile.IsBase));
            Assert.True(sim.Advance(Date(15),730));
            Assert.AreEqual(count+1,sim.Debris.Count);
            Assert.False(sim.Wrecked);
        }

        [Test] public void FairingLeavesAnOperatingBoosterWithoutInterruptingFuelOrThrust()
        {
            var w=Carrier(4,true);
            int deck=w.Selected;
            var plan=VehiclePlan.Prepare(w.Drawing);
            var sim=ProbeFlight.OnPad(Date(0),home,new DropSurface(),new double3(1201308,0,0),vehicle:plan);
            Assert.False(sim.EjectFairing(Date(0),deck,out _));
            var orders=sim.Orders;
            orders.Ignition=true;
            orders.Throttle=1;
            orders.Clamp=false;
            sim.Command(Date(0),orders);
            Assert.True(sim.Advance(Date(7),400));
            Assert.True(sim.Motor.Released);
            Assert.Greater(sim.Clearance,20);
            Assert.True(sim.Stack.Enclosed(1));
            Assert.Greater(sim.Thrust,sim.Weight);
            double spool=sim.Motor.Spool,kg=sim.Motor.Fuel;
            double mass=sim.Motor.Mass.Mass,cover=sim.Stack.Shroud(deck).Mass;
            Assert.True(sim.EjectFairing(Date(7),deck,out var issue),issue);
            Assert.AreEqual(spool,sim.Motor.Spool,1e-8);
            Assert.AreEqual(kg,sim.Motor.Fuel,1e-6);
            Assert.AreEqual(cover,mass-sim.Motor.Mass.Mass,1e-5);
            Assert.True(sim.Orders.Ignition);
            Assert.True(sim.Advance(Date(8),64));
            Assert.Less(sim.Motor.Fuel,kg);
            Assert.Greater(sim.Thrust,sim.Weight);
            Assert.False(sim.Wrecked);
            Assert.AreEqual(4,sim.Debris.Count);
        }

        [Test] public void OutOfOrderShroudCanBeOpenedBeforeThePayloadLeaves()
        {
            var w=Carrier();
            int deck=w.Selected;
            var order=new StageSequence(w.Drawing);
            int separator=w.Drawing.parts.Single(p=>p.kind==K.Decoupler).id;
            Assert.True(w.MoveEvent(order.At(deck),order.At(separator)));
            var sim=FlyingCarrier(w);
            Assert.AreEqual(-1,sim.Vehicle.Sequence.At(deck));
            Assert.True(sim.Stack.Enclosed(1));
            Assert.True(sim.EjectFairing(Date(0),deck,out var issue),issue);
            Assert.AreEqual(2,sim.Debris.Count);
            Assert.False(sim.Stack.Enclosed(1));
            Assert.AreEqual(separator,sim.Vehicle.Sequence[sim.NextEvent].Single().id);
            Assert.IsFalse(sim.Orders.Ignition);
            Assert.True(sim.ExecuteEvent(Date(0)));
            Assert.True(sim.IsSatellite);
        }

        [Test] public void FairingMenuDoesNotFireThePayloadSeparatorOnTheSameRow()
        {
            var w=Carrier(3);
            int deck=w.Selected;
            int joint=w.Drawing.parts.Single(p=>p.kind==K.Decoupler).id;
            Assert.True(w.MoveActions(new[]{deck},new StageSequence(w.Drawing).At(joint)));
            var sim=FlyingCarrier(w);
            var sequence=sim.Vehicle.Sequence;
            string saved=sim.Vehicle.Blueprint;
            int row=sim.NextEvent;
            double fuel=sim.Motor.Fuel;
            Assert.AreEqual(2,sequence[row].Count);
            Assert.False(sim.EjectFairing(Date(1),deck,out _));
            Assert.AreEqual(saved,sim.Vehicle.Blueprint);
            Assert.True(sim.EjectFairing(Date(0),deck,out var issue),issue);
            Assert.False(sim.EjectFairing(Date(0),deck,out _));
            Assert.AreEqual(3,sim.Debris.Count);
            Assert.AreEqual(joint,sim.Vehicle.Sequence[sim.NextEvent].Single().id);
            Assert.AreEqual(fuel,sim.Motor.Fuel,1e-6);
            Assert.False(sim.Orders.Ignition);
            Assert.True(sim.Stack.Parts.Any(p=>p.id==joint));
            Assert.True(sim.Stage(Date(0)));
            Assert.False(sim.Stack.Parts.Any(p=>p.id==joint));
        }

        [Test] public void CarrierPreservesInternalScienceAndBlocksLineOfSightUntilJettison()
        {
            var w=Carrier(2,true);
            int deck=w.Selected;
            w.Selected=1;
            int wing=w.Add(K.SolarWing,Mount.Side,1,160);
            w.Selected=1;
            int radar=w.Add(K.Radar,Mount.Side,1,90);
            w.Selected=1;
            w.Add(K.Gravimeter,Mount.Side,1,260);
            var sim=FlyingCarrier(w);
            var input=ScienceSite.Accepted(Date(0),sim);
            var lab=new SciencePayload(new ResearchArchive(),input.FixedUp,null,input,sim.Stack);
            int optic=lab.Bus.First(K.Observatory).id;
            Assert.True(lab.Bus.Enclosed(wing));
            Assert.True(lab.Bus.Enclosed(radar));
            Assert.False(lab.Extend(wing,true));
            Assert.False(lab.Extend(true));
            Assert.Zero(lab.Bus.Generation);
            Assert.AreEqual(LinkState.NoAntenna,lab.Bus.Link.State);
            Assert.That(lab.Blocked(K.Radar),Does.Contain("N2"));
            Assert.That(lab.ExposureBlock(optic),Does.Contain("N2"));
            Assert.True(lab.Capture(K.Gravimeter),lab.Message);
            var store=lab.Bus.Charge;
            Assert.True(sim.EjectFairing(Date(0),deck,out var issue),issue);
            lab.Advance(input,sim.Stack,false,false,false);
            Assert.IsFalse(lab.Bus.Enclosed(wing));
            Assert.IsNull(lab.ExposureBlock(optic));
            Assert.AreNotEqual(LinkState.NoAntenna,lab.Bus.Link.State);
            Assert.True(lab.Extend(true));
            Assert.True(lab.Bus.Extended(wing));
            Assert.AreEqual(store,lab.Bus.Charge,.001);
        }

        [Test] public void SimultaneousFairingAndPayloadReleaseKeepsSeparatePanels()
        {
            var w=Carrier(3);
            var d=w.Drawing.parts.Single(p=>p.kind==K.Decoupler);
            Assert.True(w.MoveActions(new[]{w.Selected},new StageSequence(w.Drawing).At(d.id)));
            var sim=FlyingCarrier(w);
            Assert.False(sim.Stack.ShellOnly);
            Assert.True(sim.ExecuteEvent(Date(0)));
            Assert.AreEqual(4,sim.Debris.Count);
            Assert.AreEqual(3,sim.Debris.Count(p=>p.Parts.Count==1 && p.Parts[0].Leaf!=null));
            var bytes=sim.SaveSections();
            sim.RestoreSections(bytes);
            Assert.AreEqual(bytes,sim.SaveSections());
        }
    }
}

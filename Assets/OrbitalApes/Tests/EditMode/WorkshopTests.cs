using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class WorkshopTests
    {
        static VehicleWorkshop Ship(bool automatic=false,bool shield=true)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(ModuleKind.Cabin);
            w.Add(ModuleKind.Chute,Mount.Top);
            w.Selected=cab;
            if(shield)w.Add(ModuleKind.Shield);
            w.Add(ModuleKind.TankS);
            w.Add(ModuleKind.MotorS);
            w.Add(ModuleKind.Decoupler);
            w.Edit(p=>p.automatic=automatic);
            w.Add(ModuleKind.TankL);
            if(automatic)w.Edit(p=>p.fill=.06f);
            w.Add(ModuleKind.MotorL);
            return w;
        }

        [Test] public void EightPartsAndPlan()
        {
            var w=Ship();
            var d=VehicleDrawing.Decode(w.Drawing.Encode());
            Assert.AreEqual(8,d.parts.Select(p=>p.kind).Distinct().Count());
            var plan=VehiclePlan.Compile(d);
            Assert.AreEqual(2,plan.Stages.Count);
            var booster=plan.Stages[0];
            var upper=plan.Stages[1];
            Assert.AreEqual(15750,booster.Capacity);
            Assert.AreEqual(3850,upper.Capacity);
            double kg=1250+235+3850+250+85+665+15750+900;
            Assert.AreEqual(kg,booster.MassAt(15750).Mass);
            Assert.AreEqual(5585,upper.MassAt(3850).Mass);
            Assert.Greater(booster.MassAt(15750).Side,booster.MassAt(0).Side);
            Assert.Greater(booster.MassAt(15750).Roll,booster.MassAt(0).Roll);
            Assert.AreEqual(9.80665*(370*Math.Log(kg/(kg-15750))+359*Math.Log(5585d/1735)),plan.DeltaV,1e-6);
            Assert.Greater(plan.LaunchTwr,1);
            w.Selected=8;w.Root();
            Assert.AreEqual(plan.DeltaV,VehiclePlan.Compile(w.Drawing).DeltaV,1e-6);
            Assert.AreEqual(8,w.Drawing.Branch(8).Count);
        }

        [Test] public void UpperPropellantHasConsistentMomentsAcrossSeparation()
        {
            VehicleStage[] Profile(float upper)
            {
                var w=Ship();
                w.Selected=4;
                w.Edit(p=>p.fill=upper);
                return VehiclePlan.Compile(w.Drawing).Stages.ToArray();
            }
            // Subtract two fill levels to eliminate all dry and lower-stage
            // terms. Express both sets of inertias at the same fixed origin.
            var half=Profile(.5f);
            var full=Profile(1);
            double3 Delta(int index)
            {
                double3 Moments(VehicleStage stage)
                {
                    var m=stage.MassAt(stage.Capacity);
                    double height=stage.Base+m.Centre;
                    return new double3(m.Mass*height,m.Side+m.Mass*height*height,m.Roll);
                }
                return Moments(full[index])-Moments(half[index]);
            }
            Assert.Less(math.distance(Delta(0),Delta(1)),.0001);
        }

        [Test] public void InsertAndRemoveH1OnAnExistingStack()
        {
            var w=Ship(false,false);
            var original=VehiclePlan.Compile(w.Drawing);
            w.Selected=1;
            int id=w.Add(ModuleKind.Shield);
            Assert.AreEqual(id,w.Drawing.Find(3).parent);
            var revised=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(.16,revised.Stages[0].Height-original.Stages[0].Height,.00001);
            Assert.True(w.Extract());
            Assert.AreEqual(0,VehiclePlan.Compile(w.Drawing).Ablator);
            Assert.AreEqual(1,w.Drawing.Find(3).parent);
            w.History(false);
            Assert.AreEqual(18,VehiclePlan.Compile(w.Drawing).Ablator);
            w.History(true);
            Assert.AreEqual(original.DeltaV,VehiclePlan.Compile(w.Drawing).DeltaV,.00001);
        }

        static VehicleWorkshop RadialShip()
        {
            var w=Ship();
            w.Selected=7;
            int mount=w.Add(ModuleKind.Radial,Mount.Side,2,20);
            int booster=w.Add(ModuleKind.TankL,Mount.Side);
            w.Add(ModuleKind.Nose,Mount.Top);
            w.Selected=booster;
            w.Add(ModuleKind.MotorL);
            Assert.AreEqual(mount,w.Drawing.Find(booster).parent);
            return w;
        }

        [Test] public void BoosterBankCutsBeforeCoreWithoutDrainingIt()
        {
            var w=RadialShip();
            var d=VehicleDrawing.Decode(w.Drawing.Encode());
            var plan=VehiclePlan.Compile(d);
            Assert.AreEqual(3,plan.Stages.Count);
            var pair=plan.Stages[0];
            Assert.AreEqual(2,pair.Engines.Count);
            Assert.AreEqual(31500,pair.Capacity);
            Assert.AreEqual(15750,plan.Stages[1].Capacity);
            Assert.AreEqual(3850,plan.Stages[2].Capacity);
            Assert.True(pair.Radial);
            Assert.False(plan.Stages[1].Radial);
            d.parts.RemoveAll(p=>p.kind==ModuleKind.Nose);
            Assert.Greater(VehiclePlan.Compile(d).Stages[0].Shape.DragScale,pair.Shape.DragScale);
            Assert.Greater(plan.LaunchTwr,1);
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var flight=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),new double3(1201308,0,0),vehicle:plan);
            var orders=flight.Orders;orders.Ignition=true;
            flight.Command(Date(0),orders);
            Assert.True(flight.Advance(Date(7),400));
            double mass=flight.State.Kilograms;
            Assert.True(flight.Stage(Date(7)));
            Assert.AreEqual(15750,flight.Motor.Fuel);
            Assert.AreEqual(mass,flight.State.Kilograms+flight.DiscardedKg,1e-7);
            Assert.True(flight.Advance(Date(12),300));
            Assert.Greater(flight.Thrust,0);
            Assert.True(flight.Stage(Date(12)));
            Assert.AreEqual(3850,flight.Motor.Fuel);
        }

        [Test] public void LinkedBoostersAndIndividualOverride()
        {
            var w=Ship();
            w.Selected=7;
            int side=w.Add(ModuleKind.TankL,Mount.Side,2,35);
            w.SetFill(-.5f);
            Assert.AreEqual(7875,w.Drawing.Find(side+1).Fuel);
            w.Add(ModuleKind.MotorL);
            Assert.AreEqual(2,w.Partners);
            Assert.AreEqual(12,w.Drawing.parts.Count);
            var plan=VehiclePlan.Compile(VehicleDrawing.Decode(w.Drawing.Encode()));
            Assert.AreEqual(3,plan.Stages[0].Engines.Count);
            Assert.AreEqual(2*15750,plan.Stages[0].Capacity);
            Assert.AreEqual(RocketEngine.R1.Flow*3,plan.Stages[0].Engine.Flow,1e-8);
            Assert.AreEqual(1,plan.Stages[1].Engines.Count);
            w.Move(Vector3.forward*.02f,Quaternion.identity);
            Assert.AreEqual(1,w.Partners);
            Assert.Throws<FormatException>(()=>VehiclePlan.Compile(w.Drawing));
            w.History(false);
            Assert.AreEqual(2,w.Partners);
            Assert.AreEqual(plan.DeltaV,VehiclePlan.Compile(w.Drawing).DeltaV);
        }

        [Test] public void AtomicEditsAndIndependentAssemblies()
        {
            var w=Ship();
            w.Selected=7;
            string saved=w.Drawing.Encode();
            w.Move(Vector3.right,Quaternion.AngleAxis(47,Vector3.forward));
            Assert.AreEqual(47,Quaternion.Angle(w.Drawing.Find(8).rotation,Quaternion.identity),.001);
            w.Duplicate();
            Assert.AreEqual(10,w.Drawing.parts.Count);
            Assert.AreEqual(2,w.Drawing.Branch(w.Selected).Count);
            Assert.False(w.Join(w.Selected+1,Mount.Top));
            Assert.Throws<FormatException>(()=>VehiclePlan.Compile(w.Drawing));
            w.Delete();
            Assert.AreEqual(8,w.Drawing.parts.Count);
            w.History(false);w.History(false);w.History(false);
            Assert.AreEqual(saved,w.Drawing.Encode());
            w.History(true);
            Assert.AreNotEqual(saved,w.Drawing.Encode());
            w.Selected=7;
            Assert.True(w.Join(6,Mount.Bottom));
            Assert.AreEqual(2,VehiclePlan.Compile(w.Drawing).Stages.Count);
            Assert.False(w.CanRedo);
        }

        [TestCase(2)][TestCase(4)][TestCase(6)][TestCase(-1)]
        public void SideAttachments(int symmetry)
        {
            var w=Ship();
            w.Selected=7;w.Add(ModuleKind.TankS,Mount.Side,symmetry);
            int count=symmetry==-1?2:symmetry;
            Assert.AreEqual(8+count,w.Drawing.parts.Count);
            Assert.AreEqual(15750+3850*count,VehiclePlan.Compile(w.Drawing).Stages[0].Capacity);
            w.Delete();
            Assert.Throws<FormatException>(()=>VehiclePlan.Compile(w.Drawing));
            w.History(false);w.History(false);
            Assert.AreEqual(8,w.Drawing.parts.Count);
        }

        [Test] public void RejectCycleBadFuelAndOpenMount()
        {
            var d=Ship().Drawing;
            d.Find(1).parent=6;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(d.Encode()));
            d.Find(1).parent=0;
            d.Find(4).fill=1.1f;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(d.Encode()));
            d.Find(4).fill=.8f;
            d.Find(6).position+=Vector3.up;
            Assert.Throws<FormatException>(()=>VehiclePlan.Compile(d));
        }

        [Test] public void NewBoostersPreserveExistingCoastAndCanopyOrder()
        {
            var w=Ship();
            w.MoveActions(new[]{5},2,true);
            w.MoveActions(new[]{2},4,true);
            var manual=w.Drawing.Encode();
            var rack=RadialShip();
            rack.Selected=9;
            w.Selected=7;
            w.PlaceBranch(rack.CaptureBranch(),Mount.Side,2,53,default,.7f);
            var plan=VehiclePlan.Compile(VehicleDrawing.Decode(w.Drawing.Encode()));
            Assert.AreEqual(6,plan.Sequence.Count);
            Assert.AreEqual(0,plan.Sequence.At(15));
            Assert.AreEqual(1,plan.Sequence.At(9));
            Assert.AreEqual(1,plan.Sequence.At(8));
            Assert.AreEqual(2,plan.Sequence.At(6));
            Assert.AreEqual(3,plan.Sequence.At(5));
            Assert.AreEqual(4,plan.Sequence.At(1));
            Assert.AreEqual(5,plan.Sequence.At(2));
            Assert.True(plan.Stages[2].WaitForIgnition);
            Assert.True(plan.SeparateCanopy);
            w.History(false);
            Assert.AreEqual(manual,w.Drawing.Encode());
        }

        [Test] public void NewCoreBelowCustomStackOpensOnlyOneIgnitionRow()
        {
            var w=Ship();
            w.MoveActions(new[]{5},2,true);
            w.Selected=8;
            var release=w.Add(ModuleKind.Decoupler);
            w.Add(ModuleKind.TankL);
            var motor=w.Add(ModuleKind.MotorL);
            var plan=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(5,plan.Sequence.Count);
            Assert.AreEqual(0,plan.Sequence.At(motor));
            Assert.AreEqual(1,plan.Sequence.At(release));
            Assert.AreEqual(1,plan.Sequence.At(8));
            Assert.AreEqual(3,plan.Sequence.At(5));
        }

        [Test] public void StagingRowsDefaultAndRoundTrip()
        {
            var w=Ship();
            var initial=w.Drawing.Encode();
            var order=new StageSequence(w.Drawing);
            Assert.AreEqual(3,order.Count);
            CollectionAssert.AreEquivalent(new[]{8},order[0].Select(p=>p.id));
            CollectionAssert.AreEquivalent(new[]{5,6},order[1].Select(p=>p.id));
            CollectionAssert.AreEquivalent(new[]{1,2},order[2].Select(p=>p.id));
            Assert.False(w.RemoveEmpty(0));
            Assert.True(w.InsertEvent(2));
            Assert.True(w.MoveActions(new[]{5},2));
            Assert.True(w.MoveActions(new[]{2},4,true));
            Assert.False(w.MoveActions(new[]{9},0));
            var encoded=w.Drawing.Encode();
            var plan=VehiclePlan.Compile(VehicleDrawing.Decode(encoded));
            Assert.AreEqual(5,plan.Sequence.Count);
            Assert.AreEqual(1,plan.Stages[1].EnterRow);
            Assert.AreEqual(2,plan.Stages[1].BurnRow);
            Assert.True(plan.SeparateCanopy);
            Assert.True(w.MoveEvent(2,0));
            Assert.AreEqual(0,Assert.Throws<StageConfigurationError>(()=>VehiclePlan.Compile(w.Drawing)).Row);
            w.History(false);Assert.AreEqual(encoded,w.Drawing.Encode());
            w.ResetEvents();Assert.AreEqual(initial,w.Drawing.Encode());
            w.History(false);Assert.AreEqual(encoded,w.Drawing.Encode());
            w.InsertEvent(0);
            Assert.True(w.RemoveEmpty(0));
            Assert.AreEqual(encoded,w.Drawing.Encode());
        }

        [Test] public void InvalidCommandsNeverArm()
        {
            var w=Ship();
            w.MoveActions(new[]{2},0);
            Assert.AreEqual(0,Assert.Throws<StageConfigurationError>(()=>VehiclePlan.Compile(w.Drawing),"P1 before C1").Row);
            w.ResetEvents();
            w.MoveActions(new[]{6},0);
            Assert.AreEqual(0,Assert.Throws<StageConfigurationError>(()=>VehiclePlan.Compile(w.Drawing),"D1 on pad").Row);
            w.ResetEvents();
            w.MoveActions(new[]{5},0);
            Assert.AreEqual(0,Assert.Throws<StageConfigurationError>(()=>VehiclePlan.Compile(w.Drawing),"E9 firing into D1").Row);
            w.Drawing.parts[0].command=50;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(w.Drawing.Encode()));
            w.ResetEvents();
            w.Drawing.parts[0].command=-1;
            Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(w.Drawing.Encode()));
        }

        ProbeFlight LaunchSequence(VehicleWorkshop w)
        {
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var p=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),new double3(1201308,0,0),
                vehicle:VehiclePlan.Compile(VehicleDrawing.Decode(w.Drawing.Encode())));
            var o=p.Orders;o.Ignition=true;
            p.Command(Date(0),o);
            Assert.True(p.Advance(Date(7),400));
            return p;
        }

        [Test] public void IdentifyPresetFromSavedCommandsInsteadOfLastButton()
        {
            var w=RadialShip();
            Assert.AreEqual(VehicleWorkshop.Pattern.Structure,w.LaunchPattern());
            w.LaunchOrder(false,false);
            Assert.AreEqual(VehicleWorkshop.Pattern.Sequential,w.LaunchPattern());
            w.LaunchOrder(true,false);
            Assert.AreEqual(VehicleWorkshop.Pattern.Parallel,w.LaunchPattern());
            w.LaunchOrder(true,true);
            Assert.AreEqual(VehicleWorkshop.Pattern.Transfer,w.LaunchPattern());
            w.MoveActions(new[]{5},3,true);
            Assert.AreEqual(VehicleWorkshop.Pattern.Custom,w.LaunchPattern());
            w.History(false);
            Assert.AreEqual(VehicleWorkshop.Pattern.Transfer,w.LaunchPattern());
        }

        [Test] public void TurningLinkedRailsChangesBearingWithoutBreakingTangency()
        {
            var w=RadialShip();
            w.Selected=10;
            var q=UnityEngine.Quaternion.AngleAxis(47,UnityEngine.Vector3.up);
            var centre=w.Drawing.Find(7).position;
            var previous=w.Drawing;
            Assert.True(w.TurnAroundTank(q));
            foreach(var p in previous.parts.Where(p=>p.id>=9))
                Assert.Less((w.Drawing.Find(p.id).position-centre-q*(p.position-centre)).magnitude,.0001f);
            Assert.AreEqual(3,VehiclePlan.Compile(w.Drawing).Stages.Count);
            w.History(false);
            Assert.AreSame(previous,w.Drawing);
        }

        [Test] public void DelayedIgnitionCoastsThenBurns()
        {
            var w=Ship();
            w.MoveActions(new[]{5},2,true);
            w.MoveActions(new[]{2},4,true);
            var s=LaunchSequence(w);
            Assert.AreEqual(1,s.NextEvent);
            Assert.True(s.ExecuteEvent(Date(7)));
            Assert.True(s.Motor.Waiting);
            Assert.AreEqual(2,s.NextEvent);
            Assert.False(s.Stage(Date(7)));
            Assert.True(s.Advance(Date(9),150));
            Assert.AreEqual(3850,s.Motor.Fuel);
            Assert.Zero(s.Thrust);
            Assert.False(s.ExecuteEvent(Date(7)));
            Assert.True(s.ExecuteEvent(Date(9)));
            Assert.False(s.Motor.Waiting);
            Assert.True(s.Advance(Date(10),100));
            Assert.Greater(s.Thrust,0);
            Assert.Less(s.Motor.Fuel,3850);
            Assert.AreEqual(3,s.NextEvent);
            Assert.True(s.ExecuteEvent(Date(10)));
            Assert.True(s.Recovery.Detached);
            Assert.True(s.Recovery.Manual);
            Assert.AreEqual(4,s.NextEvent);
            Assert.True(s.ExecuteEvent(Date(10)));
            Assert.False(s.Recovery.Manual);
            Assert.AreEqual(-1,s.NextEvent);
            s.ChuteCommand(true,true);
            Assert.AreEqual(-1,s.NextEvent,"a manual request cannot replay a consumed event");
            s.Rewind();
            Assert.AreEqual(0,s.NextEvent);
        }

        [Test] public void ParallelCoreFeedsFromBoostersThenTransfersToMain()
        {
            var w=RadialShip();
            Assert.True(w.MoveActions(new[]{8},0));
            var s=LaunchSequence(w);
            Assert.AreEqual(3,s.Stack.Engines.Count);
            Assert.True(s.Stack.Crossfeed);
            Assert.AreEqual(420,s.Engine.Flow,1e-8);
            Assert.AreEqual(31500,s.Stack.Capacity);
            var spool=s.Motor.Spool;
            double prior=s.Motor.Mass.Mass;
            Assert.True(s.ExecuteEvent(Date(7)));
            Assert.AreEqual(1,s.Stack.Engines.Count);
            Assert.AreEqual(spool,s.Motor.Spool);
            Assert.AreEqual(15750,s.Motor.Fuel);
            Assert.AreEqual(prior,s.Motor.Mass.Mass+s.DiscardedKg,1e-7);
        }

        [Test] public void RemainingBudgetUsesCurrentTanksWithoutSpendingThem()
        {
            var w=RadialShip();
            w.LaunchOrder(true,true);
            var p=LaunchSequence(w);
            var installed=p.Vehicle;
            var atStart=installed.Budgets[0];
            var m=p.Motor;
            var pending=installed.Forecast(0,m);
            Assert.AreEqual(m.Mass.Mass,pending[0].StartMass,1e-6);
            Assert.Less(pending[0].Vacuum,atStart.Vacuum);
            Assert.Greater(pending[0].VacuumTwr,pending[0].Twr);
            Assert.AreEqual(3,pending[0].Running.Count);
            Assert.AreEqual(1,pending[1].Running.Count);
            Assert.AreEqual(atStart.Seconds-6.45,pending[0].Seconds,.0001);
            Assert.AreEqual(m.Fuel,p.Motor.Fuel);
            Assert.True(p.ExecuteEvent(Date(7)));
            var left=installed.Forecast(p.StageIndex,p.Motor);
            Assert.AreEqual(2,left.Count);
            Assert.AreEqual(p.Motor.Mass.Mass,left[0].StartMass,1e-6);
            Assert.AreEqual(installed.Budgets[1].Seconds,left[0].Seconds,.0001);
        }

        [Test] public void SeparateManifoldsDropOnlyActualRemainingMass()
        {
            var w=RadialShip();
            w.Selected=9;
            w.ToggleFeed();
            Assert.True(w.MoveActions(new[]{8},0));
            var p=LaunchSequence(w);
            var m=p.Motor;
            Assert.False(m.Feed.FeedingAcross);
            double consumed=(7-.55)*140;
            Assert.AreEqual(15750-consumed,m.Feed.Remaining(7,m.Fuel),.0001);
            Assert.AreEqual(31500-2*consumed,m.Feed.Supply(0,m.Fuel),.0001);
            double mass=m.Mass.Mass;
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.AreEqual(15750-consumed,p.Motor.Fuel,.0001);
            Assert.AreEqual(mass,p.Motor.Mass.Mass+p.DiscardedKg,1e-7);
            Assert.AreEqual(140,p.Engine.Flow,.0001);
            Assert.AreEqual(1,p.Motor.Spool);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DryBoostersLeaveTheCoreRunning(bool automatic)
        {
            var w=RadialShip();
            w.Selected=9;w.ToggleFeed();
            if(automatic)w.ToggleAutomatic();
            w.Selected=11;w.SetFill(-.92f);
            w.MoveActions(new[]{8},0);
            var p=LaunchSequence(w);
            Assert.AreEqual(420,p.Engine.Flow);
            Assert.True(p.Advance(Date(12),350));
            Assert.AreEqual(140,p.Engine.Flow);
            Assert.Greater(p.Thrust,400000);
            Assert.AreEqual(1,p.Motor.Feed.Engines.Count);
            Assert.AreEqual(15750-(12-.55)*140,p.Motor.Feed.Remaining(7,p.Motor.Fuel),.0001);
            Assert.AreEqual(automatic?1:0,p.StageIndex);
            if(!automatic)
            {
                Assert.Zero(p.Motor.Feed.Supply(0,p.Motor.Fuel));
                Assert.True(p.ExecuteEvent(Date(12)));
                Assert.AreEqual(1,p.StageIndex);
                Assert.AreEqual(1,p.Motor.Spool);
            }
        }

        [Test] public void IgniteCoreInFlightWithoutDroppingHardware()
        {
            var w=RadialShip();
            w.Selected=9;w.ToggleFeed();
            w.Selected=8;w.SetThrust(70);
            Assert.True(w.MoveActions(new[]{8},1,true));
            var p=LaunchSequence(w);
            Assert.AreEqual(280,p.Engine.Flow);
            var before=p.Motor.Mass;
            Assert.AreEqual(1,p.NextEvent);
            Assert.False(p.Stage(Date(7)));
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.AreEqual(0,p.StageIndex);
            Assert.AreEqual(378,p.Engine.Flow,.0001);
            Assert.AreEqual(before.Mass,p.Motor.Mass.Mass,.000001);
            Assert.AreEqual(before.Centre,p.Motor.Mass.Centre,.000001);
            Assert.True(p.Advance(Date(8),100));
            Assert.AreEqual(15750-98,p.Motor.Feed.Remaining(7,p.Motor.Fuel),.0001);
            Assert.AreEqual(2,p.NextEvent);
            Assert.True(p.ExecuteEvent(Date(8)));
            Assert.AreEqual(1,p.StageIndex);
            Assert.AreEqual(98,p.Engine.Flow,.0001);
            Assert.AreEqual(15750-98,p.Motor.Fuel,.0001);
        }

        [Test] public void ReprogramAfterLaunchKeepsConsumedFuelAndLocksPrefix()
        {
            var w=Ship();
            var p=LaunchSequence(w);
            var position=p.Working.Position;
            var fuel=p.Motor.Fuel;
            var revision=p.Revision;
            w.MoveActions(new[]{5},2,true);
            Assert.False(p.Reprogram(Date(6),w.Drawing,out _));
            Assert.AreEqual(revision,p.Revision);
            Assert.True(p.Reprogram(Date(7),w.Drawing,out string reason),reason);
            Assert.AreEqual(position,p.Working.Position);
            Assert.AreEqual(fuel,p.Motor.Fuel,.000001);
            Assert.Greater(p.Revision,revision);
            w.MoveEvent(0,1);
            Assert.False(p.Reprogram(Date(7),w.Drawing,out reason));
            Assert.That(reason,Does.Contain("выполнена"));
            w.History(false);
            w.Drawing.Find(7).fill=.2f;
            Assert.False(p.Reprogram(Date(7),w.Drawing,out reason));
            Assert.AreEqual(fuel,p.Motor.Fuel,.000001);
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.True(p.Motor.Waiting);
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.False(p.Motor.Waiting);
        }

        [TestCase(0f)]
        [TestCase(.32f)]
        [TestCase(-2.01f)]
        public void FourWayStagingReleasesOppositePairsWithoutChangingGeometry(float height)
        {
            var w=Ship();w.Selected=7;
            int mount=w.Add(ModuleKind.Radial,Mount.Side,4,36,height:height);
            w.Add(ModuleKind.TankS,Mount.Side);
            w.Add(ModuleKind.MotorS);
            w.LaunchOrder(true,true);
            Assert.AreEqual(mount+2,w.Opposite(mount));
            Assert.True(w.SplitPair(mount));
            Assert.False(w.SplitPair(mount));
            var p=LaunchSequence(w);
            Assert.AreEqual(5,p.Motor.Feed.Engines.Count);
            Assert.AreEqual(4,p.Vehicle.Stages.Count);
            Assert.AreEqual(2,p.Vehicle.Sequence.Group(mount).Count);
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.AreEqual(3,p.Motor.Feed.Engines.Count);
            Assert.AreEqual(14,p.Stack.Parts.Count);
            Assert.True(p.Advance(Date(8),100));
            Assert.True(p.ExecuteEvent(Date(8)));
            Assert.AreEqual(1,p.Motor.Feed.Engines.Count);
            Assert.AreEqual(8,p.Stack.Parts.Count);
            Assert.AreEqual(15750,p.Motor.Fuel);
        }

        [Test] public void SimultaneousAxialAndRadialCutExecutesOnlyOnce()
        {
            var w=RadialShip();
            w.LaunchOrder(true,false);
            var pair=new StageSequence(w.Drawing).Group(9);
            w.MoveActions(pair,2);
            w.CompactEvents();
            var p=LaunchSequence(w);
            var prior=p.Motor;
            Assert.AreEqual(2,p.Vehicle.Stages.Count);
            Assert.AreEqual(3,p.Motor.Feed.Engines.Count);
            Assert.AreEqual(15750-(7-.55)*140,prior.Feed.Remaining(7,prior.Fuel),.00001);
            Assert.True(p.ExecuteEvent(Date(7)));
            Assert.AreEqual(1,p.StageIndex);
            Assert.AreEqual(5,p.Stack.Parts.Count);
            Assert.AreEqual(3850,p.Motor.Fuel);
            Assert.AreEqual(1,p.Stack.Engines.Count);
            Assert.AreEqual(prior.Mass.Mass,p.Motor.Mass.Mass+p.DiscardedKg,1e-6);
            Assert.AreEqual(p.Vehicle.PodRow,p.NextEvent);
        }

        [Test] public void MixedBoostersOnOneCommandCanBurnOutAtDifferentTimes()
        {
            var w=RadialShip();w.Selected=7;
            int mount=w.Add(ModuleKind.Radial,Mount.Side,2,110,height:-1);
            w.Add(ModuleKind.TankS,Mount.Side);
            w.SetFill(-.90f);
            w.Add(ModuleKind.MotorS);
            w.LaunchOrder(true,false);
            var p=LaunchSequence(w);
            Assert.AreEqual(5,p.Motor.Feed.Engines.Count);
            Assert.True(p.Advance(Date(15),480));
            var m=p.Motor;
            Assert.AreEqual(3,m.Feed.Engines.Count);
            Assert.AreEqual(420,p.Engine.Flow,.0001);
            Assert.Zero(m.Feed.Remaining(mount+2,m.Fuel));
            Assert.AreEqual(15750-(15-.55)*140,m.Feed.Remaining(7,m.Fuel),.0001);
        }

        [Test] public void TwoIndependentPairsMaySwapReleaseOrder()
        {
            var w=RadialShip();
            w.Selected=7;
            var mount=w.Add(ModuleKind.Radial,Mount.Side,2,110,height:-1);
            w.Add(ModuleKind.TankS,Mount.Side);
            w.Add(ModuleKind.MotorS);
            var order=new StageSequence(w.Drawing);
            var group=order.Group(mount);
            Assert.AreEqual(2,group.Count);
            Assert.True(w.MoveActions(group,1,true));
            var plan=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(4,plan.Stages.Count);
            Assert.AreEqual(7700,plan.Stages[0].Capacity);
            Assert.AreEqual(31500,plan.Stages[1].Capacity);
            Assert.AreEqual(4,plan.Stages[0].Engines.Count);
            Assert.True(w.MoveEvent(1,2));
            Assert.AreEqual(3,VehiclePlan.Compile(w.Drawing).Stages[1].Engines.Count);
            w.MoveActions(new[]{8},2);
            var reversed=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(31500,reversed.Stages[0].Capacity);
            Assert.AreEqual(7700,reversed.Stages[1].Capacity);
        }

        CelestialSystem system;
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        ProbeFlight Launch(bool automatic=false,bool shield=true)
        {
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var date=Date(0);
            var p=ProbeFlight.OnPad(date,system.Index("elyria"),new RecoveryTests.Sphere(),new double3(1201308,0,0),
                vehicle:VehiclePlan.Compile(Ship(automatic,shield).Drawing));
            Assert.AreEqual(p.Motor.Mass.Centre,p.Local.Position.x-1201308,.0001);
            Assert.False(p.Stage(date));
            var orders=p.Orders;orders.Ignition=true;
            p.Command(date,orders);
            return p;
        }

        [Test] public void CutConservesMassAndMomentum()
        {
            var p=Launch();
            Assert.True(p.Advance(Date(4)));
            Assert.True(p.Motor.Released);
            var start=p.Working;
            double m=p.State.Kilograms;
            Assert.True(p.Stage(Date(4)));
            Assert.AreEqual(1,p.StageIndex);
            Assert.AreEqual(3850,p.Motor.Fuel);
            Assert.AreEqual(34,p.Engine.Flow);
            double kg=p.State.Kilograms;
            Assert.AreEqual(m,kg+p.DiscardedKg,1e-7);
            Assert.Less(math.distance((p.Working.Position*kg+p.Discard.Position*p.DiscardedKg)/m,start.Position),1e-7);
            Assert.Less(math.distance((p.Working.Velocity*kg+p.Discard.Velocity*p.DiscardedKg)/m,start.Velocity),1e-8);
            Assert.False(p.Stage(Date(4)));
            Assert.True(p.Advance(Date(6)));
            Assert.Greater(p.Thrust,0);
            Assert.Less(p.Motor.Fuel,3850);
            Assert.True(p.Stage(Date(6),true));
            Assert.True(p.Recovery.Detached);
            Assert.AreEqual(1250,p.State.Kilograms);
            Assert.True(p.Advance(Date(8)));
            Assert.AreEqual(ReturnPhase.Entry,p.Recovery.Phase);
            p.Rewind();
            Assert.AreEqual(0,p.StageIndex);
            Assert.AreEqual(15750,p.Motor.Fuel);
        }

        [Test] public void ShieldIsOptionalButNeedsTheCapsuleSocket()
        {
            var w=Ship(false,false);
            var unprotected=VehiclePlan.Compile(w.Drawing);
            Assert.AreEqual(0,unprotected.Ablator);
            var equipped=VehiclePlan.Compile(Ship().Drawing);
            Assert.AreEqual(18,equipped.Ablator);
            Assert.AreEqual(18,equipped.Stages[0].MassAt(15750).Mass-unprotected.Stages[0].MassAt(15750).Mass);
            w.Selected=3;
            w.Add(ModuleKind.Shield,Mount.Side);
            Assert.Throws<FormatException>(()=>VehiclePlan.Compile(w.Drawing));
            var p=Launch(false,false);
            Assert.True(p.Advance(Date(7),400));
            Assert.True(p.Stage(Date(7),true));
            Assert.AreEqual(0,p.Recovery.Shield);
            Assert.True(p.Recovery.Bare);
            Assert.AreEqual(1232,p.State.Kilograms);

            var bare=p.Recovery;
            var protectedPod=new RecoveryState{Shield=18};
            var x=ThermalState.Initial;
            var y=x;
            for(int i=0;i<1500;i++)
            {
                x=bare.Heat(x,350000,250,1,.02);
                y=protectedPod.Heat(y,350000,250,1,.02);
            }
            Assert.Less(y.Core,x.Core);
            Assert.Less(protectedPod.Shield,18);
            Assert.Greater(protectedPod.Shield,0);
        }

        [TestCase(0,12)][TestCase(3,12)][TestCase(-4,12)][TestCase(-2,115)][TestCase(1,173)]
        public void ModularCapsuleFloatsAfterDriftingSplash(double drift,double tilt)
        {
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var p=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere{Water=true},
                new double3(1200008,0,0),vehicle:VehiclePlan.Compile(Ship().Drawing));
            var m=new MotorState{Released=true};
            var axes=p.State.Attitude;
            var velocity=p.Working.Velocity-axes.c2*4.85+axes.c0*drift;
            math.sincos(math.radians(tilt),out double sin,out double cos);
            var pose=math.mul(axes,new double3x3(cos,0,sin,0,1,0,-sin,0,cos));
            var point=p.Working.Position-axes.c2*(p.Motor.Mass.Centre+6.84);
            var x=new AirNode(point,velocity,pose,p.AirState.Spin,ThermalState.Initial);
            var r=new RecoveryState{DiscardMass=1700,Shield=18,Phase=ReturnPhase.Descent};
            var orders=p.Orders;orders.Clamp=false;
            p.ResumePowered(Date(0),default,0,1,PhysicsMode.Active,x,m,orders,ContactPhase.Free,default,r);
            Assert.True(p.Advance(Date(24),1400));
            Assert.AreEqual(ReturnPhase.Floating,p.Recovery.Phase,
                $"depth {p.Recovery.Depth:F3} up {math.dot(p.State.Attitude.c2,math.normalize(p.Working.Position)):F4} v {math.length(p.Local.Velocity):F3} spin {math.length(p.AirState.Spin):F4} hull {p.Recovery.Hull.Damage:F4}");
            Assert.Greater(p.Recovery.Depth,.1);
            Assert.Less(p.Recovery.Depth,.8);
            Assert.Less(math.length(p.Local.Velocity),.18);
        }

        // Same signed terrain profile and rotating launch reference as Venets.
        // Fine PhysX on the real island is separately exercised by Player.
        sealed class Coast:IContactSurface,ISeaLevel,ISeabed
        {
            public double BedHeight(double3 n)
            {
                var q=VenetsRelief.Project(math.normalize(n));
                return VenetsRelief.Bed(q.x,q.y);
            }
            public bool Ocean(double3 n)=>BedHeight(n)<=0;
            public double SurfaceHeight(double3 n)=>math.max(BedHeight(n),0);
            public double SurfaceDistance(double3 p)=>math.length(p)-1200000-SurfaceHeight(p);
            public double3 SurfaceNormal(double3 p)
            {
                var q=VenetsRelief.Project(math.normalize(p));
                double B(double x,double y)=>VenetsRelief.Bed(q.x+x,q.y+y);
                return math.normalize(p/math.length(p)-VenetsRelief.Basis.c0*(B(.5,0)-B(-.5,0))-
                    VenetsRelief.Basis.c2*(B(0,.5)-B(0,-.5)));
            }
            public bool Prepare(double3 a,double3 b,double radius,bool fine)=>true;
            public bool Raycast(double3 p,double3 direction,double length,out GroundHit hit)
            {
                hit=new GroundHit(SurfaceDistance(p),SurfaceNormal(p));
                return hit.Distance>=0 && hit.Distance<=length;
            }
            public bool Sweep(double3 a,double3 b,double radius,out GroundHit hit){hit=default;return false;}
        }

        [TestCase(9)][TestCase(12)][TestCase(15)][TestCase(18)]
        public void VenetsRecoveryProfile(int abort)
        {
            system??=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot At(decimal t)=>Date(-16068m+t);
            var ground=new Coast();
            var point=VenetsRelief.Up*1200027+math.mul(VenetsRelief.Basis,
                new double3(316,(float)VenetsRelief.Local(316,344)+2.45f,344));
            var p=ProbeFlight.OnPad(At(0),system.Index("elyria"),ground,point,
                vehicle:VehiclePlan.Compile(RadialShip().Drawing));
            p.Command(At(0),p.Orders,LaunchPhase.Climb);
            Assert.True(p.Advance(At(6),400));Assert.True(p.Stage(At(6)));
            if(abort>9){Assert.True(p.Advance(At(9),200));Assert.True(p.Stage(At(9)));}
            Assert.True(p.Advance(At(abort),500));Assert.True(p.Stage(At(abort),true));
            double first=double.NaN,peak=0;
            for(int t=abort+1;t<=550 && !p.Recovery.Success;t++)
            {
                Assert.True(p.Advance(At(t),100));
                peak=math.max(p.Clearance,peak);
                if(p.Recovery.ImpactImpulse>0 && double.IsNaN(first))first=ground.BedHeight(p.Local.Position);
                if(p.Recovery.Phase==ReturnPhase.Failed)break;
            }
            double bed=ground.BedHeight(p.Local.Position);
            var proj=VenetsRelief.Project(math.normalize(p.Local.Position));
            var info=$"abort={abort}, apex={peak:F2}, firstBed={first:F2}, bed={bed:F2}, x={proj.x:F2}, z={proj.y:F2}, elapsed={p.Elapsed}, phase={p.Recovery.Phase}, altitude={math.length(p.Local.Position)-1200000:F2}";
            TestContext.WriteLine(info);
            Assert.True(p.Recovery.Success,info);
            Assert.AreEqual(ReturnPhase.Floating,p.Recovery.Phase);
            Assert.Greater(math.length(p.Local.Position),1200000);
            if(abort==12)Assert.Less(first,-10,info);
        }

        [Test] public void AbortToParachuteAndTouchDown()
        {
            var p=Launch();
            Assert.True(p.Advance(Date(7),400));
            Assert.True(p.Stage(Date(7)));
            Assert.True(p.Advance(Date(12),300));
            Assert.True(p.Stage(Date(12),true));
            Assert.AreEqual(1250,p.Recovery.Mass);
            double peak=0,maxAltitude=0;
            for(int t=13;t<=360 && !p.Recovery.Success;t++)
            {
                Assert.True(p.Advance(Date(t),128),"advance "+t);
                peak=math.max(peak,p.Recovery.Main.Fill);
                maxAltitude=math.max(maxAltitude,p.Clearance);
                if(p.Recovery.Phase==ReturnPhase.Failed)break;
            }
            TestContext.WriteLine($"Apex above ground {maxAltitude:F1} m; main {peak:P1}; impact {p.Recovery.ImpactEnergy:F0} J; {p.Recovery.Phase}");
            Assert.Greater(peak,.8);
            Assert.AreEqual(ReturnPhase.Landed,p.Recovery.Phase);
            Assert.False(p.Recovery.Hull.Failed);
        }

        [Test] public void AutomaticCutIndependentOfFrames()
        {
            var a=Launch(true);var b=Launch(true);
            Assert.True(a.Advance(Date(10),600));
            for(int i=1;i<=200;i++)Assert.True(b.Advance(Date(i*.05m)));
            Assert.AreEqual(1,a.StageIndex);
            Assert.AreEqual(a.CutInstant,b.CutInstant);
            Assert.AreEqual(a.Motor.Fuel,b.Motor.Fuel);
            Assert.Less(math.distance(a.Working.Position,b.Working.Position),.00001);
        }
    }
}

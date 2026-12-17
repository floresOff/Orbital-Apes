using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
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

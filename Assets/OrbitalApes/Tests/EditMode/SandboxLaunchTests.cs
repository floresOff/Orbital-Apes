using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class SandboxLaunchTests
    {
        CelestialSystem system;
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [OneTimeSetUp] public void Catalogue()=>system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);

        ProbeFlight Launch(VehiclePlan plan,decimal t=7)
        {
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:plan);
            var order=sim.Orders;
            order.Ignition=true;
            sim.Command(Date(0),order);
            Assert.True(sim.Advance(Date(t),500));
            Assert.True(math.all(math.isfinite(sim.Local.Position)));
            return sim;
        }

        static VehicleWorkshop Sat()
        {
            var w=new VehicleWorkshop();
            int id=w.Add(K.FlightComputer);
            w.Add(K.Observatory,Mount.Top);
            w.Selected=id;
            w.Add(K.Decoupler);
            w.Add(K.TankS);
            w.Add(K.MotorS);
            return w;
        }

        [Test] public void AxialGeometryAndControls()
        {
            var w=Sat();
            var computer=w.Drawing.Find(1);
            Assert.True(computer.Spec.Control);
            Assert.Zero(computer.Spec.Seats);
            Assert.False(computer.Spec.Instrument);
            Assert.True(computer.Spec.Accepts(PartSpec.Get(K.PanCamera)));
            Assert.False(computer.Spec.Accepts(PartSpec.Get(K.Observatory)));
            Assert.Less(Vector3.Distance(computer.Top,w.Drawing.Find(2).Bottom),1e-5);
            w.Selected=2;
            w.Root();
            var plan=VehiclePlan.Prepare(w.Drawing);
            Assert.IsFalse(plan.Crewed);
            Assert.AreEqual(2,plan.Sequence.Count);
            Assert.AreEqual(2,plan.Stages.Count);
            Assert.AreEqual(422,plan.Budgets.Last().StartMass,1e-8);
            Assert.Zero(plan.Budgets.Last().Vacuum);
            Assert.Zero(plan.Stages.Last().Engines.Count);
            Assert.AreEqual(24,ScienceSpec.For(K.FlightComputer).Slots);
            Assert.AreEqual(72*3600,ScienceSpec.For(K.FlightComputer).BatteryJ);
        }

        [Test] public void DetachSatelliteAndKeepOnlyTheRealHardware()
        {
            var plan=VehiclePlan.Prepare(Sat().Drawing);
            var sim=Launch(plan);
            Assert.True(sim.Motor.Released);
            Assert.False(sim.Stage(Date(7),true));
            Assert.False(sim.BeginReturn(Date(7)));
            var prior=sim.Motor.Mass.Mass;
            var momentum=sim.Working.Velocity*prior;
            Assert.True(sim.ExecuteEvent(Date(7)));
            Assert.True(sim.IsSatellite);
            Assert.Zero(sim.Thrust);
            Assert.False(sim.Orders.Ignition);
            Assert.AreEqual(-1,sim.NextEvent);
            Assert.AreEqual(422,sim.Motor.Mass.Mass,1e-8);
            Assert.AreEqual(prior,sim.Motor.Mass.Mass+sim.DiscardedKg,1e-8);
            Assert.Less(math.length(momentum-sim.Working.Velocity*422-sim.Discard.Velocity*sim.DiscardedKg),1e-6);
            Assert.False(sim.ExecuteEvent(Date(7)));
            var order=sim.Orders;
            order.Throttle=1;order.Ignition=true;
            sim.Command(Date(7),order);
            Assert.True(sim.Advance(Date(8),75));
            Assert.Zero(sim.Thrust);
            Assert.False(sim.Orders.Ignition);
            Assert.AreEqual(422,sim.State.Kilograms,1e-8);
            Assert.True(math.all(math.isfinite(sim.State.Attitude.c2)));
        }

        [TestCase(K.Cabin)] [TestCase(K.FlightComputer)] [TestCase(K.TankS)]
        [TestCase(K.MotorS)] [TestCase(K.PanCamera)] [TestCase(K.Chute)]
        public void SinglePartIsAValidTestStand(K kind)
        {
            var w=new VehicleWorkshop();
            w.Add(kind);
            var p=VehiclePlan.Prepare(w.Drawing);
            Assert.AreEqual(0,p.LaunchTwr);
            Assert.Zero(p.DeltaV);
            var sim=Launch(p,.5m);
            Assert.False(sim.Motor.Released);
            Assert.Zero(sim.Thrust);
            Assert.AreEqual(w.Active.Fuel+w.Active.Spec.Dry,sim.Motor.Mass.Mass,1e-6);
            Assert.AreEqual(-1,sim.NextEvent);
        }

        [Test] public void UnpoweredObservatoryAimsBothWaysInVacuum()
        {
            var sim=Launch(VehiclePlan.Prepare(Sat().Drawing));
            Assert.True(sim.ExecuteEvent(Date(7)));
            var prior=sim.State.Attitude;
            var order=sim.Orders;
            var host=system[system.Index("elyria")];
            var node=new AirNode(new double3(1550000,0,0),
                new double3(0,0,math.sqrt(host.Mu/1550000)),prior,double3.zero,sim.AirState.Heat);
            Assert.AreEqual(0,sim.Engine.Flow);
            AirNode Slew(double angle)
            {
                var goal=math.mul(prior,new double3x3(math.cos(angle),0,math.sin(angle),
                    0,1,0,-math.sin(angle),0,math.cos(angle)));
                order.Hold=goal;
                order.Assist=Sas.Hold;
                var burn=new Burn(sim.Engine,sim.Motor,order,goal.c2,0,.02);
                var state=node;
                for(int i=0;i<220;i++)
                    state=state.Integrate(host,SimulationInstant.FromSeconds(7+i*.02m),.02,
                        sim.Aircraft,sim.Motor.Mass.Mass,burn);
                Assert.That(math.distance(goal.c2,state.Axes.c2),Is.LessThan(.001));
                return state;
            }
            var positive=Slew(.15);
            var negative=Slew(-.15);
            Assert.That(math.distance(positive.Axes.c2,negative.Axes.c2),Is.GreaterThan(.28));
            Assert.That(math.distance(positive.Velocity,negative.Velocity),Is.LessThan(1e-8));
        }

        [Test] public void TrackingRatesMatchIndependentBarycentricDifferences()
        {
            var position=new double3(1450000,280000,0);
            var velocity=new double3(-240,1220,2730);
            var ship=new Cartesian(position,velocity);
            // All 225 cases, including nadir, satellites and parent-to-parent paths.
            foreach(var t in new[]{-735.18m,0m,5178m})
            {
                var date=Date(t);
                for(int i=0;i<system.Count;i++)
                    for(int j=0;j<system.Count;j++)
                    {
                        var track=new BodyTracking(system,i,j,date.Instant,ship);
                        double3 p=date[j].Position-date[i].Position-position;
                        double3 v=date[j].Velocity-date[i].Velocity-velocity;
                        Assert.That(math.distance(math.normalize(p),track.Direction),Is.LessThan(1e-10));
                        var angular=math.cross(p,v)/math.lengthsq(p);
                        Assert.That(math.distance(angular,track.AngularVelocity),Is.LessThan(2e-13));
                    }
            }
        }

        [Test] public void AttitudeDirectionsUseTheDisplayedFrameAndKeepExistingSaveIds()
        {
            Assert.AreEqual(7,(int)Sas.Track);
            var earth=system.Index("elyria");
            var snapshot=Date(-381.25m);
            var body=snapshot[earth].Rotation;
            foreach(var ray in new[]{new double3(1,2,-3),body.Axes.c1,-body.Axes.c1})
            {
                var up=math.normalize(ray);
                var p=up*1207000;
                var parked=math.cross(body.Spin,p);
                var pad=new SteeringBasis(body,new Cartesian(p,parked));
                Assert.False(pad.HasSurfaceCourse);
                Assert.AreEqual(up,pad.Direction(Sas.SurfacePrograde,up));
                var raw=pad.East*180+pad.North*35+up*70;
                var inertial=raw+parked;
                var basis=new SteeringBasis(body,new Cartesian(p,inertial));
                Assert.True(basis.HasSurfaceCourse);
                void Points(Sas a,Sas b,double3 target)
                {
                    Assert.Less(math.distance(basis.Direction(a,up),math.normalize(target)),1e-10,a.ToString());
                    Assert.Less(math.distance(basis.Direction(b,up),-math.normalize(target)),1e-10,b.ToString());
                }
                Points(Sas.SurfacePrograde,Sas.SurfaceRetrograde,raw);
                Points(Sas.Prograde,Sas.Retrograde,inertial);
                Points(Sas.Vertical,Sas.Nadir,up);
                Points(Sas.North,Sas.South,math.cross(up,pad.East));
                Points(Sas.Normal,Sas.AntiNormal,math.cross(p,inertial));
                Points(Sas.Radial,Sas.RadialIn,math.cross(inertial,math.cross(p,inertial)));
                Assert.Greater(math.dot(basis.Radial,up),0);
            }
        }

        [TestCase(Sas.South),TestCase(Sas.North),TestCase(Sas.RadialIn),TestCase(Sas.AntiNormal)]
        public void AttitudeShortcutProducesPhysicalTorque(Sas target)
        {
            var sim=Launch(VehiclePlan.Prepare(Sat().Drawing));
            var prior=sim.State.Attitude.c2;
            var basis=new SteeringBasis(Date(7)[sim.State.Primary].Rotation,sim.Working);
            var aim=basis.Direction(target,prior);
            var order=sim.Orders;
            order.Assist=target;
            order.Ignition=false;
            sim.Command(Date(7),order);
            Assert.AreEqual(prior,sim.State.Attitude.c2);
            Assert.True(sim.Advance(Date(7.7m),120));
            Assert.Greater(math.dot(sim.State.Attitude.c2,aim),math.dot(prior,aim)+1e-7);
        }

        [Test] public void TrackingRejectsInvalidOpticsOrBodyBeforeChangingOrders()
        {
            var sim=Launch(VehiclePlan.Prepare(Sat().Drawing));
            var previous=sim.Orders;
            var order=previous;
            order.Assist=Sas.Track;
            order.TargetBody=system.Index("phobris");
            Assert.Throws<ArgumentException>(()=>sim.Command(Date(7),order));
            order.Bore=new double3(0,0,1);
            order.TargetBody=system.Count;
            Assert.Throws<ArgumentException>(()=>sim.Command(Date(7),order));
            Assert.AreEqual(previous,sim.Orders);
        }

        [Test] public void ReleasedComputerCanAimATelescopeWithNoEngine()
        {
            var sim=Launch(VehiclePlan.Prepare(Sat().Drawing));
            Assert.True(sim.ExecuteEvent(Date(7)));
            var prior=sim.State.Attitude;
            var order=sim.Orders;
            var desired=math.mul(prior,new double3x3(math.cos(.15),0,math.sin(.15),
                0,1,0,-math.sin(.15),0,math.cos(.15)));
            order.Hold=desired;
            order.Assist=Sas.Hold;
            sim.Command(Date(7),order);
            Assert.AreEqual(prior.c2,sim.State.Attitude.c2,"No snap");
            Assert.True(sim.Advance(Date(7.5m),40));
            Assert.True(sim.IsSatellite);
            Assert.AreEqual(0,sim.Thrust);
            Assert.That(math.dot(sim.State.Attitude.c2,desired.c2),
                Is.GreaterThan(math.dot(prior.c2,desired.c2)+.0001),"Closed-loop steering");
        }

        [Test] public void WeakMotorFiresWithoutMagicLift()
        {
            var w=new VehicleWorkshop();
            w.Add(K.Cabin);w.Add(K.TankL);w.Add(K.MotorS);
            var p=VehiclePlan.Prepare(w.Drawing);
            Assert.That(p.LaunchTwr,Is.InRange(.1,.99));
            var sim=Launch(p);
            Assert.False(sim.Motor.Released);
            Assert.Greater(sim.Thrust,0);
            Assert.Less(sim.Motor.Fuel,p.Stages[0].Capacity);
            Assert.IsNotEmpty(p.Advisory);
        }

        [Test] public void MissingChuteAndShieldStayMissingAfterAbort()
        {
            var w=new VehicleWorkshop();
            w.Add(K.Cabin);w.Add(K.TankS);w.Add(K.MotorS);
            var sim=Launch(VehiclePlan.Prepare(w.Drawing));
            Assert.True(sim.Motor.Released);
            Assert.True(sim.Stage(Date(7),true));
            Assert.True(sim.Recovery.Detached);
            Assert.Zero(sim.Recovery.Shield);
            Assert.AreEqual(1142,sim.Recovery.Mass,1e-9);
            Assert.AreEqual(-1,sim.NextEvent);
            sim.ChuteCommand(true,true);
            Assert.False(sim.Recovery.Request);
            Assert.True(sim.Advance(Date(8),80));
            Assert.False(sim.Recovery.Main.Active || sim.Recovery.Drogue.Active);
        }

        [Test] public void NoAutomaticPairOrFuelInventionForRadialMotor()
        {
            var w=new VehicleWorkshop();
            w.Add(K.Cabin);
            int tank=w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Selected=tank;
            w.Add(K.Radial,Mount.Side);
            w.Add(K.TankS,Mount.Side);
            w.Add(K.MotorS);
            var plan=VehiclePlan.Prepare(w.Drawing);
            Assert.AreEqual(6,plan.Stages[0].Parts.Count);
            Assert.AreEqual(2,plan.Stages.Count);
            Assert.AreEqual(3850,plan.InitialFeed.Capacity,1e-8);
            Assert.AreEqual(3850,plan.InitialFeed.Remaining(tank,plan.InitialFeed.Capacity),1e-8);
            Assert.IsNotEmpty(plan.Advisory);
            Assert.IsTrue(math.isfinite(plan.DeltaV));
        }

        [Test] public void WarningsDoNotEditTheDrawingOrDisableIntegrityChecks()
        {
            var w=Sat();
            var json=w.Drawing.Encode();
            VehiclePlan.Prepare(w.Drawing);
            Assert.AreEqual(json,w.Drawing.Encode());
            w.Drawing.Find(1).parent=2;
            Assert.Throws<FormatException>(()=>VehiclePlan.Prepare(w.Drawing));
            Assert.Throws<FormatException>(()=>VehiclePlan.Prepare(new VehicleDrawing()));
        }
    }
}

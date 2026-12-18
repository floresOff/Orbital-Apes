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
        CelestialSystem system;
        int home;
        CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));

        [OneTimeSetUp] public void Load()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            home=system.Index("elyria");
        }

        static VehicleWorkshop Ship(bool pair=false,bool automatic=false)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Add(K.Decoupler);
            if(automatic)w.Edit(p=>p.automatic=true);
            int tank=w.Add(K.TankL);
            if(automatic)w.Edit(p=>p.fill=.06f);
            w.Add(K.MotorL);
            if(pair)
            {
                w.Selected=tank;
                w.Add(K.Radial,Mount.Side,2,20);
                int extra=w.Add(K.TankL,Mount.Side);
                w.Add(K.Nose,Mount.Top);
                w.Selected=extra;w.Add(K.MotorL);
            }
            return w;
        }

        // GroundStep needs an actual swept contact. The recovery-only sphere
        // has no shape cast, so it cannot accept an intact stack's touchdown.
        sealed class DropSurface:IContactSurface,ISeaLevel
        {
            public bool Water;
            public bool Ocean(double3 direction)=>Water;
            public double SurfaceHeight(double3 n)=>Water?0:1300;
            public double SurfaceDistance(double3 p)=>math.length(p)-1200000-SurfaceHeight(p);
            public double3 SurfaceNormal(double3 p)=>math.normalize(p);
            public bool Prepare(double3 a,double3 b,double radius,bool fine)=>true;
            public bool Raycast(double3 p,double3 d,double length,out GroundHit hit)=>Sweep(p,p+d*length,0,out hit);
            public bool Sweep(double3 p,double3 q,double radius,out GroundHit hit)
            {
                hit=default;
                double from=SurfaceDistance(p)-radius,to=SurfaceDistance(q)-radius;
                if(from<0 || to>0 || from<=to)return false;
                hit=new GroundHit(math.distance(p,q)*from/(from-to),p);
                return true;
            }
        }

        ProbeFlight Build(bool pair=false,bool water=false,bool automatic=false)
        {
            var pad=new double3(water?1200008:1201308,0,0);
            return ProbeFlight.OnPad(Date(0),home,new DropSurface{Water=water},pad,
                vehicle:VehiclePlan.Compile(Ship(pair,automatic).Drawing));
        }

        void Airborne(ProbeFlight sim,double3 centre,double3 velocity,bool fire=false)
        {
            var m=sim.Motor;m.Released=true;
            var o=sim.Orders;o.Ignition=fire;
            o.Assist=Sas.Hold;o.Hold=new double3x3(new double3(0,1,0),new double3(0,0,1),new double3(1,0,0));
            sim.ResumePowered(Date(0),default,0,1,PhysicsMode.Active,
                new AirNode(centre,velocity,o.Hold,default,ThermalState.Initial),m,o,ContactPhase.Free,default);
        }

        ProbeFlight Orbit(bool pair=false)
        {
            var sim=Build(pair);
            const double radius=1380000;
            Airborne(sim,new double3(radius,0,0),new double3(0,0,math.sqrt(system[home].Mu/radius)));
            return sim;
        }

        [Test] public void SweepCatchesTwoFastOpposingCrossingsAndRejectsAMiss()
        {
            static ModuleSpan Rod(double x,double z)=>new(new double3(x,0,z),new double3(x,3,z),.5);
            var bias=new double3(1200300,712300,-300000);
            static ModuleSpan Translate(ModuleSpan beam,double3 offset)=>new(beam.A+offset,beam.B+offset,.5);
            var start=Translate(Rod(-5,0),bias);
            var stop=Translate(Rod(5,0),bias);
            var left=Translate(Rod(5,0),bias);
            var right=Translate(Rod(-5,0),bias);
            Assert.True(start.Sweep(stop,left,right,out var t,out var normal,out var point));
            Assert.AreEqual(.45,t,1e-8);
            Assert.That(normal.x,Is.EqualTo(-1).Within(1e-9));
            Assert.AreEqual(bias.x,point.x,1e-7);
            Assert.False(start.Sweep(stop,Translate(Rod(5,1.05),bias),Translate(Rod(-5,1.05),bias),out _,out _,out _));
            var ball=new ModuleSpan(bias,bias,.6);
            Assert.True(start.Sweep(stop,ball,ball,out t,out _,out _));
            Assert.AreEqual(.39,t,1e-7);
        }

        [Test] public void TwoSimultaneousCutsPreserveEachBoosterAndCurrentTankMass()
        {
            var sim=Orbit(true);
            double kg=sim.State.Kilograms;
            var momentum=kg*sim.Working.Velocity;
            Assert.True(sim.Stage(Date(0)));
            Assert.AreEqual(2,sim.Debris.Count);
            var first=sim.Debris[0];var other=sim.Debris[1];
            Assert.AreEqual(15750,first.Fuel,1e-6);
            Assert.AreEqual(15750,other.Fuel,1e-6);
            Assert.Greater(math.distance(first.State.Velocity,other.State.Velocity),3);
            Assert.True(sim.Stage(Date(0)));
            Assert.AreEqual(3,sim.Debris.Count);
            Assert.AreSame(first,sim.Debris[0]);
            foreach(var d in sim.Debris)
            {
                kg-=d.Mass;
                momentum-=d.State.Velocity*d.Mass;
                Assert.AreEqual(Date(0).Instant,d.Instant);
            }
            Assert.AreEqual(kg,sim.State.Kilograms,1e-7);
            Assert.Less(math.distance(momentum,sim.Working.Velocity*kg),1e-5);
            Assert.True(sim.Advance(Date(25),1300));
            Assert.AreEqual(3,sim.Debris.Count);
            Assert.Greater(math.distance(first.State.Position,other.State.Position),70);
            var ids=sim.Debris.SelectMany(b=>b.Parts).Select(p=>p.id).Concat(sim.Stack.Parts.Select(p=>p.id)).ToArray();
            Assert.AreEqual(sim.Vehicle.Stages[0].Parts.Count,ids.Distinct().Count());
            Assert.AreEqual(ids.Length,ids.Distinct().Count());
            Assert.True(sim.Stage(Date(25),true));
            Assert.AreEqual(4,sim.Debris.Count);
            Assert.AreEqual(sim.Recovery.DiscardMass,sim.Debris[^1].Mass,1e-6);
            sim.Rewind();Assert.Zero(sim.Debris.Count);
        }

        [Test] public void ViewFollowsTheCarrierClockBetweenPhysicsKnotsWithoutAdvancingTheArc()
        {
            var sim=Orbit();
            Assert.True(sim.Stage(Date(0)));
            var block=sim.Debris.Single();
            var orbit=new UniversalArc(block.State.Motion,system[home].Mu,block.Released);
            foreach(decimal t in new[]{.013m,.025m,.039m,.041m,1.719m})
            {
                var date=Date(t);
                Assert.True(sim.Advance(date));
                var before=sim.SaveSections();
                Assert.True(orbit.TryAt(date.Instant,out var expected));
                var view=block.ForView(system[home],date.Instant);
                Assert.Less(math.distance(expected.Position,view.Position),.002);
                Assert.Less(math.distance(expected.Velocity,view.Velocity),.0001);
                Assert.AreEqual(before,sim.SaveSections());
            }
        }

        [Test] public void DiscardFollowsItsOwnArcThroughHighWarp()
        {
            var sim=Orbit();
            Assert.True(sim.Stage(Date(0)));
            var block=sim.Debris.Single();
            var orbit=new UniversalArc(block.State.Motion,system[home].Mu,block.Released);
            var cmd=sim.Orders;cmd.Ignition=false;
            sim.Command(Date(0),cmd);
            Assert.True(sim.Switch(PhysicsMode.Rails,Date(0)));
            foreach(decimal t in new[]{.7m,12.001m,1400m,900000m})
            {
                Assert.True(sim.Advance(Date(t)));
                Assert.True(orbit.TryAt(Date(t).Instant,out var expected));
                Assert.AreEqual(SectionState.Free,block.Phase);
                Assert.Less(math.distance(expected.Position,block.State.Position),1e-6);
                Assert.Less(math.distance(expected.Velocity,block.State.Velocity),1e-9);
                Assert.AreEqual(Date(t).Instant,block.Instant);
            }
            Assert.False(sim.Advance(Date(5300)));
            Assert.AreEqual(sim.State.Instant,block.Instant);
        }

        [Test] public void SaveKeepsSeparateOrbitalEpochsAndRefusesCorruptionBeforeReplacingLiveData()
        {
            var a=Orbit(true);
            Assert.True(a.Stage(Date(0)));
            var order=a.Orders;
            order.Ignition=false;
            a.Command(Date(0),order);
            Assert.True(a.Switch(PhysicsMode.Rails,Date(0)));
            Assert.True(a.Advance(Date(5300)));
            string packet=a.SaveSections();
            var b=Orbit(true);
            Assert.True(b.Stage(Date(0)));
            b.Command(Date(0),order);
            Assert.True(b.Switch(PhysicsMode.Rails,Date(0)));
            Assert.True(b.Advance(Date(5300)));
            b.RestoreSections(packet);
            Assert.AreEqual(packet,b.SaveSections());
            var selected=b.Debris[0];
            var bytes=Convert.FromBase64String(packet);
            bytes[bytes.Length/2]^=4;
            Assert.Throws<FormatException>(()=>b.RestoreSections(Convert.ToBase64String(bytes)));
            Assert.AreSame(selected,b.Debris[0]);
            Assert.AreEqual(packet,b.SaveSections());
            Assert.Throws<FormatException>(()=>Orbit().RestoreSections(packet));
            foreach(var flight in new[]{a,b})Assert.True(flight.Advance(Date(81000)));
            Assert.AreEqual(a.SaveSections(),b.SaveSections());
        }

        [TestCase(3,false)][TestCase(65,true)]
        public void ReturnStrikeIsPhysicalAndDependsOnRelativeEnergy(double closure,bool lethal)
        {
            var sim=Orbit();
            Assert.True(sim.Stage(Date(0)));
            Assert.True(sim.Advance(Date(1),80));
            var block=sim.Debris.Single();
            var initial=block.State;
            // Put the ship on a collision course with the real dropped assembly.
            // No contact state, event or outcome is injected into the solver.
            double centre=sim.Motor.Mass.Centre;
            double farEnd=block.Hull.Max(x=>math.max(x.A.z,x.B.z)+x.Radius);
            var sep=initial.Axes.c2;
            var where=initial.Position+sep*(farEnd+centre+1.1);
            var speed=initial.Velocity-sep*closure;
            var ship=new AirNode(where,speed,initial.Axes,default,ThermalState.Initial);
            var o=sim.Orders;o.Ignition=false;
            var m=sim.Motor;m.Spool=0;
            sim.ResumePowered(Date(1),Date(1).Instant,0,9,PhysicsMode.Active,ship,m,o,ContactPhase.Free,default,stageIndex:1);
            Assert.True(sim.Advance(Date(1.7m),60));
            Assert.AreEqual(ContactTarget.Vehicle,sim.VehicleStrike.Target);
            Assert.AreEqual(lethal,sim.Wrecked);
            Assert.AreEqual(closure,sim.VehicleStrike.Speed,.01);
            if(lethal)
            {
                Assert.Zero(sim.Thrust);
                Assert.AreEqual(-1,sim.NextEvent);
                Assert.False(sim.Stage(Date(1.7m),true));
                Assert.Greater(sim.Debris.Count,2);
                Assert.IsTrue(sim.Debris.Any(x=>x.Breakup.Ignited));
                Assert.IsTrue(sim.Debris.All(x=>x.Charred));
            }
            else
            {
                Assert.Less(math.dot(block.State.Velocity-initial.Velocity,sep),-.01);
                Assert.IsFalse(sim.Debris.Any(x=>x.Charred));
            }
        }

        [Test] public void AutomaticReleaseIsIndependentOfRenderedFrames()
        {
            var a=Build(automatic:true);var b=Build(automatic:true);
            foreach(var sim in new[]{a,b})
            {
                var o=sim.Orders;o.Ignition=true;
                sim.Command(Date(0),o);
            }
            Assert.True(a.Advance(Date(12),610));
            for(int i=1;i<=240;i++)Assert.True(b.Advance(Date(.05m*i)));
            var one=a.Debris.Single();var two=b.Debris.Single();
            Assert.Less(one.Fuel,1e-7);
            Assert.AreEqual(one.Released,two.Released);
            Assert.Less(math.distance(one.State.Position,two.State.Position),.00001);
            Assert.Less(math.distance(one.State.Velocity,two.State.Velocity),.00001);
        }

        [TestCase(true)][TestCase(false)]
        public void FallingHardwareHitsTheRotatingBodyAndDoesNotVanish(bool sea)
        {
            var sim=Build(water:sea);
            var p=new double3((sea?1200000:1201300)+180,0,0);
            Airborne(sim,p,math.cross(Date(0)[home].Rotation.Spin,p)-new double3(96,0,0));
            Assert.True(sim.Stage(Date(0)));
            var dropped=sim.Debris.Single();
            int count=dropped.Parts.Count;
            var detachedIds=dropped.Parts.Select(q=>q.id).ToArray();
            bool lost=false;
            sim.Strike+=s=>lost|=s.Ruptured && s.Fuel>0 && s.Ignited!=sea;
            Assert.True(sim.Advance(Date(22),1200));
            var left=sim.Debris.Where(d=>d.Parts.Any(q=>detachedIds.Contains(q.id))).ToList();
            Assert.AreEqual(count,left.Count);
            var landed=sim.SaveSections();
            sim.RestoreSections(landed);
            Assert.AreEqual(landed,sim.SaveSections());
            Assert.True(lost);
            foreach(var block in left)
            {
                Assert.IsTrue(block.Fragment);
                Assert.AreEqual(sea?SectionState.Afloat:SectionState.Grounded,block.Phase);
                var site=Date(22)[home].Rotation;
                Assert.Less(math.distance(block.State.Velocity,math.cross(site.Spin,block.State.Position)),1e-8);
                var direction=math.normalize(math.mul(math.transpose(site.Axes),block.State.Position));
                double level=sim.Terrain.SurfaceHeight(direction);
                Assert.Greater(math.length(block.State.Position)-system[home].Radius-level,-.15);
                Assert.Less(math.abs(math.determinant(block.State.Axes)-1),1e-7);
            }
        }
    }
}

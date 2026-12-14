using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    // Closed-form radial support isolates the integration law. Real cooked R2
    // triangles are exercised separately in ContactSceneTests and the Player.
    public sealed class ContactTests
    {
        sealed class Support : IContactSurface
        {
            public bool Ready=true;
            public int Fine,Coarse;
            public double SurfaceHeight(double3 n)=>782;
            public double3 SurfaceNormal(double3 p)=>math.normalize(p);
            public double SurfaceDistance(double3 p)=>math.length(p)-1200782;
            public bool Prepare(double3 a,double3 b,double radius,bool fine)
            {
                if(fine) Fine++;else Coarse++;
                return Ready;
            }
            public bool Raycast(double3 p,double3 d,double length,out GroundHit hit)=>Sweep(p,p+d*length,0,out hit);
            public bool Sweep(double3 p,double3 q,double radius,out GroundHit hit)
            {
                double d=SurfaceDistance(p)-radius,f=SurfaceDistance(q)-radius;
                hit=default;
                if(d<0 || f>0 || d<=f) return false;
                hit=new GroundHit(math.distance(p,q)*d/(d-f),p);
                return true;
            }
        }

        CelestialSystem system;
        CelestialSnapshot origin;
        int e;
        Support ground;
        [OneTimeSetUp] public void Load()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            e=system.Index("elyria");
            origin=At(0);
        }
        CelestialSnapshot At(double t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds((decimal)t));
        ProbeFlight Drop(double altitude,double speed=0,double mass=500,double size=.7,double latitude=0,double bounce=0)
        {
            double a=math.radians(latitude);
            var up=new double3(math.cos(a),math.sin(a),0);
            var start=new Cartesian(up*(1200782+altitude+size),-up*speed).ToUniverse(origin[e].FixedFrame);
            var sim=new ProbeFlight(new ProbeState("test",mass,default,start,double3x3.identity,e),origin,false,.02);
            ground=new Support();
            sim.AttachSurface(ground,size,new ContactMaterial(.85,bounce));
            return sim;
        }

        [TestCase(5,true)]
        [TestCase(15,true)]
        [TestCase(30,false)]
        [TestCase(45,false)]
        [TestCase(72,false)]
        public void AngleOfRepose(double degrees,bool holds)
        {
            var n=new double3(math.sin(math.radians(degrees)),math.cos(math.radians(degrees)),0);
            var v=new double3(0,-.188,0);
            var slide=ContactLaw.Resolve(v,n,new ContactMaterial(.48,0),false);
            Assert.AreEqual(holds,math.length(slide)<1e-10);
            Assert.That(math.dot(slide,n),Is.EqualTo(0).Within(1e-12));
            Assert.That(math.length(ContactLaw.Resolve(v,n,new ContactMaterial(.01,0),false)),Is.GreaterThan(math.length(slide)));
        }

        [TestCase(10)]
        [TestCase(100)]
        [TestCase(1000)]
        [TestCase(10000)]
        [TestCase(200000)]
        public void DropAtActualElevation(double height)
        {
            var sim=Drop(height);
            int impacts=0;
            sim.Impact+=s=>impacts++;
            Assert.True(sim.Advance(At(260),14000));
            Assert.AreEqual(1,impacts);
            Assert.AreEqual(ContactPhase.Resting,sim.Phase);
            Assert.That(math.abs(sim.Clearance),Is.LessThan(1e-5));
            Assert.That(sim.LastImpact.NormalSpeed,Is.GreaterThan(12));
            Assert.That(math.dot(sim.LastImpact.Impulse,sim.LastImpact.Normal),
                Is.EqualTo(sim.Launch.Kilograms*sim.LastImpact.NormalSpeed).Within(.00001));
            Assert.Greater(ground.Fine,0);
            if(height>=10000) Assert.Greater(ground.Coarse,0);
        }

        [TestCase(0,5,.25)]
        [TestCase(45,1800,1.3)]
        [TestCase(89.98,45000,2)]
        public void RotatingRest(double latitude,double mass,double size)
        {
            var sim=Drop(0,0,mass,size,latitude);
            var initial=sim.Local.Position;
            var at=At(600);
            Assert.True(sim.Advance(at,30001));
            Assert.That(math.distance(initial,sim.Local.Position),Is.LessThan(.0001));
            Assert.That(math.length(sim.Local.Velocity),Is.LessThan(1e-8));
            var expected=at[e].Velocity+math.cross(at[e].Rotation.Spin,math.mul(at[e].Rotation.Axes,sim.Local.Position));
            Assert.That(math.distance(expected,sim.State.Barycentric.Velocity),Is.LessThan(1e-7));
            Assert.False(sim.Switch(PhysicsMode.Rails,at));
            Assert.LessOrEqual(sim.ContactLimit,5);
            Assert.Zero(sim.LastImpact.NormalSpeed);
        }

        [Test] public void FailClosedAndBounceAtTwoKilometresPerSecond()
        {
            var sim=Drop(14,2000,bounce:.5);
            ground.Ready=false;
            Assert.False(sim.Advance(At(.02)));
            Assert.True(sim.SurfaceBlocked);
            Assert.AreEqual(0,sim.Elapsed);
            ground.Ready=true;
            Assert.True(sim.Advance(At(.02)));
            Assert.AreEqual(ContactPhase.Impacted,sim.Phase);
            Assert.That(math.dot(sim.Local.Velocity,sim.LastImpact.Normal),Is.EqualTo(1000).Within(.1));
            Assert.That(sim.LastImpact.Instant.Total,Is.EqualTo(.007m).Within(.00001m));
            Assert.True(sim.Advance(At(.5)));
            Assert.Greater(sim.Clearance,470);
        }

        [Test] public void DisplayFramesDoNotAccumulate()
        {
            var single=Drop(45,bounce:.46);
            var fragmented=Drop(45,bounce:.46);
            Assert.True(single.Advance(At(5)));
            for(int i=1;i<=145;i++) Assert.True(fragmented.Advance(At(i/29d)));
            Assert.AreEqual(single.Working.Position,fragmented.Working.Position);
            Assert.AreEqual(single.Working.Velocity,fragmented.Working.Velocity);
            Assert.AreEqual(single.LastImpact.Instant,fragmented.LastImpact.Instant);
        }
    }
}

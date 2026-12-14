using System;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class GravityTests
    {
        CelestialSystem system;
        CelestialSnapshot start;
        int e;
        BodyDefinition body;
        const double R=1400000;
        double v,period;
        Cartesian Initial(double ratio=1)=>new(new double3(R,0,0),new double3(0,0,-ratio*v));

        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            start=CelestialEphemeris.EvaluateAll(system,default);
            e=system.Index("elyria");body=system[e];
            v=Math.Sqrt(body.Mu/R);
            period=2*Math.PI*R/v;
        }

        ProbeFlight Launch(double ratio=1,bool multi=false)
        {
            var x=Initial(ratio).ToUniverse(start[e].Inertial);
            return new ProbeFlight(new ProbeState("test",260,default,x,double3x3.identity,e),start,multi);
        }
        CelestialSnapshot At(double seconds)=>CelestialEphemeris.EvaluateAll(system,
            SimulationInstant.FromSeconds((decimal)seconds));

        [Test]
        public void AllCentresAndSuperposition()
        {
            Assert.AreEqual(15,system.Count);
            var point=start[e].Position+new double3(R,0,0);
            double3 total=0;
            for(int i=0;i<system.Count;i++)
            {
                var s=start[i];var field=new GravityField(i);
                Assert.AreEqual(double3.zero,field.MetresPerSecondSquared(start,s.Position));
                var d=s.Position-point;
                var value=field.MetresPerSecondSquared(start,point);
                Assert.Less(math.distance(value,s.Body.Mu*math.normalize(d)/math.lengthsq(d)),1e-12);
                total+=value;
                Assert.IsTrue(math.all(math.isfinite(new GravityField().MetresPerSecondSquared(start,s.Position))));
            }
            Assert.AreEqual(total,new GravityField().MetresPerSecondSquared(start,point));
            foreach(string id in new[]{"elyria","selena","aurelis"})
            {
                int i=system.Index(id);
                var b=start[i];
                Assert.AreEqual(i,GravityField.Strongest(start,b.Position+new double3(b.Body.Radius,0,0)));
            }
        }

        [TestCase(0,9.4)]
        [TestCase(200000,6.906122448979592)]
        [TestCase(1000000,2.796694214876033)]
        public void InverseSquare(double altitude,double expected)
        {
            var r=new double3(0,body.Radius+altitude,0);
            var a=GravityField.Relative(body,r);
            Assert.AreEqual(-expected,a.y,1e-12);
            Assert.AreEqual(0,math.length(math.cross(a,r)),1e-10);
            Assert.Less(math.distance(a,4*GravityField.Relative(body,2*r)),1e-12);
        }

        [Test]
        public void ParentVelocityAndFrameChanges()
        {
            var craft=Launch().State;
            var saved=craft.Barycentric;
            Assert.Less(math.distance(saved.Velocity-start[e].Velocity,Initial().Velocity),1e-9);
            foreach(string id in new[]{"elyria","selena","aurelis"})
            {
                var b=start[id];
                foreach(var f in new[]{b.Inertial,b.FixedFrame,b.FixedFrame.Surface(new double3(1,0,0),b.Body.Radius)})
                {
                    var x=saved.In(f).ToUniverse(f);
                    Assert.Less(math.distance(saved.Position,x.Position),.001);
                    Assert.Less(math.distance(saved.Velocity,x.Velocity),1e-7);
                }
            }
            Assert.AreEqual(saved,craft.Barycentric);
            var frame=start[e].FixedFrame.Surface(new double3(1,0,0),body.Radius);
            Assert.AreEqual(2*Math.PI*body.Radius/body.SpinPeriod,
                math.length(frame.Velocity-start[e].Velocity),1e-8);
        }

        double Energy(Cartesian x)=>.5*math.lengthsq(x.Velocity)-body.Mu/math.length(x.Position);
        [Test]
        public void EscapeAndConics()
        {
            Assert.AreEqual(1.3536e13,body.Mu,1);
            Assert.AreEqual(0,Energy(Initial(Math.Sqrt(2))),1e-7);
            Assert.Greater(Energy(Initial(1.5)),0);
            var escape=Launch(1.5);
            Assert.True(escape.Advance(At(3600),8000));
            Assert.Greater(math.length(escape.State.RelativeTo(At(3600),e).Position),6*R);
            const double k=1.15;
            var orbit=Launch(k);
            double a=R/(2-k*k);
            var apo=At(Math.PI*Math.Sqrt(a*a*a/body.Mu));
            Assert.True(orbit.Advance(apo,8000));
            var state=orbit.State.RelativeTo(apo,e);
            Assert.AreEqual(2*a-R,math.length(state.Position),.002);
            Assert.AreEqual(k*v*R/(2*a-R),math.length(state.Velocity),1e-5);
        }

        [Test]
        public void ContactAndBudget()
        {
            const double k=.7;
            var fall=Launch(k);
            Assert.False(fall.Advance(At(1500),8));
            Assert.AreEqual(4,fall.Elapsed);
            Assert.True(fall.Advance(At(1500),3000));
            var hit=fall.State;
            Assert.AreEqual(FlightStatus.SphereContact,hit.Status);
            double a=R/(2-k*k),ecc=1-k*k;
            double eccAnomaly=2*Math.PI-Math.Acos((1-body.Radius/a)/ecc);
            double seconds=(eccAnomaly-ecc*Math.Sin(eccAnomaly)-Math.PI)*Math.Sqrt(a*a*a/body.Mu);
            Assert.AreEqual(seconds,fall.Elapsed,1e-5);
            Assert.AreEqual(body.Radius,math.length(hit.RelativeTo(At(fall.Elapsed),e).Position),.001);
            Assert.True(fall.Advance(At(1800)));
            Assert.AreEqual(hit,fall.State);
            TestContext.WriteLine(FormattableString.Invariant($"impact_s={fall.Elapsed:F9}"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CadenceAndSeek(bool multi)
        {
            var test=Launch(1,multi);
            for(int i=1;i<=180;i++) test.Advance(At(i/30.0));
            var atSix=test.State;
            test.Advance(At(0));
            for(int i=1;i<=720;i++) test.Advance(At(i/120.0));
            Assert.AreEqual(atSix,test.State);
            test.Rewind();test.Advance(At(6));
            Assert.AreEqual(atSix,test.State);
            Assert.AreEqual(12,test.Steps);
        }

        [Test]
        public void LunarPerturbationsAndStepSize()
        {
            int m=system.Index("selena");
            const double radius=2200000;
            var rel=new Cartesian(new double3(radius,0,0),new double3(0,0,Math.Sqrt(system[m].Mu/radius)));
            var launch=new ProbeState("outer",260,default,rel.ToUniverse(start[m].Inertial),double3x3.identity,m);
            var finish=At(24000);
            double3 Sample(double step,bool multi)
            {
                var sim=new ProbeFlight(launch,start,multi,step);
                Assert.IsTrue(sim.Advance(finish,20000));
                Assert.AreEqual(FlightStatus.Flying,sim.State.Status);
                return sim.State.RelativeTo(finish,m).Position;
            }
            double3 central=Sample(8,false),a=Sample(8,true),b=Sample(4,true),c=Sample(2,true);
            // At ~4e10 m a double ulp is ~8 micrometres. Even summing 12000
            // such errors coherently stays below a metre for a short arc.
            Assert.Less(math.distance(a,c),1);
            Assert.Less(math.distance(b,c),1);
            Assert.Greater(math.distance(a,central),1000);
            TestContext.WriteLine(FormattableString.Invariant($"lunar_24ks_m d8_2={math.distance(a,c):R} d4_2={math.distance(b,c):R} perturbation={math.distance(a,central):R}"));
        }

        [Test]
        public void CompareSolvers()
        {
            TestContext.WriteLine(FormattableString.Invariant($"vc={v:R} ve={Math.Sqrt(2)*v:R} period={period:R}"));
            foreach(bool verlet in new[]{true,false})
            {
                double old=0;
                foreach(double h in new[]{8d,4,2,1,.5,1d/30,1d/60,1d/120})
                {
                    var x=Initial();
                    var field=new GravityField(e);
                    double maxR=0,maxE=0,maxL=0,maxV=0;
                    double interval=period*3;
                    int count=(int)Math.Ceiling(interval/h);
                    for(int i=0;i<count;i++)
                    {
                        double dt=i+1==count?interval-i*h:h;
                        x=verlet?OrbitStep.Verlet(x,dt,body):OrbitStep.RK4(x,dt,field,body);
                        maxR=Math.Max(maxR,Math.Abs(math.length(x.Position)-R));
                        maxV=Math.Max(maxV,Math.Abs(math.length(x.Velocity)-v));
                        maxE=Math.Max(maxE,Math.Abs(1+Energy(x)*2*R/body.Mu));
                        maxL=Math.Max(maxL,Math.Abs(1-math.length(math.cross(x.Position,x.Velocity))/(R*v)));
                    }
                    double error=math.distance(x.Position,Initial().Position);
                    TestContext.WriteLine(FormattableString.Invariant($"solver={(verlet?"Verlet":"RK4")} h={h:R} closure={error:E8} radius={maxR:E8} speed={maxV:E8} energy={maxE:E8} momentum={maxL:E8}"));
                    if(h==4 || h==2) Assert.Greater(old/error,verlet?3.5:12);
                    old=error;
                    if(!verlet && h<=.5)
                    {
                        // Roundoff floor plus global fourth-order phase scale over three turns.
                        double tolerance=1e-4+R*6*Math.PI*Math.Pow(h*v/R,4);
                        Assert.Less(error,tolerance);
                        Assert.Less(maxR,tolerance);
                        Assert.Less(maxE,1e-10);
                        Assert.Less(maxL,1e-10);
                    }
                }
            }
        }
    }
}

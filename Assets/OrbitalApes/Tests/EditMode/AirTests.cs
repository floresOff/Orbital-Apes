using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class AirTests
    {
        CelestialSystem system;
        CelestialSnapshot zero;
        BodyDefinition body;
        int e;
        double3 up=new(1,0,0),z=new(0,0,1);
        AtmosphericSample At(double h)=>PhysicalAir.Relative(body,up*(body.Radius+h),default,false);

        [OneTimeSetUp] public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            zero=CelestialEphemeris.EvaluateAll(system,default);
            e=system.Index("elyria");body=system[e];
        }
        [Test] public void ColumnAndVacuum()
        {
            var a=At(0);
            Assert.AreEqual(101325,a.Pressure);
            Assert.AreEqual(288,a.Temperature);
            Assert.AreEqual(1.225,a.Density,.003);
            Assert.AreEqual(340,a.Sound,1);
            for(int i=1;i<=901;i++)
            {
                var next=At(i*100);
                Assert.LessOrEqual(next.Pressure,a.Pressure);
                Assert.GreaterOrEqual(next.Density,0);
                if(i<900) Assert.Greater(next.Temperature,150);
                a=next;
            }
            foreach(double geopotential in new[]{11000,20000,47000,71000})
            {
                double h=geopotential/(1-geopotential/body.Radius);
                Assert.AreEqual(At(h-.001).Pressure,At(h+.001).Pressure,.02);
                Assert.AreEqual(At(h-.001).Temperature,At(h+.001).Temperature,.0001);
            }
            foreach(double h in new[]{100,13500,25300,55000})
            {
                double slope=(At(h+1).Pressure-At(h-1).Pressure)/2;
                Assert.AreEqual(-At(h).Density*body.Mu/math.pow(body.Radius+h,2),slope,1e-6);
            }
            Assert.Less(At(89999).Pressure,1e-7);
            Assert.True(At(90000).Vacuum);
        }

        [TestCase(0)] [TestCase(90)] [TestCase(-90)]
        public void CoRotation(double latitude)
        {
            var n=OrbitalApes.Planets.PlanetAtlas.Direction(0,latitude);
            var fixedPoint=new Cartesian(n*body.Radius,default).ToUniverse(zero[e].FixedFrame);
            var air=PhysicalAir.Sample(new BodyEnvironment(zero,e),fixedPoint.Position,false);
            var model=new Airframe(AirShape.Sphere,1,1,10);
            Assert.Less(math.distance(fixedPoint.Velocity,air.Velocity),1e-7);
            foreach(int i in new[]{0,1,-1})
            {
                var east=zero[e].Rotation.Axes.c0*i;
                var f=new AirLoads(air,model,fixedPoint.Velocity+100*east,double3x3.identity,default);
                if(i==0) Assert.Less(math.length(f.Drag),1e-10);
                else Assert.Less(math.dot(f.Drag,east),0);
            }
        }

        [Test] public void GustsAreBodyFixed()
        {
            var t=new SimulationInstant(-120);
            var w=PhysicalAir.Wind(up,250,t);
            Assert.AreEqual(w,PhysicalAir.Wind(up,250,t));
            Assert.AreEqual(0,math.dot(w,up),1e-10);
            Assert.Greater(math.distance(w,PhysicalAir.Wind(up,250,default)),.001);
            Assert.Less(math.distance(w,PhysicalAir.Wind(math.normalize(up+z*1e-10),250,t)),1e-5);
        }

        [Test] public void DragScalingAndMach()
        {
            AirLoads Load(double v,double area=1,AirShape shape=AirShape.Sphere,double h=0)
            {
                var a=At(h);
                return new AirLoads(a,new Airframe(shape,area,1,100),a.Velocity+z*v,double3x3.identity,default);
            }
            var x=Load(50);
            Assert.AreEqual(4*x.Drag.z,Load(100).Drag.z,1e-8);
            Assert.AreEqual(2*x.Drag.z,Load(50,2).Drag.z,1e-8);
            Assert.AreEqual(At(5000).Density/At(0).Density,Load(50,h:5000).Drag.z/x.Drag.z,1e-8);
            var cds=new System.Collections.Generic.HashSet<double>();
            for(int i=0;i<6;i++) cds.Add(Load(50,1,(AirShape)i).Cd);
            Assert.AreEqual(6,cds.Count);
            foreach(double m in new[]{.5,1,2,7})
                Assert.AreEqual(m,Load(At(0).Sound*m).Mach,1e-9);
            Assert.Greater(Load(360).Cd,x.Cd);
            Assert.AreEqual(0,Load(4000,h:100000).Flux);
        }

        [Test] public void LiftStallAndTorque()
        {
            var m=new Airframe(AirShape.Wing,10,.4,400);
            var a=At(1000);
            var v=math.normalize(new double3(0,-.17,1))*60;
            var f=new AirLoads(a,m,a.Velocity+v,double3x3.identity,default);
            Assert.Greater(f.Lift.y,0);
            Assert.AreEqual(math.atan(.17),f.Angle,1e-10);
            Assert.AreEqual(0,math.dot(f.Lift,v),1e-6);
            Assert.Greater(f.Cl,AirLoads.LiftCoefficient(.5,f.Mach));
            Assert.Greater(math.length(f.Torque),0);
            var rolled=new double3x3(new double3(0,1,0),-up,z);
            var bank=new AirLoads(a,m,a.Velocity+math.mul(rolled,v),rolled,default);
            Assert.Less(bank.Lift.x,0);
            Assert.AreEqual(0,bank.Lift.y,1e-6);
        }

        [Test] public void EnergyAndCooling()
        {
            double Heat(double rho,double v)=>AirLoads.HeatFlux(rho,v,8,.7,AirShape.Capsule,1);
            Assert.AreEqual(0,Heat(0,3000));
            Assert.AreEqual(8*Heat(.05,1700),Heat(.05,3400),1e-6);
            Assert.AreEqual(2*Heat(.01,2800),Heat(.04,2800),1e-6);
            var state=new ThermalState(1100,300);
            var layer=HeatLayer.For(Skin.Metal);
            Assert.Greater(state.Surface,layer.Limit);
            Assert.Less(state.Surface,HeatLayer.For(Skin.Shield).Limit);
            var r=state.Rates(layer,2,3,0,420);
            Assert.Less(r.Surface,0);
            Assert.Greater(r.Core,0);
            Assert.AreEqual(-state.Radiation(layer,2,3),layer.Capacity*r.Surface+420*700*r.Core,1e-6);
        }

        ProbeFlight Launch(double step,double h=40000)
        {
            var x=new Cartesian(up*(body.Radius+h),z*2700-up*410);
            var p=new ProbeState("A",620,default,x.ToUniverse(zero[e].Inertial),double3x3.identity,e);
            var flight=new ProbeFlight(p,zero,false,step);
            flight.AttachAir(new Airframe(AirShape.Capsule,2,.8,460));
            return flight;
        }
        [Test] public void KnotsAndStageConvergence()
        {
            var a=Launch(.02);var b=Launch(.02);var fine=Launch(.01);
            CelestialSnapshot AtTime(decimal t)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(t));
            Assert.True(a.Advance(AtTime(3)));
            for(int i=1;i<=90;i++) Assert.True(b.Advance(AtTime(i/30m)));
            Assert.True(fine.Advance(AtTime(3),400));
            Assert.AreEqual(a.Working.Position,b.Working.Position);
            Assert.AreEqual(a.AirState.Heat.Surface,b.AirState.Heat.Surface);
            Assert.Greater(a.AirState.Heat.Surface,288);
            double diff=math.distance(a.Working.Position,fine.Working.Position);
            Debug.Log($"RK4 h/2 distance {diff:R} m, dT {a.AirState.Heat.Surface-fine.AirState.Heat.Surface:R} K");
            Assert.Less(diff,.001);
            Assert.AreEqual(fine.AirState.Heat.Surface,a.AirState.Heat.Surface,.01);
            Assert.AreEqual(1,math.determinant(a.State.Attitude),1e-10);
            Assert.False(a.Switch(PhysicsMode.Rails,AtTime(3)));
        }

        [Test] public void IncomingCoastStopsAtAtmosphere()
        {
            var flight=Launch(.02,110000);
            Assert.True(flight.Switch(PhysicsMode.Rails,zero));
            Assert.AreEqual(Hazard.Atmosphere,flight.Boundary.Kind);
            Assert.False(flight.Advance(CelestialEphemeris.EvaluateAll(system,new SimulationInstant(300))));
            Assert.AreEqual(PhysicsMode.Active,flight.Mode);
            Assert.AreEqual(90000,math.length(flight.Working.Position)-body.Radius,.01);
            Assert.Less(flight.Elapsed,300);
        }
    }
}

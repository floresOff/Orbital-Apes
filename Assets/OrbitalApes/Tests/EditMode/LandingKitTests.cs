using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class LandingKitTests
    {
        static VehicleWorkshop Craft(int count=0,bool old=false)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            if(old)w.Edit(p=>p.modularGear=false);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Selected=cab;
            if(count>0)w.Add(K.LandingLeg,Mount.Side,count,45);
            return w;
        }

        [TestCase(1),TestCase(3),TestCase(4),TestCase(6),TestCase(8),TestCase(12)]
        public void GeometryMassAndFeetFollowTheInstalledModules(int count)
        {
            var w=Craft(count);
            var plan=VehiclePlan.Prepare(VehicleDrawing.Decode(w.Drawing.Encode()));
            if(count==1)
            {
                Assert.IsNotEmpty(plan.Advisory,"Single leg remains flyable with a balance warning");
                Assert.Throws<FormatException>(()=>VehiclePlan.Compile(w.Drawing));
            }
            else Assert.IsNull(plan.Advisory);
            var stage=plan.Stages[0];
            var gear=stage.Landing;
            Assert.AreEqual(count,gear.Count);
            Assert.AreEqual(12*count,plan.ReturnKit);
            Assert.AreEqual(count,gear.Parts.Count(stage.IsReturned));
            Assert.False(gear.Parts.Any(StageSequence.Commandable));
            for(int i=0;i<count;i++)
            {
                var p=gear.Parts[i];
                var shoe=gear.Tip(i,1,.08);
                var drawn=p.position-stage.AxisOrigin-Vector3.up*(float)stage.PodCentre+
                    p.rotation*new Vector3(.65f,-1.164f,0);
                Assert.Less(math.distance(shoe,new double3(drawn.x,-drawn.z,drawn.y)),.000004);
                Assert.AreEqual(1.868,math.length(shoe.xy),.00001);
                Assert.AreEqual(i,gear.Index(p.id));
            }
        }

        [Test] public void ExistingDrawingConvertsOnceAndUndoRestoresIntegralLegs()
        {
            var w=Craft(0,true);
            string old=w.Drawing.Encode().Replace("\"modularGear\":false,","");
            w=new VehicleWorkshop(VehicleDrawing.Decode(old),w.Selected);
            LandingKit Gear()=>VehiclePlan.Compile(w.Drawing).Stages[0].Landing;
            Assert.True(Gear().Legacy);
            Assert.AreEqual(4,Gear().Count);
            Assert.True(w.FindEquipmentSeat(PartSpec.Get(K.LandingLeg),3,18,out float bearing,out float band));
            w.Add(K.LandingLeg,Mount.Side,3,bearing,height:band);
            Assert.False(Gear().Legacy);
            Assert.AreEqual(3,Gear().Count);
            w.Delete(true);
            Assert.AreEqual(0,Gear().Count);
            w.History(false);
            Assert.AreEqual(3,Gear().Count);
            w.History(false);
            Assert.True(Gear().Legacy);
            Assert.False(PartSpec.Get(K.FlightComputer).Accepts(PartSpec.Get(K.LandingLeg)));
        }

        [Test] public void IndependentJackIsContinuousOnReversalAndSurvivesSerialization()
        {
            var start=new RecoveryState();
            var leg=start.B;
            leg.Set(GearMode.Lower,false,1);
            double half=1+LandingKit.Travel*.5;
            Assert.AreEqual(.5,leg.Extension(half),1e-10);
            leg.Set(GearMode.Raise,false,half);
            Assert.AreEqual(.5,leg.Extension(half),1e-10);
            start.B=leg;
            var saved=JsonUtility.FromJson<RecoveryState>(JsonUtility.ToJson(start));
            Assert.AreEqual(GearMode.Raise,saved.Support(1).Mode);
            Assert.AreEqual(.25,saved.Support(1).Extension(half+LandingKit.Travel*.25),1e-6);
            Assert.AreEqual(0,saved.B.Extension(10));
            Assert.AreEqual(0,saved.A.Extension(half));
            Assert.Throws<ArgumentOutOfRangeException>(()=>saved.Support(12));
        }

        [TestCase(0,false),TestCase(4,false),TestCase(4,true)]
        public void ReturnRestsOnInstalledFeetOrOnSkidWithoutImaginarySupport(int count,bool raised)
        {
            var world=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot Date(decimal t)=>CelestialEphemeris.EvaluateAll(world,SimulationInstant.FromSeconds(t));
            int id=world.Index("elyria");
            var deck=new double3(1201308,0,0);
            var plan=VehiclePlan.Compile(Craft(count).Drawing);
            var s=ProbeFlight.OnPad(Date(0),id,new RecoveryTests.Sphere(),deck,vehicle:plan);
            Assert.AreEqual(count,s.GearCount);
            Assert.AreEqual(count,s.SetGear(raised?GearMode.Raise:GearMode.Lower));
            var state=s.RecoveryKnot;
            state.Phase=ReturnPhase.Entry;state.Shield=18;
            state.DiscardMass=2600;state.ReturnKit=plan.ReturnKit;
            if(!raised)state.A.Initial=state.B.Initial=state.C.Initial=state.D.Initial=1;
            var centre=new double3(1201300+(raised || count==0?1.1:1.88),0,0);
            var body=Date(0)[id].Rotation;
            var at=math.mul(body.Axes,centre);
            var start=new AirNode(at,math.cross(body.Spin,at)-s.State.Attitude.c2,s.State.Attitude,s.AirState.Spin,ThermalState.Initial);
            var motor=s.Motor;
            motor.Released=true;
            s.ResumePowered(Date(0),default,0,1,PhysicsMode.Active,start,motor,s.Orders,ContactPhase.Free,default,state);
            Assert.True(s.Advance(Date(7),800));
            var r=s.Recovery;
            Assert.AreEqual(ReturnPhase.Landed,r.Phase,$"{s.Clearance} m, feet {r.Feet}, skid {r.Skid}, {r.Stable} s");
            Assert.AreEqual(raised?0:count,r.Feet);
            Assert.AreEqual(count==0 || raised,r.Skid);
            Assert.False(r.Hull.Failed);
            Assert.AreEqual(0,s.SetGear(GearMode.Lower));
            Assert.True(r.AutoLower);
        }
    }
}

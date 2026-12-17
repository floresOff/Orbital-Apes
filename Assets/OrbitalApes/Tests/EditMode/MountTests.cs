using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Tests
{
    public sealed class MountTests
    {
        static VehicleWorkshop Core()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(ModuleKind.Cabin);
            w.Add(ModuleKind.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(ModuleKind.Shield);
            var tank=w.Add(ModuleKind.TankL);
            w.Add(ModuleKind.MotorL);
            w.Selected=tank;
            return w;
        }

        [TestCase(0f,2.38f)]
        [TestCase(178f,-3.93f)]
        [TestCase(-76f,-1.34f)]
        public void SkinOnRotatedPart(float angle,float height)
        {
            var part=new VehiclePart{kind=ModuleKind.TankL,position=new V(2,7,3),rotation=Quaternion.Euler(24,16,-32)};
            var n=part.rotation*Quaternion.AngleAxis(angle,V.up)*V.right;
            var ray=new Ray(part.position+part.Axis*height+30*n,-n);
            Assert.True(SurfaceMount.Intersect(ray,part,out var snap));
            Assert.False(snap.End);
            Assert.AreEqual(29,snap.Range,.0001f);
            Assert.AreEqual(angle,snap.Azimuth,.001f);
            Assert.AreEqual(height,snap.Height,.0001f);
            Assert.AreEqual(Mathf.Round(height*10)*.1f,snap.Offset(part,.1f),.0001f);
            var radial=VehicleWorkshop.Snap(part,PartSpec.Get(ModuleKind.Radial),Mount.Side,snap.Azimuth,snap.Height);
            Assert.Less((radial-ray.GetPoint(28.84f)).magnitude,.0001f);
        }

        [Test] public void SkinExcludesCornersAndBackFaces()
        {
            var p=Core().Active;
            Assert.False(SurfaceMount.Intersect(new Ray(p.position+V.one*.87f,V.up),p,out _));
            Assert.False(SurfaceMount.Intersect(new Ray(p.position+V.up*9,V.up),p,out _));
            Assert.True(SurfaceMount.Intersect(new Ray(p.position+V.up*9,V.down),p,out var hit));
            Assert.True(hit.End);
            Assert.AreEqual(5,hit.Range,.00001f);
        }

        [TestCase(-3.9f,0f)]
        [TestCase(-1.5f,.9f)]
        [TestCase(-2.2f,-1.2f)]
        public void OffsetRailsCanFly(float y,float slip)
        {
            var w=Core();
            var host=w.Selected;
            int rail=w.Add(ModuleKind.Radial,Mount.Side,2,43,height:y);
            int booster=w.Add(ModuleKind.TankS,Mount.Side,height:slip);
            w.Add(ModuleKind.MotorS);
            var plan=VehiclePlan.Compile(VehicleDrawing.Decode(w.Drawing.Encode()));
            Assert.AreEqual(2,plan.Stages.Count);
            Assert.AreEqual(7700,plan.Stages[0].Capacity);
            Assert.AreEqual(15750,plan.Stages[1].Capacity);
            Assert.AreEqual(w.Drawing.Find(host).position.y+y+slip,w.Drawing.Find(booster).position.y,.0001f);
            string before=w.Drawing.Encode();
            w.Selected=rail+1;
            Assert.True(w.SlideBank(host,155,-.75f));
            Assert.AreEqual(2,w.Partners);
            Assert.Less((w.Drawing.Find(rail).rotation*V.right+w.Active.rotation*V.right).magnitude,.0001f);
            Assert.AreEqual(plan.DeltaV,VehiclePlan.Compile(w.Drawing).DeltaV,.0001);
            Assert.False(w.SlideBank(booster,0,1));
            w.History(false);Assert.AreEqual(before,w.Drawing.Encode());
            w.Delete(true);
            Assert.AreEqual(5,w.Drawing.parts.Count);
            w.History(false);
            Assert.AreEqual(before,w.Drawing.Encode());
        }
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void PlaceBoosterAlongsideAnyVehicle(int count)
        {
            var template=Core();
            int mount=template.Add(ModuleKind.Radial,Mount.Side,2,57);
            template.Add(ModuleKind.TankS,Mount.Side);
            template.SetFill(-.25f);
            template.Add(ModuleKind.MotorS);
            template.Selected=mount+1;
            var saved=template.CaptureBranch().Encode();
            var module=VehicleWorkshop.ReadBranch(saved);
            Assert.AreEqual(3,module.parts.Count);
            var dst=Core();
            string before=dst.Drawing.Encode();
            dst.PlaceBranch(module,Mount.Side,count,-79,V.zero,-1);
            Assert.AreEqual(count,dst.Partners);
            Assert.AreEqual(saved,module.Encode(),"clipboard must be immutable across pastes");
            var d=VehicleDrawing.Decode(dst.Drawing.Encode());
            Assert.AreEqual(5+3*count,d.parts.Count);
            var plan=VehiclePlan.Compile(d);
            Assert.AreEqual(count*3850*.75,plan.Stages[0].Capacity,.01);
            Assert.AreEqual(2,plan.Stages.Count);
            int rail=dst.Selected;
            int tank=d.parts.First(q=>q.parent==rail+1).id;
            dst.Selected=tank;
            Assert.True(dst.Reconnect(rail+1,Mount.Side,0,.4f));
            Assert.AreEqual(count,dst.Partners);
            foreach(var p in dst.Drawing.parts.Where(q=>q.kind==ModuleKind.TankS))
                Assert.AreEqual(.4f,p.position.y-dst.Drawing.Find(p.parent).position.y,.0001f);
            Assert.AreEqual(2,VehiclePlan.Compile(dst.Drawing).Stages.Count);
            dst.TurnBank(Quaternion.AngleAxis(20,V.up));
            Assert.AreEqual(count,dst.Partners);
            dst.History(false);
            dst.History(false);
            dst.History(false);
            Assert.AreEqual(before,dst.Drawing.Encode(),"one undo per edit");
        }

        [Test] public void RejectDisconnectedSubassemblies()
        {
            var d=new VehicleWorkshop();
            d.Add(ModuleKind.TankL);
            d.Add(ModuleKind.Nose,Mount.Free);
            Assert.Throws<System.FormatException>(()=>VehicleWorkshop.ReadBranch(d.Drawing.Encode()));
            Assert.Throws<System.FormatException>(()=>VehicleWorkshop.ReadBranch(new VehicleDrawing().Encode()));
        }
    }
}

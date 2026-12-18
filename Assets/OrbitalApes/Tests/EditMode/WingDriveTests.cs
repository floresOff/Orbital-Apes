using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed partial class DeviceTests
    {
        static string ChargeAtSave(string save,double joules)
        {
            string body=save.Substring(65);
            var match=Regex.Match(body,"\"joules\":[.0-9eE+-]+");
            Assert.True(match.Success);
            return Edit(save,match.Value,"\"joules\":"+joules.ToString("R",CultureInfo.InvariantCulture));
        }

        [Test] public void ReverseTheAccordionFromAPartialSave()
        {
            var a=Lab();
            int id=panels[0];
            Assert.True(a.Extend(id,true));
            At(a,1.6m);
            var w=a.Bus.Wing(id);
            Assert.AreEqual(.5,w.Spread,1e-10);
            Assert.AreEqual(0,w.Roll);
            Assert.AreEqual(0,a.Bus.Generation);
            Assert.AreEqual(WingDrive.Watts,a.DriveLoad,1e-8);
            Assert.AreEqual(a.Bus.Capacity-1.6*WingDrive.Watts,a.Bus.Charge,1e-6);
            Assert.True(a.Bus.Wing(panels[1]).Stowed);
            var other=Lab(1.6m,a.Save());
            var u=other.Bus.Wing(id);
            Assert.AreEqual(w.Progress,u.Progress,1e-12);
            Assert.True(other.Extend(id,false));
            Assert.AreEqual(w.Pitch,u.Pitch,1e-12);
            At(other,2);
            Assert.Less(u.Extension,w.Extension);
            At(other,3.2m);
            Assert.True(u.Stowed);
            Assert.Zero(other.Bus.ArraySpan);
            Assert.AreEqual(other.Bus.Capacity-3.2*WingDrive.Watts,other.Bus.Charge,1e-6);
        }

        [Test] public void ActuatorsShareTheLastJoulesAndFreezeWithoutCurrent()
        {
            double demand=OpticalBay.Watts+2*WingDrive.Watts;
            var a=Lab(0,ChargeAtSave(Lab().Save(),demand*.8));
            Assert.True(a.Extend(true));
            Assert.True(a.MoveBay(port,BayStop.Working));
            At(a,30);
            Assert.That(a.Bus.Charge,Is.EqualTo(0).Within(1e-6));
            Assert.AreEqual(.5,a.Bus.Bay(port).Shutter,1e-7);
            Assert.AreEqual(demand*.8/30,a.DriveLoad,1e-7);
            foreach(int id in panels)
                Assert.AreEqual(.8/WingDrive.Duration,a.Bus.Wing(id).Progress,1e-7);
            var restored=Lab(30,a.Save());
            At(restored,120);
            Assert.AreEqual(0,restored.Bus.Generation);
            Assert.AreEqual(0,restored.DriveLoad);
            Assert.AreEqual(a.Bus.Wing(panels[1]).Spread,restored.Bus.Wing(panels[1]).Spread,1e-8);
            restored.Advance(At(120.2m,500),Deck,false,false,false);
            var wing=restored.Bus.Wing(panels[1]);
            Assert.True(wing.Spring);
            Assert.AreEqual(.6/WingDrive.Duration,wing.Progress,1e-6);
            restored.Advance(At(122,500),Deck,false,false,false);
            Assert.True(wing.Stowed);
            Assert.False(wing.Spring);
            Assert.Zero(restored.Bus.Charge);
        }

        [Test] public void OneLongCoastCannotProducePowerWhileStillFolded()
        {
            var a=Lab(0,ChargeAtSave(Lab().Save(),3500));
            var site=At(0);
            var sky=math.mul(math.transpose(site.Frame["elyria"].Rotation.Axes),site.Light.Direction);
            Assert.True(a.Extend(panels[0],true));
            a.Advance(At(8,0,sky),Deck,false,false,false);
            Assert.Greater(a.Bus.Generation,0);
            Assert.AreEqual(3500-WingDrive.Duration*WingDrive.Watts+(8-WingDrive.Duration)*a.Bus.Generation,
                a.Bus.Charge,1e-6);
            Assert.That(a.DriveLoad,Is.EqualTo(WingDrive.Duration*WingDrive.Watts/8).Within(1e-7));
        }

        [Test] public void TrackingStartsAfterTheLastHingeHasLocked()
        {
            var a=Lab();
            var id=panels[1];
            Assert.True(a.Extend(id,true));
            var w=a.Bus.Wing(id);
            At(a,3.2m);
            Assert.AreEqual(1,w.Spread,1e-9);
            Assert.AreEqual(0,w.Roll,1e-9);
            Assert.Zero(a.Bus.Generation);
            At(a,4);
            Assert.True(w.Moving);
            var target=ScienceBus.Normal(a.Site,a.Bus.Find(id),out double radians);
            Assert.AreEqual(radians*.5,w.Roll,1e-6);
            double motion=w.Roll;
            var b=Lab(4,a.Save());
            Assert.AreEqual(motion,b.Bus.Wing(id).Roll,1e-9);
            Assert.True(b.Extend(id,false));
            Assert.AreEqual(motion,b.Bus.Wing(id).Roll,1e-9);
            At(b,4.8m);
            Assert.AreEqual(0,b.Bus.Wing(id).Roll,1e-9);
            At(a,4.8m);
            Assert.True(w.Ready);
            var world=ScienceBus.Normal(a.Site,a.Bus.Find(id),out double angle);
            Assert.That(math.length(target-world),Is.LessThan(.001));
            Assert.AreEqual(angle,w.Roll,1e-8);
            var n=a.Bus.Find(id).rotation*Quaternion.AngleAxis((float)w.Roll*Mathf.Rad2Deg,Vector3.right)*Vector3.forward;
            Assert.Less(math.distance(world,math.mul(a.Site.Attitude,new double3(n.x,-n.z,n.y))),1e-6);
        }

        [Test] public void PosesNotSwitchesDetermineHingeContinuity()
        {
            var a=Lab();
            a.Extend(true);
            var w=a.Bus.Wing(panels[0]);
            for(int i=0;i<=48;i++)
            {
                At(a,i/10m);
                Assert.That(w.Extension,Is.InRange(0d,1d));
                var pivot=new Vector3((float)WingDrive.Foot,0,(float)w.Slider);
                for(int j=0;j<WingDrive.Leaves;j++)
                {
                    int sign=j%2==0?1:-1;
                    var rotation=Quaternion.AngleAxis(-sign*(float)math.degrees(w.HalfAngle),Vector3.up);
                    var centre=Vector3.right*(float)(WingDrive.Foot+(j+.5)*w.Pitch);
                    var ends=rotation*new Vector3((float)WingDrive.HalfWidth,0,-sign*(float)WingDrive.Offset);
                    Assert.Less(Vector3.Distance(pivot,centre-ends),2e-6f);
                    pivot=centre+ends;
                }
            }
        }

        [Test] public void RejectForeignJointsAndForgedPositionsEvenWithRecomputedHash()
        {
            var a=Lab();
            a.Extend(true);
            At(a,1.25m);
            string save=a.Save();
            Assert.Throws<InvalidDataException>(()=>Lab(1.25m,Edit(save,"\"seconds\":1.25","\"seconds\":16.25")));
            Assert.Throws<InvalidDataException>(()=>Lab(1.25m,Edit(save,"\"opening\":true","\"opening\":false")));
            var key="\"hinges\":[{\"part\":"+panels[0]+",";
            Assert.Throws<InvalidDataException>(()=>Lab(1.25m,Edit(save,key,"\"hinges\":[{\"part\":"+computer+",")));
        }
    }
}

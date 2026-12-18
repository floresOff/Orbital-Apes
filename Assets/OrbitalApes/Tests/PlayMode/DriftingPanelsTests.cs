#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator DetachedHardwareKeepsEveryUnfoldedPanel()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Обсерватория");yield return null;
            var workshop=view.Workbench;
            var booster=workshop.Drawing.parts.Single(p=>p.kind==K.TankS);
            workshop.Selected=booster.id;
            view.PlaceModule(K.SolarWing);
            int wing=workshop.Drawing.parts.Single(p=>p.parent==booster.id && p.kind==K.SolarWing).id;
            yield return null;
            Assert.True(view.RollOut(),view.BuildIssue);yield return null;yield return null;
            view.Clock.SetRate(0);

            // An orbital fixture isolates the instant of the second separation.
            var date=view.Snapshot;
            var ship=view.ContactFlight;
            var home=date["elyria"];
            var up=math.normalize(ship.Working.Position);
            var along=math.normalize(math.cross(up,home.Rotation.Axes.c1));
            double radius=home.Body.Radius+180000d;
            var axes=new double3x3(along,math.cross(up,along),up);
            var node=new AirNode(up*radius,along*math.sqrt(home.Body.Mu/radius),axes,double3.zero,ship.AirState.Heat);
            var motor=ship.Motor;
            motor.Released=true;
            var orders=ship.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Hold;orders.Hold=axes;
            ship.ResumePowered(date,date.Instant,0,1,PhysicsMode.Active,node,motor,orders,ContactPhase.Free,default);
            view.TriggerStage();
            yield return null;
            Assert.NotNull(view.Payload.Bus.Wing(wing));
            Assert.True(view.Payload.Extend(wing,true));
            yield return RunDrive(5);
            Assert.True(view.Payload.Bus.Wing(wing).Ready);
            var before=view.Payload.Bus.Wing(wing);
            view.TriggerStage();
            yield return null;yield return null;
            Assert.True(ship.IsSatellite);
            Assert.Null(view.Payload.Bus.Wing(wing));
            Assert.AreEqual(before.Roll,view.Payload.DetachedWing(wing).Roll,1e-8);
            Assert.False(view.Payload.Extend(wing,true));
            var index=ship.Debris.Select((section,i)=>(section,i)).Single(pair=>pair.section.Parts.Any(p=>p.id==wing)).i;
            Assert.True(view.FollowDebris(index));
            yield return RunDrive(3);
            yield return InterfaceReview("UnpoweredWing",3);
            var piece=ship.Debris[index];
            var module=piece.Parts.Single(p=>p.id==wing);
            float Tip()
            {
                var filter=Object.FindObjectsByType<MeshFilter>().Single(f=>f.name=="Отделение • "+piece.Name);
                return filter.sharedMesh.vertices.Max(v=>Vector3.Dot(v+piece.Origin-module.position,module.rotation*Vector3.right));
            }
            Assert.That(Tip(),Is.InRange(3.88f,3.98f));
            var save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));
            yield return null;yield return null;
            Assert.AreEqual(before.Roll,view.Payload.DetachedWing(wing).Roll,1e-8);
            Assert.That(Tip(),Is.InRange(3.88f,3.98f));
            Assert.False(view.Payload.Bus.Deployed);
        }
    }
}
#endif

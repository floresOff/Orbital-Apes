#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator SectionFlight(bool orbital,bool ocean=false)
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap(orbital?"Стрела":"Вектор");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var ship=view.ContactFlight;
            var date=view.Snapshot;
            var home=date[view.Catalogue.Index("elyria")];
            var up=math.normalize(ship.Working.Position);
            if(ocean)
            {
                var off=math.normalize(VenetsRelief.Up+VenetsRelief.Basis.c2*(1910/home.Body.Radius));
                Assert.True(view.Ground.Ocean(off));
                Assert.Less(view.Ground.BedHeight(off),-20);
                Debug.Log("Offshore release depth, m = "+(-view.Ground.BedHeight(off)).ToString("R"));
                up=math.mul(home.Rotation.Axes,off);
            }
            var along=math.normalize(math.cross(up,home.Rotation.Axes.c1));
            var radius=orbital?home.Body.Radius+180000:ocean?home.Body.Radius+155:math.length(ship.Working.Position)+146;
            var centre=up*radius;
            var velocity=orbital?along*math.sqrt(home.Body.Mu/radius):
                math.cross(home.Rotation.Spin,centre)-up*28+along*6;
            var axes=new double3x3(along,math.cross(up,along),up);
            var node=new AirNode(centre,velocity,axes,double3.zero,ship.AirState.Heat);
            var motor=ship.Motor;
            motor.Released=true;
            var orders=ship.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Hold;orders.Hold=axes;
            ship.ResumePowered(date,date.Instant,0,1,PhysicsMode.Active,node,motor,orders,ContactPhase.Free,default);
            Assert.True(ship.Stage(date));
            if(orbital)Assert.True(ship.Stage(date));
            yield return null;
            Assert.AreEqual(orbital?3:1,view.SectionModelCount);
        }

        static int DebrisMeshes()=>Resources.FindObjectsOfTypeAll<Mesh>().Count(m=>m.name.StartsWith("Отделение •"));

        [UnityTest] public IEnumerator PersistentBoostersStayAfterTwoCutsAndRestore()
        {
            int before=DebrisMeshes();
            yield return SectionFlight(true);
            var sim=view.ContactFlight;
            var start=sim.State.Instant;
            var first=sim.Debris[0];
            var o=sim.Orders;o.Ignition=false;
            sim.Command(view.Snapshot,o);
            for(int i=1;i<=5;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start.Total+4*i));
                yield return null;
            }
            Assert.AreSame(first,sim.Debris[0]);
            Assert.AreEqual(start.Total+20,first.Instant.Total);
            Assert.AreEqual(3,view.SectionModelCount);
            Assert.AreEqual(before+3,DebrisMeshes());
            Assert.False(view.FollowDebris(3));
            Tap("Unplug");yield return null;
            Assert.AreEqual(0,view.SectionIndex);
            yield return InterfaceReview("TrailingBooster",3);
            Tap("ChevronRight");yield return null;
            Assert.AreEqual(1,view.SectionIndex);
            view.CentreTrial();yield return null;
            Assert.False(view.CloseProbe);
            Assert.AreEqual(3,view.SectionModelCount);
            view.WatchProbe();yield return null;
            Assert.AreEqual(1,view.SectionIndex);
            Tap("К аппарату    Home");yield return null;
            Assert.AreEqual(-1,view.SectionIndex);
            string state=sim.SaveSections();
            var save=view.CaptureFlight();
            Assert.True(save.Contains(state));
            Assert.False(view.RestoreFlight(save.Replace(state,"broken")));
            Assert.AreSame(sim,view.ContactFlight);
            Assert.True(view.RestoreFlight(save));
            yield return null;yield return null;
            Assert.AreNotSame(sim,view.ContactFlight);
            Assert.AreEqual(state,view.ContactFlight.SaveSections());
            Assert.AreEqual(before+3,DebrisMeshes());
            view.ReturnToPort();yield return null;yield return null;
            Assert.IsTrue(view.LaunchLab);
            Assert.True(view.Clock.Paused);
            Assert.AreEqual(state,view.ContactFlight.SaveSections());
            Assert.False(Object.FindObjectsByType<MeshFilter>().Any(x=>x.sharedMesh && x.sharedMesh.name.StartsWith("Отделение •")));
            view.PortLaunch();yield return null;yield return null;
            Assert.AreEqual(3,view.SectionModelCount);
            Assert.AreEqual(state,view.ContactFlight.SaveSections());
            view.EndTrial();yield return null;yield return null;
            Assert.Zero(view.SectionModelCount);
            Assert.AreEqual(before,DebrisMeshes());
        }

        [UnityTest] public IEnumerator BreakupInDeepWaterDoesNotIgniteTheTank()
        {
            yield return SectionFlight(false,true);
            var sim=view.ContactFlight;
            Assert.True(view.FollowDebris(0));
            for(int i=0;i<24 && sim.Debris[0].Breakup.Target==ContactTarget.None;i++)
            {
                view.Clock.Jump(.24);
                yield return null;
            }
            var part=sim.Debris[0];
            Assert.AreEqual(ContactTarget.Sea,part.Breakup.Target);
            Assert.Greater(part.Breakup.Fuel,10000);
            Assert.False(part.Breakup.Ignited);
            view.Clock.Jump(.25);
            yield return InterfaceReview("SeaSplash",2);
            Assert.Greater(view.VisibleImpacts,0);
            for(int i=0;i<2;i++){view.Clock.Jump(.26);yield return null;}
            var packet=sim.SaveSections();
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;yield return null;
            sim=view.ContactFlight;
            Assert.AreEqual(packet,sim.SaveSections());
            part=sim.Debris[0];
            Assert.True(view.FollowDebris(0));
            for(int i=0;i<23;i++)
            {
                view.Clock.Jump(.25);
                yield return null;
            }
            Assert.AreEqual(SectionState.Afloat,part.Phase);
            Assert.Less(math.abs(math.dot(math.normalize(part.State.Position),part.State.Axes.c2)),.0001);
            Assert.Zero(view.VisibleImpacts);
            yield return InterfaceReview("Afloat",3);
            view.EndTrial();yield return null;yield return null;
            Assert.Zero(view.SectionModelCount);
        }

        [UnityTest] public IEnumerator FollowFallingTankThroughIgnitionAndRest()
        {
            int before=DebrisMeshes();
            yield return SectionFlight(false);
            var sim=view.ContactFlight;
            var start=sim.State.Instant;
            Assert.True(view.FollowDebris(0));
            // Obey the same near-ground time step limit as the flight UI.
            for(int i=1;i<=10;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(start.Total+.26m*i));
                yield return null;
            }
            Assert.AreEqual(start.Total+2.6m,sim.State.Instant.Total);
            yield return InterfaceReview("Falling",4);
            Assert.AreEqual(SectionState.Free,sim.Debris[0].Phase);
            for(int k=0;k<23 && sim.Debris[0].Breakup.Target==ContactTarget.None;k++)
            {
                view.Clock.Jump(.12);
                yield return null;
            }
            var part=sim.Debris[0];
            Assert.AreEqual(ContactTarget.Rock,part.Breakup.Target);
            Assert.True(part.Breakup.Ignited);
            Assert.Greater(part.Breakup.Speed,25);
            Assert.Greater(sim.Debris.Count,1);
            view.Clock.Jump(.22);
            yield return InterfaceReview("TankBurst",2);
            Assert.Greater(view.VisibleImpacts,0);
            var stamp=part.Instant;
            yield return null;
            Assert.AreEqual(stamp,part.Instant);
            for(int k=0;k<20;k++)
            {
                view.Clock.Jump(.3);
                yield return null;
            }
            yield return InterfaceReview("Wreckage",3);
            Assert.Zero(view.VisibleImpacts);
            Assert.AreEqual(SectionState.Grounded,part.Phase);
            Assert.AreSame(part,sim.Debris[view.SectionIndex]);
            Assert.True(part.Charred);
            Assert.AreEqual(sim.Debris.Count,view.SectionModelCount);
            Assert.AreEqual(ModuleKind.MotorL,part.Parts.Single().kind);
            var collar=sim.Debris.Single(b=>b.Parts.Count==1 && b.Parts[0].kind==ModuleKind.Decoupler);
            Assert.True(view.FollowDebris(sim.Debris.ToList().IndexOf(collar)));
            yield return InterfaceReview("CollarImpact",1);
            // Independent support check against every real vertex, including
            // the fitted D1 truss rather than only its metadata cylinder.
            var ring=Object.FindObjectsByType<MeshFilter>().Single(x=>x.sharedMesh &&
                x.sharedMesh.name=="Отделение • "+collar.Name);
            var home=view.Snapshot[view.Catalogue.Index("elyria")];
            var inverse=math.transpose(home.Rotation.Axes);
            double clearance=double.PositiveInfinity;
            foreach(var v in ring.sharedMesh.vertices)
            {
                var p=collar.State.Position+math.mul(collar.State.Axes,new double3(v.x,-v.z,v.y));
                var fixedPoint=math.mul(inverse,p);
                var dir=math.normalize(fixedPoint);
                double gap=math.length(p)-home.Body.Radius-view.Ground.SupportHeight(dir,view.Ground.SurfaceHeight(dir));
                clearance=math.min(clearance,gap);
            }
            Debug.Log("D1 minimum terrain clearance, m = "+clearance.ToString("R"));
            Assert.Greater(clearance,-.04);
            Assert.Less(clearance,.13);
            string state=sim.SaveSections();
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;yield return null;
            Assert.AreEqual(state,view.ContactFlight.SaveSections());
            view.EndTrial();yield return null;yield return null;
            Assert.Zero(view.VisibleImpacts);
            Assert.AreEqual(before,DebrisMeshes());
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<Material>().Any(x=>x.name=="Отделение • выброс"));
        }
    }
}
#endif

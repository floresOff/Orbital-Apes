#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator CarrierDraft()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Носитель");yield return null;yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            Assert.AreEqual(K.Fairing,view.Workbench.Active.kind);
            Assert.AreEqual(2,view.VisibleFairingPanels);
        }

        static IEnumerator PullKnot(int n,Vector2 shift)
        {
            var handle=GameObject.Find("Сечение "+n).GetComponent<RectTransform>();
            Vector2 start=RectTransformUtility.WorldToScreenPoint(null,handle.TransformPoint(handle.rect.center));
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                void Move(Vector2 at,ushort b,Vector2 d=default)=>
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=b,delta=d});
                yield return PositionTestMouse(mouse,start);
                Move(start,1);yield return null;
                Move(start+shift*.5f,1,shift*.5f);yield return null;
                Move(start+shift,1,shift*.5f);yield return null;
                Move(start+shift,0);yield return null;yield return null;
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest,Timeout(120000)] public IEnumerator CarrierPadToOrbitUnderGuidance()=>FlyCarrier(false);
        [UnityTest,Timeout(120000)] public IEnumerator LaunchAndMeasureTwoSpectra()=>FlyCarrier(true);

        IEnumerator FlyCarrier(bool spectral)
        {
            yield return CarrierDraft();
            if(spectral)
            {
                var lens=view.Workbench.Drawing.parts.Single(p=>p.kind==K.Observatory);
                view.Workbench.Selected=lens.id;
                view.PlaceModule(K.Spectrograph);
                yield return null;
                Assert.AreEqual(K.Spectrograph,view.Workbench.Active.kind);
                Assert.AreEqual(view.Workbench.Selected,view.Workbench.Drawing.Find(lens.id).parent);
                Assert.Zero(view.VisibleFairingPanels,"The editor cuts away the shroud to show the selected instrument");
                Assert.NotNull(view.BuildPlan,view.BuildIssue);
                var cover=FairingProfile.All(view.Workbench.Drawing.parts).Single();
                Assert.AreEqual(2,cover.Leaves.Count);
                Assert.IsFalse(cover.Tight);
                Assert.IsTrue(cover.Covers(lens.id));
                Assert.IsTrue(cover.Covers(view.Workbench.Selected));
                view.FrameVehicle(true);
                yield return InterfaceReview("PrismStack",3);
            }
            Tap("На стартовую А");yield return null;yield return null;
            var ship=view.ContactFlight;
            double radius=view.Snapshot[view.Catalogue.Index("elyria")].Body.Radius;
            int deck=ship.Stack.Parts.Single(FairingProfile.IsBase).id;
            int glass=view.Payload.Bus.First(K.Observatory).id;
            Assert.True(view.Payload.Bus.Enclosed(glass));
            if(spectral)
            {
                Assert.NotNull(view.Payload.Spectrometer(glass));
                Assert.NotNull(view.Payload.SpectrumBlock(glass));
            }
            Tap("Автостарт");view.Clock.SetRate(0);
            bool rising=false,shed=false;
            double peak=0;
            var start=view.Snapshot.Instant.Total;
            for(int i=0;i<600;i++)
            {
                decimal time=view.Snapshot.Instant.Total;
                decimal step=System.Math.Min(4m,.29m*ship.LaunchLimit);
                view.Clock.Seek(SimulationInstant.FromSeconds(time+step));
                yield return null;
                peak=math.max(peak,ship.Loads.Dynamic);
                Assert.False(ship.SurfaceBlocked);
                Assert.Greater(view.Snapshot.Instant.Total,time);
                Assert.False(ship.Wrecked);
                if(!rising && ship.Motor.Released && ship.Clearance>12)
                {
                    Assert.True(ship.Stack.Enclosed(glass));
                    yield return InterfaceReview("CarrierLiftoff",2);
                    rising=true;
                }
                if(!shed && ship.StageIndex==1 && ship.Loads.Air.Altitude>=75000 && ship.Loads.Dynamic<200)
                {
                    Assert.True(ship.Stack.ShellOnly);
                    Assert.True(ship.EjectFairing(view.Snapshot,deck,out var issue),issue);
                    shed=true;
                    yield return null;
                    Assert.IsFalse(view.Payload.Bus.Enclosed(glass));
                }
                if(ship.Motor.Phase==LaunchPhase.Abort || ship.CanDrift)break;
            }
            Debug.Log(System.FormattableString.Invariant($"N2 climb t={view.Snapshot.Instant.Total-start} s, phase={ship.Motor.Phase} stage={ship.StageIndex} h={ship.Loads.Air.Altitude:F1} m, peakQ={peak:F1} Pa, pe={ship.CurrentOrbit.Periapsis-radius:F1} ap={ship.CurrentOrbit.Apoapsis-radius:F1} m, fuel={ship.Motor.Fuel:F1} kg"));
            Assert.True(rising);
            Assert.True(shed);
            Assert.True(ship.CanDrift);
            Assert.AreEqual(LaunchPhase.Orbit,ship.Motor.Phase);
            Assert.Greater(ship.CurrentOrbit.Periapsis,radius+150000);
            Assert.Less(ship.CurrentOrbit.Apoapsis,radius+250000);
            Assert.AreEqual(3,ship.Debris.Count);
            view.TriggerStage();
            yield return null;
            Assert.True(ship.IsSatellite);
            Assert.Zero(ship.Thrust);
            Assert.IsNull(view.Payload.ExposureBlock(glass));
            Assert.True(view.Payload.Extend(true));
            yield return RunDrive(5.1m);
            var lab=view.Payload;
            var arrays=lab.Bus.Parts.Where(p=>p.kind==K.SolarWing).Select(p=>lab.Bus.Wing(p.id)).ToArray();
            Assert.AreEqual(2,arrays.Length);
            Assert.True(arrays.All(d=>d.Ready));
            Assert.False(ship.Wrecked);
            Assert.Greater(ship.CurrentOrbit.Periapsis,radius+140000);
            yield return InterfaceReview("CarrierArrival",3);
            Assert.True(view.OpenOptics(glass));
            yield return InterfaceReview("CarrierViewfinder",4);
            var moons=new[]{view.Catalogue.Index("selena"),view.Catalogue.Index("phobris")};
            int target=moons.Where(i=>new ScienceSky(lab.Site,i).Obstacle==null).DefaultIfEmpty(-1).First();
            Assert.That(target,Is.GreaterThanOrEqualTo(0),"At least one moon visible at test epoch");
            var spec=OpticalTrain.For(K.Observatory);
            double distance=math.distance(lab.Site.Observer,view.Snapshot[target].Position);
            int zoom=spec.Suggested(2*math.asin(view.Catalogue[target].Radius/distance));
            view.SetPointing(0,0,zoom,target);
            yield return null;yield return null;
            Tap("Навести аппарат");yield return null;
            Assert.AreEqual(Sas.Track,ship.Orders.Assist);
            var date=view.Snapshot.Instant.Total;
            for(int i=1;i<=25;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(date+i));
                yield return null;
                if(i>4 && math.distance(math.normalize(view.Sight.To(target)),view.Sight.Forward)<.00001)break;
            }
            Assert.That(math.distance(math.normalize(view.Sight.To(target)),view.Sight.Forward),Is.LessThan(.0001));
            Assert.Zero(ship.Thrust);
            if(spectral)
            {
                Assert.IsNull(lab.SpectrumBlock(glass));
                Tap("Спектр");yield return null;yield return null;
                Assert.True(view.MeasuringSpectrum);
                yield return InterfaceReview("PrismFinder",2);
            }
            else yield return InterfaceReview("MoonFinder",2);
            double power=lab.Bus.Charge;
            Tap(spectral?"Снять спектр":"Сделать снимок");yield return null;yield return null;
            Assert.AreEqual(power-spec.Joules-(spectral?SpectralTrace.Joules:0),lab.Bus.Charge,1e-4,view.OpticsStatus);
            Assert.NotNull(view.LastFrame,view.OpticsStatus);
            var image=view.LastFrame.Image;
            Assert.AreEqual(view.Catalogue[target].Id,image.Main?.id,view.OpticsStatus);
            Assert.Greater(image.Main.pixels,4096);
            Assert.False(image.Main.edge);
            if(spectral)
            {
                yield return PrismComparison(image);
                yield break;
            }
            Assert.IsNull(image.Spectrum);
            KeepPlate("FirstLight");
            Debug.Log(System.FormattableString.Invariant($"S8 orbit t={view.Snapshot.Instant.Total-start} s, target={image.Main.id}, pixels={image.Main.pixels}, angleRad={2*math.asin(.5*math.distance(math.normalize(view.Sight.To(target)),view.Sight.Forward)):G6}, solar={lab.Bus.Generation:F2} W, charge={lab.Bus.Charge:F2} J"));
            Tap("Снимки");yield return InterfaceReview("FirstLightGallery",2);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;
            Assert.AreEqual(image.digest,view.Payload.Records.Single().data.Image.digest);
            Assert.True(arrays.All(d=>view.Payload.Bus.Wing(d.Part).Ready));
        }

        [UnityTest] public IEnumerator DeployCarrierFairingInFlight()
        {
            yield return CarrierDraft();
            int deck=view.Workbench.Selected;
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var ship=view.ContactFlight;
            var date=view.Snapshot;
            var home=date[view.Catalogue.Index("elyria")];
            var up=math.normalize(ship.Working.Position);
            var along=math.normalize(math.cross(up,home.Rotation.Axes.c1));
            double r=home.Body.Radius+180000;
            var axes=new double3x3(along,math.cross(up,along),up);
            var state=new AirNode(up*r,along*math.sqrt(home.Body.Mu/r),axes,double3.zero,ship.AirState.Heat);
            var motor=ship.Motor;
            motor.Released=true;
            var orders=ship.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Hold;orders.Hold=axes;
            ship.ResumePowered(date,date.Instant,0,1,PhysicsMode.Active,state,motor,orders,ContactPhase.Free,default);
            Assert.True(ship.Stage(date));
            ship.Command(date,orders);
            yield return RunDrive(.6m);
            Assert.True(ship.Stack.ShellOnly);
            var lab=view.Payload;
            int panel=lab.Bus.First(K.SolarWing).id;
            Assert.True(lab.Bus.Enclosed(panel));
            Assert.False(lab.Extend(panel,true));
            Assert.NotNull(lab.ExposureBlock(lab.Bus.First(K.Observatory).id));
            Assert.False(view.OpenOptics(lab.Bus.First(K.Observatory).id));

            // Probe the visible fairing in screen space, including its mesh above the base ring.
            Vector2 point=default;
            for(int i=1;i<=38;i++)
            {
                var pixel=new Vector2(Screen.width*.5f,Screen.height*(.5f+.01f*i));
                if(view.PartUnderPointer(pixel)!=deck)continue;
                point=pixel;
                break;
            }
            yield return InterfaceReview("PayloadInOrbit",2);
            Assert.AreNotEqual(Vector2.zero,point);
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return RightPress(mouse,point);
                Assert.AreEqual(deck,view.InspectedId);
                ModuleButton("Приблизить");
                yield return InterfaceReview("ClosedFairing",3);
                double fuel=ship.Motor.Fuel;
                ModuleButton("Сбросить створки");
                yield return null;
                Assert.AreEqual(3,ship.Debris.Count);
                Assert.AreEqual(fuel,ship.Motor.Fuel,1e-5);
                Assert.False(lab.Bus.Enclosed(panel));
                Assert.IsNull(lab.ExposureBlock(lab.Bus.First(K.Observatory).id));
                yield return RunDrive(.77m);
                Assert.AreEqual(3,view.SectionModelCount);
                Assert.True(view.InspectClose);
                yield return InterfaceReview("Jettison",2);
                Assert.False(ship.Wrecked);
                Assert.True(ship.Debris.All(d=>d.Strike.Target==ContactTarget.None));
                Assert.True(lab.Extend(panel,true));
                Assert.True(lab.Bus.Extended(panel));
                ModuleButton("X");yield return null;
                var save=view.CaptureFlight();
                Assert.True(view.RestoreFlight(save));
                yield return null;yield return null;
                Assert.True(view.Payload.Bus.Extended(panel));
                Assert.AreEqual(3,view.SectionModelCount);
                yield return RunDrive(2);
                Assert.True(view.ContactFlight.Stage(view.Snapshot));
                yield return null;yield return null;
                Assert.AreEqual(4,view.SectionModelCount);
                Assert.True(view.ContactFlight.IsSatellite);
                Assert.NotNull(view.Payload.Bus.First(K.FlightComputer));
                Assert.True(view.Payload.Bus.Extended(panel));
                yield return RunDrive(.98m);
                yield return InterfaceReview("FreeSatellite",3);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator ShapeTheLaunchFairingAndUndoTheWholeEdit()
        {
            yield return CarrierDraft();
            string before=view.Workbench.Drawing.Encode();
            double mass=view.Workbench.Drawing.InitialMass;
            long hardware=new LaunchQuote(view.Workbench.Drawing).Hardware;
            yield return InterfaceReview("Carrier",3);
            Tap("Форма и раскрытие");yield return null;
            Assert.True(view.FairingDeskOpen);
            Assert.True(view.PreviewFairing.Automatic);
            Assert.False(view.PreviewFairing.Tight);
            yield return InterfaceReview("Envelope",2);
            Tap("Раздвинуть");yield return null;
            for(int i=0;i<6;i++)yield return null;
            yield return InterfaceReview("Spread",2);
            Tap("3");yield return null;yield return null;
            Assert.AreEqual(3,view.VisibleFairingPanels);
            int count=view.PreviewFairing.Points.Count;
            int shoulder=count-4;
            float r=view.PreviewFairing.Points[shoulder].x;
            yield return PullKnot(shoulder+1,new Vector2(Screen.height*.02f,0));
            Assert.False(view.PreviewFairing.Automatic);
            Assert.Greater(view.PreviewFairing.Points[shoulder].x,r);
            Tap("Добавить");yield return null;
            Assert.AreEqual(count+1,view.PreviewFairing.Points.Count);
            Tap("Груз");yield return null;yield return null;
            Assert.Zero(view.VisibleFairingPanels);
            Assert.AreEqual(before,view.Workbench.Drawing.Encode());
            Tap("Отмена");yield return null;yield return null;
            Assert.AreEqual(before,view.Workbench.Drawing.Encode());
            Assert.AreEqual(2,view.VisibleFairingPanels);
            Tap("Форма и раскрытие");yield return null;
            Tap("4");yield return null;yield return null;
            yield return PullKnot(shoulder+1,new Vector2(Screen.height*.023f,0));
            yield return InterfaceReview("Shoulder",2);
            Tap("Применить");yield return null;yield return null;
            Assert.False(view.FairingDeskOpen);
            Assert.AreEqual(4,view.VisibleFairingPanels);
            Assert.Greater(view.Workbench.Drawing.InitialMass,mass);
            Assert.Greater(new LaunchQuote(view.Workbench.Drawing).Hardware,hardware);
            Assert.AreEqual(view.Workbench.Drawing.InitialMass,view.BuildPlan.Budgets[0].StartMass,.0001);
            Tap("Undo2");yield return null;
            Assert.AreEqual(before,view.Workbench.Drawing.Encode());
            Assert.AreEqual(2,view.VisibleFairingPanels);
            Tap("Redo2");yield return null;
            Assert.AreEqual(4,view.VisibleFairingPanels);
        }
    }
}
#endif

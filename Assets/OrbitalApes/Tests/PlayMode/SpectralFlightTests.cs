#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static void CheckPlot()
        {
            var plot=Object.FindAnyObjectByType<SpectralPlot>();
            Assert.NotNull(plot);
            var screen=plot.rectTransform;
            Vector2 Point(float x)=>RectTransformUtility.WorldToScreenPoint(null,screen.TransformPoint(
                Rect.NormalizedToPoint(screen.rect,new Vector2(x,.5f))));
            var click=new PointerEventData(EventSystem.current){position=Point(.25f)};
            plot.OnPointerDown(click);
            Assert.AreEqual(16,plot.Channel);
            click.position=Point(.75f);plot.OnDrag(click);
            Assert.AreEqual(48,plot.Channel);
            click.position=Point(1.05f);plot.OnDrag(click);
            Assert.AreEqual(64,plot.Channel);
            click.position=Point(-.01f);plot.OnDrag(click);
            Assert.Zero(plot.Channel);
        }

        static void LogTrace(PhotoPlate plate)
        {
            var s=plate.Spectrum;
            Assert.NotNull(s);
            Assert.Greater(s.Detections,0);
            Assert.True(s.ColourTemperature(out double k),s.subject);
            Debug.Log(System.FormattableString.Invariant(
                $"L6 {s.subject} | {s.samples} / {s.pixels} | {s.Detections} | {s.steradians:G8} sr | {k:F3} K | {s.Total(SpectralTrace.Channel(.55)):G6} | {s.Total(s.ShortBand):G6}"));
        }

        // Two live exposures from one launch: resolve a moon, then physically
        // slew the detached O5/Prism satellite to its home world.
        IEnumerator PrismComparison(PhotoPlate moon)
        {
            LogTrace(moon);
            KeepPlate("PrismMoon");
            Tap("Снимки");yield return null;yield return null;
            Tap("Спектр");yield return null;yield return null;
            CheckPlot();
            Tap("Тепловой ИК");yield return InterfaceReview("PrismMoon",3);
            Tap("К снимку");yield return null;
            Tap("ArrowLeft");yield return null;yield return null;
            Assert.True(view.MeasuringSpectrum);
            int home=view.Catalogue.Index("elyria");
            view.SetPointing(0,0,0,home);
            yield return null;
            Tap("Навести аппарат");yield return null;
            var date=view.Snapshot.Instant.Total;
            for(int i=1;i<=35;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(date+i));
                yield return null;
                if(i>4 && math.distance(math.normalize(view.Sight.To(home)),view.Sight.Forward)<.00001)break;
            }
            Assert.That(math.distance(math.normalize(view.Sight.To(home)),view.Sight.Forward),Is.LessThan(.0002));
            var globe=Object.FindAnyObjectByType<OrbitalApes.Planets.PlanetSurface>();
            Assert.NotNull(globe);
            yield return InterfaceReview("PrismNadir",4);
            Tap("Снять спектр");yield return null;yield return null;
            var earth=view.LastFrame.Image;
            Assert.AreEqual(globe.Scheduler.Visible,globe.Chunks.Active.Count(c=>c.Renderer.enabled));
            Assert.AreNotSame(moon,earth,view.OpticsStatus);
            Assert.AreEqual("elyria",earth.Main.id,view.OpticsStatus);
            Assert.True(earth.footprint);
            Assert.AreNotEqual(moon.spectrum,earth.spectrum);
            LogTrace(earth);
            KeepPlate("PrismPlanet");
            Tap("Последний снимок");yield return null;yield return null;
            Tap("Спектр");yield return null;
            Tap("Видимый");yield return InterfaceReview("PrismPlanet",3);
            Tap("Закрепить для сравнения");yield return null;
            Tap("Кадр 1");yield return null;
            Tap("Ближний ИК");yield return InterfaceReview("PrismCross",2);
            Assert.True(Object.FindObjectsByType<UnityEngine.UI.Text>().Any(t=>t.text.Contains("Пунктир    /    Элирия")));
            Tap("Убрать сравнение");yield return null;
            Tap("Все камеры");yield return null;
            Assert.True(GameObject.Find("Со спектром"));
            Tap("Линейка");yield return null;yield return null;
            Assert.True(Object.FindAnyObjectByType<ImageCaliper>());
            Assert.False(Object.FindAnyObjectByType<SpectralPlot>());
            Tap("Спектр");yield return null;
            Assert.True(Object.FindAnyObjectByType<SpectralPlot>());
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;yield return null;
            var inventory=view.Payload.Records;
            Assert.AreEqual(2,inventory.Count);
            Assert.AreEqual(moon.spectrum,inventory[0].data.Image.spectrum);
            Assert.AreEqual(earth.spectrum,inventory[1].data.Image.spectrum);
            Assert.False(Object.FindAnyObjectByType<SpectralPlot>());
        }

        [UnityTest] public IEnumerator InsertPrismIntoMeridianAndDeploy()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Меридиан");yield return null;
            var tube=view.Workbench.Active;
            Assert.AreEqual(K.Reflector,tube.kind);
            view.PlaceModule(K.Spectrograph);
            yield return null;
            Assert.IsNotNull(view.BuildPlan,view.BuildIssue);
            var ring=view.Workbench.Active;
            Assert.AreEqual(K.Spectrograph,ring.kind);
            Assert.AreEqual(ring.id,view.Workbench.Drawing.Find(tube.id).parent);
            view.FrameVehicle(true);
            yield return InterfaceReview("PrismBay",3);
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var p=view.Payload;
            Assert.AreEqual(ring.id,p.Spectrometer(tube.id).id);
            Assert.False(view.OpenOptics(tube.id,true));
            Assert.True(p.MoveBay(tube.id,BayStop.Working));
            yield return RunDrive(5.5m);
            var stage=view.ContactFlight.Stack;
            var mount=GameObject.Find("O4 • Каретка").transform.parent;
            var camera=view.GetComponent<Camera>();
            Vector2 point=camera.WorldToScreenPoint(mount.TransformPoint(ring.position-stage.AxisOrigin));
            Assert.AreEqual(ring.id,view.PartUnderPointer(point),"The new ring must have its own hit target");
            Assert.True(view.InspectModule(point));
            yield return InterfaceReview("PrismControl",2);
            ModuleButton("Открыть спектрометр");
            yield return null;
            Assert.True(view.MeasuringSpectrum);
            Assert.NotNull(p.SpectrumBlock(tube.id));
            Assert.False(view.TakePhoto(),"The local air is not a vacuum");
            Assert.Zero(p.Records.Count);
            yield return InterfaceReview("PrismGas",2);
            Tap("Спектр");yield return null;yield return null;
            Assert.False(view.MeasuringSpectrum);
            Assert.True(view.TakePhoto());
            yield return null;yield return null;
            Assert.NotNull(view.LastFrame);
            Assert.IsNull(view.LastFrame.Image.Spectrum);
        }
    }
}
#endif

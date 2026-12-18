using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using S=OrbitalApes.Celestial.SpectralTrace;

namespace OrbitalApes.Tests
{
    // One fixed synthetic focal plane. Flight tests exercise the URP depth
    // and identity pass. Here the exact accepted rays and axes are controlled.
    public sealed class SpectrumTests
    {
        static readonly OpticalTrain Train=OpticalTrain.For(K.Observatory);
        CelestialSnapshot frame;
        int eye,host,ring,home;
        byte[] image;

        [OneTimeSetUp] public void Make()
        {
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            home=system.Index("elyria");
            frame=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(24670));
            var map=new Texture2D(Train.Width,Train.Height,TextureFormat.RGB24,false);
            var pixels=new Color32[Train.Width*Train.Height];
            Array.Fill(pixels,new Color32(62,95,185,255));
            map.SetPixels32(pixels);map.Apply();
            image=map.EncodeToJPG(90);
            UnityEngine.Object.DestroyImmediate(map);
        }

        VehicleWorkshop Stack(K kind=K.Observatory)
        {
            var w=new VehicleWorkshop();
            host=w.Add(K.FlightComputer);
            eye=w.Add(kind,Mount.Top);
            w.Selected=host;
            w.Add(K.Whip,Mount.Side,1,135);
            w.Selected=host;w.Add(K.TankS);w.Add(K.MotorS);
            w.Selected=host;
            ring=w.Add(K.Spectrograph,Mount.Top);
            return w;
        }
        VehicleStage Deck(VehicleWorkshop w=null)=>VehiclePlan.Prepare((w??Stack()).Drawing).Stages[0];
        ScienceSite Site(int world=-1,double altitude=180000,int phase=1)
        {
            if(world<0)world=home;
            var state=frame[world];
            var up=phase==0?math.mul(state.Rotation.Axes,VenetsRelief.Up):
                math.normalize(frame[0].Position-state.Position)*phase;
            var r=up*(state.Body.Radius+altitude);
            return new ScienceSite(frame,world,new Cartesian(r,math.cross(state.Rotation.Spin,r)),
                double3x3.identity,SiteMode.Flight);
        }

        SciencePayload Lab(ScienceSite? site=null,VehicleStage deck=null,string save=null,ResearchArchive archive=null)=>
            new(archive??new ResearchArchive(),VenetsRelief.Up,null,site??Site(),deck??Deck(),saved:save);

        ExposureMeter Sensor(int index,int radius=16,bool spectral=true)
        {
            var meter=new ExposureMeter(frame.System.Count,Train,spectral);
            for(int y=0;y<Train.Height;y++)
            for(int x=0;x<Train.Width;x++)
            {
                bool on=math.abs(x-Train.Width/2)<=radius && math.abs(y-Train.Height/2)<=radius;
                meter.Add(x,y,on?index:-1,new Color32(62,95,185,255));
            }
            return meter;
        }

        ScienceReading Record(SciencePayload p,int target,bool spectral=true,int radius=16,int step=0)
        {
            var pose=new LensPose(p.Site,default,0,0,target);
            var meter=Sensor(target,radius,spectral);
            Assert.True(p.Expose(eye,step,pose,meter,image,spectral),p.Message);
            var r=p.Records.Last().data;
            Assert.True(Experiment.Valid(r));
            return r;
        }

        [Test] public void CompactCatalogueProvidesFourteenBondFractions()
        {
            Assert.Null(frame[0].Body.BondAlbedo);
            for(int i=1;i<frame.System.Count;i++)
                Assert.That(frame[i].Body.BondAlbedo,Is.InRange(0d,1d));
            Assert.AreEqual(.29,frame[home].Body.BondAlbedo);
        }

        [TestCase(59)]
        [TestCase(283)]
        [TestCase(3856)]
        public void PlanckIntegralAndMaximumUseRadiancePerMicrometre(double t)
        {
            double total=0,best=0,peak=0;
            const double step=.002;
            for(double u=-7;u<13;u+=step)
            {
                double lambda=Math.Exp(u);
                double l=S.Planck(lambda,t);
                total+=l*lambda*step;
                if(l>best){best=l;peak=lambda;}
            }
            Assert.That(total*Math.PI/(S.Sigma*Math.Pow(t,4)),Is.EqualTo(1).Within(1e-6));
            Assert.That(peak*t,Is.EqualTo(2897.77).Within(4));
            Assert.Zero(S.Planck(.01,2));
        }

        [Test] public void EqualLogIntervalsAndNoOffByOneInCursor()
        {
            for(int i=0;i<S.Bins;i++)
            {
                Assert.AreEqual(i,S.Channel(S.Wavelength(i)));
                Assert.Greater(S.Width(i),0);
            }
            Assert.AreEqual(.28,S.Wavelength(0),1e-12);
            Assert.AreEqual(28,S.Wavelength(S.Bins-1),1e-12);
            Assert.AreEqual(0,S.Channel(.01));
            Assert.AreEqual(S.Bins-1,S.Channel(100));
        }

        [TestCase(K.Observatory)]
        [TestCase(K.Reflector)]
        public void InsertExtractUndoAndConnectThroughOneSocket(K kind)
        {
            var w=Stack(kind);
            var p=Lab(deck:Deck(w));
            Assert.AreEqual(ring,p.Spectrometer(eye)?.id);
            Assert.That((w.Active.Top-w.Drawing.Find(eye).Bottom).sqrMagnitude,Is.LessThan(1e-9f));
            Assert.AreEqual(ring,w.Drawing.Find(eye).parent);
            Assert.AreEqual(kind==K.Reflector,p.SpectrumBlock(eye)!=null);
            Assert.True(w.Extract());
            Assert.Null(w.Drawing.Find(ring));
            Assert.AreEqual(host,w.Drawing.Find(eye).parent);
            Assert.That((w.Active.Top-w.Drawing.Find(eye).Bottom).sqrMagnitude,Is.LessThan(1e-9f));
            w.History(false);
            Assert.AreEqual(ring,w.Drawing.Find(eye).parent);
            w.History(false);
            Assert.AreEqual(host,w.Drawing.Find(eye).parent);
            w.History(true);
            Assert.AreEqual(ring,w.Drawing.Find(eye).parent);
        }

        [Test] public void MisalignedDetachedAndIncompatibleReceiversCannotSample()
        {
            var w=Stack();
            var st=Deck(w);
            var p=Lab(deck:st);
            var adapter=p.Bus.Find(ring);
            adapter.position+=Vector3.right*.008f;
            Assert.Null(p.Spectrometer(eye));
            adapter.position-=Vector3.right*.008f;
            adapter.rotation=Quaternion.AngleAxis(20,Vector3.forward);
            Assert.Null(p.Spectrometer(eye));
            adapter.rotation=Quaternion.identity;
            p.Bus.Find(eye).parent=host;
            Assert.Null(p.Spectrometer(eye));
            Assert.False(S.Supports(K.PanCamera));
            Assert.False(S.Supports(K.SurveyCamera));
            Assert.False(S.Supports(K.Telescope));
        }

        [Test] public void OneRequestOneChargeOrdinaryFramesStayUnchanged()
        {
            var p=Lab();
            double a=p.Bus.Charge;
            var photo=Record(p,home,false);
            Assert.Null(photo.Image.Spectrum);
            Assert.AreEqual(1,photo.Image.version);
            Assert.AreEqual(a-Train.Joules,p.Bus.Charge,1e-6);
            var r=Record(p,home);
            Assert.AreEqual(2,r.Image.version);
            Assert.AreEqual(2,p.Records.Count);
            Assert.AreEqual(ring,r.Image.Spectrum.adapter);
            Assert.AreEqual(512,r.Image.Spectrum.samples);
            Assert.Greater(p.Records.Last().Size,p.Records.First().Size);
            Assert.AreEqual(a-2*Train.Joules-S.Joules,p.Bus.Charge,1e-6);
        }

        [Test] public void OnlyVisibleSamplesOnTheIdentifiedDiscCanWrite()
        {
            var p=Lab();
            double a=p.Bus.Charge;
            var pose=new LensPose(p.Site,default,0,0,0);
            Assert.False(p.Expose(eye,0,pose,Sensor(-1),image,true));
            Assert.False(p.Expose(eye,0,pose,Sensor(0,1),image,true));
            Assert.False(p.Expose(eye,0,pose,Sensor(home),image,true),"The host planet is behind the camera");
            Assert.False(p.Expose(eye,0,pose,Sensor(0,20,false),image,true));
            Assert.False(p.Expose(eye,0,pose,Sensor(0),new byte[]{0},true));
            Assert.Zero(p.Records.Count);
            Assert.AreEqual(a,p.Bus.Charge);
        }

        [Test] public void GasOrLowPowerStillAllowsPlainExposure()
        {
            var p=Lab(Site(altitude:300));
            Assert.IsNotNull(p.SpectrumBlock(eye));
            Assert.IsNull(p.ExposureBlock(eye));
            var kit=Deck();
            var log=JObject.Parse(Lab(deck:kit).Save().Substring(65));
            log["cells"][0]["joules"]=Train.Joules;
            string body=log.ToString(Newtonsoft.Json.Formatting.None);
            var low=Lab(deck:kit,save:CelestialSystem.Hash(body)+" "+body);
            Assert.IsNotNull(low.SpectrumBlock(eye));
            Assert.IsNull(low.ExposureBlock(eye));
            Record(low,home,false);
            Assert.That(low.Bus.Charge,Is.EqualTo(0).Within(1e-5));
        }

        [Test] public void PhysicalDiscsAndFitsAroundEveryWorld()
        {
            for(int i=1;i<frame.System.Count;i++)
            {
                var p=Lab(Site(i,altitude:3000000));
                var s=Record(p,i).Image.Spectrum;
                Assert.AreEqual(frame[i].Body.Id,s.subject);
                Assert.IsFalse(s.star);
                Assert.That(s.Detections,Is.GreaterThan(0),s.subject);
                Assert.That(s.Maximum,Is.InRange(0,64));
                Assert.True(s.ratio.All(x=>x>=0 && double.IsFinite(x) && x<=40.00001));
                double flux=frame.System.LuminosityWatts/(4*Math.PI*math.distancesq(frame[0].Position,frame[i].Position));
                double t=S.Equilibrium(flux,frame[i].Body.BondAlbedo.Value);
                double l=S.Wavelength(s.LongBand);
                Assert.AreEqual(S.Planck(l,t),s.emission[s.LongBand],1e-8);
                bool fit=s.ColourTemperature(out double k);
                if(fit)Assert.That(k/t,Is.EqualTo(1).Within(.02),s.subject);
                TestContext.WriteLine(FormattableString.Invariant(
                    $"{s.subject} | {s.Detections} | {S.Wavelength(s.Maximum):F3} | {s.scatter[S.Channel(.55)]:G6} | {s.emission[s.ShortBand]:G6} | {t:F3} | {(fit?k:-1):F3}"));
            }
        }

        [Test] public void StarHasNoReflectedStarlightAndFitIsNotACatalogueLookup()
        {
            var s=Record(Lab(),0).Image.Spectrum;
            Assert.True(s.star);
            Assert.AreEqual("aurelis",s.subject);
            Assert.That(s.scatter.All(x=>x==0));
            Assert.True(s.ColourTemperature(out double k));
            Assert.AreEqual(frame.System.StarTemperature,k,.001);
            for(int i=0;i<S.Bins;i++)s.emission[i]=S.Planck(S.Wavelength(i),4687);
            Assert.True(s.ColourTemperature(out double changed));
            Assert.AreEqual(4687,changed,.001);
            s.ratio[s.ShortBand]=6;
            Assert.False(s.ColourTemperature(out _));
        }

        [Test] public void RealPhaseSuppressesOnlyReflectedLight()
        {
            var day=Record(Lab(),home).Image.Spectrum;
            var night=Record(Lab(Site(phase:-1)),home).Image.Spectrum;
            int visible=S.Channel(.55);
            Assert.Greater(day.scatter[visible],1);
            Assert.That(day.Detected(visible));
            Assert.AreEqual(0,night.scatter[visible]);
            Assert.IsFalse(night.Detected(visible));
            Assert.AreEqual(day.emission,night.emission);
            Assert.True(night.Detected(night.LongBand));
            Assert.True(day.ColourTemperature(out double t));
            Assert.True(night.ColourTemperature(out double bare));
            Assert.That(t,Is.EqualTo(bare).Within(1));
            Assert.That(t,Is.InRange(240,270));
            TestContext.WriteLine(FormattableString.Invariant(
                $"Day/night at 0.55 um | {day.scatter[visible]:F5} | {night.scatter[visible]:F5} | {day.Detections} | {night.Detections} | fitted {t:F3} / {bare:F3}"));
        }

        [Test] public void NarrowerFieldLosesPhotonsPerPixelButKeepsRadiance()
        {
            var p=Lab();
            var wide=Record(p,home).Image.Spectrum;
            var narrow=Record(p,home,step:6).Image.Spectrum;
            Assert.That(wide.steradians/narrow.steradians,Is.EqualTo(144).Within(.1));
            Assert.AreEqual(wide.emission,narrow.emission);
            Assert.That(wide.ratio[wide.ShortBand],Is.GreaterThan(narrow.ratio[narrow.ShortBand]));
            Assert.AreEqual(wide.samples,narrow.samples);
        }

        [Test] public void PacketChecksumSurvivesRestoreAndRejectsChangedSample()
        {
            var kit=Deck();
            var p=Lab(deck:kit);
            var shot=Record(p,home);
            var loaded=Lab(deck:kit,archive:p.Archive,save:p.Save());
            var copy=loaded.Records.Single().data;
            Assert.AreEqual(shot.Image.spectrum,copy.Image.spectrum);
            Assert.AreEqual(shot.Image.digest,copy.Image.digest);
            Assert.AreEqual(shot.Image.spectrum,Record(loaded,home).Image.spectrum);
            var plate=copy.Image;
            var s=plate.Spectrum;
            s.ratio[15]=double.NaN;
            Assert.False(plate.Valid(copy));
            plate.spectrum="{";Assert.False(plate.Valid(copy));
            plate.spectrum=shot.Image.spectrum+" ";Assert.False(plate.Valid(copy));
            plate.spectrum=shot.Image.spectrum;
            plate.Spectrum.star=true;
            Assert.False(plate.Valid(copy));
            plate.version=1;
            Assert.False(plate.Valid(copy));
        }

        [Test] public void PartialRadioPacketSurvivesSaveBeforeStudyInVenets()
        {
            var st=Deck();
            var initial=Site(phase:0);
            var p=Lab(initial,st);
            var first=Record(p,home);
            var item=p.Records.Single();
            Assert.AreEqual(LinkState.Ready,p.Bus.Link.State);
            Assert.AreEqual(K.Whip,p.Bus.Link.Antenna);
            Assert.True(p.Queue(item,true));
            double duration=item.Size/p.Bus.Link.Rate;
            double power=p.Bus.Charge;
            double watts=p.Bus.Link.Watts;
            ScienceSite At(double seconds)
            {
                var t=SimulationInstant.FromSeconds(frame.Instant.Total+(decimal)seconds);
                var snapshot=CelestialEphemeris.EvaluateAll(frame.System,t);
                return new ScienceSite(snapshot,home,initial.Local,initial.Attitude);
            }
            var half=At(duration*.5);
            p.Advance(half,st,false,false,false);
            Assert.That(item.uploaded/item.Size,Is.EqualTo(.5).Within(.0001));
            Assert.IsEmpty(p.Archive.Items);
            var restored=Lab(half,st,p.Save(),p.Archive);
            restored.Advance(At(duration+.05),st,false,false,false);
            Assert.True(restored.Records.Single().sent,restored.Message);
            Assert.That(power-restored.Bus.Charge,Is.EqualTo(duration*watts).Within(.05));
            var receipt=restored.Archive.Lookup(first.id);
            Assert.NotNull(receipt);
            Assert.AreEqual(first.Image.spectrumDigest,receipt.Data.Image.spectrumDigest);
            Assert.AreEqual(first.Image.spectrum,receipt.Data.Image.spectrum);
            Assert.IsFalse(receipt.Returned);
            Assert.True(restored.Archive.Study(first.id));
            Assert.IsFalse(restored.Archive.Study(first.id));
            Assert.AreEqual(first.Image.Credit,restored.Archive.Points);
            TestContext.WriteLine(FormattableString.Invariant(
                $"L6 downlink | {item.Size} KiB | {(power-restored.Bus.Charge):F3} J | {restored.Archive.Points} points"));
        }

        [Test] public void OneSpectrumOnASurvivingCarrierCanAlsoReturnWithoutRadio()
        {
            var st=Deck();
            var initial=Site(phase:0);
            var p=Lab(initial,st);
            var r=Record(p,home);
            Assert.IsEmpty(p.Archive.Items);
            var time=SimulationInstant.FromSeconds(frame.Instant.Total+2m);
            var snapshot=CelestialEphemeris.EvaluateAll(frame.System,time);
            var ground=math.mul(snapshot[home].Rotation.Axes,VenetsRelief.Up)*(snapshot[home].Body.Radius+54);
            var site=new ScienceSite(snapshot,home,new Cartesian(ground,double3.zero),initial.Attitude,SiteMode.Ground);
            p.Advance(site,st,false,false,false);
            Assert.AreEqual(1,p.Recovered);
            Assert.AreEqual(0,p.Sent);
            var receipt=p.Archive.Lookup(r.id);
            Assert.True(receipt.Returned);
            Assert.AreEqual(r.Image.spectrum,receipt.Data.Image.spectrum);
        }

        [Test] public void ComparingBrightnessRespectingTwoIndependentNoiseFloors()
        {
            var a=Record(Lab(),home).Image.Spectrum;
            var b=Record(Lab(),home).Image.Spectrum;
            int bin=S.Channel(.55);
            Assert.AreEqual(S.Contrast.Unresolved,a.Compare(b,bin,out var equal));
            Assert.Zero(equal);
            b.scatter[bin]*=1.02;
            Assert.AreEqual(S.Contrast.Unresolved,a.Compare(b,bin,out _));
            b.scatter[bin]=a.scatter[bin]*3;
            Assert.AreEqual(S.Contrast.Fainter,a.Compare(b,bin,out var ratio));
            Assert.AreEqual(3,ratio,.001);
            Assert.AreEqual(S.Contrast.Brighter,b.Compare(a,bin,out var inverse));
            Assert.AreEqual(ratio,inverse,1e-10);
            a.ratio[bin]=2.999;
            Assert.AreEqual(S.Contrast.Missing,a.Compare(b,bin,out _));
            Assert.AreEqual(S.Contrast.Missing,b.Compare(a,bin,out _));
        }

        [Test] public void SameSceneSameTopicOnlyNewInformationEarnsScience()
        {
            var p=Lab();
            int Deposit(ScienceReading r)
            {
                Assert.True(p.Archive.Receive(r,false));
                Assert.True(p.Archive.Study(r.id));
                return p.Archive.Points;
            }
            var plain=Record(p,home,false);
            int a=Deposit(plain);
            var spec=Record(p,home);
            Assert.AreEqual(plain.Image.Topic,spec.Image.Topic);
            Assert.That(spec.Image.Credit-plain.Image.Credit,Is.InRange(2,16));
            int b=Deposit(spec);
            Assert.AreEqual(a+spec.Image.Credit-plain.Image.Credit,b);
            var last=Record(p,home);
            var index=new ExposureIndex(p.Archive,p);
            Assert.AreEqual(3,index.All.Count);
            Assert.AreEqual(2,index.Select("elyria",null,false,false,true).Count);
            Assert.AreEqual(last.id,index.Select(null,null,true,true,true).Single().Reading.id);
            Assert.AreEqual(b,Deposit(last));
            Assert.AreEqual(1,p.Archive.Topics);
        }
    }
}

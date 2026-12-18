using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class ContactWindowTests
    {
        CelestialSystem system;
        VehicleStage stack;
        int home;
        static readonly double3 Station=VenetsRelief.Up;
        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            home=system.Index("elyria");
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            int tank=w.Add(K.TankS);
            w.Add(K.MotorS);
            void Side(K kind,int angle)
            {
                w.Selected=tank;
                w.Add(kind,Mount.Side,1,angle);
            }
            Side(K.Whip,0);Side(K.Gravimeter,90);Side(K.Battery,180);Side(K.Dish,270);
            stack=VehiclePlan.Compile(w.Drawing).Stages[0];
        }

        ScienceSite Site(SimulationInstant start,int orientation=1,double h=187000,bool burning=false)
        {
            var frame=CelestialEphemeris.EvaluateAll(system,start);
            var body=frame[home];
            var up=math.mul(body.Rotation.Axes,Station)*orientation;
            var east=math.normalize(math.cross(body.Rotation.Spin,up));
            double r=body.Body.Radius+h;
            return new ScienceSite(frame,home,new Cartesian(up*r,east*math.sqrt(body.Body.Mu/r)),
                double3x3.identity,engineFiring:burning);
        }

        static ScienceSite Later(ScienceSite start,double dt)
        {
            var arc=new UniversalArc(start.Local,start.Body.Mu,start.Frame.Instant);
            var date=SimulationInstant.FromSeconds(start.Frame.Instant.Total+(decimal)dt);
            Assert.IsTrue(arc.TryAt(date,out var state));
            return new ScienceSite(CelestialEphemeris.EvaluateAll(start.Frame.System,date),
                start.Primary,state,start.Attitude);
        }

        SciencePayload Lab(ScienceSite site,string saved=null)=>
            new(new ResearchArchive(),Station,n=>new Survey(2,1,1,2,6,27,1),site,stack,saved:saved);

        Downlink Link(ScienceSite site,double dt)=>new(Later(site,dt),Station,stack.Parts);

        [TestCase(0L)]
        [TestCase(-8300601L)]
        [TestCase(238929112000L)]
        public void AcquisitionAndLossBracketRealCallsAndLeaveFlightUnchanged(long second)
        {
            var site=Site(new SimulationInstant(second,970103002),-1);
            var lab=Lab(site);
            string before=lab.Save();
            var pass=lab.NextContact();
            Assert.IsTrue(pass.Available && pass.Fits(lab));
            Assert.AreEqual(LinkState.Occulted,lab.Bus.Link.State);
            Assert.That(pass.Open,Is.GreaterThan(50));
            Assert.IsFalse(pass.Truncated);
            Assert.AreEqual(LinkState.Occulted,Link(site,pass.Open-.02).State);
            Assert.AreEqual(LinkState.Ready,Link(site,pass.Open+.02).State);
            Assert.AreEqual(LinkState.Ready,Link(site,pass.Close-.02).State);
            Assert.AreEqual(LinkState.Occulted,Link(site,pass.Close+.02).State);
            Assert.AreEqual(pass.Open,lab.NextContact().Open);
            Assert.AreEqual(before,lab.Save());
            Assert.That(pass.Evaluations,Is.LessThan(480));
            var slot=pass.Budget(0,double.PositiveInfinity);
            TestContext.WriteLine(FormattableString.Invariant(
                $"contact epoch={site.Frame.Instant} aos={pass.Open:F3} los={pass.Close:F3} peak={pass.PeakRate:F4} KiB/s gross={slot.CapacityKiB:F2} KiB cost={slot.TransmitJ:F2} J checks={pass.Evaluations}"));
        }

        [TestCase(0L)]
        [TestCase(-23061098711L)]
        [TestCase(833190110235L)]
        public void CloseRangeMatchesFullEphemerisInEveryGraphSample(long epoch)
        {
            var site=Site(new SimulationInstant(epoch,9102003),-1);
            CompareRay(site,Lab(site).NextContact());
        }

        static void SameFields(in Downlink expected,in Downlink actual)
        {
            Assert.AreEqual(expected.State,actual.State);
            Assert.AreEqual(expected.Obstacle,actual.Obstacle);
            Assert.AreEqual(expected.Distance,actual.Distance);
            Assert.AreEqual(expected.Elevation,actual.Elevation);
            Assert.AreEqual(expected.Rate,actual.Rate);
            Assert.AreEqual(expected.Watts,actual.Watts);
            Assert.AreEqual(expected.Transmitter,actual.Transmitter);
        }

        void CompareRay(in ScienceSite site,ContactWindow pass)
        {
            Assert.True(pass.Available,pass.Reason);
            for(int i=0;i<ContactWindow.Strips;i++)
            {
                double offset=pass.Open+pass.Duration*(i+.5)/ContactWindow.Strips;
                SameFields(Link(site,offset),pass.LinkAt(i));
            }
        }

        [Test] public void OnFarSideOfPhobrisTheMoonItselfBlocksVenetsUntilAcquisition()
        {
            int m=system.Index("phobris");
            const double r=26000;
            Assert.Less(r,WarpSafety.Influence(system,m));
            // At AE0 + 72000 s Phobris passes within two degrees of the station zenith.
            var sky=CelestialEphemeris.EvaluateAll(system,new SimulationInstant(72000));
            var away=math.normalize(sky[m].Position-sky[home].Position);
            var up=math.mul(sky[home].Rotation.Axes,Station);
            Assert.Greater(math.dot(away,up),.999);
            var axis=math.normalize(math.cross(sky[m].Rotation.Spin,away));
            var local=new Cartesian(away*r,axis*math.sqrt(system[m].Mu/r));
            var site=new ScienceSite(sky,m,local,double3x3.identity);
            var lab=Lab(site);
            Assert.AreEqual(LinkState.Occulted,lab.Bus.Link.State);
            Assert.AreEqual(system[m].Name,lab.Bus.Link.Obstacle);
            var pass=lab.NextContact();
            Assert.Greater(pass.Open,1,pass.Reason);
            Assert.AreEqual(system[m].Name,Link(site,pass.Open-.02).Obstacle);
            CompareRay(site,pass);
        }

        [Test] public void AlreadyInViewReportsRemainderAndAntennaChangesInvalidateEstimate()
        {
            var site=Site(default);
            var lab=Lab(site);
            var a=lab.NextContact();
            Assert.IsTrue(a.Available);
            Assert.AreEqual(0,a.Open);
            Assert.That(a.Duration,Is.InRange(20,800));
            Assert.AreEqual(K.Dish,a.LinkAt(0).Antenna);
            int dish=lab.Bus.First(K.Dish).id;
            Assert.True(lab.ConnectRadio(dish,false));
            Assert.False(a.Fits(lab));
            var b=lab.NextContact();
            Assert.AreEqual(K.Whip,b.LinkAt(0).Antenna);
            Assert.Less(b.PeakRate,a.PeakRate);
            Assert.True(lab.ConnectRadio(lab.Bus.First(K.Whip).id,false));
            Assert.AreEqual(LinkState.NoAntenna,lab.Bus.Link.State);
            Assert.IsFalse(lab.NextContact().Available);
            Assert.True(lab.ConnectRadio(dish,true));
            Assert.AreEqual(a.Open,lab.NextContact().Open);
        }

        [Test] public void WindowIntegralMatchesDenseReferenceAndRemainingQueue()
        {
            var site=Site(default,-1);
            var lab=Lab(site);
            Assert.True(lab.ConnectRadio(lab.Bus.First(K.Dish).id,false));
            var pass=lab.NextContact();
            Assert.True(pass.Available);
            double volume=0;
            const int n=320;
            for(int i=0;i<n;i++)
            {
                double offset=pass.Open+pass.Duration*(i+.5)/n;
                var chan=new Downlink(Later(site,offset),Station,stack.Parts,offline:new List<int>{lab.Bus.First(K.Dish).id});
                volume+=chan.Rate*pass.Duration/n;
            }
            var b=pass.Budget(0,volume*2);
            Assert.That(b.CapacityKiB,Is.EqualTo(volume).Within(volume*.00005));
            Assert.That(b.TransmitJ,Is.EqualTo(24*pass.Duration).Within(.00001));
            double half=pass.Open+.5*pass.Duration;
            Assert.That(pass.Budget(half,1).TransmitJ,Is.InRange(.99,1.05));
            Assert.Less(pass.Budget(half,0).CapacityKiB,b.CapacityKiB);
            Assert.Zero(pass.Budget(pass.Close,200).TransmitJ);
            Assert.Zero(pass.Budget(pass.Close+1,200).CapacityKiB);
            TestContext.WriteLine(FormattableString.Invariant(
                $"integral A2 reference={volume:F5} KiB midpoint={b.CapacityKiB:F5} KiB delta={b.CapacityKiB-volume:F5} KiB"));
        }

        [Test] public void NoHypotheticalForecastOnPadDuringBurnOrInGas()
        {
            foreach(var site in new[]{Site(default,1,100),Site(default,burning:true)})
            {
                var radio=Lab(site).NextContact();
                Assert.False(radio.Available);
                Assert.IsNotEmpty(radio.Reason);
                Assert.Zero(radio.Evaluations);
            }
        }

        [Test] public void NewArcOrNewPayloadRequiresASeparateEstimate()
        {
            var site=Site(default,-1);
            var lab=Lab(site);
            var pass=lab.NextContact();
            Assert.False(pass.Fits(Lab(site)));
            lab.Advance(Later(site,12),stack,false,false,true);
            Assert.True(pass.Fits(lab));
            lab.Advance(Site(new SimulationInstant(13),-1,188312),stack,false,false,false);
            Assert.False(pass.Fits(lab));
        }

        [Test] public void PriorityResumesInPlaceAndDoesNotMutateTheAcquisitionLog()
        {
            var site=Site(default);
            var lab=Lab(site);
            for(int i=0;i<3;i++)Assert.True(lab.Capture(K.Gravimeter));
            var original=lab.Records.Select(p=>p.data.id).ToArray();
            Assert.AreEqual(3,lab.QueueAll());
            var oldest=lab.Records[0];
            var latest=lab.Records[2];
            double t=oldest.Size*.24/lab.Bus.Link.Rate;
            var at=Later(site,t);
            lab.Advance(at,stack,false,false,true);
            Assert.That(oldest.uploaded/oldest.Size,Is.EqualTo(.24).Within(.0001));
            Assert.True(lab.SendFirst(latest));
            Assert.AreSame(latest,lab.Active);
            Assert.False(lab.SendFirst(new Specimen()));
            var list=new List<Specimen>();
            var restored=Lab(at,lab.Save());
            var remain=restored.QueueView(list);
            Assert.That(remain,Is.EqualTo(3*oldest.Size-oldest.uploaded).Within(.0000001));
            Assert.AreEqual(latest.data.id,list[0].data.id);
            Assert.AreEqual(original[0],list[1].data.id);
            Assert.AreEqual(original[1],list[2].data.id);
            restored.Advance(Later(site,t+1.1*latest.Size/lab.Bus.Link.Rate),stack,false,false,true);
            CollectionAssert.AreEqual(original,restored.Records.Select(p=>p.data.id));
            Assert.AreEqual(1,restored.Sent);
            Assert.True(restored.Records[2].sent);
            Assert.IsFalse(restored.SendFirst(restored.Records[2]));
            Assert.AreSame(restored.Records[0],restored.Active);
            Assert.Greater(restored.Active.uploaded,oldest.uploaded);
            Assert.True(restored.SendFirst(restored.Records[1]));
            Assert.True(restored.Queue(restored.Records[1],false));
            Assert.AreSame(restored.Records[0],restored.Active);
            Assert.True(restored.Queue(restored.Records[1],true));
            Assert.AreSame(restored.Records[0],restored.Active);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WarpCreditsOnlyTheVisibleFractionOfTheLastStep(bool acquisition)
        {
            var site=Site(default,acquisition?-1:1);
            var probe=Lab(site).NextContact();
            double edge=acquisition?probe.Open:probe.Close;
            var start=Later(site,edge-(acquisition?6:.06));
            var lab=Lab(start);
            // Use A2, a 24 W load with no moving devices or solar inputs.
            Assert.True(lab.ConnectRadio(lab.Bus.First(K.Dish).id,false));
            for(int i=0;i<12;i++)Assert.True(lab.Capture(K.Gravimeter));
            lab.QueueAll();
            double initial=lab.Bus.Charge;
            var stop=Later(site,edge+(acquisition?.06:6));
            lab.Advance(stop,stack,false,false,true);
            double seconds=(initial-lab.Bus.Charge)/24;
            Assert.That(seconds,Is.EqualTo(.06).Within(.011));
            Assert.AreEqual(acquisition?LinkState.Ready:LinkState.Occulted,lab.Bus.Link.State);
            TestContext.WriteLine(FormattableString.Invariant(
                $"contact edge={(acquisition?"open":"close")} dt=6.06 visible={seconds:F6} s charge={initial-lab.Bus.Charge:F6} J"));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void SynchronousOrbitCanReportAnOpenEndedPassOrNoContact(int sign)
        {
            var site=Site(default);
            var fixedUp=site.Frame[home].Rotation;
            var pole=math.normalize(fixedUp.Spin);
            var n=math.normalize(site.Local.Position);
            var equator=math.normalize(n-pole*math.dot(n,pole))*sign;
            double radius=Math.Pow(site.Body.Mu/math.lengthsq(fixedUp.Spin),1d/3);
            var state=new Cartesian(equator*radius,math.cross(fixedUp.Spin,equator*radius));
            var lab=Lab(new ScienceSite(site.Frame,home,state,site.Attitude));
            var pass=lab.NextContact();
            Assert.AreEqual(21600,pass.Horizon,.0001);
            Assert.AreEqual(sign>0,pass.Available);
            Assert.AreEqual(sign>0,pass.Truncated);
            Assert.AreEqual(sign>0?pass.Horizon:0,pass.Close,.0001);
            Assert.That(pass.Evaluations,Is.LessThan(480));
            if(sign<0)Assert.IsNotEmpty(pass.Reason);
        }

        [Test] public void ElevationUsesTheRotatingStationAndAnExactHorizon()
        {
            var site=Site(new SimulationInstant(9321));
            var up=math.normalize(site.Local.Position);
            Assert.That(Lab(site).Bus.Link.Elevation,Is.EqualTo(90).Within(.00001));
            var east=math.normalize(site.Local.Velocity);
            var state=new Cartesian(up*(site.Body.Radius+54)+east*900000,site.Local.Velocity);
            var lab=Lab(new ScienceSite(site.Frame,home,state,site.Attitude));
            Assert.AreEqual(LinkState.Ready,lab.Bus.Link.State);
            Assert.That(lab.Bus.Link.Elevation,Is.EqualTo(0).Within(.000001));
        }

        [Test] public void ForecastStopsAtGasInsteadOfProjectingASubterraneanPass()
        {
            var site=Site(default);
            var down=math.normalize(site.Local.Position)*-630;
            var arc=new Cartesian(site.Local.Position,site.Local.Velocity*.84+down);
            var pass=Lab(new ScienceSite(site.Frame,home,arc,site.Attitude)).NextContact();
            var orbit=new UniversalArc(arc,site.Body.Mu,site.Frame.Instant);
            Assert.AreEqual(orbit.Crossing(site.Body.Radius+site.Air.Top,false),pass.Horizon,.0001);
            Assert.That(pass.Horizon,Is.InRange(2,240));
            Assert.LessOrEqual(pass.Close,pass.Horizon);
        }

        [Test] public void RapidCoastFromBlackoutToBlackoutCanDeliverWithinAPass()
        {
            var site=Site(default,-1);
            var lab=Lab(site);
            for(int i=0;i<6;i++)Assert.True(lab.Capture(K.Gravimeter));
            var first=lab.Records[4];
            lab.QueueAll();lab.SendFirst(first);
            var pass=lab.NextContact();
            double power=lab.Bus.Charge;
            var stop=Later(site,pass.Close+100);
            lab.Advance(stop,stack,false,false,true);
            Assert.AreEqual(6,lab.Sent);
            Assert.IsNull(lab.Active);
            Assert.AreEqual(LinkState.Occulted,lab.Bus.Link.State);
            Assert.AreEqual(first.data.id,lab.Archive.Items[0].Data.id);
            var budget=pass.Budget(0,6*first.Size);
            Assert.That(power-lab.Bus.Charge,Is.EqualTo(budget.TransmitJ).Within(.005));
        }

        [Test] public void OldSavesNeedNoPriorityAndDuplicateClaimsAreInvalid()
        {
            var site=Site(default);
            var lab=Lab(site);
            Assert.True(lab.Capture(K.Gravimeter));
            Assert.True(lab.Capture(K.Gravimeter));
            lab.QueueAll();
            string legacy=lab.Save().Substring(65).Replace(",\"first\":false","");
            var restored=Lab(site,CelestialSystem.Hash(legacy)+" "+legacy);
            Assert.AreSame(restored.Records[0],restored.Active);
            restored.Records[0].first=restored.Records[1].first=true;
            Assert.Throws<System.IO.InvalidDataException>(()=>Lab(site,restored.Save()));
        }

        [Test] public void BenchWindowBuildAndReadWithoutMovingTheClock()
        {
            var lab=Lab(Site(default,-1));
            lab.NextContact();
            long total=0,bytes=0;
            const int builds=9;
            ContactWindow pass=null;
            for(int i=0;i<builds;i++)
            {
                long alloc=GC.GetAllocatedBytesForCurrentThread();
                long then=System.Diagnostics.Stopwatch.GetTimestamp();
                pass=lab.NextContact();
                total+=System.Diagnostics.Stopwatch.GetTimestamp()-then;
                bytes+=GC.GetAllocatedBytesForCurrentThread()-alloc;
            }
            double read=pass.Budget(0,1).CapacityKiB;
            long a=GC.GetAllocatedBytesForCurrentThread();
            long t=System.Diagnostics.Stopwatch.GetTimestamp();
            for(int i=0;i<2000;i++)
                if(pass.Fits(lab))read+=pass.Budget(i,3000).TransmitJ;
            long ticks=System.Diagnostics.Stopwatch.GetTimestamp()-t;
            long extra=GC.GetAllocatedBytesForCurrentThread()-a;
            double hz=System.Diagnostics.Stopwatch.Frequency;
            Assert.Greater(read,1000);
            long control=GC.GetAllocatedBytesForCurrentThread();
            var probe=new byte[4096];
            control=GC.GetAllocatedBytesForCurrentThread()-control;
            GC.KeepAlive(probe);
            if(control>=4096)Assert.Less(extra,128);
            TestContext.WriteLine(FormattableString.Invariant(
                $"Radio bench build n={builds} us={1e6*total/hz/builds:F2} bytes={bytes/builds} sample n=2000 us={1e6*ticks/hz/2000:F3} bytesTotal={extra} control4096B={control}"));
        }
    }
}

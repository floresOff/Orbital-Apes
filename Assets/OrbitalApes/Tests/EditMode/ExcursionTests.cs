using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class ExcursionTests
    {
        static readonly double3 Up=new(0,1,0),Out=new(0,0,1);
        CelestialSystem system;
        CelestialSnapshot frame;
        int home;
        BodyState World=>frame[home];
        double Radius=>World.Body.Radius;

        [OneTimeSetUp]
        public void Setup()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            home=system.Index("elyria");
            frame=CelestialEphemeris.EvaluateAll(system,default);
        }

        sealed class Floor : IContactSurface,ISeaLevel,ISeabed
        {
            public double bed;
            public bool Ocean(double3 p)=>bed<0;
            public double BedHeight(double3 p)=>bed;
            public double SurfaceHeight(double3 p)=>math.max(0,bed);
            public double3 SurfaceNormal(double3 p)=>p;
            public double SurfaceDistance(double3 p)=>math.length(p)-1200000-SurfaceHeight(p);
            public bool Prepare(double3 a,double3 b,double radius,bool fine)=>false;
            public bool Raycast(double3 from,double3 d,double length,out GroundHit hit){hit=default;return false;}
            public bool Sweep(double3 from,double3 to,double r,out GroundHit hit){hit=default;return false;}
        }

        SuitEnvironment Ground(double bed=0,double height=2)=>new(World,new Floor{bed=bed},
            Up*(Radius+height),Out,Up,default,default,height,height>4,false);

        SuitEnvironment Orbit(double t=0)
        {
            double r=Radius+180000,w=math.sqrt(World.Body.Mu/(r*r*r));
            double a=w*t;
            var centre=new double3(r*math.cos(a),r*math.sin(a),0);
            return new SuitEnvironment(World,null,centre,Out,Up,math.cross(Out*w,centre),default,4,false,true);
        }

        static CrewExcursion Exit(SuitEnvironment env,double launch=0)
        {
            var c=CrewExcursion.Begin(env,launch,false);
            c.Advance(env,launch+.001,1,Out,default);
            for(int i=1;i<=200 && !c.HandsFree;i++)
                c.Advance(env,launch+i*.1,1,Out,default);
            Assert.IsTrue(c.HandsFree,c.mode.ToString());
            return c;
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void WalkDownServiceRampAndClimbBackToHatch(int side)
        {
            var rack=new double3x3(math.cross(Out*side,Up),Out*side,Up);
            var zero=Up*(Radius+1.95);
            var lift=new CrewWalkway(zero,rack);
            var floor=new Floor();
            var e=new SuitEnvironment(World,floor,zero+Up*5,Out,Up,default,default,6,true,false,lift);
            Assert.AreEqual(double.PositiveInfinity,lift.Gap(zero));
            Assert.AreEqual(double.PositiveInfinity,lift.Gap(zero+4*rack.c0));
            Assert.AreEqual(double.PositiveInfinity,lift.Gap(zero+5*Out+1.2*rack.c0));
            Assert.AreEqual(.02,math.dot(e.LadderEnd(out _)-zero,Up),1e-7);
            Assert.AreEqual(.965,lift.Gap(zero+Out*5.95),1e-7);
            Assert.AreEqual(0,lift.Gap(zero+Out*8.6-Up*1.95),1e-7);
            var c=Exit(e);
            Assert.True(c.CanBoard(e));
            void Go(double z)
            {
                c.Advance(e,c.last+.1,1,Out,new SuitInput(0,z));
                Assert.AreEqual(SuitMode.Walk,c.mode);
                Assert.That(e.Gap(c.boots,out _),Is.EqualTo(0).Within(.00001));
            }
            for(int i=0;i<100 && math.dot(c.boots,Out)<9;i++)Go(1);
            Assert.Greater(math.dot(c.boots,Out),8.6);
            Assert.False(c.CanBoard(e));
            for(int i=0;i<125 && !c.CanBoard(e);i++)Go(-1);
            Assert.True(c.Board(e));
            for(int i=0;i<180 && c.Outside;i++)
                c.Advance(e,c.last+.1,c.mode==SuitMode.Close?0:1,Out,default);
            Assert.False(c.Outside);
            var old=new SuitEnvironment(World,floor,e.Cabin,Out,Up,default,default,6,true,false);
            var away=new SuitEnvironment(World,floor,e.Cabin,Out,Up,default,default,6,false,false,lift);
            Assert.False(away.Walkway.Enabled);
            Assert.AreEqual(old.LadderEnd(out _),away.LadderEnd(out _));
        }

        [Test] public void ClimbDownStandStillAndComeHome()
        {
            var e=Ground(height:17);
            var c=Exit(e);
            Assert.AreEqual(SuitMode.Walk,c.mode);
            Assert.AreEqual(0,e.Gap(c.boots,out _),1e-8);
            Assert.True(c.Valid(e,c.last,true));
            var previous=c.boots;
            var move=new SuitInput(1,1);
            c.Advance(e,c.last,1,Out,move);
            Assert.AreEqual(previous,c.boots);
            Assert.True(c.Board(e));
            for(int i=0;i<200 && c.Outside;i++)
                c.Advance(e,c.last+.1,c.mode==SuitMode.Close?0:1,Out,move);
            Assert.False(c.Outside);
            Assert.AreEqual(e.Seat,c.boots);
        }

        [TestCase(0,SuitMode.Walk,0)]
        [TestCase(-.17,SuitMode.Swim,-.17)]
        [TestCase(-175,SuitMode.Swim,-.49)]
        public void ShoreHasARealBottomAndFloatLine(double bed,SuitMode mode,double sink)
        {
            var e=Ground(bed);
            var c=Exit(e);
            for(int i=0;i<80;i++)c.Advance(e,c.last+.16,1,Out,new SuitInput(0,1,0,true));
            Assert.AreEqual(mode,c.mode);
            Assert.AreEqual(sink,math.length(c.boots)-Radius,1e-6);
            Assert.Greater(c.Distance(e),5.5);
            Assert.False(c.Board(e));
            Assert.AreEqual(mode==SuitMode.Walk,c.BeginTask(FieldTask.Flag,"Тест"));
            Assert.True(c.Valid(e,c.last,true));
        }

        [Test] public void SwimHasItsOwnSpeedAndNoWalkOrJumpActions()
        {
            var e=Ground(-40);
            var swimmer=Exit(e);
            Assert.False(swimmer.Jump(e));
            for(int i=0;i<60;i++)
                swimmer.Advance(e,swimmer.last+.02,1,Out,new SuitInput(0,1));
            Assert.AreEqual(.53,swimmer.Speed(e),.0001);
            for(int i=0;i<60;i++)
                swimmer.Advance(e,swimmer.last+.02,1,Out,new SuitInput(0,1,0,true,true));
            Assert.AreEqual(.83,swimmer.Speed(e),.0001);
            Assert.True(swimmer.sprint && !swimmer.low);
            Assert.That(math.length(swimmer.boots)-Radius,Is.EqualTo(-.49).Within(1e-6));
        }

        [Test] public void JumpFollowsGravityAndDoesNotTriggerStaging()
        {
            var e=Ground();
            var c=Exit(e);
            Assert.True(c.Jump(e));
            Assert.False(c.Jump(e));
            Assert.False(c.BeginTask(FieldTask.Sample));
            double top=0;
            for(int i=0;i<55;i++)
            {
                c.Advance(e,c.last+.02,1,Out,new SuitInput(0,1));
                top=math.max(top,math.length(c.boots)-Radius);
            }
            Assert.That(top,Is.InRange(.32,.39));
            Assert.AreEqual(SuitMode.Walk,c.mode);
            Assert.AreEqual(0,e.Gap(c.boots,out _),1e-8);
        }

        [Test] public void SuitSpeedIsFrameIndependentAndInheritsRotation()
        {
            var e=Ground();
            double3 Travel(double dt,int count)
            {
                var c=Exit(e);
                for(int i=0;i<count;i++)c.Advance(e,c.last+dt,1,Out,new SuitInput(0,1));
                return c.boots;
            }
            var p=Travel(.02,500);
            Assert.Less(math.distance(p,Travel(.1,100)),1e-5);
            Assert.AreEqual(10*CrewExcursion.WalkSpeed,math.distance(p,Exit(e).boots),.05);
            var r=e.Relative(p,default);
            Assert.Less(math.distance(r.Velocity,math.cross(World.Rotation.Spin,r.Position)),1e-10);
        }

        [Test] public void FreeFloatInheritsShipVelocityAndBurnCostsDeltaV()
        {
            var e=Orbit();
            var c=Exit(e);
            Assert.True(c.Jump(e));
            double start=c.last;
            for(int i=1;i<=27;i++)
            {
                e=Orbit(.1*i);
                c.Advance(e,start+i*.1,1,Out,default);
            }
            Assert.True(c.Floating);
            Assert.True(c.Valid(e,c.last,true));
            Assert.AreEqual(CrewExcursion.Pack,c.propellant,1e-10);
            Assert.AreEqual(.7,c.Speed(e),.002);
            Assert.AreEqual(1.82,c.Distance(e),.04);
            for(int i=28;i<=38;i++)c.Advance(Orbit(.1*i),start+i*.1,1,Out,new SuitInput(0,0,brake:true));
            Assert.Less(c.Speed(Orbit(3.8)),.002);
            Assert.AreEqual(.7,CrewExcursion.Pack-c.propellant,.005);
        }

        [Test] public void TetherReelsAroundOppositeSideWithEmptyPack()
        {
            var e=Orbit();
            var c=Exit(e);
            c.mode=SuitMode.Free;
            c.boots=e.Cabin-Out*4;
            c.propellant=0;
            c.velocity=e.Velocity-Out*3;
            double start=c.last;
            for(int i=1;i<=120;i++)
            {
                e=Orbit(.1*i);
                c.Advance(e,start+i*.1,1,Out,new SuitInput(0,-1));
                Assert.LessOrEqual(c.Distance(e),CrewExcursion.Cable+1e-6);
            }
            Assert.AreEqual(CrewExcursion.Cable,c.Distance(e),.03);
            Assert.True(c.Recall());
            for(int i=121;i<=430 && !c.AtHatch;i++)
            {
                e=Orbit(.1*i);
                c.Advance(e,start+.1*i,1,Out,default);
                Assert.GreaterOrEqual(math.length(e.FromHull(c.boots)),1.169);
            }
            Assert.True(c.AtHatch,c.Distance(e).ToString());
            Assert.True(c.Board(e));
        }

        [Test] public void SuitRecorderStreamsOnlyDataThenDeliversTheSamePhysicalSample()
        {
            var e=Ground();
            var bag=new FieldBag{walk=Exit(e)};
            var book=new ResearchArchive();
            var direction=math.normalize(bag.walk.boots);
            var position=e.Relative(bag.walk.boots+direction*.75,default);
            var site=new ScienceSite(frame,home,position,double3x3.identity,SiteMode.Ground);
            var survey=new Survey(1,2,0,1,1,0,3);
            Assert.True(bag.Measure(site,survey,true));
            var id=bag.data.Single().id;
            var hidden=FieldBag.Link(site,-direction);
            var clear=FieldBag.Link(site,direction);
            Assert.AreEqual(LinkState.Ready,clear.State);
            Assert.AreEqual(LinkState.Occulted,hidden.State);
            bag.sending=true;
            Assert.False(bag.Transmit(book,hidden,15));
            Assert.False(bag.Transmit(book,clear,1));
            Assert.AreEqual(24,bag.uploaded,.002);
            var raw=bag.Encode();
            bag=FieldBag.Decode(raw,default,default,"elyria");
            Assert.True(bag.walk.Valid(e,bag.walk.last,true));
            Assert.AreEqual(24,bag.uploaded,.002);
            Assert.True(bag.Transmit(book,clear,15));
            Assert.AreEqual(4,book.Lookup(id).ReceivedPoints);
            Assert.False(book.Lookup(id).Returned);
            Assert.False(bag.Deliver(book));
            bag.stowed=1;
            Assert.True(bag.Deliver(book));
            Assert.True(book.Lookup(id).Returned);
            Assert.AreEqual(16,book.Lookup(id).ReceivedPoints);
            bag=FieldBag.Decode(raw,default,default,"elyria");
            bag.stowed=1;
            Assert.True(bag.Deliver(book));
            Assert.AreEqual(16,book.Lookup(id).ReceivedPoints);
        }

        [Test] public void SuitRecorderValidatesSaveAndMovement()
        {
            var e=Ground();
            var bag=new FieldBag{walk=Exit(e)};
            var c=bag.walk;
            Assert.True(c.Valid(e,c.last,true));
            Assert.False(c.Valid(e,c.last,false));
            c.boots+=Up*20;
            Assert.False(c.Valid(e,c.last,true));
            c.boots-=Up*20;
            c.velocity.x=double.NaN;
            Assert.False(c.Valid(e,c.last,true));
            bag.stowed=3;
            Assert.Throws<ArgumentException>(()=>FieldBag.Decode(bag.Encode(),default,default,"elyria"));
        }

        [Test] public void EditableFlagIsARealJournalEntryAndSurvivesReload()
        {
            var file=Path.Combine(Application.temporaryCachePath,"eva-test-"+Guid.NewGuid().ToString("N"));
            try
            {
                var journal=new ResearchArchive(file).Notebook;
                var anchor=new ExpeditionNotebook.Marker("elyria",Up*Radius,Out);
                var page=journal.Plant("Бухта манго","Ветер с моря",anchor);
                Assert.NotNull(page,journal.Error);
                Assert.True(page.Flag.Placed);
                var second=new ResearchArchive(file).Notebook;
                var copy=second.Find(page.Id);
                Assert.AreEqual(anchor.Root,copy.Flag.Root);
                Assert.AreEqual(anchor.Heading,copy.Flag.Heading);
                Assert.AreEqual("Бухта манго",copy.Title);
                var edit=second.Save(copy.Id,"Чип был здесь",copy.Body);
                Assert.True(edit.Flag.Placed);
                Assert.True(second.PackFlag(copy.Id));
                var after=new ResearchArchive(file).Notebook.Find(copy.Id);
                Assert.False(after.Flag.Placed);
                Assert.AreEqual("Чип был здесь",after.Title);
                Assert.AreEqual(copy.Body,after.Body);
            }
            finally
            {
                if(File.Exists(file+".notes"))File.Delete(file+".notes");
                if(File.Exists(file))File.Delete(file);
            }
        }
    }
}

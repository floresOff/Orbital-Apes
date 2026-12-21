using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using S=OrbitalApes.Celestial.Specialty;

namespace OrbitalApes.Tests
{
    public sealed class RosterTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        SpaceProgram p;
        string root;
        string FileName=>Path.Combine(root,"Program-1","program.json");
        SpaceProgram Read()=>SpaceProgram.Open(root,1,Revision);
        SpaceProgram Start()=>SpaceProgram.Create(root,1,"Крона",Revision);
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-roster-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        static VehicleDrawing Stack(K control=K.Cabin)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(control);
            if(control==K.Cabin)w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.TankS);w.Add(K.MotorS);
            return w.Drawing;
        }

        [Test] public void IntakeIsStableAndOnlyTheChosenVacancyChanges()
        {
            p=Start();
            Assert.AreEqual("Чип Бананов",p.Assigned.Name);
            Assert.AreEqual(1,p.Crew.Count);
            var all=Enumerable.Range(0,6).Select(i=>p.Crew.Candidate(i)).ToArray();
            CollectionAssert.AreEqual(CrewRoster.Roles,all.Select(a=>a.Primary));
            Assert.AreEqual(6,all.Select(a=>a.Name).Distinct().Count());
            Assert.AreEqual(7,all.Select(a=>a.First).Append(p.Assigned.First).Distinct().Count());
            Assert.AreEqual(6,all.Select(a=>a.Portrait).Distinct().Count());
            foreach(var m in all)Assert.That(m.Portrait,Is.InRange(1,63));
            Assert.False(p.Assign(0) || p.Assign(5) || p.Recruit(1) || p.Recruit(8));
            var geologist=all[3];
            Assert.True(p.Recruit(geologist.Id));
            Assert.False(p.Recruit(geologist.Id));
            Assert.AreEqual(1,p.Assigned.Id);
            Assert.True(p.Assign(geologist.Id));
            Assert.AreEqual(S.Geologist,p.Assigned.Skills);
            long n=p.Sequence;
            Assert.True(p.Assign(geologist.Id));
            Assert.AreEqual(n,p.Sequence);
            p=Read();
            Assert.AreEqual(2,p.Crew.Count);
            Assert.AreEqual(geologist.Name,p.Assigned.Name);
            Assert.AreEqual(geologist.Portrait,p.Assigned.Portrait);
            Assert.AreEqual(geologist.Id,p.Crew.At(1).Id);
            Assert.AreEqual(SpaceProgram.Seed-CrewRoster.HiringCost,p.Balance);
            var next=p.Crew.Candidate(3);
            Assert.AreNotEqual(next.Id,geologist.Id);
            Assert.AreEqual(S.Geologist,next.Primary);
            Assert.False(all.Any(x=>x.Name==next.Name));
            for(int i=0;i<6;i++)if(i!=3)Assert.AreEqual(all[i].Name,p.Crew.Candidate(i).Name);
            Assert.AreEqual(1,SpaceProgram.Create(root,2,"Рядом",Revision).Crew.Count);
        }

        [Test] public void ReserveAndStaleWritersCannotBeBypassedByHiring()
        {
            p=Start();
            var old=Read();
            int n=(SpaceProgram.Seed-SpaceProgram.Reserve)/CrewRoster.HiringCost;
            for(int i=0;i<n;i++)Assert.True(p.Recruit(p.Crew.Candidate(i%6).Id));
            Assert.False(p.Recruit(p.Crew.Candidate(0).Id));
            Assert.GreaterOrEqual(p.Balance,SpaceProgram.Reserve);
            Assert.False(old.Recruit(2));
            Assert.AreEqual(1,old.Crew.Count);
            p=Read();
            Assert.AreEqual(n+1,p.Crew.Count);
            Assert.AreEqual(-n*CrewRoster.HiringCost,p.Sum(AccountKind.Recruit));
            Assert.AreEqual(n+1,Enumerable.Range(0,n+1).Select(i=>p.Crew.At(i).Name).Distinct().Count());
        }

        [Test] public void WorkAndTrainingAreIndividualAndBoundToTheManifestAtRollout()
        {
            p=Start();
            Assert.True(p.Recruit(3));
            Assert.True(p.Assign(3));
            var d=Stack();
            string ticket=Guid.NewGuid().ToString("N");
            Assert.True(p.Purchase(new LaunchQuote(d),"port","ship","Прыжок",ticket,-402));
            Assert.True(p.Current.dated);
            Assert.AreEqual(-402,p.Current.seconds);
            Assert.True(p.Assign(1));
            Assert.AreEqual(3,p.Current.pilot);
            Assert.AreEqual(S.Engineer,p.Current.skills);
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot Date(int t)=>CelestialEphemeris.EvaluateAll(system,new SimulationInstant(t));
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:VehiclePlan.Compile(d));
            Assert.True(p.Review(ticket,sim,false,0,work:S.Engineer|S.Pilot));
            Assert.AreEqual(S.Engineer,p.Current.work);
            Assert.Zero(p.Crew.Member(3).Sorties);
            var o=sim.Orders;o.Ignition=true;
            sim.Command(Date(0),o);
            Assert.True(sim.Advance(Date(6),1800));
            Assert.False(p.Review("other",sim,false,6));
            Assert.True(p.Review(ticket,sim,false,6));
            Assert.False(p.Train(3,S.Pilot));
            Assert.True(p.Upgrade(GroundService.Training));
            Assert.False(p.Train(1,S.Scientist));
            Assert.False(p.Train(3,S.Commander|S.Geologist));
            Assert.True(p.Train(3,S.Pilot));
            Assert.False(p.Train(3,S.Pilot) || p.Train(3,S.Commander));
            Assert.True(sim.Stage(Date(6),true));
            for(int t=7;t<=140 && !sim.Recovery.Success;t++)Assert.True(sim.Advance(Date(t),128));
            Assert.True(sim.Recovery.Success);
            Assert.True(p.Review(ticket,sim,false,sim.State.Instant.Seconds));
            Assert.True(p.Train(3,S.Commander));
            Assert.False(p.Train(3,S.Scientist));
            p=Read();
            var crew=p.Crew.Member(3);
            Assert.AreEqual(1,crew.Returns);
            Assert.AreEqual(1,crew.Sorties);
            Assert.AreEqual(2,crew.Courses);
            Assert.AreEqual(0,p.Assigned.Sorties);
            Assert.AreEqual(S.Engineer,p.Current.skills);
            Assert.AreEqual(S.Engineer,p.Current.work);
            Assert.AreEqual(-2*CrewRoster.CourseCost,p.Sum(AccountKind.Course));
            Assert.True(p.Assign(3));
            Assert.True(p.Purchase(new LaunchQuote(d),"port","ship"));
            Assert.AreEqual(S.Engineer|S.Pilot|S.Commander,Read().Current.skills);
            Assert.AreEqual(S.Engineer,p.Flight(0).skills);
            Assert.AreEqual(1,p.Crew.Member(3).Sorties);
        }

        [Test] public void ComputerAndParkedCabinHaveNoPassenger()
        {
            p=TechnologyTests.OpenSix(root);
            Assert.True(p.Recruit(6) && p.Assign(6));
            var w=new VehicleWorkshop(Stack(K.FlightComputer),0);
            w.Add(K.Cabin,Mount.Free,free:Vector3.left*8);
            var bill=new LaunchQuote(w.Drawing);
            Assert.False(bill.Contains(K.Cabin));
            Assert.True(p.Purchase(bill,"port","ship"));
            Assert.Zero(Read().Current.pilot);
            Assert.AreEqual(S.None,p.Current.skills);
            Assert.AreEqual(6,p.Assigned.Id);
            Assert.True(p.Purchase(new LaunchQuote(Stack()),"port","ship"));
            Assert.AreEqual(6,Read().Current.pilot);
        }

        [Test] public void OldProvenReturnTransfersToTheFounderWithoutBillingAgain()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            string data=File.ReadAllText("Assets/OrbitalApes/Tests/EditMode/CareerV7.txt").TrimEnd('\r','\n');
            File.WriteAllText(FileName,data);
            p=Read();
            Assert.AreEqual(data,File.ReadAllText(FileName));
            Assert.AreEqual(33223,p.Balance);
            Assert.AreEqual(16,p.Technology.Available);
            Assert.AreEqual(1,p.Crew.Count);
            Assert.AreEqual(1,p.Assigned.Returns);
            Assert.AreEqual(1,p.Current.pilot);
            Assert.AreEqual(S.Pilot,p.Current.skills);
            Assert.False(p.Current.dated);
            Assert.True(p.Recruit(4));
            Assert.AreEqual(data,File.ReadAllText(FileName+".bak"));
            p=Read();
            Assert.True(p.Assign(4));
            Assert.AreEqual(1,p.Current.pilot);
            Assert.Zero(p.Assigned.Returns);
            Assert.AreEqual(33223-CrewRoster.HiringCost,p.Balance);
        }

        [TestCase("\"assigned\":3","\"assigned\":11")]
        [TestCase("\"pilot\":3","\"pilot\":0")]
        [TestCase("\"skills\":2","\"skills\":3")]
        [TestCase("\"work\":0","\"work\":4")]
        [TestCase("\"ticket\":\"3/0\"","\"ticket\":\"6/0\"")]
        public void RehashedBadReceiptsOrQualificationsAreRejected(string from,string replacement)
        {
            p=Start();
            Assert.True(p.Recruit(3) && p.Assign(3));
            Assert.True(p.Purchase(new LaunchQuote(Stack()),"port","ship"));
            string json=File.ReadAllText(FileName).Substring(65),forged=json.Replace(from,replacement);
            Assert.AreNotEqual(json,forged);
            File.WriteAllText(FileName,CelestialSystem.Hash(forged)+" "+forged);
            Assert.Throws<InvalidDataException>(()=>Read());
        }
    }
}

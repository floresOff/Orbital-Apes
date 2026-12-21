using System;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class AscentLogTests
    {
        const string Revision=CelestialSystem.AurelisRevision;
        string root;
        [SetUp] public void Setup()=>root=Path.Combine(Path.GetTempPath(),"OA-history-"+Guid.NewGuid().ToString("N"));
        [TearDown] public void Clear()
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        [Test] public void CompressionPreservesMaximaAndDoesNotSaveOnEveryTick()
        {
            var c=SpaceProgram.Create(root,1,"Стрела",Revision);
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            CelestialSnapshot Date(int i)=>CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(i*.1m));
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;w.Add(K.TankS);w.Add(K.MotorS);
            var sim=ProbeFlight.OnPad(Date(0),system.Index("elyria"),new RecoveryTests.Sphere(),
                new double3(1201308,0,0),vehicle:VehiclePlan.Compile(w.Drawing));
            string ticket=Guid.NewGuid().ToString("N");
            Assert.True(c.Purchase(new LaunchQuote(w.Drawing),"port","ship","Прыжок",ticket));
            sim.Command(Date(0),sim.Orders,LaunchPhase.Climb);
            double h=0,q=0;
            for(int t=1;t<=1500 && !sim.Recovery.Success;t++)
            {
                Assert.True(sim.Advance(Date(t),128));
                if(sim.Motor.Released)
                {
                    h=Math.Max(h,math.length(sim.Working.Position)-math.length(sim.Stand));
                    q=Math.Max(q,sim.Loads.Dynamic);
                }
                c.Review(ticket,sim,false,t/10);
                if(t==65)Assert.True(sim.Stage(Date(t),true));
            }
            Assert.True(sim.Recovery.Success);
            Assert.Less(c.Sequence,15);
            Assert.True(c.Save("centre","flight"));
            var p=SpaceProgram.Open(root,1,Revision);
            var a=p.Profile(0);
            Assert.AreEqual(h,a.Highest,1e-6);
            Assert.AreEqual(q,a.Peak,1e-6);
            Assert.AreEqual(w.Drawing.Encode(),a.Blueprint);
            Assert.Greater(a.Count,24);
            Assert.LessOrEqual(a.Count,AscentLog.Limit);
            Assert.AreEqual(0,a[0].seconds);
            for(int j=1;j<a.Count;j++)
            {
                Assert.Greater(a[j].seconds,a[j-1].seconds);
                Assert.LessOrEqual(a[j].pascals,q+.1);
            }
            var b=new FlightStatement(p,0);
            Assert.True(b.Tracked);
            Assert.AreEqual(p.Balance-SpaceProgram.Seed,b.Net);
            Assert.AreEqual(p.Earned,b.Firsts);
            Assert.Zero(b.Observations);
        }

        [Test] public void HistoricalLaunchHasTheReceiptsButNoFabricatedTrace()
        {
            var dir=Directory.CreateDirectory(Path.Combine(root,"Program-1"));
            File.WriteAllText(Path.Combine(dir.FullName,"program.json"),File.ReadAllText("Assets/OrbitalApes/Tests/EditMode/CareerV8.txt").TrimEnd('\r','\n'));
            var c=SpaceProgram.Open(root,1,Revision);
            Assert.True(c.Save("port",null));
            c=SpaceProgram.Open(root,1,Revision);
            var b=new FlightStatement(c,0);
            Assert.IsNull(c.Profile(0));
            Assert.False(b.Tracked);
            Assert.AreEqual(4500,b.Firsts);
            Assert.AreEqual(1402,b.Cost);
            Assert.AreEqual(3098,b.Net);
        }
    }
}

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
    public sealed partial class DeviceTests
    {
        static readonly double3 Station=VenetsRelief.Up;
        CelestialSystem system;
        VehiclePlan plan;
        int port,second,computer,whip,dish;
        int[] panels;
        VehicleStage Deck=>plan.Stages[0];

        [OneTimeSetUp] public void Make()
        {
            system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var w=new VehicleWorkshop();
            computer=w.Add(K.FlightComputer);
            port=w.Add(K.Reflector,Mount.Top);
            int rack=w.Add(K.Truss,Mount.Top);
            w.Add(K.SolarWing,Mount.Side,2,90);
            w.Selected=rack;whip=w.Add(K.Whip,Mount.Side);
            w.Selected=rack;dish=w.Add(K.Dish,Mount.Side,1,180);
            w.Selected=computer;w.Add(K.Decoupler);
            second=w.Add(K.Reflector);
            w.Add(K.TankS);w.Add(K.MotorS);
            plan=VehiclePlan.Prepare(w.Drawing);
            panels=Deck.Parts.Where(p=>p.kind==K.SolarWing).Select(p=>p.id).ToArray();
        }

        ScienceSite At(decimal time,double speed=0,double3? ray=null)
        {
            var date=CelestialEphemeris.EvaluateAll(system,SimulationInstant.FromSeconds(time));
            var body=date["elyria"];
            var r=math.mul(body.Rotation.Axes,ray??Station)*(body.Body.Radius+100);
            return new ScienceSite(date,system.Index("elyria"),
                new Cartesian(r,math.cross(body.Rotation.Spin,r)+new double3(speed,0,0)),double3x3.identity);
        }
        SciencePayload Lab(decimal t=0,string save=null)=>new(new ResearchArchive(),Station,null,At(t),Deck,saved:save);
        void At(SciencePayload payload,decimal t)=>payload.Advance(At(t),Deck,false,false,false);

        [Test] public void ARealAxialBayFitsBetweenTwoNeighbours()
        {
            var spec=PartSpec.Get(K.Reflector);
            Assert.False(spec.SkinMount);
            Assert.False(PartSpec.Get(K.Truss).Accepts(spec));
            var w=VehicleDrawing.Decode(plan.Blueprint);
            var b=w.Find(port);
            Assert.AreEqual(2.46f,spec.Height);
            Assert.Less((w.Find(computer).Top-b.Bottom).magnitude,1e-4);
            Assert.Less((w.parts.Single(p=>p.kind==K.Truss).Bottom-b.Top).magnitude,1e-4);
        }

        [Test] public void ShuttersOpenBeforeTravelAndTiltAndReverseInOrder()
        {
            var P=Lab();
            var b=P.Bus.Bay(port);
            Assert.True(P.MoveBay(port,BayStop.Working));
            Assert.True(b.Stowed);
            At(P,0);
            Assert.Zero(b.Shutter);
            At(P,.8m);
            Assert.AreEqual(.5,b.Shutter,1e-8);
            Assert.Zero(b.Rail);
            At(P,2.85m);
            Assert.AreEqual(1,b.Shutter);
            Assert.AreEqual(.5,b.Rail,1e-8);
            Assert.Zero(b.Tilt);
            At(P,4.55m);
            Assert.AreEqual(1,b.Rail,1e-8);
            Assert.AreEqual(.5,b.Tilt,1e-8);
            At(P,5);
            Assert.True(b.Working);
            Assert.True(P.Bus.Bay(second).Stowed);
            Assert.True(P.MoveBay(port,BayStop.Stowed));
            At(P,6);
            Assert.Zero(b.Tilt);
            Assert.AreEqual(1,b.Shutter);
            At(P,9);
            Assert.Zero(b.Rail);
            Assert.That(b.Shutter,Is.InRange(.1,.99));
            At(P,10);
            Assert.True(b.Stowed);
            Assert.That(P.Bus.Stored(computer),Is.EqualTo(P.Bus.Capacity-10*OpticalBay.Watts).Within(1e-6));
        }

        [Test] public void SaveInMotionReverseAndReload()
        {
            var a=Lab();
            Assert.True(a.MoveBay(port,BayStop.Working));
            Assert.True(a.MoveBay(second,BayStop.Open));
            At(a,2.75m);
            var b=Lab(2.75m,a.Save());
            Assert.AreEqual(a.Bus.Bay(port).Progress,b.Bus.Bay(port).Progress,1e-10);
            Assert.AreEqual(BayStop.Working,b.Bus.Bay(port).Target);
            Assert.True(b.MoveBay(port,BayStop.Open));
            At(b,4.25m);
            Assert.AreEqual(1,b.Bus.Bay(port).Shutter);
            Assert.Zero(b.Bus.Bay(port).Rail);
            Assert.False(b.Bus.Bay(second).Moving);
            Assert.False(b.MoveBay(panels[0],BayStop.Working));
            Assert.False(b.MoveBay(port,(BayStop)151));
            Assert.False(b.Extend(computer,true));
        }

        [Test] public void PartialMotionIndependentOfAcceptedFrameSplits()
        {
            var a=Lab();var b=Lab();
            foreach(var p in new[]{a,b})foreach(int id in new[]{port,second})Assert.True(p.MoveBay(id,BayStop.Working));
            At(a,3.8m);
            for(int i=1;i<=38;i++)At(b,.1m*i);
            Assert.That(a.Bus.Charge,Is.EqualTo(b.Bus.Charge).Within(1e-6));
            Assert.That(a.Bus.Bay(second).Rail,Is.EqualTo(b.Bus.Bay(port).Rail).Within(1e-10));
        }

        [Test] public void WingsAndRadioAreAddressedByIdEvenAfterReload()
        {
            var P=Lab();
            Assert.AreEqual(2,panels.Length);
            Assert.True(P.Extend(panels[1],true));
            Assert.IsFalse(P.Bus.Extended(panels[0]));
            Assert.AreEqual(dish,P.Bus.Link.Transmitter);
            Assert.True(P.ConnectRadio(dish,false));
            Assert.AreEqual(whip,P.Bus.Link.Transmitter);
            var restored=Lab(0,P.Save());
            Assert.True(restored.Bus.Extended(panels[1]));
            Assert.False(restored.Bus.Extended(panels[0]));
            Assert.True(restored.Bus.Connected(whip));
            Assert.False(restored.Bus.Connected(dish));
            Assert.True(restored.ConnectRadio(whip,false));
            Assert.AreEqual(LinkState.NoAntenna,restored.Bus.Link.State);
            Assert.True(restored.Extend(true));
            Assert.True(restored.Bus.Extended(panels[0]));
            Assert.True(restored.Extend(false));
            Assert.False(restored.Bus.Deployed);
        }

        [Test] public void GenerationIsTheSumOfOnlyDeployedPanels()
        {
            var P=Lab();
            var site=At(1);
            var sky=math.mul(math.transpose(site.Frame["elyria"].Rotation.Axes),site.Light.Direction);
            P.Advance(At(1,0,sky),Deck,false,false,false);
            Assert.True(P.Extend(panels[0],true));
            Assert.Zero(P.Bus.Generation);
            P.Advance(At(6,0,sky),Deck,false,false,false);
            Assert.Greater(P.Bus.Generation,0);
            Assert.True(P.Extend(panels[1],true));
            double Watts(int i)=>P.Bus.Output(P.Site,P.Bus.Find(panels[i]));
            Assert.AreEqual(Watts(0),P.Bus.Generation,1e-6);
            P.Advance(At(11,0,sky),Deck,false,false,false);
            Assert.Greater(Watts(1),0);
            Assert.AreEqual(Watts(0)+Watts(1),P.Bus.Generation,1e-6);
            P.Extend(panels[0],false);
            Assert.AreEqual(Watts(1),P.Bus.Generation,1e-6);
            Assert.Zero(P.Bus.Output(P.Site,P.Bus.Find(panels[0])));
        }

        [Test] public void HighPressureAndStagingAffectOnlyConnectedParts()
        {
            var P=Lab();
            P.MoveBay(port,BayStop.Working);
            P.Extend(true);
            At(P,5);
            P.Advance(At(11,500),Deck,false,false,false);
            Assert.True(P.Bus.Bay(port).Stowed);
            Assert.False(P.MoveBay(port,BayStop.Open));
            Assert.False(P.Bus.Deployed);
            P.Advance(At(12),plan.Stages[1],false,false,false);
            Assert.Null(P.Bus.Bay(second));
            Assert.False(P.MoveBay(second,BayStop.Open));
            Assert.True(P.MoveBay(port,BayStop.Open));
        }

        [Test] public void ReleasedBayLosesPowerButRetainsItsStroke()
        {
            var a=Lab();
            Assert.True(a.MoveBay(second,BayStop.Working));
            At(a,3);
            var position=a.Bus.Bay(second).Rail;
            Assert.That(position,Is.InRange(.1,.9));
            a.Advance(At(3),plan.Stages[1],false,false,false);
            Assert.Null(a.Bus.Bay(second));
            Assert.False(a.MoveBay(second,BayStop.Stowed));
            Assert.AreEqual(position,a.DetachedBay(second).Rail,1e-8);
            var b=new SciencePayload(new ResearchArchive(),Station,null,At(3),plan.Stages[1],saved:a.Save());
            b.Advance(At(300),plan.Stages[1],false,false,false);
            Assert.AreEqual(position,b.DetachedBay(second).Rail,1e-8);
            Assert.True(b.KnownHardware(Deck));
            Assert.False(b.KnownHardware(plan.Stages[1]));
            Assert.AreEqual(a.Bus.Charge,b.Bus.Charge,1e-6);
        }

        static string Edit(string save,string from,string to)
        {
            string body=save.Substring(65);
            Assert.That(body,Does.Contain(from));
            body=body.Replace(from,to);
            return CelestialSystem.Hash(body)+" "+body;
        }

        [Test] public void OldAllWingSwitchMigratesAndBadIdsFailClosed()
        {
            var P=Lab();
            P.Extend(true);
            var save=P.Save();
            var v2=Lab(0,Edit(save,"\"version\":4","\"version\":2"));
            Assert.True(v2.Bus.Extended(panels[0]) && v2.Bus.Extended(panels[1]));
            Assert.True(v2.Bus.Bay(port).Stowed);
            Assert.True(v2.Bus.Wing(panels[1]).Ready && v2.Bus.Wing(panels[0]).Ready);
            P.Extend(panels[0],false);
            var v3=Lab(0,Edit(P.Save(),"\"version\":4","\"version\":3"));
            Assert.True(v3.Bus.Wing(panels[0]).Stowed && v3.Bus.Wing(panels[1]).Ready);
            Assert.Throws<InvalidDataException>(()=>Lab(0,Edit(save,"\"wings\":[","\"wings\":[99999,")));
            Assert.Throws<InvalidDataException>(()=>Lab(0,Edit(save,"\"target\":0","\"target\":19")));
        }
    }
}

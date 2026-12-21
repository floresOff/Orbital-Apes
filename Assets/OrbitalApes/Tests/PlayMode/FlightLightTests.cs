#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator LightsInFlightObeyThePanelAndRestoreTheActualTilt()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            yield return LoadVector();
            var w=view.Workbench;
            var tank=w.Drawing.parts.First(x=>x.kind==K.TankL);
            w.Selected=tank.id;
            w.Add(K.Floodlight,Mount.Side,4,0,height:-.68f);
            w.Selected=tank.id;
            w.Add(K.Beacon,Mount.Side,2,45,height:1.04f);
            w.Selected=tank.id;
            w.Add(K.Searchlight,Mount.Side,1,135,height:.15f);
            w.Selected=w.Drawing.parts.First(x=>x.kind==K.TankS).id;
            view.PlaceModule(K.WorkLamp);
            yield return null;
            Assert.NotNull(view.BuildPlan,view.BuildIssue);
            Assert.True(view.RollOut());
            yield return null;
            yield return null;
            var lab=view.Payload;
            Assert.AreEqual(8,lab.Lamps.Count);
            lab.SetLights(LampMode.On);
            yield return null;
            Assert.AreEqual(346,lab.LightingWatts);
            Tap("Бортовой свет");yield return null;
            Assert.Zero(lab.LightingDemand);
            Tap("Бортовой свет");yield return null;
            Assert.AreEqual(346,lab.LightingWatts);
            Tap("Батарея");yield return null;yield return null;
            Tap("Авто по сумеркам");yield return null;
            Assert.True(lab.Lamps.All(x=>x.Mode==LampMode.Automatic));
            Tap("Батарея");yield return null;
            var lens=view.GetComponent<Camera>();
            var ship=view.ContactFlight;
            var root=GameObject.Find(ship.Launch.Id).transform;
            lab.SetLights(LampMode.On);
            yield return null;
            foreach(var part in lab.Bus.Parts.Where(p=>p.Spec.Lamp && p.kind!=K.Beacon))
            {
                var screen=lens.WorldToScreenPoint(root.TransformPoint(part.position-ship.Stack.AxisOrigin));
                if(view.PartUnderPointer(screen)==part.id && view.InspectModule(screen))break;
            }
            var lamp=lab.Lamp(view.InspectedId);
            Assert.NotNull(lamp,"visible emitter mesh");
            yield return null;yield return null;
            var filter=root.GetComponent<MeshFilter>();
            var mesh=filter.sharedMesh;
            Tap("Цвет   ·   штатный");yield return null;yield return null;
            Assert.AreSame(mesh,filter.sharedMesh,"no reassembly for tint");
            Assert.AreEqual(LampTint.Warm,lamp.Tint);
            int angle=lamp.Pitch;
            Tap("Наклон   ·   "+angle+"°");yield return null;yield return null;
            Assert.AreNotEqual(angle,lamp.Pitch);
            Assert.AreNotSame(mesh,filter.sharedMesh);
            Assert.IsFalse(mesh,"old assembly was disposed");
            var save=view.CaptureFlight();
            Assert.True(view.RestoreFlight(save));
            yield return null;yield return null;
            Assert.AreEqual(lamp.Pitch,view.Payload.Lamp(lamp.Part).Pitch);
            Assert.AreEqual(LampTint.Warm,view.Payload.Lamp(lamp.Part).Tint);
            Assert.AreEqual(8,view.Payload.Lamps.Count);
            Assert.False(view.ContactFlight.Motor.Released);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator LampLensesTurnWithTheLightAndTheMountStaysPut()
        {
            using(var kit=new VehicleAssets(false))
            {
                foreach(var k in new[]{K.WorkLamp,K.Floodlight,K.Beacon,K.Searchlight})
                {
                    var original=kit.MeshFor(k);
                    var spec=LampSpec.For(k);
                    Assert.IsTrue(original.isReadable);
                    Assert.AreSame(original,kit.AimLamp(k,spec.Pitch));
                    var home=original.vertices;
                    var glass=original.colors32;
                    var channel=original.uv;
                    Assert.AreEqual(home.Length,channel.Length);
                    foreach(var angle in spec.Pulse?new[]{0}:new[]{0,15,45,90})
                    {
                        var v=kit.AimLamp(k,angle).vertices;
                        var lens=Vector3.zero;
                        int count=0;
                        for(int i=0;i<v.Length;i++)
                        {
                            if(channel[i].x<10)Assert.AreEqual(home[i],v[i]);
                            if(glass[i].a!=101)continue;
                            lens+=v[i];
                            count++;
                        }
                        Assert.Greater(count,0);
                        Assert.Less(Vector3.Angle(lens,Quaternion.AngleAxis(-angle,Vector3.forward)*Vector3.right),.09f,k.ToString());
                    }
                }
            }
            Assert.Zero(AurelisView.ApproachStrength(401,1));
            Assert.Zero(AurelisView.ApproachStrength(8,0));
            Assert.AreEqual(1,AurelisView.ApproachStrength(40,1));
            Assert.That(AurelisView.ApproachStrength(270,1),Is.InRange(.4f,.7f));
            yield return null;
        }
    }
}
#endif

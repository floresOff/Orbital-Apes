#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator CrewTakesMoveTheActualSkeletonAndKeepTheSimulationRoot()
        {
            var clips=Resources.LoadAll<AnimationClip>("Chip");
            Assert.AreEqual(29,clips.Length);
            Assert.AreEqual(15,clips.Count(c=>c.isLooping));
            Assert.AreEqual(clips.Length,clips.Select(c=>c.name).Distinct().Count());
            var rig=new ChipRig(29,false);
            var actor=rig.Model;
            var suit=rig.Cloth;
            var glass=rig.Visor;
            var hardware=rig.Hardware;
            try
            {
                actor.transform.position=new Vector3(.3f,1.1f,-4);
                actor.transform.rotation=Quaternion.Euler(12,65,41);
                var position=actor.transform.position;
                var rotation=actor.transform.rotation;
                var nodes=actor.GetComponentsInChildren<Transform>();
                var hip=nodes.Single(t=>t.name=="Hips");
                var thigh=nodes.Single(t=>t.name=="LeftUpLeg");
                var probe=rig.Sampler;
                Assert.True(rig.Helmet.enabled && rig.Glass.enabled && rig.Pack.enabled && !probe.enabled);
                rig.Equip(true,true,true);
                Assert.True(probe.enabled);
                foreach(var c in clips)
                {
                    Assert.True(System.Enum.TryParse(c.name,out CrewMotion m),c.name);
                    Assert.Greater(c.length,.3f);
                    Assert.AreEqual(24,c.frameRate,.01f);
                    Assert.AreEqual(m<=CrewMotion.Alarm,c.isLooping,c.name);
                    rig.Pose(m,0,0,true);
                    var rest=nodes.Select(t=>t.localRotation).ToArray();
                    float travel=0;
                    foreach(float fraction in new[]{.16f,.4f,.63f,.83f})
                    {
                        rig.Pose(m,c.length*fraction,.01f);
                        for(int i=1;i<nodes.Length;i++)
                        {
                            var q=nodes[i].localRotation;
                            Assert.That(Quaternion.Dot(q,q),Is.EqualTo(1).Within(.00001),nodes[i].name);
                            travel=Mathf.Max(travel,Quaternion.Angle(rest[i],q));
                        }
                    }
                    Assert.Greater(travel,.2f,c.name);
                    Assert.Less(Vector3.Distance(actor.transform.position,position),.00001f);
                    Assert.Less(Quaternion.Angle(rotation,actor.transform.rotation),.06f,c.name);
                }
                (float,Quaternion) At(CrewMotion move,double t)
                {
                    rig.Pose(move,t,0,true);
                    // Hips is under the FBX axis conversion, +Y belongs to the actor frame.
                    float y=actor.transform.InverseTransformPoint(hip.position).y;
                    Debug.Log($"Chip {move} {t:F3}s   hipY {y:G8}   left thigh {thigh.localRotation:F5}");
                    return (y,thigh.localRotation);
                }
                var steps=new[]{At(CrewMotion.Walk,.03),At(CrewMotion.Walk,.219),At(CrewMotion.Walk,.49)};
                for(int i=0;i<3;i++)
                {
                    var a=steps[i];var b=steps[(i+1)%3];
                    Assert.Greater(Mathf.Abs(a.Item1-b.Item1),.00001f,"weight transfer");
                    Assert.Greater(Quaternion.Angle(a.Item2,b.Item2),1,"thigh arc");
                }
                var first=At(CrewMotion.Idle,.16);
                var next=At(CrewMotion.Idle,.66);
                Assert.AreNotEqual(first.Item1,next.Item1);
                Assert.AreNotEqual(first.Item2,next.Item2);
                var hand=rig.RightHand.position;
                rig.Pose(CrewMotion.Wave,0,0);
                Assert.Less(Vector3.Distance(rig.RightHand.position,hand),.001,"no pop on blend start");
                rig.Pose(CrewMotion.Wave,.82,.16f);
                Assert.Greater(Vector3.Distance(rig.RightHand.position,hand),.1);
                var stop=rig.RightHand.position;
                rig.Pose(CrewMotion.Wave,.82,0);
                Assert.Less(Vector3.Distance(rig.RightHand.position,stop),.00001);
            }
            finally{rig.Dispose();}
            yield return null;
            Assert.False(actor || suit || glass || hardware);
        }

        [UnityTest] public IEnumerator PilotMonitorUsesOneFeedAndSurvivesPauseAndMap()
        {
            yield return BoardSpectrum();
            var camera=view.GetComponent<Camera>();
            var feed=GameObject.Find("Портрет пилота").GetComponent<RawImage>().texture;
            var pilot=GameObject.Find("Чип • кабина");
            var chair=GameObject.Find("Кресло • Чип");
            var cabin=GameObject.Find("Кабина • Чип").GetComponent<Camera>();
            Assert.AreSame(feed,cabin.targetTexture);
            Assert.AreEqual(0,cabin.cullingMask&camera.cullingMask);
            Assert.True(pilot && chair);
            var head=pilot.GetComponentsInChildren<Transform>().Single(t=>t.name=="Head");
            var still=head.rotation;
            Tap("Связь с пилотом");yield return null;yield return null;
            var seat=ToolFrame("Кабина");
            UseTool(seat,"Закрепить");
            Assert.AreSame(feed,seat.GetComponentInChildren<RawImage>().texture);
            Tap("Map");yield return null;yield return null;
            Assert.False(cabin.enabled);
            Assert.False(seat.gameObject.activeInHierarchy);
            Tap("К ракете    M");yield return null;yield return null;
            Assert.AreSame(seat,ToolFrame("Кабина"));
            Assert.Less(Quaternion.Angle(still,head.rotation),.06);
            Assert.AreSame(feed,GameObject.Find("Портрет пилота").GetComponent<RawImage>().texture);
            Assert.AreEqual(1,Object.FindObjectsByType<Camera>().Count(c=>c.targetTexture==feed));
            view.EndTrial();
            yield return null;yield return null;
            Assert.False(chair || pilot || cabin || feed || seat);
        }

        [UnityTest] public IEnumerator FlightComputerHasNoPilotOrCabinCamera()
        {
            view.ReviewArchive(new OrbitalApes.Celestial.ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Меридиан");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            Assert.True(view.LaunchLab);
            Assert.False(view.ContactFlight.Vehicle.Crewed);
            Assert.True(FlightLabel("АВТОМАТ"));
            Assert.False(GameObject.Find("Портрет пилота") || GameObject.Find("Кабина • Чип"));
            Assert.False(GameObject.Find("Кресло • Чип") || GameObject.Find("Чип • кабина"));
        }
    }
}
#endif

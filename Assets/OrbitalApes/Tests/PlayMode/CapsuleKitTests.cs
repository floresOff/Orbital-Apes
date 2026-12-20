#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator BoardZarya()
        {
            yield return EnterBay();
            var w=view.Workbench;
            Assert.AreEqual(K.Cabin,w.Active.kind);
            view.FrameVehicle(true);
            yield return null;
            Tap("Установить 4 опоры");yield return null;
            Assert.AreEqual(4,w.Drawing.parts.Count(p=>p.kind==K.LandingLeg));
            Assert.AreEqual(48,view.BuildPlan.ReturnKit);
            Assert.IsNull(view.BuildIssue);
            Assert.True(view.RollOut());
            view.Clock.SetRate(0);
            yield return null;yield return null;
        }

        // A flight slot can be opened before the player has entered the space centre.
        [UnityTest] public IEnumerator ColdFlightRestoreKeepsTheVenetsTerrain()
        {
            yield return BoardZarya();
            var save=view.CaptureFlight();
            var pad=view.Center.Pad;
            var terrain=(TerrainColliders)view.ContactFlight.Terrain;
            var direction=Unity.Mathematics.math.normalize(pad);
            double reference=terrain.SurfaceHeight(direction);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Aurelis.unity",new UnityEngine.SceneManagement.LoadSceneParameters(
                    UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.PlayWorld();view.Clock.SetRate(0);
            yield return null;
            Assert.IsNull(view.Center);
            Assert.False(view.elyria.Atlas.HasVenets);
            Assert.False(view.RestoreFlight(save.Replace("OA-VE.1","OA-VE.0")));
            Assert.False(view.elyria.Atlas.HasVenets);
            Assert.IsTrue(view.RestoreFlight(save));
            yield return null;yield return null;
            Assert.NotNull(view.Center);
            Assert.False(view.AtCenter);
            Assert.True(view.elyria.Atlas.HasVenets);
            Assert.True(view.Center.Root.gameObject.activeInHierarchy);
            terrain=(TerrainColliders)view.ContactFlight.Terrain;
            Assert.IsTrue(terrain.Atlas.HasVenets);
            Assert.AreEqual(reference,terrain.SurfaceHeight(direction),1e-6);
            Assert.Less(Unity.Mathematics.math.distance(view.Center.Pad,pad),1e-5);
            Assert.True(view.LaunchLab);
            Assert.AreEqual(4,view.ContactFlight.GearCount);
        }

        [UnityTest] public IEnumerator CapsuleDoorFeetAndStateFollowTheShip()
        {
            yield return BoardZarya();
            var s=view.ContactFlight;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var camera=view.GetComponent<Camera>();
                var parent=GameObject.Find(s.Launch.Id).transform;
                var pod=s.Stack.Parts.Single(p=>p.kind==K.Cabin);
                var target=camera.WorldToScreenPoint(parent.TransformPoint(pod.position-s.Stack.AxisOrigin));
                yield return RightPress(mouse,target);
                Assert.AreEqual(pod.id,view.InspectedId);
                ModuleButton("Приблизить");yield return null;yield return null;
                var lid=GameObject.Find("Заря • люк").transform;
                var closed=lid.localRotation;
                Assert.AreSame(parent,lid.parent);
                ModuleButton("Выпустить");yield return null;yield return null;
                ModuleButton("Открыть люк");yield return null;
                Assert.AreEqual(0,view.HatchFraction,"A paused door must not animate");
                yield return RunDrive(.42m);
                Assert.AreEqual(.42/.72,view.HatchFraction,.001);
                Assert.AreEqual(.42/LandingKit.Travel,s.Recovery.A.Extension(s.Elapsed),.001);
                string json=view.CaptureFlight();
                Assert.True(view.RestoreFlight(json));
                yield return null;yield return null;
                s=view.ContactFlight;
                Assert.True(view.HatchOpen);
                Assert.AreEqual(.42/.72,view.HatchFraction,.001);
                yield return RunDrive(1.1m);
                lid=GameObject.Find("Заря • люк").transform;
                Assert.AreEqual(111,Quaternion.Angle(closed,lid.localRotation),.02);
                var pilot=GameObject.Find("Заря • пилот");
                Assert.IsTrue(pilot);
                Assert.AreSame(lid.parent,pilot.transform.parent);
                Assert.AreEqual(4,s.GearCount);
                var legs=s.Stack.Landing.Parts;
                bool selected=false;
                for(int i=0;i<legs.Count;i++)
                {
                    Assert.AreEqual(1,s.Recovery.Support(i).Extension(s.Elapsed));
                    var shoe=GameObject.Find("Шаг • "+(i*4+4)).transform;
                    var expected=legs[i].position-s.Stack.AxisOrigin+legs[i].rotation*new Vector3(.65f,-1.244f,0);
                    Assert.Less(Vector3.Distance(expected,shoe.localPosition),.00001);
                    Vector2 aim=camera.WorldToScreenPoint(shoe.TransformPoint(Vector3.up*.03f));
                    if(!selected && view.PartUnderPointer(aim)==legs[i].id)
                    {
                        Assert.True(view.InspectModule(aim));
                        yield return null;yield return null;
                        ModuleButton("Убрать опору");yield return null;
                        selected=true;
                    }
                }
                Assert.True(selected,"At least one real contact shoe should be pickable");
                yield return RunDrive(1.5m);
                Assert.AreEqual(3,Enumerable.Range(0,4).Count(i=>s.Recovery.Support(i).Out));
                Assert.True(view.SetHatch(false));
                yield return RunDrive(1);
                Assert.Less(Quaternion.Angle(closed,lid.localRotation),.025);
                Assert.False(pilot.activeInHierarchy);
                view.EndTrial();
                yield return null;yield return null;
                Assert.False(lid);
                Assert.False(pilot);
                Assert.IsNull(GameObject.Find("Шаг • 4"));
                Assert.False(view.HatchOpen);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }

        [UnityTest] public IEnumerator G2IsSeparateHardwareWithARealMountAndAShoe()
        {
            yield return EnterBay();
            var leg=PartSpec.Get(K.LandingLeg);
            Assert.AreEqual(PartSize.XS,leg.Size);
            Assert.AreEqual("LandingGear",OaSymbols.Part(leg.Kind));
            Assert.IsNotNull(OaKit.Shared.Art("Icons/LandingGear"));
            var w=view.Workbench;
            int id=w.Selected;
            view.PlaceModule(leg.Kind);yield return null;
            var foot=w.Drawing.parts.Single(p=>p.kind==leg.Kind);
            Assert.AreEqual(id,foot.parent);
            Assert.AreEqual(LandingKit.Band,foot.position.y-w.Drawing.Find(id).position.y,.0001);
            Assert.AreEqual(1,view.BuildPlan.Stages[0].Landing.Count);
            Assert.AreEqual(12,view.BuildPlan.ReturnKit);
            Assert.AreEqual(1,view.BuildPlan.Stages[0].Parts.Count(p=>p.kind==leg.Kind));
            Assert.AreEqual(0,w.Drawing.parts.Count(p=>p.kind==leg.Kind && p.Spec.Instrument));
            foreach(string code in new[]{"C1","DoorC1","G2","G2Jack","G2Brace","G2Foot"})
            {
                var mesh=Resources.Load<Mesh>("Hardware"+code);
                Assert.IsTrue(mesh.isReadable,code);
                Assert.AreEqual(mesh.vertexCount,mesh.colors32.Length);
                Assert.Greater(mesh.triangles.Length,100);
            }
        }
    }
}
#endif

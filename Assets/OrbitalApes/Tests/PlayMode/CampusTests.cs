#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator PortMeshesAreSharedAndHandledByTheirOwnBuilding()
        {
            var c=view.Center;
            var filters=c.Root.GetComponentsInChildren<MeshFilter>(true);
            string[] names={"PortHighBay","PortControl","PortScience","PortHangar","PortRange","PortService","PortTug"};
            var assets=new Mesh[names.Length];
            int triangles=0;
            for(int i=0;i<names.Length;i++)
            {
                Mesh mesh=assets[i]=Resources.Load<Mesh>(names[i]);
                Assert.True(mesh,names[i]);
                Assert.False(mesh.isReadable,names[i]);
                Assert.AreEqual(1,mesh.subMeshCount);
                foreach(var channel in new[]{VertexAttribute.Normal,VertexAttribute.TexCoord0,VertexAttribute.Color})
                    Assert.True(mesh.HasVertexAttribute(channel),names[i]+" "+channel);
                var part=filters.Single(f=>f.sharedMesh==mesh);
                var draw=part.GetComponent<MeshRenderer>();
                Assert.True(draw.sharedMaterial.shader.isSupported);
                triangles+=(int)mesh.GetIndexCount(0)/3;
                if(i==6)continue;
                Assert.AreEqual(Venets.Sites[i].Name,part.transform.parent.name);
                var lod=part.GetComponentInParent<LODGroup>().GetLODs();
                Assert.Contains(draw,lod[0].renderers);
                Assert.False(lod[1].renderers.Contains(draw));
                Vector3 centre=part.transform.TransformPoint(mesh.bounds.center);
                Vector3 sky=part.transform.up;
                Assert.AreEqual(i,c.Pick(new Ray(centre+sky*150,-sky)));
            }
            Assert.Less(triangles,50000);
            var road=filters.First(f=>f.sharedMesh.name=="Detailed").sharedMesh;
            view.EndTrial();
            yield return null;yield return null;
            Assert.False(c.Root);
            Assert.False(road);
            for(int i=0;i<names.Length;i++)
                Assert.AreSame(assets[i],Resources.Load<Mesh>(names[i]),names[i]);
        }

        [UnityTest] public IEnumerator PortTruckFollowsTimeAndClosesItsLoop()
        {
            var tanker=Resources.Load<Mesh>("PortTug");
            var truck=view.Center.Root.GetComponentsInChildren<MeshFilter>().Single(x=>x.sharedMesh==tanker).transform;
            view.Clock.Seek(SimulationInstant.FromSeconds(43199.95m));
            yield return null;
            var before=truck.localPosition;
            var heading=truck.localRotation;
            view.Clock.Seek(SimulationInstant.FromSeconds(43200.05m));
            yield return null;
            var after=truck.localPosition;
            Assert.That(Vector3.Distance(before,after),Is.InRange(.46f,.58f));
            Assert.Less(Quaternion.Angle(heading,truck.localRotation),10);
            Assert.Greater(Vector3.Dot((after-before).normalized,heading*Vector3.back),.98f);
            yield return null;
            Assert.AreEqual(after,truck.localPosition);
            view.Clock.Seek(SimulationInstant.FromSeconds(129600.05m));
            yield return null;
            Assert.AreEqual(after,truck.localPosition);
            view.Clock.Seek(SimulationInstant.FromSeconds(43199.95m));
            yield return null;
            Assert.AreEqual(before,truck.localPosition);
            Assert.AreEqual(heading,truck.localRotation);
        }

        [UnityTest] public IEnumerator PortGrovesLeaveRoomForScienceAndTheRunway()
        {
            var c=view.Center;
            var forest=ForestField(c,"forest");
            var cells=(IDictionary)ForestField(forest,"cells");
            var lab=c.Root.GetComponentsInChildren<BoxCollider>().Single(x=>x.name==Venets.Sites[2].Name);
            var inverse=Quaternion.Inverse(lab.transform.localRotation);
            var runway=OrbitalApes.Planets.VenetsPlan.Roads[13];
            Vector3 axis=(runway.Nodes[^1]-runway.Nodes[0]).normalized;
            Vector3 inward=Vector3.Cross(axis,Vector3.up);
            var labCentre=lab.transform.localPosition;
            int visited=0,south=0,side=0,pad=0;
            foreach(var cell in cells.Values)
            foreach(var entry in (List<(int kind,Matrix4x4 transform)>)ForestField(cell,"members"))
            {
                Vector3 p=entry.transform.GetColumn(3);
                var a=inverse*(p-labCentre);
                if(Mathf.Abs(a.x)<33 && a.z> -34 && a.z<25)south++;
                var d=p-runway.Nodes[0];
                float along=Vector3.Dot(d,axis);
                if(along>=0 && along<=runway.Length && Mathf.Abs(Vector3.Dot(d,inward))<15)side++;
                var yard=p-Venets.Sites[5].At;
                if(Mathf.Abs(yard.x)<61 && Mathf.Abs(yard.z)<50)pad++;
                visited++;
            }
            Assert.AreEqual(c.Plants,visited);
            Assert.Greater(visited,60000);
            Assert.AreEqual(0,south,"Trees on lab apron");
            Assert.AreEqual(0,side,"Trees on runway");
            Assert.AreEqual(0,pad,"Trees in the pump yard");
            Assert.Greater(c.SubmittedPlants,0);
            yield return null;
        }

        [UnityTest] public IEnumerator PortServiceKeepsTheSpectrometerInView()
        {
            yield return EnterBay();
            Tap("FolderOpen");yield return null;Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var equipment=view.Center.Root.GetComponentsInChildren<MeshFilter>()
                .Single(x=>x.sharedMesh==Resources.Load<Mesh>("PortService"));
            var mat=equipment.GetComponent<MeshRenderer>().sharedMaterial;
            var expected=new Vector4(0,0,1,0);
            Assert.AreEqual(expected,mat.GetVector("_YardFar"),"South-east light platform in the opening view");
            Assert.AreEqual(Vector4.zero,mat.GetVector("_YardNear"),"Preserve the tanks");
            var flight=view.ContactFlight;
            var mass=flight.Motor.Fuel;
            var angle=view.ArcTilt;
            view.ArcTilt=angle+Mathf.PI;
            yield return null;yield return null;
            Assert.AreEqual(new Vector4(0,1,0,0),mat.GetVector("_YardFar"));
            view.ArcTilt=angle;
            view.Dolly=.52f;
            yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,mat.GetVector("_YardFar"),"Tower behind the observer");
            Assert.AreEqual(mass,flight.Motor.Fuel);
            Assert.IsFalse(flight.Motor.Released);
            view.Dolly=1;
            yield return null;yield return null;
            Assert.AreEqual(expected,mat.GetVector("_YardFar"));
            view.ReturnToPort();view.Overview();
            yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,mat.GetVector("_YardNear"));
            Assert.AreEqual(Vector4.zero,mat.GetVector("_YardFar"));
            view.EndTrial();
        }

        [UnityTest] public IEnumerator PortStartsOnlyAfterConfirmationAndRejoinsActiveFlight()
        {
            view.Overview();yield return null;
            CheckPortButtons();
            Tap("К подготовке");view.CompleteTransition();yield return null;
            Assert.AreEqual(AurelisView.Place.Preparation,view.PortState.mode);
            Assert.False(view.LaunchLab);
            Tap("OA-R1   /   На старт");yield return null;
            var flight=view.ContactFlight;
            Assert.NotNull(flight);
            view.ReturnToPort();view.Overview();yield return null;
            CheckPortButtons();
            Assert.True(FlightLabel("ПОЛЁТ"));
            Tap("К аппарату");yield return null;
            Assert.AreSame(flight,view.ContactFlight);
            Assert.IsTrue(view.CloseProbe);
            view.EndTrial();
        }

        [UnityTest] public IEnumerator PortShortcutsKeepTheOpenDraftAndArchive()
        {
            var archive=new ResearchArchive();
            view.ReviewArchive(archive);
            view.Overview();yield return null;
            Tap("Цех");view.CompleteTransition();yield return null;
            Assert.IsEmpty(view.Workbench.Drawing.parts);
            Tap("C1");yield return null;
            var draft=view.Workbench.Drawing;
            Assert.Greater(draft.parts.Count,0);
            view.PortBack();view.CompleteTransition();view.Overview();yield return null;
            CheckPortButtons();
            Assert.True(FlightLabel("В РАБОТЕ"));
            Tap("Продолжить сборку");view.CompleteTransition();yield return null;
            Assert.AreSame(draft,view.Workbench.Drawing);
            view.PortBack();view.CompleteTransition();view.Overview();yield return null;
            Tap("ЦУП");view.CompleteTransition();yield return null;
            Assert.AreEqual(AurelisView.Place.Control,view.PortState.mode);
            view.PortBack();view.CompleteTransition();view.Overview();yield return null;
            Tap("Очки науки");yield return null;
            Assert.True(view.ScienceOpen);
            Assert.AreSame(archive,view.Research);
            Assert.AreSame(draft,view.Workbench.Drawing);
            Assert.False(view.LaunchLab);
        }
    }
}
#endif

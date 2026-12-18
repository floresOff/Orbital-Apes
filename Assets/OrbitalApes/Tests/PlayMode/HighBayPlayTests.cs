#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        MeshFilter BayHall()=>view.Center.Root.GetComponentsInChildren<MeshFilter>().Single(f=>f.sharedMesh.name=="Room");

        [UnityTest] public IEnumerator ServiceHallStandTracksBottomAndClearsEyes()
        {
            yield return EnterBay();
            var mesh=BayHall();
            var hall=mesh.GetComponent<Renderer>().sharedMaterial;
            var w=view.Workbench;
            var original=w.Drawing.Encode();
            var frame=mesh.transform.parent.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            Vector4 Lift()=>hall.GetVector("_BayLift");
            void Fitted()
            {
                float floor=frame.localPosition.y+w.Drawing.Bounds().min.y;
                float low=frame.GetComponentsInChildren<MeshRenderer>().Min(r=>
                    frame.localPosition.y+r.transform.localPosition.y+r.localBounds.min.y);
                Assert.AreEqual(floor-.004f,Lift().w,.001f);
                Assert.That(low-Lift().w,Is.InRange(0f,.01f));
            }
            Fitted();
            var start=Lift();
            var contact=hall.GetVector("_BayFoot");
            Assert.Greater(contact.z,0);
            Assert.That(start.z,Is.InRange(1.48f,2.50f));
            Tap("Камера");yield return null;Tap("Спереди");yield return null;
            Tap("Ниже");yield return null;Tap("Ниже");yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,Lift(),"underside of bell must be visible");
            Tap("Сверху");yield return null;yield return null;
            Assert.AreEqual(start,Lift());
            Tap("Спереди");yield return null;Tap("Камера");yield return null;
            Tap("Взять D2");yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,Lift(),"no platform behind a floating part");
            Tap("Отмена");yield return null;yield return null;
            Assert.AreEqual(start,Lift());
            Tap("Осмотреть H1");yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,Lift());
            var backdrop=hall.GetVector("_BayFoot");
            Assert.AreEqual(0,backdrop.z);
            Assert.Less(backdrop.w,0);
            Tap("ArrowLeft");yield return null;yield return null;
            Assert.AreEqual(contact,hall.GetVector("_BayFoot"));
            Assert.AreEqual(start,Lift());
            Tap("Ступени");yield return null;Tap("Проверить по шагам");yield return null;
            Tap("Далее");yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,Lift());
            Tap("Далее");yield return null;Tap("Готово");yield return null;
            Tap("К сборке");yield return null;yield return null;
            Assert.AreEqual(start,Lift());
            Assert.AreEqual(original,w.Drawing.Encode());
            Tap("FolderOpen");yield return null;Tap("Стрела");yield return null;yield return null;
            Fitted();
            Assert.Greater(Lift().z,start.z+1);
            Assert.AreSame(mesh.sharedMesh,BayHall().sharedMesh);
            Tap("FolderOpen");yield return null;Tap("Новый чертёж");yield return null;yield return null;
            Assert.AreEqual(Vector4.zero,Lift());
        }

        [UnityTest] public IEnumerator ServiceHallOrbitAndCleanup()
        {
            yield return EnterBay();
            var hall=BayHall().sharedMesh;
            var mat=BayHall().GetComponent<Renderer>().sharedMaterial;
            Assert.IsTrue(mat.shader.isSupported);
            Assert.AreEqual(1,hall.subMeshCount);
            Assert.IsFalse(hall.isReadable);
            Assert.Less(hall.vertexCount,130000);
            var camera=view.GetComponent<Camera>();
            var frame=BayHall().transform.parent.GetComponentsInChildren<Transform>().Single(x=>x.name=="Сборка");
            var point=frame.TransformPoint(view.Workbench.Drawing.Bounds().center);
            int leaves=view.Workbench.Drawing.parts.Count;
            Tap("Камера");yield return null;Tap("Спереди");yield return null;
            for(int i=0;i<8;i++){Tap("Дальше");yield return null;}
            var first=camera.transform.position;
            for(int i=0;i<24;i++)
            {
                Tap("Вправо");yield return null;yield return null;
                var screen=camera.WorldToViewportPoint(point);
                Assert.Greater(screen.z,100,"long camera track");
                Assert.AreEqual(.5f,screen.x,.002f);
                Assert.AreEqual(.5f,screen.y,.002f);
                Assert.AreSame(hall,BayHall().sharedMesh);
                Assert.AreSame(mat,BayHall().GetComponent<Renderer>().sharedMaterial);
                Assert.AreEqual(leaves,frame.GetComponentsInChildren<MeshRenderer>().Length);
            }
            Assert.Less(Vector3.Distance(first,camera.transform.position),.005f);
            Tap("Камера");yield return null;
            view.PortMap();yield return null;
            view.ReturnToPort();yield return null;
            Assert.AreEqual(0,view.Center.RoomId);
            view.PortBack();view.CompleteTransition();yield return null;yield return null;
            Assert.False(hall);
            yield return EnterBay();
            Assert.IsTrue(BayHall().sharedMesh);
            Assert.AreEqual(1,BayHall().GetComponents<MeshRenderer>().Length);
            Assert.AreEqual(leaves,view.Workbench.Drawing.parts.Count);
        }
    }
}
#endif

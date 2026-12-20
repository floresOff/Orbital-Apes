#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static MeshRenderer DeckRenderer(string label)
        {
            var root=GameObject.Find(label);
            Assert.IsNotNull(root,label);
            var all=root.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(1,all.Length);
            var paint=all[0].sharedMaterial;
            Assert.AreEqual("Orbital Apes/Pad steel",paint.shader.name);
            Assert.IsTrue(paint.shader.isSupported);
            Assert.AreEqual(1,all[0].sharedMaterials.Length);
            var mesh=root.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(1,mesh.subMeshCount);
            Assert.IsFalse(mesh.isReadable,"Do not keep a second CPU buffer");
            Assert.Less(mesh.vertexCount,65536);
            Assert.Less(mesh.GetIndexCount(0)/3,30000);
            Assert.AreEqual(42,mesh.bounds.size.x,.02);
            Assert.AreEqual(42,mesh.bounds.size.z,.02);
            return all[0];
        }

        [UnityTest] public IEnumerator PadHasOneMovingAssemblyAndReleasesBothBatches()
        {
            var idle=DeckRenderer("Стол А");
            var idlePaint=idle.sharedMaterial;
            var idleMesh=idle.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(0,idlePaint.GetVector("_Rig").y);
            Assert.AreEqual(1,idlePaint.GetVector("_Arms").w,1e-5);
            yield return EnterBay();
            Tap("На стартовую А");yield return null;yield return null;
            var live=DeckRenderer("East platform");
            Assert.False(idle.gameObject.activeInHierarchy);
            var mesh=live.GetComponent<MeshFilter>().sharedMesh;
            var paint=live.sharedMaterial;
            Assert.Greater(paint.GetVector("_Rig").y,0);
            Assert.AreNotSame(idlePaint,paint);
            Assert.AreEqual(0,Vector4.Distance(new Vector4(1,0,1,0),paint.GetVector("_Arms")),1e-4);
            view.EndTrial();yield return null;yield return null;
            Assert.False(live || mesh || paint || idle || idlePaint || idleMesh);
        }

        [UnityTest] public IEnumerator PadArmsFollowActualLiftAndStayStillOnPause()
        {
            yield return EnterBay();
            Tap("FolderOpen");yield return null;Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            var live=DeckRenderer("East platform");
            var paint=live.sharedMaterial;
            var mesh=live.GetComponent<MeshFilter>().sharedMesh;
            var s=view.ContactFlight;
            Assert.AreEqual(s.Stack.Height,paint.GetVector("_Rig").y,.15);
            decimal epoch=s.State.Instant.Total;
            view.AutoLaunch();view.Clock.SetRate(0);
            float maxLow=0,maxHigh=0;
            for(int i=1;i<=12;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(epoch+i*.25m));yield return null;
                Vector4 arm=paint.GetVector("_Arms");
                Assert.AreEqual(1,arm.x*arm.x+arm.y*arm.y,1e-5);
                Assert.AreEqual(1,arm.z*arm.z+arm.w*arm.w,1e-5);
                Assert.GreaterOrEqual(arm.y+1e-5f,maxLow);
                Assert.GreaterOrEqual(arm.w+1e-5f,maxHigh);
                Assert.AreSame(mesh,live.GetComponent<MeshFilter>().sharedMesh);
                maxLow=arm.y;maxHigh=arm.w;
                if(i!=3)continue;
                Assert.Greater(arm.y,.01);
                Assert.Less(arm.y,.98);
                yield return null;yield return null;
                Assert.AreEqual(0,Vector4.Distance(arm,paint.GetVector("_Arms")),1e-5);
            }
            Assert.IsTrue(s.Motor.Released);
            Assert.AreEqual(1,maxLow,1e-4);
            Assert.AreEqual(1,maxHigh,1e-4);
            view.EndTrial();
        }

        [UnityTest] public IEnumerator PadCameraCrossesMastWithoutChangingAnArmedVehicle()
        {
            yield return EnterBay();
            Tap("FolderOpen");yield return null;Tap("Стрела");yield return null;
            Tap("На стартовую А");yield return null;yield return null;
            view.Clock.SetRate(0);
            var s=view.ContactFlight;
            var deck=DeckRenderer("East platform");
            var p=deck.sharedMaterial;
            Vector4 rig=p.GetVector("_Rig"),arms=p.GetVector("_Arms");
            Assert.AreEqual(s.Stack.Height,rig.y,.15);
            Assert.AreEqual(19,rig.w,.01);
            Assert.Greater(deck.GetComponent<MeshFilter>().sharedMesh.bounds.max.y,rig.w+5);
            decimal start=s.State.Instant.Total;
            double fuel=s.Motor.Fuel;
            for(int i=0;i<16;i++)
            {
                view.ArcTilt=i*Mathf.PI/8;
                view.CameraPitch=.8f*Mathf.Cos(i*.84f);
                view.Dolly=.75f+i*.052f;
                yield return null;
                Assert.AreEqual(start,s.State.Instant.Total);
                Assert.AreEqual(fuel,s.Motor.Fuel,1e-9);
                Assert.AreEqual(rig,p.GetVector("_Rig"));
                Assert.AreEqual(arms,p.GetVector("_Arms"));
                Assert.IsTrue(deck.gameObject.activeInHierarchy);
                Assert.IsFalse(s.Motor.Released);
            }
            view.EndTrial();
        }
    }
}
#endif

#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class LivingTests
    {
        static readonly System.Type SystemType=typeof(Venets).Assembly.GetType("OrbitalApes.Demo.PlanetaryVegetationSystem");
        [Test]
        public void ExclusionMapUsesActualPlan()
        {
            byte[] Bake()=>(byte[])SystemType.GetMethod("Reserve",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            byte[] data=Bake();
            CollectionAssert.AreEqual(data,Bake());
            Assert.AreEqual(640000,data.Length);
            foreach(var site in Venets.Sites){
                var p=site.At;
                Assert.AreEqual(0,data[(400+Mathf.RoundToInt(p.z))*800+400+Mathf.RoundToInt(p.x)]);
            }
            Assert.IsTrue(data.Contains((byte)1));
            Assert.IsTrue(data.Contains((byte)2));
        }
        [Test]
        public void PlayerResourcesContainBothKernels()
        {
            var compute=Resources.Load<ComputeShader>("Living");
            Assert.IsTrue(compute.HasKernel("Grass") && compute.HasKernel("Woodland"));
            Assert.IsTrue(Resources.Load<Shader>("Living").isSupported);
        }

        [UnityTest]
        public IEnumerator PortRoadsAndProfileChanges()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var view=Object.FindAnyObjectByType<AurelisView>();
            view.OpenCenter();
            view.Clock.SetRate(0);
            var data=(byte[])SystemType.GetMethod("Reserve",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            for(int i=0;i<5;i++)CheckRoad(view.Center,i,data);
            foreach(var quality in new[]{SpaceQuality.Performance,SpaceQuality.High,SpaceQuality.Ultra}){
                view.SetGroundQuality(quality);
                for(int i=0;i<12;i++)yield return null;
                Assert.AreEqual(1+(int)quality,view.elyria.TerrainReach);
                Assert.Greater(view.elyria.Chunks.Count,0);
                Assert.IsTrue(view.elyria.Atlas.HasVenets);
            }
            var owner=typeof(AurelisView).GetField("living",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(view);
            Assert.NotNull(owner);
            Object.Destroy(view.gameObject);
            yield return null;yield return null;
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name.StartsWith("Wild ")));
        }
        static void CheckRoad(Venets port,int i,byte[] data)
        {
            var road=port.Road(i,out bool bridge);
            if(bridge)return;
            foreach(var p in road){
                int x=Mathf.RoundToInt(p.x)+400,z=Mathf.RoundToInt(p.z)+400;
                if((uint)x<800 && (uint)z<800)Assert.AreEqual(0,data[z*800+x]);
            }
        }
    }
}
#endif

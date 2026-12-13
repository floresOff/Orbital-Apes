#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class LODSceneTests
    {
        ElyriaCamera rig;
        ChunkScheduler LOD => rig.planet.Scheduler;
        ChunkManager Manager => rig.planet.Chunks;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            rig = Object.FindAnyObjectByType<ElyriaCamera>();
            Assert.IsNotNull(LOD);
        }

        void Check()
        {
            var s=LOD;
            Assert.LessOrEqual(s.Uploads,s.Settings.maxUploads);
            Assert.LessOrEqual(s.Pending,s.Settings.maxPending);
            Assert.LessOrEqual(s.Tree.Leaves,s.Settings.maxActive);
            Assert.AreEqual(s.Tree.Leaves,Manager.Count);
            var unique = new HashSet<Mesh>();
            double area=0;
            int visible=0;
            foreach(var c in Manager.Active)
            {
                var node=s.Tree.Find(c.Key);
                if (node==null || !node.Leaf || !c.Mesh || !unique.Add(c.Mesh)) Assert.Fail("Lost or duplicate coverage");
                if(c.Renderer.enabled) visible++;
                area+=1d/(c.Key.Side*(double)c.Key.Side);
                int edges=math.countbits((uint)s.Tree.StitchMask(node));
                if (c.Mesh.GetIndexCount(0)!=6*c.Cells*c.Cells-edges*3*c.Cells/2) Assert.Fail("Stale stitch");
            }
            Assert.AreEqual(6,area);
            Assert.AreEqual(s.Visible,visible);
            Assert.Greater(visible,0);
        }

        IEnumerator Settle()
        {
            int idle=0;
            for(int i=0;i<500;i++)
            {
                yield return null;
                Check();
                idle=LOD.Pending==0 && !LOD.Busy ? idle+1 : 0;
                if(idle==5) yield break;
            }
            Assert.Fail("LOD did not settle");
        }

        [UnityTest]
        public IEnumerator FlightAndReturnReleasesOldMeshes()
        {
            rig.FarView();
            yield return Settle();
            Assert.AreEqual(6,Manager.Count);
            int level=0;
            var old=new List<Mesh>();
            foreach(int h in new[]{100000,10000,1000,100,10})
            {
                rig.Survey(h);
                yield return Settle();
                Assert.GreaterOrEqual(LOD.MaxLevel,level);
                level=LOD.MaxLevel;
            }
            Assert.GreaterOrEqual(level,8);
            foreach(var c in Manager.Active) if(c.Key.Level>0) old.Add(c.Mesh);
            int builds=Manager.Generations;
            for(int i=0;i<30;i++) { rig.Survey(10+i%2*.001); yield return null; }
            Assert.AreEqual(builds,Manager.Generations);
            rig.FarView();
            yield return Settle();
            Assert.AreEqual(6,Manager.Count);
            foreach(var m in old) Assert.IsTrue(m==null);
        }

        [UnityTest]
        public IEnumerator StagingCancellationAndBudget()
        {
            var settings=LODSettings.Preset(LODPreset.Low);
            settings.maxUploads=1;
            settings.maxPending=4;
            settings.maxActive=15;
            settings.memoryMiB=1;
            rig.planet.SetAutomatic(settings);
            rig.Survey(10);
            for (int i=0;i<60 && LOD.Staged==0;i++) yield return null;
            Assert.AreEqual(1,LOD.Staged);
            var key=LOD.Target.Value;
            var parent=Manager.Find(key);
            Assert.IsTrue(parent.Mesh);
            Assert.AreEqual(6,Manager.Count);
            rig.FarView();
            yield return Settle();
            Assert.Greater(LOD.Cancelled,0);
            Assert.AreSame(parent,Manager.Find(key));
            rig.Survey(10);
            yield return Settle();
            Assert.AreEqual("LIMIT",LOD.Reason);
            Assert.LessOrEqual(LOD.GeometryMiB,1);
            rig.planet.SetChunks(2,16);
            yield return null;
            Assert.IsNull(LOD);
            Assert.AreEqual(96,Manager.Count);
        }

        [UnityTest]
        public IEnumerator RotatedFarBodyShiftAndReversal()
        {
            rig.Body.Global=new double3(1e12,-1e11,1e9);
            rig.planet.transform.rotation=Quaternion.Euler(23,-51,17);
            rig.Survey(100);
            yield return Settle();
            var position=rig.Body.Global;
            var generation=Manager.Generations;
            var meshes=new Dictionary<ChunkKey,Mesh>();
            foreach(var c in Manager.Active) meshes.Add(c.Key,c.Mesh);
            for(int i=0;i<32;i++)
            {
                rig.ForceShift();
                yield return null;
                Assert.AreEqual(position,rig.Body.Global);
                Assert.AreEqual(generation,Manager.Generations);
                foreach(var c in Manager.Active) if(meshes[c.Key]!=c.Mesh) Assert.Fail("Changed on shift");
            }
            for(int i=0;i<20;i++)
            {
                rig.Antipode();
                yield return null;
                Check();
            }
            yield return Settle();
            Assert.Greater(LOD.MaxLevel,4);
        }
    }
}
#endif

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
    public sealed class AtlasSceneTests
    {
        [UnityTest]
        public IEnumerator QualityAndRuggednessRetireReplacedMeshes()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var rig=Object.FindAnyObjectByType<ElyriaCamera>();
            var p=rig.planet;
            var audit=new TreeAudit();
            for(int i=0;i<9;i++)
            {
                var old=p.Scheduler;
                var meshes=new List<Mesh>();
                foreach(var tile in p.Chunks.Active) meshes.Add(tile.Mesh);
                for(int j=0;j<old.Staged;j++) meshes.Add(old.Prepared(j).Mesh);
                p.SetDetail(DetailMode.Full,1,(i%3+1)*.25);
                p.SetAutomatic(LODSettings.Preset((LODPreset)(i%3)));
                rig.GetComponent<AtlasGuide>().Local(i%8,3);
                yield return null;
                Assert.IsNull(old.InProgress);
                Assert.AreEqual(0,old.Staged);
                foreach(var mesh in meshes) Assert.IsTrue(mesh==null,"Mesh survived replacement");
                for(int f=0;f<10;f++)
                {
                    yield return null;
                    audit.Check(p.Chunks,p.Scheduler,true);
                }
            }
        }

        [UnityTest]
        public IEnumerator PresetChangesNeverReuseAnotherSurface()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var rig=Object.FindAnyObjectByType<ElyriaCamera>();
            var p=rig.planet;
            var audit=new TreeAudit();
            Assert.AreEqual(TerrainStyle.R2Balanced,p.Style);
            p.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
            rig.Body.Global=new double3(1e12,1e9,-1e11);
            p.transform.rotation=Quaternion.Euler(25,-50,64);
            for (int i=0;i<10;i++)
            {
                var old=p.Scheduler;
                var atlas=p.Atlas;
                p.SetDetail(DetailMode.Full,1,1,(TerrainStyle)(i%5));
                rig.GetComponent<AtlasGuide>().Local((i+2)%8,2);
                for(int f=0;f<34;f++)
                {
                    if(f==16) rig.ForceShift();
                    yield return null;
                    audit.Check(p.Chunks,p.Scheduler,f==33);
                }
                Assert.IsTrue(atlas==null);
                Assert.AreEqual(0,old.CacheBytes);
                Assert.AreEqual(0,old.Staged);
                Assert.Greater(p.Scheduler.SampleHits,0);
                Assert.AreEqual((TerrainStyle)(i%5),p.Atlas.Style);
                foreach(var chunk in p.Chunks.Active)
                {
                    if(chunk.Key.Level<2) continue;
                    var b=new ChunkGenerator.Builder(chunk.Key,p.RadiusMetres,16,p.Atlas);
                    while(!b.Complete) b.Row();
                    CollectionAssert.AreEqual(b.Data.Positions,chunk.Mesh.vertices);
                    CollectionAssert.AreEqual(b.Data.Normals,chunk.Mesh.normals);
                    CollectionAssert.AreEqual(b.Data.Residual,chunk.Mesh.colors32);
                    break;
                }
            }
        }

        [UnityTest]
        public IEnumerator IdleUraiMustStopSplittingSupportRing()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var rig=Object.FindAnyObjectByType<ElyriaCamera>();
            rig.planet.SetAutomatic(LODSettings.Preset(LODPreset.Low));
            rig.GetComponent<AtlasGuide>().Local(2,2);
            var scheduler=rig.planet.Scheduler;
            var view=new LODView(rig.Eye.Global-rig.Body.Global,(double3)(float3)rig.transform.forward,
                (double3)(float3)rig.transform.up,48,720,1280d/720);
            int idle=0;
            for (int i=0;i<1300 && idle<25;i++)
            {
                scheduler.Tick(view);
                idle=scheduler.Pending==0 && !scheduler.Busy ? idle+1 : 0;
            }
            Assert.AreEqual(25,idle,$"{scheduler.Splits} splits / {scheduler.Merges} merges");
            new TreeAudit().Check(rig.planet.Chunks,scheduler,true);
        }

        [UnityTest]
        public IEnumerator TerrainTourRotationShiftAndRelease()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Elyria.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var rig=Object.FindAnyObjectByType<ElyriaCamera>();
            var guide=rig.GetComponent<AtlasGuide>();
            var p=rig.planet;
            Assert.IsNotNull(p.Atlas);
            Assert.AreEqual(DetailMode.Full,p.Atlas.Mode);
            Assert.AreSame(p.Atlas,p.Chunks.Atlas);
            Assert.IsNotNull(guide);
            var audit=new TreeAudit();
            rig.Body.Global=new double3(1e12,1e11,-1e9);
            p.transform.rotation=Quaternion.Euler(37,-45,15);
            for (int i=0;i<112;i++)
            {
                guide.Tour(i*.5f);
                yield return null;
                audit.Check(p.Chunks,p.Scheduler,true);
                Assert.Greater(p.Scheduler.Visible,0);
            }
            guide.Go(guide.Find("EL-S02"));
            Assert.AreEqual(65000,rig.Altitude,.001);
            for (int i=0;i<400 && (i<10 || p.Scheduler.Busy || p.Scheduler.Pending>0);i++) yield return null;
            audit.Check(p.Chunks,p.Scheduler,true);
            var before=rig.Body.Global;
            var meshes=new List<Mesh>();
            int stitch=0;
            foreach (var chunk in p.Chunks.Active)
            {
                meshes.Add(chunk.Mesh);
                var node=p.Scheduler.Tree.Find(chunk.Key);
                if (p.Scheduler.Tree.StitchMask(node)!=0) stitch++;
                var vertices=chunk.Mesh.vertices;
                foreach (var v in vertices)
                {
                    if (math.distance(chunk.Centre+(double3)(float3)v,node.Centre)>node.Bound+.01)
                        Assert.Fail("Vertex outside culling envelope");
                }
            }
            Assert.Greater(stitch,0);
            p.Scheduler.Hold=true;
            int builds=p.Chunks.Generations;
            for (int i=0;i<20;i++) { rig.ForceShift(); yield return null; }
            Assert.AreEqual(before,rig.Body.Global);
            Assert.AreEqual(builds,p.Chunks.Generations);
            Assert.AreEqual(65000,rig.Altitude,.001);
            var previous=p.Scheduler;
            var terrain=p.Atlas;
            p.SetAtlas(null);
            yield return null;
            Assert.IsTrue(terrain==null);
            Assert.IsNull(previous.InProgress);
            Assert.AreEqual(0,previous.Staged);
            foreach (var mesh in meshes) Assert.IsTrue(mesh==null,"retained terrain mesh");
        }
    }
}
#endif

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
            // Preserve the OA-PE-004 sphere baseline. Atlas coverage is exercised separately.
            rig.planet.SetAtlas(null);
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

        static LODView Look(double distance) => new(new double3(0,0,-distance),
            new double3(0,0,1),new double3(0,1,0),60,1080,16d/9);

        [UnityTest]
        public IEnumerator InterruptEachStagingBoundary()
        {
            var audit=new TreeAudit();
            var near=Look(1200010);
            var far=Look(1e12);
            var meshes=new List<Mesh>();
            var buffers=new List<System.WeakReference>();
            // One row per call, one upload at most. A full upload defers Commit.
            foreach(int stop in new[]{1,17,34,51,68})
            {
                var s=LODSettings.Preset(LODPreset.Low);
                s.generationMs=s.uploadMs=float.Epsilon;
                s.maxUploads=1;
                rig.planet.SetAutomatic(s);
                for(int i=0;i<stop;i++)
                {
                    LOD.Tick(near);
                    audit.Check(Manager,LOD,true);
                }
                Assert.AreEqual(stop/17,LOD.Staged);
                Assert.AreEqual(6,Manager.Count);
                if (stop==1) buffers.Add(WeakData(LOD));
                for(int i=0;i<LOD.Staged;i++) meshes.Add(LOD.Prepared(i).Mesh);
                if (stop==68) Assert.AreEqual(NodePhase.Ready,LOD.Tree.Find(LOD.Target.Value).Phase);
                LOD.Tick(far);
                Assert.IsNull(LOD.InProgress);
                Assert.AreEqual(1,LOD.Cancelled);
                Assert.IsFalse(LOD.Busy);
                Assert.AreEqual(0,LOD.Staged);
                audit.Check(Manager,LOD,true);
            }
            // Commit is synchronous, so reverse at the first possible point after
            // restitching. Then interrupt a fully prepared merge before its swap.
            for(int i=0;i<69;i++) LOD.Tick(near);
            Assert.AreEqual(1,LOD.Splits);
            audit.Check(Manager,LOD,true);
            for(int i=0;i<17;i++) LOD.Tick(far);
            Assert.AreEqual(1,LOD.Staged);
            meshes.Add(LOD.Prepared(0).Mesh);
            LOD.Tick(near);
            Assert.AreEqual(2,LOD.Cancelled);
            Assert.AreEqual(0,LOD.Merges);
            audit.Check(Manager,LOD,true);
            rig.FarView();
            yield return Settle();
            Assert.AreEqual(6,Manager.Count);
            foreach(var m in meshes) Assert.IsTrue(m==null,"abandoned staged Mesh");
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            System.GC.Collect();
            foreach(var weak in buffers) Assert.IsFalse(weak.IsAlive,"discarded data retained");
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static System.WeakReference WeakData(ChunkScheduler s)
        {
            Assert.IsNotNull(s.InProgress);
            return new System.WeakReference(s.InProgress);
        }

        [UnityTest]
        public IEnumerator DisposeDuringPreparationDetachesShift()
        {
            int Subscriptions()
            {
                var field=typeof(OrbitalApes.Coordinates.FloatingOrigin).GetField("Shifted",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                var action=(System.Delegate)field.GetValue(rig.Space);
                int count=0;
                if (action!=null)
                    foreach(var callback in action.GetInvocationList()) if (ReferenceEquals(callback.Target,rig.planet)) count++;
                return count;
            }
            var s=LODSettings.Preset(LODPreset.High);
            s.maxUploads=1;
            rig.planet.SetAutomatic(s);
            var scheduler=LOD;
            var manager=Manager;
            scheduler.Tick(Look(1200010));
            Assert.AreEqual(1,Subscriptions());
            Assert.AreEqual(1,scheduler.Staged);
            var mesh=scheduler.Prepared(0).Mesh;
            rig.planet.enabled=false;
            rig.ForceShift();
            yield return null;
            Assert.IsTrue(mesh==null);
            Assert.AreEqual(0,Subscriptions());
            Assert.AreEqual(0,manager.Count);
            Assert.IsFalse(scheduler.Busy);
            Assert.IsNull(scheduler.InProgress);
            Assert.AreEqual(0,scheduler.Pending);
            rig.planet.enabled=true;
            Assert.AreEqual(1,Subscriptions());
        }

        [UnityTest]
        public IEnumerator IndependentCapsAndDepth()
        {
            var audit=new TreeAudit();
            foreach(int cap in new[]{6,4096})
            {
                var settings=LODSettings.Preset(LODPreset.High);
                settings.maxActive=cap;
                settings.memoryMiB=1;
                settings.maxLevel=16;
                settings.maxPending=4;
                rig.planet.SetAutomatic(settings);
                rig.Survey(10);
                yield return Settle();
                Assert.AreEqual("LIMIT",LOD.Reason);
                Assert.AreEqual(cap==6 ? 6 : 18,Manager.Count);
                audit.Check(Manager,LOD,true);
            }
            var high=LODSettings.Preset(LODPreset.High);
            high.maxActive=1024;
            high.memoryMiB=64;
            high.maxLevel=16;
            high.splitPixels=.002f;
            high.mergePixels=.001f;
            rig.planet.SetAutomatic(high);
            rig.NearSurface(.25);
            for(int i=0;i<250 && LOD.MaxLevel<16;i++)
            {
                yield return null;
                audit.Check(Manager,LOD);
            }
            Assert.AreEqual(16,LOD.MaxLevel);
            rig.FarView();
            yield return Settle();
            Assert.AreEqual(6,Manager.Count);
        }

        [UnityTest]
        public IEnumerator ScratchReuseDoesNotMutateUploadedMesh()
        {
            var settings=LODSettings.Preset(LODPreset.Low);
            settings.generationMs=float.Epsilon;
            settings.maxUploads=1;
            rig.planet.SetAutomatic(settings);
            var view=Look(1200010);
            LOD.Tick(view);
            var data=LOD.InProgress;
            Assert.IsNotNull(data);
            for (int i=1;i<=16;i++) LOD.Tick(view);
            var first=LOD.Prepared(0).Mesh;
            var positions=first.vertices;
            LOD.Tick(view);
            Assert.AreSame(data,LOD.InProgress);
            for(int i=0;i<16;i++) LOD.Tick(view);
            Assert.AreEqual(2,LOD.Staged);
            CollectionAssert.AreEqual(positions,first.vertices);
            Assert.AreNotSame(first,LOD.Prepared(1).Mesh);
            LOD.Tick(Look(1e12));
            yield return null;
            Assert.IsTrue(first==null);
        }

        [UnityTest]
        public IEnumerator TinyPositiveBudgetsStillFinishAndDisposeClearsWork()
        {
            var settings=LODSettings.Preset(LODPreset.Low);
            settings.generationMs=settings.uploadMs=float.Epsilon;
            settings.maxUploads=1;
            rig.planet.SetAutomatic(settings);
            var scheduler=LOD;
            var view=new LODView(new double3(0,0,-1200010),new double3(0,0,1),
                new double3(0,1,0),60,1080,16d/9);
            for(int i=0;i<100 && scheduler.Splits==0;i++) scheduler.Tick(view);
            Assert.AreEqual(1,scheduler.Splits,"A positive budget must guarantee progress");
            scheduler.Tick(view);
            Assert.IsTrue(scheduler.Busy);
            rig.planet.SetChunks(0,16);
            Assert.IsFalse(scheduler.Busy);
            Assert.AreEqual(0,scheduler.Pending);
            Assert.AreEqual(0,scheduler.Staged);
            yield return null;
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

#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEditor.SceneManagement;
using Session=UnityEditor.SessionState;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class LivingTests
    {
        // Application.quitting runs before the last scene objects restore
        // their device settings. Restore again in Edit mode, including when
        // entering or leaving play reloads the domain.
        const string Review="OrbitalApes.QuietReview.";
        [UnityEditor.InitializeOnLoadMethod]
        static void ObserveReviewEnd()
        {
            UnityEditor.EditorApplication.playModeStateChanged-=RestoreReview;
            UnityEditor.EditorApplication.playModeStateChanged+=RestoreReview;
        }

        static void RestoreReview(UnityEditor.PlayModeStateChange state)
        {
            if(state!=UnityEditor.PlayModeStateChange.EnteredEditMode || !Session.GetBool(Review+"Active",false))return;
            Application.targetFrameRate=Session.GetInt(Review+"Rate",-1);
            QualitySettings.vSyncCount=Session.GetInt(Review+"Sync",0);
            AudioListener.pause=Session.GetBool(Review+"Paused",false);
            Session.EraseBool(Review+"Active");
            Session.EraseBool(Review+"Paused");
            Session.EraseInt(Review+"Sync");
            Session.EraseInt(Review+"Rate");
        }

        // Optional one-shot pacing for local editor reviews on laptops.
        // Set the session key just before starting the PlayMode suite.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PaceEditorReview()
        {
            const string key="OrbitalApes.NextReviewFps";
            int fps=UnityEditor.SessionState.GetInt(key,0);
            if(fps<=0)return;
            UnityEditor.SessionState.EraseInt(key);
            const string silent="OrbitalApes.NextReviewSilent";
            bool quiet=UnityEditor.SessionState.GetBool(silent,false);
            UnityEditor.SessionState.EraseBool(silent);
            bool wasPaused=AudioListener.pause;
            if(quiet)AudioListener.pause=true;
            int sync=QualitySettings.vSyncCount,rate=Application.targetFrameRate;
            Session.SetInt(Review+"Sync",sync);
            Session.SetInt(Review+"Rate",rate);
            Session.SetBool(Review+"Paused",wasPaused);
            Session.SetBool(Review+"Active",true);
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=Mathf.Clamp(fps,10,60);
            Debug.Log($"Editor review cap {Application.targetFrameRate} FPS");
            Application.quitting+=()=>{
                if(quiet)AudioListener.pause=wasPaused;
                QualitySettings.vSyncCount=sync;
                Application.targetFrameRate=rate;
            };
        }

        [Test]
        public void PlantHeightReusesTheExactSignedBed()
        {
            for(int i=-18;i<=18;i++)
            for(int j=-12;j<=12;j++){
                double x=i*56.375,z=j*49.125;
                double local=OrbitalApes.Planets.VenetsRelief.Local(x,z,out double bed);
                Assert.AreEqual(OrbitalApes.Planets.VenetsRelief.Bed(x,z),bed);
                double curved=System.Math.Max(0,bed)-OrbitalApes.Planets.VenetsRelief.Datum
                    -(x*x+z*z)/(2*OrbitalApes.Planets.PlanetAtlas.ReferenceRadius);
                Assert.AreEqual(curved,local);
            }
        }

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
            Assert.IsTrue(compute.HasKernel("Talus"));
            Assert.IsTrue(Resources.Load<Shader>("Living").isSupported);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CanopyShadowWindowWidensWithoutACut(int tier)
        {
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            var span=SystemType.GetMethod("ShadowSpan",flags);
            float Width(float h)=>(float)span.Invoke(null,new object[]{tier,h});
            Assert.AreEqual(62,Width(0));
            float prior=Width(0);
            for(int metres=1;metres<=2300;metres++){
                float next=Width(metres);
                Assert.That(next-prior,Is.InRange(0f,4.6f));
                prior=next;
            }
            Assert.Greater(Width(235),800);
        }

        [TestCase(1,14,5)]
        [TestCase(2,10,3)]
        public void PalmFrondsMeetAtEveryJoint(int lod,int blades,int steps)
        {
            var mesh=typeof(Venets).Assembly.GetType("OrbitalApes.Demo.VenetsMesh");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            foreach(bool coconut in new[]{false,true}){
                var instance=mesh.GetConstructor(flags,null,new[]{typeof(bool)},null).Invoke(new object[]{false});
                mesh.GetMethod("PalmTree",flags).Invoke(instance,new object[]{coconut,lod});
                var points=(System.Collections.Generic.List<Vector3>)mesh.GetField("points",flags).GetValue(instance);
                var uv=(System.Collections.Generic.List<Vector2>)mesh.GetField("uv",flags).GetValue(instance);
                int start=uv.FindIndex(v=>v.x<0);
                Assert.Greater(start,0);
                Assert.AreEqual(blades*steps*8,points.Count-start);
                for(int i=start;i<points.Count;i+=8){
                    Assert.AreEqual(points[i],points[i+4]);
                    Assert.AreEqual(points[i+3],points[i+7]);
                    if(uv[i].y==0)continue;
                    foreach(int j in new[]{i,i+4}){
                        Assert.AreEqual(points[j-5],points[j]);
                        Assert.AreEqual(points[j-6],points[j+1]);
                        Assert.AreEqual(uv[j-6],uv[j+1]);
                    }
                }
            }
        }

        [TestCase("Fir")]
        [TestCase("FirStand")]
        [TestCase("Outcrop")]
        [TestCase("WoodlandTree")]
        public void NaturalMeshesAreRepeatableAndRooted(string shape)
        {
            var mesh=typeof(Venets).Assembly.GetType("OrbitalApes.Demo.VenetsMesh");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Vector3[] Make(){
                var instance=mesh.GetConstructor(flags,null,new[]{typeof(bool)},null).Invoke(new object[]{false});
                mesh.GetMethod(shape,flags).Invoke(instance,null);
                var vertices=(System.Collections.Generic.List<Vector3>)mesh.GetField("points",flags).GetValue(instance);
                var normals=(System.Collections.Generic.List<Vector3>)mesh.GetField("normals",flags).GetValue(instance);
                Assert.AreEqual(vertices.Count,normals.Count);
                Assert.IsTrue(normals.All(n=>Mathf.Abs(n.sqrMagnitude-1)<.001f));
                Assert.IsTrue(vertices.All(p=>p.sqrMagnitude<1024));
                return vertices.ToArray();
            }
            var sample=Make();
            Assert.Less(sample.Min(p=>p.y),0);
            Assert.Greater(sample.Max(p=>p.y),.4f);
            CollectionAssert.AreEqual(sample,Make());
        }

        [TestCase(0,16,4)]
        [TestCase(1,10,2)]
        [TestCase(2,6,1)]
        public void TuftRingsShareVerticesOnlyWithinOneBlade(int band,int blades,int steps)
        {
            var mesh=typeof(Venets).Assembly.GetType("OrbitalApes.Demo.VenetsMesh");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var instance=mesh.GetConstructor(flags,null,new[]{typeof(bool)},null).Invoke(new object[]{false});
            mesh.GetMethod("Tuft",flags).Invoke(instance,new object[]{band});
            var points=(System.Collections.Generic.List<Vector3>)mesh.GetField("points",flags).GetValue(instance);
            var triangles=(System.Collections.Generic.List<int>)mesh.GetField("tris",flags).GetValue(instance);
            int perBlade=2*(steps+1);
            Assert.AreEqual(blades*perBlade,points.Count);
            Assert.AreEqual(blades*steps*6,triangles.Count);
            for(int i=0;i<triangles.Count;i++)
                Assert.AreEqual(i/(steps*6),triangles[i]/perBlade);
            Assert.AreEqual(points.Count,triangles.Distinct().Count());
        }

        [Test]
        public void OrbitalStylesExcludeStarAndAtlas()
        {
            var get=typeof(AurelisView).GetMethod("SurfaceStyle",BindingFlags.Static|BindingFlags.NonPublic);
            var ids="ignis vespera rubis titanor kronos nerea nox phobris selena pyros cryona entar mira".Split(' ');
            int Style(string id)=>(int)get.Invoke(null,new object[]{id});
            Assert.AreEqual(0,Style("elyria"));
            Assert.AreEqual(0,Style("aurelis"));
            Assert.AreEqual(0,Style("unspecified"));
            CollectionAssert.AreEqual(Enumerable.Range(1,13).ToArray(),ids.Select(Style).ToArray());
        }

        [Test]
        public void DistantGroupsFollowGroundQuality()
        {
            var get=SystemType.GetMethod("WoodlandReach",BindingFlags.Static|BindingFlags.NonPublic);
            float Radius(int tier)=>(float)get.Invoke(null,new object[]{tier});
            Assert.Greater(Radius(1),Radius(0));
            Assert.Greater(Radius(2),Radius(1));
            Assert.LessOrEqual(Radius(2),2400);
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
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var needles=(Texture2D)SystemType.GetField("needles",flags).GetValue(owner);
            var far=(RenderTexture)SystemType.GetField("distant",flags).GetValue(owner);
            var field=(RenderTexture)SystemType.GetField("instances",flags).GetValue(owner);
            var meshes=(Mesh[])SystemType.GetField("meshes",flags).GetValue(owner);
            Assert.AreEqual(11,meshes.Length);
            Assert.IsTrue(meshes[10] && meshes[10].vertexCount>0);
            Assert.AreEqual(2*(3*65536+(meshes.Length-3)*32768),field.width*field.height);
            Assert.IsTrue(needles && needles.mipmapCount>1);
            Assert.IsTrue(far && far.IsCreated());
            Object.Destroy(view.gameObject);
            yield return null;yield return null;
            Assert.IsTrue(!needles && !far && !field);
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

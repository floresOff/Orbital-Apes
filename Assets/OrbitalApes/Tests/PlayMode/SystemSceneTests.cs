#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class SystemSceneTests
    {
        AurelisView view;
        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Focus("elyria");
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CutWithinHistoryWindow()
        {
            var air=view.Atmosphere;
            var point=view.Eye.Global;
            var saved=view.SaveWeather();
            yield return null;
            Assert.IsTrue(air.Accumulating);
            view.Clock.Jump(.1);
            yield return null;
            yield return null;
            Assert.IsFalse(air.Accumulating);
            Assert.AreEqual(view.Snapshot.Instant,air.PreparedAt);
            var expected=new StellarLight(view.Snapshot,view.Eye.Global);
            Assert.AreEqual(expected.Direction,view.Star.Observer.Direction);
            Assert.AreEqual(expected.Visibility,view.Star.Observer.Visibility);
            view.LoadWeather(saved);
            yield return null;
            yield return null;
            Assert.AreEqual(default(SimulationInstant),air.PreparedAt);
            Assert.Less(math.distance(point,view.Eye.Global),.001);
            Assert.IsFalse(air.Accumulating);
            Assert.IsTrue(((RenderTexture)air.CloudTexture).IsCreated() && ((RenderTexture)air.ShadowTexture).IsCreated());
        }

        [UnityTest]
        public IEnumerator ReuseThenUnload()
        {
            var pass=view.Atmosphere;
            var lut=pass.Optical;
            var ring=view.Ring;
            var rt=pass.CloudTexture;
            var dir=PlanetAtlas.Direction(-48,12);
            double elevation=view.elyria.Atlas.Elevation(dir);
            foreach(string id in new[]{"vespera","rubis","kronos","elyria"})
            {
                view.Focus(id);
                view.Clock.SetRate(1000000);
                yield return null;
                view.Clock.SetRate(0);
                yield return null;
                yield return null;
                if(id!="kronos") Assert.AreEqual(view.Snapshot.Instant,pass.PreparedAt);
                else Assert.Less(Vector3.Angle(ring.up,(Vector3)(float3)view.Snapshot[id].Rotation.Axes.c1),.03);
                Assert.AreEqual(id=="elyria",view.Near);
            }
            Assert.AreEqual(3,pass.TableCount);
            Assert.AreSame(lut,pass.Optical);
            Assert.AreEqual(TerrainStyle.R2Balanced,view.elyria.Style);
            Assert.AreEqual(elevation,view.elyria.Atlas.Elevation(dir));
            Assert.AreEqual(view.Snapshot["elyria"].Body.Orbit.A,view.Units.EU);
            Assert.AreEqual(9.4,view.Units.GravityUnit,1e-10);
            Assert.AreEqual(view.Snapshot["elyria"].Body.Mass,view.Units.MassUnit);
            var audit=new TreeAudit();
            for(int i=0;i<30;i++)
            {
                yield return null;
                audit.Check(view.elyria.Chunks,view.elyria.Scheduler,true);
            }
            yield return Open();
            Assert.IsTrue(lut==null && ring==null && rt==null);
            Assert.AreEqual(0,pass.TableCount);
            Assert.AreEqual(1,view.Atmosphere.TableCount);
        }
    }
}
#endif

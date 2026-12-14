#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class EclipseSceneTests
    {
        AurelisView view;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RingsFollowPoleAndRelease()
        {
            view.Approach(view.Catalogue.Index("kronos"),false,false);
            yield return null;
            var ring=view.Ring;
            var mesh=ring.GetComponent<MeshFilter>().sharedMesh;
            var ice=ring.GetComponent<MeshRenderer>().sharedMaterial;
            var gas=ring.parent.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(ice.shader.isSupported && ring.gameObject.activeInHierarchy);
            Assert.AreEqual(AurelisView.InnerRing,gas.GetVector("_RingBelt").x);
            Assert.AreEqual(gas.GetVector("_RingBelt"),ice.GetVector("_RingBelt"));
            Assert.Greater(mesh.bounds.size.y,0);
            var prior=ice.GetVector("_SunOS");
            view.Clock.Jump(50000000);
            yield return null;
            var north=(Vector3)(float3)view.Snapshot["kronos"].Rotation.Axes.c1;
            Assert.Less(Vector3.Angle(north,ring.up),.02);
            Assert.Less(prior.y*ice.GetVector("_SunOS").y,0);
            view.ShowRings=false;
            yield return null;
            Assert.IsFalse(ring.gameObject.activeInHierarchy);
            Assert.AreEqual(0,gas.GetVector("_RingBelt").x);
            Object.Destroy(view);
            yield return null;
            yield return null;
            Assert.IsTrue(ice==null && mesh==null);
        }

        [UnityTest]
        public IEnumerator JumpFromMapAndRestoreTransit()
        {
            view.Approach(view.Catalogue.Index("selena"),false,false);
            Assert.IsTrue(view.NextEclipse(true));
            yield return null;
            yield return null;
            Assert.IsTrue(view.Near && view.SolarZoom && view.Clock.Paused);
            Assert.That(view.Star.Observer.Visibility,Is.InRange(.66,.75));
            var record=view.SaveWeather();
            var point=view.Site.Radial;
            var time=view.Snapshot.Instant;
            view.Clock.SetRate(1000000);
            yield return null;
            view.Clock.Reverse();
            yield return null;
            view.LoadWeather(record);
            yield return null;
            Assert.AreEqual(time,view.Snapshot.Instant);
            Assert.AreEqual(point,view.Site.Radial);
            Assert.That(view.Star.Observer.Visibility,Is.InRange(.66,.75));
            Assert.IsTrue(view.Atmosphere.CloudTexture!=null);
            view.ToggleMap();
            yield return null;
            Assert.IsTrue(view.IsMap);
        }

        [UnityTest]
        public IEnumerator EclipseAtMoonCentreChangesTheMaterial()
        {
            view.Approach(view.Catalogue.Index("phobris"),false,false);
            Assert.True(view.NextEclipse(false));
            yield return null;
            var aligned=view.Snapshot;
            int moon=view.Selected;
            Assert.AreEqual(0,new StellarLight(aligned,aligned[moon].Position,moon).Visibility,1e-8);
            var model=view.transform.Find("Aurelis • projected space/"+aligned[moon].Body.Name);
            var material=model.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.Greater(material.GetInt("_BlockerCount"),0);
            view.Clock.Jump(4000);
            yield return null;
            Assert.AreEqual(0,material.GetInt("_BlockerCount"));
        }
    }
}
#endif

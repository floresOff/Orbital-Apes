#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        static object ForestField(object obj,string field)=>
            obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).GetValue(obj);

        [UnityTest] public IEnumerator ForestPagesContainEveryRootBeforeDistanceCulling()
        {
            yield return null;
            var forest=ForestField(view.Center,"forest");
            var batches=(IEnumerable)ForestField(forest,"aerial");
            int stems=0,expected=0;
            for(int i=0;i<6;i++)expected+=view.Center.Population(i);
            expected+=view.Center.Population(10);
            Assert.Greater(expected,10000);
            float maxPage=0;
            foreach(object group in batches)
            {
                var roots=(Bounds)ForestField(group,"Item3");
                maxPage=Mathf.Max(maxPage,roots.extents.magnitude);
                var items=(Matrix4x4[])ForestField(group,"Item2");
                Assert.That(items.Length,Is.InRange(1,511));
                foreach(var m in items)
                {
                    if(!roots.Contains(m.GetColumn(3)))Assert.Fail("Root outside the submitted bound");
                    stems++;
                }
            }
            TestContext.WriteLine($"{stems} roots, maximum page radius {maxPage:F2} m");
            Assert.That(stems,Is.EqualTo(expected));
            Assert.Less(maxPage,560);
            var predicate=forest.GetType().GetMethod("MayDrawPage",BindingFlags.NonPublic|BindingFlags.Static);
            var mayDraw=(System.Func<Bounds,Vector3,bool>)predicate.CreateDelegate(typeof(System.Func<Bounds,Vector3,bool>));
            var radii=Shader.GetGlobalVector("_PortCanopy");
            Assert.That(radii.x,Is.EqualTo(1240*1240));
            Assert.That(radii.y,Is.EqualTo(2220*2220));
            var box=new Bounds(new Vector3(80,0,-80),new Vector3(720,42,720));
            Assert.True(mayDraw(box,box.max+Vector3.right*2219));
            Assert.True(mayDraw(box,box.min-Vector3.forward*2219));
            Assert.False(mayDraw(box,box.max+Vector3.up*2221));
            Assert.False(mayDraw(box,box.center+new Vector3(-1999,0,1999)));
            var run=forest.GetType().GetMethod("VisibleRun",BindingFlags.NonPublic|BindingFlags.Static);
            var trim=(System.Func<Matrix4x4[],Vector3,(int,int)>)run.CreateDelegate(
                typeof(System.Func<Matrix4x4[],Vector3,(int,int)>));
            var far=Matrix4x4.Translate(new Vector3(700,-270,2140));
            var near=Matrix4x4.Translate(new Vector3(600,-270,2110));
            Assert.AreEqual((1,3),trim(new[]{far,near,far,near,far},Vector3.zero));
            Assert.AreEqual((0,1),trim(new[]{far,near},far.GetColumn(3)+new Vector4(2219,0,0,0)));
            Assert.AreEqual((2,0),trim(new[]{far,far},Vector3.zero));
            Assert.AreEqual((0,0),trim(new Matrix4x4[0],Vector3.zero));
        }

        [UnityTest] public IEnumerator ForestQualitySwitchKeepsCampusAndSunThroughTheAerialThreshold()
        {
            var c=view.Center;
            int population=c.Plants;
            var at=view.Snapshot.Instant;
            var snap=typeof(AurelisView).GetMethod("SnapPort",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach(var tier in new[]{SpaceQuality.High,SpaceQuality.Performance,SpaceQuality.High})
            {
                view.SetSpaceQuality(tier);
                foreach(var tilt in new[]{16f,51f})
                {
                    view.PortOrbit(7,tilt,440,new Vector3(15,9,10));
                    snap.Invoke(view,null);
                    for(int i=0;i<4;i++)yield return null;
                    float h=c.Root.InverseTransformPoint(view.transform.position).y;
                    Assert.AreEqual(tilt>30,h>218);
                    Assert.AreEqual(tier,c.Cinema.Tier);
                    Assert.AreEqual(population,c.Plants);
                    Assert.Greater(c.ForestSubmissions,0);
                    Assert.That(c.SubmittedPlants,Is.InRange(1,population));
                    Assert.That(c.ShadowPlants,Is.InRange(1,population));
                    var depth=Shader.GetGlobalTexture("_PortDepth") as RenderTexture;
                    Assert.True(depth && depth.IsCreated());
                    Assert.AreEqual(tier==SpaceQuality.Performance?1536:3072,depth.width);
                    Assert.AreEqual(c.SunHeight,Shader.GetGlobalVector("_PortSun").y,1e-4);
                    Assert.AreEqual(at,view.Snapshot.Instant);
                }
            }
        }

        [UnityTest] public IEnumerator ForestZoomAndMapRestoreTheSameStandsAndSunMask()
        {
            yield return BoardSpectrum();
            var center=view.Center;
            int plants=center.Plants;
            float scale=view.Dolly/(float)math.distance(view.ActiveProbe.Barycentric.Position,view.Eye.Global);
            void Pose(float range)
            {
                view.Dolly=range*scale;
                view.ArcTilt=2.38f;
                view.CameraPitch=4;
            }

            Pose(1250);
            for(int i=0;i<6;i++)yield return null;
            Assert.Greater(center.SubmittedPlants,0);
            int close=center.SubmittedPlants;
            Assert.Greater(center.ShadowPlants,0);

            Pose(3200);
            for(int i=0;i<6;i++)yield return null;
            Assert.True(center.Root.gameObject.activeSelf);
            Assert.That(center.SubmittedPlants,Is.Zero);
            Assert.That(center.ForestSubmissions,Is.Zero);
            Tap("Map");yield return null;
            view.Map(ObservatoryMode.System);yield return null;
            Tap("К ракете    M");
            for(int i=0;i<6;i++)yield return null;
            center=view.Center;
            Assert.True(center.Root.gameObject.activeSelf);
            Assert.That(center.SubmittedPlants,Is.Zero);
            Assert.Greater(center.ShadowPlants,0);
            Pose(1250);
            for(int i=0;i<6;i++)yield return null;
            Assert.AreEqual(plants,center.Plants);
            Assert.AreEqual(close,center.SubmittedPlants);
            Assert.Greater(center.ShadowPlants,0);
        }
    }
}
#endif

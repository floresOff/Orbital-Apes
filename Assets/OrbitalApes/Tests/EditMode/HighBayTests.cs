#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class HighBayTests
    {
        [TestCase("LiftTable",4,4.28f,4.28f)]
        [TestCase("LiftLanding",8.365f,5.62f,4.377f)]
        [TestCase("LiftService",2.303f,3.91f,2.271f)]
        public void BlenderMeshesCarryMetresAndSurfaceChannels(string key,float h,float w,float d)
        {
            var mesh=Resources.Load<Mesh>(key);
            Assert.IsTrue(mesh && mesh.isReadable);
            Assert.AreEqual(1,mesh.subMeshCount);
            Assert.Less(mesh.GetIndexCount(0)/3,3000);
            Assert.AreEqual(0,mesh.bounds.min.y,.009);
            Assert.Less(Vector3.Distance(mesh.bounds.size,new Vector3(w,h,d)),.003f);
            Assert.IsTrue(mesh.normals.All(n=>Mathf.Abs(n.sqrMagnitude-1)<.001f));
            Assert.AreEqual(mesh.vertexCount,mesh.uv.Length);
            var colors=mesh.colors32;
            Assert.AreEqual(mesh.vertexCount,colors.Length);
            Assert.IsTrue(colors.All(c=>(c.a&63)<=3));
            var codes=colors.Select(c=>c.a>>6).Distinct().OrderBy(v=>v);
            CollectionAssert.AreEqual(key=="LiftTable"?new[]{1,2,3}:new[]{0},codes);
            var triangles=mesh.triangles;
            // Each face must have a single finish and must move as one piece.
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=colors[triangles[i]].a;
                if(a!=colors[triangles[i+1]].a || a!=colors[triangles[i+2]].a)
                    Assert.Fail("Mixed section or material on face "+i/3);
            }
        }
    }
}
#endif

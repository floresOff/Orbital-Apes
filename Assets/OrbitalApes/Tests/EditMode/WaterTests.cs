using NUnit.Framework;
using OrbitalApes.Planets;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Tests
{
    public sealed class WaterTests
    {
        [Test]
        public void OpticalKernelKeepsCliffOutAndReflectsOnlyAtSpecularAngles()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                Assert.Ignore("Requires graphics device");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/OrbitalApes/Tests/EditMode/WaterProbe.shader");
            Assert.IsTrue(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader));
            var pass=new Material(shader);
            var target=RenderTexture.GetTemporary(128,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var previous=RenderTexture.active;
            try
            {
                Graphics.Blit(Texture2D.blackTexture,target,pass);
                var request=AsyncGPUReadback.Request(target,0);
                request.WaitForCompletion();
                Assert.False(request.hasError);
                var p=request.GetData<Color>();
                for(int i=0;i<120;i++)
                {
                    Assert.AreEqual(400,p[i].r,.001);
                    Assert.AreEqual(1,p[i].b,1e-5);
                    Assert.GreaterOrEqual(p[i].a,0);
                    if(i==0) continue;
                    Assert.Less(p[i].g,p[i-1].g);
                    Assert.Less(p[i-1].g-p[i].g,.01);
                }
                Assert.Greater(p[120].r,p[121].r*10,"Reflection direction");
                Assert.Greater(p[120].r,p[123].r,"Rougher surface spreads the peak");
                Assert.Greater(p[120].r,p[126].r,"Finite stellar disk");
                Assert.AreEqual(0,p[124].r,1e-6,"Night");
                Assert.AreEqual(0,p[125].r,1e-6,"Occluded");
                Assert.AreEqual(1-.0204,p[122].g,.0001);
                Assert.Less(p[120].g,p[122].g,"Fresnel at grazing angle");
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pass);
            }
        }

        [Test]
        public void ShelfTexelsPreserveOceanCoverageAndMetricDepth()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                Assert.Ignore("Requires graphics device");
            var shader=Resources.Load<Shader>("Shelf");
            Assert.IsTrue(shader && shader.isSupported);
            var map=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas").map;
            var raw=map.GetRawTextureData<Color32>();
            var target=RenderTexture.GetTemporary(1024,512,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear);
            var previous=RenderTexture.active;
            var pass=new Material(shader);
            try
            {
                Graphics.Blit(map,target,pass);
                RenderTexture.active=target;
                // Use GPU texture order. Screen readback on D3D can invert the rows.
                var request=AsyncGPUReadback.Request(target,0,TextureFormat.RGBAFloat);
                request.WaitForCompletion();
                Assert.False(request.hasError);
                var pixels=request.GetData<Color>();
                int mixed=0,deep=0,dry=0;
                // Include wrap neighbours, both caps and island-sized mixed cells.
                for(int y=0;y<512;y+=7)
                for(int x=0;x<1024;x+=11)
                {
                    float depth=0;
                    int count=0;
                    for(int j=0;j<4;j++)
                    for(int i=0;i<4;i++)
                    {
                        Color32 p=raw[(4*y+j)*4096+4*x+i];
                        if((p.g>>4)!=0) continue;
                        count++;
                        depth+=Mathf.Max(0,8192-(p.b+256*p.a)*.25f);
                    }
                    Color pair=pixels[y*1024+x];
                    Assert.AreEqual(count/16f,pair.g,1e-5,$"{x},{y}, opposite={pixels[(511-y)*1024+x]} first={pixels[0]}");
                    Assert.AreEqual(depth/16,pair.r,Mathf.Max(.001f,depth/16000));
                    if(count==0) dry++;
                    else if(count<16) mixed++;
                    else if(pair.r>2000) deep++;
                }
                Assert.Greater(mixed,10);
                Assert.Greater(dry,100);
                Assert.Greater(deep,100);
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(pass);
            }
        }
    }
}

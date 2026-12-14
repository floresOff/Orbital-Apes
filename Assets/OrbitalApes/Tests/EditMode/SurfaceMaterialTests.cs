using System.Collections.Generic;
using NUnit.Framework;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Tests
{
    public sealed class SurfaceMaterialTests
    {
        static SurfaceLibrary Library()=>AssetDatabase.LoadAssetAtPath<SurfaceLibrary>(
            "Assets/OrbitalApes/Demo/Resources/ElyriaGround.strata");

        [Test] public void ImportedBanksUseTheShaderLayout()
        {
            var lib=Library();
            Assert.AreEqual(16,new HashSet<string>(lib.names).Count);
            CollectionAssert.AreEqual(("Granite Basalt Sandstone Weathered DrySoil WetSoil Forest Grass "+
                "Dune Beach Snow Ice Gravel Clay Ash Scree").Split(' '),lib.names);
            foreach(var tex in new[]{lib.pigment,lib.structure})
            {
                Assert.AreEqual(16,tex.depth);
                Assert.AreEqual(512,tex.width);
                Assert.AreEqual(512,tex.height);
                Assert.AreEqual(10,tex.mipmapCount);
                Assert.AreEqual(TextureFormat.BC7,tex.format);
                Assert.AreEqual(TextureWrapMode.Repeat,tex.wrapMode);
                Assert.AreEqual(FilterMode.Trilinear,tex.filterMode);
                Assert.IsFalse(tex.isReadable);
            }
            var shader=Shader.Find("Orbital Apes/Surface Check");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }

        [Test] public void ActualGpuChannelsHaveReliefAndDifferentRoughness()
        {
            var lib=Library();
            var rough=new double[16];
            var slice=new Texture2D(512,512,TextureFormat.BC7,false,true);
            var uncompressed=RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var previous=RenderTexture.active;
            try
            {
                foreach(var tex in new[]{lib.pigment,lib.structure})
                for(int i=0;i<16;i++)
                {
                    Graphics.CopyTexture(tex,i,0,slice,0,0);
                    Graphics.Blit(slice,uncompressed);
                    var read=AsyncGPUReadback.Request(uncompressed,0,TextureFormat.RGBA32);
                    read.WaitForCompletion();
                    Assert.IsFalse(read.hasError);
                    var data=read.GetData<Color32>();
                    int low=255,high=0;
                    double sum=0;
                    for(int j=0;j<data.Length;j+=13)
                    {
                        var c=data[j];
                        int v=tex==lib.pigment?c.a:c.r;
                        low=math.min(low,v);high=math.max(high,v);
                        sum+=v;
                    }
                    Assert.Greater(high-low,3,lib.names[i]);
                    if(tex==lib.pigment) rough[i]=sum/((data.Length+12)/13)/255;
                }
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(uncompressed);
                Object.DestroyImmediate(slice);
            }
            Assert.Less(rough[5],rough[4]);
            Assert.Less(rough[11],rough[10]);
        }

        [Test] public void NeighbouringPivotsAgreeAtProjectionAndWarpFrequencies()
        {
            var point=new double3(-1048576.125,4095.999,-319872.578);
            foreach(double3 centre in new[]{point-73,point+28,point+new double3(101,-204,38)})
            {
                double3 p=(double3)((float3)SurfaceLibrary.Phase(centre)+(float3)(point-centre));
                foreach(double stride in new[]{4096,128,16,8,2,.25})
                {
                    var error=p-point;
                    error-=math.round(error/stride)*stride;
                    Assert.Less(math.cmax(math.abs(error)),.0005);
                }
            }
        }
    }
}

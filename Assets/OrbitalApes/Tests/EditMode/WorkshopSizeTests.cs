using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;

namespace OrbitalApes.Tests
{
    public sealed class WorkshopSizeTests
    {
        [TestCase(PartSize.XS,"D2 B1 S1 S8 A2 Q1 G1 M1 M2 M3 M4 V1 L1 H2 D3 O1 T1 B0 O2 O3 L2 L3 L4 L5 G2")]
        [TestCase(PartSize.S,"P1 T4 E9 F2 B8 S3 A9 A30 K1 O4 O5 C0 L6")]
        [TestCase(PartSize.M,"C1 T16 E46 D1 H1 N1 A1 F1 N2")]
        public void StockPartsRetainRealInterfaceDiameters(PartSize size,string codes)
        {
            foreach(string code in codes.Split(' '))
            {
                var item=PartSpec.All.Single(p=>p.Code==code);
                Assert.AreEqual(size,item.Size,code);
            }
            foreach(var item in PartSpec.All)
                Assert.AreEqual(PartSpec.SizeForDiameter(2*item.Radius),item.Size,item.Code);
        }

        [Test] public void CatalogIdentifiersAreUnambiguous()
        {
            foreach(var group in PartSpec.All.GroupBy(p=>p.Code,StringComparer.OrdinalIgnoreCase))
                Assert.AreEqual(1,group.Count(),"Duplicate part code "+group.Key);
            Assert.AreEqual("G1",PartSpec.Get(ModuleKind.Gravimeter).Code);
            Assert.AreEqual("G2",PartSpec.Get(ModuleKind.LandingLeg).Code);
        }

        [Test] public void BoundaryBelongsToTheSmallerClass()
        {
            float[] ends={.625f,1.5f,2.5f,3.75f};
            for(int i=0;i<ends.Length;i++)
            {
                Assert.AreEqual((PartSize)i,PartSpec.SizeForDiameter(ends[i]));
                Assert.AreEqual((PartSize)(i+1),PartSpec.SizeForDiameter(ends[i]+.0001f));
            }
            foreach(float bad in new[]{-1f,0f,float.NaN,float.PositiveInfinity,float.NegativeInfinity})
                Assert.Throws<ArgumentOutOfRangeException>(()=>PartSpec.SizeForDiameter(bad));
            Assert.AreEqual(PartSize.XL,PartSpec.SizeForDiameter(FairingProfile.MaxRadius*2));
        }
    }
}

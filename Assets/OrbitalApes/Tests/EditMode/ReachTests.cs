using NUnit.Framework;
using OrbitalApes.Planets;
using Unity.Mathematics;

namespace OrbitalApes.Tests
{
    public sealed class ReachTests
    {
        [TestCase(1, .38)]
        [TestCase(2, .54)]
        [TestCase(3, .70)]
        public void ForecastIsBodyFixedAndFrameRateIndependent(int tier,double seconds)
        {
            var v=new double3(27,-5,120);
            foreach(double fps in new[]{24d,60d,144d})
                Assert.Less(math.distance(v*seconds,PlanetSurface.Predict(v/fps,1/fps,tier)),1e-8);
            Assert.AreEqual(480*tier,math.length(PlanetSurface.Predict(new double3(300,0,0),.05,tier)),1e-8);
        }

        [Test]
        public void SeekAndPauseDoNotFloodQueue()
        {
            var delta=new double3(90000,0,0);
            Assert.AreEqual(double3.zero,PlanetSurface.Predict(delta,.016,2));
            Assert.AreEqual(double3.zero,PlanetSurface.Predict(delta,0,3));
            Assert.AreEqual(double3.zero,PlanetSurface.Predict(double3.zero,.02,3));
        }

        [Test]
        public void PredictionDoesNotReplaceCurrentFrustum()
        {
            var eye=new double3(1200300,0,0);
            var f=new double3(0,0,1);
            var up=new double3(1,0,0);
            var regular=new LODView(eye,f,up,55,1080,1.78);
            var high=new LODView(eye,f,up,55,1080,1.78,2,f*950);
            for(int i=-42;i<=42;i++)
            {
                var point=eye+new double3(-210,i*83,1530);
                Assert.AreEqual(regular.Visible(point,86,1206000,1194000,10),
                    high.Visible(point,86,1206000,1194000,10));
            }
        }
    }
}

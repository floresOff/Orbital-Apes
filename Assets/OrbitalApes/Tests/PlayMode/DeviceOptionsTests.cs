using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class DeviceOptionsTests
    {
        [Test] public void QuietReturnsPersonalQualityAndFollowsFocus()
        {
            var d=new DeviceOptions{ground=SpaceQuality.Ultra,light=SpaceQuality.High,weather=WeatherLayers.All,sync=1};
            d.quiet=true;
            Assert.AreEqual((30,0),d.Pace(true,false,-1));
            Assert.AreEqual((20,0),d.Pace(true,true,-1));
            Assert.AreEqual((12,0),d.Pace(false,false,-1));
            Assert.AreEqual(SpaceQuality.Performance,d.Lighting);
            Assert.AreEqual(SpaceQuality.Performance,d.Surface);
            Assert.AreEqual(0,(int)(d.Atmosphere&(WeatherLayers.Clouds|WeatherLayers.Shadows)));
            Assert.True((d.Atmosphere&WeatherLayers.Air)!=0);
            d.quiet=false;
            Assert.AreEqual((-1,1),d.Pace(true,true,-1));
            Assert.AreEqual(WeatherLayers.All,d.Atmosphere);
            Assert.AreEqual(SpaceQuality.Ultra,d.Surface);
            Assert.AreEqual(SpaceQuality.High,d.Lighting);
        }

        [Test] public void CapNeverRaisesExternalReviewRate()
        {
            foreach(int cap in DeviceOptions.Limits)
            {
                var d=new DeviceOptions{limit=cap,sync=1};
                Assert.AreEqual((10,0),d.Pace(true,false,10));
                Assert.AreEqual(cap==0?(-1,1):(cap,0),d.Pace(true,false,-1));
                d.quiet=true;
                Assert.AreEqual((10,0),d.Pace(false,false,10));
                Assert.LessOrEqual(d.Pace(true,false,-1).fps,30);
            }
        }

        [Test] public void DeviceValuesRoundTripSeparatelyFromTheGame()
        {
            var d=new DeviceOptions{limit=45,sync=1,quiet=true,muteInBackground=true,weather=WeatherLayers.All};
            var copy=DeviceOptions.Decode(JsonUtility.ToJson(d),null);
            Assert.True(copy.Silent(false));
            Assert.False(copy.Silent(true));
            Assert.AreEqual(45,copy.limit);
            Assert.AreEqual(30,copy.Cap(true,false));
            copy.muted=true;
            Assert.True(copy.Silent(true));
            copy.quiet=false;
            Assert.AreEqual((45,0),copy.Pace(true,false,-1));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"version\":2}")]
        [TestCase("{\"version\":1,\"limit\":-34}")]
        [TestCase("{\"version\":1,\"sync\":7}")]
        [TestCase("{\"version\":1,\"light\":12}")]
        [TestCase("{\"version\":1,\"weather\":88}")]
        public void InvalidDeviceValuesRestoreTheCurrentDefaults(string invalid)
        {
            var baseline=new DeviceOptions{limit=30};
            Assert.AreSame(baseline,DeviceOptions.Decode(invalid,baseline));
        }
    }
}

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void FrameWeather(float lon,float lat){longitude=lon;latitude=lat;}
    }
    public sealed class WeatherReview : MonoBehaviour
    {
        static bool Arg(string flag)=>Array.IndexOf(Environment.GetCommandLineArgs(),flag)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(Arg("-oaWeather")||Arg("-oaWeatherFilm")||Arg("-oaClimateBench"))
                new GameObject("Weather review").AddComponent<WeatherReview>();
        }
        AurelisView view;
        readonly WaitForEndOfFrame end=new();
        void Face(float angle,string id="elyria")
        {
            var axis=view.Snapshot[id].Position-view.Snapshot[0].Position;
            float yaw=Quaternion.LookRotation((Vector3)(float3)axis).eulerAngles.y;
            int target=view.Catalogue.Index(id);
            view.Approach(target,false,false);
            view.Chart.Fly(view.Snapshot,target,view.Catalogue[target].Radius*3.55,false);
            view.Chart.Aim(yaw+angle,14);
        }
        void Fly(double altitude,float pitch,double longitude=-50,double latitude=12,float heading=0)
        {
            if(view.Mode!=ObservatoryMode.Free) view.Free();
            var body=view.Snapshot["elyria"];
            var radial=PlanetAtlas.Direction(longitude,latitude);
            var site=new SolarSite(radial,body.Body.Radius+altitude);
            var axes=body.Rotation.Axes;
            var up=math.mul(axes,radial);
            var east=math.mul(axes,site.East);
            var north=math.cross(up,east);
            view.Eye.Global=body.Position+up*site.Radius;
            var aim=north*math.cos(math.radians(heading))+east*math.sin(math.radians(heading));
            view.transform.rotation=Quaternion.LookRotation((Vector3)(float3)aim,(Vector3)(float3)up)*Quaternion.Euler(-pitch,0,0);
        }
        IEnumerator Shot(string name,int frames=35)
        {
            for(int j=0;j<frames;j++) yield return null;
            yield return end;
            var img=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(name+".jpg",img.EncodeToJPG(94));
            Destroy(img);
            Debug.Log($"OAWeather {name} {view.Snapshot.Instant} {view.Atmosphere?.BufferBytes}");
        }
        struct Sample
        {
            public double frame,cpu,gpu;
            public float air,shadows,volume,history,composition;
            public long alloc,allocated,graphics,rt;
        }
        IEnumerator Benchmark()
        {
            using var log=new StreamWriter("Weather.csv");
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            using var gfx=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"Gfx Used Memory");
            var timing=new FrameTiming[1];
            var samples=new Sample[180];
            log.WriteLine("quality,pose,stage,frameMs,cpuMs,gpuMs,airMs,shadowMs,volumeMs,historyMs,composeMs,gcBytes,usedBytes,gfxBytes,weatherRTBytes");
            foreach(var q in new[]{SpaceQuality.High,SpaceQuality.Ultra,SpaceQuality.Performance})
            {
                view.SetSpaceQuality(q);
                foreach(string pose in new[]{"Orbit","Cloud","Ground"})
                {
                    if(pose=="Orbit") Face(35);
                    else
                    {
                        view.Clock.Seek(SimulationInstant.FromSeconds(-5998.497880232m));
                        yield return null;
                        Fly(pose=="Cloud"?7400:320,pose=="Cloud"?-17:13,SiteLongitude);
                    }
                    foreach(var layers in new[]{(WeatherLayers)0,WeatherLayers.Air,WeatherLayers.Air|WeatherLayers.Clouds,
                        WeatherLayers.Air|WeatherLayers.Clouds|WeatherLayers.Shadows,WeatherLayers.All})
                    {
                        view.Weather=layers;
                        for(int i=0;i<80;i++) yield return null;
                        var a=view.Atmosphere;
                        a.RecordTimings(true);
                        for(int i=0;i<samples.Length;i++)
                        {
                            FrameTimingManager.CaptureFrameTimings();
                            yield return end;
                            bool measured=FrameTimingManager.GetLatestTimings(1,timing)>0;
                            samples[i]=new Sample{frame=Time.unscaledDeltaTime*1000d,cpu=measured?timing[0].cpuFrameTime:0,
                                gpu=measured?timing[0].gpuFrameTime:0,air=a.Gpu(0),shadows=a.Gpu(1),volume=a.Gpu(2),
                                history=a.Gpu(3),composition=a.Gpu(4),alloc=gc.Valid?gc.LastValue:-1,
                                allocated=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                                graphics=gfx.Valid?gfx.LastValue:-1,rt=a.BufferBytes};
                        }
                        foreach(var p in samples)
                            log.WriteLine(FormattableString.Invariant($"{q},{pose},{(int)layers},{p.frame:F4},{p.cpu:F4},{p.gpu:F4},{p.air:F5},{p.shadows:F5},{p.volume:F5},{p.history:F5},{p.composition:F5},{p.alloc},{p.allocated},{p.graphics},{p.rt}"));
                        log.Flush();
                    }
                }
                view.Clock.Seek(default);
                yield return null;
            }
        }
        const double SiteLongitude=-48;
        IEnumerator Sweep(float seconds,Action<float> motion)
        {
            double begin=Time.realtimeSinceStartupAsDouble;
            while(true)
            {
                float t=Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble-begin)/seconds));
                motion(t*t*(3-2*t));
                if(t>=1) break;
                yield return null;
            }
        }
        IEnumerator Film()
        {
            Face(35);
            yield return new WaitForSecondsRealtime(2);
            File.WriteAllText("Ready.txt","Aurelis");
            yield return new WaitForSecondsRealtime(2);
            yield return Sweep(10,t=>Face(35+141*t));
            view.Clock.Seek(SimulationInstant.FromSeconds(-5998.497880232m));
            yield return null;
            yield return Sweep(21,t=>
            {
                double height=Math.Exp(math.lerp(Math.Log(3200000),Math.Log(240),t));
                float tilt=-86+93*Mathf.SmoothStep(0,1,(t-.15f)*1.25f);
                Fly(height,tilt,SiteLongitude);
            });
            yield return Sweep(4,t=>Fly(240+360*t,7+28*t,SiteLongitude-t*1.6));
            yield return Sweep(7,t=>Fly(600+t*2400,35-27*t,SiteLongitude-1.6-5.4*t));
            yield return Sweep(9,t=>Fly(3000+12000*t,8-36*t,-55+7*t));
            view.Observer(-50,12,1,1);
            yield return null;
            view.GoToEvent(1);
            view.Clock.Jump(-770);
            yield return null;
            view.Clock.SetRate(100);
            yield return new WaitForSecondsRealtime(15);
            view.Clock.SetRate(0);
            view.Clock.Seek(new SimulationInstant(-6900));
            view.Focus("elyria",3.17);
            view.Mounted=true;
            view.FrameWeather(-39,24);
            yield return null;
            view.Clock.SetRate(1000);
            yield return new WaitForSecondsRealtime(12);
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            Face(35);
            view.Weather=0;
            yield return new WaitForSecondsRealtime(2);
            view.Weather=WeatherLayers.Air;
            yield return new WaitForSecondsRealtime(2);
            foreach(var q in new[]{SpaceQuality.Performance,SpaceQuality.High,SpaceQuality.Ultra})
            {
                view.SetSpaceQuality(q);
                view.Weather=WeatherLayers.All;
                yield return new WaitForSecondsRealtime(2);
            }
            File.WriteAllText("Done.txt","Completed");
            yield return new WaitForSecondsRealtime(2);
        }
        IEnumerator Compare(string tag)
        {
            view.Weather=0;
            yield return Shot(tag+"Bare");
            view.Weather=WeatherLayers.Air;
            yield return Shot(tag+"Air");
            view.Weather=WeatherLayers.All&~WeatherLayers.Shadows;
            yield return Shot(tag+"Unshadowed");
            view.Weather=WeatherLayers.All;
            foreach(var q in new[]{SpaceQuality.Performance,SpaceQuality.Ultra,SpaceQuality.High})
            {
                view.SetSpaceQuality(q);
                yield return Shot(tag+q,60);
            }
        }
        IEnumerator Start()
        {
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            view.Clean(true);
            yield return null;
            if(Arg("-oaClimateBench"))
            {
                yield return Benchmark();
                Application.Quit();
                yield break;
            }
            if(Arg("-oaWeatherFilm"))
            {
                Application.targetFrameRate=60;
                yield return Film();
                Application.Quit();
                yield break;
            }
            Face(35);
            yield return Shot("Orbit",140);
            yield return Compare("Orbit");
            view.Clock.Jump(3100);
            yield return Shot("Moved");
            view.Clock.Seek(default);
            yield return Shot("Restored",90);
            Face(35,"vespera");
            yield return Shot("Vespera",130);
            Face(35,"rubis");
            yield return Shot("Rubis",130);
            Face(102);
            yield return Shot("Limb");
            Face(176);
            yield return Shot("Dark");
            view.Observer(-50,12,1,0);
            yield return null;
            view.GoToEvent(2);
            yield return null;
            Fly(85000,-18,SiteLongitude);
            yield return Shot("Edge",80);
            Fly(15000,-21,SiteLongitude);
            yield return Shot("Above");
            Fly(6900,-12,SiteLongitude);
            yield return Shot("Top");
            Fly(2700,4,-55);
            yield return Shot("Middle");
            Fly(700,20,-52);
            yield return Shot("Base");
            Fly(11500,-31,-51);
            yield return Compare("Cloud");
            Fly(250,14,-27);
            yield return Shot("ClearDay");
            view.Observer(-50,12,1,0);
            view.GroundCamera(0,6);
            yield return Shot("Day",190);
            view.Tracking=1;
            view.GoToEvent(1);
            view.Clock.Jump(-490);
            yield return Shot("Low");
            view.Clock.Jump(450);
            yield return Shot("Set");
            view.Clock.Jump(440);
            yield return Shot("After");
            view.Clock.Jump(-21200);
            yield return Shot("Dawn");
            view.Clock.Jump(-10000);
            view.Tracking=0;
            yield return Shot("Night");
            view.Observer(-96.02051,4.96582,1,0);
            yield return null;
            view.GoToEvent(2);
            view.GroundCamera(40,-8);
            yield return Shot("Venets",200);
            view.Weather=WeatherLayers.All&~WeatherLayers.Shadows;
            yield return Shot("VenetsNoShadow",45);
            Application.Quit();
        }
    }
}
#endif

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
        internal Action<AurelisView,Camera> ShotPose;
        partial void ReviewCamera()=>ShotPose?.Invoke(this,lens);
    }

    public sealed partial class EclipseReview : MonoBehaviour
    {
        static bool Arg(string flag)=>Array.IndexOf(Environment.GetCommandLineArgs(),flag)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(IntegrationRequested||Arg("-oaEclipses")||Arg("-oaEclipseFilm")||Arg("-oaEclipseBench"))
                new GameObject("Eclipse review").AddComponent<EclipseReview>();
        }
        AurelisView view;
        readonly WaitForEndOfFrame end=new();
        const double Solar=2914865, Lunar=-1490;
        static readonly double3 Site=PlanetAtlas.Direction(171.2384876,24.0111147);
        string pose;
        double elevation,azimuth,range;
        int target;
        void Set(string part,double t=0,double lat=27,double lon=48,double distance=4.8)
        {
            pose=part; elevation=lat; azimuth=lon; range=distance;
            view.Clock.SetRate(0);
            view.Clock.Seek(SimulationInstant.FromSeconds((decimal)t));
            string id=part switch
            {
                "Ring" or "Close"=>"kronos","Lunar" or "Selena"=>"selena","Phobris" or "Fast"=>"phobris",_=>"elyria"
            };
            target=view.Catalogue.Index(id);
            if(part=="Map") view.Map(ObservatoryMode.System);
            else if(part=="Moons") view.Map(ObservatoryMode.Satellites);
            else if(part=="Small") view.Observer(-77.0661822,5.3493713,0,1);
            else if(part=="Transit") view.Observer(171.2384876,24.0111147,0,1);
            else {view.Focus(id);view.Free();}
        }

        static Vector3 F(double3 x)=>(Vector3)(float3)x;
        void Position(AurelisView v,Camera cam)
        {
            if(v.IsMap) return;
            var frame=v.Snapshot;
            var a=frame[target];
            double3 up=a.Rotation.Axes.c1;
            double3 sun=math.normalize(frame[0].Position-a.Position);
            double3 east=math.normalize(math.cross(up,sun));
            double3 north=math.cross(east,up);
            double3 eye=a.Position,aim=a.Position;
            cam.fieldOfView=46;
            if(pose=="Transit" || pose=="Small")
            {
                cam.fieldOfView=3.4f;
                aim=frame[0].Position;
                eye=v.Eye.Global;
            }
            else if(pose=="Ring" || pose=="Close")
            {
                double d=math.radians(azimuth),h=math.radians(elevation);
                var radial=north*Math.Cos(d)+east*Math.Sin(d);
                eye+=a.Body.Radius*range*(radial*Math.Cos(h)+up*Math.Sin(h));
                if(pose=="Close") aim+=1.81*a.Body.Radius*(radial*.90+math.cross(up,radial)*.435);
                cam.nearClipPlane=500;
            }
            else if(pose=="Lunar" || pose=="Fast")
                eye+=a.Body.Radius*3.35*math.normalize(sun+.13*east);
            else if(pose=="Selena"||pose=="Phobris")
            {
                var parent=frame["elyria"];
                up=a.Body.Orbit.W;
                eye=parent.Position+up*parent.Body.Radius*1.16;
                cam.fieldOfView=(float)math.degrees(2.95*a.Body.Radius/math.distance(eye,aim));
            }
            else
            {
                eye+=a.Body.Radius*3.2*sun;
                if(pose=="Track")
                {
                    aim+=a.Body.Radius*math.mul(a.Rotation.Axes,Site);
                    cam.fieldOfView=29;
                }
            }
            v.Eye.Global=eye;
            cam.transform.rotation=Quaternion.LookRotation(F(aim-eye),F(up));
        }
        IEnumerator Photo(string title,int warm=40)
        {
            for(int i=0;i<warm;i++) yield return null;
            yield return end;
            var im=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(title+".jpg",im.EncodeToJPG(94));
            Destroy(im);
            var s=view.Snapshot;
            var light=new StellarLight(s,view.Eye.Global);
            Debug.Log(FormattableString.Invariant($"OAEclipse {title} {s.Instant} phase={view.Phase(target).Fraction:F6} visible={light.Visibility:F7}"));
        }
        IEnumerator Pictures()
        {
            Set("Ring");yield return Photo("Kronos",120);
            view.SpatialShadows=false;yield return Photo("NoShadow");
            view.SpatialShadows=true;
            Set("Ring",0,72,17,6.6);yield return Photo("Pole");
            Set("Ring",0,4,125,4.7);yield return Photo("Side");
            Set("Ring",0,.45,35,4.9);yield return Photo("Edge");
            Set("Ring",0,17,18,14);yield return Photo("Far");
            Set("Close",0,7,92,2.38);yield return Photo("Ice");
            Set("Ring",0,22,121,5);yield return Photo("Back");
            Set("Ring",50000000,-19,20,5);yield return Photo("South");
            foreach(string name in new[]{"Selena","Phobris"})
                for(int i=0;i<8;i++)
                {
                    Set(name,(name=="Selena"?450000:76500)*i/8.0);
                    yield return Photo(name+i,18);
                }
            Set("Small",76651);yield return Photo("PhobrisTransit",90);
            Set("Transit",Solar-1690);yield return Photo("Before",100);
            Set("Transit",Solar-1030);yield return Photo("Ingress");
            Set("Transit",Solar);yield return Photo("Annular");
            Set("Transit",Solar+1160);yield return Photo("Egress");
            Set("Transit",Solar+1720);yield return Photo("After");
            Set("Shadow",Solar);yield return Photo("Shadow",100);
            view.SpatialShadows=false;yield return Photo("Clear");
            view.SpatialShadows=true;
            Set("Track",Solar);yield return Photo("Cloud");
            view.SpatialShadows=false;yield return Photo("ClearCloud");
            view.SpatialShadows=true;
            Set("Track",Solar-1600);yield return Photo("West");
            Set("Track",Solar+1600);yield return Photo("East");
            foreach(int delta in new[]{-3500,-2400,-1800,0,1800,2400,3500})
            {
                Set("Lunar",Lunar+delta);yield return Photo("Luna"+delta);
            }
            Set("Map");yield return Photo("Map");
        }

        IEnumerator Start()
        {
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clean(true);
            view.ShotPose=Position;
            QualitySettings.vSyncCount=0;
            if(IntegrationRequested) yield return Integration();
            else if(Arg("-oaEclipseBench")) yield return Benchmark();
            else if(Arg("-oaEclipseFilm")) yield return Film();
            else yield return Pictures();
            Application.Quit();
        }
        string caption;
        GUIStyle captionStyle,dataStyle;
        void OnGUI()
        {
            if(caption==null || view==null || Event.current.type!=EventType.Repaint) return;
            captionStyle??=new GUIStyle(GUI.skin.label){fontSize=19,fontStyle=FontStyle.Bold};
            dataStyle??=new GUIStyle(GUI.skin.label){fontSize=15};
            GUI.color=new Color(.018f,.035f,.07f,.88f);
            GUI.DrawTexture(new Rect(24,22,406,72),Texture2D.whiteTexture);
            GUI.color=new Color(.49f,.89f,1);
            GUI.DrawTexture(new Rect(24,22,3,72),Texture2D.whiteTexture);
            GUI.Label(new Rect(39,29,387,31),caption,captionStyle);
            GUI.color=Color.white;
            string detail=pose switch
            {
                "Selena" or "Phobris" => $"Фаза  {view.Phase(target).Fraction:P1}",
                "Transit" or "Small" => $"Видно  {view.Star.Observer.Visibility:P1}",
                "Lunar" or "Fast" => $"Свет в центре  {new StellarLight(view.Snapshot,view.Snapshot[target].Position,target).Visibility:P1}",
                "Ring" or "Close" => $"Над плоскостью  {elevation:F1}°",
                _ => "Полутень Селены"
            };
            GUI.Label(new Rect(39,59,385,29),$"AE {view.Snapshot.Instant.Seconds:N0} c     {detail}",dataStyle);
        }

        IEnumerator Sweep(double duration,Action<double> motion)
        {
            double begin=Time.realtimeSinceStartupAsDouble;
            while(true)
            {
                double t=Math.Min(1,(Time.realtimeSinceStartupAsDouble-begin)/duration);
                motion(t);
                yield return null;
                if(t>=1) break;
            }
        }
        void Date(double t)=>view.Clock.Seek(SimulationInstant.FromSeconds((decimal)t));
        IEnumerator Film()
        {
            Application.targetFrameRate=60;
            Set("Selena");
            caption="01    Селена    /    цикл фаз";
            yield return new WaitForSecondsRealtime(3);
            File.WriteAllText("Ready.txt","Aurelis");
            yield return new WaitForSecondsRealtime(1);
            foreach(string id in new[]{"Selena","Phobris"})
            {
                Set(id);
                caption=id=="Selena"?"01    Селена    /    цикл фаз":"02    Фобрис    /    цикл фаз";
                double synodic=1/(1/view.Catalogue[target].Orbit.Period-1/view.Snapshot["elyria"].Body.Orbit.Period);
                yield return Sweep(10,t=>Date(t*synodic));
            }
            caption="03    Селена    /    затмение";
            Set("Transit",Solar-1850);
            yield return Sweep(12,t=>Date(Solar-1850+3700*t));
            caption="04    Фобрис    /    транзит";
            Set("Small",76420);
            yield return Sweep(6,t=>Date(76420+460*t));
            caption="05    Элирия    /    облака и океан";
            Set("Shadow",Solar-3600);
            yield return Sweep(10,t=>Date(Solar-3600+t*7200));
            caption="06    Селена    /    тень Элирии";
            Set("Lunar",Lunar-3600);
            yield return Sweep(11,t=>Date(Lunar-3600+t*7200));
            caption="07    Кронос    /    ледяные кольца";
            Set("Ring",0,72,16,14);
            yield return Sweep(10,t=>{range=14-9*t;elevation=72-71.55*t;azimuth=16+24*t;});
            yield return new WaitForSecondsRealtime(1);
            caption="08    Кронос    /    взаимные тени";
            yield return Sweep(9,t=>{elevation=.45-24*t;azimuth=40+106*t;});
            caption="09    Кронос    /    внешняя кромка";
            Set("Close",0,10,40,2.38);
            yield return Sweep(7,t=>{azimuth=40+86*t;elevation=10-5*t;});
            caption="10    Фобрис    /    10 000×";
            Set("Fast",30000);
            yield return null;
            view.Clock.SetRate(10000);
            yield return new WaitForSecondsRealtime(10);
            view.Clock.Reverse();
            caption="11    Фобрис    /    −10 000×";
            yield return new WaitForSecondsRealtime(10);
            view.Clock.SetRate(0);
            Date(30000);
            caption="12    Фобрис    /    возврат к дате";
            yield return new WaitForSecondsRealtime(2);
            File.WriteAllText("Done.txt","Completed");
            yield return new WaitForSecondsRealtime(2);
        }
        struct Sample
        {
            public double frame,cpu,gpu,projection;
            public long alloc,allocated,graphics,rt;
        }
        IEnumerator Benchmark()
        {
            using var log=new StreamWriter("Eclipse.csv");
            int switches=0;
            using var gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            using var gfx=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"Gfx Used Memory");
            var timing=new FrameTiming[1];
            var samples=new Sample[240];
            log.WriteLine("pose,rate,shadows,rings,frameMs,cpuMs,gpuMs,projectionMs,gcBytes,usedBytes,gfxBytes,weatherRTBytes");
            foreach(string part in new[]{"Map","Moons","Transit","Shadow","Lunar","Ring","Close","Fast"})
            {
                bool rings=part=="Ring"||part=="Close";
                int[] rates=part=="Fast"?new[]{1,100,10000,1000000,-1000000}:new[]{0};
                foreach(int rate in rates)
                for(int test=rings?0:1;test<=2;test++)
                {
                    if(part=="Moons") view.Focus("elyria");
                    double epoch=part=="Lunar"?Lunar:part=="Transit"||part=="Shadow"?Solar:0;
                    if(part=="Close") Set(part,epoch,7,92,2.38);else Set(part,epoch);
                    view.SpatialShadows=test==2;
                    view.ShowRings=test!=0;
                    view.Clock.SetRate(Math.Abs(rate));
                    if(rate<0) view.Clock.Reverse();
                    for(int i=0;i<110;i++) yield return null;
                    for(int i=0;i<samples.Length;i++)
                    {
                        if(view.Switched) switches++;
                        FrameTimingManager.CaptureFrameTimings();
                        yield return end;
                        bool measured=FrameTimingManager.GetLatestTimings(1,timing)>0;
                        samples[i]=new Sample{frame=Time.unscaledDeltaTime*1000d,cpu=measured?timing[0].cpuFrameTime:0,
                            gpu=measured?timing[0].gpuFrameTime:0,projection=view.ProjectionMs,alloc=gc.Valid?gc.LastValue:-1,
                            allocated=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                            graphics=gfx.Valid?gfx.LastValue:-1,rt=view.Atmosphere?.BufferBytes??0};
                    }
                    foreach(var p in samples)
                        log.WriteLine(FormattableString.Invariant($"{part},{rate},{test==2},{test!=0},{p.frame:F4},{p.cpu:F4},{p.gpu:F4},{p.projection:F5},{p.alloc},{p.allocated},{p.graphics},{p.rt}"));
                    log.Flush();
                    Debug.Log($"OASwitch {part} {rate} {test} {switches}");
                    switches=0;
                }
            }
        }
    }
}
#endif

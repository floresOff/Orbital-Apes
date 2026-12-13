#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using OrbitalApes.Planets;
using OrbitalApes.Celestial;
using Watch=System.Diagnostics.Stopwatch;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace OrbitalApes.Demo
{
    // Activated only by the explicit review flag. Capture is outside timing windows.
    public sealed class AurelisBench : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-oaEmpty")>=0)
            {
                var camera=FindAnyObjectByType<AurelisView>();
                camera.enabled=false;
                camera.elyria.enabled=false;
                Debug.Log("Control: Aurelis controllers disabled before Start");
                new GameObject("Control").AddComponent<AurelisBench>().Invoke(nameof(Finish),6);
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-oaMouseTrace")>=0)
            {
                new GameObject("Mouse trace").AddComponent<AurelisBench>();
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-oaAurelis")<0 && !Seasons) return;
            var host=new GameObject("Aurelis measurement");
            DontDestroyOnLoad(host);
            host.AddComponent<AurelisBench>();
        }

        static readonly bool Seasons=Array.IndexOf(Environment.GetCommandLineArgs(),"-oaSeasons")>=0;

        [Serializable] sealed class Row
        {
            public string mode;
            public int rate, frames, shifts, changes, maxChunks;
            public double cameraUs, markerUs, zoomUs, focusUs, uiUs,pathsUs,highlightUs,selectUs,buildUs,solarUs, fps,p50,p95,p99,max,ephemerisUs,projectionUs,gcBytes,
                unityMiB,managedMiB,chunks,objects,changeMeanMs,changeMaxMs;
        }
        [Serializable] sealed class Report
        {
            public string hardware,revision;
            public double rotationBatchUs,check;
            public int behindDelta,frontDelta;
            public List<Row> runs=new();
            public List<string> shots=new();
            public bool complete;
        }

        readonly Report report=new();
        AurelisView view;
        string folder;
        ProfilerRecorder gc;
        readonly WaitForEndOfFrame end=new();

        void Save() => File.WriteAllText(Path.Combine(folder,"Player.json"),JsonUtility.ToJson(report,true));

        void Finish()=>Application.Quit();

        IEnumerator Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-oaEmpty")>=0) yield break;
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-oaMouseTrace")>=0)
            {
                yield return null;
                view=FindAnyObjectByType<AurelisView>();
                using var output=new StreamWriter("Mouse.tsv");
                output.AutoFlush=true;
                output.WriteLine("real_s\tselected\tfocus\treference\trange_m\tyaw\tpitch\tflying\tpaths\twheel\tpins_xy");
                var camera=view.GetComponent<Camera>();
                double next=0;
                while(view)
                {
                    yield return end;
                    double now=Time.realtimeSinceStartupAsDouble;
                    float wheel=UnityEngine.InputSystem.Mouse.current?.scroll.y.ReadValue()??0;
                    if (now<next && wheel==0) continue;
                    next=now+.06;
                    var c=view.Chart;
                    var angles=c.Attitude.eulerAngles;
                    output.Write(FormattableString.Invariant($"{now:F3}\t{view.SelectedId}\t{view.Catalogue[c.Target].Id}\t{view.Catalogue[c.ReferenceBody].Id}\t{c.Range:F1}\t{angles.y:F2}\t{angles.x:F2}\t{c.Moving}\t{view.ActivePaths}\t{wheel}"));
                    for (int i=0;i<view.Catalogue.Count;i++)
                    {
                        if (!view.FarVisible(i)) continue;
                        var pos=camera.WorldToScreenPoint(camera.transform.position+(Vector3)(Unity.Mathematics.float3)
                            ((view.Snapshot[i].Position-view.Eye.Global)*view.RenderScale));
                        if (pos.z>0 && pos.x>=0 && pos.y>=0 && pos.x<Screen.width && pos.y<Screen.height)
                            output.Write($"\t{view.Catalogue[i].Id}={(int)pos.x},{Screen.height-(int)pos.y}");
                    }
                    output.WriteLine();
                }
                yield break;
            }
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            folder=Path.GetFullPath(Seasons?"Build/CS003Results":"Build/CS002Results");
            Directory.CreateDirectory(folder);
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            report.revision=view.Catalogue.Revision;
            report.hardware=$"{Application.unityVersion} / {SystemInfo.processorType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceVersion} / {SystemInfo.systemMemorySize} MB / {Screen.width} x {Screen.height}";
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            if (Seasons)
            {
                yield return SeasonsRun();
                gc.Dispose();
                report.complete=true;
                Save();
                Application.Quit();
                yield break;
            }
            var home=view.Catalogue.Index("elyria");
            int selena=view.Catalogue.Index("selena");
            yield return Capture("Welcome",140);
            view.Map(ObservatoryMode.System);
            view.Chart.Aim(0,89.99);
            yield return Capture("Top");
            view.Chart.Aim(20,45);
            yield return Capture("System");
            view.Chart.Aim(10,4);
            yield return Capture("Edge");
            view.Map(ObservatoryMode.Inner);
            view.Chart.Aim(25,34);
            yield return Capture("Inner");
            view.Map(ObservatoryMode.Satellites);
            view.Chart.Aim(180,68);
            yield return Capture("LocalTop");
            view.Chart.Aim(0,26);
            yield return Capture("LocalEdge");
            yield return DepthProbe(home);
            view.Map(ObservatoryMode.Satellites);
            view.Chart.Aim(37,40);
            yield return Capture("Local");
            view.SelectBody(selena);
            yield return Capture("Menu");
            view.ShowInfo();
            yield return Capture("SelenaCard");
            view.Clock.Jump(view.Catalogue[selena].Orbit.Period*.5);
            yield return null;
            view.Approach(selena,false,false);
            var toward=view.Snapshot[home].Position-view.Snapshot[selena].Position;
            var look=Quaternion.LookRotation((Vector3)(Unity.Mathematics.float3)toward).eulerAngles;
            view.Chart.Aim(look.y+20,Mathf.DeltaAngle(0,look.x));
            yield return Capture("Selena");
            view.Approach(home,true,false);
            view.Clock.Seek(default);
            view.Chart.Aim(48,22);
            foreach(string id in new[]{"titanor","kronos","rubis"})
            {
                view.Approach(view.Catalogue.Index(id),true,false);
                var sun=view.Snapshot[0].Position-view.Snapshot[id].Position;
                var light=Quaternion.LookRotation(-(Vector3)(Unity.Mathematics.float3)sun).eulerAngles;
                view.Chart.Aim(light.y+38,25);
                yield return Capture(id);
                view.Approach(view.Catalogue.Index(id),false,false);
                yield return Capture(id+"Close");
            }
            view.Approach(home,false,false);
            view.Chart.Aim(51,16);
            yield return Capture("Close",120);
            view.Approach(home,true,false);
            view.Chart.Aim(30,26);
            foreach(string mode in new[]{"Spin","In","OutMoons","OutSystem","rubis","titanor","nox","ZoomWarp","ZoomReverse"})
            {
                view.Approach(home,false,false);
                if (mode=="OutSystem") view.Approach(home,true,false);
                int rate=mode=="ZoomWarp"?1000000:mode=="ZoomReverse"?-1000000:1;
                yield return Measure(mode,rate,mode is "Spin" or "In" or "OutMoons"?500:1800);
            }
            view.Approach(home,true,false);
            view.StartTour();
            for(int i=0;i<11;i++)
            {
                view.Tour(i);
                yield return null;
            }
            view.Tour(11);
            foreach (int rate in new[]{1,100,10000,1000000})
            {
                view.Map(ObservatoryMode.System);
                yield return Measure("System",rate,300);
                view.SelectBody(view.Catalogue.Index("elyria"));
                view.Map(ObservatoryMode.Satellites);
                yield return Measure("Moons",rate,300);
                yield return Measure("Navigate",rate,360);
                view.Focus("elyria");
                yield return Measure("Elyria",rate,300);
                view.Focus("selena");
                yield return Measure("Selena",rate,300);
                yield return Measure("Switch",rate,240);
                view.Map(ObservatoryMode.Inner);
                yield return Measure("Reverse",-rate,300);
            }
            view.Approach(view.Catalogue.Index("elyria"),true,false);
            yield return Measure("Traverse",1000000,4800);
            view.Approach(home,true,false);
            yield return Measure("Route",10000,4200);
            view.Approach(home,true,false);
            yield return Measure("Rotate",0,900);
            yield return Measure("Rotate",1000000,900);
            view.Surface(0,1);
            yield return Measure("Surface",100,500,900);
            view.Focus("elyria");
            for(int k=0;k<6;k++) yield return Measure("Long"+k,1000000,1000,10);
            view.enabled=false;
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Elyria.unity");
            yield return null;
            var rig=FindAnyObjectByType<ElyriaCamera>();
            rig.Visit(PlanetAtlas.Direction(-85,12),2.65*1200000,"Control");
            yield return Measure("PE006",0,300,160,rig.planet);
            gc.Dispose();
            report.complete=true;
            Save();
            Application.Quit();
        }

        IEnumerator SeasonsRun()
        {
            var cat=view.Catalogue;
            var earth=cat[cat.Index("elyria")];
            for(int j=0;j<3;j++)
            {
                view.Focus("elyria");
                view.Clock.Seek(SimulationInstant.FromSeconds((decimal)earth.SpinPeriod*j/3));
                yield return Capture("Rotation"+j,120);
            }
            view.Observer(-96.02051,4.96582,2);
            view.Clock.Seek(default);
            yield return null;
            yield return null;
            var d=view.Day;
            foreach(var pair in new[]{
                ("Dawn",d.Rise.Value.Total-950),("Rise",d.Rise.Value.Total),
                ("Morning",d.Rise.Value.Total+1250),("Noon",d.Noon.Total),
                ("Set",d.Set.Value.Total),("Night",d.Set.Value.Total+1200)})
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(pair.Item2));
                yield return Capture(pair.Item1,240);
            }
            for(int i=0;i<6;i++)
            {
                view.Observer(-96,i<4?49:78);
                view.Clock.Seek(view.SeasonalNoon(i<4?i:i==4?1:3));
                yield return Capture(i<4?"Season"+i:"Polar"+(i-4),420);
            }
            for(int i=1;i<5;i++)
            {
                view.WorldPreview(i);
                view.Clock.Seek(default);
                yield return Capture("World"+i);
            }
            for(int j=0;j<2;j++)
            {
                view.MoonPreview(j);
                for(int k=0;k<2;k++)
                {
                    view.Clock.Seek(new SimulationInstant(k*2700));
                    yield return Capture("Moon"+j+k,180);
                }
            }

            long start=Watch.GetTimestamp();
            double sum=0;
            for(int i=0;i<10000;i++)
            {
                var instant=new SimulationInstant(i*77777L);
                for(int j=0;j<cat.Count;j++) sum+=BodyRotation.At(cat[j],instant).Axes.c0.x;
            }
            report.rotationBatchUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency/10000;
            report.check=sum;
            foreach(int rate in new[]{1,100,10000,1000000,-1000000})
            {
                view.Focus("elyria");
                yield return Measure("Orbit",rate,360,140);
                view.Observer(-96.02051,4.96582,2,0);
                yield return Measure("Surface",rate,360,500);
            }
            yield return Measure("Seek",0,300,60);
            view.Focus("elyria");
            yield return Measure("Switch",10000,360);
            view.Observer(-96.02051,4.96582,2,0);
            yield return Measure("Long0",1000000,2000,600);
            yield return Measure("Long1",1000000,2000,10);
            yield return Measure("Long2",1000000,2000,10);
        }

        // Compare the same physical disk at rest with the rings toggled. Inside
        // Phobris both lines are behind it. Outside the orbit a foreground arc crosses it.
        IEnumerator DepthProbe(int home)
        {
            var layers=view.Chart.Layers;
            var image=new Texture2D(24,24,TextureFormat.RGB24,false);
            var axis=view.Catalogue[view.Catalogue.Index("phobris")].Orbit.P;
            var look=Quaternion.LookRotation(-(Vector3)(Unity.Mathematics.float3)axis).eulerAngles;
            view.Chart.Aim(look.y,Mathf.DeltaAngle(0,look.x));
            for(int j=0;j<2;j++)
            {
                view.Chart.Fly(view.Snapshot,home,view.Catalogue[home].Radius*(j==0?9.5:18),false);
                Color32[] before=null;
                for(int step=0;step<2;step++)
                {
                    view.Chart.Layers=step==0 ? layers & ~ChartLayers.Orbits : layers;
                    for(int i=0;i<8;i++) yield return end;
                    image.ReadPixels(new Rect(Screen.width/2-12,Screen.height/2-12,24,24),0,0);
                    var pixels=image.GetPixels32();
                    if (step==0) { before=pixels; continue; }
                    int difference=0;
                    for(int i=0;i<pixels.Length;i++)
                        difference=Math.Max(difference,Math.Abs(pixels[i].g-before[i].g));
                    if (j==0) report.behindDelta=difference;
                    else report.frontDelta=difference;
                }
                yield return Capture(j==0?"Behind":"Front");
            }
            Destroy(image);
            if (report.behindDelta>3 || report.frontDelta<10)
                Debug.LogError($"Depth probe: behind={report.behindDelta}, front={report.frontDelta}");
        }

        IEnumerator Capture(string label,int warm=25)
        {
            for(int j=0;j<warm;j++) yield return null;
            yield return end;
            if (Seasons && (view.Snapshot==null || view.Mode==ObservatoryMode.Surface &&
                (!view.Near || view.Site.Radius<=0 || !view.Day.Contains(view.Snapshot.Instant))))
            {
                Debug.LogError("Observer did not synchronize on "+label);
                Application.Quit(3);
                yield break;
            }
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            if (!image)
            {
                Debug.LogError("Screen capture requires a visible Player window.");
                Application.Quit(2);
                yield break;
            }
            File.WriteAllBytes(Path.Combine(folder,label+".jpg"),image.EncodeToJPG(94));
            Destroy(image);
            report.shots.Add(label+" "+view.Mode+" "+view.Snapshot.Instant+" "+view.elyria.Scheduler?.Reason+
                (Seasons && view.Mode==ObservatoryMode.Surface ? FormattableString.Invariant(
                    $" sunDeg={Unity.Mathematics.math.degrees(view.Sky.Sun.Altitude):F3} daylightSec={view.Day.Daylight:F3}") : ""));
            Save();
        }

        IEnumerator Measure(string mode,int rate,int n,int warm=100,PlanetSurface control=null)
        {
            bool baseline=control!=null;
            var surface=baseline ? control : view.elyria;
            if (!baseline && (!mode.StartsWith("Long") || mode=="Long0"))
            {
                view.Clock.Seek(default);
                view.Clock.SetRate(rate);
            }
            var row=new Row {mode=mode,rate=rate,frames=n};
            if (mode=="System" || mode=="Moons" || mode=="Reverse") row.buildUs=view.PathBuildUs;
            var ms=new double[n];
            for(int j=0;j<warm;j++) yield return null;
            var origin=surface.GetComponent<Coordinates.UniversePosition>().Origin;
            int shifts=origin.ShiftCount;
            double sum=0;
            for(int i=0;i<n;i++)
            {
                if (mode=="Rotate") view.Chart.Rotate(.4,.1*Math.Cos(i*.021));
                if (mode=="Spin") view.Chart.Rotate(.72,0);
                if (mode=="In" && i%18==0) view.Chart.Wheel(view.Snapshot,1);
                if (mode=="OutMoons" && i%55==0 || mode=="OutSystem" && i%100==0) view.Chart.Wheel(view.Snapshot,-1);
                if (mode is "ZoomWarp" or "ZoomReverse" && i%17==0) view.Chart.Wheel(view.Snapshot,(i/17)%56<28?-1:1);
                if (i==0 && mode is "rubis" or "titanor" or "nox") view.Approach(view.Catalogue.Index(mode));
                if (mode=="Route" && i%1050==0)
                {
                    int k=i/1050;
                    view.Approach(view.Catalogue.Index(k switch {0=>"elyria",1=>"selena",2=>"elyria",_=>"aurelis"}),k>1);
                    row.focusUs+=view.FocusUs;
                }
                if (mode=="Traverse")
                {
                    if (i%200==0)
                    {
                        int k=(i/200)%4;
                        view.Approach(view.Catalogue.Index(k switch {0=>"aurelis",1=>"elyria",2=>"selena",_=>"elyria"}),k==0 || k==3);
                        row.focusUs+=view.FocusUs;
                    }
                    view.Chart.Rotate(.37,.14*Math.Cos(i*.008));
                }
                if (mode=="Navigate")
                {
                    if (i%10==0)
                    {
                        view.SelectBody(view.Catalogue.Index(i%20==0 ? "selena" : "phobris"));
                        view.CentreOnSelected(true);
                        row.selectUs+=view.SelectionUs;
                    }
                    else view.Chart.Pan(new Unity.Mathematics.double2(Math.Sin(i)*.006,Math.Cos(i)*.004));
                    view.Chart.Rotate(.7,.12*Math.Sin(i*.04));
                    view.ScrollMap(i%40<20 ? .96 : 1/.96);
                    row.zoomUs+=view.ZoomUs;
                }
                if (mode=="Seek") view.Clock.Seek(new SimulationInstant((i-150)*7919113L));
                if (mode=="Switch" && i%10==0)
                    view.Focus(((i/10)%3) switch {0=>"elyria",1=>"selena",_=>"titanor"});
                yield return end;
                double dt=Time.unscaledDeltaTime*1000d;
                ms[i]=dt;
                sum+=dt;
                int chunks=surface.Chunks?.Count??0;
                row.chunks+=chunks;
                row.maxChunks=Math.Max(row.maxChunks,chunks);
                row.objects+=chunks+(baseline?0:view.Visible);
                row.gcBytes+=gc.Valid ? gc.LastValue : -1;
                if (baseline) continue;
                row.cameraUs+=view.CameraUs;
                row.markerUs+=view.MarkerUs;
                row.uiUs+=view.UiUs;
                row.pathsUs+=view.PathUs;
                row.highlightUs+=view.HighlightUs;
                row.solarUs+=view.SolarUs;
                row.ephemerisUs+=view.EphemerisMs*1000;
                row.projectionUs+=view.ProjectionMs*1000;
                if (!view.Switched) continue;
                row.changes++;
                row.changeMeanMs+=view.SwitchMs;
                row.changeMaxMs=Math.Max(row.changeMaxMs,view.SwitchMs);
            }
            row.shifts=origin.ShiftCount-shifts;
            row.unityMiB=Profiler.GetTotalAllocatedMemoryLong()/1048576d;
            row.managedMiB=Profiler.GetMonoUsedSizeLong()/1048576d;
            row.changeMeanMs/=Math.Max(1,row.changes);
            row.chunks/=n;
            row.objects/=n;
            row.gcBytes/=n;
            row.selectUs/=Math.Max(1,n/10);
            row.cameraUs/=n;
            row.focusUs/=mode=="Route"?4:Math.Max(1,n/200);
            row.zoomUs/=n;
            row.markerUs/=n;
            row.uiUs/=n;
            row.pathsUs/=n;
            row.highlightUs/=n;
            row.solarUs/=n;
            row.ephemerisUs/=n;
            row.projectionUs/=n;
            row.fps=1000*n/sum;
            Array.Sort(ms);
            double P(double p)=>ms[(int)Math.Ceiling(p*n)-1];
            row.p50=P(.5);row.p95=P(.95);row.p99=P(.99);row.max=ms[n-1];
            report.runs.Add(row);
            Save();
        }
    }
}
#endif

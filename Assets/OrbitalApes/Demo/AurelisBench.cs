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
            public double uiUs,pathsUs,highlightUs,selectUs,buildUs,solarUs, fps,p50,p95,p99,max,ephemerisUs,projectionUs,gcBytes,
                unityMiB,managedMiB,chunks,objects,changeMeanMs,changeMaxMs;
        }
        [Serializable] sealed class Report
        {
            public string hardware,revision;
            public double rotationBatchUs,check;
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

        IEnumerator Start()
        {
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
            yield return Capture("System");
            view.Map(ObservatoryMode.Satellites);
            yield return Capture("Local");
            view.SelectBody(view.Catalogue.Index("selena"));
            yield return Capture("SelenaCard");
            view.Chart.Physical=true;
            view.Units.DistanceMode=DistanceUnit.Au;
            view.Units.Kilograms=true;
            view.Units.RelativeGravity=true;
            view.Units.RelativeRadius=true;
            view.SelectBody(view.Catalogue.Index("selena"));
            view.CentreOnSelected(true);
            view.Chart.Zoom(.24,default);
            yield return Capture("Physical");
            view.Chart.Physical=false;
            view.Units.DistanceMode=DistanceUnit.Auto;
            view.Units.Kilograms=view.Units.RelativeGravity=view.Units.RelativeRadius=false;
            view.SelectBody(view.Catalogue.Index("elyria"));
            view.Map(ObservatoryMode.Inner);
            yield return Capture("Inner");
            view.Focus("elyria");
            yield return Capture("Elyria",160);
            view.Map(ObservatoryMode.Satellites);
            yield return Capture("Moons");
            view.Focus("selena");
            yield return Capture("Selena");
            view.Focus("phobris");
            yield return Capture("Phobris");
            view.Focus("titanor");
            yield return Capture("Titanor");
            view.Focus("kronos");
            view.Map(ObservatoryMode.Satellites);
            yield return Capture("Kronos");
            view.Surface(0,1);
            yield return Capture("Surface",900);
            view.Focus("aurelis");
            yield return Capture("Star");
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
                if (mode=="Navigate")
                {
                    if (i%10==0)
                    {
                        view.SelectBody(view.Catalogue.Index(i%20==0 ? "selena" : "phobris"));
                        view.CentreOnSelected(true);
                        row.selectUs+=view.SelectionUs;
                    }
                    else view.Chart.Pan(new Unity.Mathematics.double2(Math.Sin(i)*6,Math.Cos(i)*4));
                    view.Chart.Zoom(i%40<20 ? .96 : 1/.96,default);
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

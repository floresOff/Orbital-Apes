#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Globalization;
using System.Text;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    // Development capture only. A fixed wall tick drives the same clock, including time warp.
    public sealed partial class ProbeReview:MonoBehaviour
    {
        const int Fps=30;
        static long frame;
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        public static void NextSurfaceFrame()=>frame++;
        public static SimulationClock MakeClock()=>Arg("-oaStrataFilm") || Arg("-oaContactFilm") || Arg("-oaContactShots") || Arg("-oaProbeFilm") || Arg("-oaRailsFilm") || Arg("-oaRailsShots")?
            new SimulationClock(()=>frame,Fps):new SimulationClock();

        AurelisView v;
        readonly WaitForEndOfFrame end=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaContactFilm")&&!Arg("-oaContactShots")&&!Arg("-oaContactBench")&&!Arg("-oaRailsFilm")&&!Arg("-oaRailsShots")&&!Arg("-oaRailsBench")&&!Arg("-oaProbeShots")&&!Arg("-oaProbeFilm")&&!Arg("-oaProbeBench")) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("Flight review").AddComponent<ProbeReview>();
        }
        IEnumerator Start()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            yield return null;
            v=FindAnyObjectByType<AurelisView>();
            v.Clock.SetRate(0);
            v.Clock.Seek(default);
            v.ProbeFilm=true;
            for(int i=0;i<30;i++) yield return null;
            if(Arg("-oaContactBench")) yield return ContactBench();
            else if(Arg("-oaContactFilm") || Arg("-oaContactShots")) yield return ContactMovie();
            else if(Arg("-oaRailsFilm") || Arg("-oaRailsShots")) yield return RailMovie();
            else if(Arg("-oaRailsBench")) yield return RailBench();
            else if(Arg("-oaProbeBench")) yield return Bench();
            else if(Arg("-oaProbeFilm")) yield return Film();
            else
            {
                yield return Shot(Trial.Circle,0,"Scout");
                yield return Shot(Trial.Circle,620);
                yield return Shot(Trial.Race,940);
                yield return Shot(Trial.Ellipse,1120);
                yield return Shot(Trial.Impact,400);
                yield return Shot(Trial.Parabola,960);
                yield return Shot(Trial.Escape,1230);
                yield return Shot(Trial.Field,470);
                yield return Shot(Trial.Selena,6500);
                yield return Shot(Trial.Check,950);
                yield return Shot(Trial.Check,53100,"Multi");
                yield return Shot(Trial.Rotation,500);
                v.ProbeFilm=false;
                yield return Shot(Trial.Ellipse,440,"Lab");
            }
            v.EndTrial();
            yield return null;
            Application.Quit();
        }
        void Capture(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(name+".jpg",image.EncodeToJPG(94));
            Destroy(image);
        }
        IEnumerator Shot(Trial trial,int seconds,string name=null)
        {
            v.Clock.Seek(default);
            yield return null;
            v.RunTrial(trial,0,name=="Multi");
            v.Clock.SetRate(0);
            v.Clock.Seek(default);
            if(name=="Scout") v.WatchProbe();
            while(seconds>0){v.Clock.Jump(Math.Min(seconds,100));seconds-=100;yield return null;}
            for(int i=0;i<(name=="Scout"?135:24);i++) yield return null;
            yield return end;
            Capture(name??trial.ToString());
            v.EndTrial();v.Clock.SetRate(0);
            v.ProbeFilm=name!="Lab";
            yield return null;
        }
        IEnumerator Film()
        {
            yield return Clip(Trial.Circle,11,1,true);
            yield return Clip(Trial.Circle,15,100);
            yield return Clip(Trial.Race,23,100);
            yield return Clip(Trial.Ellipse,23,100);
            yield return Clip(Trial.Field,16,100);
            yield return Clip(Trial.Selena,24,1000);
            yield return Clip(Trial.Check,10,100);
            yield return Clip(Trial.Check,14,1000,true);
        }
        IEnumerator Clip(Trial trial,int seconds,int rate,bool special=false)
        {
            bool reuse=trial==Trial.Circle&&!special;
            if(reuse) v.CentreTrial();
            else
            {
                if(v.LabOpen) v.EndTrial();
                v.ProbeFilm=true;
                v.Clock.SetRate(0);
                v.Clock.Seek(default);
                yield return null;
                v.RunTrial(trial,0,special);
                if(trial==Trial.Circle) v.WatchProbe();
                if(trial==Trial.Selena)
                {
                    v.Chart.Aim(0,78);
                    v.Chart.Fly(v.Snapshot,v.Catalogue.Index("elyria"),115e6,false);
                    v.DisplayRelativeTo("elyria");
                }
            }
            v.Clock.SetRate(rate);
            for(int j=0;j<(v.CloseProbe?140:15);j++) yield return null;
            var initial=v.Chart.Attitude.eulerAngles;
            var initialHeading=initial.y;
            var initialTilt=Mathf.DeltaAngle(0,initial.x);
            for(int i=0;i<seconds*Fps;i++)
            {
                float t=i/(float)Fps;
                if(v.CloseProbe) {v.Dolly=.96f+1.35f*Mathf.SmoothStep(0,1,t/seconds);v.ArcTilt=.25f-.55f*t/seconds;}
                if(trial==Trial.Race) v.Clock.SetRate(t<6?50:100);
                if(trial==Trial.Ellipse) v.Clock.SetRate(t>=7&&t<10.1f?1000:100);
                if(trial==Trial.Field) v.Chart.Aim(initialHeading+t*1.6f,initialTilt);
                if(trial==Trial.Selena && i==6*Fps){v.CentreTrial();v.DisplayRelativeTo("selena");}
                if(trial==Trial.Check && special && i==0)
                {
                    // Start at +39 ks, reached with the same numerical steps.
                    for(int j=0;j<390;j++){v.Clock.Jump(100);yield return null;}
                }
                yield return null;
                yield return end;
                Capture("f"+frame.ToString("D5"));
                frame++;
            }
        }

        IEnumerator Bench()
        {
            var output=new StringBuilder("trial,count,setup_ms,frame_ms,integrate_us,project_us,hud_us,gc_B,allocated_B\n");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            foreach(var trial in new[]{Trial.Circle,Trial.Race,Trial.Field,Trial.Selena,Trial.Check,Trial.Custom})
            {
                v.RunTrial(trial,3109);
                if(trial==Trial.Custom){v.WatchProbe();v.Clock.SetRate(1);}
                for(int j=0;j<120;j++) yield return null;
                var rows=new (float dt,double integrate,double project,double hud,long gc,long allocated)[300];
                for(int j=0;j<rows.Length;j++)
                {
                    yield return end;
                    rows[j]=(Time.unscaledDeltaTime*1000,v.IntegrationUs,v.ProbeProjectionUs,v.ProbeHudUs,
                        gc.Valid?gc.LastValue:-1,Profiler.GetTotalAllocatedMemoryLong());
                }
                foreach(var r in rows) output.AppendLine($"{trial},{v.ProbeCount},{v.ForecastMs},{r.dt},{r.integrate},{r.project},{r.hud},{r.gc},{r.allocated}");
            }
            File.WriteAllText("frames.csv",output.ToString());
            var data=new StringBuilder("field,n,repeat,gravity_ns_per_probe,rk4_ns_per_probe,batch_us,allocated_B,checksum\n");
            foreach(bool multi in new[]{false,true})
            foreach(int n in new[]{1,10,100})
            for(int rep=-1;rep<5;rep++)
            {
                var s=v.Snapshot;
                int id=v.Catalogue.Index("elyria");
                var f=new GravityField(multi?-1:id);
                var b=s[id];
                var x=new Cartesian[n];
                for(int i=0;i<n;i++) x[i]=new Cartesian(new double3(1400000+i*10,0,0),new double3(0,3109,0));
                var m=CelestialEphemeris.EvaluateAll(s.System,SimulationInstant.FromSeconds(s.Instant.Total+.25m));
                var e=CelestialEphemeris.EvaluateAll(s.System,SimulationInstant.FromSeconds(s.Instant.Total+.5m));
                int loops=20000/n;
                double sum=0;
                long bytes=GC.GetAllocatedBytesForCurrentThread();
                long start=Watch.GetTimestamp();
                for(int j=0;j<loops;j++) for(int i=0;i<n;i++)
                    sum+=f.MetresPerSecondSquared(s,b.Position+x[i].Position).x;
                long mid=Watch.GetTimestamp();
                for(int j=0;j<loops;j++) for(int i=0;i<n;i++)
                {
                    var r=OrbitStep.RK4(multi?x[i].ToUniverse(b.Inertial):x[i],.5,f,b.Body,s,m,e);
                    sum+=r.Velocity.x;
                }
                long stop=Watch.GetTimestamp();
                bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
                double scale=1e9/Watch.Frequency/loops;
                if(rep>=0) data.AppendLine($"{multi},{n},{rep},{(mid-start)*scale/n},{(stop-mid)*scale/n},{(stop-mid)*scale/1000},{bytes},{sum}");
                yield return null;
            }
            File.WriteAllText("kernel.csv",data.ToString());
        }
    }
}
#endif

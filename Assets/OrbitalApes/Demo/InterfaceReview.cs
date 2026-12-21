#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Unity.Mathematics;
using OrbitalApes.Celestial;
namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ReviewInterface()
        {
            bool Flag(string key)=>Array.IndexOf(Environment.GetCommandLineArgs(),key)>=0;
            if(!Flag("-oaUiShots") && !Flag("-oaUiFilm") && !Flag("-oaUiBench")) return;
            Application.logMessageReceived+=(a,b,t)=>{if(t==LogType.Exception || t==LogType.Error) Application.Quit(2);};
            var view=FindAnyObjectByType<AurelisView>();
            view.StartCoroutine(view.ReviewPages(Flag("-oaUiFilm"),Flag("-oaUiBench")));
        }

        IEnumerator ReviewPages(bool film,bool bench)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            yield return null;
            const int fps=15;
            if(film) Time.captureFramerate=fps;
            var end=new WaitForEndOfFrame();
            int number=0;

            using var file=new StreamWriter("review.csv"){AutoFlush=true};
            file.WriteLine("page,frame,width,height,ms,retained_us,imgui_us,rebuild_us,gc_B,total_B,draws,builds");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            IEnumerator VisitPage(string name,int seconds,Action<int> before=null)
            {
                int warm=film?1:bench?100:75;
                for(int n=0;n<warm;n++) yield return null;
                int count=film?seconds*fps:bench?200:before!=null?95:1;
                for(int i=0;i<count;i++)
                {
                    before?.Invoke(i);
                    yield return null;
                    yield return end;
                    if(!bench && (film || i==count-1))
                    {
                        var tex=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes((film?number.ToString("D5"):name)+".jpg",tex.EncodeToJPG(film?86:94));
                        Destroy(tex);
                    }
                    if(!bench || i==0 || i==count-1)
                        file.WriteLine($"{name},{number},{Screen.width},{Screen.height},{Time.unscaledDeltaTime*1000},{RetainedUs},{UiUs},{LayoutUs},{gc.LastValue},{Profiler.GetTotalAllocatedMemoryLong()},{draws.LastValue},{PageBuilds}");
                    if(bench)
                    {
                        frameStats[i]=new FrameStat{ms=Time.unscaledDeltaTime*1000,us=RetainedUs,imgui=UiUs,build=LayoutUs,
                            allocation=gc.LastValue,total=Profiler.GetTotalAllocatedMemoryLong(),draw=draws.LastValue};
                    }
                    number++;
                }
                if(bench)
                {
                    for(int i=0;i<count;i++)
                    {
                        var f=frameStats[i];
                        file.WriteLine($"{name}-sample,{i},{Screen.width},{Screen.height},{f.ms},{f.us},{f.imgui},{f.build},{f.allocation},{f.total},{f.draw},{PageBuilds}");
                    }
                }
            }

            Clock.SetRate(0);
            Clock.Seek(default);
            MainMenu();resumeSession=false;
            yield return VisitPage("Home",9);
            OpenWindow(Window.Programs);
            yield return VisitPage("Program",5);
            StartProgram();
            Approach(0,true,false);
            Clock.SetRate(10000);
            yield return VisitPage("System",10);
            Toggle(Popup.Objects);
            yield return VisitPage("Tree",8);
            SelectBody(earth);ShowInfo();
            yield return VisitPage("Card",6);
            Approach(earth,true,film);ShowInfo();
            yield return VisitPage("Moons",9);
            Approach(earth,false,film);ShowInfo();
            Clock.SetRate(1);
            yield return VisitPage("Elyria",10,film?i=>Chart.Rotate(.09f,0):null);
            Toggle(Popup.Options);
            yield return VisitPage("Layers",6);
            ClosePopups();
            int kronos=Catalogue.Index("kronos");
            var sun=new StellarLight(Snapshot,Snapshot[kronos].Position,kronos);
            var toward=-sun.Direction;
            Chart.Aim(math.degrees(math.atan2(toward.x,toward.z))+18,-math.degrees(math.asin(toward.y))-11);
            Approach(kronos,false,film);ShowInfo();
            yield return VisitPage("Kronos",9);
            ClosePopups();
            Chart.Aim(57,18);
            OpenWindow(Window.Launcher);
            yield return VisitPage("Navigation",6);
            PlayWorld();Explore();
            yield return VisitPage("Explorer",9);
            Map(ObservatoryMode.Satellites);
            Clock.SetRate(0);Clock.Seek(default);
            yield return null;
            RunTrial(Trial.Circle);
            yield return VisitPage("OrbitLab",9);
            EndTrial();RunLanding(LandingTest.Drop);
            yield return VisitPage("Contacts",9);
            EndTrial();RunAir(AirTrial.Wind);
            yield return VisitPage("Air",9);
            EndTrial();
            Clock.SetRate(0);Clock.Seek(default);
            yield return null;
            RunLaunch();
            Dolly=1.5f;
            yield return VisitPage("Launch",9);
            if(bench)
            {
                legacyFlight=true;uiDirty=true;
                yield return VisitPage("Legacy",5);
                legacyFlight=false;uiDirty=true;
            }
            AutoLaunch();Clock.SetRate(0);Clock.Seek(default);
            ReplayRate="1×";
            Dolly=1.65f;
            yield return VisitPage("Ascent",20,i=>Clock.Seek(SimulationInstant.FromSeconds((i+1)/(decimal)fps)));
            ReplayRate=null;
            CentreTrial();
            yield return VisitPage("Track",7);
            WatchProbe();
            yield return VisitPage("Telemetry",6);
            EndTrial();
            MainMenu();SettingsMenu();
            yield return VisitPage("Graphics",6);
            settingsTab=1;uiDirty=true;
            yield return VisitPage("Controls",6);
            settingsTab=2;uiDirty=true;
            yield return VisitPage("Interface",6);
            if(bench)
                yield return VisitPage("Transitions",1,i=>{if(i%15==0){settingsTab=(settingsTab+1)%3;uiDirty=true;}});
            if(!bench)
            {
                int width=Screen.width,height=Screen.height;
                foreach(int w in film?new[]{1600,1280}:new[]{1280,1920,1440,1680})
                {
                    Screen.SetResolution(w,w==1440?900:w==1680?720:w*9/16,false);
                    for(int j=0;j<20;j++) yield return null;
                    settingsTab=0;uiDirty=true;
                    yield return VisitPage("Size"+w,4);
                }
                Screen.SetResolution(width,height,false);
            }
            Back();
            yield return VisitPage("Return",8);
            if(!film && !bench)
            {
                foreach(int w in new[]{2560,3840})
                {
                    var go=new GameObject("Offscreen UI test",typeof(Camera));
                    var camera=go.GetComponent<Camera>();
                    camera.clearFlags=CameraClearFlags.SolidColor;
                    camera.cullingMask=1<<5;
                    var buffer=new RenderTexture(w,w*9/16,24);
                    camera.targetTexture=buffer;
                    ui.Root.renderMode=RenderMode.ScreenSpaceCamera;
                    ui.Root.worldCamera=camera;
                    ui.Root.scaleFactor=w/1920f;
                    yield return null;
                    yield return end;
                    var prev=RenderTexture.active;
                    RenderTexture.active=buffer;
                    var picture=new Texture2D(w,w*9/16,TextureFormat.RGB24,false);
                    picture.ReadPixels(new Rect(0,0,w,w*9/16),0,0);
                    picture.Apply();
                    File.WriteAllBytes("Canvas"+w+".jpg",picture.EncodeToJPG(90));
                    Debug.Log("Canvas "+ui.Root.pixelRect+" at "+ui.Root.scaleFactor);
                    RenderTexture.active=prev;
                    ui.Root.renderMode=RenderMode.ScreenSpaceOverlay;
                    camera.targetTexture=null;
                    buffer.Release();
                    Destroy(picture);Destroy(buffer);Destroy(go);
                }
            }
            Debug.Log("OA-UI complete "+number);
            Application.Quit();
        }
        struct FrameStat {public double ms,us,imgui,build;public long allocation,total,draw;}
        readonly FrameStat[] frameStats=new FrameStat[200];
    }
}
#endif

#if OA_LAPTOP_PREVIEW && !UNITY_EDITOR
namespace OrbitalApes.Demo
{
    using System.Collections;
    using System.IO;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed partial class AurelisView
    {
        // Explicit Windows smoke run. Normal launches do not start a tour or write captures.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckCrewBuild()
        {
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-checkCrewBuild")<0)return;
            Application.runInBackground=true;
            Application.targetFrameRate=10;
            QualitySettings.vSyncCount=0;
            Application.logMessageReceived+=(message,stack,kind)=>{
                if(kind is LogType.Exception or LogType.Error or LogType.Assert)Application.Quit(2);
            };
            var view=FindAnyObjectByType<AurelisView>();
            if(!view){Debug.LogError("Aurelis scene not loaded");return;}
            view.StartCoroutine(view.CheckCrewRoute());
        }

        IEnumerator CheckCrewRoute()
        {
            void Press(string title)
            {
                foreach(var button in FindObjectsByType<Button>())
                    if(button.name==title && button.IsInteractable()){button.onClick.Invoke();return;}
                throw new System.InvalidOperationException("Unavailable control: "+title);
            }
            IEnumerator Shot(string name)
            {
                for(int n=0;n<5;n++)yield return null;
                yield return new WaitForEndOfFrame();
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.consoleLogPath),"Player"+name+".jpg");
                    File.WriteAllBytes(path,image.EncodeToJPG(94));
                }
                finally{Destroy(image);}
                Debug.Log($"OA-CR-003 {name} {Screen.width}x{Screen.height} cap={Application.targetFrameRate} quiet={QuietRendering} outside={Outside}");
            }

            yield return new WaitForSecondsRealtime(4);
            if(!AtMenu)throw new System.InvalidOperationException("Expected home screen");
            yield return Shot("Menu");
            Press("Космодром «Венец»");
            Clock.SetRate(0);
            yield return null;yield return null;
            SelectFacility(0);EnterFacility();CompleteTransition();
            yield return null;yield return null;
            Press("Образцы и сохранения");yield return null;yield return null;
            Press("Вектор");yield return null;yield return null;
            if(!RollOut())throw new System.InvalidOperationException("Rollout: "+BuildIssue);
            Clock.SetRate(0);
            yield return Shot("Pad");
            Press("Выйти из кабины");
            Clock.SetRate(1);
            for(int i=0;i<240 && Outside && !Excursion.CanWalk;i++)yield return null;
            if(!Outside || !Excursion.CanWalk)throw new System.InvalidOperationException("Could not descend");
            yield return Shot("Walk");
            Press("В кабину");
            for(int i=0;i<240 && Outside;i++)yield return null;
            if(Outside || HatchOpen || !LaunchLab)throw new System.InvalidOperationException("Could not board");
            yield return Shot("Return");
            Debug.Log("OA-CR-003 Windows check passed");
            Application.Quit();
        }
    }
}
#endif

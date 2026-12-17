#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.Profiling;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void PortShot(bool clean,float turn=0)
        {
            hide=clean;
            if(InRoom) insideYaw=turn;
        }
        internal Vector2 Roof(int id)=>lens.WorldToScreenPoint(Center.Root.TransformPoint(
            Venets.Sites[id].At+V.up*Venets.Sites[id].Span.y*.52f));
        internal void Capsule(){PortState.capsule=true;LoadRoom(Place.Hangar);}
    }

    public sealed partial class VenetsReview : MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaPort") && !Venets.RoadDebug) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("Venets driver").AddComponent<VenetsReview>();
        }
        AurelisView view;
        decimal start,ignition;
        readonly WaitForEndOfFrame end=new();
        IEnumerator Start()
        {
            if(!Arg("-oaPort")) yield break;
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            QualitySettings.vSyncCount=0;Application.runInBackground=true;
            view=FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);view.Clock.Seek(default);
            for(int i=0;i<15;i++) yield return null;
            var tier=Arg("-ultra")?SpaceQuality.Ultra:Arg("-performance")?SpaceQuality.Performance:SpaceQuality.High;
            view.SetSpaceQuality(tier);
            view.SetGroundQuality(tier);
            Debug.Log($"Port profile {tier}, DXR device capability {SystemInfo.supportsRayTracing}, HDR {Camera.main && Camera.main.allowHDR}");
            if(Arg("-movie") || Arg("-cycle")) yield return Film(Arg("-cycle"));
            else
            {
                view.OpenCenter();view.Clock.SetRate(0);
                yield return null;yield return end;
                start=view.Snapshot.Instant.Total;
                Debug.Log($"Port load {view.CenterBuildMs} ms at {start} trees {view.Center.Plants}");
                if(Arg("-science"))yield return ResearchDemo();
                else if(Arg("-vehicle"))yield return VehicleReview();
                else if(Arg("-layout"))Debug.Log($"Venets layout {view.Center.LayoutSignature()}");
                else if(Arg("-living"))yield return CrownStudy();
                else if(Arg("-lighting"))yield return LightingReview();
                else if(Arg("-eco")) yield return EnvironmentReview();
                else if(Arg("-fly"))
                {
                    Time.captureFramerate=24;
                    view.PortShot(true);yield return Wait(130);
                    for(int i=0;i<1152;i++)
                    {
                        float t=i/1152f;
                        view.PortOrbit(t*360,14+23*Mathf.Sin(t*Mathf.PI),391+107*Mathf.Sin(t*6.28f),
                            new V(8+74*Mathf.Sin(Mathf.PI*t),0,74*Mathf.Sin(Mathf.PI*t)));
                        yield return null;yield return end;
                        Shot(i.ToString("D5"));
                    }
                }
                else if(Arg("-bench")) yield return Bench();
                else yield return Shots();
            }
            Debug.Log("Venets complete");
            Application.Quit();
        }
        static void Shot(string key)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(key+".jpg",tex.EncodeToJPG(91));
            Destroy(tex);
        }
        IEnumerator Wait(int frames=40)
        {
            for(int i=0;i<frames;i++) yield return null;
            yield return end;
        }
        static V Ground(float x,float z,float y)=>new(x,(float)OrbitalApes.Planets.VenetsRelief.Local(x,z)+y,z);
        void Survey(V eye,V aim,float fov)
        {
            view.surveyEye=eye;view.surveyAim=aim;view.surveyAngle=fov;
        }
        static readonly bool profiles=Venets.RoadDebug;
        void OnGUI()
        {
            if(!profiles) return;
            GUI.Box(new Rect(8,8,563,362),"VENETS    /    DESIGN CHECK      •      HAUL  10 × 18 m");
            GUI.Label(new Rect(25,34,530,20),"Section                                Width            Min R           Grade           Crossfall");
            int y=54;
            foreach(var r in VenetsPlan.Roads){
                GUI.Label(new Rect(25,y,152,20),r.Name);
                GUI.Label(new Rect(181,y,74,20),r.Width+" m");
                GUI.Label(new Rect(265,y,89,20),r.MinRadius>100000?"—":r.MinRadius.ToString("F1")+" m");
                GUI.Label(new Rect(365,y,90,20),r.Grade.ToString("P2"));
                GUI.Label(new Rect(465,y,90,20),r.Crossfall.ToString("P2"));y+=20;
            }
        }
        IEnumerator EnvironmentReview()
        {
            Time.captureFramerate=30;
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            using(var roadLog=new StreamWriter("Roads.csv")){
                roadLog.WriteLine("link,type,length_m,width_m,min_R_m,max_grade,crossfall,minDeckGap_m");
                foreach(var r in VenetsPlan.Roads){
                    float gap=float.PositiveInfinity;
                    if(r.Use==VenetsPlan.Type.Haul)
                        foreach(var n in r.Nodes)
                            gap=Mathf.Min(gap,n.y+27.36f-(float)VenetsRelief.Bed(n.x,n.z));
                    roadLog.WriteLine($"{r.Name},{r.Use},{r.Length},{r.Width},{r.MinRadius},{r.Grade},{r.Crossfall},{gap}");
                }
            }
            yield return Wait(330);Shot("Center");
            view.PortShot(true);yield return Wait(6);Shot("Clean");
            IEnumerator At(string name,V eye,V aim,float fov,int settle=100){
                Survey(eye,aim,fov);yield return Wait(settle);Shot(name);
            }
            yield return At("Plan",new V(6,757,56),new V(6,0,57),53);
            yield return At("Approach",Ground(25,-119,37),new V(-7,1,-17),50);
            yield return At("Street",Ground(46,-52,2.4f),new V(-61,5,-51),61,180);
            yield return At("Causeway",Ground(89,88,72),new V(255,1,285),53);
            yield return At("Forest",Ground(-238,-26,31),Ground(-291,74,6),59);
            yield return At("Trail",Ground(-215,-64,2),Ground(-232,-64,4),65,160);
            yield return At("Trunks",Ground(-209,-38,3),Ground(-229,-11,6),55);
            yield return At("Leaves",Ground(-204,-36,10),Ground(-232,-39,14),46);
            yield return At("Under",Ground(-214,-64,2),Ground(-211,-54,5),58);
            yield return At("Leaf",Ground(-215,-64,2),Ground(-212,-66,3),48);
            yield return At("Fern",Ground(-201,-28,1.3f),Ground(-215,-34,1),54);
            yield return At("Truck",new V(-1,13,28),new V(0,0,85),57);
            yield return At("Light",Ground(-214,-64,3.8f),Ground(-228,-67,1),72);
            foreach(string stage in new[]{"Off","Basic","Improved","Final"}){
                view.Center.Lighting=Array.IndexOf(new[]{"Off","Basic","Improved","Final"},stage);
                yield return Wait(7);Shot(stage);
            }
            foreach(var pair in new[]{("Morning",-19800),("Noon",-11508),("Evening",-4050)}){
                view.Clock.Seek(SimulationInstant.FromSeconds(pair.Item2));
                yield return Wait(60);Shot(pair.Item1);
            }
            var baseEye=Ground(-215,-64,2);
            yield return At("Backlit",baseEye,baseEye+view.Center.StarLocal*70,57);
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            yield return At("Edge",Ground(-197,-61,2.1f),Ground(-214,-62,2.7f),56);
            yield return At("Fronds",Ground(-212,-61,5),Ground(-211,-54,16),37);
            yield return At("Palm",Ground(-209,-38,3),Ground(-200,-37,13),63);
            yield return At("Roadside",Ground(-187,-49,2.1f),Ground(-229,-36,3),56);
            Debug.Log("Vegetation "+view.Center.Plants+" margin "+view.Center.MinClearance);
            for(int i=0;i<12;i++)Debug.Log(((Flora)i)+" "+view.Center.Population(i));
        }
        IEnumerator Shots()
        {
            Time.captureFramerate=30;
            yield return Wait(305);Shot("Center");
            view.PortShot(true);yield return Wait(6);Shot("Coast");
            view.Center.ShadowsOn=false;yield return Wait(3);Shot("Unshadowed");
            view.Center.ShadowsOn=true;view.PortOrbit(34,24,128,new V(55,0,-68));yield return Wait();Shot("Road");
            view.PortOrbit(-11,13,152,new V(-172,2,102));yield return Wait();Shot("Forest");
            view.PortOrbit(-22,19,87,new V(0,33,0));yield return Wait();Shot("Metal");
            view.PortOrbit(21,19,214,new V(221,0,203));yield return Wait();Shot("Viaduct");
            view.Overview();view.Clock.Seek(SimulationInstant.FromSeconds(start+14050));yield return Wait();Shot("Evening");
            view.Clock.Seek(SimulationInstant.FromSeconds(start));
            view.PortShot(false);view.PortOrbit(0,89.9f,950,new V(0,0,60));
            yield return Wait();Shot("Plan");
            for(int i=0;i<7;i++)
            {
                view.SelectFacility(i);yield return Wait();Shot("Building"+i);
                if(i>4) continue;
                view.EnterFacility();yield return Wait(29);Shot("Room"+i);
                if(i==3){view.Capsule();yield return Wait(10);Shot("Capsule");}
            }
            view.Overview();view.Clock.Seek(SimulationInstant.FromSeconds(start+20000));
            yield return Wait(60);Shot("Night");
            view.Clock.Seek(SimulationInstant.FromSeconds(start));
            view.SelectFacility(5);yield return Wait(43);
            view.PortLaunch();yield return Wait(65);Shot("Launch");
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=180;i++){
                view.Clock.Seek(SimulationInstant.FromSeconds(start+i*.04m));
                yield return null;
            }
            yield return end;Shot("Flight");
            Debug.Log($"Liftoff {view.ContactFlight.Clearance} m");
        }
        IEnumerator Bench()
        {
            using var log=new StreamWriter("Frames.csv");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var draws=new DrawMetrics();
            draws.Start();
            var timing=new FrameTiming[1];
            log.WriteLine("phase,frame,ms,cpu_ms,gpu_ms,draws,gc_bytes,allocated_bytes,center_ms,room_ms,ui_us");
            for(int j=0;j<12;j++)
            {
                if(j>=2 && j<=6){view.SelectFacility(j-2);view.EnterFacility();}
                if(j==7){view.Overview();view.Clock.Seek(SimulationInstant.FromSeconds(start+21000));}
                if(j>=8)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(start));
                    view.Center.PlantsOn=j!=9;
                    view.Center.ShadowsOn=j!=10;
                    view.Center.MapsOn=j!=11;
                }
                for(int i=0;i<285;i++)
                {
                    if(j==1) view.PortOrbit(i*.74f,34,441,new V(0,14,30));
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;yield return end;
                    FrameTimingManager.GetLatestTimings(1,timing);
                    var t=timing[0];
                    log.WriteLine($"{j},{i},{Time.unscaledDeltaTime*1000},{t.cpuFrameTime},{t.gpuFrameTime},{draws.Count},{gc.LastValue},{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()},{view.CenterBuildMs},{view.InteriorBuildMs},{view.RetainedUs}");
                }
            }
        }
        const int Fps=15;
        void Point(Vector2 pt,bool down=false)
        {
            InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=pt,buttons=(ushort)(down?1:0)});
        }
        Vector2 Button(string title)
        {
            foreach(var b in FindObjectsByType<UnityEngine.UI.Button>())
            {
                if(b.name!=title || !b.interactable) continue;
                var r=(RectTransform)b.transform;
                return r.TransformPoint(r.rect.center);
            }
            throw new Exception("Unavailable control "+title);
        }
        IEnumerator Film(bool cycle)
        {
            Time.captureFramerate=Fps;
            view.MainMenu();
            yield return Wait(14);
            var cursor=new GameObject("Input trace",typeof(RectTransform)).AddComponent<Canvas>();
            cursor.renderMode=RenderMode.ScreenSpaceOverlay;cursor.sortingOrder=100;
            var trace=new GameObject("Mouse point",typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
            trace.transform.SetParent(cursor.transform,false);
            trace.sprite=OaKit.Shared.Art("Icons/Common/LocateFixed");trace.raycastTarget=false;
            trace.rectTransform.sizeDelta=new Vector2(26,26);
            var synth=new FlightSynth();
            var block=new float[48000*2/Fps];
            var bytes=new byte[block.Length*4];
            using var audio=File.Create("mix.f32");
            using var log=new StreamWriter("tour.csv");
            log.WriteLine("index,mode,hover,selection,gate,time,clearance");
            Vector2 pt=default;
            int lift=cycle?27:221;
            for(int frame=0;frame<Fps*(cycle?42:336);frame++)
            {
                bool survey=!cycle && frame>=31*Fps && frame<121*Fps;
                int i=cycle || frame<31*Fps?frame:survey?30*Fps:frame-90*Fps;
                float t=(float)i/Fps;
                bool At(int index)=>i==index*Fps;
                void Click(int sec,string name)
                {
                    if(At(sec)){pt=Button(name);Point(pt);}
                    if(i==sec*Fps+3) Point(pt,true);
                    if(i==sec*Fps+5) Point(pt);
                    if(i==sec*Fps+9) Point(new Vector2(10,10));
                }
                Click(2,"Космодром «Венец»");
                if(At(3)){view.Clock.SetRate(0);start=view.Snapshot.Instant.Total;}
                int pick=cycle?5:38;
                if(!cycle && t>=4 && t<36){
                    view.PortShot(t<32);
                    float u=(t-4)/32;
                    view.PortOrbit(-46*Mathf.Sin(2*Mathf.PI*u),14+31*Mathf.Sin(Mathf.PI*u),
                        391+180*Mathf.Sin(Mathf.PI*u),new V(8,0,0));
                }
                if(!cycle && t>=14 && t<29)
                {
                    float f=Mathf.Sin((t-14)*Mathf.PI/15);
                    view.PortOrbit(-28+1.6f*(t-14),23,430-315*f,new V(184-137*f,6,170-226*f));
                }
                if(i>3*Fps && t<(cycle?23:171)) view.Clock.Seek(SimulationInstant.FromSeconds(start+(i-3*Fps)/(decimal)Fps));
                if(survey)
                {
                    float sec=(float)frame/Fps-31;
                    view.PortShot(true);
                    if(sec<9)
                        Survey(Ground(-238,-26+sec*3.1f,38-sec),Ground(-291,74,6),59);
                    else if(sec<18)
                        Survey(Ground(-215-(sec-9)*.54f,-64,2),Ground(-232,-64,2+(sec-9)*1.41f),65);
                    else if(sec<27){
                        view.Clock.Seek(SimulationInstant.FromSeconds(-21100m+(decimal)(sec-18)*842));
                        Survey(Ground(-209,-38,3),Ground(-229,-11-(sec-18)*3.1f,6+(sec-18)*1.4f),55);
                    }
                    else if(sec<36)
                        Survey(Ground(46-(sec-27)*5,-52,3+(sec-27)*1.5f),new V(-26,12,-32),61);
                    else if(sec<45)
                        Survey(Ground(89+(sec-36)*18,88+(sec-36)*9,72-(sec-36)*4),new V(316,3,331),52);
                    else if(sec<55)
                        Survey(Ground(-98,-26+(sec-45)*3,15),new V(-129,13,12),48);
                    else if(sec<66)
                        Survey(Ground(210+(sec-55)*5,220,53),new V(20,-16,414),54);
                    else if(sec<75){
                        view.Center.Cinema.Wetness=.91f;
                        Survey(Ground(48-(sec-66)*5,-52,1.9f),Ground(-52,-52,2),58);
                    }
                    else if(sec<83){
                        view.Center.Cinema.Wetness=.24f;
                        view.Clock.Seek(SimulationInstant.FromSeconds(-19800m+(decimal)(sec-75)*762));
                        Survey(Ground(-214,-64,3.8f),Ground(-228,-67,1),72);
                    }
                    else{
                        view.Clock.Seek(SimulationInstant.FromSeconds(-21100m+(decimal)(sec-83)*720));
                        view.surveyAngle=0;view.Overview();view.PortShot(true);
                    }
                }
                else view.surveyAngle=0;
                if(At(pick-1)){pt=view.Roof(0);Point(pt);}
                if(At(pick)) Point(pt,true);
                if(i==pick*Fps+2) Point(pt);
                if(At(pick+1) && view.PortState.selected!=0) throw new Exception("No VAB selection");
                Click(cycle?8:45,"Войти");
                if(cycle){
                    Click(13,"Космодром");
                    Click(15,"LocateFixed");
                    Click(18,"Стартовая А");
                    Click(21,"Войти");
                    Click(24,"OA-R1   /   На старт");
                }
                else{
                    if(t>46 && t<65) view.PortShot(false,24*Mathf.Sin((t-46)*.26f));
                    if(At(65)) view.PortBack();
                    for(int j=0;j<4;j++){
                        int when=68+j*24;
                        if(At(when)) view.SelectFacility(j+1);
                        if(t>when+2 && t<when+9) view.PortState.heading=(j==3?-153:j==1?23:-21)+(t-when-2)*4;
                        if(At(when+9)) view.EnterFacility();
                        if(t>when+10 && t<when+21) view.PortShot(false,15*Mathf.Sin((t-when-10)*.51f));
                        if(At(when+15) && j==2) view.Capsule();
                        if(At(when+21)) view.PortBack();
                    }
                    if(At(164)) view.SelectFacility(6);
                    if(At(171)) view.Overview();
                    if(t>=172 && t<202){
                        view.PortShot(true);
                        view.PortOrbit((t-172)*2,25,389,new V(12,21,24));
                        view.Clock.Seek(SimulationInstant.FromSeconds(start+(i-172*Fps)*43200m/(30*Fps)));
                    }
                    if(At(202)){view.PortShot(false);view.SelectFacility(5);}
                    if(At(211)) view.EnterFacility();
                    Click(216,"OA-R1   /   На старт");
                }
                if(At(lift)){view.AutoLaunch();view.Clock.SetRate(0);ignition=view.Snapshot.Instant.Total;}
                if(i>=lift*Fps) view.Clock.Seek(SimulationInstant.FromSeconds(ignition+(i-lift*Fps)/(decimal)Fps));
                yield return null;
                Vector2 mouse=Mouse.current.position.ReadValue();
                trace.rectTransform.position=mouse;
                trace.color=Mouse.current.leftButton.isPressed?OaTheme.Success:Color.white;
                trace.enabled=mouse.x>15 && t<lift;
                yield return end;
                synth.Render(block,48000,view.CurrentMix);
                Buffer.BlockCopy(block,0,bytes,0,bytes.Length);
                audio.Write(bytes,0,bytes.Length);
                log.WriteLine($"{frame},{view.PortState.mode},{view.Center?.Hover},{view.PortState.selected},{view.Center?.Gate},{view.Snapshot.Instant.Total},{(view.LaunchLab?view.ContactFlight.Clearance:0)}");
                Shot(frame.ToString("D5"));
            }
            if(!view.ContactFlight.Motor.Released || view.ContactFlight.Clearance<20) throw new Exception("No ascent");
        }
    }
}
#endif

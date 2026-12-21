#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal Vector2 WorkshopPointer(int id,bool bottom)
        {
            var p=Drawing.Find(id);
            if(p==null)throw new Exception("Missing workshop node "+id);
            return ScreenPoint(bottom?p.Bottom:p.position);
        }
        internal Vector2 SkinPoint(int id,float height,float clockwise)
        {
            var tank=Drawing.Find(id);
            return ScreenPoint(Side(tank,clockwise)+tank.Axis*height);
        }
        internal void HoldRailForReview()=>TakePart(ModuleKind.Radial);
        internal void StopCarryForReview()=>CancelDrag();
        internal void ProgramForReview(bool open)
        {
            if(open)OpenStageDesk(false);
            else CloseStageDesk(false);
        }
        internal void ReviewOrder(bool insert)
        {
            if(insert)EventEdit(()=>Workbench.MoveActions(new[]{5},3,true));
            else EventEdit(()=>Workbench.History(false));
        }

        internal string RecordKey;
        internal void ReviewVector()=>LoadExample(false);
        internal void ResumeWorkshop(VehicleDrawing drawing)
        {
            Workbench.Replace(drawing,drawing.parts[0].id);
            draftName="Проект-01";
            RefreshDrawing(null,true);
        }
        internal void ReviewOrbit(float turn,float elevation,float range,float centre,bool clean)
        {
            ReviewAngle(turn,elevation,range,clean);
            bayTarget=new Vector3(0,centre,0);
        }
    }

    // Deterministic UI driver, only in development Players. The same uGUI,
    // part library, snapshots and physical flight as a regular manual session.
    public sealed partial class VenetsReview
    {
        readonly int[] duration={18,24,24,26,23,26,22,22,24,18,24,25,28,21};
        Vector2 cursorPos; // bottom-left origin, Player pixels
        bool pressed;
        int movieFrame;
        Vector2 targetPos;
        void TapAt(float second,string label,int occurrence=0)
        {
            int age=movieFrame-Mathf.RoundToInt(second*Fps);
            if(age==0)
            {
                if(occurrence==0)targetPos=Button(label);
                else
                {
                    var choices=Array.FindAll(FindObjectsByType<UnityEngine.UI.Button>(),b=>b.name==label && b.interactable);
                    Array.Sort(choices,(x,y)=>x.transform.position.x.CompareTo(y.transform.position.x));
                    var r=(RectTransform)choices[occurrence-1].transform;
                    targetPos=r.TransformPoint(r.rect.center);
                }
            }
            PressAt(age,targetPos);
        }

        void PressAt(int age,Vector2 target)
        {
            if(age<0 || age>15)return;
            if(age<7)cursorPos=age==0 && cursorPos.x<16?target:Vector2.Lerp(cursorPos,target,(age+1)/7f);
            pressed=age>=7 && age<10;
            if(age==15)cursorPos=new Vector2(8,8);
        }

        void SelectAt(int second,int id)
        {
            int age=movieFrame-second*Fps;
            if(age>=0 && age<=15)PressAt(age,view.WorkshopPointer(id,false));
        }
        void DragAt(int second,string code,int id)
        {
            int age=movieFrame-second*Fps;
            if(age<0 || age>=36)return;
            if(age==0)cursorPos=targetPos=Button("Взять "+code);
            pressed=age>=4 && age<29;
            if(age>=5 && age<29)
                cursorPos=Vector2.Lerp(targetPos,view.WorkshopPointer(id,true),Mathf.SmoothStep(0,1,(age-5)/18f));
            if(age>=34)cursorPos=new Vector2(8,8);
        }


        void DragTo(int second,string source,Func<float,Vector2> destination,int length=36)
        {
            int age=movieFrame-second*Fps;
            if(age<0 || age>=length)return;
            if(age==0)cursorPos=targetPos=Button(source);
            pressed=age>=4 && age<length-7;
            if(age>=5 && age<length-7)
            {
                float u=Mathf.Clamp01((age-5f)/(length-17));
                cursorPos=Vector2.Lerp(targetPos,destination(u),Mathf.SmoothStep(0,1,u*2));
            }
            if(age>=length-3)cursorPos=new Vector2(8,8);
        }

        void Chapter(int index,float t)
        {
            bool At(int seconds)=>movieFrame==seconds*Fps;
            switch(index)
            {
                case 0:
                    if(t<5)
                    {
                        view.PortShot(true);
                        view.PortOrbit(-12+4*t,21,385-10*t,new Vector3(15,9,38));
                    }
                    if(At(5)){view.PortShot(false);view.SelectFacility(0);}
                    TapAt(8,"Войти");
                    if(t>10 && view.InRoom)
                    {
                        float f=Mathf.SmoothStep(0,1,(t-10)/7);
                        view.ReviewOrbit(-43+35*f,21-15*f,94-63*f,31-21*f,t<16);
                    }
                    break;
                case 1:
                case 2:
                    var set=index==1?new[]{ModuleKind.Cabin,ModuleKind.Chute,ModuleKind.Shield,ModuleKind.Decoupler}:
                        new[]{ModuleKind.TankS,ModuleKind.TankL,ModuleKind.MotorS,ModuleKind.MotorL};
                    var kind=set[(int)t/6];
                    if(movieFrame%(Fps*6)==0)view.ReviewInspect(PartSpec.Get(kind));
                    float u=t%6/6;
                    float angle=kind==ModuleKind.Shield?-27-35*u:
                        kind==ModuleKind.MotorL || kind==ModuleKind.MotorS?16-48*u:18*Mathf.Cos(u*Mathf.PI);
                    view.ReviewAngle(-29+122*u,angle,0,u>.56f);
                    break;
                case 3:
                    TapAt(1,"FolderOpen");
                    TapAt(3,"Новый чертёж");
                    TapAt(5,"C1");
                    TapAt(7,"P1");
                    DragAt(9,"H1",1);
                    TapAt(12,"T4");
                    DragAt(14,"E9",4);
                    TapAt(17,"D1");
                    TapAt(19,"T16");
                    TapAt(21,"E46");
                    if(At(24) && (view.BuildPlan==null || view.BuildPlan.Ablator!=18))
                        throw new Exception("Invalid recorded assembly "+view.BuildIssue);
                    break;
                case 4:
                    TapAt(1,"ChevronRight");
                    DragTo(3,"Взять D2",u=>view.SkinPoint(7,Mathf.Lerp(-2.2f,.74f,Mathf.SmoothStep(0,1,(u-.5f)*2)),
                        Mathf.Lerp(78,36,Mathf.SmoothStep(0,1,(u-.5f)*2))),85);
                    TapAt(10,"T16");
                    TapAt(12,"Unplug",1);
                    TapAt(14,"N1");
                    TapAt(16,"LayoutGrid");
                    TapAt(18,"E46");
                    TapAt(20,"В кадр   F");
                    if(At(22) && view.BuildPlan?.Stages.Count!=3)throw new Exception("Boosters "+view.BuildIssue);
                    break;
                case 5:
                    TapAt(1,"Ступени");
                    TapAt(4,"Вместе");
                    TapAt(7,"С перетоком");
                    TapAt(10,"По одной");
                    TapAt(12,"Действие 9");
                    TapAt(14,"При выработке");
                    TapAt(16,"Вставить перед 0");
                    DragTo(18,"Действие 5",u=>Button("Ступень 1"),50);
                    if(At(22) && view.BuildPlan?.Stages[2].WaitForIgnition!=true)throw new Exception("Ignition was not moved");
                    TapAt(22,"Undo2");
                    TapAt(24,"К сборке");
                    break;
                case 6:
                    TapAt(1,"Save");
                    TapAt(3,"FolderOpen");
                    TapAt(5,"Новый чертёж");
                    TapAt(7,"FolderOpen");
                    TapAt(9,"Открыть");
                    TapAt(12,"На стартовую А");
                    if(At(16) && view.ContactFlight?.Vehicle?.Stages.Count!=3)throw new Exception("No pad");
                    break;

                case 12:
                    TapAt(1,"Сборки");
                    TapAt(3,"ChevronRight");
                    TapAt(4.3f,"ChevronRight");
                    TapAt(5.6f,"ChevronRight");
                    DragTo(8,"Большой блок",u=>view.SkinPoint(7,.32f,45),64);
                    if(At(13) && view.Workbench.Drawing.parts.Count!=24)throw new Exception("Missing four booster groups");
                    TapAt(13,"Ступени");
                    TapAt(15,"С перетоком");
                    TapAt(17,"Действие 9");
                    TapAt(19,"Отделить пару раньше");
                    TapAt(21,"Проверить по шагам");
                    TapAt(23,"Далее");
                    TapAt(26,"Далее");
                    break;
                case 13:
                    TapAt(1,"Действие 9");
                    TapAt(3,"Move");
                    DragTo(5,"Ось Y",u=>targetPos+Vector2.up*(Screen.height*.047f*u),65);
                    if(At(10) && view.Workbench.Drawing.Find(9).position.y<=view.Workbench.Drawing.Find(7).position.y+.01f)
                        throw new Exception("Vertical slide failed");
                    TapAt(10,"Rotate3D");
                    DragTo(12,"Ось Y",u=>targetPos+Vector2.right*(Screen.height*.11f*u),63);
                    if(At(17) && view.BuildPlan==null)throw new Exception("D2 yaw disconnected: "+view.BuildIssue);
                    TapAt(17,"Undo2");
                    TapAt(19,"Готово");
                    break;
                case 11:
                    TapAt(1,"Ступени");
                    TapAt(3,"С перетоком");
                    TapAt(5,"Проверить по шагам");
                    TapAt(9,"Далее");
                    TapAt(13,"Далее");
                    TapAt(17,"Далее");
                    TapAt(21,"Готово");
                    TapAt(23,"К сборке");
                    break;
                case 10:
                    if(At(1)){view.AutoLaunch();view.Clock.SetRate(0);}
                    if(t>1 && t<=7)view.Clock.Seek(SimulationInstant.FromSeconds(ignition+(movieFrame-Fps)/(decimal)Fps));
                    TapAt(8,"Ступень   02");
                    TapAt(10,"Действие 5");
                    TapAt(12,"Отдельно");
                    TapAt(14,"Применить");
                    TapAt(16,"D2 + E46    J");
                    if(t>17)view.Clock.Seek(SimulationInstant.FromSeconds(ignition+6+(movieFrame-17*Fps)/(decimal)Fps));
                    TapAt(18,"D1    J");
                    if(At(20) && !view.ContactFlight.Motor.Waiting)throw new Exception("No delayed ignition");
                    TapAt(21,"E9    J");
                    if(At(23) && view.ContactFlight.Thrust<1)throw new Exception("No thrust");
                    break;
                case 7:
                    if(At(2)){view.AutoLaunch();view.Clock.SetRate(0);}
                    if(t>2)
                    {
                        var s=view.ContactFlight;
                        if(movieFrame==8*Fps+1 || movieFrame==11*Fps+1)view.TriggerStage();
                        if(movieFrame==14*Fps+1)view.TriggerStage(true);
                        if(At(15) && (s.StageIndex!=2 || !s.Recovery.Detached))throw new Exception("Staging");
                        view.Clock.Seek(SimulationInstant.FromSeconds(ignition+(movieFrame-2*Fps)/(decimal)Fps));
                    }
                    break;
                case 8:
                case 9:
                    var sim=view.ContactFlight;
                    if(index==9 && t>9)
                    {
                        float f=Mathf.SmoothStep(0,1,(t-9)/9);
                        view.ArcTilt=.89f-.82f*f;
                        view.Dolly=1+.64f*f;
                    }
                    if(!sim.Recovery.Success)
                    {
                        decimal step=index==8?.225m:.10m;
                        view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+step));
                    }
                    break;
            }
        }

        IEnumerator Approach(int index)
        {
            yield return Wait(14);
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            yield return Wait(index==0?83:3);
            if(index==0)yield break;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            if(index>=4 && Arg("-resumeCraft"))
                // A short Player session can resume the actual on-screen assembly.
                view.ResumeWorkshop(VehicleDrawing.Decode(File.ReadAllText("incoming.json")));
            else if(index>=5 && index!=12)view.ReviewHeavy();
            else view.ReviewVector();
            yield return Wait(12);
            if(index<7 || index>=11)yield break;
            if(!view.RollOut())throw new Exception(view.BuildIssue);
            yield return Wait(31);
            ignition=view.Snapshot.Instant.Total;
            if(index==7 || index==10)yield break;
            view.AutoLaunch();view.Clock.SetRate(0);
            for(int i=1;i<=80;i++)
            {
                if(i==25 || i==37)view.TriggerStage();
                if(i==49)view.TriggerStage(true);
                view.Clock.Seek(SimulationInstant.FromSeconds(ignition+i*.25m));
                yield return null;
            }
            if(index==9)
            {
                var sim=view.ContactFlight;
                for(int i=0;i<620 && sim.Clearance>53 && !sim.Recovery.Success;i++)
                {
                    view.Clock.Seek(SimulationInstant.FromSeconds(sim.State.Instant.Total+.25m));
                    yield return null;
                }
            }
        }


        IEnumerator WorkshopFilm(int index)
        {
            Time.captureFramerate=Fps;
            string key="OA.Review."+Guid.NewGuid().ToString("N");
            view.RecordKey=key;
            yield return Approach(index);
            var overlay=new GameObject("Input trace",typeof(RectTransform)).AddComponent<Canvas>();
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;overlay.sortingOrder=100;
            var marker=new GameObject("Mouse point",typeof(RectTransform)).AddComponent<Image>();
            marker.transform.SetParent(overlay.transform,false);
            marker.sprite=OaKit.Shared.Art("Icons/Common/LocateFixed");marker.raycastTarget=false;
            marker.rectTransform.sizeDelta=new Vector2(26,26);
            var synth=new FlightSynth();
            var block=new float[48000*2/Fps];
            var bytes=new byte[block.Length*4];
            using var audio=File.Create("mix.f32");
            using var log=new StreamWriter("chapter.csv");
            log.WriteLine("frame,x,y,down,parts,stage,t_s,clearance_m,main,phase,bed_m,msl_m,up,water");
            bool stills=Arg("-stills");
            try
            {
                for(movieFrame=0;movieFrame<Fps*duration[index];movieFrame++)
                {
                    Chapter(index,(float)movieFrame/Fps);
                    Point(cursorPos,pressed);
                    yield return null;
                    marker.rectTransform.position=cursorPos;
                    marker.color=pressed?OaTheme.Success:Color.white;
                    marker.enabled=cursorPos.x>15;
                    yield return end;
                    var flight=view.ContactFlight;
                    var recovery=flight?.Recovery;
                    var q=flight==null?default:VenetsRelief.Project(Unity.Mathematics.math.normalize(flight.Local.Position));
                    var axis=flight==null?0:Unity.Mathematics.math.dot(flight.State.Attitude.c2,Unity.Mathematics.math.normalize(flight.Working.Position));
                    double bed=flight==null?0:VenetsRelief.Bed(q.x,q.y);
                    double height=flight==null?0:Unity.Mathematics.math.length(flight.Local.Position)-1200000;
                    if(index==9 && recovery?.ImpactImpulse>0 && bed>=-10)
                        throw new Exception("Shallow water on recorded route");
                    log.WriteLine($"{movieFrame},{cursorPos.x},{cursorPos.y},{pressed},{view.Workbench?.Drawing.parts.Count},{flight?.StageIndex},{flight?.Elapsed},{flight?.Clearance},{recovery?.Main.Fill},{recovery?.Phase},{bed},{height},{axis},{recovery?.Water}");
                    synth.Render(block,48000,view.CurrentMix);
                    Buffer.BlockCopy(block,0,bytes,0,bytes.Length);
                    audio.Write(bytes,0,bytes.Length);
                    if(!stills || movieFrame%Fps==Fps-1)Shot(movieFrame.ToString("D5"));
                }
                if(index==9 && view.ContactFlight.Recovery.Phase!=ReturnPhase.Floating)
                    throw new Exception("No stable splashdown");
                if(index>=3)
                {
                    var drawing=view.Workbench.Drawing;
                    if(index>=4 && (drawing.parts.Count!=(index==12?24:16) || view.BuildPlan?.Stages.Count!=(index==12?4:3)))
                        throw new Exception("Invalid vehicle at end of chapter");
                    File.WriteAllText("drawing.json",drawing.Encode());
                }
                Debug.Log($"Vehicle chapter {index} complete {movieFrame} frames");
            }
            finally
            {
                PlayerPrefs.DeleteKey(key+"0");
                PlayerPrefs.DeleteKey(key+"0.title");
                PlayerPrefs.Save();
            }
        }


        readonly struct VehicleFrame
        {
            public readonly float Frame;
            public readonly double Cpu,Gpu,Canvas;
            public readonly long Memory,Draws,Gc;
            public VehicleFrame(FrameTiming t,double ui,long draws,long gc)
            {
                Frame=Time.unscaledDeltaTime*1000;
                Cpu=t.cpuFrameTime;Gpu=t.gpuFrameTime;Canvas=ui;
                Memory=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                Draws=draws;Gc=gc;
            }
        }

        IEnumerator WorkshopBench()
        {
            const int count=114;
            var labels=new[]{"orbit","edit","carry","sequence","pad","launch"};
            var samples=new VehicleFrame[labels.Length*count];
            yield return Approach(5);
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var draws=new DrawMetrics();
            draws.Start();
            var timing=new FrameTiming[1];
            for(int j=0;j<labels.Length;j++)
            {
                if(j==2)
                {
                    // Carry an actual rail across the host at 114 distinct
                    // heights and angles without inserting it into the drawing.
                    view.HoldRailForReview();
                    yield return Wait(4);
                }
                if(j==3)
                {
                    view.StopCarryForReview();
                    view.ProgramForReview(true);
                    yield return Wait(8);
                }
                if(j==4)
                {
                    view.ProgramForReview(false);
                    if(!view.RollOut())throw new Exception(view.BuildIssue);
                    yield return Wait(42);
                }
                if(j==5)
                {
                    view.AutoLaunch();view.Clock.SetRate(0);ignition=view.Snapshot.Instant.Total;
                }
                for(int i=0;i<count;i++)
                {
                    if(j==0)view.ReviewAngle(i*1.35f,12,34);
                    if(j==1 && i%10==0)view.ReviewPick(1+i/10);
                    if(j==2)Point(view.SkinPoint(7,Mathf.Lerp(-2.2f,2.2f,i/(float)count),53+25*Mathf.Sin(i*.13f)),false);
                    if(j==3 && i%10==0)view.ReviewOrder(i/10%2==0);
                    if(j==5)
                    {
                        if(i==63)view.TriggerStage();
                        view.Clock.Seek(SimulationInstant.FromSeconds(ignition+(i+1)*.1m));
                    }
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;yield return end;
                    FrameTimingManager.GetLatestTimings(1,timing);
                    samples[j*count+i]=new VehicleFrame(timing[0],view.RetainedUs,draws.Count,gc.LastValue);
                }
            }
            using var output=new StreamWriter("frames.csv");
            output.WriteLine("phase,frame,frame_ms,cpu_ms,gpu_ms,ui_us,draws,managed_alloc_B,allocated_B,room_ms");
            for(int i=0;i<samples.Length;i++)
            {
                var s=samples[i];
                output.WriteLine($"{labels[i/count]},{i%count},{s.Frame},{s.Cpu},{s.Gpu},{s.Canvas},{s.Draws},{s.Gc},{s.Memory},{view.InteriorBuildMs}");
            }
        }
    }
}
#endif

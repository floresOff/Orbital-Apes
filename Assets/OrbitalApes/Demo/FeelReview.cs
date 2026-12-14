#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using Unity.Profiling;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using OrbitalApes.Coordinates;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void FilmShot(FlightShot next,bool clean)
        {
            if(shot!=next) uiDirty=true;
            shot=next;
            hide=clean;
        }
        internal void ReviewTab(int tab){settingsTab=tab;uiDirty=true;}
        internal void DropSetup(int test)
        {
            var s=ContactFlight;
            var w=Snapshot[earth];
            var up=test==1?FindLandingSite(LandingTest.Mountain):s.Rack.c2;
            var east=math.normalize(math.cross(new double3(0,1,0),up));
            var north=math.cross(up,east);
            if(test!=1) up=math.normalize(s.Stand+east*140);
            var position=up*(w.Body.Radius+Ground.SurfaceHeight(up)+(test==3?16:6));
            var tilt=test==2?.27:1.28;
            var axis=math.normalize(math.cos(tilt)*up+math.sin(tilt)*north);
            var right=math.normalize(math.cross(north,up));
            var axes=new double3x3(right,math.cross(axis,right),axis);
            var world=new ReferenceFrame(default,w.Rotation.Axes,default,w.Rotation.Spin);
            var point=new Cartesian(position,-up*2).ToUniverse(world);
            var node=new AirNode(point.Position,point.Velocity,math.mul(world.Axes,axes),
                world.Spin-math.mul(world.Axes,right)*.26,ThermalState.Initial);
            if(test==3 && !Ground.Prepare(position,position,1,false)) throw new Exception("Coarse patch");
            var motor=new MotorState{Released=true,Fuel=14500,Phase=LaunchPhase.Hand};
            var orders=new FlightOrders{Assist=Sas.Manual,Throttle=1,Hold=node.Axes};
            s.ResumePowered(Snapshot,Snapshot.Instant,0,1,PhysicsMode.Active,node,motor,orders,ContactPhase.Free,default);
            forward=right;
            ArcTilt=.13f;CameraPitch=.11f;Dolly=.91f;
        }
    }

    public sealed partial class ReturnStudy
    {
        const int Fps=20;
        static readonly double[] Cut={0,4,20,45,68,88,98,110,121,128,140,151,159,165,174,181,189,196};
        static readonly double[] At={0,0,8,40,120,295,330,2010,2037,2042,2930,3135,3150,3287,3300,3534,3543,3553};
        static double FilmDate(double time)
        {
            int k=1;
            while(k<Cut.Length-1 && time>Cut[k]) k++;
            return math.lerp(At[k-1],At[k],(time-Cut[k-1])/(Cut[k]-Cut[k-1]));
        }
        IEnumerator ResetShot(bool old,bool auto)
        {
            view.EndTrial();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            view.baseline=old;
            view.RunLaunch();
            if(auto) view.AutoLaunch();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            view.ProbeFilm=true;
            for(int j=0;j<35;j++) yield return null;
        }
        static void SaveShot(string key)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(key+".jpg",tex.EncodeToJPG(90));
            Destroy(tex);
        }
        IEnumerator FeelReview()
        {
            if(Arg("-settings"))
            {
                view.SettingsMenu();
                for(int tab=3;tab<=4;tab++)
                {
                    view.ReviewTab(tab);
                    for(int i=0;i<24;i++) yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveShot("settings"+tab);
                }
                yield break;
            }
            if(Arg("-drop")){yield return Drops();yield break;}
            bool movie=Arg("-movie"),compare=Arg("-compare"),bench=Arg("-bench");
            if(!bench) Time.captureFramerate=Fps;
            var end=new WaitForEndOfFrame();
            var synth=new FlightSynth();
            var block=new float[48000*2/Fps];
            var bytes=new byte[block.Length*4];
            using var audio=File.Create("mix.f32");
            using var log=new StreamWriter("feel.csv"){AutoFlush=true};
            log.WriteLine("frame,run,t,phase,kg,spool,N,speed,agl,q,rho,g,motor,air,kick,cloud,cues,eye,ms,shake_us,follow_us,jet_us,wash_us,sound_us,gc_B,cpu_ms,gpu_ms");
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            var timing=new FrameTiming[1];
            double us=1e6/Watch.Frequency;
            int index=0;
            double[] sample={0,.25,.6,1,2,3,5,8,16,30,55,90,120,190,290,330,2028,2042,2930,3137,3294,3543,3552};
            for(int run=0;run<(compare || bench?3:1);run++)
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new FeelSettings()),view.options);
                if(bench) view.options.Dust=view.options.Air=view.options.Flame=(EffectDetail)run;
                bool stand=compare && run==2;
                yield return ResetShot(compare && run==0,!stand);
                int frames=bench?720:movie?196*Fps:compare?12*Fps:sample.Length;
                for(int i=0;i<frames;i++,index++)
                {
                    double screen=(double)i/Fps;
                    double t=bench?i*.02:movie?FilmDate(screen):compare?screen:sample[i];
                    if(stand && i%(3*Fps)==0)
                    {
                        var o=Ship.Orders;
                        o.Throttle=i==0?.2:i==3*Fps?.5:i==6*Fps?1:0;
                        o.Clamp=true;o.Ignition=o.Throttle>0;
                        Ship.Command(view.Snapshot,o);
                        view.LaunchCaption=o.Ignition?$"Стенд    /    РУД   {o.Throttle*100:F0}%":"Стенд    /    Отсечка";
                    }
                    else if(compare && !stand) view.LaunchCaption=run==0?"OA-PH-006    /    Исходный старт":"OA-FX-001    /    Тот же старт";
                    Move(t,1680,false,false);
                    var s=Ship;
                    view.ArcTilt=(float)(.86+.62*math.sin(screen*.079));
                    view.CameraPitch=s.Clearance<60?.17f:(float)(.35+.32*math.sin(screen*.078));
                    view.Dolly=1.07f;
                    if(!compare && !bench)
                    {
                        bool close=movie && screen>8 && screen<18;
                        bool clean=movie && (screen<3 || close || screen>42 && screen<56 ||
                            screen>73 && screen<107 || screen>137 && screen<143 || screen>158 && screen<164 ||
                            screen>171 && screen<179 || screen>191);
                        view.FilmShot(close?FlightShot.Close:FlightShot.Follow,clean);
                        float Earthward=Mathf.SmoothStep(0,1,(float)(t-122)/115)*(1-Mathf.SmoothStep(0,1,(float)(t-2010)/22));
                        view.CameraPitch=Mathf.Lerp(view.CameraPitch,.83f,Earthward);
                        if(t>6) view.Dolly+=.71f*Mathf.SmoothStep(0,1,(float)(t-6)/6)*
                            (1-Mathf.SmoothStep(0,1,(float)(t-300)/30));
                        if(t>3135 && t<3542) view.Dolly=1.38f;
                        if(t>3280 && t<3340) view.Dolly=1.62f;
                        if(t>3470 && t<3542) view.Dolly-=.99f*Mathf.SmoothStep(0,1,(float)(t-3470)/47)*
                            (1-Mathf.SmoothStep(0,1,(float)(t-3536)/5));
                    }
                    view.ReplayRate=movie?$"{(FilmDate(screen+1d/Fps)-t)*Fps:F1}×":bench?"Test":compare?"1×":"AE0";
                    FrameTimingManager.CaptureFrameTimings();
                    for(int j=0;j<(movie || bench || compare?1:20);j++) yield return null;
                    yield return end;
                    if(math.abs(s.Elapsed-t)>.001) throw new Exception("Clock moved");
                    long tick=Watch.GetTimestamp();
                    synth.Render(block,48000,view.CurrentMix);
                    double sound=(Watch.GetTimestamp()-tick)*us;
                    FrameTimingManager.GetLatestTimings(1,timing);
                    var f=view.feel;
                    var r=s.Recovery;
                    log.WriteLine($"{index},{run},{t:F6},{r.Phase},{s.State.Kilograms:F2},{s.Motor.Spool:F4},{s.Thrust:F1},{math.length(s.Local.Velocity):F5},{s.Clearance:F4},{s.Loads.Dynamic:F2},{s.Loads.Air.Density:F6},{r.G:F2},{f.Motor:F4},{f.Air:F4},{f.Kick:F4},{f.Cloud:F4},{(int)r.Cues},{view.shot},{Time.unscaledDeltaTime*1000:F3},{view.shakeTicks*us:F3},{view.followTicks*us:F3},{view.jetTicks*us:F3},{view.smokeTicks*us:F3},{sound:F3},{gc.LastValue},{timing[0].cpuFrameTime:F3},{timing[0].gpuFrameTime:F3}");
                    if(bench) continue;
                    Buffer.BlockCopy(block,0,bytes,0,bytes.Length);
                    audio.Write(bytes,0,bytes.Length);
                    SaveShot(index.ToString("D5"));
                }
            }
        }

        IEnumerator Drops()
        {
            Time.captureFramerate=25;
            using var audio=File.Create("mix.f32");
            var synth=new FlightSynth();
            var block=new float[48000*2/25];
            var bytes=new byte[block.Length*4];
            using var log=new StreamWriter("contacts.csv"){AutoFlush=true};
            log.WriteLine("case,t,phase,comX,comY,comZ,proxyDepth,hullDepth,normalX,normalY,normalZ,inX,inY,inZ,impulse,stepResidual,keBefore,keAfter,N,fineBefore,fineAfter,shift");
            var end=new WaitForEndOfFrame();
            for(int test=0;test<5;test++)
            {
                yield return ResetShot(false,false);
                view.DropSetup(test);
                var s=Ship;
                for(int i=1;i<=180;i++)
                {
                    var p=s.Local.Position;
                    var v=s.Local.Velocity;
                    var ground=view.Ground;
                    bool shift=test==4 && s.Clearance<.5 && s.Phase<ContactPhase.Contact;
                    if(shift) view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(50000,0,0));
                    if(test==2 && i==67)
                    {
                        var orders=s.Orders;
                        orders.Ignition=true;
                        s.Command(view.Snapshot,orders);
                    }
                    int fine=ground.FineCount;
                    var previous=s.LastImpact.Instant;
                    Move(i*.02,1680,false,false);
                    var hit=s.LastImpact;
                    bool impact=!hit.Instant.Equals(previous);
                    double3 n=impact?hit.Normal:ground.SurfaceNormal(math.normalize(p));
                    var q=s.Local.Position;
                    var axis=math.mul(math.transpose(view.Snapshot[view.Catalogue.Index("elyria")].Rotation.Axes),s.State.Attitude.c2);
                    var a=q-axis*s.Motor.Mass.Centre;
                    var b=a+axis*18;
                    double depth=math.max(0,1-math.min(ground.SurfaceDistance(a),ground.SurfaceDistance(b)));
                    double residual=math.length(q-p-v*.02);
                    var incoming=impact?hit.RelativeVelocity:v;
                    double ke=.5*s.State.Kilograms;
                    log.WriteLine($"{test},{s.Elapsed},{s.Phase},{q.x},{q.y},{q.z},{math.max(0,-s.Clearance)},{depth},{n.x},{n.y},{n.z},{incoming.x},{incoming.y},{incoming.z},{(impact?math.length(hit.Impulse):0)},{residual},{ke*math.lengthsq(incoming)},{ke*math.lengthsq(s.Local.Velocity)},{s.Thrust},{fine},{ground.FineCount},{shift}");
                    if(i%2!=0) continue;
                    view.LaunchCaption=new[]{"Боковой сброс","Склон","Повторный запуск","Уточнение коллизии","Сдвиг начала"}[test];
                    yield return null;
                    yield return end;
                    synth.Render(block,48000,view.CurrentMix);
                    Buffer.BlockCopy(block,0,bytes,0,bytes.Length);
                    audio.Write(bytes,0,bytes.Length);
                    SaveShot((test*90+i/2-1).ToString("D5"));
                }
            }
        }
    }
}
#endif

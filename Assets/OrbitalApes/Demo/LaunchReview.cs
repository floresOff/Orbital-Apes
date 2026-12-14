#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // Review drives the clock, camera and the same controls as the pilot.
    public sealed partial class LaunchReview : MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaFirstLaunch") && !Arg("-oaLaunchRaw") && !Arg("-oaLaunchShots") && !Arg("-oaLaunchBench")) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("OA-R1 review").AddComponent<LaunchReview>();
        }

        AurelisView view;
        ProbeFlight Ship=>view.ContactFlight;
        readonly WaitForEndOfFrame end=new();
        IEnumerator ResetLab()
        {
            view.EndTrial();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            view.RunLaunch();
            view.ProbeFilm=true;
            for(int i=0;i<110;i++) yield return null;
        }

        IEnumerator Start()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            QualitySettings.vSyncCount=0;
            Application.runInBackground=true;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clean(false);
            yield return ResetLab();
            if(Arg("-oaLaunchBench")) yield return Study();
            else
            {
                if(Arg("-oaLaunchShots")){yield return StandTest();yield return ResetLab();}
                yield return Flight(Arg("-oaFirstLaunch"),Arg("-oaLaunchRaw"));
            }
            Application.Quit();
        }
        static void Shot(string name,int quality=92)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(name+".jpg",tex.EncodeToJPG(quality));
            Destroy(tex);
        }
        void Seek(double t)=>view.Clock.Seek(SimulationInstant.FromSeconds((decimal)t));
        void Check(double t)
        {
            if(math.abs(Ship.Elapsed-t)>.001 || !math.all(math.isfinite(Ship.Working.Position)))
                throw new Exception($"Launch guard requested {t}, got {Ship.Elapsed} ({Ship.Phase})");
        }
        IEnumerator StandTest()
        {
            var o=Ship.Orders;o.Clamp=true;o.Ignition=true;
            using var log=new StreamWriter("stand.csv");
            log.WriteLine("t,demand,spool,F_N,kg_s,mass,TWR,released");
            for(int n=0;n<100;n++)
            {
                if(n%20==0)
                {
                    o.Throttle=new[]{.12,.4,.7,1,0}[n/20];
                    Ship.Command(view.Snapshot,o);
                }
                double t=(n+1)*.1;
                Seek(t);
                yield return null;yield return end;
                Check(t);
                if(Ship.Motor.Released) throw new Exception("Test stand release");
                log.WriteLine($"{t:F1},{o.Throttle},{Ship.Motor.Spool:R},{Ship.Thrust:R},{Ship.Motor.Spool*Ship.Engine.Flow:R},{Ship.State.Kilograms:R},{Ship.Thrust/Ship.Weight:R},{Ship.Motor.Released}");
                if(n==75) Shot("Stand");
                if(n==16 || n==36 || n==56) Shot("Valve"+n);
            }
        }

        static double FilmDate(double t)
        {
            if(t<30) return 0;
            if(t<60) return (t-30)*.36;
            if(t<105) return 10.8+(t-60)*1.04;
            if(t<150) return 57.6+(t-105)*1.92;
            if(t<165) return 144+(t-150)*9;
            if(t<195) return 279+(t-165)*1.5;
            return 324+(t-195);
        }

        IEnumerator Flight(bool movie,bool raw)
        {
            using var log=new StreamWriter("launch.csv");
            log.WriteLine("frame,t,phase,mode,alt_m,v_ms,vertical,horizontal,pitch,aoa,q_Pa,Mach,F_N,spool,fuel_kg,kg,cm,side,roll,T_K,pe_m,ap_m,period_s,heat,clearance");
            File.WriteAllText("site.txt",$"normal {view.LandingSite} deck {Ship.Stand} setup {view.DeckSetupMs} ms");
            int fps=movie?20:raw?8:2;
            int frames=movie?4800:raw?2601:651;
            bool fired=false;
            for(int n=0;n<frames;n++)
            {
                double time=(double)n/fps;
                double t=movie?FilmDate(time):time;
                view.ReplayRate=movie?$"{(FilmDate(time+.05)-t)*20:0.##}×":"1×";
                if(!fired && (!movie || time>=30))
                {
                    view.AutoLaunch();
                    view.Clock.SetRate(0);
                    view.Clock.Seek(default);
                    fired=true;
                }
                if(!movie && !raw && n<4 && n>0)
                {
                    Seek(t-.25);
                    yield return null;
                }
                bool map=movie?(time>=161 && time<170 || time>=180 && time<198 || time>=214 && time<225):
                    t>=282 && t<290 || t>=306 && t<315;
                if(map && !view.IsMap) view.CentreTrial();
                if(!map && view.IsMap) view.WatchProbe();
                float u=(float)(movie?time:30+t*.58);
                float rise=Mathf.SmoothStep(0,1,(u-32)/60);
                float space=Mathf.SmoothStep(0,1,(u-92)/65);
                view.Dolly=movie && time<30?Mathf.Lerp(2.6f,.98f,Mathf.SmoothStep(0,1,u/28)):
                    1+.28f*Mathf.Sin(u*.11f)+.28f*space;
                view.ArcTilt=.25f+1.18f*Mathf.SmoothStep(0,1,u/38)+.46f*Mathf.Sin(u*.061f);
                view.CameraPitch=.12f+.42f*rise+.16f*space+.18f*Mathf.Cos(u*.083f);
                view.LaunchCaption=movie && time<30?"ЭЛИРИЯ     /     ПЕРВЫЙ СТАРТ    •    OA-R1":
                    t<12?"01    /    Старт":t<55?"02    /    Гравитационный разворот":
                    t<100?"03    /    Верхняя атмосфера":t<150?"04    /    Выход в космос":
                    t<280?"05    /    Полёт к апоцентру":Ship.CanDrift?"07    /    Замкнутая орбита":"06    /    Орбитальное ускорение";
                Seek(t);
                yield return null;yield return end;
                Check(t);
                var s=Ship;
                var m=s.Motor;
                var a=s.CurrentOrbit;
                var f=s.Loads;
                var v=s.Working.Velocity;
                var up=math.normalize(s.Working.Position);
                double vz=math.dot(v,up);
                double pitch=math.degrees(math.asin(math.clamp(math.dot(up,s.State.Attitude.c2),-1,1)));
                double aoa=f.Speed>1?math.degrees(math.acos(math.clamp(math.dot(f.Relative/f.Speed,s.State.Attitude.c2),-1,1))):0;
                log.WriteLine($"{n},{t:F4},{m.Phase},{s.Mode},{f.Air.Altitude:F3},{math.length(v):F4},{vz:F4},{math.length(v-up*vz):F4},{pitch:F3},{aoa:F3},{f.Dynamic:F2},{f.Mach:F4},{s.Thrust:F2},{m.Spool:F5},{m.Fuel:F6},{m.Mass.Mass:F6},{m.Mass.Centre:F5},{m.Mass.Side:F3},{m.Mass.Roll:F3},{s.AirState.Heat.Surface:F3},{a.Periapsis-1200000:F3},{a.Apoapsis-1200000:F3},{a.Period:F5},{f.Flux:F2},{s.Clearance:F2}");
                if(n%30==0) log.Flush();
                if(movie || raw) Shot(n.ToString("D5"),movie?83:74);
                else
                {
                    string label=n switch {0=>"Ready",2=>"Ignition",4=>"Lift",22=>"Cloud",43=>"Sky",76=>"Turn",168=>"Climb",
                        250=>"Space",570=>"Map",600=>"Burn",626=>"Close",636=>"Stable",646=>"Orbit",_=>null};
                    if(label!=null) Shot(label);
                }
            }
            if(!Ship.CanDrift || Ship.CurrentOrbit.Periapsis<1350000 || Ship.CurrentOrbit.Apoapsis>1450000)
                throw new Exception("No verified orbit");
            if(!movie && !raw) yield return CheckCoast();
        }

        IEnumerator CheckCoast()
        {
            var at=Ship.Working;
            var fuel=Ship.Motor.Fuel;
            var period=Ship.CurrentOrbit.Period;
            if(!Ship.Switch(PhysicsMode.Rails,view.Snapshot)) throw new Exception("No coast");
            view.CentreTrial();
            view.ReplayRate="Δt = P/60";
            view.LaunchCaption="08    /    On-Rails    •    три оборота";
            string save=view.CaptureFlight();
            for(int i=1;i<=180;i++)
            {
                double t=325+period*i/60;
                Seek(t);
                yield return null;yield return end;
                Check(t);
                if(i==52) Shot("Rails");
            }
            double dr=math.distance(Ship.Working.Position,at.Position);
            double dv=math.distance(Ship.Working.Velocity,at.Velocity);
            if(dr>.001 || dv>.00001 || fuel!=Ship.Motor.Fuel || !Ship.Switch(PhysicsMode.Active,view.Snapshot))
                throw new Exception("Orbit discontinuity");
            view.Clock.SetRate(1);
            for(int i=0;i<10;i++) yield return null;
            if(!view.RestoreFlight(save)) throw new Exception("Restore failed");
            yield return null;
            if(Ship.Mode!=PhysicsMode.Rails || fuel!=Ship.Motor.Fuel || !Ship.Working.Position.Equals(at.Position))
                throw new Exception("Checkpoint mismatch");
            view.ReplayRate=null;
            view.LaunchCaption="09    /    Сохранение восстановлено";
            yield return end;
            Shot("Restore");
            File.WriteAllText("rails.txt",$"3 revolutions dr={dr:R} m dv={dv:R} m/s fuel={fuel:R} kg. Active 1x, restore OK");
        }


    }
}
#endif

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
    public sealed partial class AirReview : MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaAirShots") && !Arg("-oaAirFilm") && !Arg("-oaAirBench")) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("Air review").AddComponent<AirReview>();
        }
        readonly WaitForEndOfFrame end=new();
        AurelisView view;
        const int Fps=20;
        static readonly int[] Length={26,26,28,20,38,26,20};
        static readonly double[] Duration={26,26,28,20,200,104,19};
        static readonly string[] Names={"Fall","Shapes","Glider","Wind","Entry","Shields","Rotation"};

        IEnumerator Start()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            QualitySettings.vSyncCount=0;
            Application.runInBackground=true;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clean(false);
            if(Arg("-oaAirBench")) yield return Study();
            else yield return Record(Arg("-oaAirFilm"));
            Application.Quit();
        }

        IEnumerator ResetLab(int i)
        {
            view.EndTrial();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            view.RunAir((AirTrial)i);
            view.Clock.SetRate(0);
            view.ProbeFilm=true;
            for(int n=0;n<75;n++) yield return null;
        }

        static void Capture(string name,int quality=94)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(name+".jpg",tex.EncodeToJPG(quality));
            Destroy(tex);
        }

        IEnumerator Record(bool film)
        {
            using var log=new StreamWriter("samples.csv");
            log.WriteLine("trial,frame,id,t_s,alt_m,ground_m_s,air_m_s,Mach,Cd,Cl,alpha_deg,q_Pa,D_N,L_N,flux_W_m2,T_K,core_K,wind_m_s,clearance_m,phase");
            int frame=0;
            for(int i=0;i<7;i++)
            {
                yield return ResetLab(i);
                int count=film?Length[i]*Fps:(int)(Duration[i]*(i>=4 && i<=5?2:10))+1;
                for(int n=0;n<count;n++)
                {
                    float u=(float)n/(count-1);
                    double t=Duration[i]*n/(count-1);
                    view.ArcTilt=i==2?-1.1f+.34f*u:i==4?-.5f+.94f*u:.21f*Mathf.Sin(4*u);
                    if(i==1 && n==0) view.Dolly=1;
                    if(i==1 && u>.4f && u<.66f && n>0 && (float)(n-1)/(count-1)<=.4f) view.ChooseProbe(0,false);
                    if(i==1 && u>.66f && (float)(n-1)/(count-1)<=.66f) view.ChooseProbe(2,false);
                    if(i==4)
                    {
                        view.Dolly=Mathf.Exp(11.6f*(1-Mathf.SmoothStep(0,1,u*7)));
                        view.CameraPitch=.21f+1.6f*(1-Mathf.SmoothStep(0,1,u*6));
                    }
                    view.Clock.Seek(SimulationInstant.FromSeconds((decimal)t));
                    yield return null;
                    yield return end;
                    if(Math.Abs(view.ProbeElapsed-t)>.001) throw new Exception($"Time guard {i} {t} {view.ProbeElapsed}");
                    for(int j=0;j<view.ProbeCount;j++)
                    {
                        var s=view.AirProbe(j);
                        var f=s.Loads;
                        log.WriteLine($"{i},{frame},{j},{s.Elapsed:R},{f.Air.Altitude:F3},{math.length(s.Local.Velocity):F3},{f.Speed:F3},{f.Mach:F5},{f.Cd:F4},{f.Cl:F4},{math.degrees(f.Angle):F3},{f.Dynamic:F2},{math.length(f.Drag):F2},{math.length(f.Lift):F2},{f.Flux:F2},{s.AirState.Heat.Surface:F3},{s.AirState.Heat.Core:F3},{math.length(f.Air.Wind):F3},{s.Clearance:F3},{s.Phase}");
                    }
                    if(film) Capture(frame.ToString("D5"),88);
                    else
                    {
                        if(n==(int)(count*(i==4?.24:i==5?.43:i==1?.005:.56))) Capture(Names[i]);
                        if(i==4 && n%30==0) Capture("Descent"+n);
                        if(n==3) Capture("Start"+i);
                        if(n==count-1) Capture("End"+i);
                        if(i==0 && n==8)
                        {
                            view.ProfilePage=true;
                            yield return null;yield return end;
                            Capture("Profile");view.ProfilePage=false;
                        }
                    }
                    if(n%20==0) log.Flush();
                    frame++;
                }
            }
        }


    }
}
#endif

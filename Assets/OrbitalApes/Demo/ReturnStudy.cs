#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Celestial;

namespace OrbitalApes.Demo
{
    public sealed partial class ReturnStudy:MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaReturn") && !Arg("-oaFeel")) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("Return study").AddComponent<ReturnStudy>();
        }
        AurelisView view;
        ProbeFlight Ship=>view.ContactFlight;
        IEnumerator Start()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            QualitySettings.vSyncCount=0;
            Application.runInBackground=true;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.EndTrial();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            if(Arg("-oaFeel")){yield return FeelReview();Application.Quit();yield break;}
            view.RunLaunch();
            view.AutoLaunch();
            view.Clock.SetRate(0);
            if(Arg("-shots") || Arg("-movie") || Arg("-bench"))
            {
                int wait=Arg("-sea")?1920:1680;
                string prefix=Arg("-sea")?"sea":Arg("-bare")?"bare":Arg("-hard")?"hard":"return";
                yield return Film(wait,prefix,Arg("-movie"),Arg("-bench"));
            }
            else Explore();
            Application.Quit();
        }
        void Explore()
        {
            var sim=Ship;
            using var log=new StreamWriter("flight.csv"){AutoFlush=true};
            CelestialSnapshot Date(double t)=>CelestialEphemeris.EvaluateAll(view.Snapshot.System,SimulationInstant.FromSeconds((decimal)t));
            log.WriteLine("wait,t,h,v,phase,pe,fuel,shield,temp,flux,peakG,hull,drogue,main,feet,depth,water,stable,attack,impact,spin");
            for(int wait=0;wait<3000;wait+=240)
            {
                if(wait>0){sim.Rewind();sim.Command(Date(0),sim.Orders,LaunchPhase.Climb);}
                if(!sim.Advance(Date(330),18000) || !sim.CanDrift) throw new Exception("orbit");
                sim.Switch(PhysicsMode.Rails,Date(330));
                sim.Advance(Date(330+wait));
                if(!sim.BeginReturn(Date(330+wait))) throw new Exception("burn");
                for(int i=1;i<3200;i++)
                {
                    if(sim.Recovery.Phase==ReturnPhase.Coast && sim.CanDrift)
                        sim.Switch(PhysicsMode.Rails,CelestialEphemeris.EvaluateAll(view.Snapshot.System,sim.State.Instant));
                    if(!sim.Advance(Date(330+wait+i),110) && sim.SurfaceBlocked){log.WriteLine("BLOCKED");break;}
                    var s=sim.Recovery;
                    if(i%20==0 || i<35 || sim.Clearance<25 || s.Hull.Failed)
                        log.WriteLine($"{wait},{i},{sim.Clearance:F2},{math.length(sim.Local.Velocity):F2},{s.Phase},{sim.CurrentOrbit.Periapsis-1200000:F1},{sim.Motor.Fuel:F1},{s.Shield:F2},{sim.AirState.Heat.Surface:F1},{s.PeakFlux:F0},{s.PeakG:F2},{s.Hull.Damage:F4},{s.Drogue.Stage},{s.Main.Stage},{s.Feet},{s.Depth:F2},{s.Water},{s.Stable:F1},{s.Attack:F1},{s.ImpactEnergy:F0},{math.length(sim.AirState.Spin):F4}");
                    if(s.Hull.Failed || s.Stable>7 || s.ImpactTime>0 && s.Timer-s.ImpactTime>15) break;
                }
            }
        }
    }
}
#endif

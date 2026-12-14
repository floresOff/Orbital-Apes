#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class ProbeReview
    {
        IEnumerator ContactMovie()
        {
            bool shots=Arg("-oaContactShots");
            using var log=new StreamWriter("contacts.csv");
            log.AutoFlush=true;
            log.WriteLine("frame,test,time_s,rate,phase,clearance_m,speed_ms,global_ms,impulse_Ns,tiles,fine,x,y,z,blocked");
            int[] lengths={22,22,18,18,18,32};
            for(int part=0;part<lengths.Length;part++)
            {
                if(v.LabOpen) v.EndTrial();
                v.Clock.SetRate(0);
                v.Clock.Seek(default);
                yield return null;
                v.ProbeFilm=true;
                var type=(LandingTest)part;
                v.RunLanding(type);
                v.Clock.SetRate(0);
                v.CameraPitch=.55f;
                for(int j=0;j<175;j++) yield return null;
                var sim=v.ContactFlight;
                for(int i=0;i<lengths[part]*Fps;i++)
                {
                    float t=i/(float)Fps,u=t/lengths[part];
                    if(i==0) v.Clock.SetRate(part==5?5:1);
                    if(part==3 && i==15) v.Clock.SetRate(5);
                    if(part==5 && i==345) v.Clock.SetRate(1);
                    v.ArcTilt=-.67f+1.55f*u;
                    v.CameraPitch=.27f+.55f*Mathf.SmoothStep(1,0,u);
                    v.Dolly=1.1f+.38f*Mathf.Cos(u*5);
                    if(part==1) v.CameraPitch=.83f;
                    if(part==4)
                    {
                        v.Dolly=Mathf.Exp(12*Mathf.SmoothStep(0,1,Mathf.Min(t,18-t)/7));
                        v.CameraPitch=.42f+Mathf.Sin(Mathf.PI*u);
                    }
                    if(part==5)
                    {
                        v.Dolly=.72f;
                        v.CameraPitch=.65f+Mathf.Sin(Mathf.PI*u)*.8f;
                    }
                    yield return null;
                    yield return end;
                    if(!shots) Capture("f"+frame.ToString("D5"));
                    else if(i%120==60 || i==lengths[part]*Fps-1) Capture(type+"_"+i);
                    if(i%6==0 || sim.Phase==ContactPhase.Impacted)
                    {
                        var p=sim.Local.Position;
                        log.WriteLine($"{frame},{type},{sim.Elapsed:R},{v.Clock.Rate},{sim.Phase},{sim.Clearance:R},{math.length(sim.Local.Velocity):R},{math.length(sim.State.Barycentric.Velocity):R},{math.length(sim.LastImpact.Impulse):R},{v.Ground.Count},{v.Ground.FineCount},{p.x:R},{p.y:R},{p.z:R},{sim.SurfaceBlocked}");
                    }
                    frame++;
                }
            }
        }
    }
}
#endif

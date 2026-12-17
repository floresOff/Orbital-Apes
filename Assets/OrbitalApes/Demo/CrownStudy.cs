#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using UnityEngine;
using OrbitalApes.Celestial;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class VenetsReview
    {
        IEnumerator SettlePort(string label)
        {
            int idle=0;
            var queue=view.elyria.Scheduler;
            double start=Time.realtimeSinceStartupAsDouble;
            while(idle<12){
                yield return null;
                if(Time.realtimeSinceStartupAsDouble-start>28)throw new System.TimeoutException(label);
                idle=queue.Pending==0 && queue.InProgress==null && queue.Staged==0 && queue.Uploads==0?idle+1:0;
            }
            yield return end;
            Shot(label);
            Debug.Log($"Port settled {label} {Time.realtimeSinceStartupAsDouble-start:F2}s");
        }
        IEnumerator ShoreStudy(V target,V ray)
        {
            System.IO.File.WriteAllText("shore.csv","frame,layer,roots,wet,minBed\n");
            view.living.CheckShore("OverviewEarly");
            yield return SettlePort("OverviewStable");
            view.living.CheckShore("OverviewStable");
            view.Center.Cinema.LockExposure=true;
            view.Center.PlantsOn=false;
            yield return Wait(4);
            Shot("WildOnly");
            view.Center.PlantsOn=true;
            Survey(target+ray*140,target,40);
            yield return Wait(8);
            Shot("ShoreEarly");
            view.living.CheckShore("ShoreEarly");
            view.living.ReviewUnmasked=true;
            yield return Wait(2);
            Shot("Unmasked");
            view.living.CheckShore("Unmasked");
            view.living.ReviewUnmasked=false;
            yield return SettlePort("ShoreStable");
            view.living.CheckShore("ShoreStable");
            view.living.DebugOmit=1;
            yield return Wait(4);
            Shot("NoGrass");
            view.living.DebugOmit=0;
        }
        IEnumerator CrownStudy()
        {
            Time.captureFramerate=30;
            view.PortShot(true);
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            yield return Wait(Arg("-brief")?72:215);
            Shot("Venets");
            var target=view.Center.AuditCrown;
            Debug.Log("Crown "+target);
            if(target==V.zero)throw new System.Exception("No audit tree");
            var ray=new V(.34f,.9f,.13f).normalized;
            if(Arg("-coastflight")){
                Time.captureFramerate=24;
                Survey(target+Quaternion.AngleAxis(-28,V.up)*ray*165,target,43);
                yield return SettlePort("Start");
                for(int j=0;j<288;j++){
                    float t=j/287f;
                    float a=Mathf.Lerp(-28,33,Mathf.SmoothStep(0,1,t));
                    Survey(target+Quaternion.AngleAxis(a,V.up)*ray*165,target,43);
                    view.Clock.Seek(SimulationInstant.FromSeconds(-16068m+j/24m));
                    yield return Wait(1);
                    Shot(j.ToString("D5"));
                }
                yield break;
            }
            if(Arg("-shore")){
                yield return ShoreStudy(target,ray);
                yield break;
            }
            if(Arg("-brief")){
                view.Center.Cinema.LockExposure=true;
                foreach(int metres in new[]{18,140,600,1550}){
                    Survey(target+ray*metres,target,40);
                    yield return Wait(35);
                    Shot("Crown"+metres);
                }
                yield break;
            }
            if(Arg("-reel")){
                Time.captureFramerate=15;
                for(int i=0;i<450;i++){
                    if(i<220)view.PortOrbit(29+i*.32f,23,330-i*.62f,new V(20,0,43));
                    else Survey(target+ray*(67+Mathf.Pow((i-220)/229f,1.4f)*1370),target,48);
                    yield return Wait(1);Shot(i.ToString("D5"));
                }
                yield break;
            }
            Survey(Ground(-214,-64,2),Ground(-228,-67,1),66);
            yield return Wait(120);Shot("Verge");
            view.Center.Cinema.LockExposure=true;
            foreach(int d in new[]{10,50,100,250,500,1000,2000,5000,10000,20000}){
                Survey(target+ray*d,target,40);
                yield return Wait(75);
                Shader.SetGlobalFloat("_LegacyGroves",1);yield return Wait(7);Shot("Old"+d);
                Shader.SetGlobalFloat("_LegacyGroves",0);yield return Wait(7);Shot("New"+d);
                Shader.SetGlobalFloat("_GroveControl",1);yield return Wait(5);Shot("Diffuse"+d);
                Shader.SetGlobalFloat("_GroveControl",2);yield return Wait(5);Shot("Clear"+d);
                Shader.SetGlobalFloat("_GroveControl",0);
                view.Weather=0;yield return Wait(5);Shot("Vacuum"+d);
                view.Weather=WeatherLayers.All;
            }
        }
    }
}
#endif

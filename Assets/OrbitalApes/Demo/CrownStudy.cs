#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using UnityEngine;
using OrbitalApes.Celestial;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class VenetsReview
    {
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

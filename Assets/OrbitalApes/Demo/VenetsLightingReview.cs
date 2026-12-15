#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using System.IO;
using OrbitalApes.Celestial;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class VenetsReview
    {
        IEnumerator LightingReview()
        {
            Time.captureFramerate=30;
            var cinema=view.Center.Cinema;
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            yield return Wait(330);Shot("Center");
            cinema.Stage=6;yield return Wait(8);Shot("CenterFixed");cinema.Stage=7;
            view.PortShot(true);yield return Wait(6);Shot("Clean");
            cinema.LockExposure=true;
            using var log=new StreamWriter("Light.csv");
            log.WriteLine("key,seconds,ev,sunY");
            IEnumerator Capture(string label,int frames=18){
                yield return Wait(frames);Shot(label);
                log.WriteLine($"{label},{view.Snapshot.Instant.Total},{cinema.Exposure},{view.Center.SunHeight}");
            }
            if(Arg("-quick"))yield break;
            for(int i=0;i<8;i++){
                cinema.Stage=i;
                yield return Capture("Stage"+i);
            }
            IEnumerator Pair(string label,V eye,V target,float angle)
            {
                Survey(eye,target,angle);
                cinema.Mirrors=false;yield return Capture(label+"Off",78);
                cinema.Mirrors=true;yield return Capture(label);
            }
            yield return Pair("Glass",Ground(-98,-18,15),new V(-132,12,14),45);
            yield return Pair("Metal",Ground(52,-61,32),new V(-5,35,0),49);
            yield return Pair("Ocean",Ground(210,220,53),new V(20,-16,414),54);
            cinema.Wetness=.91f;
            yield return Pair("Road",Ground(46,-52,2.4f),new V(-61,5,-51),61);
            cinema.Wetness=.24f;
            Survey(Ground(14,-46,3),new V(6,4,-21),67);
            cinema.Stage=3;
            cinema.EmitterScale=0;yield return Capture("NoEmit",80);
            cinema.EmitterScale=-1;yield return Capture("RedEmit");
            cinema.EmitterScale=1;yield return Capture("Emit");
            cinema.Stage=4;yield return Capture("Contact");
            cinema.Stage=7;
            Survey(Ground(-214,-64,3.8f),Ground(-228,-67,1),72);
            view.Clock.Seek(SimulationInstant.FromSeconds(-19800m));
            yield return Capture("Morning",110);
            cinema.Stage=5;yield return Capture("NoAir");
            cinema.Stage=6;yield return Capture("Air");
            cinema.Stage=7;
            var eye=Ground(-215,-64,2);
            Survey(eye,eye+view.Center.StarLocal*70,57);
            cinema.Transmission=false;yield return Capture("Opaque",50);
            cinema.Transmission=true;yield return Capture("Transmitted");
            cinema.LockExposure=false;
            Survey(Ground(-209,-38,3),Ground(-229,-11,6),55);
            yield return Capture("Grove",95);
            view.surveyAngle=0;view.Overview();view.PortShot(true);
            foreach(var pair in new[]{("Dawn",-21600),("Noon",-11508),("Sunset",-1400),("Night",4800)}){
                view.Clock.Seek(SimulationInstant.FromSeconds(pair.Item2));
                yield return Capture(pair.Item1,115);
            }
            yield return Pair("Lamps",Ground(46,-52,2.4f),new V(-61,5,-51),61);
            view.surveyAngle=0;
            view.Clock.Seek(SimulationInstant.FromSeconds(-16068m));
            for(int i=0;i<5;i++){
                view.SelectFacility(i);yield return Wait(36);view.EnterFacility();
                yield return Capture("Room"+i,93);
            }
        }
    }
}
#endif

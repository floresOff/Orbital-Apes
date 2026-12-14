#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CaptureCatalogue()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-oaPortraits")<0) return;
            var view=FindAnyObjectByType<AurelisView>();
            view.StartCoroutine(view.PortraitRoll());
        }

        // Real photographs of the Focus renderer. Never used as map geometry.
        IEnumerator PortraitRoll()
        {
            Application.runInBackground=true;
            yield return null;
            hide=true;
            Clock.SetRate(0);
            Clock.Seek(default);
            yield return null;
            int side=Screen.height;
            var frame=new Texture2D(side,side,TextureFormat.RGB24,false);
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter("portrait.csv");
            log.WriteLine("id,seconds,visibility,phase_deg,gain");
            for(int i=0;i<Catalogue.Count;i++)
            {
                string id=Catalogue[i].Id;
                Focus(id,id=="kronos"?6.2:id=="aurelis"?4:2.92);
                if(i!=0)
                {
                    for(int step=0;step<60;step++)
                    {
                        Clock.Seek(SimulationInstant.FromSeconds(step*7200m));
                        yield return null;
                        var source=new StellarLight(Snapshot,Snapshot[i].Position,i);
                        if(source.Visibility<.999) continue;
                        var tangent=math.normalizesafe(math.cross(new double3(0,1,0),source.Direction),new double3(1,0,0));
                        double angle=math.radians(22d);
                        var dir=source.Direction*math.cos(angle)+tangent*math.sin(angle);
                        longitude=(float)math.degrees(math.atan2(dir.x,-dir.z));
                        latitude=(float)math.degrees(math.asin(dir.y));
                        break;
                    }
                }
                // The observer's real automatic exposure updates by wall time, not simulation time.
                double start=Time.realtimeSinceStartupAsDouble;
                int stable=0;
                float previous=Star.Exposure;
                while(stable<10 || Time.realtimeSinceStartupAsDouble-start<1.6)
                {
                    yield return null;
                    float gain=Star.Exposure;
                    stable=Math.Abs(gain-previous)<.00015f*gain?stable+1:0;
                    previous=gain;
                    if(Time.realtimeSinceStartupAsDouble-start>6) break;
                }
                if(i>0)
                {
                    var sun=new StellarLight(Snapshot,Snapshot[i].Position,i);
                    var ray=math.normalize(Eye.Global-Snapshot[i].Position);
                    double phase=math.degrees(math.acos(math.clamp(math.dot(ray,sun.Direction),-1,1)));
                    if(sun.Visibility<.999 || Math.Abs(phase-22)>.01) throw new Exception(id+" is obscured");
                    log.WriteLine(FormattableString.Invariant($"{id},{Snapshot.Instant.Seconds},{sun.Visibility},{phase},{Star.Exposure}"));
                }
                yield return end;
                frame.ReadPixels(new Rect((Screen.width-side)/2,0,side,side),0,0);
                frame.Apply();
                File.WriteAllBytes(id+".jpg",frame.EncodeToJPG(94));
            }
            Destroy(frame);
            Application.Quit();
        }
    }
}
#endif

// Run from the Unity CLI in Play Mode with the Elyria scene active.
using System.Collections;
using System.IO;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

public static class Endurance
{
    public static string Run()
    {
        var rig=Object.FindAnyObjectByType<ElyriaCamera>();
        if (!Application.isPlaying || !rig || rig.planet.Atlas.Mode!=DetailMode.Full)
            throw new System.InvalidOperationException("Start Elyria with full terrain");
        rig.StartCoroutine(Route(rig));
        return "Temp/DetailStress.csv";
    }

    static IEnumerator Route(ElyriaCamera rig)
    {
        const string output="Temp/DetailStress.csv";
        File.WriteAllText(output,"step,seconds,splits,merges,cancelled,longest,leaves,forcedShifts\n");
        var audit=new TreeAudit();
        var p=rig.planet;
        p.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
        var s=p.Scheduler;
        double start=Time.realtimeSinceStartupAsDouble;

        int shifts=0;
        for(int i=0;i<12000;i++)
        {
            var n=AtlasGuide.Ray((i/500)%8);
            double t=math.PI*2*(i%500)/500;
            double3 east=math.normalize(math.cross(n,new double3(0,1,0)));
            rig.Visit(math.normalize(n+.003*math.sin(t)*east+.001*math.cos(t)*math.cross(east,n)),
                math.pow(10,2+math.cos(2*t)),"Stress",18);
            if(i%40==0) { rig.ForceShift(); shifts++; }
            // CLI can enter after LateUpdate. Give the six new roots one
            // complete Tick before comparing renderer flags with visibility.
            if (i==0) yield return null;
            yield return null;
            audit.Check(p.Chunks,s,i%100==0);
            if ((i+1)%500==0)
            {
                double elapsed=Time.realtimeSinceStartupAsDouble-start;
                File.AppendAllText(output,System.FormattableString.Invariant(
                    $"{i+1},{elapsed:F3},{s.Splits},{s.Merges},{s.Cancelled},{audit.Longest},{p.Chunks.Count},{shifts}\n"));
            }
        }
        rig.FramePlanet();
    }
}

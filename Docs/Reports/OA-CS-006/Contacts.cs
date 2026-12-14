// Invoke with Unity CLI from the repository. Writes the contact table into this report.
using UnityEngine;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using System.IO;
using System.Text;
using System;

public static class Contacts
{
    public static object Run()
    {
        var s=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
        int e=s.Index("elyria");
        var data=new StringBuilder("receiver,blocker,site,first,second,peak,innerMinimum,third,last,durationS,maxCovered,starRad,moonRad,separationRad\n");
        void Scan(int receiver,int blocker,string site,double3 offset,long from,long until)
        {
            var solver=new EclipseEventSolver(s,receiver,blocker,offset);
            foreach(var ev in solver.Search(new SimulationInstant(from),new SimulationInstant(until)))
            {
                var p=ev.Peak;
                data.Append(FormattableString.Invariant($"{s[receiver].Id},{s[blocker].Id},{site},{ev.First},{ev.Second},{ev.Maximum},{ev.Closest},{ev.Third},{ev.Last},{ev.Duration:R},{p.Obscuration:R},{p.Star:R},{p.Foreground:R},{p.Separation:R}\n"));
            }
        }
        foreach(string name in new[]{"selena","phobris"})
        {
            int m=s.Index(name);
            Scan(e,m,"centre",default,0,6200000);
            Scan(m,e,"centre",default,-5000,6200000);
            bool sel=name=="selena";
            var v=sel?PlanetAtlas.Direction(171.2384876,24.0111147):PlanetAtlas.Direction(-77.0661822,5.3493713);
            Scan(e,m,"18km",v*1218000,sel?2910000:72000,sel?2920000:81000);
        }
        File.WriteAllText("Docs/Reports/OA-CS-006/Contacts.csv",data.ToString(),new UTF8Encoding(false));
        return data.Length;
    }
}

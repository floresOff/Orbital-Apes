using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Unity.Mathematics;
using UnityEditor;
using OrbitalApes.Planets;

public static class Survey
{
    const double R=PlanetAtlas.ReferenceRadius;
    public static string Run()
    {
        var source=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
        var map=source.WithDetail(DetailMode.Full);
        var bins=new List<double>[9];
        var quiet=new int[9];
        var cuts=new int[9];
        for(int i=0;i<9;i++) bins[i]=new List<double>();
        double Delta(double3 n)=>map.Elevation(n)-source.Elevation(n);
        void Count(int i,double angle,bool cut)
        {
            bins[i].Add(angle);
            if(angle<2) quiet[i]++;
            if(cut) cuts[i]++;
        }
        try
        {
            const int N=600000;
            for(int i=0;i<N;i++)
            {
                double lon=math.frac(i*.618033988749895)*360-180,lat=math.degrees(math.asin((i+.5)*2/N-1));
                var n=PlanetAtlas.Direction(lon,lat);
                int r=source.At(n).Landmass;
                if(r==0) continue;
                double d=map.Sample(n,R,out var normal)-source.Elevation(n);
                double angle=math.degrees(math.acos(math.clamp(math.dot(n,normal),-1,1)));
                double3 e=math.normalize(new double3(-n.z,0,n.x))*(500/R);
                bool Cut(double3 t)=>Delta(math.normalize(n+t))-d>18 && Delta(math.normalize(n-t))-d>18;
                bool cut=Cut(e)||Cut(math.cross(e,n));
                Count(r,angle,cut);
                if(r==4) Count(lon>=111 && lon<=115 && lat>=-26 && lat<=-20?7:8,angle,cut);
            }
            string csv="bin,n,slopeP50,slopeP95,below2deg,cuts18m\n";
            for(int i=1;i<9;i++)
            {
                var a=bins[i]; a.Sort(); int m=a.Count;
                if(m>0) csv+=FormattableString.Invariant($"{i},{m},{a[m/2]:F5},{a[m*95/100]:F5},{quiet[i]},{cuts[i]}\n");
            }
            File.WriteAllText("Temp/Survey"+PlanetAtlas.DetailVersion+".csv",csv);
            return csv;
        }
        finally { UnityEngine.Object.DestroyImmediate(map); }
    }
}
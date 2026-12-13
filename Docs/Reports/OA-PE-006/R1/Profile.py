"""Instrument the original evaluation without changing Assets. Run from repository root."""
from pathlib import Path
import subprocess

def old(file):
    return subprocess.check_output(["git","show","bfa80e5:Assets/OrbitalApes/Planets/"+file+".cs"]).decode("utf8")

source = old("PlanetAtlas").replace("namespace OrbitalApes.Planets","namespace Probe")
source += old("TerrainDetail").replace("using Unity.Mathematics;","").replace("namespace OrbitalApes.Planets","namespace Probe")
source = source.replace(" : ScriptableObject","").replace("CreateInstance<PlanetAtlas>()","new PlanetAtlas()").replace("view.hideFlags=HideFlags.HideAndDontSave;","")

# Preserve an uninstrumented v1 for alternating same-process sample comparisons.
paired = source + """
namespace Probe
{
    static class Pair
    {
        public static double Run()
        {
            var a=UnityEditor.AssetDatabase.LoadAssetAtPath<OrbitalApes.Planets.PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            var old=new PlanetAtlas {map=a.map,checksum=a.checksum,version=a.version,protection=a.protection,
                protectionHash=a.protectionHash}.WithDetail(DetailMode.Full);
            var view=a.WithDetail(OrbitalApes.Planets.DetailMode.Full);
            var xy=new double2[]{
            new(-105,-8),new(-110,8),new(-148.51,9.42),new(-122.56,-5.64),
            new(91,-13),new(76,-12),new(112.53,-23),new(66.55,63.8),
            new(71,62),new(.42,-71.1),new(-15.13,-5.03),new(-96,4.14)
        };
            var points=new double3[xy.Length*4096];
            for(int i=0;i<points.Length;i++)
            {
                var p=xy[i%xy.Length];
                points[i]=PlanetAtlas.Direction(p.x+.04*math.sin(i),p.y+.04*math.cos(i*1.1));
            }
            double sum=0;
            try
            {
                using var w=new System.IO.StreamWriter("Temp/Paired.csv");
                w.WriteLine("round,version,ns_per_normal_and_height");
                for(int i=-1;i<8;i++)
                for(int k=0;k<2;k++)
                {
                    bool legacy=((k+i)&1)==0;
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(legacy)
                    {
                        foreach(var p in points) sum+=old.Sample(p,1200000,out var n)+n.y;
                    }
                    else
                    {
                        foreach(var p in points) sum+=view.Sample(p,1200000,out var n)+n.y;
                    }
                    double ns=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1e9/
                        System.Diagnostics.Stopwatch.Frequency/points.Length;
                    if(i>=0) w.WriteLine(FormattableString.Invariant($"{i},{(legacy?1:2)},{ns:F2}"));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(view); }
            return sum;
        }
    }
}
"""
Path("Temp/Paired.cs").write_text(paired,encoding="utf8")

def insert(at, code):
    global source
    assert source.count(at)==1, at
    source=source.replace(at,code+"\n"+at)

insert("double3 source=p/scale;", "long start=Meter.Now;")
insert("var cell=math.floor(grid);", "long warp=Meter.Now;")
insert("var derivative=new double3", "long dh=Meter.Now;")
insert("return new Field(math.lerp(front", """long end=Meter.Now;
Meter.Add((int)band,end-start);
Meter.Add(8,warp-start); Meter.Add(9,end-dh);""")
insert("Field coast=Blend", "long t=Meter.Now;")
insert("diagnostics=new Vector4", "Meter.Add(10,Meter.Now-t);")
insert("Field change=TerrainDetail", "Meter.Begin=Meter.Now;")
insert("Field mountain=Field", "Meter.Add(11,Meter.Now-Meter.Begin);")
insert("Field green=1-ice", "long mix=Meter.Now; if(incision.H>.5) Meter.cuts++;")
insert("Field delta=strength", "Meter.Add(12,Meter.Now-mix);")
insert("Field rough=green", "mix=Meter.Now;")
insert("return delta;", "Meter.Add(13,Meter.Now-mix);")
insert("normal=math.normalize(n-slope", "long finish=Meter.Now;")
insert("broad=math.normalize(n-", "Meter.Add(14,Meter.Now-finish);")
source+="""
namespace Probe
{
    static class Meter
    {
        public static long Now=>System.Diagnostics.Stopwatch.GetTimestamp();
        public static long Begin,cuts;
        static long[] ns=new long[16],counts=new long[16];
        public static void Add(int i,long t){ ns[i]+=t; counts[i]++; }
        public static int Sections()
        {
            var a=UnityEditor.AssetDatabase.LoadAssetAtPath<OrbitalApes.Planets.PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            var old=new PlanetAtlas {map=a.map,checksum=a.checksum,version=a.version,protection=a.protection,
                protectionHash=a.protectionHash}.WithDetail(DetailMode.Full);
            var view=a.WithDetail(OrbitalApes.Planets.DetailMode.Full);
            var xy=new double2[]{
            new(-105,-8),new(-110,8),new(-148.51,9.42),new(-122.56,-5.64),
            new(91,-13),new(76,-12),new(112.53,-23),new(66.55,63.8),
            new(71,62),new(.42,-71.1),new(-15.13,-5.03),new(-96,4.14)
        };
            try
            {
                using var w=new System.IO.StreamWriter("Temp/Sections.csv");
                w.WriteLine("area,offset_m,canonical,v1,v2");
                for(int i=0;i<xy.Length;i++)
                {
                    var n=PlanetAtlas.Direction(xy[i].x,xy[i].y);
                    var e=math.normalize(new double3(-n.z,0,n.x));
                    for(int j=-120;j<=120;j++)
                    {
                        var dir=math.normalize(n+e*(j/12000d));
                        w.WriteLine(FormattableString.Invariant($"{i},{100*j},{a.Elevation(dir):F3},{old.Elevation(dir):F3},{view.Elevation(dir):F3}"));
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(view); }
            return xy.Length;
        }

        public static object Run()
        {
            var a=UnityEditor.AssetDatabase.LoadAssetAtPath<OrbitalApes.Planets.PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
            var p=new PlanetAtlas {map=a.map,checksum=a.checksum,version=a.version,protection=a.protection,
                protectionHash=a.protectionHash}.WithDetail(DetailMode.Full);
            double sum=0;
            for(int i=0;i<200000;i++)
            {
                double y=(i+.5)*.00001-1,x=i*2.399963229728653;
                var n=new double3(math.cos(x)*math.sqrt(1-y*y),y,math.sin(x)*math.sqrt(1-y*y));
                long t=Now; Add(0,Now-t);
                t=Now;
                sum+=p.Sample(n,1200000,out var normal)+normal.x;
                Add(15,Now-t);
            }
            var labels=new[]{"timer","28700","3870","1730","539","142","37","6.7","warp sin","noise gradient + cos","protection","profile weights","regional mix","fine mix","normal","instrumented pair"};
            string csv="stage,count,mean_ns\\n";
            for(int i=0;i<16;i++)
            {
                double mean=ns[i]*1e9/System.Diagnostics.Stopwatch.Frequency/counts[i];
                csv+=FormattableString.Invariant($"{labels[i]},{counts[i]},{mean:F2}\\n");
            }
            System.IO.File.WriteAllText("Temp/Stages.csv",csv);
            return new {sum,cuts,evaluated=counts[1]};
        }
    }
}
"""
Path("Temp/Bands.cs").write_text(source,encoding="utf8")

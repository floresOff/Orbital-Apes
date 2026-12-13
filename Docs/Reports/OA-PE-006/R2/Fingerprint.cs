using System;
using System.IO;
using System.Text;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;

public static class Fingerprint
{
    // Hash doubles directly (not text or post-quantisation values).
    public static string Run()
    {
        var atlas=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
        var sites=new double2[]{
            new(-105,-8),new(-110,8),new(-148.51,9.42),new(-122.56,-5.64),
            new(91,-13),new(76,-12),new(112.53,-23),new(66.55,63.8),
            new(71,62),new(.42,-71.1),new(-15.13,-5.03),new(-96,4.14)
        };
        var csv=new StringBuilder("style,n,sha256\n");
        foreach(TerrainStyle style in Enum.GetValues(typeof(TerrainStyle)))
        {
            var view=atlas.WithDetail(DetailMode.Full,style:style);
            try
            {
                using var buffer=new MemoryStream();
                using var w=new BinaryWriter(buffer);
                for(int i=0;i<49152;i++)
                {
                    var q=sites[i%sites.Length];
                    var n=i<24576 ? PlanetAtlas.Direction(q.x+.6*math.sin(1.7*i),q.y+.6*math.cos(.85*i))
                        : PlanetAtlas.Direction(i*137.507764,math.degrees(math.asin((i-24575.5)/12288-1)));
                    var h=view.Sample(n,1200000,out var normal,out var info,out var broad,out var rugged);
                    w.Write(h);
                    w.Write(normal.x); w.Write(normal.y); w.Write(normal.z);
                    w.Write(broad.x); w.Write(broad.y); w.Write(broad.z);
                    w.Write(info.x); w.Write(info.y); w.Write(info.z); w.Write(info.w);
                    w.Write(rugged);
                }
                csv.AppendLine($"{style},49152,{PlanetAtlas.Digest(buffer.ToArray())}");
            }
            finally { UnityEngine.Object.DestroyImmediate(view); }
        }
        File.WriteAllText("Temp/Fingerprint.csv",csv.ToString());
        return csv.ToString();
    }
}
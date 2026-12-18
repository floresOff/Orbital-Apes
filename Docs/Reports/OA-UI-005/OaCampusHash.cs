using System;
using System.IO;
using System.Security.Cryptography;
using OrbitalApes.Planets;
using UnityEditor;

public static class OaCampusHash
{
    static string Finish(MemoryStream data) {
        data.Position=0;
        using var sha=SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
    }
    public static string Run() {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating || EditorApplication.isCompiling)return "busy";
        VenetsRelief.Bed(0,0);
        using var data=new MemoryStream(768*768*8);
        using var outp=new BinaryWriter(data);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int z=0;z<768;z++)
           for(int x=0;x<768;x++)
              outp.Write(VenetsRelief.Bed((x-383.5)*7.5,(z-383.5)*7.5));
        double shelf=watch.Elapsed.TotalMilliseconds;
        string terrain=Finish(data);
        data.SetLength(0);
        var random=new Random(12273);
        watch.Restart();
        for(int i=0;i<75000;i++) {
           double x=(random.NextDouble()-.5)*1030, z=(random.NextDouble()-.5)*1030;
           outp.Write(VenetsRelief.Bed(x,z));
           outp.Write(VenetsRelief.Bed(x+.25,z));
           outp.Write(VenetsRelief.Bed(x,z+1));
        }
        double local=watch.Elapsed.TotalMilliseconds;
        return $"shelf {shelf:F3} ms {terrain} local {local:F3} ms {Finish(data)}";
    }
}

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using OrbitalApes.Demo;
using UnityEngine;

public static class OaGroveInventory
{
    static object Field(object obj,string field)=>
        obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).GetValue(obj);

    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Venets first");
        return Hash(UnityEngine.Object.FindAnyObjectByType<AurelisView>().Center);
    }
    public static string Hash(Venets v)
    {
        static string Digest(MemoryStream data){
            using var sha=SHA256.Create();
            data.Position=0;
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        using var field=new MemoryStream(v.Plants*16);
        using var inner=new MemoryStream();
        using var index=new BinaryWriter(field);
        using var yard=new BinaryWriter(inner);
        int total=0,campus=0;
        var cells=(IDictionary)Field(Field(v,"forest"),"cells");
        foreach(var cell in cells.Values){
            foreach(var item in (IEnumerable)Field(cell,"members")){
                int kind=(int)Field(item,"Item1");
                var m=(Matrix4x4)Field(item,"Item2");
                index.Write(kind);
                index.Write(m.m03);index.Write(m.m13);index.Write(m.m23);total++;
                if(m.m03*m.m03+m.m23*m.m23>380*380)continue;
                yard.Write(kind);
                for(int i=0;i<16;i++)yard.Write(m[i]);
                campus++;
            }
        }
        index.Flush();yard.Flush();
        return $"Inventory: species/XYZ {total} {Digest(field)} | full matrix <=380m {campus} {Digest(inner)}";
    }
}

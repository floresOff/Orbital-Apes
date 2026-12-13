using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor.Profiling.Memory.Experimental;

public static class ReadSnapshots
{
    static object Inspect(string build,string point)
    {
        string path=Path.GetFullPath($"Build/R1/{build}/Snapshots/{point}.snap");
        using(var snap=PackedMemorySnapshot.Load(path))
        {
            var objs=snap.nativeObjects;
            uint n=objs.GetNumEntries();
            var names=new string[n];
            var types=new int[n];
            var sizes=new ulong[n];
            var typeNames=new string[snap.nativeTypes.GetNumEntries()];
            snap.nativeTypes.typeName.GetEntries(0,(uint)typeNames.Length,ref typeNames);
            objs.objectName.GetEntries(0,n,ref names);
            objs.nativeTypeArrayIndex.GetEntries(0,n,ref types);
            objs.size.GetEntries(0,n,ref sizes);
            int patches=0,meshes=0;
            ulong patchBytes=0,objectBytes=0;
            for(int i=0;i<n;i++)
            {
                objectBytes+=sizes[i];
                if (typeNames[types[i]]!="Mesh") continue;
                meshes++;
                if (names[i]!="Surface patch") continue;
                patches++;
                patchBytes+=sizes[i];
            }
            return new {build,point,objects=n,meshes,patches,patchBytes,objectBytes,
                nativeAllocations=snap.nativeAllocations.GetNumEntries()};
        }
    }

    public static object Run()
    {
        var result=new List<object>();
        foreach(var build in new[]{"Stress","Reuse"})
        foreach(var point in new[]{"near","released"})
            if(File.Exists($"Build/R1/{build}/Snapshots/{point}.snap")) result.Add(Inspect(build,point));
        return result;
    }
}

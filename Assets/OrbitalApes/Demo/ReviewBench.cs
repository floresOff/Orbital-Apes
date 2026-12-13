#if OA_GEOM_REVIEW && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using OrbitalApes.Planets;
using UnityEngine;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    // Same camera, URP path, stopwatch and diagnostic samples for both builds.
    public sealed partial class AtlasBench
    {
        static readonly double2[] Areas={
            new(-105,-8),new(-110,8),new(-148.51,9.42),new(-122.56,-5.64),
            new(91,-13),new(76,-12),new(112.53,-23),new(66.55,63.8),
            new(71,62),new(.42,-71.1),new(-15.13,-5.03),new(-96,4.14)
        };
        static readonly int[] Bearings={0,65,-55,100,35,0,90,35,75,0,77,180};
        static double3 Ray(int index)=>PlanetAtlas.Direction(Areas[index].x,Areas[index].y);
        static int Revision=>PlanetAtlas.DetailVersion;

        [Serializable] sealed class Recovery
        {
            public string quality,model;
            public double usableMs=-1,centreMs=-1;
            public Row rapid, teleport;
        }
        [Serializable] sealed class Measures
        {
            public List<Recovery> recovery=new();
            public double splitMetres,mergeMetres,splitPixels,mergePixels,morphNs;
            public int splitPoints,mergePoints,retired,retained;
            public double mergeResidualMetres,mergeResidualPixels;
            public string hardware;
        }
        readonly Measures extra=new();
        readonly List<Vector3> coords=new(289);
        readonly List<int> topology=new(1536);
        readonly List<Vector3> changes=new(289);

        // Project to the face chart and interpolate the active triangle, including stitched fans.
        bool Centre(double3 n,out double miss,out int level)
        {
            miss=double.MaxValue;
            level=0;
            for (;level<=16;level++)
            {
                var key=ChunkKey.Locate(n,level,out var uv);
                var tile=Surface.Chunks.Find(key);
                if(tile==null) continue;
                if(!tile.Renderer.enabled) return false;
                tile.Mesh.GetTriangles(topology,0);
                tile.Mesh.GetVertices(coords);
                double2 Point(int k)=>new(k%17,k/17);
                double Cross(double2 a,double2 b)=>a.x*b.y-a.y*b.x;
                for(int i=0;i<topology.Count;i+=3)
                {
                    int a=topology[i],b=topology[i+1],c=topology[i+2];
                    var p=Point(a);
                    var u=Point(b)-p;
                    var v=Point(c)-p;
                    var t=uv*16-p;
                    double x=Cross(t,v)/Cross(u,v),y=Cross(u,t)/Cross(u,v);
                    if(x< -1e-8 || y< -1e-8 || x+y>1.00000001) continue;
                    var pos=tile.Centre+(double3)(float3)coords[a]*(1-x-y)+(double3)(float3)coords[b]*x+
                        (double3)(float3)coords[c]*y;
                    miss=math.abs(math.length(pos)-1200000-Surface.Atlas.Elevation(n));
                    return true;
                }
                return false;
            }
            return false;
        }

        void StartRow(string name)
        {
            frames=0;
            lastSplit=Surface.Scheduler.Splits;
            lastMerge=Surface.Scheduler.Merges;
            row=new Row {model=series.model,view=name};
        }

        IEnumerator Review()
        {
            folder=Path.GetFullPath("Build/GeoResults");
            Directory.CreateDirectory(folder);
            extra.hardware=report.cpu+" / "+report.gpu+" / "+report.api+" / "+report.unity;
            foreach(var preset in new[]{LODPreset.Low,LODPreset.Balanced,LODPreset.High})
            foreach(var mode in new[]{DetailMode.Canonical,DetailMode.Full})
            {
                if(Revision==1 && mode==DetailMode.Canonical) continue;
                Surface.SetDetail(mode,1);
                series=new Series {quality=preset.ToString(),model=mode==DetailMode.Canonical?"Canonical":"V"+Revision};
                var rec=new Recovery {quality=series.quality,model=series.model};
                Micro();
                Surface.SetAutomatic(LODSettings.Preset(preset));
                hud.SetMode(3);
                hud.SetOverlay(false,false);
                guide.Local(2,2);
                yield return Settle(1600);
                for(int i=0;i<80;i++) yield return null;
                yield return Measure(false);
                yield return Measure(true);
                var s=Surface.Scheduler;
                int splits=s.Splits, merges=s.Merges;
                StartRow("Transit");
                while(frames<450) { Observe(6,frames); yield return null; }
                rec.rapid=Finish(splits,merges);
                guide.Local(3,2);
                yield return Settle(1600);
                var n=Ray(2);
                long start=Stopwatch.GetTimestamp();
                splits=s.Splits; merges=s.Merges;
                rig.Visit(n,10,"Teleport");
                StartRow("Teleport");
                int quiet=0;
                while(frames<2100 && quiet<5)
                {
                    yield return null;
                    if(rec.centreMs<0 && Centre(n,out double miss,out int level))
                    {
                        if(rec.usableMs<0 && miss<=5 && level>=8) rec.usableMs=Elapsed(start);
                        if(miss<=1 && level>=12) rec.centreMs=Elapsed(start);
                    }
                    quiet=s.Pending==0 && !s.Busy?quiet+1:0;
                }
                series.recoveryMs=Elapsed(start);
                rec.teleport=Finish(splits,merges);
                series.recoveryFrames=frames;
                series.settled=quiet==5;
                series.depth=s.MaxLevel;
                series.reason=s.Reason;
                if(series.splitSamples>0) series.splitCommitMs/=series.splitSamples;
                if(series.mergeSamples>0) series.mergeCommitMs/=series.mergeSamples;
                results.series.Add(series);
                extra.recovery.Add(rec);
                SaveReview();
            }
            Surface.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
            yield return Comparisons();
            yield return Transitions();
            SaveReview();
            if(Revision>1)
            {
                yield return Stress();
                var retired=new List<Mesh>();
                foreach (var c in Surface.Chunks.Active) retired.Add(c.Mesh);
                for(int j=0;j<Surface.Scheduler.Staged;j++) retired.Add(Surface.Scheduler.Prepared(j).Mesh);
                Surface.SetAtlas(null);
                yield return null;
                yield return null;
                extra.retired=retired.Count;
                foreach(var mesh in retired) if(mesh) extra.retained++;
                SaveReview();
            }
        }

        void SaveReview()
        {
            File.WriteAllText(Path.Combine(folder,$"Run{Revision}.json"),JsonUtility.ToJson(results,true));
            File.WriteAllText(Path.Combine(folder,$"Extra{Revision}.json"),JsonUtility.ToJson(extra,true));
        }

        IEnumerator Comparisons()
        {
            int w=target.width,h=target.height;
            var photo=new Texture2D(w,h,TextureFormat.RGB24,false);
            for(int i=0;i<Areas.Length;i++)
            {
                var sheet=new Texture2D(2*w,h*4,TextureFormat.RGB24,false);
                for(int j=0;j<4;j++)
                {
                    rig.Visit(Ray(i),AtlasGuide.Clearances[j],"Survey",j==0?42:j==1?21:12);
                    rig.transform.rotation=Quaternion.AngleAxis(Bearings[i],(Vector3)(float3)Ray(i))*rig.transform.rotation;
                    yield return Settle(2000);
                    yield return new WaitForSecondsRealtime(.22f);
                    results.shots.Add($"{i}/{j} {waiting} {Surface.Scheduler.Reason} L{Surface.Scheduler.MaxLevel}");
                    var old=RenderTexture.active;
                    RenderTexture.active=target;
                    string path=Path.Combine(folder,$"Raw{i}-{j}.rgb");
                    if(Revision==1)
                    {
                        photo.ReadPixels(new Rect(0,0,w,h),0,0,false);
                        File.WriteAllBytes(path,photo.GetRawTextureData());
                    }
                    else
                    {
                        photo.LoadRawTextureData(File.ReadAllBytes(path));
                        sheet.SetPixels32(0,(3-j)*h,w,h,photo.GetPixels32());
                        sheet.ReadPixels(new Rect(0,0,w,h),w,(3-j)*h,false);
                    }
                    RenderTexture.active=old;
                }
                if(Revision>1) File.WriteAllBytes(Path.Combine(folder,$"Area{i:00}.jpg"),sheet.EncodeToJPG(90));
                Destroy(sheet);
                SaveReview();
            }
            Destroy(photo);
        }

        // Cache endpoint projections for the previous frame. Recompute the
        // projection with a frozen camera (no camera-motion term in the result).
        MaterialPropertyBlock style;
        struct Span { public double metres,pixels,leftM,leftPx; public int points; }
        Span Difference(PlanetChunk c)
        {
            c.Mesh.GetVertices(coords);
            c.Mesh.GetUVs(2,changes);
            var outcome=new Span();
            c.Renderer.GetPropertyBlock(style);
            float weight=style.GetFloat("_MergeWeight");
            for(int k=0;k<coords.Count;k++)
            {
                var d=changes[k];
                if (d.sqrMagnitude==0) continue;
                var a=c.Renderer.transform.TransformPoint(coords[k]);
                var b=a+c.Renderer.transform.TransformVector(d);
                var p=survey.WorldToViewportPoint(a);
                var q=survey.WorldToViewportPoint(b);
                if (p.z<=0 || q.z<=0 || p.x<0 || p.y<0 || p.x>1 || p.y>1) continue;
                outcome.metres=Math.Max(outcome.metres,d.magnitude);
                outcome.pixels=Math.Max(outcome.pixels,math.length(new double2((q.x-p.x)*1280,(q.y-p.y)*720)));
                var mid=survey.WorldToViewportPoint(Vector3.Lerp(a,b,weight));
                outcome.leftM=Math.Max(outcome.leftM,(1-weight)*d.magnitude);
                outcome.leftPx=Math.Max(outcome.leftPx,math.length(new double2((q.x-mid.x)*1280,(q.y-mid.y)*720)));
                outcome.points++;
            }
            return outcome;
        }

        IEnumerator Transitions()
        {
            style=new MaterialPropertyBlock();
            var s=Surface.Scheduler;
            var known=new HashSet<ChunkKey>();
            var before=new Dictionary<ChunkKey,Span>();
            guide.Local(2,2);
            yield return Settle(1800);
            foreach(var c in Surface.Chunks.Active) known.Add(c.Key);
            var b=new ChunkGenerator.Builder(ChunkKey.Locate(Ray(5),12,out _),1200000,16,Surface.Atlas);
            while (!b.Complete) b.Row();
            var method=typeof(ChunkGenerator.Builder).GetMethod("ParentOffsets",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var run=(Action)Delegate.CreateDelegate(typeof(Action),b,method);
            run();
            long start=Stopwatch.GetTimestamp();
            for(int k=0;k<4096;k++) run();
            extra.morphNs=Elapsed(start)*1e6/4096;
            for(int frame=0;frame<1000;frame++)
            {
                double f=math.min(1,math.min(frame,999-frame)/360d);
                rig.Visit(Ray(5),math.pow(10,2+2.35*f),"LOD",32);
                int splits=s.Splits, merges=s.Merges;
                before.Clear();
                foreach(var c in Surface.Chunks.Active)
                    if(c.Key.Level>0 && c.Renderer.enabled && s.Tree.Find(c.Key.Parent).WantsMerge(s.Settings)
                        && s.Tree.CanMerge(s.Tree.Find(c.Key.Parent)))
                        before.Add(c.Key,Difference(c));
                yield return null;
                if(s.Splits!=splits)
                {
                    foreach(var c in Surface.Chunks.Active)
                    {
                        if(known.Contains(c.Key)) continue;
                        var v=Difference(c);
                        extra.splitPoints+=v.points;
                        extra.splitMetres=Math.Max(extra.splitMetres,v.metres);
                        extra.splitPixels=Math.Max(extra.splitPixels,v.pixels);
                    }
                }
                if(s.Merges!=merges)
                {
                    foreach(var kv in before)
                    {
                        if(Surface.Chunks.Find(kv.Key)!=null) continue;
                        extra.mergePoints+=kv.Value.points;
                        extra.mergeResidualMetres=Math.Max(extra.mergeResidualMetres,kv.Value.leftM);
                        extra.mergeResidualPixels=Math.Max(extra.mergeResidualPixels,kv.Value.leftPx);
                        extra.mergeMetres=Math.Max(extra.mergeMetres,kv.Value.metres);
                        extra.mergePixels=Math.Max(extra.mergePixels,kv.Value.pixels);
                    }
                }
                known.Clear();
                foreach(var c in Surface.Chunks.Active) known.Add(c.Key);
            }
        }
    }
}
#endif

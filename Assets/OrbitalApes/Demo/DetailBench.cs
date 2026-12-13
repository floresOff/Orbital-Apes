#if OA_DETAIL_BENCH && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using OrbitalApes.Planets;
using UnityEngine;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    // Review build only. One render path, camera and timeline for both surfaces.
    public sealed partial class AtlasBench
    {
        [Serializable] class Series
        {
            public string quality, model;
            public Row ground, traverse;
            public double elevationNs, normalNs, cpuChunkMs, rebuild96Ms, recoveryMs, splitCommitMs, mergeCommitMs;
            public int recoveryFrames, depth, splitSamples, mergeSamples;
            public long alloc, maskBytes;
            public bool settled;
            public string reason;
            public double checksum;
        }

        [Serializable] class Results
        {
            public List<Series> series=new();
            public List<string> shots=new();
            public int audited, splits, merges, cancellations, longest, shifts;
            public double stressSeconds;
            public string failure;
        }

        readonly Results results=new();
        int lastSplit,lastMerge;
        Series series;
        PlanetSurface Surface=>rig.planet;
        static double Elapsed(long start)=>(Stopwatch.GetTimestamp()-start)*1000d/Stopwatch.Frequency;

        void TrackCommit(ChunkScheduler lod)
        {
            if (lod.Splits!=lastSplit) { series.splitCommitMs+=lod.CommitMs; series.splitSamples++; }
            if (lod.Merges!=lastMerge) { series.mergeCommitMs+=lod.CommitMs; series.mergeSamples++; }
            lastSplit=lod.Splits;
            lastMerge=lod.Merges;
        }

        void Micro()
        {
            var atlas=Surface.Atlas;
            series.maskBytes=atlas.protection.Length;
            var directions=new double3[4096];
            for (int i=0;i<4096;i++)
            {
                var n=AtlasGuide.Ray(i%8);
                directions[i]=math.normalize(n+new double3(i*.00000021,0,i*.00000013));
                series.checksum+=atlas.Elevation(directions[i]);
            }
            const int count=65536;
            var start=Stopwatch.GetTimestamp();
            long memory=GC.GetAllocatedBytesForCurrentThread();
            for (int i=0;i<count;i++) series.checksum+=atlas.Elevation(directions[i%4096]);
            series.elevationNs=Elapsed(start)*1e6/count;
            start=Stopwatch.GetTimestamp();
            for (int i=0;i<count;i++)
                series.checksum+=atlas.Sample(directions[i%4096],1200000,out var normal)+normal.y;
            series.normalNs=Elapsed(start)*1e6/count;
            series.alloc=GC.GetAllocatedBytesForCurrentThread()-memory;
            start=Stopwatch.GetTimestamp();
            for (int i=0;i<96;i++)
            {
                var key=ChunkKey.Locate(directions[i],14,out _);
                var b=new ChunkGenerator.Builder(key,1200000,16,atlas);
                while (!b.Complete) b.Row();
                series.checksum+=b.Data.Positions[110].x;
            }
            series.cpuChunkMs=Elapsed(start)/96;
            start=Stopwatch.GetTimestamp();
            Surface.SetChunks(2,16);
            series.rebuild96Ms=Elapsed(start);
        }

        int waiting;
        bool settled;
        IEnumerator Settle(int limit)
        {
            int quiet=0;
            waiting=0;
            while (waiting<limit && quiet<5)
            {
                yield return null;
                waiting++;
                var s=Surface.Scheduler;
                quiet=s.Busy || s.Pending>0 ? 0 : quiet+1;
            }
            settled=quiet==5;
        }

        void Move(int frame,int leg)
        {
            int region=leg%8;
            var n=AtlasGuide.Ray(region);
            var east=math.normalize(math.cross(n,new double3(0,1,0)));
            double f=frame/750d;
            double offset=math.sin(6.28318530718*f)*.005;
            rig.Visit(math.normalize(n+offset*east),math.pow(10,2+math.cos(12.56637061436*f)),"Traverse",24);
        }

        IEnumerator Measure(bool moving)
        {
            var s=Surface.Scheduler;
            lastSplit=s.Splits;
            lastMerge=s.Merges;
            int splits=lastSplit,merges=lastMerge;
            frames=0;
            row=new Row { model=series.model,view=moving?"Urai to Anara":"Urai 100 m" };
            while (frames<(moving?1500:300))
            {
                if (moving) Move(frames%750,2+frames/750);
                yield return null;
            }
            if (moving) series.traverse=Finish(splits,merges);
            else series.ground=Finish(splits,merges);
        }

        void Save() => File.WriteAllText(Path.Combine(folder,"Detail.json"),JsonUtility.ToJson(results,true));

        IEnumerator DetailRun()
        {
            foreach (var preset in new[]{LODPreset.Low,LODPreset.Balanced,LODPreset.High})
            foreach (var mode in new[]{DetailMode.Canonical,DetailMode.Full})
            {
                Surface.SetDetail(mode,1);
                series=new Series {quality=preset.ToString(),model=mode.ToString()};
                Micro();
                Surface.SetAutomatic(LODSettings.Preset(preset));
                hud.SetMode(3);
                hud.SetOverlay(false,false);
                guide.Local(2,2);
                yield return Settle(1200);
                for (int i=0;i<80;i++) yield return null;
                yield return Measure(false);
                yield return Measure(true);
                if (series.splitSamples>0) series.splitCommitMs/=series.splitSamples;
                if (series.mergeSamples>0) series.mergeCommitMs/=series.mergeSamples;
                var start=Stopwatch.GetTimestamp();
                guide.Local(0,3);
                yield return Settle(1500);
                series.recoveryFrames=waiting;
                series.recoveryMs=Elapsed(start);
                series.depth=Surface.Scheduler.MaxLevel;
                series.reason=Surface.Scheduler.Reason;
                series.settled=settled;
                results.series.Add(series);
                Save();
            }
            report.runs=Array.Empty<Row>();
            File.WriteAllText(Path.Combine(folder,"Hardware.json"),JsonUtility.ToJson(report,true));
            Surface.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
            yield return Stress();
            yield return Photos();
        }

        IEnumerator Stress()
        {
            var audit=new TreeAudit();
            var scheduler=Surface.Scheduler;
            long start=Stopwatch.GetTimestamp();
            for (int i=0;i<6000;i++)
            {
                Move(i%750,i/750);
                if (i%60==0) { rig.ForceShift(); results.shifts++; }
                yield return null;
                try
                {
                    audit.Check(Surface.Chunks,scheduler,i%60==0);
                    results.audited++;
                }
                catch(Exception e)
                {
                    results.failure=e.ToString();
                    break;
                }
            }
            results.stressSeconds=Elapsed(start)*.001;
            results.longest=audit.Longest;
            results.splits=scheduler.Splits;
            results.merges=scheduler.Merges;
            results.cancellations=scheduler.Cancelled;
            Save();
        }

        IEnumerator Photos()
        {
            int w=target.width,h=target.height;
            for (int i=0;i<8;i++)
            {
                var sheet=new Texture2D(w*2,h*4,TextureFormat.RGB24,false);
                for (int col=0;col<2;col++)
                {
                    Surface.SetDetail(col==0?DetailMode.Canonical:DetailMode.Full,1);
                    hud.SetMode(3);
                    hud.SetOverlay(false,false);
                    for (int j=0;j<4;j++)
                    {
                        guide.Local(i,j);
                        yield return Settle(1000);
                        yield return new WaitForSecondsRealtime(.18f);
                        var s=Surface.Scheduler;
                        results.shots.Add($"{i}/{col}/{j} {waiting} {s.Reason} L{s.MaxLevel}");
                        var old=RenderTexture.active;
                        RenderTexture.active=target;
                        sheet.ReadPixels(new Rect(0,0,w,h),col*w,(3-j)*h,false);
                        RenderTexture.active=old;
                    }
                }
                File.WriteAllBytes(Path.Combine(folder,$"Region{i}.jpg"),sheet.EncodeToJPG(88));
                Destroy(sheet);
                Save();
            }
        }
    }
}
#endif

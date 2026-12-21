using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // One suit recorder. An observation can be transmitted, physical samples still
    // have to make it home. The archive owns credit and de-duplicates by topic.
    [Serializable]
    public sealed class FieldBag
    {
        public const int Limit=12;
        public int format=1;
        public string flight=Guid.NewGuid().ToString("N");
        public CrewExcursion walk;
        public List<ScienceReading> data=new();
        public int stowed;
        public K tool=K.Gravimeter;
        public double yaw,pitch,range;
        static readonly VehiclePart[] Radio={new(){kind=K.Whip,id=1}};
        public static Downlink Link(in ScienceSite site,double3 station)=>new(site,station,Radio);
        public static bool Meter(K kind)=>kind is K.Gravimeter or K.Barometer or K.Thermometer or K.VacuumGauge;

        public bool Measure(in ScienceSite site,in Survey survey,bool sample)
        {
            var k=sample?K.Sampler:tool;
            if(data.Count>=Limit || !sample && !Meter(k) || site.Blocked(k,survey.Valid)!=null ||
               sample && !survey.Valid)return false;
            var r=ScienceReading.Measure(k,site,survey);
            r.flight=flight;
            r.id=Guid.NewGuid().ToString("N");
            if(!Experiment.Valid(r))return false;
            data.Add(r);
            return true;
        }

        public int Pending(ResearchArchive archive)
        {
            int n=0;
            foreach(var r in data)if(archive.Lookup(r.id)==null)n++;
            return n;
        }

        public bool sending;
        public string packet;
        public double uploaded;
        public bool Transmit(ResearchArchive archive,in Downlink radio,double seconds)
        {
            if(!sending || radio.State!=LinkState.Ready || walk.energy<=0 || seconds<=0)return false;
            bool posted=false;
            foreach(var r in data)
            {
                if(archive.Lookup(r.id)!=null)continue;
                if(packet!=r.id){packet=r.id;uploaded=0;}
                var size=Experiment.For(r.kind).KiB;
                var dt=math.min(math.min(seconds,walk.energy*3600/radio.Watts),(size-uploaded)/radio.Rate);
                walk.energy=math.max(0,walk.energy-dt*radio.Watts/3600);
                seconds-=dt;
                uploaded+=dt*radio.Rate;
                if(uploaded+1e-8<size)return posted;
                if(!archive.Receive(r,false)){sending=false;return posted;}
                posted=true;
                packet=null;
                uploaded=0;
            }
            sending=false;
            return posted;
        }

        public bool Deliver(ResearchArchive archive)
        {
            // Recover only the closed stack, never a sample still in a glove.
            if(stowed<=0)return false;
            for(int i=0;i<stowed;i++)if(!archive.Receive(data[i],true))return false;
            data.RemoveRange(0,stowed);
            sending=false;packet=null;uploaded=0;
            stowed=0;
            return true;
        }

        public string Encode()=>JsonUtility.ToJson(this);

        public static FieldBag Decode(string json,SimulationInstant launch,SimulationInstant now,string world)
        {
            if(string.IsNullOrEmpty(json))return null;
            var pack=JsonUtility.FromJson<FieldBag>(json);
            if(pack==null || pack.format!=1 || !Guid.TryParseExact(pack.flight,"N",out _) ||
               !Meter(pack.tool) || pack.data==null || pack.data.Count>Limit || (uint)pack.stowed>pack.data.Count ||
               !(math.abs(pack.yaw)<=360 && math.abs(pack.pitch)<=90 && pack.range>=0 && pack.range<=18))
                throw new ArgumentException("Повреждён ранец");
            var known=new HashSet<string>();
            foreach(var r in pack.data)
                if(!Experiment.Valid(r) || r.body!=world || r.flight!=pack.flight || !known.Add(r.id) ||
                   !Meter(r.kind) && r.kind!=K.Sampler || r.Instant.Total<launch.Total || r.Instant.Total>now.Total)
                    throw new ArgumentException("Повреждён полевой журнал");
            var packet=pack.data.Find(r=>r.id==pack.packet);
            if(!(pack.uploaded>=0 && pack.uploaded<=(packet==null?0:Experiment.For(packet.kind).KiB)))
                throw new ArgumentException("Повреждён пакет данных");
            return pack;
        }
    }
}

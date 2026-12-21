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
        // Missing on earlier saves. Keep their ladder endpoints until the next EVA.
        public bool bridge;
        public List<ScienceReading> data=new();
        public int stowed;
        public K tool=K.Gravimeter;
        public double yaw,pitch,range;
        static readonly VehiclePart[] Radio={new(){kind=K.Whip,id=1}};
        public static Downlink Link(in ScienceSite site,double3 station)=>new(site,station,Radio);
        public static bool Meter(K kind)=>kind is K.Gravimeter or K.Barometer or K.Thermometer or K.VacuumGauge;

        public bool Pair(in ScienceSite site,in Survey survey,FieldTask task)
        {
            if(CrewExcursion.Required(task)==0 || data.Count+2>Limit)return false;
            bool geology=task==FieldTask.Strata;
            var first=Observe(site,survey,geology?K.Sampler:K.Barometer);
            if(first==null)return false;
            var second=Observe(site,survey,geology?K.Gravimeter:K.Thermometer);
            if(second==null)return false;
            data.Add(first);
            data.Add(second);
            return true;
        }

        // Paired acquisitions are adjacent, share an exact clock tick + site,
        // and still have independent radio delivery and archive identifiers.
        public ScienceReading Companion(int index)
        {
            if((uint)index>=data.Count)return null;
            var here=data[index];
            int peer=index+(here.kind is K.Sampler or K.Barometer?1:-1);
            if((uint)peer>=data.Count)return null;
            var there=data[peer];
            if(here.flight!=there.flight || here.body!=there.body || !here.Instant.Equals(there.Instant) ||
                here.latitude!=there.latitude || here.longitude!=there.longitude)return null;
            return (here.kind,there.kind) switch{
                (K.Sampler,K.Gravimeter) or (K.Gravimeter,K.Sampler) or
                (K.Barometer,K.Thermometer) or (K.Thermometer,K.Barometer)=>there,_=>null};
        }

        public bool Measure(in ScienceSite site,in Survey survey,bool sample)
        {
            if(data.Count>=Limit || !sample && !Meter(tool))return false;
            var reading=Observe(site,survey,sample?K.Sampler:tool);
            if(reading==null)return false;
            data.Add(reading);
            return true;
        }

        ScienceReading Observe(in ScienceSite site,in Survey survey,K kind)
        {
            if(site.Blocked(kind,survey.Valid)!=null || kind==K.Sampler && !survey.Valid)return null;
            var reading=ScienceReading.Measure(kind,site,survey);
            reading.flight=flight;
            reading.id=Guid.NewGuid().ToString("N");
            return Experiment.Valid(reading)?reading:null;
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

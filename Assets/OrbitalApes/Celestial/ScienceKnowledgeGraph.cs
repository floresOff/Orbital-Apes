using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    [Flags] public enum Discipline
    {
        Geology=1,Astronomy=2,Chemistry=4,Biology=8,Physics=16,Planetology=32,Engineering=64,Computing=128
    }

    public enum Inquiry
    {
        Density, Uniform, Scale, Gas, Habitat, Gravity, Disk, Diameter, Sample, Transect,
        Field, Polarity, Telemetry, Economy, Layers
    }
    public enum NodeKind { Observation, Lead, Hypothesis, Experiment, Knowledge, Application }
    public enum Verdict { Open, Confirmed, Refuted }
    [Flags] public enum EngineeringCapability { None=0, PacketCoding=1, LowPower=2 }

    // One bucket per instrument and world (and optical target or material).
    // Only keep representative evidence. Raw readings stay in ResearchArchive.
    public sealed class Evidence
    {
        public readonly ScienceReading First;
        public ScienceReading Low {get;private set;}
        public ScienceReading High {get;private set;}
        public ScienceReading Minimum {get;private set;}
        public ScienceReading Maximum {get;private set;}
        public bool Material {get;private set;}
        public int Received {get;private set;}
        public int Analyzed {get;private set;}
        readonly Dictionary<int,ScienceReading> samples=new();
        public IEnumerable<ScienceReading> Samples=>samples.Values;
        public int Coverage=>samples.Count;
        public double Span=>High==null?0:Axis(High)-Axis(Low);
        public static double Axis(ScienceReading r)=>r.kind==K.Telescope?r.range:r.altitude;
        public static int Sector(ScienceReading r)=>(int)Math.Floor((r.longitude+195)/30)%12;
        public static int Cell(ScienceReading r)=>r.kind switch
        {
            K.Magnetometer=>Sector(r),
            K.Telescope=>(int)Math.Floor(Math.Log(r.range)*1000),
            K.Sampler=>Math.Min(35,(int)((r.latitude+90)/5))*72+(int)Math.Floor((r.longitude+182.5)/5)%72,
            _=>(int)Math.Floor(Math.Min(1e8,r.altitude/1000))
        };

        internal Evidence(ScienceReading r)=>First=r;

        internal void Include(Finding f,bool study,bool upgrade)
        {
            var r=f.Data;
            if(!study){if(!upgrade)Received++;return;}
            if(r.Physical && !f.Material)return;
            Material|=f.Material;
            Analyzed++;
            if(r.kind==K.Magnetometer && (r.altitude<90000 || r.altitude>450000 || r.third<75))return;
            if(r.kind==K.Densimeter && (r.value<=0 || r.third<=0 || r.aux<=0))return;
            if(r.kind==K.Telescope && (r.value<=0 || r.value>=180))return;
            int cell=Cell(r);
            if(!samples.TryGetValue(cell,out var prior) || r.kind==K.Magnetometer && r.third>prior.third)
                samples[cell]=r;
            if(Low==null || Axis(r)<Axis(Low))Low=r;
            if(High==null || Axis(r)>Axis(High))High=r;
            if(Minimum==null || r.aux<Minimum.aux)Minimum=r;
            if(Maximum==null || r.aux>Maximum.aux)Maximum=r;
        }
    }

    // Program nodes form a sparse DAG. Each carries its source and prerequisite edges.
    // Key strings are durable ids. Labels, translations and display order aren't.
    public sealed class Discovery
    {
        public readonly string Id;
        public readonly Inquiry Kind;
        public readonly Evidence Source;
        public readonly Discovery Parent,Other;
        public readonly Discipline Fields;
        public readonly string Title,Question,Conditions;
        public readonly EngineeringCapability Grants;
        public Verdict Result {get;internal set;}
        public string Conclusion {get;internal set;}
        public bool Resolved=>Result!=Verdict.Open;
        public bool Ready=>!Resolved && ScienceDefinitions.Ready(this);
        public NodeKind State=>Resolved?(Grants!=0?NodeKind.Application:NodeKind.Knowledge):
            Ready?NodeKind.Experiment:Source.Analyzed>0 || Parent!=null?NodeKind.Hypothesis:NodeKind.Lead;
        public string Progress=>ScienceDefinitions.Progress(this);
        public string Subject=>string.IsNullOrEmpty(Source.First.targetName)?Source.First.name:Source.First.targetName;
        public ScienceReading WitnessA {get;private set;}
        public ScienceReading WitnessB {get;private set;}
        public string TestedRange {get;private set;}

        public (ScienceReading,ScienceReading) Witnesses()
        {
            if(WitnessA!=null)return (WitnessA,WitnessB);
            if(Kind==Inquiry.Polarity)return (Source.Minimum??Source.First,Source.Maximum);
            if(Kind==Inquiry.Field && Source.Coverage>0)
            {
                ScienceReading low=null,high=null;
                foreach(var sample in Source.Samples)
                {
                    if(low==null || low.value>sample.value)low=sample;
                    if(high==null || high.value<sample.value)high=sample;
                }
                return (low,high);
            }
            if(Kind==Inquiry.Transect && ScienceDefinitions.Pair(Source,out var x,out var y))return (x,y);
            if(Other!=null)return (Source.Low,Other.Source.Low);
            return (Source.Low??Source.First,Source.High);
        }

        internal void Pin()
        {
            (WitnessA,WitnessB)=Witnesses();
            TestedRange=Progress;
        }

        internal Discovery(string id,Inquiry kind,Evidence source,Discovery parent,Discovery other)
        {
            Id=id;Kind=kind;Source=source;Parent=parent;Other=other;
            (Fields,Title,Question,Conditions,Grants)=ScienceDefinitions.Describe(kind,source.First);
        }
    }

    public sealed class ScienceKnowledgeGraph
    {
        readonly Dictionary<string,Evidence> buckets=new();
        readonly List<Discovery> programs=new();
        readonly Dictionary<string,Discovery> index=new();
        public IReadOnlyList<Discovery> Programs=>programs;
        public Discovery Active {get;private set;}
        public int Revision {get;private set;}
        public int Reviewed {get;private set;}
        public EngineeringCapability Capabilities {get;private set;}
        public Discovery Find(string id)=>id!=null && index.TryGetValue(id,out var d)?d:null;

        public static string Key(ScienceReading r)=>r.body+"/"+r.kind+"/"+(r.Physical?r.mode.ToString():r.target??"");

        internal void Record(Finding f,bool study,bool upgrade=false)
        {
            var r=f.Data;
            string key=Key(r);
            if(!buckets.TryGetValue(key,out var bucket))
            {
                buckets[key]=bucket=new Evidence(r);
                foreach(var kind in ScienceDefinitions.Leads(r))Add(kind,bucket);
            }
            bucket.Include(f,study,upgrade);
            Revision++;
        }

        void Add(Inquiry kind,Evidence source,Discovery parent=null,Discovery other=null)
        {
            string key=Key(source.First)+"/"+kind;
            if(!index.ContainsKey(key))
            {
                var node=new Discovery(key,kind,source,parent,other);
                index.Add(key,node);
                programs.Add(node);
            }
        }

        internal void Choose(Discovery node){Active=node;Revision++;}

        internal void Test(Discovery node)
        {
            var (pass,summary)=ScienceDefinitions.Test(node);
            node.Pin();
            node.Result=pass?Verdict.Confirmed:Verdict.Refuted;
            node.Conclusion=summary;
            Reviewed++;
            Revision++;
            var evidence=node.Source;
            if(!pass)
            {
                if(node.Kind==Inquiry.Scale)Add(Inquiry.Layers,evidence,node);
                if(node.Kind==Inquiry.Sample)Add(Inquiry.Transect,evidence,node);
                return;
            }
            Capabilities|=node.Grants;
            switch(node.Kind)
            {
                case Inquiry.Density:
                    Add(Inquiry.Scale,evidence,node);
                    Add(Inquiry.Gas,evidence,node);
                    break;
                case Inquiry.Gas:
                    Add(Inquiry.Habitat,evidence,node);
                    break;
                case Inquiry.Sample:Add(Inquiry.Transect,evidence,node);break;
                case Inquiry.Disk:Add(Inquiry.Diameter,evidence,node);break;
                case Inquiry.Field:Add(Inquiry.Polarity,evidence,node);break;
            }
            if(node.Kind is Inquiry.Gravity or Inquiry.Diameter or Inquiry.Scale or Inquiry.Layers)
                Add(Inquiry.Telemetry,evidence,node);
            // Any two independent, positive methods on the same world suffice.
            if(node.Kind is Inquiry.Density or Inquiry.Gravity or Inquiry.Disk or Inquiry.Field)
                foreach(var other in programs)
                    if(other!=node && other.Result==Verdict.Confirmed &&
                       other.Source.First.body==evidence.First.body && other.Source.First.kind!=evidence.First.kind &&
                       other.Kind is Inquiry.Density or Inquiry.Gravity or Inquiry.Disk or Inquiry.Field)
                    {
                        Add(Inquiry.Economy,evidence,node,other);
                        break;
                    }
        }
    }
}

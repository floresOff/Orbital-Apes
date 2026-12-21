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
        Field, Polarity, Telemetry, Economy, Layers, MaxLoads, ThermalLag, RepeatProfile, Sunlight
    }
    public enum NodeKind { Observation, Lead, Hypothesis, Experiment, Knowledge, Application }
    public enum Verdict { Open, Confirmed, Refuted }
    [Flags] public enum EngineeringCapability { None=0, PacketCoding=1, LowPower=2, ReceiverArray=4 }

    // One bucket per instrument and world (and optical target or material).
    // Only keep representative evidence. Raw readings stay in ResearchArchive.
    public sealed class Evidence
    {
        public ScienceReading First {get;internal set;}
        internal bool HasLead;
        internal FlightLoads Loads;
        internal HashSet<string> DensityFlights;
        internal Discovery Replication;
        public ScienceReading Low {get;private set;}
        public ScienceReading High {get;private set;}
        public bool Material {get;private set;}
        public int Received {get;private set;}
        public int Analyzed {get;private set;}
        readonly Dictionary<int,ScienceReading> samples=new();
        public IEnumerable<ScienceReading> Samples=>samples.Values;
        public int Coverage=>samples.Count;
        public double Span=>High==null?0:Axis(High)-Axis(Low);
        public static double Axis(ScienceReading r)=>r.kind==K.Telescope?r.range:r.kind==K.Radiometer?r.third:r.altitude;
        public static int Sector(ScienceReading r)=>(int)Math.Floor((r.longitude+195)/30)%12;
        public static int Cell(ScienceReading r)=>r.kind switch
        {
            K.Magnetometer=>Sector(r),
            K.Telescope=>(int)Math.Floor(Math.Log(r.range)*1000),
            K.Radiometer=>(int)Math.Floor(r.third/10),
            K.Sampler=>Math.Min(35,(int)((r.latitude+90)/5))*72+(int)Math.Floor((r.longitude+182.5)/5)%72,
            _=>(int)Math.Floor(Math.Min(1e8,r.altitude/1000))
        };

        internal Evidence(ScienceReading r)=>First=r;
        internal static bool ValidFlux(ScienceReading r)=>r.aux>0 && r.value>=0 && r.third>=0 && r.third<=100 &&
            Math.Abs(r.value-r.aux*r.third/100)<Math.Max(1e-6,r.aux*1e-6);

        internal void Include(Finding f,bool study,bool upgrade)
        {
            var r=f.Data;
            if(!study)
            {
                if(!upgrade)Received++;
                if(r.kind==K.Densimeter)(DensityFlights??=new()).Add(r.flight);
                return;
            }
            if(r.Physical && (!r.surveyed || !f.Material))return;
            if(r.kind==K.Gravimeter && (r.aux<=0 || r.value<=0))return;
            Material|=f.Material;
            Analyzed++;
            if(r.kind==K.Magnetometer && !r.UsableField)return;
            if(r.kind==K.Densimeter && (r.value<=0 || r.third<=0 || r.aux<=0))return;
            if(r.kind==K.Telescope && (r.value<=0 || r.value>=180))return;
            if(r.kind==K.Radiometer && !ValidFlux(r))return;
            if(Replication is { Resolved:false })Replication.Forecast.Include(r);
            int cell=Cell(r);
            if(!samples.TryGetValue(cell,out var prior) || r.kind==K.Magnetometer && r.third>prior.third)
                samples[cell]=r;
            if(Low==null || Axis(r)<Axis(Low))Low=r;
            if(High==null || Axis(r)>Axis(High))High=r;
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
        public K? Partner=>Kind is Inquiry.MaxLoads or Inquiry.ThermalLag?
            Source.First.kind==K.Pyrometer?K.ImpactProbe:K.Pyrometer:null;
        internal FlightLoads.Pass Pass {get;private set;}
        internal FlightLoads.Pass CurrentPass=>Pass??(Kind==Inquiry.ThermalLag?Parent.Pass:Source.Loads?.Best);
        public string Subject=>string.IsNullOrEmpty(Source.First.targetName)?Source.First.name:Source.First.targetName;
        public DensityForecast Forecast {get;internal set;}
        public ScienceReading WitnessA {get;private set;}
        public ScienceReading WitnessB {get;private set;}
        public string TestedRange {get;private set;}

        public (ScienceReading,ScienceReading) Witnesses()
        {
            if(WitnessA!=null)return (WitnessA,WitnessB);
            if(Forecast!=null)return Forecast.Worst!=null?(Forecast.Worst,null):(Forecast.Bottom,Forecast.Top);
            if((Kind==Inquiry.Field || Kind==Inquiry.Polarity) && Source.Coverage>0)
            {
                double Component(ScienceReading r)=>Kind==Inquiry.Polarity?r.aux:r.value;
                ScienceReading low=null,high=null;
                foreach(var sample in Source.Samples)
                {
                    if(low==null || Component(low)>Component(sample))low=sample;
                    if(high==null || Component(high)<Component(sample))high=sample;
                }
                return (low,high);
            }
            if(CurrentPass is { Ready:true } run)
            {
                if(Kind==Inquiry.MaxLoads)return (run.Pressure,run.Heat);
                if(Kind==Inquiry.ThermalLag)return (run.Heat,run.Skin);
            }
            if(Kind==Inquiry.Transect && ScienceDefinitions.Pair(Source,out var x,out var y))return (x,y);
            if(Other!=null)return (Source.Low,Other.Source.Low);
            return (Source.Low??Source.First,Source.High);
        }

        internal void Pin()
        {
            Pass=CurrentPass?.Peaks();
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
        readonly Dictionary<string,Discovery> loadPrograms=new();
        readonly Dictionary<EngineeringCapability,Discovery> trials=new();
        readonly List<Discovery> programs=new();
        readonly Dictionary<string,Discovery> index=new();
        public IReadOnlyList<Discovery> Programs=>programs;
        public Discovery Active {get;private set;}
        public int Revision {get;private set;}
        readonly List<Discovery> journal=new();
        public IReadOnlyList<Discovery> Journal=>journal;
        public int Reviewed=>journal.Count;
        public EngineeringCapability Capabilities {get;private set;}
        public Discovery Find(string id)=>id!=null && index.TryGetValue(id,out var d)?d:null;

        // A record can belong to several branches. Prefer the branch the
        // player came from, then the active mission and the next open question.
        public Discovery Relevant(ScienceReading reading,string previous=null)
        {
            if(reading==null)return null;
            bool Uses(Discovery d)
            {
                if(d==null)return false;
                var first=d.Source.First;
                return first.body==reading.body && (d.Partner==reading.kind ||
                    first.SameChannel(reading) && (!reading.Physical || first.mode==reading.mode));
            }
            var last=Find(previous);
            if(Uses(last))return last;
            if(Uses(Active) && !Active.Resolved)return Active;
            Discovery fallback=null;
            foreach(var d in programs)
            {
                if(!Uses(d))continue;
                if(!d.Resolved && d.Grants==0)return d;
                fallback??=d;
            }
            return fallback;
        }

        public static string Key(ScienceReading r)=>r.body+"/"+r.kind+"/"+(r.Physical?r.mode.ToString():r.target??"");

        internal void Record(Finding f,bool study,bool upgrade=false)
        {
            var r=f.Data;
            if(r.HasImage){Revision++;return;} // Imaging has its own phase and footprint evidence.
            string key=Key(r);
            if(!buckets.TryGetValue(key,out var bucket))
            {
                buckets[key]=bucket=new Evidence(r);
            }
            if(!bucket.HasLead)
            {
                foreach(var kind in ScienceDefinitions.Leads(r))
                {
                    if(!bucket.HasLead)bucket.First=r;
                    bucket.HasLead=true;
                    Add(kind,bucket);
                }
            }
            if(r.kind is K.Pyrometer or K.ImpactProbe)
            {
                if(!loadPrograms.TryGetValue(r.body,out var program))
                {
                    bucket.Loads=new FlightLoads();
                    Add(Inquiry.MaxLoads,bucket);
                    program=programs[programs.Count-1];
                    loadPrograms.Add(r.body,program);
                }
                bucket.Loads=program.Source.Loads;
                if(study)bucket.Loads.Include(r);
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
                if(kind==Inquiry.RepeatProfile)
                {
                    node.Forecast=new DensityForecast(source,parent.Kind==Inquiry.Layers);
                    source.Replication=node;
                }
                if(node.Grants!=0)
                {
                    // Several scientific methods can qualify the same engineering test.
                    // Give each path an alias, but the prototype is built only once.
                    if(trials.TryGetValue(node.Grants,out var existing))
                    {
                        index.Add(key,existing);
                        return;
                    }
                    trials.Add(node.Grants,node);
                }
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
            journal.Add(node);
            Revision++;
            var evidence=node.Source;
            if(node.Kind==Inquiry.MaxLoads)Add(Inquiry.ThermalLag,evidence,node);
            if(!pass)
            {
                if(node.Kind==Inquiry.Scale)Add(Inquiry.Layers,evidence,node);
                if(node.Kind==Inquiry.Sample)Add(Inquiry.Transect,evidence,node);
                return;
            }
            Capabilities|=node.Grants;
            switch(node.Kind)
            {
                case Inquiry.Scale:
                case Inquiry.Layers:
                    Add(Inquiry.RepeatProfile,evidence,node);
                    break;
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
                for(int i=0;i<programs.Count;i++)
                {
                    var other=programs[i];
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
}

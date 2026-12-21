using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Each number is a gameplay rating, not a sensor calibration. Energy per acquisition is in joules.
    public readonly struct Experiment
    {
        public readonly int Joules,KiB,Points;
        public readonly string Channel,Unit,Second,Third;
        Experiment(int j,int size,int credit,string primary,string unit,string second,string third)
        { Joules=j;KiB=size;Points=credit;Channel=primary;Unit=unit;Second=second;Third=third; }

        public static Experiment For(K k)=>k switch
        {
            K.Gravimeter=>new(420,128,8,"Ускорение поля","м/с²","Радиус-вектор, м","Скорость ухода, м/с"),
            K.Barometer=>new(54,36,4,"Давление","Па","Опорное, Па","Доля опорного, %"),
            K.Thermometer=>new(42,32,4,"Температура","К","Скорость звука, м/с","Температура, °C"),
            K.Densimeter=>new(180,96,6,"Плотность","кг/м³","Давление, Па","Температура, К"),
            K.Anemometer=>new(105,72,6,"Ветер","м/с","На восток, м/с","На север, м/с"),
            K.VacuumGauge=>new(270,84,8,"Остаточное давление","Па","Плотность, кг/м³","Верх модели, м"),
            K.Radiometer=>new(150,160,6,"Прямой поток","Вт/м²","Без затенения, Вт/м²","Открыто диска, %"),
            K.Radar=>new(820,352,8,"Высота над точкой","м","Отметка, м","Уклон, °"),
            K.ImpactProbe=>new(80,64,6,"Скоростной напор","Па","Скорость потока, м/с","Число Маха"),
            K.Magnetometer=>new(310,144,6,"Тестовое поле","мкТл","Радиально, мкТл","Изоляция, %"),
            K.Pyrometer=>new(74,48,6,"Температура обшивки","К","Внутри, К","Тепловой поток, Вт/м²"),
            K.PanCamera=>new(96,144,6,"Масштаб","″/пикс","Поле, °","Заполнение, %"),
            K.SurveyCamera=>new(370,352,10,"Масштаб","″/пикс","Поле, °","Заполнение, %"),
            K.Observatory=>new(2900,1024,23,"Масштаб","″/пикс","Поле, °","Заполнение, %"),
            K.Reflector=>new(1520,640,16,"Масштаб","″/пикс","Поле, °","Заполнение, %"),
            K.Telescope=>new(540,480,12,"Диаметр диска","°","Высота, °","Азимут, °"),
            K.Sampler=>new(3600,256,32,"Поле в точке отбора","м/с²","Отметка прибора, м","Уклон в точке, °"),
            _=>throw new ArgumentOutOfRangeException(nameof(k))
        };

        // Coarse cells near the surface. In space the subpoint must not farm 72 rewards per orbit.
        public static int Layer(ScienceReading r)=>Layer(r.mode,r.altitude);
        internal static int Layer(SiteMode mode,double altitude)=>
            mode is SiteMode.Ground or SiteMode.Water?0:altitude switch
            {
                <1000=>1,<5000=>2,<12000=>3,<30000=>4,<60000=>5,<90000=>6,
                <250000=>7,<1000000=>8,_=>9
            };

        public static string Topic(ScienceReading r)
        {
            if(r.HasImage)return r.Image.Topic;
            int layer=Layer(r);
            int sector=layer<7?Math.Min(35,(int)((r.latitude+90)/5))*72+
                (int)Math.Floor((r.longitude+182.5)/5)%72:0;
            int local=layer<=4?r.biome*10+r.water:0;
            int light=r.kind==K.Radiometer?(r.third>=99.99?2:r.third>0?1:0):0;
            int speed=r.kind==K.ImpactProbe?(r.third>=5?2:r.third>=1?1:0):0;
            return FormattableString.Invariant($"{r.body}/{(int)r.kind}/{sector}/{layer}/{local}/{light}/{speed}/{r.target}");
        }

        public static int Credit(ScienceReading r,bool physical)
        {
            if(r.HasImage)return r.Image.Credit;
            int points=For(r.kind).Points;
            if(r.Physical && !physical)points/=4;
            return r.body=="elyria"?points:points*2;
        }

        public static bool Valid(ScienceReading r)=>
            r!=null && Guid.TryParseExact(r.id,"N",out _) && Guid.TryParseExact(r.flight,"N",out _) && !string.IsNullOrEmpty(r.body) &&
            r.revision==CelestialSystem.AurelisRevision && (uint)r.nanos<1000000000 &&
            (r.HasImage?r.Image!=null && r.Image.Valid(r):r.kind>=K.Gravimeter && r.kind<=K.Magnetometer) &&
            (r.kind!=K.Magnetometer || r.model==PlanetScienceProfile.Model && r.body=="elyria" &&
             r.value>0 && Math.Abs(r.aux)<=r.value+1e-8 && r.third>=0 && r.third<=100 &&
             Math.Abs(r.eastField*r.eastField+r.northField*r.northField+r.aux*r.aux-r.value*r.value)<1e-6) && (uint)r.mode<=3 &&
            (!r.Physical || r.mode is SiteMode.Ground or SiteMode.Water) &&
            Math.Abs(r.latitude)<=90 && Math.Abs(r.longitude)<=180 && Math.Abs(r.altitude)<1e16 &&
            Math.Abs(r.value)<1e32 && Math.Abs(r.aux)<1e32 && Math.Abs(r.third)<1e32 &&
            r.waterDepth>=-1 && r.waterDepth<1e6 && (r.HasImage || r.kind!=K.Telescope || !string.IsNullOrEmpty(r.target) && r.target!=r.body &&
            r.range>0 && r.range<1e16 && Math.Abs(r.rangeRate)<1e8) &&
            Math.Abs(r.solarElevation)<=90 && (uint)r.region<=6 && (uint)r.biome<=10 &&
            (uint)r.water<=2 && (uint)r.climate<=11 && (uint)r.relief<=11;
    }

    public sealed class Finding
    {
        public readonly ScienceReading Data;
        internal int Index {get;set;}
        public bool Returned {get;internal set;}
        public bool Studied {get;internal set;}
        public int ReceivedPoints {get;internal set;}
        public int ProjectPoints {get;internal set;}
        public int StudyPoints {get;internal set;}
        public int Total=>ReceivedPoints+StudyPoints+ProjectPoints;
        public bool Material=>Data.Physical && Returned;
        internal Finding(ScienceReading r) { Data=r; }
    }

    // Lives outside flight saves. Replay rebuilds credit from the best evidence in each topic,
    // never from a saved balance. Separate recording and study ledgers allow later sample returns.
    public sealed class ResearchArchive
    {
        enum ActionKind { Radio, Recovery, Study, Series, Select, Test, Unpin }
        [Serializable] sealed class Entry
        {
            public int version=1;
            public ActionKind action;
            public ScienceReading data;
            public string[] ids;
            public string program;
            public int rules;
        }

        readonly Dictionary<string,Finding> seen=new();
        readonly List<Finding> list=new();
        readonly Dictionary<string,int> delivered=new(),studied=new();
        readonly string file;
        PhotoStore photos;
        public PhotoStore Photos=>photos??=new PhotoStore(file);
        ExpeditionNotebook notebook;
        public ExpeditionNotebook Notebook=>notebook??=new ExpeditionNotebook(this,file);
        bool legacyJournal;
        bool backedUp;
        public IReadOnlyList<Finding> Items=>list;
        ProgrammeResearch results;
        internal ProgrammeResearch Results
        {
            get
            {
                if(results!=null)return results;
                results=new ProgrammeResearch();
                foreach(var item in list)results.Read(item);
                return results;
            }
        }
        public IReadOnlyList<Investigation> Projects {get;}=Investigation.Campaign();
        public ScienceKnowledgeGraph Graph {get;}=new();
        internal GroundService Station {get;set;}
        public bool Profile {get;internal set;}
        // Operational configuration is not scientific knowledge. Never write
        // a ground station into the Discovery journal as an unlocked method.
        public EngineeringCapability LinkEquipment=>Graph.Capabilities|
            ((Station&GroundService.Tracking)!=0?EngineeringCapability.ReceiverArray:0);
        public int Points {get;private set;}
        public int Topics=>delivered.Count;
        public string Error {get;private set;}
        public Finding Lookup(string id)=>id!=null && seen.TryGetValue(id,out var f)?f:null;

        bool hasDecisions;

        void Replay(string line)
        {
            if(string.IsNullOrWhiteSpace(line))return;
            if(line.Length<66)throw new InvalidDataException();
            string json=line.Substring(65);
            if(line[64]!=' ' || CelestialSystem.Hash(json)!=line.Substring(0,64))
                throw new InvalidDataException();
            var entry=JsonUtility.FromJson<Entry>(json);
            if(entry==null)throw new InvalidDataException();
            if(entry.version==2)
            {
                hasDecisions=true;
                var node=Graph.Find(entry.program);
                if(entry.rules!=PlanetScienceProfile.Rules || node==null ||
                   entry.action!=ActionKind.Select && entry.action!=ActionKind.Test && entry.action!=ActionKind.Unpin ||
                   entry.action==ActionKind.Unpin && node!=Graph.Active ||
                   entry.action==ActionKind.Test && !node.Ready)throw new InvalidDataException();
                Apply(entry);
                return;
            }
            if(entry.version!=1 || (uint)entry.action>3)throw new InvalidDataException();
            if(entry.action==ActionKind.Series)
            {
                if(entry.ids==null || entry.ids.Length==0 || entry.ids.Length>PageLimit ||
                   Array.Exists(entry.ids,id=>Lookup(id)==null))throw new InvalidDataException();
            }
            else if(!Experiment.Valid(entry.data) || entry.action==ActionKind.Study && Lookup(entry.data.id)==null)
                throw new InvalidDataException();
            Apply(entry);
        }

        // The archive under construction is private. No consumer can study,
        // transmit or award a duplicate against a partially loaded history.
        public sealed class Reader:IDisposable
        {
            readonly ResearchArchive archive;
            StreamReader stream;
            public Reader(string path):this(new ResearchArchive(path,true)){}
            internal Reader(ResearchArchive destination)
            {
                archive=destination;
                if(archive.file==null || !File.Exists(archive.file))return;
                try{stream=new StreamReader(archive.file,Encoding.UTF8);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException){Fail();}
            }
            public int Processed {get;private set;}
            public bool Done=>stream==null;

            // Limit both count and elapsed wall time. One atomic series entry
            // may cost more than the soft budget. The game clock is unrelated.
            public void Step(int rows=24,double milliseconds=.8)
            {
                if(rows<=0 || !(milliseconds>0))throw new ArgumentOutOfRangeException();
                if(Done)return;
                double ticks=milliseconds*System.Diagnostics.Stopwatch.Frequency/1000;
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    for(int i=0;i<rows;i++)
                    {
                        string line=stream.ReadLine();
                        if(line==null)
                        {
                            archive.legacyJournal=!archive.hasDecisions && archive.list.Count!=0;
                            Close();
                            return;
                        }
                        archive.Replay(line);
                        Processed++;
                        if(System.Diagnostics.Stopwatch.GetTimestamp()-start>=ticks)return;
                    }
                }
                catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
                {Fail();}
            }

            public ResearchArchive Finish()
            {
                while(!Done)Step(int.MaxValue,double.PositiveInfinity);
                return archive;
            }
            void Fail()
            {
                archive.Error="Архив повреждён или недоступен. Запись отключена";
                Close();
            }
            void Close(){stream?.Dispose();stream=null;}
            public void Dispose()
            {
                if(!Done)Fail();
            }
        }

        ResearchArchive(string path,bool deferred)
        {
            file=path;
            if(deferred)return;
            using var reader=new Reader(this);
            reader.Finish();
        }

        public ResearchArchive(string path=null):this(path,false){}

        public int Possible(ScienceReading r,bool returning,bool study=false)
        {
            var book=study?studied:delivered;
            book.TryGetValue(Experiment.Topic(r),out int previous);
            return Math.Max(0,Experiment.Credit(r,returning)/2-previous);
        }

        public bool Receive(ScienceReading r,bool returned)
        {
            if(!Experiment.Valid(r))return false;
            var old=Lookup(r.id);
            if(old!=null && (old.Returned || !returned))return true;
            if(r.HasImage && Photos.Read(r.Image)==null)return false;
            return Record(new Entry{action=returned?ActionKind.Recovery:ActionKind.Radio,data=r.Copy()});
        }

        public bool Study(string id)
        {
            var item=Lookup(id);
            if(item==null || item.Studied || item.Data.HasImage && Photos.Read(item.Data.Image)==null)return false;
            return Record(new Entry{action=ActionKind.Study,data=item.Data});
        }

        // Only references to records already received at this instant. Replaying a
        // series must not silently study observations that arrived afterwards.
        public const int PageLimit=512;
        public static bool Related(ScienceReading a,ScienceReading b)=>
            a.flight==b.flight && a.SameChannel(b);

        static bool Numeric(Finding item)=>!item.Studied && !item.Data.Physical && !item.Data.HasImage;
        public int PendingTelemetry
        {
            get {int count=0;foreach(var item in list)if(Numeric(item))count++;return count;}
        }

        internal int StudyTelemetry()
        {
            if((Station&GroundService.Science)==0 || Error!=null)return 0;
            var ids=new List<string>();
            foreach(var item in list)
            {
                if(!Numeric(item))continue;
                ids.Add(item.Data.id);
                if(ids.Count==PageLimit)break;
            }
            return ids.Count>0 && Record(new Entry{action=ActionKind.Series,ids=ids.ToArray()})?ids.Count:0;
        }

        // The crew seat covers only this spacecraft and its suit recorder.
        // Leave images, samples, other flights and hypothesis tests to the player.
        public int StudyFlight(string vessel,string suit,ref int cursor)
        {
            if(Error!=null || cursor>=list.Count || cursor<0 ||
                string.IsNullOrEmpty(vessel) && string.IsNullOrEmpty(suit))return 0;
            List<string> ids=null;
            int next=cursor;
            while(next<list.Count)
            {
                var item=list[next++];
                if(!Numeric(item) || item.Data.flight!=vessel && item.Data.flight!=suit)continue;
                ids??=new List<string>();
                ids.Add(item.Data.id);
                if(ids.Count==PageLimit)break;
            }
            if(ids!=null && !Record(new Entry{action=ActionKind.Series,ids=ids.ToArray()}))return 0;
            cursor=next;
            return ids?.Count??0;
        }

        public int StudySeries(string id)
        {
            var anchor=Lookup(id);
            if(anchor==null || anchor.Data.Physical || anchor.Data.HasImage)return 0;
            var ids=new List<string>();
            foreach(var item in list)
            {
                if(item.Studied || !Related(anchor.Data,item.Data))continue;
                ids.Add(item.Data.id);
                if(ids.Count==PageLimit)break;
            }
            return ids.Count>0 && Record(new Entry{action=ActionKind.Series,ids=ids.ToArray()})?ids.Count:0;
        }

        // Append decisions alongside the evidence they depend on. Replay validates
        // prerequisites at the original point in history, including negative outcomes.
        public bool Choose(string program)=>Graph.Find(program) is { } d && d!=Graph.Active &&
            Record(new Entry{version=2,rules=PlanetScienceProfile.Rules,action=ActionKind.Select,program=program});

        public bool Unpin()=>Graph.Active is { } d &&
            Record(new Entry{version=2,rules=PlanetScienceProfile.Rules,action=ActionKind.Unpin,program=d.Id});

        public bool Test(string program)=>Graph.Find(program)?.Ready==true &&
            Record(new Entry{version=2,rules=PlanetScienceProfile.Rules,action=ActionKind.Test,program=program});

        // Many packets can arrive on one accepted high-warp step. Open lazily
        // and flush each line before accepting it. No persistent file lock between steps.
        static readonly Encoding Utf8=new UTF8Encoding(false);
        StreamWriter writer;
        int depth;

        public readonly struct WritePass:IDisposable
        {
            readonly ResearchArchive archive;
            internal WritePass(ResearchArchive owner){archive=owner;owner.depth++;}
            public void Dispose()
            {
                if(--archive.depth!=0 || archive.writer==null)return;
                try{archive.writer.Dispose();}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException)
                {archive.Error="Ошибка закрытия журнала. Проверь носитель";}
                finally{archive.writer=null;}
            }
        }

        public WritePass Delivery()=>new(this);

        bool Record(Entry e)
        {
            if(Error!=null)return false;
            if(file!=null)
            {
                try
                {
                    // Keep the entire v1 prefix before the first incompatible
                    // command. Never append v2 if backup creation fails.
                    if(e.version==2 && legacyJournal && !backedUp)
                    {
                        string backup=file+".before-discovery";
                        if(File.Exists(backup))backup+="."+Guid.NewGuid().ToString("N");
                        File.Copy(file,backup,false);
                        backedUp=true;
                    }
                    string json=JsonUtility.ToJson(e);
                    string line=CelestialSystem.Hash(json)+" "+json+"\n";
                    if(depth==0)File.AppendAllText(file,line,Utf8);
                    else
                    {
                        writer??=new StreamWriter(file,true,Utf8);
                        writer.Write(line);
                        writer.Flush();
                    }
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
                {
                    Error="Не удалось записать архив. Данные остались на борту";
                    return false;
                }
            }
            Apply(e);
            return true;
        }

        void Apply(Entry e)
        {
            if(e.action==ActionKind.Unpin){Graph.Choose(null);return;}
            if(e.action==ActionKind.Select){Graph.Choose(Graph.Find(e.program));return;}
            if(e.action==ActionKind.Test){Graph.Test(Graph.Find(e.program));return;}
            if(e.action==ActionKind.Series)
            {
                foreach(string id in e.ids)Analyze(Lookup(id));
                return;
            }
            var item=Lookup(e.data.id);
            bool upgrade=item!=null;
            if(item==null)
            {
                item=new Finding(e.data){Index=list.Count};
                list.Add(item);
                seen.Add(item.Data.id,item);
            }
            if(e.action==ActionKind.Recovery && !item.Returned)
            {
                item.Returned=true;
                if(item.Data.Physical)item.Studied=false;
            }
            if(e.action==ActionKind.Study){Analyze(item);return;}
            Graph.Record(item,false,upgrade);
            results?.Read(item);
            int award=Credit(item,false);
            item.ReceivedPoints+=award;
        }

        int Credit(Finding item,bool study)
        {
            int award=Possible(item.Data,item.Returned,study);
            if(award==0)return 0;
            var book=study?studied:delivered;
            book[Experiment.Topic(item.Data)]=Experiment.Credit(item.Data,item.Returned)/2;
            Points+=award;
            return award;
        }

        void Analyze(Finding item)
        {
            if(item.Studied)return;
            item.Studied=true;
            Graph.Record(item,true);
            results?.Read(item);
            item.StudyPoints+=Credit(item,true);
            foreach(var project in Projects)
            {
                int bonus=project.Consider(item);
                item.ProjectPoints+=bonus;
                Points+=bonus;
            }
        }
    }
}

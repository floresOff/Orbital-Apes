using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    public enum StartFunding { Standard,Small,Large }

    // One writer per slot. The envelope contains the account and its latest
    // resumable centre/flight. Research has its own existing append-only journal.
    public sealed partial class SpaceProgram
    {
        public const int Slots=3,Seed=30000,Reserve=8000,NameLimit=24;
        [Serializable] sealed class Record
        {
            public int format,slot;
            public string id,name,revision,centre,probe;
            public long sequence,paid,support,launches,lastCost,minimumIncome;
            public System.Collections.Generic.List<ProgramPayment> book;
            public long earned;
            public string active;
            public bool legacy,reused;
            public Missions missions;
            public GroundService facilities;
            public Kit kits;
            public bool profile;
            public bool inheritedCatalogue;
            public int assigned,naming;
            public long crewSince;
            public StartFunding funding;
            public ulong retained;
            public ProgramDesign[] library;
            public bool legacyShelf;
            public long control;
            public System.Collections.Generic.List<OrbitBerth> berths;
            [NonSerialized] public string controlTicket;
            [NonSerialized] public CrewRoster roster;
            public Record Copy()=>(Record)MemberwiseClone();
        }

        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        Record record;
        string digest;
        readonly string file;
        ScienceFund fund;
        public string Name=>record.name;
        public int Slot=>record.slot;
        public long Sequence=>record.sequence;
        public long Launches=>record.launches;
        public long Expenses=>record.paid;
        public long LastPrice=>record.lastCost;
        public long Support=>record.support;
        public string Centre=>string.IsNullOrEmpty(record.centre)?null:record.centre;
        public string Probe=>string.IsNullOrEmpty(record.probe)?null:record.probe;
        public string Scope(string key)=>"OA.Career."+record.id+"."+key;
        public string ArchivePath=>Path.Combine(Path.GetDirectoryName(file),"Research.log");
        public ScienceFund Fund
        {
            get
            {
                if(fund!=null)return fund;
                fund=new ScienceFund(new ResearchArchive(ArchivePath));
                ApplyServices();
                citationsValid=CheckCitations();
                return fund;
            }
        }
        public long Balance=>Receipts-Expenses;
        public long Shortfall=>Math.Max(0,Reserve-Balance);
        public bool Ready=>Fund.Archive.Error==null && citationsValid && Fund.Total>=record.minimumIncome;
        public string Error { get; private set; }

        static string Location(string root,int slot)
        {
            if(slot<1 || slot>Slots || string.IsNullOrWhiteSpace(root))throw new ArgumentException("Career slot");
            return Path.Combine(root,"Program-"+slot,"program.json");
        }

        public static bool ValidName(string name)
        {
            if(string.IsNullOrWhiteSpace(name) || name.Length>NameLimit)return false;
            foreach(char c in name)if(char.IsControl(c) || char.IsSurrogate(c) || c=='<' || c=='>')return false;
            return true;
        }

        SpaceProgram(string path,Record current,string hash)
        {
            file=path;record=current;digest=hash;
        }

        public static SpaceProgram Create(string root,int slot,string name,string revision,StartFunding funding=StartFunding.Standard)
        {
            name=name?.Trim();
            if(!ValidName(name) || string.IsNullOrWhiteSpace(revision))throw new ArgumentException("Name or revision");
            _=Endowment(funding);
            string file=Location(root,slot);
            string directory=Path.GetDirectoryName(file);
            if(Directory.Exists(directory))throw new IOException("Reserved career slot");
            Directory.CreateDirectory(directory);
            var initial=new Record{funding=funding,assigned=CrewRoster.Founder,naming=1,slot=slot,id=Guid.NewGuid().ToString("N"),revision=revision,name=name};
            OpenBook(initial);
            var p=new SpaceProgram(file,initial,null);
            p.Write(initial);
            return p;
        }

        // A missing folder is an empty slot. Incompatible, partial and corrupt
        // slots remain reserved, even when the previous generation still exists.
        public static SpaceProgram Open(string root,int slot,string revision)
        {
            string file=Location(root,slot);
            if(!Directory.Exists(Path.GetDirectoryName(file)))return null;
            var current=Decode(file,slot,revision,File.ReadAllText(file,Utf8));
            if(File.Exists(file+".owner") && File.ReadAllText(file+".owner",Utf8)!=current.record.id)
                throw new InvalidDataException("Foreign programme");
            return current;
        }

        static SpaceProgram Decode(string file,int slot,string revision,string line)
        {
            if(line.Length<=65 || line[64]!=' ')throw new InvalidDataException("Career envelope");
            string json=line.Substring(65),hash=CelestialSystem.Hash(json);
            if(line.Substring(0,64)!=hash)throw new InvalidDataException("Career checksum");
            var r=JsonUtility.FromJson<Record>(json);
            if(r==null || r.format is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or Format) || r.slot!=slot || !ValidName(r.name) || r.revision!=revision ||
                !Guid.TryParseExact(r.id,"N",out _) || r.sequence<0 || r.paid<0 || r.support<0 ||
                r.launches<0 || r.lastCost<0 || r.lastCost>r.paid || r.minimumIncome<0 ||
                r.support>long.MaxValue/4 || r.minimumIncome>long.MaxValue/4 ||
                r.earned<0 || r.earned>long.MaxValue/4 || r.paid>Endowment(r.funding)+r.support+r.minimumIncome+r.earned)
                throw new InvalidDataException("Career version or values");
            bool beforeBalance=r.format<9;
            ValidateLibrary(r,beforeBalance);
            if(beforeBalance && (r.funding!=StartFunding.Standard || r.retained!=0 || r.control!=0 || r.berths?.Count>0) ||
               r.retained!=0 && (r.inheritedCatalogue || PartSpec.All.Count<64 && r.retained>>PartSpec.All.Count!=0))
                throw new InvalidDataException("Mixed catalogue or grant versions");
            if(r.format<7)
            {
                // Older workshops sold all of the original designs. Do not ground
                // their existing fleet or make the owner re-prove a paid rocket.
                if(r.inheritedCatalogue)throw new InvalidDataException("Mixed catalogue versions");
                r.inheritedCatalogue=true;
            }
            if(r.format<6 && r.kits!=0)throw new InvalidDataException("Mixed engineering versions");
            if(r.format<5 && (r.facilities!=0 || r.profile))throw new InvalidDataException("Mixed port versions");
            bool beforeCrew=r.format<8;
            bool beforeMissions=r.format<3;
            if(r.format==1)
            {
                if(r.earned!=0 || !string.IsNullOrEmpty(r.active) || r.reused || r.book?.Count>0)
                    throw new InvalidDataException("Mixed account versions");
                r.legacy=true;
                OpenBook(r);
            }
            if(beforeMissions)
            {
                if(r.missions?.jobs?.Count>0 || r.missions?.firsts?.Count>0 || r.missions?.flights?.Count>0)
                    throw new InvalidDataException("Mixed mission versions");
                r.format=Format;r.missions=new Missions();
                foreach(var b in r.book)
                    if(b.kind==AccountKind.Rollout)RegisterFlight(r,b.name,b.launch);
            }
            if(r.format==3 && r.missions?.jobs!=null)
                foreach(var a in r.missions.jobs)
                    if(a.terms.Question || a.terms.sectors!=0)throw new InvalidDataException("Mixed brief versions");
            if(beforeCrew)MigrateCrew(r);
            r.format=Format;
            CheckBook(r);
            var p=new SpaceProgram(file,r,hash);
            if(beforeBalance)p.RetainEarnedParts();
            return p;
        }

        bool SameGeneration()
        {
            string previous=File.ReadAllText(file,Utf8);
            return digest!=null && previous.StartsWith(digest+" ",StringComparison.Ordinal) &&
                   CelestialSystem.Hash(previous.Substring(65))==digest;
        }

        static void WriteThrough(string path,string contents)
        {
            using var output=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None);
            var bytes=Utf8.GetBytes(contents);
            output.Write(bytes,0,bytes.Length);
            output.Flush(true);
        }

        void Write(Record next)
        {
            CheckBook(next);
            string json=JsonUtility.ToJson(next),hash=CelestialSystem.Hash(json);
            string temp=file+".tmp";
            // A crashed writer releases its OS file handle. The next valid
            // writer can replace its unfinished temp without touching the save.
            using var guard=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            try
            {
                if(digest!=null && !SameGeneration())throw new IOException("Stale career writer");
                if(digest==null && File.Exists(file))throw new IOException("Occupied slot");
                RememberOwner(file,next.id);
                WriteThrough(temp,hash+" "+json);
                if(digest==null)File.Move(temp,file);
                else File.Replace(temp,file,file+".bak");
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
            record=next;digest=hash;
            ApplyServices();
        }

        bool Commit(Record next)
        {
            if(!Ready){Error="Архив не прочитан полностью. Запись остановлена.";return false;}
            try
            {
                next.sequence=checked(Sequence+1);
                next.minimumIncome=Fund.Total;
                Write(next);
                Error=null;
                return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException)
            {
                Error="Программа изменилась или недоступна для записи. Проверь сохранение.";
                return false;
            }
        }

        public bool Save(string centre,string probe)
        {
            var next=Begin();
            next.centre=centre;
            next.probe=probe;
            return Commit(next);
        }

        public bool Refill()
        {
            if(!Ready || Shortfall<=0)return false;
            var next=Begin();
            next.support+=Shortfall;
            Append(next,new ProgramPayment{kind=AccountKind.Support,amount=Shortfall,launch=Launches});
            return Commit(next);
        }

        // The pad and its invoice are one commit. A power cut leaves either
        // the earlier state or the paid vehicle, never an intermediate debit.
        public bool Purchase(LaunchQuote invoice,string centre,string probe,string name=null,string ticket=null,long? date=null,string payload=null,OrbitBerth keep=null)
        {
            if(!Ready || Technology.Missing(invoice)!=null || Missing(invoice)!=0 || Needs(invoice)!=GroundService.None || invoice.Total<=0 || invoice.Total>Balance || string.IsNullOrEmpty(centre) || string.IsNullOrEmpty(probe))return false;
            ticket??=Guid.NewGuid().ToString("N");
            if(!Guid.TryParseExact(ticket,"N",out _) || OwnsFlight(ticket))return false;
            var next=Begin();
            if(!Stow(next,keep,null))return false;
            next.active=ticket;next.reused=false;next.control=0;
            next.centre=centre;next.probe=probe;
            next.lastCost=invoice.Total;
            next.paid+=invoice.Total;
            next.launches++;
            RegisterFlight(next,ValidName(name)?name:null,next.launches,invoice.Contains(ModuleKind.Cabin)?Assigned:default,date,
                new AscentLog(invoice,Technology.Parts,payload));
            Append(next,new ProgramPayment{kind=AccountKind.Rollout,amount=-invoice.Total,launch=next.launches,
                ticket=ticket,name=ValidName(name)?name:null,hardware=invoice.Hardware,assembly=invoice.Assembly,
                fuel=invoice.Fuel,pad=invoice.Pad});
            return Commit(next);
        }
    }
}

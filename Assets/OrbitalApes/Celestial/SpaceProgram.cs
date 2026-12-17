using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One writer per slot. The envelope contains the account and its latest
    // resumable centre/flight. Research has its own existing append-only journal.
    public sealed class SpaceProgram
    {
        public const int Slots=3,Seed=30000,Reserve=8000,NameLimit=24;
        [Serializable] sealed class Record
        {
            public int format,slot;
            public string id,name,revision,centre,probe;
            public long sequence,paid,support,launches,lastCost,minimumIncome;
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
        public ScienceFund Fund=>fund??=new ScienceFund(new ResearchArchive(ArchivePath));
        public long Balance=>Seed+Fund.Total+Support-Expenses;
        public long Shortfall=>Math.Max(0,Reserve-Balance);
        public bool Ready=>Fund.Archive.Error==null && Fund.Total>=record.minimumIncome;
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

        public static SpaceProgram Create(string root,int slot,string name,string revision)
        {
            name=name?.Trim();
            if(!ValidName(name) || string.IsNullOrWhiteSpace(revision))throw new ArgumentException("Name or revision");
            string file=Location(root,slot);
            string directory=Path.GetDirectoryName(file);
            if(Directory.Exists(directory))throw new IOException("Reserved career slot");
            Directory.CreateDirectory(directory);
            var initial=new Record{format=1,slot=slot,id=Guid.NewGuid().ToString("N"),revision=revision,name=name};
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
            string line=File.ReadAllText(file,Utf8);
            if(line.Length<=65 || line[64]!=' ')throw new InvalidDataException("Career envelope");
            string json=line.Substring(65),hash=CelestialSystem.Hash(json);
            if(line.Substring(0,64)!=hash)throw new InvalidDataException("Career checksum");
            var r=JsonUtility.FromJson<Record>(json);
            if(r==null || r.format!=1 || r.slot!=slot || !ValidName(r.name) || r.revision!=revision ||
                !Guid.TryParseExact(r.id,"N",out _) || r.sequence<0 || r.paid<0 || r.support<0 ||
                r.launches<0 || r.lastCost<0 || r.lastCost>r.paid || r.minimumIncome<0 ||
                r.support>long.MaxValue/4 || r.minimumIncome>long.MaxValue/4 ||
                r.paid>Seed+r.support+r.minimumIncome)
                throw new InvalidDataException("Career version or values");
            return new SpaceProgram(file,r,hash);
        }

        void Write(Record next)
        {
            string json=JsonUtility.ToJson(next),hash=CelestialSystem.Hash(json);
            string temp=file+".tmp";
            // A crashed writer releases its OS file handle. The next valid
            // writer can replace its unfinished temp without touching the save.
            using var guard=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            try
            {
                using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    var bytes=Utf8.GetBytes(hash+" "+json);
                    output.Write(bytes,0,bytes.Length);
                    output.Flush(true);
                }
                if(digest==null)File.Move(temp,file);
                else
                {
                    if(Open(Path.GetDirectoryName(Path.GetDirectoryName(file)),Slot,record.revision)?.digest!=digest)
                        throw new IOException("Stale career writer");
                    File.Replace(temp,file,file+".bak");
                }
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
            record=next;digest=hash;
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
            var next=record.Copy();
            next.centre=centre;
            next.probe=probe;
            return Commit(next);
        }

        public bool Refill()
        {
            if(!Ready || Shortfall<=0)return false;
            var next=record.Copy();
            next.support+=Shortfall;
            return Commit(next);
        }

        // The pad and its invoice are one commit. A power cut leaves either
        // the earlier state or the paid vehicle, never an intermediate debit.
        public bool Purchase(LaunchQuote invoice,string centre,string probe)
        {
            if(!Ready || invoice.Total<=0 || invoice.Total>Balance || string.IsNullOrEmpty(centre) || string.IsNullOrEmpty(probe))return false;
            var next=record.Copy();
            next.centre=centre;next.probe=probe;
            next.lastCost=invoice.Total;
            next.paid+=invoice.Total;
            next.launches++;
            return Commit(next);
        }
    }
}

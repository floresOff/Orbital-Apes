using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Private player annotations. No science event, objective, reward or simulation input.
    // The snapshots only reference observations already in the associated ResearchArchive.
    public sealed class ExpeditionNotebook
    {
        public const int TitleLimit=64,TextLimit=800,PageLimit=256,LinkLimit=96;
        const int MaxBytes=4*1024*1024;

        // Body-fixed metres. A flag is just a location on a journal page,
        // never a fabricated measurement. Old pages have no body tag.
        [Serializable]
        public struct Marker
        {
            [SerializeField] string world;
            [SerializeField] double3 root,heading;
            public string World=>world;
            public double3 Root=>root;
            public double3 Heading=>heading;
            public bool Placed=>!string.IsNullOrEmpty(world);
            public Marker(string body,double3 ground,double3 face)
            {
                world=body;
                root=ground;
                heading=face;
            }
            public bool Valid=>!Placed || world.Length<=48 && !world.Any(char.IsControl) &&
                math.lengthsq(root)>1 && math.lengthsq(root)<1e18 &&
                math.abs(math.lengthsq(heading)-1)<1e-4 &&
                math.abs(math.dot(math.normalize(root),heading))<.001;
        }
        public int Revision {get;private set;}
        public int Count=>pages.Length;
        public Page At(int index)=>pages[index];

        [Serializable] public sealed class Page
        {
            [SerializeField] string id,title,body;
            [SerializeField] ModuleKind[] sensors;
            [SerializeField] string[] links;
            [SerializeField] Marker flag;
            public Marker Flag=>flag;
            public string Id=>id;
            public string Title=>title;
            public string Body=>body;
            public IReadOnlyList<ModuleKind> Sensors=>Array.AsReadOnly(sensors);
            public IReadOnlyList<string> Links=>Array.AsReadOnly(links);
            internal Page(string id,string title,string body,ModuleKind[] sensors,string[] links,Marker marker=default)
            {
                this.id=id;this.title=title;this.body=body;
                this.sensors=sensors;this.links=links;flag=marker;
            }
            internal bool Valid()
            {
                return flag.Valid && Guid.TryParseExact(id,"N",out _) && !string.IsNullOrWhiteSpace(title) &&
                    title.Length<=TitleLimit && !title.Any(char.IsControl) &&
                    body!=null && body.Length<=TextLimit && !body.Any(c=>char.IsControl(c) && c!='\n') &&
                    sensors!=null && sensors.Length<=PartSpec.All.Count &&
                    sensors.All(k=>(uint)k<(uint)PartSpec.All.Count && PartSpec.Get(k).Instrument) &&
                    sensors.Distinct().Count()==sensors.Length &&
                    links!=null && links.Length<=LinkLimit && links.All(x=>Guid.TryParseExact(x,"N",out _)) &&
                    links.Distinct().Count()==links.Length;
            }
        }

        [Serializable] sealed class Edition
        {
            public int format;
            public string pinned,waypoint;
            public Page[] pages;
        }

        readonly ResearchArchive owner;
        readonly string file;
        string original;
        Page[] pages=Array.Empty<Page>();
        public Page Pinned {get;private set;}
        public ScienceReading Waypoint {get;private set;}
        public IReadOnlyList<Page> Pages=>Array.AsReadOnly(pages);
        public string Error {get;private set;}
        public bool ReadOnly {get;private set;}
        public Page Find(string id)=>Array.Find(pages,p=>p.Id==id);

        internal ExpeditionNotebook(ResearchArchive archive,string path)
        {
            owner=archive;
            if(path==null)return;
            file=path+".notes";
            if(!File.Exists(file))return;
            try
            {
                original=Read();
                if(original.Length<66 || original[64]!=' ' ||
                    CelestialSystem.Hash(original.Substring(65))!=original.Substring(0,64))
                    throw new InvalidDataException();
                var v=JsonUtility.FromJson<Edition>(original.Substring(65));
                if(v==null || v.format!=1 || v.pages==null || v.pages.Length>PageLimit ||
                    v.pages.Any(p=>p==null || !p.Valid()) || v.pages.Select(p=>p.Id).Distinct().Count()!=v.pages.Length ||
                    !string.IsNullOrEmpty(v.pinned) && !v.pages.Any(p=>p.Id==v.pinned))throw new InvalidDataException();
                pages=v.pages;
                Pinned=Find(v.pinned);
                // Old profiles omit this field. A missing measurement must not invalidate any pages.
                var mark=owner.Lookup(v.waypoint)?.Data;
                if(RadarSurvey.Accepts(mark))Waypoint=mark;
            }
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                ReadOnly=true;
                Error="Блокнот недоступен. Исходный файл сохранён. Проверь копию .notes.bak.";
            }
        }

        string Read()
        {
            if(new FileInfo(file).Length>MaxBytes)throw new InvalidDataException();
            return File.ReadAllText(file,Encoding.UTF8);
        }

        bool Fail(string why){Error=why;return false;}

        // Save first, publish to the live UI only on success. Never overwrite another session's edit.
        public bool Mark(string id)
        {
            if(ReadOnly)return false;
            var target=owner.Lookup(id)?.Data;
            if(id!=null && !RadarSurvey.Accepts(target))return Fail("Нужен принятый замер H2 с поверхности.");
            return Commit(pages,Pinned?.Id,target);
        }

        bool Commit(Page[] next,string active)=>Commit(next,active,Waypoint);

        bool Commit(Page[] next,string active,ScienceReading target)
        {
            if(ReadOnly)return false;
            if(file!=null)
            {
                string temporary=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    if((File.Exists(file)?Read():null)!=original)
                    {
                        ReadOnly=true;
                        return Fail("Блокнот изменён в другой сессии. Открой программу заново.");
                    }
                    var json=JsonUtility.ToJson(new Edition{format=1,pages=next,pinned=active??"",waypoint=target?.id??""});
                    string data=CelestialSystem.Hash(json)+" "+json;
                    var bytes=new UTF8Encoding(false,true).GetBytes(data);
                    if(bytes.Length>MaxBytes)return Fail("Блокнот заполнен.");
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                    using(var s=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        s.Write(bytes,0,bytes.Length);
                        s.Flush(true);
                    }
                    if(original==null)File.Move(temporary,file);
                    else File.Replace(temporary,file,file+".bak");
                    original=data;
                }
                catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    return Fail("Не удалось сохранить блокнот. Проверь место и права на запись.");
                }
                finally
                {
                    try{if(File.Exists(temporary))File.Delete(temporary);}
                    catch(IOException){}
                    catch(UnauthorizedAccessException){}
                }
            }
            pages=next;
            Revision++;
            Pinned=Find(active);
            Waypoint=target;
            Error=null;
            return true;
        }

        public Page Plant(string name,string note,Marker marker)=>
            marker.Placed && marker.Valid?Write(null,name,note,null,null,marker):null;

        public bool PackFlag(string id)
        {
            var p=Find(id);
            if(p==null || !p.Flag.Placed)return false;
            return Write(id,p.Title,p.Body,null,null,default(Marker))!=null;
        }

        public Page Save(string id,string title,string body,IEnumerable<ModuleKind> equipment=null,string firstReading=null)
            =>Write(id,title,body,equipment,firstReading,null);

        Page Write(string id,string title,string body,IEnumerable<ModuleKind> equipment,string firstReading,Marker? marker)
        {
            if(ReadOnly)return null;
            var old=Find(id);
            if(id!=null && old==null || old==null && pages.Length>=PageLimit)
            {
                Fail(old==null && id==null?"Блокнот заполнен.":"Запись не найдена.");
                return null;
            }
            if(firstReading!=null && owner.Lookup(firstReading)==null){Fail("Нет такого замера в архиве.");return null;}
            var tools=equipment?.Distinct().ToArray()??old?.Sensors.ToArray()??Array.Empty<ModuleKind>();
            var links=old?.Links.ToList()??new List<string>();
            if(firstReading!=null && !links.Contains(firstReading))links.Add(firstReading);
            var p=new Page(id??Guid.NewGuid().ToString("N"),title?.Trim(),
                (body??"").Replace("\r\n","\n").Replace('\r','\n'),tools,links.ToArray(),marker??old?.Flag??default);
            if(!p.Valid()){Fail("Проверь название, длину записи и набор приборов.");return null;}
            var next=old==null?new[]{p}.Concat(pages).ToArray():pages.Select(n=>n==old?p:n).ToArray();
            return Commit(next,Pinned?.Id)?p:null;
        }

        public bool Pin(string id)=>!ReadOnly && (id==null || Find(id)!=null) && Commit(pages,id);
        public bool Remove(string id)=>!ReadOnly && Find(id)!=null &&
            Commit(pages.Where(p=>p.Id!=id).ToArray(),Pinned?.Id==id?null:Pinned?.Id);

        public bool Link(string id,string reading,bool add)
        {
            var p=Find(id);
            if(ReadOnly || p==null)return false;
            var links=p.Links.ToList();
            if(add)
            {
                if(owner.Lookup(reading)==null || links.Contains(reading))return false;
                if(links.Count>=LinkLimit)return Fail("На странице нет места для новых замеров.");
                links.Add(reading);
            }
            else if(!links.Remove(reading))return false;
            var update=new Page(id,p.Title,p.Body,p.Sensors.ToArray(),links.ToArray(),p.Flag);
            return Commit(pages.Select(n=>n==p?update:n).ToArray(),Pinned?.Id);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace OrbitalApes.Celestial
{
    // One entry per exposure. A returned flight may still contain the same file.
    // Index every visible subject instead of grouping by the pointing request.
    public sealed class ExposureIndex
    {
        public sealed class Entry
        {
            public readonly ScienceReading Reading;
            public readonly Finding Receipt;
            public readonly Specimen Packet;
            public Entry(ScienceReading reading,Finding receipt,Specimen packet)
            {
                Reading=reading;
                Receipt=receipt;
                Packet=packet;
            }
        }

        public string[] Subjects {get;}
        public ModuleKind[] Instruments {get;}
        public readonly IReadOnlyList<Entry> All;
        public ExposureIndex(ResearchArchive archive,SciencePayload flight)
        {
            var photos=new Dictionary<string,Entry>();
            if(flight!=null)
                foreach(var p in flight.Records)
                    if(p.data.HasImage)photos[p.data.id]=new Entry(p.data,null,p);
            foreach(var r in archive.Items)
            {
                if(!r.Data.HasImage)continue;
                photos.TryGetValue(r.Data.id,out var prior);
                photos[r.Data.id]=new Entry(r.Data,r,prior?.Packet);
            }
            All=photos.Values.OrderByDescending(e=>e.Reading.seconds)
                .ThenByDescending(e=>e.Reading.nanos).ToArray();
            Subjects=All.SelectMany(e=>e.Reading.Image.bodies.Select(b=>b.id))
                .Distinct().OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            Instruments=All.Select(e=>e.Reading.kind).Distinct().OrderBy(k=>k).ToArray();
        }

        public List<Entry> Select(string subject,ModuleKind? instrument,bool aboard,bool chronological,bool spectraOnly=false)
        {
            var result=new List<Entry>();
            foreach(var entry in All)
            {
                var r=entry.Reading;
                if(spectraOnly && r.Image.Spectrum==null ||
                    subject!=null && (subject.Length==0?r.Image.Main!=null:!r.Image.Includes(subject)) ||
                    instrument.HasValue && r.kind!=instrument || aboard && entry.Receipt!=null)continue;
                result.Add(entry);
            }
            if(chronological)result.Reverse();
            return result;
        }
    }
}

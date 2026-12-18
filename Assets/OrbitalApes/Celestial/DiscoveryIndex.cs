using System;
using System.Collections.Generic;

namespace OrbitalApes.Celestial
{
    // A view of one archive. SC numbers follow lead creation order, never a filtered row.
    // Only the graph's persistent program ID may be written back to the archive.
    public sealed class DiscoveryIndex
    {
        public enum Phase { All, Waiting, Ready, Confirmed, Refuted }
        public enum Relation { Origin, FollowUp, SharedMeasurements }
        public readonly struct Filter
        {
            public readonly string World,Search;
            public readonly Discipline Field;
            public readonly Phase Status;

            public Filter(string world=null,Discipline field=0,Phase status=Phase.All,string search=null)
            {
                World=world;
                Field=field;
                Status=status;
                Search=search?.Trim();
            }
            public bool Active=>World!=null || Field!=0 || Status!=Phase.All || !string.IsNullOrEmpty(Search);
        }

        readonly ScienceKnowledgeGraph graph;
        readonly Dictionary<Discovery,int> numbers=new();
        readonly List<string> worlds=new();
        readonly Dictionary<string,string> names=new();
        public IReadOnlyList<string> Worlds=>worlds;
        public string Name(string world)=>names[world];
        public readonly int Revision;
        public bool Current(ScienceKnowledgeGraph source)=>graph==source && Revision==source.Revision;

        public DiscoveryIndex(ScienceKnowledgeGraph source)
        {
            graph=source;
            Revision=source.Revision;
            foreach(var d in source.Programs)
            {
                numbers.Add(d,numbers.Count+1);
                string id=World(d);
                if(names.ContainsKey(id))continue;
                names.Add(id,d.Subject);
                worlds.Add(id);
            }
        }

        public string Code(Discovery d)=>$"SC-{numbers[d]:D4}";
        public static string World(Discovery d)
        {
            var r=d.Source.First;
            return r.kind==ModuleKind.Telescope && !string.IsNullOrEmpty(r.target)?r.target:r.body;
        }

        public static Phase State(Discovery d)=>d.Result switch
        {
            Verdict.Refuted=>Phase.Refuted,
            Verdict.Confirmed=>Phase.Confirmed,
            _=>d.Ready?Phase.Ready:Phase.Waiting
        };

        // A telescope observation belongs to the target in this index. Its ground
        // track and telemetry still belong to the observer's reference body.
        public List<Discovery> Select(Filter filter,bool journal=false)
        {
            var terms=string.IsNullOrWhiteSpace(filter.Search)?Array.Empty<string>():
                Normalize(filter.Search).Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            var results=new List<Discovery>();
            var source=journal?graph.Journal:graph.Programs;
            for(int i=0;i<source.Count;i++)
            {
                var d=source[journal?source.Count-1-i:i];
                if(filter.Field!=0 && (d.Fields&filter.Field)==0 ||
                   filter.World!=null && World(d)!=filter.World ||
                   filter.Status!=Phase.All && State(d)!=filter.Status)continue;
                if(terms.Length>0 && !Contains(d,terms))continue;
                results.Add(d);
            }
            return results;
        }

        static string Normalize(string s)=>s.Replace('ё','е').Replace('Ё','Е');
        bool Contains(Discovery d,string[] terms)
        {
            var r=d.Source.First;
            var part=PartSpec.Get(r.kind);
            var other=d.Partner is { } k?PartSpec.Get(k):null;
            string detail=Normalize($"{Code(d)} {d.Title} {d.Subject} {r.name} {part.Code} {part.Name} "+
                $"{other?.Code} {other?.Name} {d.Question} {d.Conditions} {d.Conclusion}");
            foreach(string term in terms)
            {
                if(detail.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)continue;
                // Equipment labels are Latin. Accept visually identical Cyrillic letters in short codes.
                if(term.Length<2 || term.Length>4 || !char.IsDigit(term[1]))return false;
                string latin=term.ToUpperInvariant().Replace('М','M').Replace('К','K').Replace('Т','T')
                    .Replace('А','A').Replace('В','B').Replace('Р','P').Replace('С','C');
                if(latin!=part.Code && latin!=other?.Code)return false;
            }
            return true;
        }

        public static Relation? Connection(Discovery center,Discovery other)
        {
            if(other==center)return null;
            if(other.Parent==center || other.Other==center)return Relation.FollowUp;
            if(center.Parent==other || center.Other==other)return Relation.Origin;
            if(center.Source==other.Source && center.Parent==other.Parent && center.Other==other.Other)return Relation.SharedMeasurements;
            return null;
        }

        public List<Discovery> Links(Discovery center)
        {
            var links=new List<Discovery>();
            foreach(var d in graph.Programs)
                if(Connection(center,d)==Relation.FollowUp)links.Add(d);
            foreach(var d in graph.Programs)
                if(Connection(center,d)==Relation.SharedMeasurements)links.Add(d);
            if(center.Parent!=null)links.Add(center.Parent);
            if(center.Other!=null)links.Add(center.Other);
            return links;
        }
    }
}

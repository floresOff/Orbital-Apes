using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    public sealed partial class SpaceProgram
    {
        public bool EquipmentAvailable(K kind)=>(uint)kind<PartSpec.All.Count && PartSpec.Get(kind).Kind==kind;

        int AcceptedAt(ContractTerms terms)=>terms.sectors>0?
            Fund.Coverage(PlanetScienceProfile.Home,terms.instrument):Fund.Archive.Items.Count;

        public int Sectors(Agreement job)=>job.terms.sectors==0?0:
            System.Math.Clamp(AcceptedAt(job.terms)-job.after,0,job.terms.sectors);

        public int Inspected(Agreement job)
        {
            int n=0,count=Sectors(job);
            for(int i=0;i<count;i++)
                if(Fund.FirstInSector(PlanetScienceProfile.Home,job.terms.instrument,job.after+i).Studied)n++;
            return n;
        }

        bool Delivered(ref Agreement job)
        {
            var t=job.terms;
            var archive=Fund.Archive;
            if(t.Question)
            {
                var node=archive.Graph.Find(t.question);
                if(node==null || !node.Resolved)return false;
                job.source=node.Source.First.id;
                return true;
            }
            if(t.sectors>0)
            {
                if(Sectors(job)<t.sectors)return false;
                job.source=Fund.FirstInSector(PlanetScienceProfile.Home,t.instrument,job.after+t.sectors-1).Data.id;
                return true;
            }
            for(int i=job.after;i<archive.Items.Count;i++)
            {
                var item=archive.Items[i];
                if(!t.Matches(item))continue;
                job.source=item.Data.id;
                return true;
            }
            return false;
        }

        bool Supplement(Agreement job)
        {
            var t=job.terms;
            if(t.sectors>0)return Inspected(job)==t.sectors;
            var item=Fund.Archive.Lookup(job.source);
            if(item==null)return false;
            return t.Question?Fund.Archive.Results.Repeated(item.Data,job.after):item.Studied;
        }
    }
}

using System;
using System.Collections.Generic;

namespace OrbitalApes.Celestial
{
    // Awards are a projection of the durable research log. Reopening a flight,
    // a programme or a panel cannot pay twice. No active contract is required.
    public sealed class ScienceFund
    {
        public const int PerPoint=120,PerSector=24;
        readonly Dictionary<(string world,ModuleKind sensor,int sector),Finding> surveyed=new();
        readonly Dictionary<(string world,ModuleKind sensor),List<Finding>> sectors=new();
        public int Coverage(string world,ModuleKind kind)
        {
            IndexAreas();
            return sectors.TryGetValue((world,kind),out var cells)?cells.Count:0;
        }
        internal Finding FirstInSector(string world,ModuleKind kind,int index)
        {
            IndexAreas();
            return sectors[(world,kind)][index];
        }
        int cursor;
        public readonly ResearchArchive Archive;
        public ScienceFund(ResearchArchive archive)
            =>Archive=archive??throw new ArgumentNullException(nameof(archive));

        public long Research=>PerPoint*(long)Archive.Points;
        static (string,ModuleKind,int) Key(ScienceReading r)
            =>(r.body,r.kind,SurveyGrid.Index(r.latitude,r.longitude));

        void IndexAreas()
        {
            while(cursor<Archive.Items.Count)
            {
                var item=Archive.Items[cursor++];
                if(!SurveyGrid.Supports(item.Data.kind) || !surveyed.TryAdd(Key(item.Data),item))continue;
                var group=(item.Data.body,item.Data.kind);
                if(!sectors.TryGetValue(group,out var cells))sectors[group]=cells=new List<Finding>();
                cells.Add(item);
            }
        }

        public long Contribution(Finding item)
        {
            if(item==null || Archive.Lookup(item.Data.id)!=item)return 0;
            IndexAreas();
            return (long)PerPoint*item.Total+
                (surveyed.TryGetValue(Key(item.Data),out var first) && first==item?PerSector:0);
        }

        public int Areas {get {IndexAreas();return surveyed.Count;}}
        public long Cartography=>PerSector*(long)Areas;
        public long Total=>Research+Cartography;
    }

    public readonly struct LaunchQuote
    {
        public readonly long Pad,Hardware,Assembly,Fuel;
        public readonly int Parts;
        public readonly double Mass,Height;
        public readonly bool Precision;
        public readonly Kit Kits;
        // ModuleKind is a stable on-disk id. One bit per kind on the launch stack only.
        public readonly ulong Modules;
        public bool Contains(ModuleKind kind)=>(uint)kind<PartSpec.All.Count && (Modules&(1UL<<(int)kind))!=0;
        public long Total=>Pad+Hardware+Assembly+Fuel;
        public static long PartPrice(VehiclePart part)=>BasePrice(part.Spec);
        public static long HardwarePrice(VehiclePart part,VehicleDrawing drawing)
            =>PartPrice(part)+(FairingProfile.IsBase(part)?
                (long)Math.Ceiling(.16*new FairingProfile(part,drawing.parts).Mass):0);

        public static long BasePrice(PartSpec spec)
        {
            return 40+(long)Math.Ceiling(.16*spec.Dry)+
                (spec.Motor?420:spec.Instrument?190:spec.Equipment?75:0)+
                (PartUpgrade.For(spec.Kind) is { } kit && kit.Fitted==spec?kit.Surcharge:0);
        }

        public LaunchQuote(VehicleDrawing drawing)
        {
            if(drawing==null)throw new ArgumentNullException(nameof(drawing));
            drawing=drawing.LaunchStack();
            Parts=drawing.parts.Count;
            Height=drawing.Bounds().size.y;
            Mass=drawing.InitialMass;
            Modules=0;Precision=false;Kits=Kit.None;
            Pad=drawing.parts.Count==0?0:300;
            Hardware=Assembly=Fuel=0;
            checked
            {
                foreach(var part in drawing.parts)
                {
                    if(!(part.fill>=0 && part.fill<=1))throw new ArgumentException("Fill");
                    Hardware+=HardwarePrice(part,drawing);
                    Modules|=1UL<<(int)part.kind;
                    Precision|=PortProject.Precision(part.kind);
                    if(part.upgraded)
                    {
                        var kit=PartUpgrade.For(part.kind);
                        Kits|=kit.Id;
                        Precision|=kit.Precision;
                    }
                    Assembly+=18;
                    Fuel+=(long)Math.Ceiling(part.Fuel*.045);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace OrbitalApes.Celestial
{
    // Awards are a projection of the durable research log. Reopening a flight,
    // a programme or a panel cannot pay twice. No active contract is required.
    public sealed class ScienceFund
    {
        public const int PerPoint=120,PerSector=24;
        readonly HashSet<(string world,ModuleKind sensor,int sector)> surveyed=new();
        int cursor;
        public readonly ResearchArchive Archive;
        public ScienceFund(ResearchArchive archive)
            =>Archive=archive??throw new ArgumentNullException(nameof(archive));

        public long Research=>PerPoint*(long)Archive.Points;
        public int Areas
        {
            get
            {
                while(cursor<Archive.Items.Count)
                {
                    var r=Archive.Items[cursor++].Data;
                    if(SurveyGrid.Supports(r.kind))
                        surveyed.Add((r.body,r.kind,SurveyGrid.Index(r.latitude,r.longitude)));
                }
                return surveyed.Count;
            }
        }
        public long Cartography=>PerSector*(long)Areas;
        public long Total=>Research+Cartography;
    }

    public readonly struct LaunchQuote
    {
        public readonly long Pad,Hardware,Fuel;
        public long Total=>Pad+Hardware+Fuel;

        public LaunchQuote(VehicleDrawing drawing)
        {
            if(drawing==null)throw new ArgumentNullException(nameof(drawing));
            Pad=drawing.parts.Count==0?0:300;
            Hardware=Fuel=0;
            checked
            {
                foreach(var part in drawing.parts)
                {
                    var spec=part.Spec;
                    if(!(part.fill>=0 && part.fill<=1))throw new ArgumentException("Fill");
                    Hardware+=40+(long)Math.Ceiling(.16*spec.Dry)+
                        (spec.Motor?420:spec.Instrument?190:spec.Equipment?75:0);
                    Fuel+=(long)Math.Ceiling(part.Fuel*.045);
                }
            }
        }
    }
}

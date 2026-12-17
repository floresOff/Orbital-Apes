using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Five-degree latitude bands with fewer longitude divisions towards the poles.
    // These are occupied bins, never square kilometres of measured surface.
    public static class SurveyGrid
    {
        public const int Rows=36;
        static readonly int[] Start=new int[Rows+1];
        public static int Count=>Start[Rows];
        static SurveyGrid()
        {
            for(int i=0;i<Rows;i++)
            {
                double width=Math.Sin(Math.PI*(i+.5)/Rows);
                int columns=i==0 || i==Rows-1 ? 1 : (int)Math.Round(width*2*Rows);
                Start[i+1]=Start[i]+columns;
            }
        }

        public static int Index(double latitude,double longitude)
        {
            if(!(Math.Abs(latitude)<=90 && Math.Abs(longitude)<=180))throw new ArgumentOutOfRangeException();
            int y=Math.Min(Rows-1,(int)((latitude+90)*(Rows/180d)));
            int n=Start[y+1]-Start[y];
            int x=longitude==180?0:Math.Min(n-1,(int)((longitude+180)*n/360));
            return Start[y]+x;
        }

        public static void Bounds(int index,out double south,out double west,out double height,out double width)
        {
            if((uint)index>=Count)throw new ArgumentOutOfRangeException(nameof(index));
            int row=Array.BinarySearch(Start,index);
            if(row<0)row=~row-1;
            height=180d/Rows;
            width=360d/(Start[row+1]-Start[row]);
            south=row*height-90;
            west=(index-Start[row])*width-180;
        }

        public static bool Supports(K sensor)=>sensor is K.Radar or K.Thermometer or K.Densimeter or K.Barometer
            or K.Gravimeter or K.Anemometer or K.Magnetometer or K.Radiometer or K.VacuumGauge;

        // A replayed laboratory log is append-only. A later specimen recovery or
        // analysis changes credit but does not add another footprint.
        internal sealed class Received
        {
            int read;
            readonly HashSet<(string,K,int)> known=new();
            internal bool Has(ResearchArchive archive,string body,K sensor,int sector)
            {
                var log=archive.Items;
                while(read<log.Count)
                {
                    var r=log[read++].Data;
                    if(Supports(r.kind) && (r.kind!=K.Radar || r.surveyed))
                        known.Add((r.body,r.kind,Index(r.latitude,r.longitude)));
                }
                return known.Contains((body,sensor,sector));
            }
        }
    }

    // One representative packet per visited sector. Most recent simulation time
    // wins even when downlink delivery was out of order. Never invent neighbours.
    public sealed class PlanetSurvey
    {
        public readonly struct Observation
        {
            public readonly ScienceReading Reading;
            public readonly bool OnBoard;
            public Observation(ScienceReading reading,bool aboard){Reading=reading;OnBoard=aboard;}
        }

        public readonly string Body;
        public readonly K Sensor;
        public readonly bool Slope;
        readonly ScienceReading[] transmitted=new ScienceReading[SurveyGrid.Count];
        int read,packets;
        ResearchArchive source;
        readonly Observation[] sectors=new Observation[SurveyGrid.Count];
        readonly List<int> occupied=new();
        public IReadOnlyList<int> Occupied=>occupied;
        public Observation this[int sector]=>sectors[sector];
        public int Received {get;private set;}
        public int OnBoard {get;private set;}
        public int Total=>OnBoard+Received;
        public double Low {get;private set;}
        public double High {get;private set;}
        public double LowAltitude {get;private set;}
        public double HighAltitude {get;private set;}
        public int Latest {get;private set;}=-1;

        public PlanetSurvey(string body,K sensor,bool slope=false)
        {
            if(!SurveyGrid.Supports(sensor) || slope && sensor!=K.Radar || string.IsNullOrEmpty(body))
                throw new ArgumentException("Unsupported survey");
            Body=body;
            Sensor=sensor;
            Slope=slope;
        }

        public double Value(ScienceReading r)=>Sensor switch
        {
            K.Radar=>Slope?r.third:r.aux,
            K.Thermometer=>r.third,
            _=>r.value
        };

        // Air and field sensors measure the vehicle's environment at its altitude.
        // Projecting the location does not make them surface or orbital imagers.
        public void Rebuild(ResearchArchive archive,SciencePayload flight=null)
        {
            foreach(int sector in occupied)sectors[sector]=default;
            occupied.Clear();
            if(source!=archive)
            {
                source=archive;
                Array.Clear(transmitted,0,transmitted.Length);
                read=packets=0;
            }
            // Only index newly accepted packets. The bounded ship inventory is
            // overlaid separately so a lost packet reveals its predecessor.
            while(read<archive.Items.Count)
            {
                var r=archive.Items[read++].Data;
                if(!Matches(r))continue;
                int id=SurveyGrid.Index(r.latitude,r.longitude);
                if(transmitted[id]==null || Newer(r,transmitted[id]))transmitted[id]=r;
                packets++;
            }
            Received=packets;
            OnBoard=0;
            Latest=-1;
            Low=High=LowAltitude=HighAltitude=0;
            for(int i=0;i<transmitted.Length;i++)
                if(transmitted[i]!=null)
                {
                    occupied.Add(i);
                    sectors[i]=new Observation(transmitted[i],false);
                }
            if(flight!=null && !flight.Broken)
                foreach(var p in flight.Records)
                    if(archive.Lookup(p.data.id)==null)AddOnBoard(p.data);

            foreach(int i in occupied)
            {
                var r=sectors[i].Reading;
                LowAltitude=Latest<0?r.altitude:Math.Min(LowAltitude,r.altitude);
                HighAltitude=Latest<0?r.altitude:Math.Max(HighAltitude,r.altitude);
                double v=Value(r);
                Low=Latest<0?v:Math.Min(Low,v);
                High=Latest<0?v:Math.Max(High,v);
                if(Latest<0 || Newer(r,sectors[Latest].Reading))Latest=i;
            }
        }

        static bool Newer(ScienceReading a,ScienceReading b)=>a.seconds!=b.seconds?a.seconds>b.seconds:
            a.nanos!=b.nanos?a.nanos>b.nanos:string.CompareOrdinal(a.id,b.id)>0;

        bool Matches(ScienceReading r)=>r.body==Body && r.kind==Sensor &&
            (Sensor!=K.Radar || r.surveyed && (!Slope || r.water==1));

        void AddOnBoard(ScienceReading r)
        {
            if(!Matches(r))return;
            OnBoard++;
            int index=SurveyGrid.Index(r.latitude,r.longitude);
            var prior=sectors[index].Reading;
            if(prior==null)occupied.Add(index);
            else if(!Newer(r,prior))return;
            sectors[index]=new Observation(r,true);
        }
    }
}

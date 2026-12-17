using System;
using System.Collections.Generic;

namespace OrbitalApes.Celestial
{
    // Body-fixed great circle on the reference sphere. East is increasing longitude.
    // The azimuth is local at departure, not a constant-heading course.
    public readonly struct SurfaceLeg
    {
        public readonly double Metres;
        public readonly double? AzimuthDegrees;
        public readonly double East,North;

        public SurfaceLeg(double latitude,double longitude,double toLatitude,double toLongitude,double radius)
        {
            if(!(radius>0 && double.IsFinite(radius)) || !(Math.Abs(latitude)<=90 && Math.Abs(toLatitude)<=90 &&
                Math.Abs(longitude)<=180 && Math.Abs(toLongitude)<=180))throw new ArgumentOutOfRangeException();
            const double degrees=Math.PI/180;
            double a=latitude*degrees,b=toLatitude*degrees,d=(toLongitude-longitude)*degrees;
            double x=Math.Cos(b)*Math.Sin(d);
            double y=Math.Cos(a)*Math.Sin(b)-Math.Sin(a)*Math.Cos(b)*Math.Cos(d);
            double z=Math.Sin(a)*Math.Sin(b)+Math.Cos(a)*Math.Cos(b)*Math.Cos(d);
            // atan2 retains metre-scale accuracy at the date line and near antipodes.
            double r=Math.Sqrt(x*x+y*y);
            Metres=radius*Math.Atan2(r,z);
            if(r<1e-13)
            {
                if(z>0)Metres=0;
                East=North=0;
                AzimuthDegrees=null;
                return;
            }
            East=Metres*x/r;
            North=Metres*y/r;
            AzimuthDegrees=Math.Abs(latitude)==90 ? (double?)null : (Math.Atan2(x,y)/degrees+360)%360;
        }

        public bool Projectable=>Metres==0 || East!=0 || North!=0;
    }

    // Only received H2 packets constitute reconnaissance. No hidden atlas samples,
    // interpolated terrain, score, or requirement to finish a mission.
    public sealed class RadarSurvey
    {
        public static bool Accepts(ScienceReading r)=>r!=null && r.kind==ModuleKind.Radar &&
            r.body=="elyria" && r.surveyed && r.third>=0 && r.third<=90 && r.value>=0 && Experiment.Valid(r);

        public readonly struct Spot
        {
            public readonly ScienceReading Data;
            public readonly SurfaceLeg Leg;
            public readonly int Number;
            internal Spot(ScienceReading r,SurfaceLeg leg,int number){Data=r;Leg=leg;Number=number;}
        }

        public readonly IReadOnlyList<Spot> Points;
        public readonly int Origin;
        public readonly double Radius;
        public readonly double Span;
        public readonly int Dry,Ocean,Lakes;

        public RadarSurvey(ResearchArchive archive,string originId,double radius,
            bool sameFlight=false,ExpeditionNotebook.Page page=null)
        {
            var a=archive.Lookup(originId)?.Data;
            if(!Accepts(a))throw new ArgumentException("Expected an archived H2 reading",nameof(originId));
            var selected=page==null?null:new HashSet<string>(page.Links);
            if(selected!=null && !selected.Contains(originId))throw new ArgumentException("Origin outside page",nameof(page));
            Radius=radius;
            var rows=new List<Spot>();
            int number=0;
            foreach(var item in archive.Items)
            {
                var b=item.Data;
                if(!Accepts(b))continue;
                number++;
                if(sameFlight && b.flight!=a.flight || selected!=null && !selected.Contains(b.id))continue;
                var leg=new SurfaceLeg(a.latitude,a.longitude,b.latitude,b.longitude,radius);
                if(a.id==b.id)Origin=rows.Count;
                Span=Math.Max(Span,leg.Metres);
                rows.Add(new Spot(b,leg,number));
                switch(b.water){case 0: Ocean++;break;case 1: Dry++;break;case 2: Lakes++;break;}
            }
            Points=rows.AsReadOnly();
        }

        public int IndexOf(string id)
        {
            for(int i=0;i<Points.Count;i++)if(Points[i].Data.id==id)return i;
            return -1;
        }

        // Local evidence at the cursor. A repeat over a single site is not area coverage.
        // Over water the beam measures the reflecting surface, not the bed.
        public readonly struct Vicinity
        {
            public readonly int Dry,Water;
            public readonly double Lowest,Highest,Steepest,Farthest;
            public Vicinity(RadarSurvey survey,int centre,double within)
            {
                if(!(within>0 && double.IsFinite(within)))throw new ArgumentOutOfRangeException(nameof(within));
                Dry=Water=0;
                Lowest=Highest=Steepest=Farthest=0;
                var a=survey.Points[centre].Data;
                foreach(var spot in survey.Points)
                {
                    var b=spot.Data;
                    double d=centre==survey.Origin ? spot.Leg.Metres :
                        new SurfaceLeg(a.latitude,a.longitude,b.latitude,b.longitude,survey.Radius).Metres;
                    if(d>within)continue;
                    Farthest=Math.Max(Farthest,d);
                    if(b.water!=1){Water++;continue;}
                    Lowest=Dry==0?b.aux:Math.Min(Lowest,b.aux);
                    Highest=Dry==0?b.aux:Math.Max(Highest,b.aux);
                    Steepest=Math.Max(Steepest,b.third);
                    Dry++;
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Pair only identical accepted instants in a single flight. A later flight
    // can start at the very same AE0 date. It must not fill gaps in this one.
    internal sealed class FlightLoads
    {
        internal sealed class Pass
        {
            readonly Dictionary<decimal,ScienceReading> pending=new();
            readonly HashSet<decimal> complete=new();
            public int Pairs {get;private set;}
            // Decisions keep the same maxima even when more packets of
            // this very flight are analysed between the two experiments.
            public Pass Peaks()=>new Pass
            {
                Pressure=Pressure,Heat=Heat,Skin=Skin,low=low,high=high,Pairs=Pairs
            };
            public ScienceReading Pressure,Heat,Skin;
            double low=double.MaxValue,high=double.MinValue;
            public double AltitudeSpan=>Pairs>0?high-low:0;
            public bool Ready=>Pairs>=4 && AltitudeSpan>=5000 && Pressure.value>0 && Heat.third>0;

            public void Include(ScienceReading r)
            {
                decimal time=r.Instant.Total;
                if(complete.Contains(time))return;
                if(!pending.TryGetValue(time,out var other)){pending.Add(time,r);return;}
                if(other.kind==r.kind || Math.Abs(other.altitude-r.altitude)>1 ||
                    Math.Abs(other.latitude-r.latitude)>1e-5 || Math.Abs(other.longitude-r.longitude)>1e-5)return;
                pending.Remove(time);
                complete.Add(time);
                Pairs++;
                var q=r.kind==K.ImpactProbe?r:other;
                var t=r.kind==K.Pyrometer?r:other;
                if(Pressure==null || q.value>Pressure.value)Pressure=q;
                if(Heat==null || t.third>Heat.third)Heat=t;
                if(Skin==null || t.value>Skin.value)Skin=t;
                low=Math.Min(low,r.altitude);
                high=Math.Max(high,r.altitude);
            }
        }

        readonly Dictionary<string,Pass> passes=new();
        public Pass Best {get;private set;}
        public void Include(ScienceReading r)
        {
            if(r.mode!=SiteMode.Flight)return;
            if(!passes.TryGetValue(r.flight,out var pass))passes.Add(r.flight,pass=new Pass());
            pass.Include(r);
            if(Best==null || pass.Ready && !Best.Ready || pass.Ready==Best.Ready && pass.Pairs>Best.Pairs)
                Best=pass;
        }
    }
}

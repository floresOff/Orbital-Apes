using System;
using System.Collections.Generic;
using System.Linq;

namespace OrbitalApes.Celestial
{
    // A scientific prediction is frozen before the validation flight. It never
    // calls PhysicalAir, and never uses an input from the validation series.
    public sealed class DensityForecast
    {
        readonly ScienceReading[] anchors;
        readonly HashSet<string> excluded;
        readonly Dictionary<int,ScienceReading> checks=new();
        public IEnumerable<ScienceReading> Checks=>checks.Values;
        public ScienceReading Bottom=>anchors[0];
        public ScienceReading Top=>anchors[anchors.Length-1];
        public ScienceReading Worst {get;private set;}
        public double MaximumError {get;private set;}
        public int Count=>checks.Count;

        internal DensityForecast(Evidence e,bool segmented)
        {
            var samples=e.Samples.OrderBy(r=>r.altitude).ToArray();
            anchors=samples.Where((r,i)=>i==0 || i==samples.Length-1 || segmented && i%2==0).ToArray();
            excluded=new HashSet<string>(e.DensityFlights);
        }

        public double Predict(double altitude)
        {
            if(!(altitude>=Bottom.altitude && altitude<=Top.altitude))return double.NaN;
            int lo=0,hi=anchors.Length-1;
            while(hi-lo>1)
            {
                int mid=(lo+hi)/2;
                if(anchors[mid].altitude<altitude)lo=mid;
                else hi=mid;
            }
            return Between(anchors[lo],anchors[hi],altitude);
        }

        internal static double Between(ScienceReading a,ScienceReading b,double altitude)
        {
            double f=(altitude-a.altitude)/(b.altitude-a.altitude);
            return Math.Exp(Math.Log(a.value)*(1-f)+Math.Log(b.value)*f);
        }

        internal void Include(ScienceReading r)
        {
            if(excluded.Contains(r.flight) || r.altitude<=Bottom.altitude || r.altitude>=Top.altitude)return;
            int key=Evidence.Cell(r);
            if(checks.ContainsKey(key))return;
            checks.Add(key,r);
            double error=Math.Abs(Predict(r.altitude)/r.value-1);
            if(Worst!=null && error<=MaximumError)return;
            Worst=r;
            MaximumError=error;
        }
    }
}

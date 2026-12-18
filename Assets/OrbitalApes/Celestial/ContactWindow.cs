using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One forecast, on request only. Seconds from Epoch, KiB and joules.
    // The flight remains the sole authority on accepted time, power and delivery.
    public sealed class ContactWindow
    {
        public const int Strips=48;
        public readonly SimulationInstant Epoch;
        public readonly double Horizon,Open,Close,PeakRate,Step;
        public readonly string Reason;
        public readonly bool Truncated;
        public bool Available=>Close>Open;
        public double Duration=>Close-Open;
        public readonly int Evaluations;
        readonly UniversalArc arc;
        readonly int primary;
        readonly CelestialSystem system;
        readonly EngineeringCapability fitted;
        readonly ScienceBus hardware;
        readonly int configuration;
        readonly Downlink[] sample;
        readonly double3 station;
        public Downlink LinkAt(int i)=>sample[i];

        internal ContactWindow(SciencePayload payload,double3 receiver)
        {
            var site=payload.Site;
            Epoch=site.Frame.Instant;
            primary=site.Primary;
            system=site.Frame.System;
            station=receiver;
            fitted=payload.Archive.Graph.Capabilities;
            hardware=payload.Bus;
            configuration=payload.RadioRevision;
            if(payload.Broken){Reason="Аппарат потерян";return;}
            if(payload.Bus.Link.State==LinkState.NoAntenna)
            {
                Reason="Нет открытой включённой антенны";
                return;
            }
            if(site.Mode!=SiteMode.Flight || !site.Air.Vacuum || site.EngineFiring)
            {
                Reason=site.EngineFiring?"Для прогноза нужна дуга без тяги":
                    "Прогноз доступен в свободном полёте вне атмосферы";
                return;
            }
            arc=new UniversalArc(site.Local,site.Body.Mu,Epoch);
            var barrier=WarpSafety.Next(system,primary,arc);
            double entry=arc.Crossing(site.Body.Radius+site.Air.Top,false);
            Horizon=Math.Min(6*3600,Math.Min(2*arc.Period,entry));
            if(barrier.Pending)Horizon=Math.Min(Horizon,barrier.Seconds);
            if(!(Horizon>=1) || Epoch.Total+(decimal)Horizon>=long.MaxValue)
            {
                Reason="Конец расчётной дуги";
                return;
            }

            // Same snapshot, station rotation, sphere occlusion, range,
            // hardware and coding as a real transfer. Never advance the bus.
            int checks=0;
            Downlink At(double offset)
            {
                if(offset==0)return payload.Bus.Link;
                var date=SimulationInstant.FromSeconds(Epoch.Total+(decimal)offset);
                if(!arc.TryAt(date,out var state))return default;
                checks++;
                var sky=CelestialEphemeris.EvaluateAll(system,date);
                return hardware.Channel(sky,primary,state.Position,station,fitted);
            }
            bool Ready(double t)=>At(t).State==LinkState.Ready;
            double Edge(double lo,double hi,bool opens)
            {
                // Pick the reachable side of the final bracket.
                for(int i=0;i<20 && hi-lo>.01;i++)
                {
                    double mid=(lo+hi)*.5;
                    if(Ready(mid)==opens)hi=mid;
                    else lo=mid;
                }
                return opens?hi:lo;
            }
            int steps=(int)math.clamp(Math.Ceiling(Horizon/Math.Min(60,arc.Period/128)),96,384);
            Step=Horizon/steps;
            bool live=Ready(0);
            for(int i=1;i<=steps;i++)
            {
                double t=i*Step;
                bool next=Ready(t);
                if(live && !next){Close=Edge(t-Step,t,false);live=false;break;}
                if(!live && next)Open=Edge(t-Step,t,true);
                live=next;
            }
            if(live){Close=Horizon;Truncated=true;}
            if(!Available)
            {
                Reason="На этой дуге видимого окна не найдено";
                Evaluations=checks;
                return;
            }
            sample=new Downlink[Strips];
            for(int i=0;i<Strips;i++)
            {
                var radio=At(Open+Duration*(i+.5)/Strips);
                sample[i]=radio;
                PeakRate=Math.Max(PeakRate,radio.Rate);
            }
            Evaluations=checks;
        }

        public double Elapsed(ScienceSite site)=>(double)(site.Frame.Instant.Total-Epoch.Total);

        public bool Fits(SciencePayload payload)
        {
            if(payload==null || payload.Bus!=hardware || payload.Broken || !Available || payload.RadioRevision!=configuration ||
               payload.Archive.Graph.Capabilities!=fitted)return false;
            var site=payload.Site;
            if(site.Frame.System!=system || site.Primary!=primary || site.Mode!=SiteMode.Flight ||
               site.EngineFiring || !site.Air.Vacuum)return false;
            double elapsed=Elapsed(site);
            if(elapsed<0 || elapsed>=Close || !arc.TryAt(site.Frame.Instant,out var q))return false;
            return math.distance(q.Position,site.Local.Position)<=25 && math.distance(q.Velocity,site.Local.Velocity)<=.25;
        }

        // Sum the remainder of the pass. A fully saturated link is a ceiling,
        // not an assumption that the solar arrays will charge the batteries.
        public RadioBudget Budget(double elapsed,double queuedKiB)
        {
            if(!Available)return default;
            double capacity=0,joules=0;
            double dt=Duration/Strips;
            elapsed=Math.Max(elapsed,Open);
            for(int i=0;i<Strips;i++)
            {
                var link=sample[i];
                if(link.Rate<=0)continue;
                double seconds=math.clamp(Open+(i+1)*dt-elapsed,0,dt);
                double volume=seconds*link.Rate;
                double used=math.clamp(queuedKiB-capacity,0,volume);
                joules+=used/link.Rate*link.Watts;
                capacity+=volume;
            }
            return new RadioBudget(capacity,joules);
        }
    }

    public readonly struct RadioBudget
    {
        public readonly double CapacityKiB,TransmitJ;
        public RadioBudget(double capacity,double joules){CapacityKiB=capacity;TransmitJ=joules;}
    }
}

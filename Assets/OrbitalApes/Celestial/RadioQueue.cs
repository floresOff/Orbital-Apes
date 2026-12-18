using System.Collections.Generic;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class SciencePayload
    {
        // The last sample of a coast step must not grant an entire step of
        // downlink at acquisition, or lose it all at loss of signal.
        double RadioBoundary(in ScienceSite previous,in Downlink prior,double seconds)
        {
            bool before=prior.State==LinkState.Ready;
            if(before==(Bus.Link.State==LinkState.Ready) || previous.Primary!=site.Primary ||
               Active==null || seconds<.001)return 0;
            var arc=new UniversalArc(site.Local,site.Body.Mu,site.Frame.Instant);
            if(!arc.TryAt(previous.Frame.Instant,out var start) ||
               math.distance(start.Position,previous.Local.Position)>.25)return 0;
            decimal t=previous.Frame.Instant.Total;
            double lo=0,hi=seconds;
            for(int i=0;i<24 && hi-lo>.0001;i++)
            {
                double offset=(lo+hi)*.5;
                var date=SimulationInstant.FromSeconds(t+(decimal)offset);
                if(!arc.TryAt(date,out var state))return 0;
                var frame=CelestialEphemeris.EvaluateAll(site.Frame.System,date);
                var channel=Bus.Channel(frame,site.Primary,state.Position,station,Archive.Graph.Capabilities);
                if(before==(channel.State==LinkState.Ready))lo=offset;
                else hi=offset;
            }
            return before?lo:hi;
        }

        internal int RadioRevision {get;private set;}
        public ContactWindow NextContact()=>new(this,station);

        // A single, preemptive user choice, with FIFO fallback. The record
        // list stays in capture order for the logbook, galleries and awards.
        public bool SendFirst(Specimen p)
        {
            if(p==null || Broken || p.sent || p.unreadable || !log.records.Contains(p))return false;
            p.pending=true;
            foreach(var record in log.records)record.first=record==p;
            return Notify("Передать первой   ·   "+PartSpec.Get(p.data.kind).Code,true);
        }

        public double QueueView(List<Specimen> packets)
        {
            packets.Clear();
            double pending=0;
            foreach(var p in log.records)if(p.pending)
            {
                if(p.first)packets.Insert(0,p);
                else packets.Add(p);
                pending+=p.Size-p.uploaded;
            }
            return pending;
        }
    }
}

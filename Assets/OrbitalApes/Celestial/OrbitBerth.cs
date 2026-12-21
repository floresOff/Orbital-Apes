using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One dormant flight is a normal OA-VE save plus a small osculating
    // orbit for tracking. No Unity objects or free science during standby.
    [Serializable]
    public sealed class OrbitBerth
    {
        [SerializeField] long launch,seconds;
        [SerializeField] int nanos;
        [SerializeField] string ticket,ship,primary;
        [SerializeField] long x,y,z,dx,dy,dz;
        public long Launch=>launch;
        public string Ticket=>ticket;
        public string Ship=>ship;
        public SimulationInstant Epoch=>new(seconds,nanos);
        public string Primary=>primary;
        public Cartesian Origin=>new(new double3(math.asdouble(x),math.asdouble(y),math.asdouble(z)),
                                     new double3(math.asdouble(dx),math.asdouble(dy),math.asdouble(dz)));

        internal OrbitBerth(Expedition log,string id,ProbeFlight sim,string saved)
        {
            launch=log.launch;ticket=id;ship=saved;primary=sim.System[sim.Launch.Primary].Id;
            seconds=sim.State.Instant.Seconds;nanos=sim.State.Instant.Nanos;
            var p=sim.Working.Position;
            var v=sim.Working.Velocity;
            x=math.aslong(p.x);y=math.aslong(p.y);z=math.aslong(p.z);
            dx=math.aslong(v.x);dy=math.aslong(v.y);dz=math.aslong(v.z);
        }

        public UniversalArc Orbit(CelestialSystem system)
            =>new(Origin,system[system.Index(primary)].Mu,Epoch);

        public static bool Safe(ProbeFlight s)
        {
            if(s?.Vehicle==null || s.Vehicle.Crewed || !s.CanDrift || s.Recovery.Phase!=ReturnPhase.None ||
               s.Field.Multiple || s.State.Status!=FlightStatus.Flying || s.System[s.Launch.Primary].Id!=PlanetScienceProfile.Home)
                return false;
            var orbit=s.CurrentOrbit;
            return double.IsFinite(orbit.Period) && !WarpSafety.Next(s.System,s.Launch.Primary,orbit).Pending;
        }

        // Match the tracker to the fully decoded checkpoint, not just its id.
        public bool Matches(ProbeFlight s)=>Safe(s) && Epoch.Equals(s.State.Instant) &&
            s.System[s.Launch.Primary].Id==primary &&
            math.distance(Origin.Position,s.Working.Position)<.001 &&
            math.distance(Origin.Velocity,s.Working.Velocity)<.00001;
    }

    public sealed partial class SpaceProgram
    {
        public int InReserve=>record.berths?.Count??0;
        public OrbitBerth Berthed(long number)=>record.berths?.Find(b=>b.Launch==number);
        public OrbitBerth Station(int index)=>record.berths[index];
        public int CommandIndex=>ControlIndex(record);
        static int ControlIndex(Record r)
        {
            long delta=r.control==0?0:r.launches-r.control;
            if(delta<0 || delta>0 && delta>=r.missions.flights.Count)
                throw new InvalidDataException("Commanded flight index");
            return r.missions.flights.Count-1-(int)delta;
        }

        static void ValidateStations(Record r)
        {
            r.controlTicket=r.active;
            if(r.control<0 || r.control!=0 && r.control>=r.launches)
                throw new InvalidDataException("Duplicate control");
            bool Uncrewed(int i)
            {
                var f=r.missions.flights[i];
                return f.pilot==0 && f.Has(FlightFeat.Orbit) && !f.Has(FlightFeat.Lost) && !f.Has(FlightFeat.Recovered);
            }
            if(r.control!=0)
            {
                var bill=r.book.Find(p=>p.kind==AccountKind.Rollout && p.launch==r.control);
                if(!Guid.TryParseExact(bill.ticket,"N",out _) || r.missions.flights[ControlIndex(r)].pilot!=0 ||
                   !r.missions.flights[ControlIndex(r)].Has(FlightFeat.Orbit))
                    throw new InvalidDataException("Unknown tracked flight");
                r.controlTicket=bill.ticket;
            }
            if(r.berths==null || r.berths.Count==0)return;
            var used=new HashSet<long>{r.control==0?r.launches:r.control};
            foreach(var b in r.berths)
            {
                if(b==null || b.Launch<=r.launches-r.missions.flights.Count || b.Launch>r.launches ||
                   !used.Add(b.Launch) || !Uncrewed(r.missions.flights.Count-1-(int)(r.launches-b.Launch)) ||
                   r.book.Find(p=>p.kind==AccountKind.Rollout && p.launch==b.Launch).ticket!=b.Ticket ||
                   string.IsNullOrEmpty(b.Ship) || b.Primary!=PlanetScienceProfile.Home ||
                   !Guid.TryParseExact(b.Ticket,"N",out _) || !(math.length(b.Origin.Position)>0 &&
                   math.length(b.Origin.Velocity)>0 && math.all(math.isfinite(b.Origin.Position)) && math.all(math.isfinite(b.Origin.Velocity))))
                    throw new InvalidDataException("Invalid orbital inventory");
                _=b.Epoch;
            }
        }

        public bool CanStandBy(string ticket,ProbeFlight ship)=>
            OwnsFlight(ticket) && Current.pilot==0 && Current.Has(FlightFeat.Orbit) &&
            !Current.Has(FlightFeat.Lost) && OrbitBerth.Safe(ship);

        public OrbitBerth Park(string ticket,ProbeFlight ship,string saved)=>
            !string.IsNullOrEmpty(saved) && CanStandBy(ticket,ship)?new OrbitBerth(Current,ticket,ship,saved):null;

        bool Stow(Record next,OrbitBerth outgoing,OrbitBerth incoming)
        {
            if(incoming==null && outgoing==null)return true;
            var fleet=next.berths==null?new List<OrbitBerth>():new List<OrbitBerth>(next.berths);
            if(incoming!=null && !fleet.Remove(incoming))return false;
            if(outgoing!=null)
            {
                if(!OwnsFlight(outgoing.Ticket) || outgoing.Launch!=Current.launch)return false;
                fleet.Add(outgoing);
            }
            next.berths=fleet;
            return true;
        }

        public bool ReleasedCommand=>Current.Has(FlightFeat.Lost) || record.control==0 && record.reused;

        // The newest paid rollout and the station under command are separate.
        // Switching has no invoice and never re-opens a recovery payout.
        public bool TakeCommand(OrbitBerth incoming,OrbitBerth outgoing,string centre,string ship)
        {
            if(!Ready || incoming==null || string.IsNullOrEmpty(centre) || string.IsNullOrEmpty(ship))return false;
            if(outgoing==null && !ReleasedCommand)return false;
            var next=Begin();
            if(!Stow(next,outgoing,incoming))return false;
            next.control=incoming.Launch==Launches?0:incoming.Launch;
            next.centre=centre;next.probe=ship;
            if(!Commit(next))return false;
            liveAscent=null;sampledLaunch=0;
            return true;
        }
    }
}

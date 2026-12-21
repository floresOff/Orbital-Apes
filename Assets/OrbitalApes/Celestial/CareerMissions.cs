using System;
using System.Collections.Generic;
using System.IO;
using K=OrbitalApes.Celestial.ModuleKind;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Celestial
{
    // A compact read model of the existing archive. O(1) updates during a
    // survey, even when a previously transmitted sample is later recovered.
    sealed class ProgrammeResearch
    {
        readonly HashSet<Proof> found=new();
        readonly HashSet<int> layers=new();
        readonly HashSet<K> observed=new();
        readonly HashSet<K> analyses=new();
        public bool Studied(K k)=>analyses.Contains(k);
        public bool Photograph {get;private set;}
        public bool CelestialTarget {get;private set;}
        public bool ReturnedSample {get;private set;}
        readonly HashSet<string> visited=new();
        // Keep only the two latest delivered, studied records per channel
        // from distinct flights. Analysis can be out of order or a batch.
        readonly Dictionary<string,(Finding recent,Finding other)> repeats=new();
        public bool Observed(K kind)=>observed.Contains(kind);
        public bool Visited(string target)=>visited.Contains(target);
        void Index(Finding item)
        {
            var r=item.Data;
            if(r.Physical && (!item.Material || !r.surveyed) ||
                r.kind==K.Magnetometer && !r.UsableField || r.HasImage)return;
            string channel=ScienceKnowledgeGraph.Key(r);
            repeats.TryGetValue(channel,out var pair);
            var (recent,other)=pair;
            if(recent==null || item.Index>recent.Index)
            {
                if(recent!=null && r.flight!=recent.Data.flight)other=recent;
                recent=item;
            }
            else if(r.flight!=recent.Data.flight && (other==null || item.Index>other.Index))other=item;
            repeats[channel]=(recent,other);
        }

        public bool Repeated(ScienceReading origin,int after)
        {
            if(!repeats.TryGetValue(ScienceKnowledgeGraph.Key(origin),out var pair))return false;
            var repeat=pair.recent.Data.flight==origin.flight?pair.other:pair.recent;
            return repeat!=null && repeat.Index>=after;
        }
        public bool Has(Proof proof)=>found.Contains(proof);
        public int Layers=>layers.Count;
        public void Read(Finding item)
        {
            var r=item.Data;
            if(r.body!=PlanetScienceProfile.Home)return;
            observed.Add(r.kind);
            if((r.HasImage || r.kind==K.Telescope) && !string.IsNullOrEmpty(r.target))visited.Add(r.target);
            if(r.mode==SiteMode.Flight && r.altitude>=5000)found.Add(Proof.Signal);
            if(!item.Studied)return;
            analyses.Add(r.kind);
            Photograph|=r.HasImage;
            CelestialTarget|=(r.HasImage || r.kind==K.Telescope) && !string.IsNullOrEmpty(r.target) && r.target!=r.body;
            ReturnedSample|=item.Material;
            Index(item);
            found.Add(Proof.Analysis);
            if((r.kind==K.Barometer || r.kind==K.Densimeter) && r.value>0)
            {
                layers.Add(Experiment.Layer(r));
                if(layers.Count>=3)found.Add(Proof.LocalLab);
            }
            if(item.Material && r.mode==SiteMode.Water)found.Add(Proof.LocalOcean);
            if(r.kind!=K.Telescope && !r.HasImage)return;
            switch(r.target)
            {
                case "selena":found.Add(Proof.Selena);break;
                case "phobris":found.Add(Proof.Phobris);break;
                case "ignis":case "vespera":case "rubis":found.Add(Proof.Inner);break;
                case "titanor":case "kronos":found.Add(Proof.Giant);break;
                case "nerea":case "nox":found.Add(Proof.Ice);break;
            }
            if(Has(Proof.Selena) && Has(Proof.Phobris))found.Add(Proof.DoubleMoon);
        }
    }

    [Serializable] public struct ProgrammeEvent
    {
        public string id;
        public long launch,seconds;
        public double elapsed;
        public int amount;
        public Achievement Goal
        {
            get
            {
                for(int i=0;i<ProgrammeGuide.Goals.Count;i++)
                    if(ProgrammeGuide.Goals[i].Id==id)return ProgrammeGuide.Goals[i];
                throw new InvalidDataException("Programme event");
            }
        }
    }

    public sealed partial class SpaceProgram
    {
        [Serializable] sealed class Missions
        {
            public List<Agreement> jobs=new();
            public List<ProgrammeEvent> firsts=new();
            public List<Expedition> flights=new();
            public Missions Copy()=>new(){jobs=new(jobs),firsts=new(firsts),flights=new(flights)};
            public Expedition Current=>flights.Count==0?default:flights[flights.Count-1];
            public bool Has(string id)
            {
                for(int i=0;i<firsts.Count;i++)if(firsts[i].id==id)return true;
                return false;
            }
        }

        public int ContractCount=>record.missions.jobs.Count;
        public Agreement Contract(int i)=>record.missions.jobs[i];
        public int AchievementCount=>record.missions.firsts.Count;
        public ProgrammeEvent Milestone(int i)=>record.missions.firsts[i];
        public int Flights=>record.missions.flights.Count;
        public Expedition Flight(int i)=>record.missions.flights[i];
        public Expedition Current=>CommandIndex<0?default:record.missions.flights[CommandIndex];
        public int StudiedLayers=>Fund.Archive.Results.Layers;
        public bool Achieved(string id)=>record.missions.Has(id);
        public int ActiveContracts
        {
            get {int n=0;foreach(var a in record.missions.jobs)if(a.Active)n++;return n;}
        }
        public long Sum(AccountKind kind)
        {
            long sum=0;
            foreach(var payment in record.book)if(payment.kind==kind)sum+=payment.amount;
            return sum;
        }
        public int Done(Programme id)
        {
            int n=0;
            foreach(var entry in record.missions.firsts)if(entry.Goal.Programme==id)n++;
            return n;
        }

        public bool Offered(string id)
        {
            foreach(var a in record.missions.jobs)
                if(a.terms.id==id && (a.Active || a.Succeeded))return false;
            return true;
        }

        public IReadOnlyList<ContractTerms> Notices=>MissionOpportunitySystem.Evaluate(this);
        public bool Accept(string id,long seconds)
        {
            if(!Ready || !Offered(id))return false;
            foreach(var terms in Notices)if(terms.id==id)
            {
                var next=Begin();
                var current=Current;
                // The paid rocket on the pad counts. No retrospective flight
                // awards for a mission signed after ignition.
                long first=Launches+(current.launch!=0 && !current.Has(F.Released) && !current.Has(F.Lost)?0:1);
                next.missions.jobs.Add(new Agreement{terms=terms,after=AcceptedAt(terms),
                    first=first,signed=seconds});
                return Commit(next);
            }
            return false;
        }

        public bool Withdraw(int index,long seconds)
        {
            if(!Ready || (uint)index>=ContractCount || !Contract(index).Active)return false;
            var next=Begin();
            var job=next.missions.jobs[index];
            job.state=ContractState.Withdrawn;
            job.closed=seconds;
            next.missions.jobs[index]=job;
            return Commit(next);
        }

        static void RegisterFlight(Record r,string name,long launch,Astronaut aboard=default,long? date=null,AscentLog profile=null)
        {
            var m=r.missions;
            for(int i=0;i<m.jobs.Count;i++)
            {
                var a=m.jobs[i];
                if(!a.Active || !a.terms.singleAttempt || a.first>=r.launches)continue;
                a.launch=m.Current.launch;
                a.state=ContractState.Replaced;
                m.jobs[i]=a;
            }
            m.flights.Add(new Expedition{profile=profile,launch=launch,name=name,pilot=aboard.Id,skills=aboard.Skills,
                dated=date.HasValue,seconds=date??0});
        }

        // Credit and proof are written under the same optimistic lock.
        // Clock rewinds, a repeated frame or a reopened save never mint coins.
        static void Grant(Record r,AccountKind kind,string ticket,string title,int amount)
        {
            if(amount==0)return;
            r.earned=checked(r.earned+amount);
            Append(r,new ProgramPayment{kind=kind,ticket=ticket,launch=r.launches,name=title,amount=amount});
        }

        bool AdvanceContract(ref Agreement a,Expedition flight,long seconds)
        {
            bool science=a.terms.Research;
            if(a.Active)
            {
                if(science)
                {
                    if(!Delivered(ref a))return false;
                }
                else
                {
                    if(flight.launch<a.first)return false;
                    if(!flight.Has(a.terms.required))
                    {
                        if(!a.terms.singleAttempt || !flight.Has(F.Lost))return false;
                        a.state=ContractState.Lost;
                        a.launch=flight.launch;
                        a.closed=seconds;
                        return true;
                    }
                }
                a.state=ContractState.Complete;
                a.launch=science?Launches:flight.launch;
                a.closed=seconds;
            }
            if(a.state==ContractState.Complete &&
                (science?Supplement(a):
                    a.launch==flight.launch && flight.Has(a.terms.optional)))
                a.state=ContractState.WithBonus;
            return !a.Active;
        }

        int lastReview=-1;
        public string LastRecognition {get;private set;}
        public delegate string MissionSave(out string ship);
        public bool Review(string ticket,ProbeFlight sim,bool outside,long seconds,MissionSave capture=null,Specialty work=0,string field=null)
        {
            LastRecognition=null;
            if(!Ready)return false;
            var archive=Fund.Archive;
            bool research=archive.Graph.Revision!=lastReview;
            var current=Current;
            bool flown=OwnsFlight(ticket) && current.launch>0 && sim?.Vehicle!=null;
            bool changed=false;
            if(flown)
            {
                // Old paid saves may only establish who was on board when
                // the flight is first restored. A changed roster applies at the pad.
                if(current.pilot<0)
                {
                    current.pilot=sim.Vehicle.Crewed?CrewRoster.Founder:0;
                    current.skills=sim.Vehicle.Crewed?Specialty.Pilot:0;
                    changed=true;
                }
                if((current.pilot>0)!=sim.Vehicle.Crewed)return false;
                ObserveAscent(current,sim,field);
                var performed=work&current.skills;
                changed|=(performed&~current.work)!=0;
                current.work|=performed;
                double oldPeriod=current.coastPeriod,oldStart=current.coastStart;
                var flags=current.Observe(sim,outside);
                changed|=flags!=current.feats || oldPeriod!=current.coastPeriod || oldStart!=current.coastStart;
                current.feats=flags;
            }
            if(!changed && !research)return false;

            Record next=null;
            if(changed)
            {
                next=Begin();
                current.profile=next.missions.flights[CommandIndex].profile;
                next.missions.flights[CommandIndex]=current;
            }
            string text=null;
            for(int i=0;i<ProgrammeGuide.Goals.Count;i++)
            {
                var goal=ProgrammeGuide.Goals[i];
                if(goal.Proof==Proof.Flight?!changed || !current.Has(goal.Feat):
                    !research || !archive.Results.Has(goal.Proof))continue;
                if(Achieved(goal.Id))continue;
                next??=Begin();
                next.missions.firsts.Add(new ProgrammeEvent{id=goal.Id,amount=goal.Grant,
                    launch=goal.Proof==Proof.Flight?current.launch:Launches,seconds=seconds,elapsed=flown?sim.Elapsed:0});
                Grant(next,AccountKind.Milestone,goal.Id,goal.Title,goal.Grant);
                text??=goal.Title;
            }
            for(int i=0;i<ContractCount;i++)
            {
                var job=Contract(i);
                if(job.terms.Research?!research:!changed)continue;
                if(!job.Active && job.state!=ContractState.Complete)continue;
                var was=job.state;
                if(!AdvanceContract(ref job,current,seconds) || job.state==was)continue;
                next??=Begin();
                next.missions.jobs[i]=job;
                var terms=job.terms;
                if(job.Succeeded)
                {
                    if(was==ContractState.Open)
                        Grant(next,AccountKind.Contract,terms.id,terms.title,terms.reward);
                    if(job.state==ContractState.WithBonus)
                        Grant(next,AccountKind.Bonus,terms.id,terms.title,terms.bonus);
                    text=terms.title;
                }
                else text="Попытка завершена. Можно повторить заказ";
            }
            if(next!=null)
            {
                long paid=next.earned-Earned;
                int recorded=Payments;
                if(flown && capture!=null)next.centre=capture(out next.probe);
                if(!Commit(next))return false;
                int awards=next.book.Count-recorded;
                if(awards>1 && paid>0)text="Начисления за рейс    × "+awards;
                if(text!=null)LastRecognition=text+(paid>0?$"    +{paid:N0} БК":"");
            }
            lastReview=archive.Graph.Revision;
            return next!=null;
        }

        static void ValidateMissions(Record r)
        {
            var m=r.missions;
            if(m?.jobs==null || m.firsts==null || m.flights==null)
                throw new InvalidDataException("Mission version");

            var receipts=new Dictionary<string,long>();
            foreach(var b in r.book)
                if(b.kind==AccountKind.Contract || b.kind==AccountKind.Bonus || b.kind==AccountKind.Milestone)
                    if(!receipts.TryAdd(b.kind+"/"+b.ticket,b.amount))
                        throw new InvalidDataException("Duplicate reward");
            void Paid(AccountKind kind,string key,long sum)
            {
                if(sum==0)return;
                string slug=kind+"/"+key;
                if(!receipts.TryGetValue(slug,out long paid) || paid!=sum)
                    throw new InvalidDataException("Unpaid reward");
                receipts.Remove(slug);
            }

            var badges=new HashSet<string>();
            foreach(var e in m.firsts)
            {
                if(e.amount<0 || !badges.Add(e.id) || e.launch<0 || e.launch>r.launches ||
                    !double.IsFinite(e.elapsed) || e.elapsed<0 ||
                    e.Goal.Id!=e.id || e.amount!=e.Goal.Grant)
                    throw new InvalidDataException("Milestone");
                Paid(AccountKind.Milestone,e.id,e.amount);
            }
            var unique=new HashSet<string>();
            foreach(var a in m.jobs)
            {
                if(!a.terms.Valid || a.after<0 || a.first<1 || a.first>r.launches+1 ||
                    (uint)a.state>(uint)ContractState.Replaced || a.launch<0 || a.launch>r.launches ||
                    (a.Active || a.Succeeded) && !unique.Add(a.terms.id) ||
                    a.Succeeded && (a.terms.Research?!Guid.TryParseExact(a.source,"N",out _):a.launch<a.first))
                    throw new InvalidDataException("Order");
                if(a.Succeeded)Paid(AccountKind.Contract,a.terms.id,a.terms.reward);
                if(a.state==ContractState.WithBonus)Paid(AccountKind.Bonus,a.terms.id,a.terms.bonus);
            }
            if(receipts.Count>0)throw new InvalidDataException("Unmatched mission reward");
            long previous=r.launches-m.flights.Count;
            if(previous<0 || previous>0 && !r.legacy || r.active?.Length>0 && m.Current.launch!=r.launches)
                throw new InvalidDataException("Missing flight");
            foreach(var f in m.flights)
            {
                if(f.launch!=++previous || (uint)f.feats>=(1<<17) || f.coastPeriod<0 ||
                   f.coastStart<0 || !double.IsFinite(f.coastPeriod+f.coastStart))
                    throw new InvalidDataException("Flight log");
                f.Log?.Validate();
            }
        }
    }
}

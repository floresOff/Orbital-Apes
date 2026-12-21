using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // Stored values. Append new categories at the end.
    public enum AccountKind { Endowment, Science, Support, LegacyRollouts, Rollout, Reuse, Milestone, Contract, Bonus, Facility, Trial, Recruit, Course }

    // A copy of a booking, never a reference into the mutable save. Index in
    // the book is the order of payment, even if the simulation clock is rewound.
    [Serializable]
    public struct ProgramPayment
    {
        public AccountKind kind;
        public string name;
        public long amount,remaining,launch;
        public long hardware,assembly,fuel,pad;
        [SerializeField] internal string ticket;
    }

    public sealed partial class SpaceProgram
    {
        public const int Format=9;
        public int InitialGrant=>Endowment(record.funding);
        public static int Endowment(StartFunding funding)=>funding switch
        {
            StartFunding.Standard=>Seed,
            StartFunding.Small=>12000,
            StartFunding.Large=>50000,
            _=>throw new ArgumentOutOfRangeException(nameof(funding))
        };
        public bool Imported=>record.legacy;
        public long Receipts=>InitialGrant+Fund.Total+Support+record.earned;
        public long Earned=>record.earned;
        public long BookedResearch=>record.minimumIncome;
        public int Payments=>record.book.Count+(Fund.Total>BookedResearch?1:0);

        public ProgramPayment Payment(int index)
        {
            if(index==record.book.Count && Fund.Total>BookedResearch)
                return ResearchLine(record,Fund.Total);
            return record.book[index];
        }

        static long Closing(Record r)=>r.book.Count==0?0:r.book[r.book.Count-1].remaining;

        static void Append(Record target,ProgramPayment payment)
        {
            payment.remaining=checked(Closing(target)+payment.amount);
            if(payment.remaining<0)throw new InvalidDataException("Overdraft");
            target.book.Add(payment);
        }

        // The archive is already durable when a packet is accepted. An open
        // statement includes that delta immediately. Coalesce before each disk
        // transaction instead of rewriting a flight file for every survey pixel.
        static ProgramPayment ResearchLine(Record target,long total)=>new()
        {
            kind=AccountKind.Science,amount=total-target.minimumIncome,
            remaining=Closing(target)+total-target.minimumIncome,launch=target.launches
        };

        static void OpenBook(Record r)
        {
            r.format=Format;
            r.book=new List<ProgramPayment>();
            r.missions=new Missions();
            Append(r,new ProgramPayment{kind=AccountKind.Endowment,amount=Endowment(r.funding)});
            if(!r.legacy)return;
            if(r.minimumIncome>0)Append(r,new ProgramPayment{kind=AccountKind.Science,amount=r.minimumIncome});
            if(r.support>0)Append(r,new ProgramPayment{kind=AccountKind.Support,amount=r.support});
            if(r.paid>0)Append(r,new ProgramPayment{kind=AccountKind.LegacyRollouts,amount=-r.paid,launch=r.launches});
        }

        Record Begin()
        {
            var next=record.Copy();
            next.book=new List<ProgramPayment>(record.book);
            next.missions=record.missions.Copy();
            FileAscent(next);
            if(Fund.Total>record.minimumIncome)Append(next,ResearchLine(record,Fund.Total));
            return next;
        }

        // The totals in the original envelope remain independently checkable.
        // Never reconstruct old item prices using today's workshop tariff.
        static void CheckBook(Record r)
        {
            if(r.book==null || r.book.Count==0)throw new InvalidDataException("No account");
            if(r.crewSince<0 || r.crewSince>r.launches || r.missions?.flights==null)
                throw new InvalidDataException("Missing crew log");
            var roster=new CrewRoster(r.id,r.naming);
            int nextFlight=0;
            long total=0,research=0,support=0,expenses=0,income=0,flights=0,last=0;
            string active=null;
            bool returned=false,legacy=false;
            GroundService built=GroundService.None;
            Kit certified=Kit.None;
            var ids=new HashSet<string>();
            for(int i=0;i<r.book.Count;i++)
            {
                var b=r.book[i];
                if(b.amount==0 || b.amount>long.MaxValue/4 || b.amount< -long.MaxValue/4 ||
                    (total+=b.amount)!=b.remaining || total<0 ||
                    i==0 && b.kind!=AccountKind.Endowment)
                    throw new InvalidDataException("Account balance");
                switch(b.kind)
                {
                    case AccountKind.Endowment when i==0 && b.amount==Endowment(r.funding):break;
                    case AccountKind.Science when b.amount>0:research+=b.amount;break;
                    case AccountKind.Support when b.amount>0:support+=b.amount;break;
                    case AccountKind.LegacyRollouts when r.legacy && !legacy && flights==0 && b.launch>0 && b.amount<0:
                        legacy=true;
                        flights=b.launch;expenses-=b.amount;
                        break;
                    case AccountKind.Recruit or AccountKind.Course when b.launch==flights && flights>=r.crewSince:
                        roster.Receipt(b,built);
                        expenses-=b.amount;
                        break;
                    case AccountKind.Trial when b.launch==flights:
                        certified=PartUpgrade.Receipt(b,certified);
                        expenses-=b.amount;
                        break;
                    case AccountKind.Facility when b.launch==flights:
                        built=PortProject.Receipt(b,built);
                        expenses-=b.amount;
                        break;
                    case AccountKind.Rollout when b.amount<0 && b.hardware>0 && b.assembly>0 && b.pad>0 && b.fuel>=0 &&
                        b.hardware<=-b.amount && b.assembly<=-b.amount && b.fuel<=-b.amount && b.pad<=-b.amount &&
                        b.hardware+b.assembly+b.fuel+b.pad==-b.amount && b.launch==flights+1 &&
                        Guid.TryParseExact(b.ticket,"N",out _) && ids.Add(b.ticket):
                        if(nextFlight>=r.missions.flights.Count || r.missions.flights[nextFlight].launch!=b.launch)
                            throw new InvalidDataException("Paid expedition");
                        roster.Manifest(r.missions.flights[nextFlight++],r.crewSince);
                        active=b.ticket;returned=false;
                        flights=b.launch;last=-b.amount;expenses+=last;
                        break;
                    case AccountKind.Reuse when b.amount>0 && active!=null && b.ticket==active &&
                        !returned && b.launch==flights && b.amount<last:
                        returned=true;income+=b.amount;
                        break;
                    case AccountKind.Contract:case AccountKind.Bonus:case AccountKind.Milestone:
                        if(b.amount<=0 || b.launch!=flights)throw new InvalidDataException("Mission payment");
                        income+=b.amount;
                        break;
                    default:throw new InvalidDataException("Account line");
                }
            }
            if(flights!=r.launches || (last!=0 && last!=r.lastCost) || research!=r.minimumIncome ||
                support!=r.support || expenses!=r.paid || income!=r.earned ||
                (active??"")!=(r.active??"") || returned!=r.reused)
                throw new InvalidDataException("Account reconciliation");
            if(certified!=r.kits)throw new InvalidDataException("Bench tests");
            if(built!=r.facilities || r.profile && (built&GroundService.Control)==0)
                throw new InvalidDataException("Ground services");
            ValidateMissions(r);
            ValidateStations(r);
            if(nextFlight!=r.missions.flights.Count || r.assigned<=0 || roster.Member(r.assigned).Id!=r.assigned)
                throw new InvalidDataException("Invalid appointment");
            r.roster=roster;
        }

        public bool OwnsFlight(string ticket)=>!string.IsNullOrEmpty(ticket) && record.controlTicket==ticket;
        public bool AwaitingReturn(string ticket)=>OwnsFlight(ticket) && record.control==0 && !record.reused;

        // Only hardware still on the physically recovered capsule counts.
        // Propellant, separation hardware, labour and launch fees are sunk.
        public bool ReturnEquipment(string ticket,ProbeFlight sim,string centre,string probe)
        {
            if(!AwaitingReturn(ticket) || sim?.Vehicle==null || !sim.Motor.Released || sim.Wrecked ||
                !sim.Recovery.Success || sim.Recovery.Hull.Failed || !sim.Recovery.Detached ||
                string.IsNullOrEmpty(centre) || string.IsNullOrEmpty(probe) || !Ready)return false;
            long hardware=0;
            foreach(var part in sim.Stack.Parts)
                if(sim.Stack.IsReturned(part))hardware+=LaunchQuote.PartPrice(part);
            long recovered=Math.Min(LastPrice-1,hardware*45/100);
            if(recovered<=0)return false;
            var next=Begin();
            next.centre=centre;next.probe=probe;
            next.earned+=recovered;
            next.reused=true;
            Append(next,new ProgramPayment{kind=AccountKind.Reuse,amount=recovered,launch=Launches,ticket=ticket});
            return Commit(next);
        }
    }
}

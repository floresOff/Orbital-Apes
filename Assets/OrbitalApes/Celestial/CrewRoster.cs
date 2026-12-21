using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Celestial
{
    // Bit values are recorded on every paid rollout. Do not renumber.
    [Flags] public enum Specialty
    {
        None=0,Pilot=1,Engineer=2,Scientist=4,Geologist=8,Biologist=16,Commander=32
    }

    public readonly struct Astronaut
    {
        public readonly int Id,Portrait,Sorties,Returns,InSpace,Outside;
        public readonly string First,Name;
        public readonly Specialty Primary,Skills;

        internal Astronaut(int id,int portrait,string first,string name,Specialty role,Specialty skills,
            int sorties=0,int returns=0,int inSpace=0,int outside=0)
        {
            Id=id;Portrait=portrait;First=first;Name=name;Primary=role;Skills=skills;
            Sorties=sorties;Returns=returns;InSpace=inSpace;Outside=outside;
        }

        public bool Can(Specialty role)=>role!=0 && (Skills&role)==role;
        public int Courses=>Count((int)(Skills&~Primary));
        public int Places=>Sorties==0?0:Returns>0 || InSpace>0?2:1;
        static int Count(int x){int n=0;while(x!=0){n++;x&=x-1;}return n;}
        internal Astronaut Trained(Specialty role)=>
            new(Id,Portrait,First,Name,Primary,Skills|role,Sorties,Returns,InSpace,Outside);
        internal Astronaut Record(in Expedition f)=>new(Id,Portrait,First,Name,Primary,Skills,
            Sorties+(f.Has(F.Crew)?1:0),Returns+(f.Has(F.CrewReturn)?1:0),
            InSpace+(f.Has(F.Space)?1:0),Outside+(f.Has(F.Spacewalk) || f.Has(F.Fieldwork)?1:0));
    }

    // One deterministic stream per profession. No rerolls from opening a
    // window, time warp or restoring a save. The step is coprime to 399, so the
    // 20 x 20 name pairs are unique even when the entire intake is exhausted.
    public sealed class CrewRoster
    {
        static readonly string[] Given={"Чип","Макс","Бруно","Коко","Джек","Оскар","Боб","Рико","Фред","Арчи",
            "Кэт","Луна","Молли","Зои","Миа","Кики","Рокси","Джесси","Белла","Ника"};
        static readonly string[] Family={"Бананов","Сун","Макаксон","Кинг","Бонго","Мартинез","Чимпсон","Гориллов","Понго","Бублик",
            "Кокос","Манго","Бамбуков","Хвостов","Пилотти","Орбитов","Ньютон","Ракетти","Звёздкин","Шимпански"};
        public const int Founder=1,Capacity=400,HiringCost=1900,CourseCost=1200;
        public static readonly IReadOnlyList<Specialty> Roles=Array.AsReadOnly(new[]{
            Specialty.Pilot,Specialty.Engineer,Specialty.Scientist,Specialty.Geologist,Specialty.Biologist,Specialty.Commander});
        public static string Title(Specialty role)=>role switch{
            Specialty.Pilot=>"Пилот",Specialty.Engineer=>"Инженер",Specialty.Scientist=>"Учёный",
            Specialty.Geologist=>"Геолог",Specialty.Biologist=>"Биолог",Specialty.Commander=>"Командир",
            _=>"Автоматика"};

        readonly Dictionary<int,Astronaut> team=new();
        readonly List<int> order=new();
        readonly int[] interviews={2,3,4,5,6,7};
        readonly int seed;
        readonly int stride;
        internal CrewRoster(string id,int naming)
        {
            seed=(int)(uint.Parse(id.Substring(0,8),NumberStyles.HexNumber,CultureInfo.InvariantCulture)%1000000);
            // Keep the earlier personnel records readable after changing how
            // the first shortlist is generated. A crew member keeps the name
            // on their signed hiring slip. Both walks cover all 399 pairs.
            if(naming is <0 or >1)throw new InvalidDataException("Intake version");
            stride=naming==0?53:43;
            if(naming==1)
            {
                // In six steps of 43 the first names have offsets 0,3,...,15
                // (plus one after a wrap). Leave the founder's call sign free.
                for(int i=0;i<Roles.Count;i++)
                {
                    if(Pair(i)%Given.Length==0){seed++;break;}
                }
            }
            Add(Describe(Founder));
        }

        int Pair(int index)=>1+(index*stride+seed)%(Capacity-1);
        Astronaut Describe(int id)
        {
            int pair=id==Founder?0:Pair(id-2);
            // A uniform number need not be tied to a profession.
            int look=id==Founder?0:1+((id-2)*23+seed/7)%63;
            var role=id==Founder?Specialty.Pilot:Roles[(id-2)%Roles.Count];
            string first=Given[pair%Given.Length];
            return new Astronaut(id,look,first,first+" "+Family[pair/Given.Length],role,role);
        }

        void Add(Astronaut member)
        {
            team.Add(member.Id,member);
            order.Add(member.Id);
            if(member.Id!=Founder)interviews[(member.Id-2)%Roles.Count]+=Roles.Count;
        }

        public int Count=>order.Count;
        public Astronaut At(int index)=>team[order[index]];
        public Astronaut Member(int id)=>team.TryGetValue(id,out var member)?member:default;
        public Astronaut Candidate(int index)=>(uint)index>=interviews.Length || interviews[index]>Capacity?
            default:Describe(interviews[index]);
        public bool CanRecruit(int id)=>id>=2 && id<=Capacity && interviews[(id-2)%Roles.Count]==id;
        public bool CanStudy(int id,Specialty role)
        {
            if(!team.TryGetValue(id,out var member) || member.Can(role) || member.Courses>=member.Places)return false;
            foreach(var r in Roles)if(role==r)return true;
            return false;
        }

        internal static string Mark(int id,Specialty role)=>FormattableString.Invariant($"{id}/{(int)role}");
        internal void Receipt(in ProgramPayment bill,GroundService buildings)
        {
            bool hire=bill.kind==AccountKind.Recruit;
            var fields=bill.ticket?.Split('/');
            if(fields?.Length!=2 ||
                !int.TryParse(fields[0],NumberStyles.None,CultureInfo.InvariantCulture,out int id) ||
                !int.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out int kind) ||
                bill.ticket!=Mark(id,(Specialty)kind) || bill.amount!=-(hire?HiringCost:CourseCost) ||
                bill.remaining<SpaceProgram.Reserve || bill.hardware!=0 || bill.assembly!=0 || bill.fuel!=0 || bill.pad!=0)
                throw new InvalidDataException("Crew receipt");
            if(hire && CanRecruit(id) && kind==0)Add(Describe(id));
            else if(!hire && (buildings&GroundService.Training)!=0 && CanStudy(id,(Specialty)kind))
                team[id]=team[id].Trained((Specialty)kind);
            else throw new InvalidDataException("Crew enrolment");
            if(bill.name!=team[id].Name)throw new InvalidDataException("Crew name");
        }

        internal void Manifest(in Expedition flight,long earlier)
        {
            bool crewFacts=(flight.feats&(F.Crew|F.Spacewalk|F.CrewReturn|F.Fieldwork))!=0;
            if(flight.launch<=earlier)
            {
                if(flight.pilot is < -1 or > Founder || flight.skills!=(flight.pilot==Founder?Specialty.Pilot:0))
                    throw new InvalidDataException("Legacy manifest");
            }
            else if(flight.pilot<0 || Member(flight.pilot).Id!=flight.pilot || flight.skills!=Member(flight.pilot).Skills)
                throw new InvalidDataException("Flight qualifications");
            if(flight.pilot<=0 && crewFacts || flight.pilot>0 && flight.Has(F.Probe) ||
                flight.Has(F.CrewReturn) && !flight.Has(F.Recovered|F.Crew) ||
                flight.Has(F.Crew) && !flight.Has(F.Ascent) || (flight.work&~flight.skills)!=0)
                throw new InvalidDataException("Flight crew");
            if(flight.pilot>0)team[flight.pilot]=team[flight.pilot].Record(flight);
        }
    }

    public sealed partial class SpaceProgram
    {
        public CrewRoster Crew=>record.roster;
        public Astronaut Assigned=>Crew.Member(record.assigned);
        public bool Assign(int id)
        {
            if(!Ready || id<=0 || Crew.Member(id).Id!=id)return false;
            if(record.assigned==id)return true;
            var next=Begin();
            next.assigned=id;
            return Commit(next);
        }
        public bool Recruit(int id)=>Crew.CanRecruit(id) && Enrol(id,Specialty.None);
        public bool Train(int id,Specialty role)=>Built(GroundService.Training) &&
            Crew.CanStudy(id,role) && Enrol(id,role);
        bool Enrol(int id,Specialty role)
        {
            bool hire=role==0;
            int price=hire?CrewRoster.HiringCost:CrewRoster.CourseCost;
            if(!Ready || ConstructionBudget<price)return false;
            var next=Begin();
            next.paid+=price;
            var person=hire?Crew.Candidate((id-2)%CrewRoster.Roles.Count):Crew.Member(id);
            Append(next,new ProgramPayment{kind=hire?AccountKind.Recruit:AccountKind.Course,
                ticket=CrewRoster.Mark(id,role),launch=Launches,name=person.Name,amount=-price});
            return Commit(next);
        }

        static void MigrateCrew(Record r)
        {
            if(r.assigned!=0 || r.crewSince!=0 || r.missions?.flights==null)
                throw new InvalidDataException("Mixed crew versions");
            r.assigned=CrewRoster.Founder;
            r.naming=1;
            r.crewSince=r.launches;
            for(int i=0;i<r.missions.flights.Count;i++)
            {
                var f=r.missions.flights[i];
                if(f.pilot!=0 || f.skills!=0 || f.work!=0)
                    throw new InvalidDataException("Mixed crew flight");
                if((f.feats&(F.Crew|F.CrewReturn|F.Spacewalk|F.Fieldwork))!=0)
                {f.pilot=CrewRoster.Founder;f.skills=Specialty.Pilot;}
                else if(!f.Has(F.Probe))f.pilot=-1; // No surviving manifest
                r.missions.flights[i]=f;
            }
        }
    }
}

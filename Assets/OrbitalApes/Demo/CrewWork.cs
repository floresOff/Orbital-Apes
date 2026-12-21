using OrbitalApes.Celestial;
using Unity.Mathematics;
using S=OrbitalApes.Celestial.Specialty;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        CrewSchedule duties;
        S crewWork;
        S Done=>crewWork|(Career?.OwnsFlight(programTicket)==true?Career.Current.work:S.None);
        int packetRevision=-1,flightReader;
        double crewHeight;
        bool showDuties;
        const S AllSkills=CrewSchedule.Switches|S.Geologist|S.Biologist;

        S CrewSkillsFor(ProbeFlight ship,string ticket)
        {
            if(ship==null || ship.Vehicle?.Crewed==false)return 0;
            if(Career==null)return AllSkills;
            if(!Career.OwnsFlight(ticket) || Career.Current.pilot<0)return S.Pilot;
            return Career.Current.skills;
        }

        internal S FlightSkills=>CrewSkillsFor(ContactFlight,programTicket);
        internal CrewSchedule Duties=>duties;
        static double FromPad(ProbeFlight s)=>math.length(s.Working.Position)-math.length(s.Stand);

        void BeginCrew(ProbeFlight s,CrewSchedule saved=default)
        {
            duties=saved;
            if(duties.slot==0)
            {
                duties.slot=1;
                for(int i=1;i<=ActionDeck.Count;i++)
                    if(CrewSchedule.Safe(flightActions.At(i))){duties.slot=i;break;}
            }
            crewWork=0;
            crewHeight=FromPad(s);
            packetRevision=-1;
            flightReader=0;
            showDuties=Career!=null;
            crewTool.Dirty=true;
        }

        bool CanRestoreCrew(ProbeFlight sim,string ticket,CrewSchedule schedule,ActionDeck deck,FieldBag pack,bool locked)
        {
            var skills=CrewSkillsFor(sim,ticket);
            if(Career?.OwnsFlight(ticket)==true && Career.Current.pilot>=0 &&
                (Career.Current.pilot>0)!=sim.Vehicle.Crewed)return false;
            if(!schedule.Valid(skills,sim.Vehicle,deck))return false;
            if(schedule.Active(S.Pilot) && (locked || sim.Recovery.Phase!=ReturnPhase.None ||
                FromPad(sim)>=CrewSchedule.ReturnHeight))return false;
            var pair=CrewExcursion.Required(pack?.walk?.task??FieldTask.None);
            return pair==0 || (skills&pair)!=0 && pack.data.Count<=FieldBag.Limit-2;
        }

        internal bool CanDelegate(S role)
        {
            if(!LaunchLab || ContactFlight.Wrecked || Outside || (FlightSkills&role)==0)return false;
            var ship=ContactFlight;
            return role switch{
                S.Pilot=>!stagingLocked && !ship.Motor.Released && CrewSchedule.Suitable(ship.Vehicle),
                S.Engineer=>Payload is {Broken:false} && !ship.Recovery.Detached,
                S.Scientist=>Research!=null && Research.Error==null,
                S.Commander=>CrewSchedule.Safe(flightActions?.At(duties.slot)),
                _=>false};
        }

        internal bool Delegate(S role)
        {
            if((role&CrewSchedule.Switches)==0 || ((int)role&((int)role-1))!=0)return false;
            if(duties.Active(role))duties.Set(role,false);
            else
            {
                if(!CanDelegate(role))return false;
                if(role==S.Commander)
                {
                    if(!duties.Arm(flightActions))return false;
                    crewHeight=FromPad(ContactFlight);
                }
                else duties.Set(role,true);
                if(role==S.Engineer)packetRevision=-1;
                if(role==S.Scientist)flightReader=0;
            }
            crewTool.Dirty=true;
            if(role==S.Pilot)uiDirty=true;
            return true;
        }

        void ClearDuty(S role)
        {
            if(!duties.Active(role))return;
            duties.Set(role,false);
            crewTool.Dirty=true;
        }

        void InspectOrders()
        {
            if(duties.Active(S.Commander) && !duties.Same(flightActions))
            {
                ClearDuty(S.Commander);
                FlightMessage("Команды изменены. Назначь высоту заново.");
            }
            crewTool.Dirty=true;
        }

        void GuardData()
        {
            if(!duties.Active(S.Engineer) || Outside || Payload is not {Broken:false} lab ||
                lab.Revision==packetRevision)return;
            if(lab.Exposed>0)
            {
                int safe=lab.Secure(automatic:true);
                if(safe>0)
                {
                    crewWork|=S.Engineer;
                    FlightMessage(CallSign+"   ·   Сохранено записей   "+safe);
                }
            }
            packetRevision=lab.Revision;
        }

        // Step on accepted physics states. Looking at the map, pausing, opening
        // a panel and restoring a snapshot never create an altitude crossing.
        void StepCrew()
        {
            if(!LaunchLab || duties.enabled==0)return;
            var ship=ContactFlight;
            if(ship.Wrecked){duties=default;return;}
            var previous=crewHeight;
            crewHeight=FromPad(ship);
            if(ship.Recovery.Detached)
            {
                ClearDuty(S.Pilot);
                ClearDuty(S.Engineer);
            }
            if(duties.Crossed(previous,crewHeight) && ship.Motor.Released)
            {
                int slot=duties.slot;
                bool available=!Outside && duties.Same(flightActions);
                ClearDuty(S.Commander);
                if(available)
                {
                    if(ExecuteSlot(ship,flightActions.At(slot)))crewWork|=S.Commander;
                }
                else FlightMessage("Группа "+slot+"   ·   пропуск, проверь экипаж и команды");
            }

            // An instrument group and cutoff can share a threshold. Take
            // readings and move eligible packets before the real separation.
            GuardData();
            if(duties.Active(S.Pilot) && ship.Motor.Released && crewHeight>=CrewSchedule.ReturnHeight)
            {
                ClearDuty(S.Pilot);
                if(!Outside && !stagingLocked && previous<CrewSchedule.ReturnHeight &&
                    crewHeight<CrewSchedule.ReturnHeight+200 && ship.Mode==PhysicsMode.Active &&
                    ship.NextEvent==ship.Vehicle.PodRow && ship.ExecuteEvent(Snapshot))
                {
                    SyncPayload();
                    ClearDuty(S.Engineer);
                    crewWork|=S.Pilot;
                    uiDirty=true;
                    FlightMessage(CallSign+"   ·   Капсула отделена, спуск на автоматике");
                }
                else FlightMessage("Проверь ступени. Отделение пропущено.");
            }
            if(duties.Active(S.Scientist) && !Outside)
            {
                int n=Research.StudyFlight(Payload?.FlightId,fieldKit?.flight,ref flightReader);
                if(n>0)
                {
                    crewWork|=S.Scientist;
                    FlightMessage(CallSign+"   ·   Изучено записей   "+n);
                }
            }
        }
    }
}

using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum AgencyPage { Overview, Finance, Invoice, Statement, Contracts, Programmes, Honours, Facilities, Science, Technology, Tree, Roster, Flights }
        AgencyPage agencyPage;
        int ledgerPick,ledgerFilter;
        bool InBay=>InRoom && Center.RoomId==0 && Workbench!=null;

        void OpenBudget()=>ShowAgency(InBay?AgencyPage.Invoice:AgencyPage.Finance);

        void ShowAgency(AgencyPage target)
        {
            if(Career==null)return;
            if(window!=Window.Budget)
            {
                backWindow=window;
                OpenWindow(Window.Budget);
                ledgerFilter=0;
                ledgerPick=-1;
            }
            programMessage=null;
            if(target==AgencyPage.Science && agencyPage!=target)
            {
                tray=Research.Items.Any(f=>!f.Studied)?Tray.Inbox:
                    Research.Graph.Programs.Any(d=>!d.Resolved)?Tray.Hypotheses:
                    Research.Graph.Journal.Count>0?Tray.Conclusions:Tray.Inbox;
                trayPick=null;trayPage=0;
            }
            trialResult=null;
            if(target==AgencyPage.Roster)OpenCrewOffice();
            if(target==AgencyPage.Flights && agencyPage!=target)SelectExpedition(Career.CommandIndex);
            agencyPage=target;
            approvingWorks=false;
            uiDirty=true;
        }

        static string Coins(long value)=>$"{value:N0} БК";
        static string CashChange(long amount)=>(amount>0?"+":"")+Coins(amount);

        void AgencyHeading(Transform p,string icon,string label,float x,float y,float width,Color? tone=null)
        {
            ui.Icon(p,icon,x+11,y,22,tone??Lavender);
            ui.CaptionAt(p,label,x+34,y,width-34,18,tone??Lavender,700);
        }

        RectTransform AgencyTile(Transform p,string label,string icon,string value,float x,float y,float w,Color? tint=null)
        {
            var tile=ui.Panel(p,x,y,w,124,Strip);
            ui.Icon(tile,icon,31,34,21,Lavender);
            ui.CaptionAt(tile,label,53,34,w-71,16,Secondary);
            ui.CaptionAt(tile,value,20,81,w-40,31,tint??OaTheme.Text,700);
            return tile;
        }

        // All agency views use the same frame and tab order. Only create the
        // selected page. No idle polling, and no UI writes to simulation time.
        void BuildAgency()
        {
            if(agencyPage==AgencyPage.Tree){DrawTree();return;}
            const int width=1464,height=856;
            var shell=ui.Panel(page,(W-width)/2,(H-height)/2,width,height);
            shell.name="Космическая программа";
            ui.Wordmark(shell,34,50);
            ui.Icon(shell,"ChevronRight",231,50,21,Disabled);
            ui.CaptionAt(shell,Career.Name,260,50,550,25,null,700);
            ui.Icon(shell,"Gem",1118,50,22,OaTheme.Focus);
            ui.CaptionAt(shell,Coins(Career.Balance),1145,50,218,23,OaTheme.Focus,700);
            ui.Tool(shell,"X",1414,50,Back,"Закрыть   Esc");
            ui.Rule(shell,32,89,1400);
            ui.Image(shell,null,283,117,1,607,Line);

            float nav=117;
            void Tab(AgencyPage id,string title,string glyph,bool also=false)
            {
                bool on=agencyPage==id || also;
                var row=ui.Hit(shell,title,31,nav,228,InBay?51:55,()=>ShowAgency(id),on?Active:null);
                ui.Icon(row.transform,glyph,27,28,21,on?Accent:Lavender);
                ui.CaptionAt(row.transform,title,52,28,165,18,on?Accent:OaTheme.Text,on?700:600);
                nav+=InBay?55:60;
            }
            Tab(AgencyPage.Overview,"Обзор","LayoutGrid");
            Tab(AgencyPage.Finance,"Финансы","ChartSpline",agencyPage==AgencyPage.Statement);
            if(InBay)Tab(AgencyPage.Invoice,"Смета","Scale");
            Tab(AgencyPage.Contracts,"Контракты","ClipboardCheck");
            Tab(AgencyPage.Programmes,"Программы","Waypoints");
            Tab(AgencyPage.Flights,"Полёты","Rocket");
            Tab(AgencyPage.Science,"Наука","Microscope");
            Tab(AgencyPage.Tree,"Технологии","Network",agencyPage==AgencyPage.Technology);
            Tab(AgencyPage.Facilities,"Инфраструктура","Warehouse");
            Tab(AgencyPage.Roster,"Экипаж","UsersRound");
            Tab(AgencyPage.Honours,"Достижения","BadgeCheck");
            var body=OaControls.Node(shell,"Рабочая область",312,117,1120,608);
            switch(agencyPage)
            {
                case AgencyPage.Invoice when InBay:DrawInvoice(body);break;
                case AgencyPage.Statement:DrawStatement(body);break;
                case AgencyPage.Finance:DrawFinances(body);break;
                case AgencyPage.Contracts:DrawBoard(body);break;
                case AgencyPage.Programmes:DrawProgrammes(body);break;
                case AgencyPage.Science:ScienceSummary(body);break;
                case AgencyPage.Technology:DrawTechnology(body);break;
                case AgencyPage.Facilities:DrawInfrastructure(body);break;
                case AgencyPage.Roster:DrawCrewOffice(body);break;
                case AgencyPage.Honours:DrawHonours(body);break;
                case AgencyPage.Flights:DrawFlights(body);break;
                default:DrawAgencyHome(body);break;
            }

            ui.Rule(shell,32,751,1400);
            ui.Button(shell,"Сохранить программу",32,774,284,54,()=>CheckpointProgram(),false,"Save");
            if(Career.Shortfall>0 && Career.Ready)
                ui.Button(shell,"Пополнить до "+Coins(SpaceProgram.Reserve),332,774,278,54,()=>{
                    programMessage=Career.Refill()?"Резерв поступил на счёт":Career.Error;
                    uiDirty=true;
                },false,"Plus",false,"Бесплатное пополнение до резерва. Возвращать эти деньги не нужно.");
            float start=Career.Shortfall>0?631:340;
            string info=programMessage??(Career.Shortfall>0?"Доступна помощь фонда":
                Career.Imported?"Сохранение перенесено из первой версии":"Программа № "+Career.Slot.ToString("00"));
            ui.CaptionAt(shell,info,start,801,1174-start,16,programMessage==null?Secondary:Lavender);
            ui.Button(shell,"Готово",1192,774,240,54,Back,true,"Check");
        }

        void DrawAgencyHome(RectTransform p)
        {
            var world=ui.Panel(p,0,0,1120,246,Strip);
            ui.Photo(world,"elyria",872,13,220);
            AgencyHeading(world,"MapPin","ЭЛИРИЯ    /    ВЕНЕЦ",30,43,570,OaTheme.Focus);
            ui.CaptionAt(world,Career.Name,30,106,800,38,null,700);
            ui.CaptionAt(world,MissionStatus,32,174,796,20,Secondary);
            AgencyTile(p,"Выкатки","Rocket",Career.Launches.ToString("N0"),0,270,352);
            ui.Hit(p,"Журнал выкаток",0,270,352,124,FlightHistory,null,"Аппараты и итоги запусков");
            AgencyTile(p,"В архиве","Database",Research.Items.Count.ToString("N0"),376,270,360);
            AgencyTile(p,"Научные темы","Microscope",Research.Topics.ToString("N0"),760,270,360);
            BoardNext(p);
            ui.Button(p,"Открыть финансы",0,548,286,56,OpenFinances,false,"ChartSpline");
            ui.Button(p,"Найти контракт",302,548,286,56,RecommendedOrder,false,"ClipboardCheck");
            ui.Button(p,"Все направления",604,548,300,56,()=>ShowAgency(AgencyPage.Programmes),false,"Waypoints");
            ui.Button(p,"Детали   "+Career.Technology.Available+" / "+PartSpec.All.Count,920,548,200,56,
                ()=>ShowAgency(AgencyPage.Tree),false,"Network",false,"Дерево технологий");
        }

        void OpenFinances()=>ShowAgency(AgencyPage.Finance);
    }
}

using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using S=OrbitalApes.Celestial.Specialty;
using F=OrbitalApes.Celestial.FlightFeat;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum FlightOffice { Team,Applicants,Journal }
        FlightOffice office;
        int enrollee,officePage,flightFilter;
        long manifest;
        S studying;
        bool approveCrew;
        Texture2D badges;

        void Portrait(Transform p,Astronaut person,float x,float y,float size)
        {
            if(person.Id==0)return;
            if(!badges)badges=Resources.Load<Texture2D>("Cadets");
            var pic=OaControls.Node(p,person.Name,x,y,size,size).gameObject.AddComponent<OaDisc>();
            int i=person.Portrait;
            pic.raycastTarget=false;
            pic.texture=badges;
            pic.crop=.984f;
            pic.uvRect=new Rect(i%8*.125f,(7-i/8)*.125f,.125f,.125f);
        }

        static string Occupation(S role)=>role switch{
            S.Pilot=>"Compass",S.Engineer=>"Wrench",S.Scientist=>"Microscope",
            S.Geologist=>"Pickaxe",S.Biologist=>"Leaf",S.Commander=>"Flag",_=>"Cpu"};
        static string Skill(S role)=>role switch{
            S.Pilot=>"Короткий полёт",S.Engineer=>"Страховка записей",S.Scientist=>"Разбор на связи",
            S.Geologist=>"Геологическая проба",S.Biologist=>"Атмосферная пара",
            S.Commander=>"Команда по высоте",_=>"Без экипажа"};
        static string Practice(S role)=>role switch{
            S.Pilot=>"На простой одноступенчатой ракете может отделить капсулу на высоте 150 м и включить автоспуск. Старт даёшь ты.",
            S.Engineer=>"Следит за памятью. Переносит записи со сбрасываемых деталей в свободные ячейки капсулы до отделения.",
            S.Scientist=>"Сразу разбирает доставленную телеметрию своего рейса. Фотографии, образцы и выводы остаются тебе.",
            S.Geologist=>"На выходе берёт пробу и измеряет силу тяжести в той же точке. Для двух записей нужны заряд и место в ранце.",
            S.Biologist=>"На выходе за один приём измеряет температуру и давление. В архиве обе записи можно сопоставить по месту и времени.",
            S.Commander=>"Выполняет выбранную безопасную группу действий на заданной высоте. Например, может включить посадочный свет на снижении.",
            _=>""};

        void CrewDesk()=>ShowAgency(AgencyPage.Roster);
        void OpenCrewOffice(FlightOffice target=FlightOffice.Team,int id=0,int pageIndex=0)
        {
            office=target;enrollee=id;officePage=pageIndex;
            manifest=0;studying=0;approveCrew=false;programMessage=null;
            flightFilter=target==FlightOffice.Journal?id:0;
            uiDirty=true;
        }

        void DrawCrewOffice(RectTransform p)
        {
            var c=Career.Crew;
            bool intake=office==FlightOffice.Applicants,inLog=office==FlightOffice.Journal;
            void Page(FlightOffice mode,string title,string icon,int x,int w)
            {
                ui.Button(p,title,x,0,w,50,()=>OpenCrewOffice(mode),false,icon,mode==office);
            }
            Page(FlightOffice.Team,"Отряд   "+c.Count,"UsersRound",0,160);
            Page(FlightOffice.Applicants,"Набор","Plus",170,122);
            Page(FlightOffice.Journal,"Журнал","BookOpen",302,146);
            var card=ui.Panel(p,469,0,651,606,Strip);
            if(inLog){DrawManifest(p,card);return;}

            const int batch=6;
            var people=new List<Astronaut>();
            for(int i=0;i<(intake?CrewRoster.Roles.Count:c.Count);i++)
            {
                var person=intake?c.Candidate(i):c.At(i);
                if(person.Id==0)continue;
                people.Add(person);
            }
            if(people.Count==0)
            {
                AgencyHeading(card,"UsersRound","Все кандидаты в отряде",32,50,578);
                ui.Button(card,"Мой отряд",32,103,276,54,()=>OpenCrewOffice(),true,"UsersRound");
                return;
            }
            int target=people.FindIndex(a=>a.Id==(enrollee>0?enrollee:
                officePage==0 && !intake?Career.Assigned.Id:0));
            if(target<0)target=batch*Math.Clamp(officePage,0,(people.Count-1)/batch);
            int first=target/batch*batch;
            officePage=first/batch;
            var member=people[target];
            enrollee=member.Id;
            int last=Math.Min(people.Count,first+batch);
            for(int i=first;i<last;i++)
            {
                var person=people[i];
                bool chosen=i==target;
                var row=ui.Hit(p,person.Name,0,65+(i-first)*81,448,73,
                    ()=>OpenCrewOffice(office,person.Id),chosen?Active:Strip,Skill(person.Primary)).transform;
                Portrait(row,person,12,6,61);
                ui.CaptionAt(row,person.Name,90,24,280,19,chosen?Accent:OaTheme.Text,700);
                ui.Icon(row,Occupation(person.Primary),99,51,17,Secondary);
                ui.CaptionAt(row,CrewRoster.Title(person.Primary)+(intake?"":"    ·    Полёты   "+person.Sorties),
                    116,51,279,16,Secondary);
                if(person.Id==Career.Assigned.Id)ui.Icon(row,"Capsule",414,36,23,Success);
                else if(chosen)ui.Icon(row,"ChevronRight",415,36,22,Accent);
            }
            if(intake)ui.CaptionAt(p,"Состав меняется после найма",0,575,436,16,Secondary);
            else if(people.Count>batch)
                DeskPager(p,0,553,447,$"{first+1} – {last}    из    {c.Count}",officePage,(people.Count-1)/batch,
                    n=>{OpenCrewOffice(FlightOffice.Team,people[n*batch].Id,n);});
            else
            {
                if(people.Count<batch)
                    ui.Button(p,"Найти специалиста",0,68+last*81,448,58,
                        ()=>OpenCrewOffice(FlightOffice.Applicants),false,"Plus");
                ui.Icon(p,"Capsule",12,578,21,Success);
                ui.CaptionAt(p,"Назначение на следующую выкатку",35,578,405,16,Secondary);
            }
            if(studying!=0 && !intake){FlightSchool(card,member);return;}
            PilotFile(card,member,intake);
        }

        void PilotFile(RectTransform p,Astronaut person,bool intake)
        {
            bool assigned=person.Id==Career.Assigned.Id;
            Portrait(p,person,27,19,169);
            AgencyHeading(p,Occupation(person.Primary),CrewRoster.Title(person.Primary).ToUpperInvariant(),
                220,46,395,Accent);
            ui.CaptionAt(p,person.Name,219,94,410,28,OaTheme.Text,700);
            string status=intake?"Кандидат в отряд":assigned?"Следующая выкатка    /    C1":"В отряде программы";
            ui.CaptionAt(p,status,221,144,405,18,assigned?Success:Secondary,600);
            ui.Rule(p,27,202,596);
            if(intake)
            {
                AgencyHeading(p,Occupation(person.Primary),Skill(person.Primary),28,244,563);
                Paragraph(p,Practice(person.Primary),28,271,588,114,20);
                ui.Rule(p,27,397,596);
                ui.CaptionAt(p,"Плата за приём один раз. Назначение бесплатно.",29,436,593,17,Secondary);
                PersonnelCharge(p,person,true);
                return;
            }

            void Metric(int x,string label,int count)
            {
                ui.CaptionAt(p,label,x,238,140,16,Secondary);
                ui.CaptionAt(p,count.ToString(),x,274,137,25,OaTheme.Text,700);
            }
            Metric(29,"Полёты",person.Sorties);Metric(172,"Возвращения",person.Returns);
            Metric(353,"В космосе",person.InSpace);Metric(519,"С выходом",person.Outside);
            int n=0;
            foreach(var role in CrewRoster.Roles)
            {
                if(!person.Can(role))continue;
                int y=316+n++*48;
                var row=ui.Hit(p,Skill(role),25,y,599,44,()=>{studying=role;uiDirty=true;},Cell,
                    "Как работает навык").transform;
                ui.Icon(row,Occupation(role),24,22,20,Lavender);
                ui.CaptionAt(row,Skill(role),49,22,313,17,null,600);
                ui.CaptionAt(row,CrewRoster.Title(role),370,22,180,16,Secondary,600,TextAnchor.MiddleRight);
                ui.Icon(row,"ChevronRight",575,22,19,Secondary);
            }
            if(n==1)Paragraph(p,Practice(person.Primary),30,372,585,109,17);
            else if(n==2)ui.CaptionAt(p,"Нажми на навык, чтобы узнать подробности.",28,450,582,16,Secondary);
            string hint=InBay && !LaunchDrawing.parts.Exists(v=>v.kind==ModuleKind.Cabin)?
                "Для пилотируемого полёта установи C1. Компьютер летает сам.":
                LaunchLab?"В текущем рейсе состав экипажа сохраняется.":"Вылет засчитывается после подъёма на 100 м.";
            ui.CaptionAt(p,hint,29,500,594,16,Secondary);
            ui.Button(p,"Полёты",27,532,152,52,()=>OpenCrewOffice(FlightOffice.Journal,person.Id),false,"BookOpen");
            ui.Button(p,"Подготовка",190,532,183,52,()=>{
                studying=person.Primary;
                foreach(var role in CrewRoster.Roles)if(!person.Can(role)){studying=role;break;}
                uiDirty=true;
            },false,"BookOpenCheck");
            ui.Button(p,assigned?"Назначение на C1":"Назначить на C1",384,532,240,52,
                assigned?null:()=>{
                    programMessage=Career.Assign(person.Id)?person.Name+"   ·   на следующей выкатке":Career.Error;
                    uiDirty=true;
                },!assigned,assigned?"Check":"Capsule");
        }

        void PersonnelCharge(RectTransform p,Astronaut person,bool hire)
        {
            int cost=hire?CrewRoster.HiringCost:CrewRoster.CourseCost;
            long left=Career.ConstructionBudget-cost;
            bool ok=left>=0 && Career.Ready;
            ui.CaptionAt(p,left>=0?"Останется   "+Coins(Career.Balance-cost):
                "Не хватает   "+Coins(-left)+"   ·   резерв "+Coins(SpaceProgram.Reserve),
                28,490,584,18,left>=0?Secondary:Warning);
            if(!approveCrew)
            {
                ui.Button(p,(hire?"Нанять    ":"Пройти курс    ")+Coins(cost),27,530,597,54,
                    ok?()=>{approveCrew=true;uiDirty=true;}:null,ok,hire?"Plus":"BookOpen");
                return;
            }
            ui.Button(p,"Отмена",27,530,160,54,()=>{approveCrew=false;uiDirty=true;},false,"X");
            ui.Button(p,"Подтвердить   "+Coins(cost),201,530,423,54,!ok?null:()=>{
                bool success=hire?Career.Recruit(person.Id):Career.Train(person.Id,studying);
                if(success)OpenCrewOffice(FlightOffice.Team,person.Id);
                approveCrew=false;
                programMessage=success?person.Name+(hire?"   ·   в отряде":"   ·   курс завершён"):Career.Error??"Операция недоступна";
                uiDirty=true;
            },ok,"Check");
        }

        void FlightSchool(RectTransform p,Astronaut person)
        {
            bool has=person.Can(studying);
            ui.Button(p,"К личному делу",24,18,224,50,()=>OpenCrewOffice(FlightOffice.Team,person.Id),false,"ArrowLeft");
            ui.CaptionAt(p,person.Name,265,44,352,20,null,700,TextAnchor.MiddleRight);
            int k=0;
            foreach(var role in CrewRoster.Roles)
            {
                int col=k%3,row=k++/3;
                var tab=ui.Button(p,CrewRoster.Title(role),26+col*203,92+row*61,191,51,
                    ()=>{studying=role;approveCrew=false;uiDirty=true;},false,
                    person.Can(role)?"BadgeCheck":Occupation(role),role==studying);
                tab.name="Курс "+CrewRoster.Title(role);
            }
            AgencyHeading(p,Occupation(studying),Skill(studying),28,250,580,Accent);
            Paragraph(p,Practice(studying),28,281,585,111,20);
            ui.Rule(p,27,397,596);
            string places="Курсы    "+person.Courses+" / 2";
            ui.CaptionAt(p,places,29,436,170,17,Secondary);
            ui.CaptionAt(p,has?"Уже освоено":person.Courses<person.Places?"Опыт подтверждён":"Нужна практика",
                238,436,380,17,has?Success:Secondary,600,TextAnchor.MiddleRight);
            if(has)
            {
                ui.CaptionAt(p,"Состав навыков в уже начатом рейсе не меняется.",28,491,586,17,Secondary);
                return;
            }
            bool school=Career.Built(GroundService.Training),ready=Career.Crew.CanStudy(person.Id,studying);
            if(ready && school){PersonnelCharge(p,person,false);return;}
            string reason=person.Courses>=2?"Оба дополнительных курса пройдены":
                person.Sorties==0?"Первый курс    ·    поднимись на 100 м над местом старта":
                !ready?"Второй курс    ·    мягкое возвращение или выход в космос":"Нужна лётная школа в Венце";
            ui.CaptionAt(p,reason,28,490,597,17,Secondary);
            if(!school && person.Courses<2)ui.Button(p,"Лётная школа",27,531,598,52,
                ()=>InspectWorks(GroundService.Training),false,"Warehouse");
            else if(person.Courses<2)ui.Button(p,"Зачётный полёт",27,531,598,52,
                ()=>OpenOrder("school"),false,"ClipboardCheck");
        }

        static string FlightRecord(Expedition f)
        {
            if(f.Has(F.Lost))return "Аппарат потерян";
            if(f.Has(F.Splash))return "Приводнение";
            if(f.Has(F.Recovered))return "Мягкая посадка";
            if(f.Has(F.LongOrbit))return "Полный виток";
            if(f.Has(F.Orbit))return "Выход на орбиту";
            if(f.Has(F.Space))return "За атмосферой";
            if(f.Has(F.High))return "Выше 5 км";
            if(f.Has(F.Ascent))return "Выше 100 м";
            if(f.Has(F.Released))return "Старт";
            return f.Has(F.Fieldwork)?"Выход на площадке":"На старте";
        }

        void DrawManifest(RectTransform p,RectTransform card)
        {
            const int batch=6;
            var flights=new List<Expedition>();
            for(int i=Career.Flights-1;i>=0;i--)
                if(flightFilter==0 || Career.Flight(i).pilot==flightFilter)
                    flights.Add(Career.Flight(i));
            var selected=Career.Crew.Member(flightFilter);
            if(flights.Count==0)
            {
                AgencyHeading(card,"BookOpen",selected.Id==0?"Экспедиции":selected.Name,30,50,584);
                Paragraph(card,"Здесь появятся выкатки, достижения и работа экипажа. "+
                    "Автоматика получает отдельную запись в общем журнале.",30,112,567,153,19);
                ui.Button(card,"К отряду",27,283,248,53,()=>OpenCrewOffice(FlightOffice.Team,flightFilter),false,"UsersRound");
                return;
            }
            int start=Math.Clamp(officePage,0,(flights.Count-1)/batch)*batch;
            int last=Math.Min(start+batch,flights.Count);
            var active=flights[start];
            for(int i=start;i<last;i++)if(flights[i].launch==manifest)active=flights[i];
            manifest=active.launch;
            string Operator(Expedition f)=>f.pilot<0?"Нет записи":f.pilot==0?"Компьютер":Career.Crew.Member(f.pilot).Name;
            for(int i=start;i<last;i++)
            {
                var f=flights[i];
                bool chosen=f.launch==manifest;
                var row=ui.Hit(p,"Выкатка "+f.launch,0,65+(i-start)*81,448,73,()=>{
                    manifest=f.launch;uiDirty=true;
                },chosen?Active:Strip).transform;
                ui.CaptionAt(row,f.launch.ToString("00"),12,37,48,20,chosen?Accent:Secondary,700,Middle);
                ui.CaptionAt(row,string.IsNullOrEmpty(f.name)?"Без имени":f.name,72,23,350,18,chosen?Accent:OaTheme.Text,700);
                ui.CaptionAt(row,Operator(f)+"    /    "+FlightRecord(f),72,50,348,16,Secondary);
            }
            DeskPager(p,0,551,448,$"{start+1} – {last}    из    {flights.Count}",start/batch,(flights.Count-1)/batch,
                n=>{officePage=n;manifest=0;uiDirty=true;});
            var member=Career.Crew.Member(active.pilot);
            if(member.Id!=0)Portrait(card,member,27,25,120);
            else ui.Icon(card,active.pilot==0?"Cpu":"BookOpen",86,87,64,Lavender);
            AgencyHeading(card,"Rocket","ВЫКАТКА    /    "+active.launch.ToString("00"),169,47,418);
            ui.CaptionAt(card,Operator(active),169,87,452,25,OaTheme.Text,700);
            ui.CaptionAt(card,active.dated?$"AE0   {active.seconds:+#,0;-#,0;0} с":"Время старта не записано",
                169,128,447,17,Secondary);
            ui.Rule(card,29,170,592);
            ui.CaptionAt(card,string.IsNullOrEmpty(active.name)?"Без имени":active.name,29,214,575,24,null,700);
            var feats=new List<string>();
            void Badge(F flag,string label){if(active.Has(flag))feats.Add(label);}
            Badge(F.Ascent,"100 м");Badge(F.High,"5 км");Badge(F.Space,"Космос");
            Badge(F.Separation,"Разделение");Badge(F.Orbit,"Орбита");
            Badge(F.LongOrbit,"Полный виток");Badge(F.Spacewalk,"Выход в космос");
            Badge(F.Fieldwork,"Выход на поверхность");Badge(F.Platform,"Платформа");
            string detail=feats.Count==0?"Нет дополнительных отметок":string.Join("    ·    ",feats);
            ui.CaptionAt(card,FlightRecord(active),29,256,582,18,active.Has(F.Lost)?Warning:Success,700);
            Paragraph(card,detail,29,278,585,87,17);
            ui.Rule(card,29,382,593);
            var assignments=new List<string>();
            foreach(var role in CrewRoster.Roles)if((active.work&role)!=0)assignments.Add(Skill(role));
            AgencyHeading(card,"BadgeCheck","РАБОТА ЭКИПАЖА",28,414,568);
            Paragraph(card,member.Id==0?Operator(active):assignments.Count>0?
                string.Join("   ·   ",assignments):"Нет отдельных поручений",29,437,581,75,18);
            if(flightFilter!=0)ui.Button(card,"Все выкатки",27,528,248,54,()=>OpenCrewOffice(FlightOffice.Journal),false,"BookOpen");
            if(member.Id!=0)ui.Button(card,"Личное дело",348,528,275,54,
                ()=>OpenCrewOffice(FlightOffice.Team,member.Id),false,"UsersRound");
        }
    }
}

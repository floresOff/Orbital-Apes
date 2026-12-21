using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        int contractTab,contractPage,historyPage;
        string orderKey;
        Programme programme;
        void ResetMissionDesk()
        {
            contractTab=contractPage=historyPage=0;
            orderKey=null;
            programme=Programme.Launch;
        }

        void SetBoard(int tab,string key=null)
        {
            contractTab=tab;contractPage=0;orderKey=key;
            programMessage=null;
            uiDirty=true;
        }

        // Stable id for offers, history index for completed or retried jobs.
        readonly struct NoticeRow
        {
            public readonly ContractTerms Terms;
            public readonly int Index;
            public string Key=>Index<0?Terms.id:"#"+Index;
            public NoticeRow(ContractTerms terms,int index){Terms=terms;Index=index;}
        }

        void DrawBoard(RectTransform p)
        {
            var c=Career;
            var rows=new List<NoticeRow>();
            if(contractTab==0)
            {
                foreach(var terms in c.Notices)
                    if(c.Offered(terms.id))rows.Add(new NoticeRow(terms,-1));
            }
            else
                for(int i=c.ContractCount-1;i>=0;i--)
                {
                    var job=c.Contract(i);
                    if(job.Active==(contractTab==1))rows.Add(new NoticeRow(job.terms,i));
                }
            void Switch(int index,string label,int x,int w)=>
                ui.Button(p,label,x,0,w,50,()=>SetBoard(index),false,null,index==contractTab);
            Switch(0,"Доступны",0,160);
            Switch(1,"В работе   "+c.ActiveContracts,173,167);
            Switch(2,"История",353,138);
            if(rows.Count==0)
            {
                var empty=ui.Panel(p,0,81,1120,518,Strip);
                ui.Icon(empty,contractTab==0?"Check":"ClipboardCheck",557,114,52,Lavender);
                string title=contractTab switch {0=>"Все доступные заказы разобраны",1=>"Нет обязательств",_=>"Здесь появятся итоги контрактов"};
                ui.CaptionAt(empty,title,74,201,972,27,null,700,TextAnchor.MiddleCenter);
                Paragraph(empty,"Летай по своему плану. Первые достижения и научные данные приносят средства без контракта.",255,251,620,97,19);
                ui.Button(empty,"К программам",392,387,336,56,()=>ShowAgency(AgencyPage.Programmes),false,"Waypoints");
                return;
            }
            const int size=5;
            if(orderKey!=null)
            {
                int selected=rows.FindIndex(row=>row.Key==orderKey);
                if(selected>=0)contractPage=selected/size;
            }
            contractPage=Mathf.Clamp(contractPage,0,(rows.Count-1)/size);
            int first=contractPage*size;
            if(!rows.Exists(r=>r.Key==orderKey))orderKey=rows[first].Key;
            for(int i=first;i<Math.Min(first+size,rows.Count);i++)
            {
                var row=rows[i];
                bool chosen=row.Key==orderKey;
                var terms=row.Terms;
                bool archived=contractTab==2;
                var job=archived?c.Contract(row.Index):default;
                string status=archived?Outcome(job):terms.client;
                var hit=ui.Hit(p,terms.title,0,75+(i-first)*92,491,82,()=>{
                    orderKey=row.Key;programMessage=null;uiDirty=true;
                },chosen?Active:Strip);
                var card=hit.transform;
                ui.Icon(card,terms.icon,33,40,25,chosen?Accent:Lavender);
                ui.CaptionAt(card,terms.title,64,28,407,20,chosen?Accent:OaTheme.Text,700);
                ui.CaptionAt(card,status,64,55,266,16,Secondary);
                ui.CaptionAt(card,Coins(archived?job.Paid:terms.reward),330,55,138,17,
                    archived && !job.Succeeded?Secondary:OaTheme.Focus,700,TextAnchor.MiddleRight);
                if(chosen)DrawOffer(p,row);
            }
            string range=$"{first+1} – {Math.Min(first+size,rows.Count)}    из    {rows.Count}";
            DeskPager(p,0,551,491,range,contractPage,(rows.Count-1)/size,
                index=>{contractPage=index;orderKey=null;uiDirty=true;});
        }

        void DeskPager(RectTransform p,float x,float y,float width,string title,int index,int last,Action<int> show)
        {
            ui.CaptionAt(p,title,x,y+26,width-139,17,Secondary);
            if(last==0)return;
            ui.Button(p,"",x+width-115,y,52,52,index>0?()=>show(index-1):null,
                false,"ChevronLeft",false,"Предыдущая страница").name="Назад по списку";
            ui.Button(p,"",x+width-52,y,52,52,index<last?()=>show(index+1):null,
                false,"ChevronRight",false,"Следующая страница").name="Дальше по списку";
        }

        static string Outcome(Agreement a)=>a.state switch
        {
            ContractState.WithBonus=>"Выполнен с премией",
            ContractState.Complete=>"Выполнен",
            ContractState.Lost=>"Аппарат потерян",
            ContractState.Replaced=>"Полёт заменён",
            ContractState.Withdrawn=>"Отозван",
            _=>"В работе"
        };

        void DrawOffer(RectTransform p,NoticeRow row)
        {
            var panel=ui.Panel(p,517,0,603,604,Strip);
            var t=row.Terms;
            var job=row.Index<0?default:Career.Contract(row.Index);
            bool bonus=job.state==ContractState.WithBonus;
            AgencyHeading(panel,t.icon,t.client,30,44,537);
            ui.CaptionAt(panel,t.title,29,100,547,27,null,700);
            Paragraph(panel,t.goal,30,142,540,95,20);
            BillValue(panel,job.Succeeded?"Выплачено":"Основная выплата",t.reward,30,244,543,job.Succeeded?Success:OaTheme.Focus);
            ui.Rule(panel,30,279,543);
            ui.Icon(panel,bonus?"BadgeCheck":"Plus",42,316,22,bonus?Success:Accent);
            ui.CaptionAt(panel,"Дополнительно",64,316,300,17,Secondary);
            ui.CaptionAt(panel,Coins(t.bonus),393,316,180,20,bonus?Success:Accent,700,TextAnchor.MiddleRight);
            Paragraph(panel,t.extra,30,347,537,67,18);
            string hint=OrderAdvice(t,job);
            if(contractTab==2)
            {
                hint=job.Succeeded?job.launch>0?$"Выкатка № {job.launch:00}":"Наземные работы":
                    "Деньги не списаны. При желании можно взять заказ снова.";
                if(job.state==ContractState.Complete && t.Research)
                    hint+=t.sectors>0?"    ·    Разобрано "+Career.Inspected(job)+" / "+t.sectors:
                        t.Question?"   ·   Нужен замер из другого рейса.":"   ·   Анализ ещё может принести премию.";
                if(job.Succeeded && t.Question && Research.Graph.Find(t.question) is { } tested)
                    hint=(tested.Result==Verdict.Confirmed?"Подтверждено":"Опровергнуто")+"   /   "+hint;
            }
            Paragraph(panel,hint,30,423,544,83,17);
            if(contractTab==2)
            {
                ui.Icon(panel,job.Succeeded?"CircleCheck":"CircleAlert",43,548,24,job.Succeeded?Success:Secondary);
                ui.CaptionAt(panel,Outcome(job),72,548,306,18,job.Succeeded?Success:Secondary,700);
                ui.CaptionAt(panel,CashChange(job.Paid),383,548,190,20,OaTheme.Focus,700,TextAnchor.MiddleRight);
            }
            else if(contractTab==1)
            {
                var study=t.Question?Research.Graph.Find(t.question):null;
                if(study!=null && AtCenter)
                    ui.Button(panel,study.Ready?"В лабораторию":"План экспедиции",30,515,268,59,
                        ()=>OpenQuestion(study),true,study.Ready?"Microscope":"ClipboardCheck");
                else
                    ui.CaptionAt(panel,t.Research?"Ждём данные":"С выкатки № "+job.first.ToString("00"),30,545,270,20,Accent,700);
                ui.Button(panel,"Отказаться",314,515,259,59,()=>{
                    if(!Career.Withdraw(row.Index,Snapshot.Instant.Seconds)){OrderError();return;}
                    SetBoard(2,row.Key);
                    programMessage="Заказ отозван без штрафа";
                },false,"X",false,"Завершить без выплаты. Можно принять снова.");
            }
            else ui.Button(panel,"Принять контракт",30,514,543,60,()=>{
                if(!Career.Accept(t.id,Snapshot.Instant.Seconds)){OrderError();return;}
                SetBoard(1,"#"+(Career.ContractCount-1));
                programMessage="Условия сохранятся до завершения контракта";
            },true,"Check");
        }

        void OrderError()
        {
            programMessage=Career.Error??"Предложение изменилось. Обнови список.";
            uiDirty=true;
        }

        void DrawProgrammes(RectTransform p)
        {
            var guide=ProgrammeGuide.Goals;
            for(int i=0;i<7;i++)
            {
                var id=(Programme)i;
                bool selected=programme==id;
                int count=Career.Done(id),total=0;
                foreach(var goal in guide)if(goal.Programme==id)total++;
                var row=ui.Hit(p,ProgrammeGuide.Title(id),0,i*88,420,75,()=>{
                    programme=id;uiDirty=true;
                },selected?Active:Strip);
                ui.Icon(row.transform,ProgrammeGuide.Icon(id),32,37,23,selected?Accent:Lavender);
                ui.CaptionAt(row.transform,ProgrammeGuide.Title(id),61,29,264,18,null,700);
                ui.CaptionAt(row.transform,count+" / "+total,330,29,66,17,count==total?Success:Secondary,700,TextAnchor.MiddleRight);
                for(int j=0;j<total;j++)
                    ui.Image(row.transform,null,61+335f*j/total,54,335f/total-6,4,j<count?Success:Line);
            }
            var block=ui.Panel(p,448,0,672,604,Strip);
            AgencyHeading(block,ProgrammeGuide.Icon(programme),ProgrammeGuide.Title(programme),28,44,420);
            string planet=programme switch {Programme.Moons=>"selena",Programme.Planets=>"titanor",_=>"elyria"};
            ui.Photo(block,planet,560,16,87);
            ui.CaptionAt(block,"В любом порядке, в том числе без контрактов",29,83,523,17,Secondary);
            int pos=0;
            foreach(var goal in guide)
            {
                if(goal.Programme!=programme)continue;
                int y=125+pos++*157;
                ui.Rule(block,26,y,620);
                bool hit=Career.Achieved(goal.Id);
                ui.Icon(block,hit?"BadgeCheck":"CircleDashed",42,y+44,25,hit?Success:Secondary);
                ui.CaptionAt(block,goal.Title,73,y+44,391,21,hit?Success:OaTheme.Text,700);
                ui.CaptionAt(block,goal.Grant>0?CashChange(goal.Grant):"Без выплаты",467,y+44,174,18,
                    goal.Grant==0?Secondary:hit?Success:OaTheme.Focus,700,TextAnchor.MiddleRight);
                string hint=goal.Hint;
                if(goal.Proof==Proof.LocalLab && !hit)hint+="   "+Career.StudiedLayers+" / 3";
                Paragraph(block,hint,73,y+74,557,78,18);
            }
        }

        void DrawHonours(RectTransform p)
        {
            AgencyHeading(p,"BadgeCheck","Первые достижения",0,25,470);
            int count=Career.AchievementCount;
            ui.CaptionAt(p,count+"   из   "+ProgrammeGuide.Goals.Count,775,25,338,22,OaTheme.Focus,700,TextAnchor.MiddleRight);
            if(count==0)
            {
                Paragraph(p,"Достижения отмечаются автоматически. Запусти свою ракету или проведи анализ данных.",0,119,732,124,23);
                ui.Button(p,"Выбрать направление",0,291,326,56,()=>ShowAgency(AgencyPage.Programmes),true,"Waypoints");
                return;
            }
            const int size=5;
            historyPage=Mathf.Clamp(historyPage,0,(count-1)/size);
            int start=historyPage*size;
            for(int i=start;i<Math.Min(count,start+size);i++)
            {
                var log=Career.Milestone(count-1-i);
                var goal=log.Goal;
                var row=ui.Hit(p,"Достижение "+log.id,0,66+94*(i-start),1119,82,()=>{
                    programme=goal.Programme;ShowAgency(AgencyPage.Programmes);
                },Strip,goal.Hint);
                ui.Icon(row.transform,ProgrammeGuide.Icon(goal.Programme),34,41,26,Success);
                ui.CaptionAt(row.transform,goal.Title,68,28,465,20,null,700);
                ui.CaptionAt(row.transform,ProgrammeGuide.Title(goal.Programme),68,56,465,17,Secondary);
                ui.CaptionAt(row.transform,log.launch>0?"Выкатка № "+log.launch.ToString("00"):"На земле",554,28,288,18);
                ui.CaptionAt(row.transform,log.elapsed>0?"Т+ "+FlightDuration(log.elapsed):"Архив программы",554,56,302,16,Secondary);
                ui.CaptionAt(row.transform,log.amount==0?"Знание":CashChange(log.amount),849,41,207,21,OaTheme.Focus,700,TextAnchor.MiddleRight);
                ui.Icon(row.transform,"ChevronRight",1082,41,20,Secondary);
            }
            DeskPager(p,0,552,1117,"По порядку получения",historyPage,(count-1)/size,
                n=>{historyPage=n;uiDirty=true;});
        }
    }
}

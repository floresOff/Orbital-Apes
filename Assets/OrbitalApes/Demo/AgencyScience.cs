using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum Tray { Inbox, Hypotheses, Conclusions }
        Tray tray;
        string trayPick;
        int trayPage;

        void VisitLab(Discovery study=null)
        {
            if(!AtCenter || !CanEnterPort(2))return;
            PlayWorld();
            SelectFacility(2);EnterFacility();CompleteTransition();OpenStudio();
            if(scienceOpen && study!=null)
                StudioItem(study,study.Resolved?StudioTab.Journal:study.Ready?StudioTab.Lab:StudioTab.Plan);
        }

        void SeeFinding(Discovery d)
        {
            ShowAgency(AgencyPage.Science);
            SetTray(d.Resolved?Tray.Conclusions:Tray.Hypotheses,d.Id);
        }

        void SetTray(Tray next,string pick=null,int page=0)
        {
            tray=next;trayPick=pick;trayPage=page;
            programMessage=null;
            uiDirty=true;
        }

        // A compact window onto the existing archive. No copy of the
        // scientific state, no automatic verdicts or points to spend.
        void ScienceSummary(RectTransform p)
        {
            var graph=Research.Graph;
            var incoming=Research.Items.Where(f=>!f.Studied).Reverse().ToArray();
            var active=graph.Programs.Where(d=>!d.Resolved).OrderByDescending(d=>d.Ready).ToArray();
            bool inbox=tray==Tray.Inbox;
            var nodes=tray==Tray.Conclusions?graph.Journal.Reverse().ToArray():active;
            int count=inbox?incoming.Length:nodes.Length;
            void Tab(Tray id,string caption,string glyph,int number,int x,int w)
            {
                ui.Button(p,caption+"    "+number,x,0,w,54,()=>SetTray(id),false,glyph,tray==id).name=caption;
            }
            Tab(Tray.Inbox,"К разбору","Database",incoming.Length,0,254);
            Tab(Tray.Hypotheses,"Гипотезы","FlaskConical",active.Length,268,248);
            Tab(Tray.Conclusions,"Выводы","BookOpenCheck",graph.Reviewed,530,229);
            if(AtCenter)ui.Button(p,"В научный центр",775,0,345,54,()=>VisitLab(),false,"Microscope");

            if(count==0)
            {
                var blank=ui.Panel(p,0,84,1120,518,Strip);
                PrintArt(blank,"lab",22,22,450,474);
                string heading=inbox?"Нет новых проб":tray==Tray.Hypotheses?"Нет открытых вопросов":"Пока нет выводов";
                ui.CaptionAt(blank,heading,509,91,570,30,null,700);
                Paragraph(blank,"Начни с интересного тебе места. Прибор M3 измеряет плотность воздуха. Радиометр L1 видит, сколько света доходит до аппарата.",510,154,551,132,21);
                Paragraph(blank,"Передай показания или верни носитель. Находки сохраняются и без договора. Вывод делаешь ты.",510,293,551,115,19);
                ui.Button(blank,"Что можно разработать",510,411,458,58,
                    ()=>ShowAgency(AgencyPage.Technology),true,"Wrench");
                return;
            }

            const int perPage=5;
            string Key(int index)=>inbox?incoming[index].Data.id:nodes[index].Id;
            int chosen=-1;
            if(trayPick!=null)for(int i=0;i<count;i++)if(Key(i)==trayPick){chosen=i;break;}
            if(chosen<0)chosen=Math.Clamp(trayPage,0,(count-1)/perPage)*perPage;
            trayPick=Key(chosen);
            int pageNumber=trayPage=chosen/perPage;
            int start=perPage*pageNumber;
            for(int i=start;i<Math.Min(start+perPage,count);i++)
            {
                var item=inbox?incoming[i].Data:null;
                var question=inbox?null:nodes[i];
                bool on=i==chosen;
                var sensor=PartSpec.Get((item??question.Source.First).kind);
                string key=Key(i);
                string label=inbox?sensor.Name:question.Title;
                string detail=inbox?item.name+"   ·   "+item.altitude.ToString("N0")+" м":
                    question.Subject+"   ·   "+StatusOf(question);
                var tile=ui.Hit(p,"Данные "+(i+1),0,84+(i-start)*91,416,82,
                    ()=>SetTray(tray,key),on?Active:Strip,label).transform;
                ui.Icon(tile,inbox?OaSymbols.Part(sensor.Kind):question.Resolved?"BookOpenCheck":
                    question.Ready?"FlaskConical":"CircleDashed",31,41,23,on?Accent:Lavender);
                ui.CaptionAt(tile,label,61,26,336,18,on?Accent:OaTheme.Text,700);
                ui.CaptionAt(tile,detail,61,55,333,16,Secondary);
            }
            ui.CaptionAt(p,$"{chosen+1}  /  {count}",77,573,258,17,Secondary,600,TextAnchor.MiddleCenter);
            ui.Button(p,"",0,547,61,53,start==0?null:()=>SetTray(tray,null,pageNumber-1),
                false,"ChevronLeft",false,"Предыдущая страница").name="Назад по данным";
            ui.Button(p,"",355,547,61,53,start+perPage>=count?null:()=>SetTray(tray,null,pageNumber+1),
                false,"ChevronRight",false,"Следующая страница").name="Дальше по данным";

            var card=ui.Panel(p,440,83,680,519,Strip);
            if(inbox)ShowReading(card,incoming[chosen]);
            else ShowStudy(card,nodes[chosen]);
        }

        void ShowReading(RectTransform card,Finding f)
        {
            var r=f.Data;
            var e=OrbitalApes.Celestial.Experiment.For(r.kind);
            var spec=PartSpec.Get(r.kind);
            AgencyHeading(card,OaSymbols.Part(r.kind),spec.Code+"     /     "+spec.Name,26,42,583);
            ui.CaptionAt(card,r.HasImage?"Снимок    /    "+r.targetName:e.Channel,27,105,601,23,Lavender,600);
            ui.CaptionAt(card,$"{r.value:G6} {e.Unit}",26,167,621,35,OaTheme.Focus,700);
            string source=!string.IsNullOrEmpty(r.targetName)?r.targetName:r.name;
            ui.CaptionAt(card,$"{source}    ·    {r.latitude:F2}°    {r.longitude:F2}°    ·    {r.altitude:N0} м",28,232,622,18);
            ui.Rule(card,26,269,625);
            ui.CaptionAt(card,e.Second,27,308,451,16,Secondary);
            ui.CaptionAt(card,r.aux.ToString("G6"),476,308,171,18,null,600,TextAnchor.MiddleRight);
            ui.CaptionAt(card,e.Third,27,349,451,16,Secondary);
            ui.CaptionAt(card,r.third.ToString("G6"),476,349,171,18,null,600,TextAnchor.MiddleRight);
            string method=f.Material?"Образец доставлен":r.Physical?"Есть только данные. Для образца нужен возврат.":
                f.Returned?"Носитель возвращён":"Получено по радио";
            ui.CaptionAt(card,method,27,396,612,16,Lavender);
            ui.Button(card,"Изучить показания",26,439,326,56,()=>{
                if(trayPick!=r.id || Research.Lookup(r.id)!=f)return;
                long before=Career.Balance;
                if(!Research.Study(r.id)){programMessage=Research.Error??"Проверь запись";uiDirty=true;return;}
                var delta=Career.Balance-before;
                var clue=Research.Graph.Relevant(r);
                if(clue!=null && Research.PendingTelemetry==0)SeeFinding(clue);
                else SetTray(Tray.Inbox);
                programMessage=delta==0?"Показания изучены":"Изучено    "+CashChange(delta);
                CheckAchievements();
            },true,"Microscope");
            if(Career.Built(GroundService.Science) && Research.PendingTelemetry>0)
                ui.Button(card,"К обработке серии",365,439,288,56,()=>InspectWorks(GroundService.Science),false,"Layers");
        }

        void ShowStudy(RectTransform card,Discovery d)
        {
            var graph=Research.Graph;
            AgencyHeading(card,d.Resolved?"BookOpenCheck":"FlaskConical",IndexBook.Code(d)+"   /   "+d.Subject,26,40,400);
            ui.CaptionAt(card,StatusOf(d),430,40,222,16,Hue(d),600,TextAnchor.MiddleRight);
            ui.CaptionAt(card,d.Title,26,98,622,28,null,700);
            Paragraph(card,d.Question,27,137,611,103,20);
            ui.Rule(card,27,243,619);
            string summary=d.Resolved?d.Conclusion:d.Conditions;
            if(d.Ready && d.Kind is Inquiry.Density or Inquiry.Uniform or Inquiry.Gravity or Inquiry.Sunlight)
            {
                var (a,b)=d.Witnesses();
                var unit=OrbitalApes.Celestial.Experiment.For(a.kind).Unit;
                string Describe(ScienceReading r)=>d.Kind==Inquiry.Sunlight?
                    $"Диск  {r.third:F1} %     ·     {r.value:N1} {unit}":
                    $"{r.altitude:N0} м     ·     {r.value:G6} {unit}";
                summary=Describe(a)+"\n"+Describe(b);
            }
            Paragraph(card,summary,27,264,620,113,18);
            ui.CaptionAt(card,d.TestedRange??d.Progress,26,397,620,16,Lavender);
            if(AtCenter)ui.Button(card,"Подробнее",26,439,232,56,()=>VisitLab(d),false,"BookOpen");
            if(!d.Resolved)
            {
                if(d.Ready)
                    ui.Button(card,"Проверить гипотезу",273,439,377,56,()=>{
                        if(trayPick!=d.Id || graph.Find(d.Id)!=d)return;
                        if(Research.Test(d.Id)){SeeFinding(d);CheckAchievements();}
                        else {programMessage=Research.Error??"Проверь исходные данные";uiDirty=true;}
                    },true,"FlaskConical");
                else if(Career.Notices.Any(t=>t.question==d.Id))
                    ui.Button(card,"Грант на проверку",273,439,377,56,()=>OpenOrder("review/"+d.Id),false,"Gem");
                return;
            }
            var part=PartUpgrade.All.FirstOrDefault(k=>k.Accepts(d.Kind));
            if(part!=null)ui.Button(card,"К стенду "+part.Fitted.Code,273,439,377,56,()=>ProjectsFor(part.Id),true,"Wrench");
            else if(d.Kind==Inquiry.MaxLoads)
                ui.Button(card,"Тепловая инерция",273,439,377,56,()=>SeeFinding(graph.Programs.First(q=>
                    q.Parent==d && q.Kind==Inquiry.ThermalLag)),true,"Flame");
            else if(d.Grants!=0)ui.Button(card,"Технологии связи",273,439,377,56,()=>ShowAgency(AgencyPage.Technology),false,"Radio");
        }
    }
}

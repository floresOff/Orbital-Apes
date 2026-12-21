using System;
using OrbitalApes.Celestial;
using UnityEngine;
using G=OrbitalApes.Celestial.GroundService;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        G construction=G.Assembly;
        bool approvingWorks;
        void InspectWorks(G target)
        {
            foreach(var project in PortProject.All)
                if((target&project.Service)!=0){construction=project.Service;break;}
            ShowAgency(AgencyPage.Facilities);
        }

        void FocusWorks(int site)
        {
            PlayWorld();
            SelectFacility(site);
        }

        void DrawInfrastructure(RectTransform p)
        {
            var c=Career;
            AgencyHeading(p,"Warehouse","ВЕНЕЦ    /    "+c.Installed+" из "+PortProject.All.Count,0,22,400);
            float y=58;
            foreach(var project in PortProject.All)
            {
                bool on=construction==project.Service,done=c.Built(project.Service);
                var tone=done?Success:on?Accent:Lavender;
                var row=ui.Hit(p,project.Title,0,y,465,69,()=>InspectWorks(project.Service),
                    on?Active:Strip,project.After);
                var tile=row.transform;
                ui.Icon(tile,project.Icon,32,34,24,tone);
                ui.CaptionAt(tile,project.Title,63,23,278,18,on?Accent:OaTheme.Text,700);
                ui.CaptionAt(tile,project.Name,63,48,268,16,Secondary);
                if(done)ui.Icon(tile,"BadgeCheck",430,34,26,Success);
                else ui.CaptionAt(tile,Coins(project.Cost),326,35,119,17,
                    project.Cost<=c.ConstructionBudget?OaTheme.Focus:Secondary,600,TextAnchor.MiddleRight);
                y+=79;
            }

            var spec=PortProject.Get(construction);
            var card=ui.Panel(p,489,0,631,602,Strip);
            bool installed=c.Built(construction);
            AgencyHeading(card,spec.Icon,spec.Title,28,40,393);
            if(AtCenter && !InRoom)
                ui.Button(card,"На карте",430,18,176,47,()=>FocusWorks(spec.Site),false,"MapPin",false,
                    "Показать здание в Венце");
            ui.CaptionAt(card,spec.Name,27,105,574,29,null,700);
            ui.CaptionAt(card,"БАЗОВЫЙ КОМПЛЕКС",29,162,537,15,Secondary,700);
            ui.CaptionAt(card,spec.Before,29,197,573,19);
            ui.Icon(card,"ArrowDownRight",39,245,21,installed?Success:Accent);
            ui.CaptionAt(card,installed?"РАБОТАЕТ":"ПОСЛЕ МОДЕРНИЗАЦИИ",61,245,515,15,installed?Success:Accent,700);
            Paragraph(card,spec.After,28,265,580,68,22);
            Paragraph(card,spec.Use,28,336,576,98,18);
            ui.Rule(card,28,445,575);

            if(!installed)
            {
                long shortfall=spec.Cost-c.ConstructionBudget;
                string balance=shortfall>0?"Не хватает  "+Coins(shortfall):
                    "Останется  "+Coins(c.Balance-spec.Cost);
                ui.CaptionAt(card,balance,28,476,565,18,shortfall>0?Warning:Secondary,600);
                ui.CaptionAt(card,"Защищённый резерв на запуск    "+Coins(SpaceProgram.Reserve),28,506,569,16,Secondary);
                if(approvingWorks)
                {
                    ui.Button(card,"Отмена",27,529,162,55,()=>InspectWorks(spec.Service),false,"X");
                    ui.Button(card,"Вложить "+Coins(spec.Cost),206,529,398,55,
                        shortfall>0?null:()=>FundProject(spec),true,"Check");
                }
                else ui.Button(card,"Модернизировать    "+Coins(spec.Cost),27,529,577,55,shortfall>0 || !c.Ready?null:
                    ()=>{approvingWorks=true;uiDirty=true;},shortfall<=0,"Wrench",false,"Разовое вложение. Сначала нужно подтвердить сумму.");
                return;
            }

            Action run=OpenFinances;
            string title="К финансам",icon="ChartSpline",status="Вложено    "+Coins(spec.Cost)+"    ·    Без регулярных платежей";
            if(spec.Service==G.Science)
            {
                int n=Research.PendingTelemetry;
                status="Новых показаний    "+n;
                title=n==0?"Все показания разобраны":"Обработать    "+Math.Min(n,ResearchArchive.PageLimit);
                icon="Microscope";
                run=n==0?null:()=>{
                    int count=c.ProcessTelemetry();
                    CheckAchievements();
                    programMessage=Research.Error??("Изучено показаний   "+count);
                    uiDirty=true;
                };
            }
            else if(spec.Service==G.Control)
            {
                bool next=!c.Profiling;
                title=next?"Включить профиль":"Выключить профиль";
                icon=next?"Play-Bold":"Pause";
                status=next?"Съёмка выключена":"Автоматика включена   ·   Каждый замер расходует заряд";
                run=()=>{
                    programMessage=c.SetProfiling(next)?(next?"Профиль включён для полётов программы":"Профиль выключен"):c.Error;
                    uiDirty=true;
                };
            }
            else if(spec.Service==G.Training)
            {
                ui.CaptionAt(card,"Курсы для лётного состава    ·    "+Coins(CrewRoster.CourseCost),28,488,579,17,Secondary);
                ui.Button(card,"К зачётному полёту",27,529,277,55,()=>OpenOrder("school"),false,"ClipboardCheck");
                ui.Button(card,"Отряд и подготовка",318,529,285,55,CrewDesk,true,"UsersRound");
                return;
            }
            else if(InBay)
            {
                title="Проверить смету";icon="Scale";
                run=()=>ShowAgency(AgencyPage.Invoice);
            }
            ui.CaptionAt(card,status,28,488,579,17,Secondary);
            ui.Button(card,title,27,529,577,55,run,run!=null,icon);
        }

        void OpenOrder(string id)
        {
            SetBoard(0,id);
            for(int i=Career.ContractCount-1;i>=0;i--)
            {
                var job=Career.Contract(i);
                if(job.terms.id!=id || !job.Active && !job.Succeeded)continue;
                SetBoard(job.Active?1:2,"#"+i);
                break;
            }
            ShowAgency(AgencyPage.Contracts);
        }

        void FundProject(PortProject project)
        {
            if(!approvingWorks || construction!=project.Service)return;
            approvingWorks=false;
            if(Career.Upgrade(project.Service))
            {
                Center?.Install(Career.Facilities);
                programMessage="Готово   ·   "+project.Name+"    "+CashChange(-project.Cost);
            }
            else programMessage=Career.Error??"Проверь остаток сверх резерва";
            uiDirty=true;
        }

        static string NeedsMessage(G services,in LaunchQuote quote)
        {
            if((services&G.Assembly)!=0)return quote.Parts>PortProject.BaseParts?
                $"Деталей {quote.Parts} из {PortProject.BaseParts}. Нужен высотный кран.":
                $"Высота {quote.Height:F1} м. Нужен высотный кран.";
            if((services&G.Pad)!=0)return $"Масса {quote.Mass/1000:F1} т. Усиль площадку для старта свыше 32 т.";
            if((quote.Kits&(Kit.Buffer|Kit.Composite))!=0)return "Для S3-B и H1-R нужна точная сборка.";
            return "Для O5, спектрографа и A30 нужна точная сборка.";
        }
    }
}

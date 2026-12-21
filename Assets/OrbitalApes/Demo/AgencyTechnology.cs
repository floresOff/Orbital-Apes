using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        Kit prototype=Kit.Recorder;
        BenchTrial trialResult;
        int trialLoad=1;

        void ProjectsFor(Kit selected)
        {
            prototype=PartUpgrade.All.First(k=>(k.Id&selected)!=0).Id;
            trialLoad=1;
            ShowAgency(AgencyPage.Technology);
        }

        static string DevelopmentIcon(Kit key)=>key switch
        {
            Kit.Buffer=>"Battery",Kit.Composite=>"HeatShield",_=>"Cpu"
        };

        void ShowKitShelf(PartSpec kit)
        {
            catalogFolded=library=showFiles=showTree=detailStats=false;
            partGroup=0;listOffset=0;sizeFilter=null;search=kit.Code;
            notice="Возьми "+kit.Code+" и выбери доработку у детали";
            uiDirty=true;
        }

        // A blueprint can travel between programs. Let the player inspect
        // or remove an unfamiliar option even when they cannot produce it.
        void UpgradeButton(Transform card,VehiclePart p,PartUpgrade kit,bool linked)
        {
            bool installed=p.upgraded;
            bool available=Career==null || Career.Qualified(kit.Id) &&
                (!kit.Precision || Career.Built(GroundService.Production));
            string label=installed?"Вернуть "+kit.Stock.Code:
                available?"Установить "+kit.Fitted.Code:"Проект "+kit.Fitted.Code;
            long delta=LaunchQuote.BasePrice(kit.Fitted)-LaunchQuote.BasePrice(kit.Stock);
            string hint=kit.Effect+"   ·   +"+(kit.Fitted.Dry-kit.Stock.Dry).ToString("0.#")+" кг";
            if(Career!=null)hint+="   ·   +"+Coins(delta);
            if(linked)hint+=" за деталь. Для всей группы";
            ui.Button(card,label,13,73,linked?258:325,42,()=>{
                if(Picked!=p || InHand)return;
                if(!installed && !available){ProjectsFor(kit.Id);return;}
                EditBranch(()=>Workbench.FitOption(!installed));
            },false,installed?"Undo2":available?DevelopmentIcon(kit.Id):"FlaskConical",installed,hint);
        }

        void DrawTechnology(RectTransform p)
        {
            var graph=Research.Graph;
            AgencyHeading(p,"Wrench","ДОРАБОТКИ",0,20,384);
            float top=56;
            foreach(var item in PartUpgrade.All)
            {
                bool on=prototype==item.Id,done=Career.Qualified(item.Id);
                bool bench=item.Basis(graph)!=null;
                bool requires=done && item.Precision && !Career.Built(GroundService.Production);
                string stage=requires?"Нужна точная сборка":done?"В производстве":bench?"Можно испытать":"Нужны данные";
                var row=ui.Hit(p,item.Name,0,top,400,97,()=>ProjectsFor(item.Id),on?Active:Strip,item.Effect).transform;
                ui.Icon(row,DevelopmentIcon(item.Id),36,48,29,on?Accent:Lavender);
                ui.CaptionAt(row,item.Name,72,33,315,20,on?Accent:OaTheme.Text,700);
                ui.CaptionAt(row,item.Fitted.Code+"   ·   "+stage,72,66,312,16,
                    requires?Warning:done?Success:bench?OaTheme.Focus:Secondary);
                top+=108;
            }
            AgencyHeading(p,"Radio","МЕТОДЫ СВЯЗИ",0,413,332);
            void Link(EngineeringCapability method,string name,float y)
            {
                bool enabled=(graph.Capabilities&method)!=0;
                ui.Icon(p,enabled?"BadgeCheck":"CircleDashed",15,y,20,enabled?Success:Secondary);
                ui.CaptionAt(p,name,38,y,350,17,enabled?Success:Secondary);
            }
            Link(EngineeringCapability.PacketCoding,"Уплотнение пакетов",456);
            Link(EngineeringCapability.LowPower,"Экономичная передача",494);
            ui.Button(p,"Дерево деталей",0,545,400,55,()=>ShowAgency(AgencyPage.Tree),false,"Network");

            var kit=PartUpgrade.For(prototype);
            var d=kit.Basis(graph);
            bool fitted=Career.Qualified(kit.Id);
            var desk=ui.Panel(p,426,0,694,604,Strip);
            AgencyHeading(desk,DevelopmentIcon(kit.Id),kit.Stock.Code+"    /    "+kit.Fitted.Code,28,40,342);
            string trade=$"+{kit.Fitted.Dry-kit.Stock.Dry:0.#} кг    ·    +"+Coins(LaunchQuote.BasePrice(kit.Fitted)-LaunchQuote.BasePrice(kit.Stock));
            ui.CaptionAt(desk,trade,370,40,296,18,Secondary,600,TextAnchor.MiddleRight);
            ui.CaptionAt(desk,kit.Effect,28,91,644,28,null,700);
            if(d==null)
            {
                var clue=kit.Next(graph);
                PrintArt(desk,kit.Id==Kit.Composite?"sensor":kit.Id==Kit.Buffer?"sky":"lab",28,134,638,192);
                AgencyHeading(desk,"FlaskConical",clue==null?"С чего начать":clue.Title,28,371,638,Accent);
                Paragraph(desk,kit.Goal,28,401,634,85,19);
                ui.CaptionAt(desk,clue?.Progress??"Опровержение гипотезы тоже даёт полезные данные.",
                    28,496,638,16,Secondary);
                ui.Button(desk,"Научная сводка",28,530,301,53,()=>ShowAgency(AgencyPage.Science),false,"Activity");
                if(AtCenter)ui.Button(desk,clue==null?"Лаборатория":"К гипотезе",343,530,322,53,
                    ()=>VisitLab(clue),true,"Microscope");
                return;
            }

            var a=d.WitnessA;var b=d.WitnessB;
            string evidence=kit.Id==Kit.Buffer?$"{a.value:N1} / {b.value:N1} Вт/м²":
                kit.Id==Kit.Composite?$"{a.third/1000:N1} кВт/м²   ·   {b.value:N0} К":
                $"{a.value:G4} / {b.value:G4} {OrbitalApes.Celestial.Experiment.For(a.kind).Unit}";
            ui.CaptionAt(desk,IndexBook.Code(d)+"   ·   "+d.Title,29,143,354,16,Lavender,600);
            ui.CaptionAt(desk,evidence,373,143,290,16,OaTheme.Focus,600,TextAnchor.MiddleRight);
            ui.Hit(desk,"Источник опыта",24,119,640,45,()=>SeeFinding(d),null,d.Conclusion);
            ui.Rule(desk,26,174,640);
            string Profile(int i)=>i==0?"Короткий":i==1?"Штатный":"Предельный";
            for(int i=0;i<3;i++)
            {
                int n=i;
                ui.Button(desk,Profile(n),28+216*n,196,206,46,()=>{
                    trialLoad=n;trialResult=null;programMessage=null;uiDirty=true;
                },false,null,n==trialLoad);
            }

            var trial=trialResult;
            if(trial==null || trial.Part!=kit)
            {
                string instructions=kit.Id switch
                {
                    Kit.Recorder=>"Выбери длительность серии без связи. Проверим, сколько замеров каждого варианта поместится в память до прохода над станцией.",
                    Kit.Buffer=>"Сравни питание антенны в тени. В короткой проверке батарея заряжена заранее. В остальных она заряжается на измеренном свету.",
                    _=>"Тепловой импульс нагреет оба щита. Сравни остаток аблятора и целостность корпуса. Это проверка материала без полёта."
                };
                Paragraph(desk,instructions,29,276,628,118,20);
                ui.CaptionAt(desk,"Расчёт бесплатный. Сравнение не расходует бортовые ресурсы.",28,437,636,17,Secondary);
                if(!fitted)ui.CaptionAt(desk,"Внедрение   "+Coins(kit.TestCost)+
                    (kit.Precision && !Career.Built(GroundService.Production)?"    ·    для выпуска нужна точная сборка":""),28,484,638,17,Lavender);
            }
            else
            {
                ui.CaptionAt(desk,trial.Condition,28,277,642,19,null,700);
                void Bar(string code,double value,float y,Color color)
                {
                    ui.CaptionAt(desk,code,28,y,81,18,color,700);
                    ui.Image(desk,null,117,y-6,384,12,Line);
                    float w=384*Mathf.Clamp01((float)(value/trial.Limit));
                    if(w>.01f)ui.Image(desk,null,117,y-6,w,12,color);
                    ui.CaptionAt(desk,value.ToString("0.#")+" "+trial.Units,514,y,148,18,color,700,TextAnchor.MiddleRight);
                }
                Bar(kit.Stock.Code,trial.Stock,328,Lavender);
                Bar(kit.Fitted.Code,trial.Fitted,370,trial.Passed?Success:Warning);
                Paragraph(desk,trial.Notes,28,399,638,65,17);
                bool enough=Career.ConstructionBudget>=kit.TestCost;
                string result=!trial.Passed?"За пределами режима. Выбери меньшую нагрузку.":
                    fitted?"Испытание пройдено":enough?(kit.Precision && !Career.Built(GroundService.Production)?
                    "Нужна точная сборка   ·   останется ":"Готово   ·   после внедрения ")+Coins(Career.Balance-kit.TestCost):
                    "Не хватает "+Coins(kit.TestCost-Career.ConstructionBudget)+" сверх резерва";
                ui.CaptionAt(desk,result,28,490,636,17,trial.Passed && (fitted || enough)?Success:Warning,600);
            }
            ui.Button(desk,trial==null?"Запустить стенд":"Повторить",28,530,280,53,()=>{
                trialResult=BenchTrial.Run(graph,prototype,trialLoad);
                programMessage=null;uiDirty=true;
            },trial==null,"Activity");

            if(!fitted)
            {
                bool ready=trial?.Passed==true && Career.Ready && Career.ConstructionBudget>=kit.TestCost;
                ui.Button(desk,"Внедрить "+Coins(kit.TestCost),319,530,346,53,ready?()=>{
                    if(trialResult!=trial || prototype!=kit.Id)return;
                    bool paid=Career.Certify(trial);
                    programMessage=paid?kit.Fitted.Code+"   ·   разработка завершена":Career.Error??"Проверь данные и резерв";
                    uiDirty=true;
                }:null,ready,"Wrench",false,kit.Precision?"Для выпуска нужна точная сборка. Сумма списывается один раз.":"Разовые затраты на внедрение");
            }
            else if(!Career.Technology.Known(kit.Stock.Kind))
                ui.Button(desk,"Открыть "+kit.Stock.Code,319,530,346,53,()=>FindTechnology(kit.Stock.Kind),true,"Network");
            else if(kit.Precision && !Career.Built(GroundService.Production))
                ui.Button(desk,"Точная сборка",319,530,346,53,()=>InspectWorks(GroundService.Production),true,"Warehouse");
            else if(InBay && Picked is { } part && part.kind==kit.Stock.Kind && !part.upgraded)
                ui.Button(desk,"Установить "+kit.Fitted.Code,319,530,346,53,()=>{
                    if(Picked!=part || !Career.Qualified(kit.Id))return;
                    PlayWorld();EditBranch(()=>Workbench.FitOption(true));
                },true,"Wrench");
            else if(AtCenter)ui.Button(desk,"Найти "+kit.Stock.Code+" в цехе",319,530,346,53,()=>{
                PlayWorld();
                if(!InBay){SelectFacility(0);EnterFacility();CompleteTransition();}
                if(!InBay)return;
                var match=LaunchDrawing.parts.Find(q=>q.kind==kit.Stock.Kind && !q.upgraded);
                if(match!=null)PickModule(match.id);
                else ShowKitShelf(kit.Stock);
            },true,"Warehouse");
        }
    }
}

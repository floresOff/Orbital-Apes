using System;
using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly string[] BranchNames={"Все дисциплины","Геология","Астрономия","Химия","Биология",
            "Физика","Планетология","Инженерия","Информатика"};
        int branchIndex;
        string inspected;
        bool showMission,hideForecast;
        void InspectProgram(Discovery d)
        {
            inspected=d?.Id;
            hideForecast=false;
            branchIndex=0;
            ChangeSciencePage(LabPage.Knowledge);
        }

        static string StatusOf(Discovery d)=>d.Result==Verdict.Refuted?"Опровергнуто":d.State switch
        {
            NodeKind.Lead=>"Зацепка",NodeKind.Hypothesis=>"Гипотеза",
            NodeKind.Experiment=>d.Grants!=0?"Стенд готов":"Можно проверить",
            NodeKind.Application=>"Внедрено",_=>"Подтверждено"
        };
        static Color Hue(Discovery d)=>d.Result==Verdict.Refuted?Warning:d.Resolved?Success:d.Ready?OaTheme.Focus:Lavender;

        void KnowledgeDesk()
        {
            var graph=Research.Graph;
            float h=H-154,w=W-1036;
            var filters=ui.Panel(page,32,126,344,h,CardArt);
            var map=ui.Panel(page,396,126,w,h,CardArt);
            var notes=ui.Panel(page,W-620,126,588,h,CardArt);
            ui.CaptionAt(filters,"Направления",25,40,295,23,null,700);
            Discipline Mask(int id)=>id==0?0:(Discipline)(1<<(id-1));
            bool Matches(Discovery n,int id)=>id==0 || (Mask(id)&n.Fields)!=0;
            for(int i=0;i<BranchNames.Length;i++)
            {
                int id=i;
                int count=graph.Programs.Count(n=>Matches(n,id));
                var pick=ui.Hit(filters,BranchNames[id],17,83+id*57,310,50,()=>
                {
                    branchIndex=id;
                    inspected=null;
                    uiDirty=true;
                },branchIndex==id?Active:SecondaryButton);
                ui.CaptionAt(pick.transform,BranchNames[id],17,25,240,18,null,600);
                ui.CaptionAt(pick.transform,count.ToString(),253,25,38,17,count>0?OaTheme.Text:Secondary,700,TextAnchor.MiddleRight);
            }
            ui.Rule(filters,23,608,298);
            ui.CaptionAt(filters,"ПРОГРАММА",26,642,292,15,Lavender,700);
            if(graph.Active is { } chosen)
                ui.Button(filters,chosen.Title,19,672,306,54,()=>InspectProgram(chosen),false,"Target");
            else Paragraph(filters,"Выбери зацепку и отправь цель в план сборочного цеха.",26,667,292,79,17);
            ui.CaptionAt(filters,"Проверено   "+graph.Reviewed,26,h-45,290,18,Success,700);

            var nodes=graph.Programs.Where(d=>Matches(d,branchIndex)).ToArray();
            Discovery focus=nodes.FirstOrDefault(d=>d.Id==inspected)??nodes.FirstOrDefault(d=>d==graph.Active)??nodes.FirstOrDefault();
            ui.CaptionAt(map,"Карта знаний",30,40,w-280,25,null,700);
            int revision=graph.Revision;
            var refresh=ui.Button(map,"Обновить",w-211,16,185,48,()=>uiDirty=true,false,"ChevronRight");
            refresh.gameObject.SetActive(false);
            onTelemetry+=()=>
            {
                if(graph.Revision!=revision && !refresh.gameObject.activeSelf)refresh.gameObject.SetActive(true);
            };
            if(focus==null)
            {
                ui.Photo(map,"elyria",w/2-89,149,178);
                ui.CaptionAt(map,"Начни с наблюдения",37,385,w-74,28,null,700,Middle);
                Paragraph(map,graph.Programs.Count==0?
                    "Установи плотномер M3, батарею и антенну. Запусти серию на подъёме. Верни записи в Венец по радио или доставь их в целой капсуле.":
                    "Здесь пока нет зацепок. Проверь другие дисциплины и проанализируй данные. Одно наблюдение может связать несколько областей.",
                    72,444,w-144,173,21);
                ui.Button(map,"Все дисциплины",w/2-135,h-115,270,56,()=>InspectProgram(null),false,"Layers");
                ui.CaptionAt(notes,"Первые экспедиции",30,42,509,24,null,700);
                ui.Rule(notes,25,84,538);
                int y=123;
                foreach(var k in new[]{K.Densimeter,K.Gravimeter,K.Telescope,K.Sampler,K.Magnetometer})
                {
                    var p=PartSpec.Get(k);
                    ui.CaptionAt(notes,p.Code+"    /    "+p.Name,30,y,526,19,Lavender,700);
                    Paragraph(notes,FieldNotes.Hint(k),30,y+27,526,77,18);
                    y+=117;
                }
                ui.Button(notes,"Открыть архив",30,h-92,528,60,()=>ChangeSciencePage(LabPage.Archive),true,"FolderOpen");
                return;
            }

            // Focused DAG. Only the neighbourhood is expanded. Links are real
            // prerequisites or shared evidence, not positions in a tech tree.
            var e=focus.Source;
            var r=e.First;
            var part=PartSpec.Get(r.kind);
            void Link(float x,float y,float a,float b)=>ui.Image(map,null,x,y,a,b,Lavender);
            void Stem(float y,float height)=>Link(w/2-1,y,2,height);
            void Node(Discovery n,float x,float y,float width)
            {
                var hit=ui.Hit(map,n.Title,x,y,width,78,()=>InspectProgram(n),n==focus?Active:SecondaryButton);
                ui.CaptionAt(hit.transform,n.Title,12,24,width-24,18,null,700,Middle);
                ui.CaptionAt(hit.transform,StatusOf(n),12,54,width-24,16,n==focus?OaTheme.Text:Hue(n),600,Middle);
            }
            void Fork(Discovery[] branches,float y,bool above)
            {
                float width=(w-60)/branches.Length;
                if(branches.Length>1)
                {
                    float line=above?y+95:y-17;
                    Link(30+width/2,line,w-60-width,2);
                    for(int i=0;i<branches.Length;i++)Link(29+width*(i+.5f),above?y+78:line,2,18);
                }
                else Stem(above?y+78:y-17,18);
                for(int i=0;i<branches.Length;i++)Node(branches[i],36+i*width,y,width-12);
            }

            if(focus.Parent==null)
            {
                var src=ui.Hit(map,"Источник",w*.16f,93,w*.68f,78,()=>ChangeSciencePage(LabPage.Archive,r),SecondaryButton);
                ui.CaptionAt(src.transform,part.Code+"    /    "+part.Name,19,24,w*.68f-38,19,null,700,Middle);
                ui.CaptionAt(src.transform,$"Получено {e.Received}    /    разобрано {e.Analyzed}",19,55,w*.68f-38,17,Lavender,600,Middle);
                Stem(171,18);
            }
            else Fork(focus.Other==null?new[]{focus.Parent}:new[]{focus.Parent,focus.Other},93,true);
            Stem(188,24);
            Node(focus,w*.2f,212,w*.6f);
            var next=graph.Programs.Where(n=>n.Parent==focus || n.Other==focus).Take(3).ToArray();
            if(next.Length==0)
            {
                var sibling=graph.Programs.FirstOrDefault(n=>n!=focus && n.Source==e && n.Parent==focus.Parent);
                if(sibling!=null)ui.Button(map,"Та же серия    /    "+sibling.Title,w*.15f,334,w*.7f,62,()=>InspectProgram(sibling),false,"Layers");
                else Paragraph(map,focus.Resolved?"Результат сохранён. Другие программы могут использовать этот вывод.":
                    "Проверь гипотезу. Результат покажет, куда двигаться дальше.",50,341,w-100,81,18);
            }
            else {Stem(290,27);Fork(next,333,false);}
            if(r.kind==K.Magnetometer)
            {
                // Thirty-degree sectors centred on multiples of 30°, west to east.
                for(int sector=0;sector<12;sector++)
                {
                    int lon=sector*30-180;
                    var point=e.Samples.FirstOrDefault(s=>Evidence.Sector(s)==sector);
                    float dx=(w-56)/12;
                    var tile=ui.Hit(map,"Сектор "+lon,30+sector*dx,418,dx-4,38,
                        point==null?null:()=>ChangeSciencePage(LabPage.Archive,point),
                        point==null?SecondaryButton:Active,point==null?"Пока нет пригодного замера":FieldNotes.Value(point));
                    ui.CaptionAt(tile.transform,lon+"°",0,19,dx-4,15,point==null?Secondary:OaTheme.Text,600,Middle);
                }
            }
            else ui.Rule(map,26,447,w-52);
            if(focus.Forecast is { } model)
            {
                ui.Button(map,hideForecast?"График":"Программы",w-221,457,192,50,()=>
                {hideForecast=!hideForecast;uiDirty=true;},false,hideForecast?"Layers":"ChevronRight");
                if(!hideForecast)
                {
                    ForecastPanel(map,model,w,h);
                    DiscoveryCard(notes,h,focus);
                    return;
                }
            }
            ui.CaptionAt(map,"Программы    /    "+nodes.Length,29,482,w-58,21,null,700);
            var list=ui.Scroll(map,16,518,w-32,h-540,nodes.Length*67+6);
            int firstVisible=Math.Max(0,Array.IndexOf(nodes,focus)-Math.Max(0,(int)((h-540)/134)));
            list.anchoredPosition=new Vector2(0,Mathf.Min(firstVisible*67,Mathf.Max(0,nodes.Length*67+6-h+540)));
            int row=0;
            foreach(var d in nodes)
            {
                var pick=ui.Hit(list,d.Title+" · "+d.Subject,6,row++*67,w-55,60,()=>
                {inspected=d.Id;hideForecast=false;uiDirty=true;},d==focus?Active:SecondaryButton);
                ui.CaptionAt(pick.transform,PartSpec.Get(d.Source.First.kind).Code,18,30,53,17,null,700);
                ui.CaptionAt(pick.transform,d.Title,79,30,w-475,18,null,700);
                ui.CaptionAt(pick.transform,d.Subject,w-382,30,118,17,Secondary);
                ui.CaptionAt(pick.transform,StatusOf(d),w-261,30,183,17,d==focus?OaTheme.Text:Hue(d),600,TextAnchor.MiddleRight);
            }
            DiscoveryCard(notes,h,focus);
        }

        void ForecastPanel(Transform p,DensityForecast model,float w,float h)
        {
            ui.CaptionAt(p,"Плотность    /    кг/м³    /    лог. шкала",30,481,w-262,20,null,700);
            var plot=OaControls.Node(p,"Прогноз плотности",126,536,w-157,h-680).gameObject.AddComponent<OaSciencePlot>();
            plot.Points.AddRange(model.Checks);
            plot.Forecast=model;
            plot.Focus=model.Worst;
            plot.Select=point=>ChangeSciencePage(LabPage.Archive,point);
            plot.Plot(false);
            ui.CaptionAt(p,Math.Pow(10,plot.High).ToString("G3"),9,546,109,16,Secondary,600,TextAnchor.MiddleRight);
            ui.CaptionAt(p,Math.Pow(10,plot.Low).ToString("G3"),9,h-153,109,16,Secondary,600,TextAnchor.MiddleRight);
            ui.CaptionAt(p,$"{plot.Left/1000:F2} км",126,h-122,185,16,Secondary);
            ui.CaptionAt(p,$"{plot.Right/1000:F2} км",w-218,h-122,187,16,Secondary,600,TextAnchor.MiddleRight);
            ui.CaptionAt(p,"Линия    /    прогноз до старта",28,h-79,301,17,OaTheme.Focus,700);
            ui.CaptionAt(p,"Точки    /    измерения M3",338,h-79,w-367,17,Lavender,700);
            ui.CaptionAt(p,model.Count>0?"Выделена наибольшая ошибка. Нажми точку для просмотра записи.":
                "Нужны данные другого полёта. Исходная кривая уже зафиксирована.",28,h-40,w-56,17,Secondary);
        }

        void DiscoveryCard(Transform p,float h,Discovery d)
        {
            var e=d.Source;
            var r=e.First;
            var graph=Research.Graph;
            ui.Photo(p,r.kind==K.Telescope?r.target:r.body,27,25,79);
            ui.CaptionAt(p,d.Subject+"     /     "+StatusOf(d),129,43,427,18,Hue(d),700);
            ui.CaptionAt(p,d.Title,129,83,427,24,null,700);
            var fields=Enumerable.Range(1,8).Where(i=>(d.Fields&(Discipline)(1<<(i-1)))!=0);
            ui.CaptionAt(p,string.Join("     +     ",fields.Select(i=>BranchNames[i])),30,145,528,18,Lavender,700);
            Paragraph(p,d.Question,30,177,524,88,21);
            ui.Rule(p,27,277,534);
            ui.CaptionAt(p,d.Resolved?"Результат проверки":"Условия эксперимента",30,312,526,20,Hue(d),700);
            Paragraph(p,d.Conclusion??d.Conditions,30,344,526,119,19);
            ui.CaptionAt(p,d.TestedRange??d.Progress,30,483,527,18,Lavender,700);
            void Read(ScienceReading sample,int y)
            {
                var hit=ui.Hit(p,"Запись "+sample.id,26,y,536,55,()=>ChangeSciencePage(LabPage.Archive,sample),SecondaryButton);
                string point=d.Partner.HasValue?PartSpec.Get(sample.kind).Code+"    "+FieldNotes.Height(sample.altitude):sample.kind switch
                {
                    K.Telescope=>FieldNotes.Height(sample.range),
                    K.Magnetometer or K.Sampler=>FieldNotes.Coordinates(sample.latitude,sample.longitude),
                    _=>FieldNotes.Height(sample.altitude)
                };
                ui.CaptionAt(hit.transform,point,17,28,232,17,null,600);
                string reading=sample.kind==K.Pyrometer && d.Partner.HasValue && (d.Kind==Q.MaxLoads || sample==d.Witnesses().Item1)?$"{sample.third/1000:F2} кВт/м²":
                    d.Kind==Q.Polarity?$"{sample.aux:+0.00;-0.00;0} мкТл":FieldNotes.Value(sample);
                ui.CaptionAt(hit.transform,reading,242,28,245,18,OaTheme.Focus,700,TextAnchor.MiddleRight);
                ui.Icon(hit.transform,"ChevronRight",510,28);
            }
            var (first,last)=d.Witnesses();
            Read(first,516);
            if(last!=null && last!=first)Read(last,580);
            else if(r.kind==K.Magnetometer)
                ui.CaptionAt(p,"Тестовый профиль B0   /   орбитальная съёмка",30,604,525,17,Warning);
            if(Research.Error!=null)ui.CaptionAt(p,Research.Error,30,h-190,525,17,Warning);

            bool selected=graph.Active==d;
            if(d.Grants==0)
                ui.Button(p,selected?"Снять с плана цеха":"Выбрать программу",26,h-160,536,54,
                    ()=>{if(selected)Research.Unpin();else Research.Choose(d.Id);uiDirty=true;},false,"Target",selected);
            else ui.CaptionAt(p,"Стендовое испытание    /    A2   A9   A30",31,h-131,526,18,Lavender,700);
            if(d.Ready)
                ui.Button(p,d.Grants==0?"Проверить гипотезу":"Испытать протокол",26,h-91,536,63,()=>
                {
                    Research.Test(d.Id);
                    inspected=d.Id;
                    uiDirty=true;
                },true,"FlaskConical");
            else
            {
                var unread=Research.Items.FirstOrDefault(x=>!x.Studied && (x.Data.kind==r.kind || x.Data.kind==d.Partner) && x.Data.body==r.body &&
                    (x.Data.target??"")== (r.target??"") && (!r.Physical || x.Data.mode==r.mode));
                ui.Button(p,unread==null?"Посмотреть данные":"Перейти к анализу",26,h-91,536,63,
                    ()=>ChangeSciencePage(LabPage.Archive,unread?.Data??r),unread!=null,"FolderOpen");
            }
        }

        void MissionReport(Transform panel,Discovery d,ScienceManifest kit)
        {
            var report=new ResearchMissionPlanner(d,kit);
            var part=PartSpec.Get(report.Sensor);
            ui.CaptionAt(panel,d.Title,23,36,480,22,null,700);
            Paragraph(panel,report.Conditions,23,74,485,86,18);
            void LineItem(int y,string label,string value,bool ok)
            {
                ui.CaptionAt(panel,label,23,y,173,17,Secondary);
                ui.CaptionAt(panel,value,198,y,308,18,ok?Success:Warning,700,TextAnchor.MiddleRight);
            }
            LineItem(184,d.Partner.HasValue?"D3 + T1":part.Code+"  /  "+part.Name,report.Installed?"Есть на борту":"Неполный комплект",report.Installed);
            LineItem(225,"Энергия",$"{report.BudgetWh:F2} из {kit.BatteryWh:F1} Вт·ч",report.Powered);
            LineItem(266,"Хранение",report.Sensor==K.Sampler?"K1   /   "+kit.Canisters:$"{report.Samples} из {kit.Slots} мест",report.Storage);
            LineItem(307,"Доставка",report.Retrieval?report.Sensor==K.Sampler || !kit.Connected?"Возврат капсулы":"Радио до Венца":"Проверь связь и возврат",report.Retrieval);
            ui.Rule(panel,24,342,480);
            Paragraph(panel,report.Interference,24,366,481,111,18);
            ui.CaptionAt(panel,report.Prepared?"Можно получить полную серию":"Есть ограничения   /   старт разрешён",23,516,490,20,report.Prepared?Success:Warning,700);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using ScienceRule=OrbitalApes.Celestial.Experiment;
using Note=OrbitalApes.Demo.FieldNotes;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        K? filterInstrument;
        string filterWorld;
        bool unreadOnly,showSeries;
        int sciencePage,plotChannel;
        string seriesReport;

        void ResetFilter()
        {
            seriesReport=null;
            showSeries=false;
            filterInstrument=null;filterWorld=null;
            unreadOnly=confirmErase=false;
            sciencePage=plotChannel=0;
        }

        void ReadPacket(ScienceReading r)
        {
            if(referenceReading!=null && (referenceReading.kind!=r?.kind || r?.kind==K.Telescope && referenceReading.target!=r.target))referenceReading=null;
            seriesReport=null;
            if(r?.kind!=selectedReading?.kind)plotChannel=0;
            selectedReading=r;
            uiDirty=true;
            confirmErase=false;
        }

        void LogBook(bool ground)
        {
            var data=ground?Research.Items.Select(f=>f.Data).ToList():Payload.Records.Select(p=>p.data).ToList();
            var kinds=data.Select(r=>r.kind).Distinct().OrderBy(k=>k).ToList();
            var worlds=data.Select(r=>r.name).Distinct().ToList();
            bool Fits(ScienceReading r)=>(!filterInstrument.HasValue || filterInstrument.Value==r.kind)
                && (filterWorld==null || filterWorld==r.name) &&
                (!ground || !unreadOnly || !Research.Lookup(r.id).Studied);
            var records=data.Where(Fits).Reverse().ToList();
            float h=ground?H-154:H-376;
            var left=ui.Panel(ground?recordLayer:page,32,126,440,h,CardArt);
            ui.CaptionAt(left,ground?"Архив открытий":"Память аппарата",24,36,291,23,null,700);
            var count=ui.CaptionAt(left,records.Count.ToString("N0"),317,36,95,20,Lavender,700,TextAnchor.MiddleRight);
            void Filter()
            {
                sciencePage=0;
                ReadPacket(null);
                referenceReading=null;
            }
            ui.Button(left,filterInstrument==null?"Все приборы":PartSpec.Get(filterInstrument.Value).Name,
                18,71,216,44,()=>
                {
                    int i=filterInstrument==null?0:kinds.IndexOf(filterInstrument.Value)+1;
                    filterInstrument=i>=kinds.Count?null:kinds[i];
                    Filter();
                },false,filterInstrument.HasValue?OaSymbols.Part(filterInstrument.Value):"ListFilter",filterInstrument.HasValue,"Переключить прибор");
            if(ground)
            {
                ui.Button(left,filterWorld??"Все миры",242,71,180,44,()=>
                {
                    int i=filterWorld==null?0:worlds.IndexOf(filterWorld)+1;
                    filterWorld=i>=worlds.Count?null:worlds[i];
                    Filter();
                },false,"Globe",filterWorld!=null,"Переключить мир");
                ui.Button(left,unreadOnly?"Весь архив":"Без анализа",18,125,216,42,
                    ()=>{unreadOnly=!unreadOnly;Filter();},false,null,unreadOnly);
                ui.Button(left,"На карте",242,125,180,42,records.Count>0?()=>
                {
                    researchZoom=1;
                    Locations(true);
                }:null,false,"Map",false,"Места наблюдений этим прибором");
            }
            else
            {
                ui.Button(left,"Отправить все",242,71,180,44,()=>{Payload.QueueAll();uiDirty=true;},false,OaSymbols.Upload);
                ui.Button(left,Payload.PreferRecorder?"Писать сначала на Q1":"Писать сначала в "+PartSpec.Get(Payload.Memory).Code,18,125,404,42,
                    Payload.Bus.First(K.Recorder)==null?null:()=>{Payload.PreferRecorder=!Payload.PreferRecorder;uiDirty=true;},
                    false,"Save",Payload.PreferRecorder,"Если место закончилось, используется другой носитель");
            }

            int n=Mathf.Max(1,Mathf.FloorToInt((h-250)/78));
            if(selectedReading==null || !records.Contains(selectedReading))
                selectedReading=records.Count>0?records[Math.Min(sciencePage*n,records.Count-1)]:null;
            int pages=Math.Max(1,(records.Count+n-1)/n);
            sciencePage=selectedReading==null?0:records.IndexOf(selectedReading)/n;
            for(int i=0;i<n && sciencePage*n+i<records.Count;i++)
            {
                var r=records[sciencePage*n+i];
                var spec=PartSpec.Get(r.kind);
                var cell=ui.Hit(left,"Запись "+r.id,15,183+i*78,410,70,()=>ReadPacket(r),
                    selectedReading==r?Active:SecondaryButton);
                var ink=selectedReading==r?OaTheme.Text:Secondary;
                ui.CaptionAt(cell.transform,spec.Name,15,22,182,17,null,700);
                ui.CaptionAt(cell.transform,Note.Value(r),201,22,193,17,null,700,TextAnchor.MiddleRight);
                ui.CaptionAt(cell.transform,$"{(r.HasImage?Subject(r.Image):r.kind==K.Telescope?r.targetName:r.name)}   /   {Note.Height(r.altitude)}",15,48,223,15,ink);
                var status=ui.CaptionAt(cell.transform,"",222,48,172,15,ink,600,TextAnchor.MiddleRight);
                if(ground)
                {
                    var item=Research.Lookup(r.id);
                    status.text=!item.Studied?"Ждёт анализа":item.Total>0?$"Изучено    +{item.Total}":"Изучено";
                    if(!item.Studied && r!=selectedReading)status.color=Success;
                }
                else
                {
                    var p=Payload.Records.First(x=>x.data==r);
                    onTelemetry+=()=>
                    {
                        if(Payload?.Bus.Find(p.carrier) is not { } carrier)return;
                        string note=p.sent?"В архиве":p.pending?$"{p.uploaded/p.Size:P0}":"Хранится";
                        status.text=carrier.Spec.Code+"   /   "+note;
                    };
                }
            }

            void Go(int step)=>ReadPacket(records[(sciencePage+step)*n]);
            ui.Button(left,"‹",16,h-61,74,43,sciencePage>0?()=>Go(-1):null);
            ui.CaptionAt(left,$"{sciencePage+1}     /     {pages}",96,h-40,248,17,Secondary,600,Middle);
            ui.Button(left,"›",350,h-61,74,43,sciencePage+1<pages?()=>Go(1):null);
            if(ground && !atLaboratory && data.Count>0)
            {
                // Don't tear down a chart under the cursor every time the antenna
                // finishes a packet. Keep the current selection until explicit refresh.
                int seen=data.Count;
                ui.Hit(left,"Обновить журнал",304,5,121,59,()=>Filter(),null,"Показать новые записи");
                onTelemetry+=()=>
                {
                    if(Research.Items.Count<=seen)return;
                    count.color=Success;
                    count.text="+"+(Research.Items.Count-seen)+" ↓";
                };
            }
            else if(!ground || !atLaboratory)
            {
                int qty=data.Count;
                string newest=qty>0?data[qty-1].id:null;
                onTelemetry+=()=>
                {
                    if(qty!=(ground?Research.Items.Count:Payload?.Records.Count) || !ground && qty>0 && Payload.Records[qty-1].data.id!=newest)uiDirty=true;
                };
            }
            if(selectedReading==null)
            {
                Paragraph(left,records.Count==data.Count?"Записей пока нет.":"По фильтру нет записей. Сними ограничение или выбери другой прибор.",25,205,381,128);
                EmptyResearch(ground);
                return;
            }
            if(selectedReading.HasImage)RecordPreview(ground?recordLayer:page,selectedReading,!ground && Payload.Exposed>0);
            if(ground && selectedReading.HasImage)PhotoReceipt(selectedReading);
            else if(ground)StudyDesk(data);
            else CargoDesk(Payload.Records.First(p=>p.data==selectedReading));
        }

        void EmptyResearch(bool ground)
        {
            var empty=ui.Panel(ground?recordLayer:page,W-650,126,618,457,CardArt);
            ui.Icon(empty,"FlaskConical",49,51,31);
            ui.CaptionAt(empty,ground?"Как получить первые данные":"Как сохранить замер",85,51,487,25,null,700);
            Paragraph(empty,ground?
                "В архив поступают записи с твоих аппаратов. Что измерять, где и каким способом — решаешь ты. В цехе можно собрать свой проект или взять готовый.":
                "Открой приборы и сними показания. У C1 есть место для 12 записей, у C0 — для 24. Для длинных серий можно поставить регистратор Q1.",
                34,101,548,123,20);
            ui.Rule(empty,34,240,548);
            Paragraph(empty,"Передай записи через антенну или верни их в целой кабине на Элирию. В архиве можно сравнить показания, построить профиль и получить очки за анализ.",34,269,548,120,19);
            if(!atLaboratory)ui.Button(empty,"К приборам",34,378,548,52,()=>ChangeSciencePage(LabPage.Sensors),true,"Gauge");
        }

        void ReadingHeader(RectTransform p,ScienceReading r,float width,bool hasNotes=false)
        {
            var rule=ScienceRule.For(r.HasImage?K.PanCamera:r.kind);
            var spec=PartSpec.Get(r.kind);
            ui.Photo(p,r.HasImage?r.Image.Main?.id??r.body:r.kind==K.Telescope?r.target:r.body,26,23,76);
            ui.CaptionAt(p,spec.Code+"    /    "+spec.Name+(r.kind!=K.Telescope?"":"   ·   "+r.targetName),122,45,width-(hasNotes?331:145),24,null,700);
            ui.CaptionAt(p,r.name+"     /     "+Note.Layer(r),122,79,width-145,17,Secondary);
            ui.Rule(p,27,118,width-54);
            bool radarButton=hasNotes && RadarSurvey.Accepts(r);
            ui.CaptionAt(p,Note.Value(r),26,164,width-(radarButton?242:52),r.HasImage?24:36,OaTheme.Focus,700);
            if(radarButton)ui.Button(p,"Сравнить",width-191,144,165,48,()=>OpenRadar(r),false,"LocateFixed",false,
                "Сравнить участки по измерениям H2");
            ui.CaptionAt(p,r.Physical?$"{rule.Channel}    {Note.Number(r.value)} {rule.Unit}":rule.Channel,
                28,201,width-58,17,Secondary);
            void Row(int y,string label,string val)
            {
                ui.CaptionAt(p,label,28,y,width*.46f,17,Secondary);
                ui.CaptionAt(p,val,width*.44f,y,width*.56f-27,17,null,700,TextAnchor.MiddleRight);
            }
            Row(244,rule.Second,Note.Number(r.aux));
            if(r.Physical && r.mode==SiteMode.Water && r.waterDepth>0)Row(278,"Глубина воды",Note.Height(r.waterDepth));
            else if(!r.Physical || r.surveyed && r.mode!=SiteMode.Water)Row(278,rule.Third,Note.Number(r.third));
            Row(312,"Высота",Note.Height(r.altitude));
            Row(346,"Момент AE0",$"{r.Instant.Total:N2} с");
            ui.CaptionAt(p,Note.Coordinates(r.latitude,r.longitude),27,391,width-54,18,null,600);
            ui.CaptionAt(p,Note.Area(r),27,424,width-54,17,Lavender);
            ui.Rule(p,27,456,width-54);
        }

        void CargoDesk(Specimen p)
        {
            float h=H-154;
            var panel=ui.Panel(page,W-602,126,570,h,CardArt);
            var lab=Payload;
            var r=p.data;
            ReadingHeader(panel,r,570);
            var carrier=lab.Bus.Find(p.carrier);
            int risk=lab.Exposed;
            if(risk>0)
            {
                var alert=ui.Panel(page,W*.5f-338,126,546,109,CardArt);
                ui.CaptionAt(alert,"На сбрасываемой ступени   "+risk,18,31,293,17,Warning,700);
                var hint=ui.CaptionAt(alert,"",18,73,507,16,Secondary);
                ui.Button(alert,ContactFlight.CanRecover?"На капсулу":"На спутник",335,9,193,44,()=>
                {
                    if(lab.Secure()>0)uiDirty=true;
                    else hint.text="Нет места. Передай данные в Венец или освободи память.";
                },false,"Save",false,"Перенести неотправленные записи на свободные места сохраняемого блока");
                hint.text="Передай записи или перенеси их до сброса.";
            }
            string where=!ContactFlight.Stack.StaysAboard(carrier)?"Уйдёт со ступенью":
                ContactFlight.CanRecover?"Возвращается с кабиной":"Останется на борту";
            ui.CaptionAt(panel,carrier.Spec.Code+"    /    "+where,28,490,510,18,null,700);
            var state=ui.CaptionAt(panel,"",28,527,516,17,Secondary);
            var progress=ui.Meter(panel,28,555,514,6,Accent);
            var feedback=ui.CaptionAt(panel,"",28,h-177,514,16,Warning,600);
            var note=Paragraph(panel,r.Physical?"Радио передаст только паспорт места отбора. Полная ценность доступна после доставки K1.":
                !ContactFlight.CanRecover?"Отправь запись в Венец по радио. До передачи она хранится только на борту.":
                "Для сохранения отправь данные или верни их в кабине. Сброс носителя уничтожит оставшиеся на нём записи.",28,581,515,h-746,17);
            bool done=p.sent;
            onTelemetry+=()=>
            {
                if(done!=p.sent || risk!=lab.Exposed)uiDirty=true;
                var f=Research.Lookup(r.id);
                int gain=Research.Possible(r,false);
                string credit=gain>0?"До +"+gain+" науки":"Для сравнения";
                state.text=f!=null?$"В архиве    /    +{f.ReceivedPoints} за доставку":
                    $"{(p.pending?"В очереди":"На борту")}    /    {p.uploaded:F1} из {p.Size} КиБ    /    {credit}";
                progress(p.sent?1:p.uploaded/p.Size);
            };
            ui.Button(panel,p.sent?"Изучить в архиве":p.pending?"Прервать передачу":r.Physical?"Передать паспорт":"Передать запись",
                27,h-147,516,55,()=>
                {
                    if(p.sent)ChangeSciencePage(LabPage.Archive,r);
                    else{lab.Queue(p,!p.pending);uiDirty=true;}
                },true,p.sent?OaSymbols.Archive:p.pending?"CircleMinus":OaSymbols.Upload);
            ui.Button(panel,carrier.kind!=K.Recorder?"В регистратор Q1":lab.Memory==K.Cabin?"В кабину C1":"В компьютер C0",27,h-79,252,48,
                r.Physical?null:()=>{if(lab.Move(p))uiDirty=true;else feedback.text=lab.Message;},false,carrier.kind!=K.Recorder?OaSymbols.Memory:OaSymbols.Part(lab.Memory));
            ui.Button(panel,confirmErase?"Удалить навсегда":"Освободить место",289,h-79,254,48,()=>
            {
                if(confirmErase){lab.Discard(p);ReadPacket(null);}
                else confirmErase=true;
                uiDirty=true;
            },false,null,confirmErase,"Переданные записи останутся в архиве");
        }

        void StudyDesk(List<ScienceReading> data)
        {
            var r=selectedReading;
            var f=Research.Lookup(r.id);
            float h=H-154,w=(W-546)*.5f;
            var p=ui.Panel(recordLayer,490,126,w,h,CardArt);
            ReadingHeader(p,r,w,true);
            string source=f.Material?"Образец доставлен":r.Physical?"Паспорт пробы":f.Returned?"Возвращено":"Принято по радио";
            if(f.Returned && f.ReceivedPoints==0 && !r.Physical)source="Повторный замер";
            ui.CaptionAt(p,source,28,492,w-250,19,null,700);
            ui.CaptionAt(p,f.ReceivedPoints>0?"Доставка    +"+f.ReceivedPoints:"Тема известна",w-226,492,198,16,Success,700,TextAnchor.MiddleRight);
            Paragraph(p,f.Studied?Note.Insight(r,f.Material):Note.Hint(r.kind),28,526,w-56,Mathf.Min(144,h-759),19);
            ui.Button(p,"В блокнот",w-191,16,165,48,()=>OpenNotebook(r),false,OaSymbols.Notebook,false,"Связать со своей экспедицией");
            var related=Research.Graph.Relevant(r,inspected);
            if(related!=null)
                ui.Button(p,"К исследованию    /    "+related.Title,27,h-227,w-54,48,()=>InspectProgram(related),
                    false,"Network",false,StatusOf(related));
            int gain=Research.Possible(r,f.Returned,true);
            if(Research.Error!=null)ui.CaptionAt(p,Research.Error,28,h-122,w-56,17,Warning);
            else if(seriesReport!=null)ui.CaptionAt(p,seriesReport,28,h-122,w-56,17,Success);
            else if(f.ProjectPoints>0)
                ui.Button(p,$"Новое сравнение    +{f.ProjectPoints} науки",27,h-162,w-54,54,()=>
                {
                    projectIndex=Research.Projects.ToList().FindIndex(g=>g.Sensor==r.kind);
                    ChangeSciencePage(LabPage.Projects);
                },false,"CircleCheck");
            else if(Career!=null)
            {
                long paid=Career.Fund.Contribution(f);
                string credit=paid>0?"Вклад в бюджет    +"+Coins(paid):"Повторный замер для сравнения";
                ui.CaptionAt(p,credit,28,h-122,w-56,17,Secondary);
            }
            else ui.CaptionAt(p,f.Studied?"Заключение записано в архив":
                gain>0?"Есть новые данные для исследования":"Тема уже изучена. Запись пригодится для сравнения",
                28,h-122,w-56,17,f.Studied?Success:Secondary);
            ui.Button(p,f.Studied?(f.StudyPoints>0?$"Изучено    /    +{f.StudyPoints} науки":"Заключение готово"):gain>0?$"Провести анализ    +{gain} науки":"Разобрать повторный замер",
                27,h-87,w-54,59,f.Studied?null:()=>{Research.Study(r.id);uiDirty=true;},!f.Studied,"FlaskConical");
            var q=ui.Panel(recordLayer,W-w-32,126,w,h,CardArt);
            int channels=r.Physical?1:ScienceTable.ChannelCount(r.kind);
            if(plotChannel>=channels)plotChannel=0;
            string axis=ScienceTable.Channel(r.kind,plotChannel);
            var heading=ui.CaptionAt(q,r.Physical?"История проб":"Профиль измерений",28,41,w-235,23,null,700);
            if(channels>1)
                ui.Button(q,$"Канал   {plotChannel+1} / {channels}",w-213,18,137,45,()=>
                {
                    plotChannel=(plotChannel+1)%channels;
                    uiDirty=true;
                },false,null,plotChannel!=0,"Следующая величина на графике");
            ui.CaptionAt(q,axis,28,81,w-266,17,Lavender);
            string ordinate=plotChannel==0 && r.kind==K.VacuumGauge && r.value<1e-6?"< 0,000001":
                Note.Number(ScienceTable.Value(r,plotChannel));
            ui.CaptionAt(q,ordinate,w-233,81,205,18,OaTheme.Focus,700,TextAnchor.MiddleRight);
            float graphH=h-600;
            var plot=OaControls.Node(q,"Профиль измерений",122,184,w-152,graphH).gameObject.AddComponent<OaSciencePlot>();
            var series=data.Where(a=>r.SameChannel(a) && (!plotTime || a.flight==r.flight))
                .OrderBy(a=>a.Instant.Total).ToList();
            int first=Math.Clamp(series.IndexOf(r)-128,0,Math.Max(0,series.Count-256));
            plot.Points.AddRange(series.Skip(first).Take(256));
            plot.Focus=r;
            plot.Select=point=>
            {
                if(Research.Lookup(point.id)?.Studied==true)unreadOnly=false;
                ReadPacket(point);
            };
            plot.Plot(plotTime,plotChannel,matchDisplay:true);
            // A single coordinate is not a curve. Show where the instrument
            // was located, and keep the original channel and TSV operations.
            bool comparable=series.Count>1 || plotTime && data.Any(a=>a.flight!=r.flight && r.SameChannel(a));
            if(comparable)
            {
                ui.Button(q,"По времени",25,111,(w-60)/2,45,()=>{plotTime=true;uiDirty=true;},false,"Icons/Flight/Clock",plotTime);
                ui.Button(q,"По высоте",35+(w-60)/2,111,(w-60)/2,45,()=>{plotTime=false;uiDirty=true;},false,"ArrowUpFromDot",!plotTime);
            }
            string legend;
            if(plot.Right>plot.Left)
            {
                ui.CaptionAt(q,Note.Number(plot.High),12,plot.SameReadout?184+graphH*.5f:192,103,16,Secondary,600,TextAnchor.MiddleRight);
                if(!plot.SameReadout)ui.CaptionAt(q,Note.Number(plot.Low),12,176+graphH,103,16,Secondary,600,TextAnchor.MiddleRight);
                string Scale(double x)=>plotTime?$"{x:N1} с":Note.Height(x);
                ui.CaptionAt(q,Scale(plot.Left),125,212+graphH,184,15,Secondary);
                ui.CaptionAt(q,Scale(plot.Right),w-220,212+graphH,192,15,Secondary,600,TextAnchor.MiddleRight);
                legend=plot.SameReadout?$"Замеров    {plot.Points.Count}    ·    Без изменений в пределах округления":
                    $"{(plotTime?"Один полёт":"Все полёты")}    /    {plot.Points.Count} из {series.Count}    /    Нажми точку";
            }
            else
            {
                plot.gameObject.SetActive(false);
                heading.text="Место замера";
                ShowReadingSite(q,f,w,comparable?176:108,h-372);
                legend=r.name+"    ·    "+Note.Height(r.altitude)+"    ·    Открыть карту";
            }
            var caption=ui.CaptionAt(q,legend,26,h-343,w-52,16,Secondary);
            ui.Tool(q,"Copy",w-46,41,()=>
            {
                GUIUtility.systemCopyBuffer=ScienceTable.Tsv(plot.Points,Research);
                caption.text=$"В буфере   {plot.Points.Count} строк    /    Вставь в таблицу   Ctrl + V";
                caption.color=Success;
            },"Копировать точки и выводы");
            ui.Rule(q,26,h-307,w-52);
            bool pinned=referenceReading!=null;
            var result=new ProfileNote(Research,r);
            bool details=result.Count>1 && showSeries && !pinned;
            ui.CaptionAt(q,details?"По серии   /   "+result.Count:"Сравнение",27,h-268,w-277,22,null,700);
            if(result.Count>1)
                ui.Button(q,details?"Сравнение":"Вывод по серии",w-230,h-289,201,43,()=>
                {
                    showSeries=!details;
                    referenceReading=null;
                    uiDirty=true;
                },false,details?"ChartScatter":"FileChartLine",details);
            if(details)
            {
                Paragraph(q,result.Result,27,h-226,w-54,128,17);
                ui.Button(q,"Сравнить две опорные точки",26,h-87,w-52,59,()=>
                {
                    showSeries=false;
                    referenceReading=result.A;
                    unreadOnly=false;
                    ReadPacket(result.B);
                },false,"Target");
                return;
            }
            var other=referenceReading??series.FirstOrDefault(x=>x!=r);
            bool show=other!=null && other!=r && other.kind==r.kind;
            if(show)
            {
                ui.CaptionAt(q,$"{(pinned?"Опора":"Первая точка")}    /    {other.name}    /    {Note.Height(other.altitude)}",
                    27,h-226,w-54,17,Lavender);
                double a=ScienceTable.Value(other,plotChannel),b=ScienceTable.Value(r,plotChannel);
                double delta=b-a;
                int comma=axis.LastIndexOf(',');
                string unit=comma<0?"":axis.Substring(comma+1).Trim();
                bool angle=r.kind==K.Telescope && plotChannel==2;
                if(angle)delta=(delta+540)%360-180;
                ui.CaptionAt(q,$"{Note.Number(a)}   →   {Note.Number(b)}  {unit}",27,h-183,w-54,21,null,700);
                string relative=a<=0 || angle || unit is "%" or "°" or "°C"?"":$"     /     {delta/a:+0.00%;-0.00%;0%}";
                ui.CaptionAt(q,"Изменение    "+(delta>0?"+":"")+Note.Number(delta)+" "+unit+relative,27,h-143,w-54,17,Secondary);
            }
            else Paragraph(q,pinned?"Выбери другую запись того же прибора. Точка отсчёта сохранится при смене высоты и места.":
                comparable && plotTime?"В других полётах есть замеры. Выбери «По высоте», чтобы увидеть их вместе.":
                "После второго замера можно сравнить показания. Выбери другую высоту или место, если тебе интересно, что изменится.",27,h-228,w-54,105,19);
            int batchSize=r.Physical?0:Math.Min(ResearchArchive.PageLimit,
                Research.Items.Count(item=>!item.Studied && ResearchArchive.Related(item.Data,r)));
            bool canBatch=batchSize>1 || f.Studied && batchSize>0;
            float buttonWidth=(w-62)*.5f;
            ui.Button(q,pinned?"Снять отметку":"За точку отсчёта",26,h-87,canBatch?buttonWidth:w-52,59,
                ()=>{referenceReading=pinned?null:r;uiDirty=true;},false,"Target",pinned);
            if(canBatch)ui.Button(q,$"Анализ серии   ·   {batchSize}",36+buttonWidth,h-87,buttonWidth,59,()=>
            {
                int before=Research.Points,done=Research.Projects.Count(g=>g.Complete);
                int added=Research.StudySeries(r.id);
                int closed=Research.Projects.Count(g=>g.Complete)-done;
                showSeries=true;
                unreadOnly=false;
                seriesReport=$"Изучено   {added}     /     Новых сравнений   {closed}     /     +{Research.Points-before} науки";
                uiDirty=true;
            },false,"Microscope",false,"Все принятые замеры этого прибора и цели за полёт, до 512 за раз");
        }
    }
}

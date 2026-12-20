using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void LayerMenu(RectTransform root,SciencePayload flight)
        {
            var p=ui.Panel(root,46,242,431,737,CardArt);
            var active=new HashSet<K>();
            foreach(var item in Research.Items)
                if(item.Data.body==globeBody)active.Add(item.Data.kind);
            ui.CaptionAt(p,flight==null?"Слои":"Слои   /   Приборы",26,43,354,20,null,700);
            for(int i=0;i<surveyChannels.Length;i++)
            {
                int index=i;
                var c=surveyChannels[i];
                var spec=PartSpec.Get(c.Sensor);
                bool present=flight?.Bus.First(c.Sensor)!=null;
                bool selected=globeChannel==i;
                var row=ui.Hit(p,c.Name,12,84+i*63,407,58,()=>SelectLayer(index),
                    selected?Active:null,c.Hint).transform;
                ui.CaptionAt(row,c.Name,18,29,260,18,selected?OaTheme.Text:Secondary,selected?700:600);
                string status=flight==null?(active.Contains(c.Sensor)?"Есть данные":"—"):
                    present?(flight.Mapping(c.Sensor)?"●  ":"")+spec.Code:"Нет "+spec.Code;
                ui.CaptionAt(row,status,275,29,113,15,selected?OaTheme.Text:present?OaTheme.Focus:Secondary,
                    600,TextAnchor.MiddleRight);
            }
        }

        static string Readout(Channel c,double v)=>c.Sensor switch
        {
            K.Radar=>c.Slope?$"{v:F1}°":$"{v:N0} м",
            K.Gravimeter=>$"{v:F4} м/с²",
            K.Thermometer=>$"{v:F1} °C",
            _=>FieldNotes.Number(v)+" "+c.Unit
        };

        void SurveySidebar(RectTransform root,Channel c,PlanetSurvey survey,SciencePayload flight,out Action onSamplesChanged)
        {
            onSamplesChanged=null;
            var sensor=c.Sensor;
            var spec=PartSpec.Get(sensor);
            ui.Button(root,c.Name,46,162,431,64,()=>{globeLayers=!globeLayers;uiDirty=true;},
                false,"Layers",globeLayers,"Сменить слой");
            ui.Icon(root,globeLayers?"ChevronLeft":"ChevronRight",438,194,19,Secondary);
            if(globeLayers)return;
            if(globePick>=0)
            {
                var cell=survey[globePick];
                var r=cell.Reading;
                var detail=ui.Panel(root,46,242,431,505,CardArt);
                ui.CaptionAt(detail,globeTrial!=null?"Расчётное значение":cell.OnBoard?"На борту":"В архиве",28,45,300,18,Secondary);
                ui.Tool(detail,"X",390,45,CloseGlobe,"Общий вид");
                ui.CaptionAt(detail,Readout(c,survey.Value(r)),26,110,382,32,OaTheme.Focus,700);
                ui.CaptionAt(detail,FieldNotes.Area(r),28,180,377,19,null,700);
                ui.CaptionAt(detail,FieldNotes.Coordinates(r.latitude,r.longitude),28,217,380,16,Secondary);
                ui.Rule(detail,26,252,379);
                ui.CaptionAt(detail,spec.Code+"    /    "+spec.Name,28,292,382,18);
                ui.CaptionAt(detail,"Высота прибора    "+FieldNotes.Height(r.altitude),28,332,390,17,Secondary);
                if(globeTrial!=null)ui.Button(detail,"Вернуться к витку",26,412,379,60,CloseGlobe,false,"Orbit");
                else if(c.Sensor==K.Radar && !cell.OnBoard && RadarSurvey.Accepts(r))
                    ui.Button(detail,"Сравнить участки",26,412,379,60,()=>OpenRadar(r),false,"LocateFixed");
                else if(!cell.OnBoard)ui.Button(detail,"Подробности замера",26,412,379,60,()=>ChangeSciencePage(LabPage.Archive,r),false,"FileChartLine");
                else ui.Button(detail,"Память аппарата",26,412,379,60,()=>ChangeSciencePage(LabPage.Cargo,r),false,OaSymbols.Memory);
                return;
            }

            var summary=ui.Panel(root,46,242,431,349,CardArt);
            var title=ui.CaptionAt(summary,"",28,53,375,26,null,700);
            var counts=ui.CaptionAt(summary,"",29,101,382,17,Secondary);
            var gradient=OaControls.Node(summary,"Диапазон",28,145,375,71);
            for(int i=0;i<38;i++)ui.Image(gradient,null,i*9.85f,0,10.2f,6,SurveyInk.Ramp(i/37f));
            var low=ui.CaptionAt(gradient,"",0,41,180,18);
            var high=ui.CaptionAt(gradient,"",183,41,192,18,null,600,TextAnchor.MiddleRight);
            var single=ui.CaptionAt(summary,"",28,166,376,25,OaTheme.Focus,700);
            var guide=Paragraph(summary,"",28,228,375,105,17);
            void Totals()
            {
                int cells=survey.Occupied.Count;
                title.text=cells==0?"Пока нет замеров":$"Районы    {cells:N0} / {SurveyGrid.Count:N0}";
                counts.text=globeTrial!=null?$"Пробный виток    /    {survey.Total} замеров":cells==0?spec.Code+"     /     "+spec.Name:
                    $"В архиве   {survey.Received:N0}"+(flight==null?"":$"      На борту   {survey.OnBoard:N0}");
                bool range=SurveyInk.HasSpread(survey);
                gradient.gameObject.SetActive(range);
                single.text=cells==0 || range?"":Readout(c,survey.Low);
                low.text=Readout(c,survey.Low);
                high.text=Readout(c,survey.High);
                if(cells>0 && sensor==K.Gravimeter)
                {
                    var lo=FieldNotes.Height(survey.LowAltitude);
                    var hi=FieldNotes.Height(survey.HighAltitude);
                    string heights=lo==hi?lo:lo+" — "+hi;
                    guide.text=$"Высота замеров   {heights}\nЦвет показывает притяжение у аппарата. Чем выше орбита, тем оно слабее.";
                    return;
                }
                guide.text=globeTrial!=null?"Результат расчёта для пробного аппарата. Данные экспедиции показаны отдельно.":cells==0?c.Hint: sensor==K.Radar?
                    "Цвет района показывает последний замер. Там, где нет точек, видна только базовая карта.":
                    "Цвет показывает последний замер в районе на высоте аппарата. Нажми на точку, чтобы узнать высоту.";
            }
            Totals();
            onSamplesChanged=Totals;
            if(flight==null)
            {
                TrialControl(root,c);
                if(globeTrial!=null)
                {
                    Paragraph(root,c.Hint,65,622,399,113,18);
                    return;
                }
                var r=Paragraph(root,"На борту открой «Наука» и выбери «Съёмка». Прибор запишет новые районы по пути.",65,622,399,113,18);
                if(survey.Total!=0)r.text=c.Hint;
                if(survey.Total>0)ui.Button(root,"Последний замер",46,762,431,54,()=>
                {
                    globePick=survey.Latest;
                    var entry=survey[globePick].Reading;
                    globePose.Aim(entry.latitude,entry.longitude,globePose.Zoom);
                    uiDirty=true;
                },false,"LocateFixed");
                return;
            }

            bool installed=flight.Bus.First(sensor)!=null && !flight.Broken;
            bool scanning=flight.Mapping(sensor);
            bool timed=flight.Interval(sensor)>0 && !scanning;
            var group=ui.Panel(root,46,614,431,326,CardArt);
            ui.Button(group,!installed?"Нужен "+spec.Code:timed?"Остановить серию":scanning?"Остановить съёмку":"Сканировать",
                24,23,383,63,!installed?null:()=>
                {
                    if(timed)flight.Series(sensor,0);
                    else flight.MapNewAreas(sensor,!scanning);
                    uiDirty=true;
                },!scanning && !timed && installed,scanning || timed?"Pause":"ScanLine");
            var status=Paragraph(group,"",28,112,376,77,18);
            var power=ui.CaptionAt(group,"",28,211,377,17,Secondary);
            ui.Button(group,flight.Relay?"Автосвязь   вкл":"Автосвязь   выкл",24,249,383,53,
                flight.Broken?null:()=>{flight.Relay=!flight.Relay;uiDirty=true;},false,OaSymbols.Upload,false,
                "Общий режим борта. Новые записи передаются при появлении связи. Прежние остаются в памяти.");
            var clock=ui.Button(root,"Пауза",46,968,205,51,()=>Clock.Toggle(),false,"Icons/Flight/Clock");
            var clockText=clock.GetComponentInChildren<UnityEngine.UI.Text>();
            ui.Button(root,"На борту",264,968,213,51,()=>ChangeSciencePage(LabPage.Cargo),false,OaSymbols.Memory);
            onTelemetry+=()=>
            {
                clockText.text=Clock.Paused?"Продолжить":Clock.Rate+"×    Пауза";
                string reason=flight.Blocked(sensor);
                string message=flight.Broken?"Борт утрачен. Переданные записи остались в архиве.":
                    !installed?"На этой ступени нет прибора "+spec.Code+".":
                    timed?"Идёт запись по времени. Съёмка районов доступна после остановки серии.":
                    !scanning?"По одному замеру в каждом новом районе. Работает и с закрытой картой.":
                    Clock.Paused?"Съёмка включена. Время остановлено.":
                    flight.Visited(sensor)?"Этот район уже есть. Прибор ждёт следующего.":reason??"Съёмка включена";
                status.text=message;
                status.color=scanning && !Clock.Paused && message==reason?Warning:Secondary;
                power.text=$"{flight.Bus.Charge/3600:F1} Вт·ч    /    "+(flight.Relay?RadioStatus():"Запись в память");
            };
        }
    }
}

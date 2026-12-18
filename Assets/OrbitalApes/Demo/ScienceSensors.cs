using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using ScienceRule=OrbitalApes.Celestial.Experiment;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void Acquire()
        {
            if(Payload==null || Payload.Bus.First(instrument)==null)return;
            if(OpticalTrain.Dedicated(instrument))
            {
                var p=Payload.Bus.Find(preferredLens);
                OpenOptics(p!=null && p.kind==instrument?p.id:Payload.Bus.First(instrument).id);
                return;
            }
            Payload.Capture(instrument);
            uiDirty=true;
        }

        void SensorShelf()
        {
            var lab=Payload;
            var sensors=lab.Bus.Parts.Where(p=>p.Spec.Instrument).Select(p=>p.kind).Distinct().OrderBy(k=>k).ToArray();
            if(sensors.Length>0 && !sensors.Contains(instrument))instrument=sensors[0];
            var personal=Journal.Pinned;
            var wantedTools=personal?.Sensors;
            float height=H-376;
            var left=ui.Panel(page,32,126,440,height,CardArt);
            ui.Button(left,"Съёмка",17,11,201,44,OpenPlanetSurvey,false,"Globe",false,"Сканировать планету по пути");
            ui.Button(left,"Программы",229,11,194,44,()=>
            {
                planTransmit=lab.Relay;
                ChangeSciencePage(LabPage.Programs);
            },false,"Layers");
            float shelf=height-135;
            if(personal!=null)
            {
                shelf-=53;
                ui.Button(left,NoteLabel(personal.Title,32),17,height-113,404,45,()=>
                {
                    noteId=personal.Id;
                    OpenNotebook();
                },false,"Pencil",false,"Моя экспедиция");
            }
            else if(Research.Graph.Active is {Resolved:false} mission)
            {
                var wanted=PartSpec.Get(mission.Source.First.kind);
                string cue=lab.Bus.First(wanted.Kind)==null?"Нужен "+wanted.Code:
                    mission.Partner is { } mate?lab.Bus.First(mate)==null?"Нужен "+PartSpec.Get(mate).Code:"D3 + T1":wanted.Code;
                shelf-=53;
                ui.Button(left,cue+"    /    "+mission.Title,17,height-113,404,45,()=>InspectProgram(mission),false,"Target");
            }
            float row=Mathf.Min(65,shelf/Mathf.Max(1,sensors.Length));
            if(sensors.Length==0)
            {
                Paragraph(left,lab.Broken?"Капсула потеряна. Все успешно переданные записи остались в архиве.":
                    "На текущей ступени нет приборов. В цехе выбери бак или приборную секцию и открой раздел науки.",24,100,390,168);
            }
            for(int i=0;i<sensors.Length;i++)
            {
                var k=sensors[i];
                var spec=PartSpec.Get(k);
                float y=68+row*i;
                var b=ui.Hit(left,"Прибор "+spec.Code,14,y,412,row-5,
                    ()=>{instrument=k;uiDirty=true;},k==instrument?Active:FocusInterface?null:SecondaryButton);
                float cy=(row-5)/2;
                bool chosen=wantedTools?.Contains(k)==true;
                if(chosen)ui.Image(b.transform,null,5,cy-9,3,18,OaTheme.Focus);
                ui.CaptionAt(b.transform,spec.Code,17,cy,45,17,k==instrument?OaTheme.Text:chosen?OaTheme.Focus:FocusInterface?Secondary:Lavender,600);
                var label=ui.CaptionAt(b.transform,spec.Name,74,cy,238,18,null,k==instrument?700:600);
                var state=ui.CaptionAt(b.transform,"",315,cy,80,14,Secondary,600,TextAnchor.MiddleRight);
                onTelemetry+=()=>
                {
                    bool running=lab.Interval(k)>0;
                    bool available=lab.Blocked(k)==null;
                    state.text=running?(available?lab.Mapping(k)?"Съёмка":"Серия":"Ожидание"):available?FocusInterface?"":"Готов":"—";
                    if(FocusInterface)label.color=k==instrument || available?OaTheme.Text:Secondary;
                    state.color=running?(available?Success:Warning):available?OaTheme.Text:Secondary;
                };
            }
            if(lab.Bus.HasWing)
                ui.Button(left,lab.Bus.Deployed?"Сложить крылья":"Раскрыть крылья",18,height-60,403,44,
                    ()=>{lab.Extend(!lab.Bus.Deployed);uiDirty=true;},false,"Sun",lab.Bus.Deployed,"Автозащита при напоре выше 240 Па");
            else ui.CaptionAt(left,lab.Automatic?"Серия активна    /    "+sensors.Count(k=>lab.Interval(k)>0):"Датчики расходуют заряд при замере",23,height-34,396,16,Secondary);
            if(sensors.Length==0)return;
            var part=PartSpec.Get(instrument);
            if(OpticalTrain.Dedicated(instrument))
            {
                var card=ui.Panel(page,W-602,126,570,H-154,CardArt);
                ui.CaptionAt(card,part.Code+"    /    "+part.Name,28,41,476,25,null,700);
                ui.Icon(card,CameraGlyph,525,41,26);
                CameraShelf(card,instrument);
                return;
            }
            var rule=ScienceRule.For(instrument);
            float h=H-154;
            var p=ui.Panel(page,W-602,126,570,h,CardArt);
            ui.CaptionAt(p,part.Code+"    /    "+part.Name,28,41,476,25,null,700);
            ui.Icon(p,"Scan",525,41,26);
            var place=ui.CaptionAt(p,"",28,81,instrument==K.Telescope?254:510,17,Secondary);
            if(instrument==K.Telescope)
            {
                var open=lab.Bus.Parts.FirstOrDefault(b=>b.kind==K.Telescope && !lab.Bus.Enclosed(b.id));
                ui.Button(p,open==null?"Закрыт N2":"Видоискатель",300,56,208,46,
                    open==null?null:()=>OpenOptics(open.id),false,CameraGlyph);
                void Turn(int step,bool visible=false){lab.Aim(step,visible);uiDirty=true;}
                ui.Button(p,"‹",28,112,54,56,()=>Turn(-1));
                ui.Button(p,lab.Site.Frame[lab.Target].Body.Name,89,112,383,56,
                    ()=>Turn(1,true),false,"Target",true,"Следующая видимая цель");
                ui.Button(p,"›",480,112,54,56,()=>Turn(1));
            }
            else if(instrument is K.Pyrometer or K.ImpactProbe && lab.Bus.First(K.Pyrometer)!=null && lab.Bus.First(K.ImpactProbe)!=null)
                ui.Button(p,"Связать D3 и T1",28,112,506,56,()=>
                {
                    lab.LoadSeries(Cadence[intervalChoice]);
                    uiDirty=true;
                },false,"Layers",false,"Перезапустить обе серии с шагом выбранного прибора");
            else Paragraph(p,FieldNotes.Hint(instrument),28,98,514,77,18);
            ui.Rule(p,28,203,514);
            var latest=ui.CaptionAt(p,"",28,241,507,16,Lavender);
            var value=ui.CaptionAt(p,"",28,293,516,39,null,700);
            var detail=ui.CaptionAt(p,"",28,344,515,17,Secondary);
            var high=ui.CaptionAt(p,"",11,387,104,15,Secondary,600,TextAnchor.MiddleRight);
            var low=ui.CaptionAt(p,"",11,h-306,104,15,Secondary,600,TextAnchor.MiddleRight);
            var chart=OaControls.Node(p,"Динамика",120,378,426,h-675).gameObject.AddComponent<OaSciencePlot>();
            var note=ui.CaptionAt(p,"",28,h-273,514,16,Secondary);
            chart.Select=r=>ChangeSciencePage(LabPage.Cargo,r);
            // No synthetic trace or free reading. Explain which channels the first sample will record.
            RectTransform channels=null;
            if(FocusInterface)
            {
                channels=OaControls.Node(p,"Каналы",28,380,514,h-676);
                ui.Rule(channels,0,0,514);
                ui.CaptionAt(channels,"В том же замере",0,28,508,17,Secondary);
                ui.CaptionAt(channels,rule.Second,0,65,251,18,null,600);
                ui.CaptionAt(channels,rule.Third,261,65,252,18,null,600);
            }
            ui.Rule(p,28,h-248,514);
            ui.CaptionAt(p,$"Замер    {rule.Joules} Дж     /     {rule.KiB} КиБ",28,h-219,317,17);
            var destination=ui.CaptionAt(p,"",335,h-219,202,17,Lavender,700,TextAnchor.MiddleRight);
            var status=ui.CaptionAt(p,"",28,h-183,516,17,Secondary);
            ui.Button(p,instrument==K.Sampler?"Взять пробу":"Снять показания",28,h-148,284,56,Acquire,true,"FlaskConical",false,"Разовый замер    Enter");
            ui.Button(p,lab.Relay?"Автосвязь   вкл":"Автосвязь   выкл",322,h-148,219,56,
                ()=>{lab.Relay=!lab.Relay;uiDirty=true;},false,"RadioTower",lab.Relay,"Передавать новые записи при первой возможности");
            int period=lab.Interval(instrument);
            bool active=period>0;
            bool mapping=lab.Mapping(instrument);
            if(active && !mapping)intervalChoice=Math.Max(0,Array.IndexOf(Cadence,period));
            ui.Button(p,mapping?"Остановить съёмку":active?"Остановить серию":"Запустить серию",28,h-79,284,49,
                instrument==K.Sampler?null:()=>{lab.Series(instrument,active?0:Cadence[intervalChoice]);uiDirty=true;},
                false,active?"Pause":"Play-Bold",active,"Серия работает и при закрытой панели");
            ui.Button(p,mapping?"Новые районы":$"Шаг   {Cadence[intervalChoice]} с",322,h-79,219,49,mapping || instrument==K.Sampler?null:()=>
            {
                intervalChoice=(intervalChoice+1)%Cadence.Length;
                if(active)lab.Series(instrument,Cadence[intervalChoice]);
                uiDirty=true;
            },false,"Icons/Flight/Clock");
            int version=-1;
            onTelemetry+=()=>
            {
                place.text=FieldNotes.Coordinates(lab.Site.Latitude,lab.Site.Longitude)+"    ·    "+FieldNotes.Height(lab.Site.Air.Altitude);
                var storage=lab.Carrier(instrument);
                destination.text=storage==null?"Нет места":$"{storage.Spec.Code}     {lab.Used(storage.id)} / {ScienceSpec.For(storage.kind).Slots}";
                string reason=lab.Blocked(instrument);
                status.text=Research.Error??reason??(instrument==K.Magnetometer?lab.MagneticAdvice:lab.Message)??"Готов к измерению";
                status.color=reason==null && Research.Error==null && (instrument!=K.Magnetometer || lab.MagneticQuality>=75)?Success:Warning;
                if(version==lab.Revision)return;
                version=lab.Revision;
                chart.Points.Clear();
                foreach(var packet in lab.Records)if(!packet.data.HasImage && packet.data.kind==instrument &&
                    (instrument!=K.Telescope || packet.data.target==lab.Site.Frame[lab.Target].Body.Id))chart.Points.Add(packet.data);
                var r=chart.Points.LastOrDefault();
                chart.Focus=r;
                if(channels)
                {
                    bool empty=r==null;
                    channels.gameObject.SetActive(empty);
                    chart.gameObject.SetActive(!empty);
                }
                if(chart.gameObject.activeSelf)chart.Plot(true);
                high.text=r==null?"":FieldNotes.Number(chart.High);
                low.text=r==null || chart.Low==chart.High?"":FieldNotes.Number(chart.Low);
                latest.text=r==null?(FocusInterface?"Основной канал":"ОЖИДАНИЕ ЗАМЕРА"):$"ПОСЛЕДНИЙ ЗАМЕР    /    {FieldNotes.Height(r.altitude)}";
                value.text=r==null?rule.Channel:FieldNotes.Value(r);
                detail.text=r==null?"Единица измерения    "+rule.Unit:
                    instrument==K.Magnetometer?$"±{r.ErrorBand:F2} мкТл    /    Изоляция {r.third:F0} %    /    "+(r.UsableField?"Для карты":r.surveyOrbit?"Помехи":"Вне орбиты"):
                    $"{rule.Second}    {FieldNotes.Number(r.aux)}      /      {rule.Third}    {FieldNotes.Number(r.third)}";
                note.text=r==null?(FocusInterface?"График появится после замера":"Включи серию, чтобы проследить изменения"):
                    $"Замеров   {chart.Points.Count}     /     {chart.Right:F1} с     ·     Нажми точку для разбора";
            };
        }
    }
}

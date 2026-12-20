using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using ScienceRule=OrbitalApes.Celestial.Experiment;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // Keep the command attached to the specimen on screen, even during a
        // live series. Only the payload spends energy or submits a reading.
        void InstrumentReadout(RectTransform p,float h,K kind)
        {
            var lab=Payload;
            var rule=ScienceRule.For(kind);
            var heading=ui.CaptionAt(p,rule.Channel,28,219,514,17,Secondary);
            var value=ui.CaptionAt(p,"",28,266,514,37,null,700);
            var detail=ui.CaptionAt(p,"",28,311,514,17,Secondary);

            // The first observation has a location and two companion channels.
            // A trend only exists once a second compatible record is on board.
            var single=OaControls.Node(p,"Паспорт замера",28,340,514,h-748);
            float offset=Mathf.Clamp((h-828)*.19f,0,30);
            var labelA=ui.CaptionAt(single,"",0,16+offset,247,17,Secondary);
            var labelB=ui.CaptionAt(single,"",267,16+offset,247,17,Secondary);
            var left=ui.CaptionAt(single,"",0,54+offset,247,21,null,700);
            var right=ui.CaptionAt(single,"",267,54+offset,247,21,null,700);
            ui.Image(single,null,254,8+offset,1,55,Line);
            var metadata=ui.CaptionAt(single,"",0,h-768,514,16,Secondary);
            metadata.gameObject.SetActive(h>=891);
            void Channel(UnityEngine.UI.Text caption,UnityEngine.UI.Text reading,string channel,double? number)
            {
                int comma=channel.LastIndexOf(',');
                caption.text=comma<0?channel:channel.Substring(0,comma);
                string unit=comma<0?"":channel.Substring(comma+1).Trim();
                reading.text=number.HasValue?FieldNotes.Number(number.Value)+" "+unit:
                    string.IsNullOrEmpty(unit)?"Безразмерное":unit;
                reading.color=number.HasValue?OaTheme.Text:Secondary;
            }
            var high=ui.CaptionAt(p,"",12,353,96,15,Secondary,600,TextAnchor.MiddleRight);
            var low=ui.CaptionAt(p,"",12,h-419,96,15,Secondary,600,TextAnchor.MiddleRight);
            var chart=OaControls.Node(p,"Динамика",119,343,419,h-752).gameObject.AddComponent<OaSciencePlot>();
            chart.Select=r=>ChangeSciencePage(LabPage.Cargo,r);
            var note=ui.CaptionAt(p,"",28,h-389,514,16,Secondary);

            var help=OaControls.Node(p,"О записи",28,h-364,514,100);
            ui.Rule(help,0,0,514);
            Paragraph(help,kind==K.Sampler?
                "Передать можно только паспорт пробы. Для полного анализа верни контейнер K1 на Элирию.":
                "После замера можно сразу передать показания в Венец или оставить их на борту до возвращения.",0,20,514,75,18);

            Specimen displayed=null;
            var delivery=OaControls.Node(p,"Доставка",28,h-365,514,108);
            var progress=ui.Meter(delivery,0,0,514,4,OaTheme.Focus);
            var state=ui.CaptionAt(delivery,"",0,27,514,17,null,600);
            bool Current()=>Payload==lab && displayed!=null &&
                lab.Records.Contains(displayed) && !lab.Broken;
            var send=ui.Button(delivery,"Передать в Венец",0,51,290,50,()=>
            {
                if(!Current())return;
                var r=displayed.data;
                if(displayed.sent && Research.Lookup(r.id) is { } item)
                    ChangeSciencePage(LabPage.Archive,item.Data);
                else if(displayed.pending)OpenContact();
                else if(lab.Queue(displayed,true))uiDirty=true;
            },false,OaSymbols.Upload);
            var action=send.GetComponentInChildren<Text>();
            var glyph=send.transform.GetChild(0).GetComponent<Image>();
            ui.Button(delivery,"К записи",300,51,214,50,()=>
            {
                if(Current())ChangeSciencePage(LabPage.Cargo,displayed.data);
            },false,OaSymbols.Memory,false,"Хранение, перенос и подробности");
            void Command(string title,string icon)
            {
                if(send.name==title)return;
                send.name=title;
                action.text=title;
                glyph.sprite=ui.Kit.Art("Icons/"+icon);
            }
            void Receipt()
            {
                var r=displayed.data;
                var carrier=lab.Bus.Find(displayed.carrier)?.Spec.Code;
                var item=Research.Lookup(r.id);
                bool accepted=displayed.sent && item!=null;
                progress(accepted?1:displayed.uploaded/Math.Max(1,displayed.Size));
                state.color=Secondary;
                if(accepted)
                {
                    bool passport=r.Physical && !item.Material;
                    string credit=item.ReceivedPoints>0?$"    +{item.ReceivedPoints} науки":"";
                    state.text=passport?"Паспорт в архиве. Проба остаётся в K1":
                        item.Studied?"Заключение в архиве":
                        (item.Returned?"Доставлено на Элирию":"Венец принял запись")+credit;
                    state.color=OaTheme.Focus;
                    Command("Открыть в архиве",OaSymbols.Archive);
                    return;
                }
                bool queued=displayed.pending;
                bool clear=lab.Bus.Link.State==LinkState.Ready && lab.Bus.Capacity>0 &&
                    (lab.Bus.Charge>0 || lab.Bus.Generation>=lab.Bus.Link.Watts) && Research.Error==null;
                if(queued)
                {
                    string mode=lab.Active==displayed?"Передача":"В очереди";
                    state.text=!clear?"В очереди    ·    "+RadioStatus():Clock.Paused?
                        "В очереди    ·    Пауза. Продолжи время вверху":
                        $"{mode}    ·    {displayed.uploaded:N1} из {displayed.Size} КиБ";
                    if(!clear || Clock.Paused)state.color=Warning;
                    Command("Сеанс связи","RadioTower");
                }
                else
                {
                    bool risk=lab.AtRisk(displayed);
                    state.text=risk && r.Physical?"K1 уйдёт со ступенью. Передай паспорт пробы":
                        risk?$"{carrier} уйдёт со ступенью. Открой запись":
                        !clear?$"Запись в {carrier}    ·    "+RadioStatus():
                        r.Physical?"Проба в K1. Радио передаст только паспорт":
                        $"Записано в {carrier}    ·    {displayed.Size} КиБ";
                    if(!clear || risk)state.color=Warning;
                    Command(r.Physical?"Передать паспорт":clear?"Передать в Венец":"В очередь связи",OaSymbols.Upload);
                }
            }

            int revision=-1;
            string body=null;
            onTelemetry+=()=>
            {
                if(Payload!=lab || lab.Broken)return;
                if(revision!=lab.Revision || body!=lab.Site.Body.Id)
                {
                    revision=lab.Revision;
                    body=lab.Site.Body.Id;
                    displayed=null;
                    chart.Points.Clear();
                    foreach(var packet in lab.Records)
                    {
                        var reading=packet.data;
                        if(reading.HasImage || reading.kind!=kind || reading.body!=body ||
                            kind==K.Telescope && reading.target!=lab.Site.Frame[lab.Target].Body.Id)continue;
                        displayed=packet;
                        chart.Points.Add(reading);
                    }
                    var r=displayed?.data;
                    chart.Focus=r;
                    bool multiple=chart.Points.Count>=2;
                    bool series=multiple && chart.Points[0].Instant.Total!=r.Instant.Total;
                    single.gameObject.SetActive(!series);
                    help.gameObject.SetActive(r==null);
                    delivery.gameObject.SetActive(r!=null);
                    chart.gameObject.SetActive(series);
                    if(series)chart.Plot(true,matchDisplay:true);
                    bool constant=series && chart.SameReadout;
                    high.rectTransform.anchoredPosition=new Vector2(12,high.rectTransform.sizeDelta.y*.5f-
                        (constant?343+(h-752)*.5f:353));
                    high.text=series?FieldNotes.Number(chart.High):"";
                    low.text=series && !constant?FieldNotes.Number(chart.Low):"";
                    heading.text=r==null?(kind==K.Sampler?"Физический образец":"Основной канал"):
                        (r.Physical?"Место отбора":rule.Channel)+"    ·    "+FieldNotes.Height(r.altitude);
                    value.text=r==null?(kind==K.Sampler?"Грунт или вода":rule.Channel):FieldNotes.Value(r);
                    value.color=r==null?OaTheme.Text:OaTheme.Focus;
                    if(r==null)
                    {
                        detail.text=kind==K.Sampler?"В паспорте также указана гравитация":"Единица измерения    "+rule.Unit;
                        Channel(labelA,left,rule.Second,null);
                        Channel(labelB,right,rule.Third,null);
                        metadata.text=kind==K.Sampler?"В воде прибор также проверит глубину":"Оба канала входят в тот же замер";
                        note.text=kind==K.Sampler?"Паспорт сохранит координаты места отбора":"Серия повторяет замер с выбранным шагом";
                    }
                    else
                    {
                        detail.text=kind==K.Magnetometer?$"±{r.ErrorBand:F2} мкТл    /    Изоляция {r.third:F0} %    /    "+
                            (r.UsableField?"Для карты":r.surveyOrbit?"Помехи":"Вне орбиты"):
                            series?$"{rule.Second}    {FieldNotes.Number(r.aux)}      /      {rule.Third}    {FieldNotes.Number(r.third)}":
                            FieldNotes.Area(r);
                        metadata.text=FieldNotes.Coordinates(r.latitude,r.longitude);
                        if(r.Physical)
                        {
                            Channel(labelA,left,rule.Channel+", "+rule.Unit,r.value);
                            bool water=r.mode==SiteMode.Water && r.waterDepth>0;
                            Channel(labelB,right,water?"Глубина, м":rule.Second,water?r.waterDepth:r.aux);
                        }
                        else if(!series)
                        {
                            Channel(labelA,left,rule.Second,r.aux);
                            Channel(labelB,right,rule.Third,r.third);
                        }
                        note.text=constant?$"За {chart.Right:F1} с без изменений в пределах округления":
                            series?$"Замеров    {chart.Points.Count}    /    {chart.Right:F1} с    ·    Нажми точку для разбора":
                            r.Physical?"Сохрани контейнер до возвращения":multiple?"Для графика нужны замеры в разные моменты":
                            "Второй замер покажет изменение на графике";
                    }
                }
                if(displayed!=null)Receipt();
            };
        }
    }
}

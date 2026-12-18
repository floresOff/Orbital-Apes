using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void PageStepper(Transform root,float x,float y,int current,int pages,Action<int> change)
        {
            if(pages<2)return;
            ui.Tool(root,"ChevronLeft",x-91,y,()=>change((current+pages-1)%pages),"Назад");
            ui.CaptionAt(root,$"{current+1}   /   {pages}",x-55,y,110,17,Secondary,700,Middle);
            ui.Tool(root,"ChevronRight",x+91,y,()=>change((current+1)%pages),"Вперёд");
        }

        string SourcePlace(ScienceReading r)=>r.kind==ModuleKind.Telescope?
            "Съёмка с "+r.name+"    /    "+FieldNotes.Height(r.range):
            FieldNotes.Coordinates(r.latitude,r.longitude)+"    /    "+FieldNotes.Height(r.altitude);

        void CaseLine(Transform parent,Discovery d,int y,bool selected,Action select)
        {
            var cell=ui.Hit(parent,"Дело "+IndexBook.Code(d),19,y,428,76,select,selected?Active:SecondaryButton,d.Question).transform;
            PrintArt(cell,Illustration(d),7,7,82,62,12);
            ui.CaptionAt(cell,d.Title,108,25,281,19,null,700);
            ui.CaptionAt(cell,IndexBook.Code(d)+"    /    "+d.Subject+"    /    "+StatusOf(d),
                108,53,285,15,selected?OaTheme.Text:Hue(d),600);
            ui.Icon(cell,"ChevronRight",402,38,19);
        }

        void StudioList(Transform root,List<Discovery> rows,Discovery d,bool journal)
        {
            int pages=(rows.Count+6)/7;
            if(studioPage<0 || studioPage>=pages)studioPage=rows.IndexOf(d)/7;
            var list=ui.Panel(root,42,242,466,711,CardArt);
            ui.CaptionAt(list,journal?"Проверки":"Все исследования",25,39,317,21,null,700);
            ui.CaptionAt(list,rows.Count.ToString("N0"),350,39,85,18,Lavender,700,TextAnchor.MiddleRight);
            for(int i=0;i<7 && studioPage*7+i<rows.Count;i++)
            {
                var item=rows[studioPage*7+i];
                CaseLine(list,item,74+83*i,item==d,()=>{studioId=item.Id;uiDirty=true;});
            }
            PageStepper(list,233,674,studioPage,pages,next=>
            {
                studioPage=next;studioId=rows[next*7].Id;uiDirty=true;
            });
            var r=d.Source.First;
            var card=ui.Panel(root,531,242,739,711,CardArt);
            EvidencePanel(card,d);
            ui.CaptionAt(card,d.Title,33,383,657,30,null,700);
            ui.CaptionAt(card,SourcePlace(r),35,430,658,18,Lavender);
            Paragraph(card,d.Question,35,471,661,91,22);
            ui.Rule(card,33,571,667);
            ui.CaptionAt(card,d.TestedRange??d.Progress,35,598,653,17,Secondary);
            ui.Button(card,"В лабораторию",27,632,333,54,()=>Studio(StudioTab.Lab,d),true,"FlaskConical");
            ui.Button(card,"На карте",376,632,335,54,()=>ChangeSciencePage(LabPage.Locations,r),false,"Map",
                false,"Координаты прибора в момент измерения");

            var next=ui.Panel(root,1292,242,586,711,CardArt);
            ui.Icon(next,d.Result==Verdict.Refuted?"X":d.Resolved?"CircleCheck":"Crosshair",47,51,28,Hue(d));
            ui.CaptionAt(next,StatusOf(d),81,51,461,25,Hue(d),700);
            Paragraph(next,d.Conclusion??d.Conditions,30,99,525,110,20);
            ui.Rule(next,28,217,530);
            ui.CaptionAt(next,"Показания",30,252,268,21,null,700);
            ui.CaptionAt(next,"Изучено    "+d.Source.Analyzed+" / "+d.Source.Received,285,252,270,17,Secondary,600,TextAnchor.MiddleRight);
            void Witness(ScienceReading sample,int y)
            {
                var row=ui.Hit(next,"Замер "+sample.id,26,y,534,56,()=>ChangeSciencePage(LabPage.Archive,sample),SecondaryButton,
                    "Посмотреть запись и построить график").transform;
                string position=FieldNotes.Height(sample.kind==ModuleKind.Telescope?sample.range:sample.altitude);
                ui.CaptionAt(row,PartSpec.Get(sample.kind).Code+"    /    "+position,19,28,228,17,null,600);
                int channel=d.Kind==Inquiry.Polarity?1:sample.kind==ModuleKind.Pyrometer && d.Partner.HasValue &&
                    (d.Kind==Inquiry.MaxLoads || sample==d.Witnesses().Item1)?2:0;
                string value=channel==0?FieldNotes.Value(sample):channel==1?$"{sample.aux:F2} мкТл":$"{sample.third/1000:F2} кВт/м²";
                ui.CaptionAt(row,value,248,28,235,18,OaTheme.Focus,700,TextAnchor.MiddleRight);
                ui.Icon(row,"ChevronRight",508,28,19);
            }
            var (first,last)=d.Witnesses();
            Witness(first??r,285);
            if(last!=null && last!=first)Witness(last,351);
            var links=IndexBook.Links(d);
            var follow=links.FirstOrDefault(e=>!e.Resolved && DiscoveryIndex.Connection(d,e)==DiscoveryIndex.Relation.FollowUp)
                ??links.FirstOrDefault(e=>!e.Resolved);
            ui.CaptionAt(next,follow!=null?"Следующий вопрос":"Источник",31,450,519,18,Lavender,700);
            if(follow!=null)
                ui.Button(next,follow.Title,26,475,534,53,()=>StudioItem(follow),false,"ChevronRight");
            else ui.Button(next,"Открыть исходный замер",26,475,534,53,()=>ChangeSciencePage(LabPage.Archive,r),false,"Cylinder");
            ui.Button(next,"Методика и связи",26,559,534,52,()=>InspectProgram(d),false,"Layers");
            bool canCompare=last!=null && last!=first && first!=null && first.SameChannel(last);
            if(d.Resolved)
                ui.Button(next,canCompare?"Сравнить показания":"Открыть запись",26,632,534,54,()=>
                {
                    ChangeSciencePage(LabPage.Archive,first??r);
                    if(canCompare)referenceReading=last;
                },true,"LayoutGrid");
            else StudioAction(next,d,26,632,534);
        }

        void StudioAction(Transform p,Discovery d,float x,float y,float width)
        {
            if(d.Ready)
            {
                ui.Button(p,d.Grants==0?"Проверить гипотезу":"Испытать протокол",x,y,width,54,()=>
                {
                    if(Research.Test(d.Id))
                    {
                        selectionFilter=default;
                        Studio(StudioTab.Journal,d);
                    }
                    else uiDirty=true;
                },true,"FlaskConical");
                return;
            }
            var unread=PendingStudy(d);
            if(unread!=null)
                ui.Button(p,"Перейти к анализу",x,y,width,54,()=>ChangeSciencePage(LabPage.Archive,unread),true,"Cylinder");
            else if(d.Grants==0)
                ui.Button(p,"Составить план",x,y,width,54,()=>Studio(StudioTab.Plan,d),true,"Rocket");
            else ui.Button(p,"К исходным данным",x,y,width,54,()=>InspectProgram(d),true,"Layers");
        }

        ScienceReading PendingStudy(Discovery d)
        {
            var r=d.Source.First;
            return Research.Items.FirstOrDefault(x=>!x.Studied && (x.Data.kind==r.kind || x.Data.kind==d.Partner) &&
                x.Data.body==r.body && (x.Data.target??"")== (r.target??"") && (!r.Physical || x.Data.mode==r.mode))?.Data;
        }
    }
}

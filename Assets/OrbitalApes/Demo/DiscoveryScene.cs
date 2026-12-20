using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using Link=OrbitalApes.Celestial.DiscoveryIndex.Relation;
using Filter=OrbitalApes.Celestial.DiscoveryIndex.Filter;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static Color FieldColor(int i)=>i switch {0=>OaTheme.Text,1 or 5 or 7=>Lavender,_=>OaTheme.Focus};
        static Discipline BranchMask(int i)=>i==0?0:(Discipline)(1<<(i-1));
        void DisciplineRail(Transform root)
        {
            var rail=ui.Panel(root,32,265,64,546,TileArt);
            for(int i=0;i<BranchNames.Length;i++)
            {
                var field=BranchMask(i);
                bool selected=selectionFilter.Field==field;
                int count=Research.Graph.Programs.Count(d=>field==0 || (d.Fields&field)!=0);
                var b=ui.Hit(rail,BranchNames[i],8,10+i*59,48,48,()=>
                {
                    selectionFilter=new Filter(selectionFilter.World,field,selectionFilter.Status,selectionFilter.Search);
                    Studio(StudioTab.Lab);
                },selected?Active:null,BranchNames[i]+"    /    "+count).transform;
                ui.Icon(b,FieldIcons[i],24,24,23,selected?OaTheme.Text:count==0?Disabled:FieldColor(i));
            }
        }

        RectTransform MapArea(Transform root)
        {
            float scale=.9f+studioZoom*.1f;
            var stage=OaControls.Node(root,"Поле связей",1000*(1-scale),590*(1-scale),1920,1080);
            stage.localScale=new Vector3(scale,scale,1);
            return stage;
        }

        static DiscoveryLines Wires(Transform root)
        {
            var ink=OaControls.Node(root,"Связи",0,0,1920,1080).gameObject.AddComponent<DiscoveryLines>();
            ink.raycastTarget=false;
            return ink;
        }

        void GlobeCard(Transform p,Discovery d,float cx,float cy,float radius)
        {
            ui.Photo(p,DiscoveryIndex.World(d),cx-radius,cy-radius,radius*2);
            var ellipse=Wires(p);
            var c=new Vector2(cx,cy);
            var faint=Lavender;faint.a=.5f;
            ellipse.Loop(c,radius+17,radius+17,faint,0,true);
            var teal=OaTheme.Focus;teal.a=.72f;
            ellipse.Loop(c,radius*1.35f,radius*.46f,teal,-.47f);
            float at=cx+radius*1.35f*Mathf.Cos(-.47f);
            float level=cy+radius*1.35f*Mathf.Sin(-.47f);
            ellipse.Loop(new Vector2(at,level),6,6,OaTheme.Focus);
            ui.Hit(p,"Миры программы",cx-radius,cy-radius,2*radius,2*radius,
                ()=>Studio(StudioTab.Worlds,d),null,"Выбрать другой мир");
            ui.Button(p,d.Subject,cx-96,cy+radius-25,192,48,()=>Studio(StudioTab.Worlds,d),false,"Globe2");
        }

        void DiscoveryScene(Transform root,Discovery d)
        {
            var p=MapArea(root);
            var links=IndexBook.Links(d);
            var wires=Wires(p);
            var sample=d.Source.First;
            var sensor=PartSpec.Get(sample.kind);
            var teal=OaTheme.Focus;
            wires.Link(new Vector2(531,434),new Vector2(710,452),teal);
            wires.Link(new Vector2(416,771),new Vector2(773,682),teal);
            GlobeCard(p,d,364,510,184);

            var chip=ui.Hit(p,"Исходный замер",225,771,371,96,
                ()=>ChangeSciencePage(LabPage.Archive,sample),TileArt,"Исходная запись и график").transform;
            ui.Icon(chip,OaSymbols.Part(sample.kind),43,48,30,teal);
            ui.CaptionAt(chip,"Первый замер    /    "+sensor.Code,84,31,242,19,null,700);
            ui.CaptionAt(chip,FieldNotes.Value(sample)+"    ·    "+d.Source.Received+" в архиве",84,65,247,16,teal);
            ui.Icon(chip,"ChevronRight",344,48,18);

            var card=ui.Panel(p,705,346,401,352,CardArt);
            Wires(p).Outline(new Rect(705,346,401,352),Hue(d));
            PrintArt(card,Illustration(d),9,9,383,230);
            var badge=ui.Panel(card,23,23,209,42,Strip);
            ui.Icon(badge,d.Result==Verdict.Refuted?"X":d.Resolved?"CircleCheck":d.Ready?"FlaskConical":"MessageCircleQuestion",24,21,19,Hue(d));
            ui.CaptionAt(badge,StatusOf(d),44,21,155,16,Hue(d),700);
            ui.CaptionAt(card,d.Title,24,271,353,25,null,700);
            ui.CaptionAt(card,d.Subject,24,315,212,17,Secondary);
            ui.CaptionAt(card,IndexBook.Code(d),242,315,135,17,Lavender,700,TextAnchor.MiddleRight);
            ui.Hit(card,"Подробная карта знаний",0,0,401,352,()=>InspectProgram(d),null,d.Question);
            ui.Button(p,"Открыть находку",755,778,300,54,()=>Studio(StudioTab.Board,d),true,"ChevronRight");
            ui.CaptionAt(p,d.TestedRange??d.Progress,681,875,448,18,Secondary,600,Middle);

            if(links.Count==0)
            {
                var link=ui.Hit(p,"Условия проверки",1280,405,460,236,()=>Studio(StudioTab.Plan,d),
                    CardArt,"Проверить комплект приборов").transform;
                wires.Link(new Vector2(1109,522),new Vector2(1280,522),Lavender,true);
                ui.Icon(link,"Crosshair",39,44,25);
                ui.CaptionAt(link,d.Resolved?"Результат":"Условия проверки",71,44,350,21,null,700);
                Paragraph(link,d.Conclusion??d.Conditions,28,83,404,103,19);
                ui.CaptionAt(link,d.Ready?"Проверить в лаборатории":"К плану исследования",28,201,363,18,teal);
                ui.Icon(link,"ChevronRight",419,201);
                return;
            }

            int n=links.Count;
            float gap=Mathf.Min(235,524f/n);
            for(int i=0;i<n;i++)
            {
                var target=links[i];
                float y=527+gap*(i-(n-1)*.5f);
                float from=404+240*(i+.5f)/n;
                var relation=DiscoveryIndex.Connection(d,target);
                var color=FocusInterface?Secondary:Hue(target);
                string label=relation==Link.FollowUp?"Продолжение":relation==Link.Origin?"Основание":"Общие замеры";
                float h=studioZoom==2 && n<4?149:n>4?90:111;
                wires.Link(new Vector2(1109,from),new Vector2(1268,y),color,true);
                var node=ui.Hit(p,"Связь "+IndexBook.Code(target),1268,y-h*.5f,346,h,
                    ()=>StudioItem(target),TileArt,target.Question).transform;
                ui.Icon(node,target.Result==Verdict.Refuted?"X":target.Resolved?"CircleCheck":target.Ready?"FlaskConical":"MessageCircleQuestion",42,45,25,color);
                ui.CaptionAt(node,target.Title,77,34,252,20,null,700);
                ui.CaptionAt(node,label+"   /   "+IndexBook.Code(target),77,68,252,16,color);
                if(h>115)Paragraph(node,target.Question,19,88,309,53,16);
                if(FocusInterface)continue;
                var k=PartSpec.Get(target.Source.First.kind);
                string code=target.Grants!=0?"Стенд":target.Partner.HasValue?"D3 + T1":k.Code;
                wires.Link(new Vector2(1614,y),new Vector2(1722,y),teal,true);
                wires.Loop(new Vector2(1778,y),49,49,teal);
                ui.Icon(p,target.Grants!=0?"BadgeCheck":"FlaskConical",1778,y-11,23,teal);
                ui.CaptionAt(p,code,1736,y+19,84,16,null,700,Middle);
                ui.Hit(p,"План "+IndexBook.Code(target),1729,y-49,98,98,()=>StudioItem(target,StudioTab.Plan),
                    null,target.Grants!=0?"Стендовое испытание":k.Name);
            }
        }

        void WorldClusters(Transform root,List<Discovery> rows)
        {
            var p=MapArea(root);
            var groups=rows.GroupBy(DiscoveryIndex.World).ToArray();
            int pages=(groups.Length+5)/6;
            worldPage=Mathf.Clamp(worldPage,0,pages-1);
            var batch=groups.Skip(worldPage*6).Take(6).ToArray();
            var wires=Wires(p);
            Vector2 hub=new(960,559);
            for(int i=0;i<batch.Length;i++)
            {
                var world=batch[i];
                float angle=(.5f+i)*Mathf.PI*2/batch.Length;
                if(batch.Length==1)angle=0;
                if(batch.Length==2)angle=i*Mathf.PI;
                float x=hub.x+575*Mathf.Cos(angle),y=hub.y+232*Mathf.Sin(angle);
                var center=new Vector2(x,y);
                var direction=(center-hub).normalized;
                wires.Link(hub+direction*116,center-direction*92,Lavender,true);
                wires.Loop(center,91,91,OaTheme.Focus);
                ui.Photo(p,world.Key,x-83,y-83,166);
                void Open()
                {
                    selectionFilter=new Filter(world.Key,selectionFilter.Field,selectionFilter.Status,selectionFilter.Search);
                    Studio(StudioTab.Board,world.First());
                }
                ui.Hit(p,world.First().Subject,x-86,y-86,172,172,Open);
                ui.Button(p,world.First().Subject+"     "+world.Count(),x-112,y+78,224,45,Open);
            }
            var disk=ui.Panel(p,848,476,224,166,CardArt);
            ui.Icon(disk,"Globe2",112,35,34);
            ui.CaptionAt(disk,rows.Count.ToString("N0"),10,83,204,36,null,700,Middle);
            ui.CaptionAt(disk,"в выборке",10,128,204,18,Secondary,600,Middle);
            if(pages>1)PageStepper(root,960,925,worldPage,pages,next=>{worldPage=next;uiDirty=true;});
        }
    }
}

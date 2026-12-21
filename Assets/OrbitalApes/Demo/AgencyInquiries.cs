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
        // Read actual parent/other links and outcomes for this programme. The
        // physical part list is finite. The research side grows with discoveries.
        void DrawInquiries(RectTransform shell,RectTransform card,TechnologyTree tree)
        {
            var graph=Research.Graph;
            if(graph.Programs.Count==0)
            {
                PrintArt(shell,"lab",35,118,1138,772);
                AgencyHeading(card,"Microscope","ПЕРВОЕ НАБЛЮДЕНИЕ",24,51,408,OaTheme.Focus);
                ui.CaptionAt(card,"Пока нет гипотез",24,119,410,30,null,700);
                Paragraph(card,"Измерения добавляют свои ветви. Можно поднять ракету на 100 м и установить M3. Или выйти из кабины с ручным прибором.",24,180,405,162,20);
                Paragraph(card,"Передай результат в «Венец» или привези его в целой кабине. Сравни условия и проведи проверку. Опровержение тоже пригодится.",24,396,405,190,20);
                ui.Button(card,"Телеметрия",24,691,409,55,()=>FindTechnology(ModuleKind.Densimeter),true,"Radio");
                return;
            }

            var list=graph.Programs;
            void Select(Discovery item)
            {
                selectedIdea=item.Id;
                uiDirty=true;
            }
            const int size=7;
            var focus=graph.Find(selectedIdea)??graph.Active??list.FirstOrDefault(d=>d.Ready)??list[0];
            int ix=0;
            while(ix<list.Count-1 && list[ix]!=focus)ix++;
            int offset=ix/size*size;
            AgencyHeading(shell,"Microscope","Темы   ·   "+list.Count,39,144,309,Lavender);
            for(int i=offset;i<Math.Min(offset+size,list.Count);i++)
            {
                var item=list[i];
                var strip=ui.Hit(shell,"Тема "+(i+1),32,181+(i-offset)*87,316,78,
                    ()=>Select(item),focus==item?Active:Strip,item.Question).transform;
                ui.Icon(strip,item.Resolved?"CircleCheck":item.Ready?"FlaskConical":"CircleDashed",27,39,21,Hue(item));
                ui.CaptionAt(strip,item.Title,54,24,246,18,focus==item?Accent:OaTheme.Text);
                ui.CaptionAt(strip,PartSpec.Get(item.Source.First.kind).Code+"    ·    "+item.Subject,54,53,245,16,Secondary);
            }
            ui.Button(shell,"",32,831,60,54,offset==0?null:()=>Select(list[offset-1]),false,"ChevronLeft")
                .name="Назад по темам";
            ui.CaptionAt(shell,$"{ix+1}    /    {list.Count}",103,859,172,18,Secondary,600,TextAnchor.MiddleCenter);
            ui.Button(shell,"",288,831,60,54,offset+size>=list.Count?null:()=>Select(list[offset+size]),false,"ChevronRight")
                .name="Дальше по темам";

            var board=ui.Panel(shell,373,117,808,774,Strip);
            AgencyHeading(board,"Waypoints","Связи исследования",24,38,675);
            void Wire(float x,float y,float end,float bottom)
            {
                ui.Image(board,null,x,y,2,bottom-y,Line);
                ui.Image(board,null,Math.Min(x,end),bottom,Math.Abs(end-x)+2,2,Line);
            }
            void Card(float x,float y,float width,string title,string hint,string glyph,Color color,Action action)
            {
                var cell=ui.Hit(board,title,x,y,width,91,action,Cell,hint).transform;
                ui.Icon(cell,glyph,31,45,24,color);
                ui.CaptionAt(cell,title,60,30,width-82,18,null,700);
                ui.CaptionAt(cell,hint,60,61,width-82,16,color);
            }
            var part=PartSpec.Get(focus.Source.First.kind);
            if(focus.Parent==null)
            {
                Wire(404,164,404,252);
                Card(131,92,544,part.Name,part.Code+"    ·    "+focus.Subject,
                    OaSymbols.Part(part.Kind),Lavender,()=>FindTechnology(part.Kind));
            }
            else
            {
                void Input(Discovery d,float x,float width)
                {
                    Wire(x+width/2,170,404,216);
                    Card(x,92,width,d.Title,StatusOf(d),"BookOpen",Hue(d),()=>Select(d));
                }
                Input(focus.Parent,focus.Other==null?131:28,focus.Other==null?544:365);
                if(focus.Other!=null)Input(focus.Other,415,365);
                Wire(404,216,404,252);
            }
            var choices=new List<(string name,string hint,string icon,Color ink,Action select)>();
            foreach(var k in PartUpgrade.All)
            {
                if(!k.Accepts(focus.Kind))continue;
                string status=Career.Qualified(k.Id)?"Внедрено":k.Basis(graph)!=null?"На стенд":"После проверки";
                choices.Add((k.Fitted.Code+"   ·   "+k.Name,status,DevelopmentIcon(k.Id),OaTheme.Focus,()=>ProjectsFor(k.Id)));
            }
            foreach(var plan in tree.Nodes)
                if(plan.Routes.Any(r=>r.Source==focus))
                    choices.Add((plan.Title,plan.Codes,plan.Icon,plan.Known?Success:Lavender,()=>FocusTree(plan)));
            foreach(var next in list)
                if(next.Parent==focus || next.Other==focus)
                    choices.Add((next.Title,StatusOf(next),"FlaskConical",Hue(next),()=>Select(next)));
            if(focus.Grants!=0)
                choices.Add(("Связь",StatusOf(focus),"Radio",Hue(focus),()=>ShowAgency(AgencyPage.Technology)));

            Wire(404,350,404,421);
            var active=ui.Hit(board,"Текущее исследование",107,251,596,120,
                ()=>SeeFinding(focus),Active,focus.Progress).transform;
            ui.Icon(active,"FlaskConical",48,60,36,Accent);
            ui.CaptionAt(active,focus.Title,88,41,476,24,Accent,700);
            ui.CaptionAt(active,IndexBook.Code(focus)+"   ·   "+StatusOf(focus),88,81,470,18);
            ui.Icon(board,"ArrowDown",405,401,21,Lavender);
            if(choices.Count==0)
            {
                Card(131,456,544,"Дальше в архив",focus.Resolved?"Сравнить выводы":"Проверить условия",
                    "BookOpen",Hue(focus),()=>SeeFinding(focus));
                Wire(404,420,404,456);
            }
            else
            {
                int count=Math.Min(choices.Count,6);
                int cols=count==1?1:2;
                for(int i=0;i<count;i++)
                {
                    float x=cols==1?131:i%2==0?28:415,width=cols==1?544:365;
                    float y=444+103*(i/cols);
                    float cx=x+width/2;
                    Wire(cx,421,404,421);
                    ui.Image(board,null,cx,421,2,y-421,Line);
                }
                for(int i=0;i<count;i++)
                {
                    var item=choices[i];
                    Card(cols==1?131:i%2==0?28:415,444+103*(i/cols),cols==1?544:365,
                        item.name,item.hint,item.icon,item.ink,item.select);
                }
            }

            AgencyHeading(card,"FlaskConical",IndexBook.Code(focus),23,44,405,Lavender);
            ui.CaptionAt(card,focus.Title,23,99,405,24,null,700);
            Paragraph(card,focus.Question,23,145,410,115,19);
            ui.Rule(card,24,269,410);
            ui.CaptionAt(card,StatusOf(focus),24,313,405,18,Hue(focus),700);
            Paragraph(card,focus.Resolved?focus.Conclusion:focus.Conditions,24,347,405,178,19);
            Paragraph(card,focus.TestedRange??focus.Progress,24,558,405,95,17);
            ui.Button(card,focus.Resolved?"Посмотреть вывод":"К проверке",24,691,409,55,
                ()=>SeeFinding(focus),true,"BookOpen");
        }
    }
}

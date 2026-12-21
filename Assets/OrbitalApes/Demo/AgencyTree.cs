using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        int selectedPlan;
        bool ideas;
        string selectedIdea;
        readonly TechnologyViewport.Position treePan=new();

        void ResetTree()
        {
            ideas=false;selectedPlan=0;selectedIdea=null;
            treePan.Scale=1;treePan.Shift=default;
        }

        bool KnownPart(K kind)=>Career==null || Career.Technology.Known(kind);

        void FindTechnology(K kind)=>FocusTree(Career.Technology.Project(kind));

        void FocusTree(Development target)
        {
            ResetTree();selectedPlan=target.Index;
            ShowAgency(AgencyPage.Tree);
        }

        void DrawTree()
        {
            var tree=Career.Technology;
            const int w=1696,h=920;
            var shell=ui.Panel(page,(W-w)*.5f,(H-h)*.5f,w,h);
            shell.name="Дерево технологий";
            ui.Wordmark(shell,31,49);
            ui.Icon(shell,"ChevronRight",231,49,18,Secondary);
            ui.CaptionAt(shell,"Технологии",259,50,235,26,null,700);
            ui.Button(shell,"Детали    "+tree.Available+" / "+PartSpec.All.Count,513,23,200,52,
                ()=>{ideas=false;uiDirty=true;},false,"Network",!ideas).name="Дерево деталей";
            ui.Button(shell,"Исследования    "+Research.Graph.Programs.Count,728,23,237,52,
                ()=>{ideas=true;uiDirty=true;},false,"FlaskConical",ideas).name="Ветви исследований";
            ui.Button(shell,"Стенды",980,23,149,52,()=>ShowAgency(AgencyPage.Technology),false,"Wrench");
            ui.Button(shell,"К программе",1321,23,246,52,()=>ShowAgency(AgencyPage.Overview),false,"LayoutGrid");
            ui.Tool(shell,"X",1645,49,Back,"Закрыть дерево и вернуться   ·   Esc");
            ui.Rule(shell,30,94,w-60);
            var card=ui.Panel(shell,1208,118,458,771,Strip);
            if(ideas){DrawInquiries(shell,card,tree);return;}

            var active=tree.Nodes[selectedPlan];
            var head=ui.Hit(shell,"Первый пуск",30,113,284,54,()=>FocusTree(tree.Nodes[0]),
                selectedPlan==0?Active:Strip,"Посмотреть стартовый набор").transform;
            ui.Icon(head,"Rocket",28,27,22,selectedPlan==0?Accent:Success);
            ui.CaptionAt(head,"Первый пуск",52,27,175,18,null,700);
            ui.Icon(head,"CircleCheck",253,27,19,Success);
            void Keymark(string icon,string title,int x,Color ink)
            {
                ui.Icon(shell,icon,x,141,18,ink);
                ui.CaptionAt(shell,title,x+19,141,178,16,Secondary);
            }
            Keymark("CircleCheck","Открыто",380,Success);
            Keymark("CircleDot","Можно исследовать",542,OaTheme.Focus);
            Keymark("Lock","Позже",788,Secondary);

            const int width=1152,height=646;
            var clip=ui.Panel(shell,30,183,width,height,Strip);
            clip.name="Область дерева";
            clip.gameObject.AddComponent<RectMask2D>();
            var sheet=OaControls.Node(clip,"Карта разработок",0,0,width,height);
            var atlas=clip.gameObject.AddComponent<TechnologyViewport>();
            atlas.Bind(sheet,treePan);
            ui.Tool(shell,"Уменьшить дерево",1027,141,()=>atlas.Zoom(.8f),"Уменьшить","Minus");
            ui.Tool(shell,"Вписать дерево",1086,141,atlas.ResetView,"Показать все ветви","Expand");
            ui.Tool(shell,"Увеличить дерево",1145,141,()=>atlas.Zoom(1.25f),"Приблизить","Plus");

            ui.Image(sheet,null,20,0,2,584,Line);
            // Draw only the selected project's second path, in the gutters
            // between cards. Other branches stay easy to follow at a glance.
            var link=active.Alternative;
            if(link!=null)
            {
                float a=34+221*link.Depth,b=34+221*(active.Depth-1);
                float from=63+104*link.Branch,to=63+104*active.Branch;
                Color wire=link.Known?Success:Lavender;
                ui.Image(sheet,null,a-14,from,16,2,wire);
                ui.Image(sheet,null,a,from,2,to-51-from,wire);
                ui.Image(sheet,null,Math.Min(a,b),to-52,Math.Abs(a-b)+2,2,wire);
                ui.Image(sheet,null,b,to-52,2,54,wire);
                ui.Image(sheet,null,b,to,14,2,wire);
            }
            foreach(var n in tree.Nodes)
            {
                if(n.Parent==null)continue;
                bool pick=n.Index==selectedPlan;
                bool history=active.Branch==n.Branch && active.Depth>=n.Depth && (n!=active || link==null);
                float x=47+221*(n.Depth-1),y=24+104*n.Branch;
                Color ink=n.Known?Success:n.Accessible?OaTheme.Focus:Secondary;
                bool hasSignal=n.Routes.Any(r=>r.Source!=null);
                ui.Image(sheet,null,x-26,y+38,26,2,n==active && link!=null?Lavender:history?Accent:n.Accessible?ink:Line);
                var tile=ui.Hit(sheet,n.Title,x,y,195,78,()=>{
                    selectedPlan=n.Index;uiDirty=true;
                },pick?Active:n.Accessible?Cell:Strip,TechnologyTree.Branches[n.Branch]+"   ·   "+n.Codes).transform;
                ui.Icon(tile,n.Icon,24,24,20,pick?Accent:n==link?Lavender:ink);
                ui.CaptionAt(tile,n.Title,42,24,144,16,pick?Accent:n.Accessible?OaTheme.Text:Secondary,700);
                ui.Icon(tile,n.Known?"CircleCheck":n.Accessible?"CircleDot":"Lock",24,54,16,ink);
                ui.CaptionAt(tile,n.Codes,42,54,hasSignal?116:142,15,n.Known?Success:Secondary,500);
                if(hasSignal)ui.Icon(tile,"FlaskConical",172,54,16,Lavender);
            }
            ui.Icon(shell,"Mouse",49,863,20,Secondary);
            ui.CaptionAt(shell,"Колесо   ·   масштаб        /        Тяни карту для обзора",72,863,586,17,Secondary);
            if(Career.InheritedCatalogue)
                ui.CaptionAt(shell,"Сохранён прежний каталог",757,863,415,17,Success,600,TextAnchor.MiddleRight);
            else
            {
                ui.Icon(shell,"FlaskConical",846,863,19,Lavender);
                ui.CaptionAt(shell,"Есть связанное исследование",872,863,312,17,Secondary);
            }
            DevelopmentDetails(card,tree,active);
        }

        void OpenStock(K kind)
        {
            if(!AtCenter || !KnownPart(kind))return;
            PlayWorld();
            if(!InBay){SelectFacility(0);EnterFacility();CompleteTransition();}
            if(!InBay)return;
            CancelDrag();
            ShowKitShelf(PartSpec.Get(kind));
            notice="Деталь найдена   ·   возьми её в каталоге";
        }

        void DevelopmentDetails(RectTransform card,TechnologyTree tree,Development n)
        {
            bool initial=n.Parent==null;
            bool plant=n.Known && n.Parts.Any(k=>!Career.EquipmentAvailable(k));
            var step=tree.Step(n);
            AgencyHeading(card,n.Icon,initial?"Стартовый комплект":TechnologyTree.Branches[n.Branch],
                24,39,410,OaTheme.Focus);
            ui.CaptionAt(card,n.Title,24,86,406,28,null,700);
            string state=plant?"Открыто   ·   нужна точная сборка":n.Inherited?"Доступно из прежней версии":
                n.Known?"Открыто для сборки":n.Accessible?"Следующая разработка":n.Alternative==null?"Сначала   ·   "+step.Title:"Подойдёт одна из двух ветвей";
            ui.CaptionAt(card,state,24,125,404,17,plant?Warning:n.Known?Success:n.Accessible?OaTheme.Focus:Secondary);
            int y=163;
            // Keep comparisons readable at 110 % UI scale, including the four-part root.
            foreach(var kind in n.Parts)
            {
                var part=PartSpec.Get(kind);
                var slot=ui.Hit(card,"Деталь "+part.Code,22,y,414,49,n.Known && AtCenter?()=>OpenStock(kind):null,
                    Cell,n.Known?"Найти в цехе":part.Name).transform;
                ui.Icon(slot,OaSymbols.Part(kind),24,24,20,Lavender);
                ui.CaptionAt(slot,part.Code,45,24,45,16,n.Known?OaTheme.Focus:Secondary,700);
                ui.CaptionAt(slot,part.Name,91,24,208,16,null,600);
                ui.CaptionAt(slot,Coins(LaunchQuote.BasePrice(part)),300,24,99,15,Secondary,500,TextAnchor.MiddleRight);
                y+=54;
            }
            ui.Rule(card,24,y+12,410);
            if(initial)
            {
                AgencyHeading(card,"Waypoints","Первая сборка",24,429,405);
                Paragraph(card,"Поставь C1. Сверху закрепи парашют P1, снизу бак T4 и двигатель E9. Образец «Прыжок» лежит в папке чертежей.",24,458,405,115,19);
                Paragraph(card,"Поднимись на 100 м или изучи полевую пробу. Дальше можно развивать несколько направлений сразу.",24,578,405,102,18);
            }
            else
            {
                ui.CaptionAt(card,n.Inherited?"Условия новой карьеры":n.Accessible?"Хватит одного результата":"После основы нужен один результат",24,y+42,409,18,null,700);
                y+=71;
                foreach(var route in n.Routes)
                {
                    var q=route.Source;
                    var row=OaControls.Node(card,"Условие",23,y,412,70);
                    ui.Icon(row,route.Met?"CircleCheck":q!=null?"FlaskConical":"CircleDashed",
                        18,34,21,route.Met?Success:q!=null?OaTheme.Focus:Secondary);
                    Paragraph(row,route.Task,41,7,q==null?359:328,59,17);
                    if(q!=null)
                    {
                        ui.Icon(row,"ChevronRight",390,34,17,OaTheme.Focus);
                        ui.Hit(row,"К теме "+q.Title,0,0,412,68,()=>SeeFinding(q),null,q.Progress);
                    }
                    y+=75;
                }
                if(!n.Accessible)
                {
                    if(n.Alternative==null)
                        ui.CaptionAt(card,"Результаты засчитываются в любом порядке.",24,649,410,16,Secondary);
                    else
                        ui.Button(card,"Или   ·   "+n.Alternative.Title,24,611,409,55,
                            ()=>FocusTree(n.Alternative),false,"Waypoints");
                }
                else if(plant)
                    ui.CaptionAt(card,"Потребуется производство в «Венце».",24,649,416,17,Warning);
                else if(n.Alternative!=null)
                {
                    var path=n.Alternative.Known?n.Alternative:n.Parent;
                    ui.Button(card,"Связано   ·   "+path.Title,24,611,409,55,
                        ()=>FocusTree(path),false,"Waypoints");
                }
            }
            if(!n.Accessible)
                ui.Button(card,"Сначала   ·   "+(n.Alternative==null?step.Title:n.Parent.Title),24,692,409,55,()=>FocusTree(n.Alternative==null?step:n.Parent),true,"ArrowLeft");
            else if(plant)
                ui.Button(card,"Точная сборка",24,692,409,55,()=>InspectWorks(GroundService.Production),true,"Warehouse");
            else if(initial && AtCenter)
                ui.Button(card,"В сборочный цех",24,692,409,55,()=>{
                    PlayWorld();if(!InBay)VisitBuilding(0);
                },true,"Warehouse");
            else if(n.Known && AtCenter)
                ui.Button(card,"Найти в цехе",24,692,409,55,()=>OpenStock(n.Parts[0]),true,"Warehouse");
            else ui.Button(card,"Мои исследования",24,692,409,55,()=>{ideas=true;uiDirty=true;},false,"Microscope");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;
using Phase=OrbitalApes.Celestial.DiscoveryIndex.Phase;
using Filter=OrbitalApes.Celestial.DiscoveryIndex.Filter;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum StudioTab { Lab, Board, Plan, Journal, Worlds }
        enum StudioPopup { None, Search, Filters, Help }
        StudioTab studioTab;
        bool starterIdeas;
        StudioPopup studioPopup;
        DiscoveryIndex discoveryIndex;
        Filter selectionFilter;
        int studioPage,studioZoom=1,studioSize=1,worldPage;
        string studioId;
        static readonly string[] FieldIcons={"Layers","Mountain","Telescope","FlaskConical","Dna","Atom","Globe2","Wrench","Binary"};
        static readonly string[] PhaseNames={"Все состояния","Сбор данных","К проверке","Подтверждено","Опровергнуто"};

        DiscoveryIndex IndexBook
        {
            get
            {
                var graph=Research.Graph;
                if(discoveryIndex==null || !discoveryIndex.Current(graph))discoveryIndex=new DiscoveryIndex(graph);
                return discoveryIndex;
            }
        }

        static string Illustration(Discovery d)=>d.Kind switch
        {
            Q.Sample or Q.Transect=>d.Source.First.mode==SiteMode.Water?"lake":"ore",
            Q.Sunlight=>"sky",
            Q.Gravity or Q.Disk or Q.Diameter=>"probe",
            Q.MaxLoads or Q.ThermalLag=>"sensor",
            Q.Field or Q.Polarity=>"aurora",
            Q.Telemetry or Q.Economy or Q.Gas=>"lab",
            _=>"air"
        };

        static void PrintArt(Transform p,string art,float x,float y,float w,float h,float radius=18)
        {
            var pic=OaControls.Node(p,art,x,y,w,h).gameObject.AddComponent<DiscoveryPrint>();
            pic.texture=Resources.Load<Texture2D>("DiscoveryArt/"+art);
            pic.Radius=radius;
            pic.raycastTarget=false;
        }

        void OpenStudio()
        {
            OpenScience(true);
            if(!scienceOpen)return;
            selectionFilter=default;
            studioId=Research.Graph.Active?.Id??studioId;
            Studio(StudioTab.Lab);
        }

        void Studio(StudioTab tab,Discovery d=null)
        {
            studioTab=tab;
            starterIdeas=false;
            studioPopup=StudioPopup.None;
            if(d!=null)studioId=d.Id;
            studioPage=-1;
            worldPage=0;
            ChangeSciencePage(LabPage.Studio);
        }

        void StudioItem(Discovery d,StudioTab mode=StudioTab.Lab)
        {
            if(selectionFilter.Active && !IndexBook.Select(selectionFilter).Contains(d))selectionFilter=default;
            Studio(mode,d);
        }

        void ShowPopup(StudioPopup mode)
        {
            studioPopup=mode;
            uiDirty=true;
        }

        void StudioInput(Keyboard keys)
        {
            if(studioPopup!=StudioPopup.None)
            {
                if(keys.escapeKey.wasPressedThisFrame)ShowPopup(StudioPopup.None);
                return;
            }
            if(keys.escapeKey.wasPressedThisFrame)
            {
                if(starterIdeas){starterIdeas=false;uiDirty=true;}
                else if(studioTab==StudioTab.Lab)CloseScience();
                else Studio(StudioTab.Lab);
            }
            else if(keys.nKey.wasPressedThisFrame)CloseScience();
            else if(keys.slashKey.wasPressedThisFrame || keys.ctrlKey.isPressed && keys.fKey.wasPressedThisFrame)
                ShowPopup(StudioPopup.Search);
        }

        void SkyBackdrop()
        {
            PrintArt(page,"sky",0,0,W,H,0);
            ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.32f)).raycastTarget=true;
        }

        static RectTransform FitBoard(Transform parent,float w,float h)
        {
            float scale=Mathf.Min(w/1920,h/1080);
            var area=OaControls.Node(parent,"Лаборатория Венца",(w-1920*scale)/2,(h-1080*scale)/2,1920,1080);
            area.localScale=new Vector3(scale,scale,1);
            return area;
        }

        void DrawStudio()
        {
            SkyBackdrop();
            var root=FitBoard(page,W,H);
            var book=IndexBook;
            bool journal=studioTab==StudioTab.Journal;
            var rows=book.Select(selectionFilter,journal);
            var d=rows.FirstOrDefault(e=>e.Id==studioId)??rows.FirstOrDefault();
            if(d!=null)studioId=d.Id;
            var graph=Research.Graph;
            onTelemetry+=()=>{if(!book.Current(graph))uiDirty=true;};
            int oldBoost=ui.TextBoost;
            ui.TextBoost+=studioSize==2?3:studioSize==0?-1:0;
            StudioHeader(root,d,rows);
            if(rows.Count>0 || selectionFilter.Active || journal)StudioFooter(root,d,rows);
            else IncomingReading(root);
            if(studioTab==StudioTab.Lab && !FocusInterface && rows.Count>0)DisciplineRail(root);
            if(rows.Count==0)StudioEmpty(root,journal);
            else switch(studioTab)
            {
                case StudioTab.Lab: DiscoveryScene(root,d);break;
                case StudioTab.Worlds: WorldClusters(root,rows);break;
                case StudioTab.Plan: StudyPlan(root,d);break;
                default: StudioList(root,rows,d,journal);break;
            }
            if(studioPopup!=StudioPopup.None)
            {
                root.gameObject.AddComponent<CanvasGroup>().interactable=false;
                StudioDialog();
            }
            ui.TextBoost=oldBoost;
        }

        void StudioHeader(Transform root,Discovery d,List<Discovery> rows)
        {
            var home=ui.Panel(root,32,28,318,64,TileArt);
            ui.Icon(home,"ArrowLeft",32,32,22);
            ui.CaptionAt(home,"Венец",66,32,89,21,null,700);
            ui.Image(home,null,163,16,1,32,Line);
            ui.CaptionAt(home,$"Наука    {Research.Points:N0}",179,32,123,17,Secondary,600,Middle);
            ui.Hit(home,"ArrowLeft",6,6,306,52,CloseScience,null,InRoom?"Вернуться в научный центр":"Вернуться в Венец");
            var bar=ui.Panel(root,483,28,954,64,TileArt);
            GroundScienceLinks(bar,12,8);
            if(Research.Error!=null)ui.CaptionAt(root,Research.Error,550,113,823,16,Warning,600,Middle);
            if(rows.Count==0 && !selectionFilter.Active && studioTab!=StudioTab.Journal)return;
            var tools=ui.Panel(root,1718,28,170,64,TileArt);
            ui.Tool(tools,"Search",33,32,()=>ShowPopup(StudioPopup.Search),"Поиск внутри выборки    /");
            ui.Tool(tools,"SlidersHorizontal",85,32,()=>ShowPopup(StudioPopup.Filters),"Мир, дисциплина и состояние");
            if(selectionFilter.Active)ui.Image(tools,null,72,53,26,2,Success);
            ui.Tool(tools,"Menu",137,32,()=>ShowPopup(StudioPopup.Help),"Как вести исследование","CircleHelp");
            var modes=ui.Panel(root,1154,140,461,64,TileArt);
            ScienceLink(modes,"Доска","LayoutGrid",9,8,134,()=>Studio(StudioTab.Board),studioTab==StudioTab.Board);
            ScienceLink(modes,"План","ClipboardCheck",149,8,126,()=>Studio(StudioTab.Plan),studioTab==StudioTab.Plan);
            ScienceLink(modes,"Журнал",OaSymbols.Archive,281,8,171,()=>Studio(StudioTab.Journal),studioTab==StudioTab.Journal);
            string title=studioTab switch
            {
                StudioTab.Lab=>"Карта открытий",StudioTab.Board=>"Доска наблюдений",
                StudioTab.Plan=>"План исследования",StudioTab.Worlds=>"Миры программы",_=>"Научный журнал"
            };
            ui.CaptionAt(root,title,43,149,1060,33,null,700);
            string sub=d==null?"Научный центр Венца":studioTab==StudioTab.Worlds?"Выбери мир, чтобы увидеть его находки":
                d.Subject+"    /    "+PartSpec.Get(d.Source.First.kind).Name+"    /    "+StatusOf(d);
            ui.CaptionAt(root,sub,44,197,1076,19,d!=null?Hue(d):Secondary,600);
            if(studioTab==StudioTab.Lab && rows.Count>1)
            {
                int i=rows.IndexOf(d);
                void Next(int delta)=>Studio(StudioTab.Lab,rows[(i+delta+rows.Count)%rows.Count]);
                ui.Tool(root,"ChevronLeft",1670,193,()=>Next(-1),"Предыдущее исследование");
                ui.CaptionAt(root,$"{i+1}   /   {rows.Count}",1703,193,124,18,null,700,Middle);
                ui.Tool(root,"ChevronRight",1859,193,()=>Next(1),"Следующее исследование");
            }
        }

        void StudioFooter(Transform root,Discovery d,List<Discovery> rows)
        {
            var size=ui.Panel(root,32,990,FocusInterface?208:348,62,TileArt);
            void Size(string name,int i,int x,int w)
            {
                var cell=ui.Hit(size,name,x,8,w,46,()=>{studioSize=i;uiDirty=true;},studioSize==i?Active:null,
                    "Размер подписей и карточек").transform;
                ui.CaptionAt(cell,name,5,23,w-10,17,null,700,Middle);
            }
            if(FocusInterface)
            {
                ui.CaptionAt(size,"Текст",17,31,76,17,Secondary);
                ui.Button(size,"A−",88,10,52,42,studioSize>0?()=>{studioSize--;uiDirty=true;}:null);
                ui.Button(size,"A+",145,10,52,42,studioSize<2?()=>{studioSize++;uiDirty=true;}:null);
            }
            else {Size("Малая",0,8,90);Size("Обычная",1,101,128);Size("Большая",2,232,108);}
            if(selectionFilter.Active)ui.Button(root,"Сбросить фильтры",396,994,238,54,
                ()=>{selectionFilter=default;Studio(studioTab);},false,"X");
            if(d!=null && (studioTab==StudioTab.Lab || studioTab==StudioTab.Worlds))
            {
                var active=Research.Graph.Active;
                var desk=ui.Panel(root,670,990,active==null?562:624,62,TileArt);
                void Zoom(int n){studioZoom=Mathf.Clamp(studioZoom+n,0,2);uiDirty=true;}
                ui.Tool(desk,"Minus",36,31,()=>Zoom(-1),"Уменьшить карту");
                ui.CaptionAt(desk,(90+10*studioZoom)+"%",72,31,84,18,null,700,Middle);
                ui.Hit(desk,"LocateFixed",65,8,98,46,()=>{studioZoom=1;Studio(StudioTab.Lab,d);},null,"Вернуться к находке и масштабу 100%");
                ui.Tool(desk,"Plus",191,31,()=>Zoom(1),"Увеличить карту");
                ui.Image(desk,null,222,16,1,30,Line);
                ScienceLink(desk,"Миры","Globe2",239,7,142,()=>Studio(StudioTab.Worlds),studioTab==StudioTab.Worlds);
                ScienceLink(desk,"Связи","Network",392,7,141,()=>InspectProgram(d));
                if(active!=null)ui.Tool(desk,"Crosshair",585,31,()=>StudioItem(active,StudioTab.Plan),"Текущий план сборочного цеха","ClipboardCheck");
            }
            if(!IncomingReading(root))
                ui.CaptionAt(root,$"Замеров    {Research.Items.Count:N0}        Исследований    {rows.Count:N0}",1350,1021,530,18,Secondary,600,TextAnchor.MiddleRight);
        }

        bool IncomingReading(Transform root)
        {
            // Merely opening a report never spends energy or awards study credit.
            var pending=Research.Items.LastOrDefault(f=>!f.Studied);
            if(pending==null)return false;
            var r=pending.Data;
            var spec=PartSpec.Get(r.kind);
            var arrival=ui.Panel(root,1310,990,578,62,TileArt);
            ui.CaptionAt(arrival,"Ждёт анализа    ·    "+spec.Name,20,31,331,17,OaTheme.Focus,600);
            ui.Button(arrival,"Открыть "+spec.Code,361,8,206,46,()=>ChangeSciencePage(LabPage.Archive,r),false,OaSymbols.Part(r.kind));
            return true;
        }
    }
}

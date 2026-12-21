using System;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const string BarArt=Strip;
        const string CardArt=Sheet;
        const string TileArt=Strip;
        string MissionStatus=>LaunchLab?FlightVessel(ContactFlight)+"   ·   "+FlightPhase(ContactFlight):
            "Нет активных полётов";

        void BuildPort()
        {
            if(InRoom)BuildRoom();
            else
            {
                BuildPins();
                PortHeader();
                PortActions();
                if(buildingList)FacilityList();
                else if(portCameraOpen)PortViews();
            }
            var notice=ui.Panel(page,W/2-196,104,392,49,TileArt);
            notice.GetComponent<UnityEngine.UI.Image>().raycastTarget=false;
            var toast=ui.CaptionAt(notice,"",10,24,372,18,Success,700,TextAnchor.MiddleCenter);
            onTelemetry+=()=>{
                bool inBay=PortState.mode==Place.Assembly && inspection==null && !FairingDeskOpen;
                bool shown=!inBay && Time.unscaledTime<saveUntil;
                if(shown)toast.text=saveMessage;
                if(shown!=notice.gameObject.activeSelf)notice.gameObject.SetActive(shown);
            };
            var shade=ui.Image(page,null,0,0,W,H,Color.clear);
            onInstrument+=()=>{
                float a=transition<=0?0:Mathf.Clamp01(1-transition/.18f);
                shade.color=new Color(.025f,.03f,.05f,a);shade.raycastTarget=transition>0;
            };
        }

        void ToggleBuildings()
        {
            bool open=!buildingList;
            ClosePortTools();
            buildingList=open;uiDirty=true;
        }

        void PortHeader()
        {
            ui.Breadcrumb(page,"Космодром «Венец»","House",ToggleBuildings,"Здания и площадки    ·    Tab",489,"Здания");
            if(Career!=null)
            {
                var funds=ui.Button(page,Coins(Career.Balance),497,0,180,46,OpenBudget,false,"Gem",false,"Бюджет программы");
                funds.name="Бюджет";
                var officeButton=ui.Hit(page,"Отряд Венца",685,0,47,46,CrewDesk,Strip,
                    Career.Assigned.Name+"   ·   Экипаж, найм и обучение");
                Portrait(officeButton.transform,Career.Assigned,6,5,36);
                ui.Button(page,$"Детали    {Career.Technology.Available} / {PartSpec.All.Count}",W-716,0,189,46,
                    ()=>ShowAgency(AgencyPage.Tree),false,"Network",false,"Технологии программы").name="Мои разработки";
                var current=funds.GetComponentInChildren<UnityEngine.UI.Text>();
                long balance=Career.Balance;
                onTelemetry+=()=>{
                    if(Career!=null && balance!=Career.Balance)current.text=Coins(balance=Career.Balance);
                };
            }

            var time=ui.Panel(page,W/2-133,-5,266,52,Strip);
            var sun=ui.Icon(time,"Sun",24,28,21,Warning);
            var localTime=ui.CaptionAt(time,"",47,28,104,19,null,700);
            var rate=ui.CaptionAt(time,"",148,28,72,16,Secondary,600,TextAnchor.MiddleCenter);
            var flow=ui.Icon(time,"Pause",240,28,19,Secondary);
            ui.Hit(time,"Время",1,5,264,46,()=>Clock.SetRate(Clock.Paused?1:0),null,"Местное время    ·    Пауза и ход времени");
            onTelemetry+=()=>{
                var local=calendar.At(PortSite,Snapshot.Instant);
                localTime.text=SunClock(local).ToString(@"hh\:mm\:ss");
                sun.color=local.Sun.Above?Warning:Secondary;
                rate.text=Clock.Paused?"Пауза":Clock.Rate+"×";
                flow.sprite=ui.Kit.Art("Icons/Common/"+(Clock.Paused?"Play-Bold":"Pause"));
            };

            var tools=ui.Panel(page,W-517,-5,301,52,Strip);
            ui.Tool(tools,"Камера",26,28,()=>{
                bool open=!portCameraOpen;
                ClosePortTools();portCameraOpen=open;uiDirty=true;
            },"Камера и ракурсы","Camera");
            ui.Tool(tools,"LocateFixed",75,28,Overview,"Весь космодром    ·    F");
            ui.Tool(tools,PortState.tags?"Скрыть метки":"Показать метки",124,28,
                ()=>{PortState.tags=!PortState.tags;uiDirty=true;},
                PortState.tags?"Скрыть метки    ·    H":"Показать метки    ·    H",PortState.tags?"EyeOff":"Eye");
            ui.Tool(tools,"Layers",173,28,ToggleDetail,FocusInterface?"Все подписи":"Только главное");
            ui.Image(tools,null,201,15,1,25,Line);
            ui.Tool(tools,"Save",228,28,SaveCenter,"Сохранить сеанс");
            ui.Tool(tools,"Menu",276,28,MainMenu,"Меню");

            var science=ui.Panel(page,W-206,-5,212,55,Strip);
            ui.Icon(science,"FlaskConical",32,30,25,OaTheme.Focus);
            ui.CaptionAt(science,"НАУКА",56,30,72,15,null,700);
            var points=ui.CaptionAt(science,"…",122,30,67,22,null,700,TextAnchor.MiddleRight);
            ui.Hit(science,"Очки науки",1,6,204,47,()=>OpenScience(true),null,"Научный архив и полученные данные");
            // PrepareArchive streams large journals. Do not finish it synchronously just to draw the balance.
            onTelemetry+=()=>{if(research!=null)points.text=research.Points.ToString();};
        }

        // Keep the live vehicle reachable even with a building selected.
        void ReturnToFlight(float top)
        {
            var vessel=ui.Panel(page,W-404,top,372,77,TileArt);
            ui.Icon(vessel,"Rocket",34,38,27,Success);
            ui.CaptionAt(vessel,"К аппарату",64,25,245,19,null,700);
            var what=ui.CaptionAt(vessel,MissionStatus,64,51,271,16,Secondary);
            ui.Icon(vessel,"ChevronRight",341,39,19);
            ui.Hit(vessel,"К аппарату",0,0,372,77,PortLaunch,null,"Вернуться в полёт");
            onTelemetry+=()=>what.text=MissionStatus;
        }

        void PortActions()
        {
            int id=PortState.selected;
            bool busy=LaunchLab;
            bool selected=id>=0 && !buildingList && !portCameraOpen;
            var dock=ui.Panel(page,W*.5f-153,H-79,306,59,Strip);
            ui.Tool(dock,"Объекты",30,29,ToggleBuildings,"Здания и площадки    ·    Tab","LayoutGrid");
            void Shortcut(string key,int x,int site,string title,Action enter=null)
            {
                var place=Venets.Sites[site];
                bool allowed=CanEnterPort(site);
                Color tint=!allowed?Disabled:id==site?Accent:OaTheme.Text;
                ui.Icon(dock,place.Icon,x,29,23,tint);
                ui.Hit(dock,key,x-24,6,48,46,allowed?enter??(()=>VisitBuilding(site)):null,null,allowed?title:"В резерве");
            }
            Shortcut("ЦУП",79,1,"Центр управления");
            Shortcut("Цех",128,0,"Цех вертикальной сборки");
            Shortcut("Старт",177,5,"Пусковое управление    ·    Стартовая А");
            ui.Tool(dock,"Карта",226,29,PortMap,"Карта системы    ·    M","Map");
            Shortcut("Наука",275,2,"Открыть лабораторию",OpenStudio);

            // One live alternative at left. The launch action never replaces an active flight.
            var card=ui.Panel(page,22,H-174,437,151,Sheet);
            void Context(string glyph,string category,string title,string hint,Color tone)
            {
                ui.Icon(card,glyph,37,32,21,tone);
                ui.CaptionAt(card,category,59,32,304,15,tone,700);
                ui.CaptionAt(card,title,25,76,377,24,null,700);
                ui.CaptionAt(card,hint,25,114,381,17,Secondary);
            }
            void PrimaryAction(string name,string icon,Action run,string tip)
            {
                var b=ui.Button(page,name.ToUpperInvariant(),W-317,H-99,295,75,run,run!=null,icon,false,tip);
                b.name=name;
            }
            if(selected)
            {
                var site=Venets.Sites[id];
                bool usable=CanEnterPort(id);
                Context(site.Icon,usable?"ВЫБРАНО":"В РЕЗЕРВЕ",site.Name,
                    usable?site.Action:"Площадка в резерве",usable?PortTint(id):Secondary);
                ui.Tool(card,"X",403,33,Overview,"Вернуться к общему виду");
                PrimaryAction(usable?"Войти":"Закрыто","ChevronRight",usable?EnterFacility:null,site.Action);
                if(Career!=null && usable)
                    ui.Button(page,"Развитие",W-317,H-165,295,54,()=>
                    {
                        foreach(var project in PortProject.All)if(project.Site==id)
                        {InspectWorks(project.Service);return;}
                    },false,"Wrench",false,"Возможности выбранного здания");
                if(busy)ReturnToFlight(67);
                return;
            }

            if(busy)
            {
                Context("Rocket","ПОЛЁТ",FlightVessel(ContactFlight),FlightPhase(ContactFlight),Success);
                ui.Hit(card,"Вернуться в полёт",5,5,425,140,PortLaunch,null,"К аппарату");
                if(Career?.Flights>0)
                    ui.Button(page,"Журнал полётов",W-317,H-165,295,54,FlightHistory,false,"FileChartLine");
                PrimaryAction("К аппарату","Rocket",PortLaunch,"Продолжить полёт");
                return;
            }
            bool project=Workbench!=null && Drawing.parts.Count>0;
            if(project && CanEnterPort(0))
            {
                string stats=Drawing.parts.Count+" дет.   ·   "+(BuildPlan==null?"Сборка в процессе":
                    "Ступени   "+BuildPlan.Stages.Count+"   /   Δv   "+BuildPlan.DeltaV.ToString("F0")+" м/с");
                Context("Warehouse","В РАБОТЕ",draftName,stats,Accent);
                ui.Hit(card,"Продолжить сборку",5,5,425,140,()=>VisitBuilding(0),null,"Вернуться к чертежу");
            }
            else if(Career!=null)
            {
                Context("Network","ТЕХНОЛОГИИ","Детали    "+Career.Technology.Available+" / "+PartSpec.All.Count,
                    Career.InheritedCatalogue?"Каталог сохранён из прошлой версии":"Посмотреть пути разработки",OaTheme.Focus);
                ui.Hit(card,"Дерево технологий",5,5,425,140,()=>ShowAgency(AgencyPage.Tree),null,"Разработки и опытные образцы");
            }
            else if(CanEnterPort(5))
            {
                Context("LaunchPad","ГОТОВЫЙ АППАРАТ","К старту без сборки","OA-R1    /    Стартовая А",Accent);
                ui.Hit(card,"К подготовке",5,5,425,140,()=>VisitBuilding(5),null,"Открыть подготовку OA-R1");
            }
            else
            {
                Context("LayoutGrid","ПЛОЩАДКИ","Здания космодрома","Посмотреть доступные объекты",OaTheme.Focus);
                ui.Hit(card,"Все площадки",5,5,425,140,ToggleBuildings,null,"Показать список");
            }
            ui.Icon(card,"ChevronRight",403,77,18,Secondary);
            PrimaryAction("Собрать аппарат","Warehouse",CanEnterPort(0)?()=>VisitBuilding(0):null,"Открыть цех вертикальной сборки");
        }

        void PortViews()
        {
            var panel=ui.Panel(page,W-355,67,334,300,CardArt);
            ui.CaptionAt(panel,"Обзор Венца",21,31,237,21,null,700);
            ui.Tool(panel,"X",300,30,()=>{ClosePortTools();uiDirty=true;},"Закрыть");
            void Pose(float yaw,float pitch,float distance)
            {
                Overview();
                PortOrbit(yaw,pitch,distance,pitch>75?new Vector3(15,0,110):PortState.target);
            }
            ui.Button(panel,"Сверху",16,65,146,49,()=>Pose(0,84,939));
            ui.Button(panel,"С берега",172,65,146,49,()=>Pose(154,18,464));
            void Zoom(float k)=>PortOrbit(PortState.heading,PortState.elevation,PortState.distance*k,PortState.target);
            ui.Button(panel,"Дальше",16,124,146,49,()=>Zoom(1.33f),false,"Minus");
            ui.Button(panel,"Ближе",172,124,146,49,()=>Zoom(1/1.33f),false,"Plus");
            ui.CaptionAt(panel,"Тяни мышью, чтобы повернуть вид.",19,205,300,16,Secondary);
            ui.CaptionAt(panel,"Колесо меняет расстояние.",19,236,300,16,Secondary);
            ui.CaptionAt(panel,"Зажми колесо для сдвига.",19,267,300,16,Secondary);
        }

        void FacilityList()
        {
            var list=ui.Panel(page,16,67,372,496);
            ui.CaptionAt(list,"Здания и площадки",19,35,299,21,null,700);
            ui.Tool(list,"X",339,35,()=>{ClosePortTools();uiDirty=true;},"Закрыть список");
            for(int i=0;i<Venets.Sites.Length;i++)
            {
                int key=i;var item=Venets.Sites[key];
                ui.Button(list,item.Name,14,68+i*60,344,53,()=>SelectFacility(key),false,
                    item.Icon,PortState.selected==key,CanEnterPort(key)?item.Action:"В резерве");
            }
        }

        static Color PortTint(int id)=>id switch
        {
            0=>Accent,5=>Success,6=>Secondary,_=>OaTheme.Focus
        };
        static string PortTag(int id)=>id switch
        {
            0=>Active,5=>"Panels/Strip_Success",6=>Strip,_=>"Panels/Strip_Info"
        };

        // Keep labels bound to the actual buildings. Only slide them vertically,
        // always keep the anchor at the same point on the visible shell.
        static readonly int[] PortPriority={0,5,2,1,3,4,6};
        void BuildPins()
        {
            if(!PortState.tags || buildingList)return;
            int count=Venets.Sites.Length;
            var pins=new RectTransform[count];
            var occupied=new Rect[count];
            var stems=new RectTransform[count];
            var dots=new RectTransform[count];
            var icons=new UnityEngine.UI.Image[count];
            int selected=PortState.selected;
            for(int i=0;i<count;i++)
            {
                if(FocusInterface && (i is 4 or 6) && i!=selected)continue;
                int key=i;var s=Venets.Sites[i];
                float w=Mathf.Max(i==3?151:222,s.Name.Length*(10.65f+ui.TextBoost*.47f)+77);
                bool hot=i==selected;
                var b=ui.Hit(page,s.Name,0,0,w,57,()=>PickBuilding(key),PortTag(i),
                    hot && CanEnterPort(i)?"Войти":s.Action);
                pins[i]=(RectTransform)b.transform;
                var tint=PortTint(i);
                icons[i]=ui.Icon(pins[i],s.Icon,30,28,25,tint);
                ui.CaptionAt(pins[i],s.Name,54,28,w-71,18,null,hot?700:600);
                stems[i]=ui.Image(pins[i],null,w/2-1,56,2,35,tint).rectTransform;
                dots[i]=ui.Icon(pins[i],"Circle",w/2,98,17,tint).rectTransform;
                ui.Image(dots[i],"Controls/Dot_Track",3,3,11,11);
                if(hot)ui.Image(dots[i],null,6,6,5,5,tint);
            }
            onInstrument+=()=>{
                int n=0;
                for(int j=-1;j<PortPriority.Length;j++)
                {
                    int i=j==-1?selected:PortPriority[j];
                    if(i<0 || !pins[i] || j>=0 && i==selected)continue;
                    var pt=lens.WorldToScreenPoint(Center.Label(i));
                    float w=pins[i].sizeDelta.x;
                    float target=H-pt.y*H/Screen.height;
                    float top=Mathf.Max(63,target-104);
                    var rect=new Rect(pt.x*W/Screen.width-w/2,top,w,57);
                    bool show=pt.z>0 && rect.x>10 && rect.xMax<W-10 && target-top>74 && target<H-25;
                    for(int k=0;k<n && show;k++)
                    {
                        if(!rect.Overlaps(occupied[k]))continue;
                        rect.y=occupied[k].y-65;
                        show=rect.y>=62 && top-rect.y<110;
                        k=-1;
                    }
                    if(portCameraOpen && rect.xMax>W-366 && rect.y<383)show=false;
                    if(LaunchLab && rect.xMax>W-414 && rect.y<155 && selected>=0)show=false;
                    if(Time.unscaledTime<saveUntil && rect.y<158 && rect.xMax>W/2-206 && rect.x<W/2+206)show=false;
                    if(rect.x<470 && target>H-184 || rect.xMax>W-327 && target>H-110 ||
                        rect.x<W/2+164 && rect.xMax>W/2-164 && target>H-88)show=false;
                    if(show)
                    {
                        occupied[n++]=new Rect(rect.x-6,rect.y,rect.width+12,target-rect.y+11);
                        pins[i].anchoredPosition=new Vector2(rect.x,-rect.y);
                        stems[i].sizeDelta=new Vector2(2,target-rect.y-62);
                        dots[i].anchoredPosition=new Vector2(w/2-8.5f,-target+rect.y+8.5f);
                        icons[i].color=selected==i || Center.Hover==i?OaTheme.Text:PortTint(i);
                    }
                    if(pins[i].gameObject.activeSelf!=show)pins[i].gameObject.SetActive(show);
                }
            };
        }

        void BuildRoom()
        {
            int id=Center.RoomId;
            if(id==0){BuildAssembly();return;}
            if(LaunchLab && id is 2 or 3)ReturnToFlight(103);
            ui.Button(page,"Венец   /   "+Venets.Sites[id].Name,32,28,385,68,PortBack,false,"ChevronLeft");
            ui.Button(page,"Карта",W-288,38,105,46,PortMap,false,"Map");
            ui.Button(page,"Сохранить",W-173,38,141,46,SaveCenter,false,"Save",false,"Сохранить сеанс");
            if(!FocusInterface)
            {
                var help=ui.Panel(page,W/2-230,H-88,460,56,TileArt);
                ui.Icon(help,"Rotate3D",33,28,23,Lavender);
                ui.CaptionAt(help,"Обзор — правой кнопкой, зум — колесом",61,28,381);
            }
            void InspectPad()=>SelectFacility(5);
            var box=ui.Panel(page,32,H-332,390,300,CardArt);
            ui.CaptionAt(box,new[]{"","Полётная смена","Исследования","Ангар аппаратов","Подготовка к пуску"}[id],24,41,340,23,null,700);
            ui.Rule(box,24,74,340);
            var row=ui.CaptionAt(box,"",24,107,345,17,Secondary);
            if(id==3)
            {
                row.text=PortState.capsule?"OA-C1    Возвращаемая капсула":"OA-R1    Одноступенчатая ракета";
                void Pick(bool c){PortState.capsule=c;LoadRoom(Place.Hangar);}
                ui.Button(box,"OA-R1",22,149,164,50,()=>Pick(false),false,"Rocket",!PortState.capsule);
                if(Career!=null)
                {
                    var officeButton=ui.Button(page,"Подготовка экипажа",32,H-404,390,56,CrewDesk,false,"UsersRound");
                    Portrait(officeButton.transform,Career.Assigned,330,7,42);
                }
                ui.Button(box,"OA-C1",199,149,164,50,()=>Pick(true),false,"Capsule",PortState.capsule);
                ui.Button(box,"К площадке А",22,218,341,56,PortState.capsule?null:InspectPad,!PortState.capsule,"LaunchPad");
            }
            else if(id==2)
            {
                row.text=$"В архиве   {Research.Items.Count}     /     Наука   {Research.Points}";
                ui.Button(box,"Лаборатория",22,148,344,52,OpenStudio,true,"Atom");
                ui.Button(box,"Научный архив",22,218,176,56,()=>OpenScience(true),false,OaSymbols.Archive);
                ui.Button(box,"Съёмка",207,218,159,56,OpenPlanetSurvey,false,"Globe");
            }
            else
            {
                onTelemetry+=()=>row.text=MissionStatus;
                ui.Button(box,"Орбитальная карта",22,148,344,52,PortMap,false,"Map");
                ui.Button(box,LaunchLab?"К аппарату":id!=4?"Выбрать стартовую А":
                    Career!=null?"В сборочный цех":"OA-R1   /   На старт",22,218,344,56,
                    LaunchLab||id==4?PortLaunch:InspectPad,true,Career!=null && !LaunchLab && id==4?"Warehouse":"Rocket");
            }
            onTelemetry+=()=>Center.Readout((id==2?"EL  /  03°48′ N    95°55′ W":id==4&&!LaunchLab && Career==null?"OA-R1   /   Площадка А":MissionStatus)+"\nAE0   "+Snapshot.Instant.Total.ToString("F0")+" s");
        }
    }
}

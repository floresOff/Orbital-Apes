using System;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const string BarArt="Panels/Panel-418x64-r32-747481-1";
        const string CardArt="Panels/Panel-414x212-r28-747481-1";
        const string TileArt="Panels/Panel-302x56-r18-747481-1";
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
                bool shown=Time.unscaledTime<saveUntil;
                if(shown)toast.text=saveMessage;
                if(shown!=notice.gameObject.activeSelf)notice.gameObject.SetActive(shown);
            };
            var shade=ui.Image(page,null,0,0,W,H,Color.clear);
            onInstrument+=()=>{
                float a=transition<=0?0:Mathf.Clamp01(1-transition/.18f);
                shade.color=new Color(.025f,.03f,.05f,a);shade.raycastTarget=transition>0;
            };
        }

        void PortHeader()
        {
            var title=ui.Panel(page,32,28,332,68,BarArt);
            ui.Icon(title,"House",36,34,25,Lavender);
            ui.CaptionAt(title,"Космодром «Венец»",62,23,218,20,null,700);
            ui.CaptionAt(title,"Аравея   /   Здания",62,47,218,15,Secondary);
            ui.Icon(title,"ChevronDown",296,34,17);
            ui.Hit(title,"Здания",0,0,332,68,()=>{
                portCameraOpen=false;buildingList=!buildingList;uiDirty=true;
            },null,"Все здания и стартовые площадки");

            if(Career!=null)
            {
                var funds=ui.Button(page,Coins(Career.Balance),378,33,186,57,OpenBudget,false,"ListTree",false,"Бюджет программы");
                funds.name="Бюджет";
                var current=funds.GetComponentInChildren<UnityEngine.UI.Text>();
                long balance=Career.Balance;
                onTelemetry+=()=>{
                    if(Career!=null && balance!=Career.Balance)current.text=Coins(balance=Career.Balance);
                };
            }

            var time=ui.Panel(page,W/2-154,28,308,60,TileArt);
            var sun=ui.Icon(time,"Sun",32,30,23,Warning);
            var localTime=ui.CaptionAt(time,"",56,30,116,20,null,700);
            var rate=ui.CaptionAt(time,"",174,30,80,16,Secondary,600,TextAnchor.MiddleCenter);
            var flow=ui.Icon(time,"Pause",275,30,21,Secondary);
            ui.Hit(time,"Время",0,0,308,60,()=>Clock.SetRate(Clock.Paused?1:0),null,"Пауза и ход времени");
            onTelemetry+=()=>{
                var local=calendar.At(PortSite,Snapshot.Instant);
                localTime.text=SunClock(local).ToString(@"hh\:mm\:ss");
                sun.color=local.Sun.Above?Warning:Secondary;
                rate.text=Clock.Paused?"Пауза":Clock.Rate+"×";
                flow.sprite=ui.Kit.Art("Icons/Common/"+(Clock.Paused?"Play-Bold":"Pause"));
            };

            var tools=ui.Panel(page,W-372,28,340,60,TileArt);
            ui.Icon(tools,"Map",32,30,22);
            ui.CaptionAt(tools,"Карта",53,30,79,18);
            ui.Hit(tools,"Карта",7,7,126,46,PortMap,null,"Открыть карту системы");
            ui.Image(tools,null,138,13,1,34,Line);
            ui.Tool(tools,"Save",174,30,SaveCenter,"Сохранить сеанс");
            ui.Tool(tools,"Layers",236,30,ToggleDetail,FocusInterface?"Все подписи":"Только главное");
            ui.Tool(tools,"Menu",304,30,MainMenu,"Меню");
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
            if(busy)ReturnToFlight(103);
            if(id>=0 && !buildingList && !portCameraOpen)
            {
                var site=Venets.Sites[id];
                bool usable=CanEnterPort(id);
                var card=ui.Panel(page,W/2-325,H-134,650,102,CardArt);
                ui.Icon(card,site.Icon,44,51,32,Lavender);
                ui.CaptionAt(card,site.Name,81,35,304,22,null,700);
                ui.CaptionAt(card,usable?site.Action:"Площадка в резерве",81,67,304,17,Secondary);
                ui.Button(card,usable?"Войти":"Закрыто",399,21,177,60,usable?EnterFacility:null,usable,"ChevronRight");
                ui.Tool(card,"X",612,51,Overview,"Вернуться к общему виду");
            }
            else
            {
                var dock=ui.Panel(page,(W-487)/2,H-111,487,79,BarArt);
                ui.Button(dock,"Собрать аппарат",11,10,254,59,
                    CanEnterPort(0)?()=>VisitBuilding(0):null,!busy,"Warehouse",false,"Открыть цех вертикальной сборки");
                ui.Button(dock,"Наука",276,10,200,59,
                    CanEnterPort(2)?OpenStudio:null,false,"FlaskConical",false,"Перейти в лабораторию");
            }

            var nav=ui.Panel(page,32,H-94,260,62,TileArt);
            ui.Button(nav,"Камера",8,8,157,46,()=>{
                buildingList=false;portCameraOpen=!portCameraOpen;uiDirty=true;
            },false,"Icons/Flight/Camera",portCameraOpen);
            ui.Tool(nav,"LocateFixed",212,31,Overview,"Показать весь космодром");
            ui.Button(page,PortState.tags?"Скрыть метки":"Показать метки",W-252,H-94,220,62,
                ()=>{PortState.tags=!PortState.tags;uiDirty=true;},false,"Tags",false,"Подписи зданий");
        }

        void PortViews()
        {
            var panel=ui.Panel(page,32,H-409,334,300,CardArt);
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
            var list=ui.Panel(page,32,108,372,496);
            ui.CaptionAt(list,"Здания и площадки",19,35,299,21,null,700);
            ui.Tool(list,"X",339,35,()=>{ClosePortTools();uiDirty=true;},"Закрыть список");
            for(int i=0;i<Venets.Sites.Length;i++)
            {
                int key=i;var item=Venets.Sites[key];
                ui.Button(list,item.Name,14,68+i*60,344,53,()=>SelectFacility(key),false,
                    item.Icon,PortState.selected==key,CanEnterPort(key)?item.Action:"В резерве");
            }
        }

        // Give the five public destinations first choice. The service office
        // and reserve pad are always in the list and the expanded layout.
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
                float w=Mathf.Max(132,s.Name.Length*(10+ui.TextBoost*.4f)+68);
                bool hot=i==selected;
                var b=ui.Hit(page,s.Name,0,0,w,48,()=>PickBuilding(key),hot?Active:TileArt,
                    hot && CanEnterPort(i)?"Войти":s.Action);
                pins[i]=(RectTransform)b.transform;
                icons[i]=ui.Icon(pins[i],s.Icon,26,24,21,hot?OaTheme.Text:Lavender);
                ui.CaptionAt(pins[i],s.Name,48,24,w-56,17,null,hot?700:600);
                stems[i]=ui.Image(pins[i],null,w/2-1,48,2,17,Lavender).rectTransform;
                dots[i]=ui.Icon(pins[i],"LocateFixed",w/2,67,13,OaTheme.Text).rectTransform;
            }
            onInstrument+=()=>{
                int n=0;
                for(int j=-1;j<PortPriority.Length;j++)
                {
                    int i=j==-1?selected:PortPriority[j];
                    if(i<0 || !pins[i] || j>=0 && i==selected)continue;
                    var pt=lens.WorldToScreenPoint(Center.Label(i));
                    float w=pins[i].sizeDelta.x;
                    var rect=new Rect(pt.x*W/Screen.width-w/2,H-pt.y*H/Screen.height-72,w,77);
                    bool show=pt.z>0 && rect.x>12 && rect.xMax<W-12 && rect.y>103 && rect.yMax<H-152;
                    float top=rect.y;
                    for(int k=0;k<n && show;k++)
                    {
                        if(!rect.Overlaps(occupied[k]))continue;
                        rect.y=occupied[k].y-86;
                        show=rect.y>104 && top-rect.y<110;
                        k=-1;
                    }
                    if(portCameraOpen && rect.x<382 && rect.yMax>H-420)show=false;
                    if(LaunchLab && rect.xMax>W-414 && rect.y<192)show=false;
                    if(Time.unscaledTime<saveUntil && rect.y<158 && rect.xMax>W/2-206 && rect.x<W/2+206)show=false;
                    if(show)
                    {
                        occupied[n++]=new Rect(rect.x-5,rect.y,rect.width+10,rect.height);
                        pins[i].anchoredPosition=new Vector2(rect.x,-rect.y);
                        stems[i].sizeDelta=new Vector2(2,17+top-rect.y);
                        dots[i].anchoredPosition=new Vector2(w/2-6.5f,-60.5f-top+rect.y);
                        icons[i].color=selected==i || Center.Hover==i?OaTheme.Text:Lavender;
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
                ui.Button(box,"OA-C1",199,149,164,50,()=>Pick(true),false,"Layers",PortState.capsule);
                ui.Button(box,"К площадке А",22,218,341,56,PortState.capsule?null:InspectPad,!PortState.capsule);
            }
            else if(id==2)
            {
                row.text=$"В архиве   {Research.Items.Count}     /     Наука   {Research.Points}";
                ui.Button(box,"Лаборатория",22,148,344,52,OpenStudio,true,"FlaskConical");
                ui.Button(box,"Научный архив",22,218,176,56,()=>OpenScience(true),false,"Cylinder");
                ui.Button(box,"Съёмка",207,218,159,56,OpenPlanetSurvey,false,"Globe");
            }
            else
            {
                onTelemetry+=()=>row.text=MissionStatus;
                ui.Button(box,"Орбитальная карта",22,148,344,52,PortMap,false,"Map");
                ui.Button(box,LaunchLab?"К аппарату":id==4?"OA-R1   /   На старт":"Выбрать стартовую А",22,218,344,56,
                    LaunchLab||id==4?PortLaunch:InspectPad,true,"Rocket");
            }
            onTelemetry+=()=>Center.Readout((id==2?"EL  /  03°48′ N    95°55′ W":id==4&&!LaunchLab?"OA-R1   /   Площадка А":MissionStatus)+"\nAE0   "+Snapshot.Instant.Total.ToString("F0")+" s");
        }
    }
}

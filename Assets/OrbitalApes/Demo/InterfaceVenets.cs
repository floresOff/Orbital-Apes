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
        string MissionStatus=>LaunchLab?(ContactFlight.Recovery.Detached?"OA-C1    /    "+ContactFlight.Recovery.Phase:
            "OA-R1    /    "+(ContactFlight.Motor.Released?ContactFlight.Motor.Phase.ToString():"На старте")):"Нет активных полётов";

        void BuildPort()
        {
            if(InRoom) BuildRoom();
            else
            {
                BuildPins();
                var title=ui.Panel(page,32,28,306,68,BarArt);
                ui.Icon(title,"House",36,34,25,Lavender);
                ui.CaptionAt(title,"Космодром «Венец»",62,34,211,20);
                ui.Icon(title,"ChevronDown",277,34,17);
                ui.Hit(title,"Здания",0,0,306,68,()=>{buildingList=!buildingList;uiDirty=true;});
                var time=ui.Panel(page,W*.5f-171,24,342,58,TileArt);
                ui.Icon(time,"Sun",32,29,23,Warning);
                var timeText=ui.CaptionAt(time,"",58,29,225,19);
                onTelemetry+=()=>{
                    var local=calendar.At(PortSite,Snapshot.Instant);
                    var t=TimeSpan.FromSeconds(local.LocalDayFraction*43200);
                    timeText.text=$"{t:hh\\:mm\\:ss}   ·   {Clock.Rate}×    Аравея";
                };
                ui.Tool(time,Clock.Rate==0?"Play-Bold":"Pause",308,29,
                    ()=>{Clock.SetRate(Clock.Rate==0?1:0);uiDirty=true;},"Пуск / пауза");
                var tools=ui.Panel(page,W-287,28,255,60,TileArt);
                ui.Tool(tools,"LocateFixed",33,30,Overview,"Общий вид   F");
                ui.Tool(tools,"Save",96,30,SaveCenter,"Сохранить центр");
                ui.Tool(tools,"Map",159,30,PortMap,"Карта   M");
                ui.Tool(tools,"Menu",222,30,MainMenu,"Меню   F1");

                var mission=ui.Panel(page,32,H-184,386,152,CardArt);
                ui.Icon(mission,"RadioTower",37,33,23,Lavender);
                ui.CaptionAt(mission,"Управление полётами",64,33,288,21);
                ui.Rule(mission,22,61,340);
                var status=ui.CaptionAt(mission,"",24,87,334,17,Secondary);
                onTelemetry+=()=>status.text=MissionStatus;
                ui.CaptionAt(mission,LaunchLab?"К аппарату   ›":"К центру управления   ›",24,123,338,17,Lavender);
                ui.Hit(mission,"Миссии",0,0,386,152,()=>{if(LaunchLab) PortLaunch();else SelectFacility(1);});
                int id=PortState.selected;
                if(id>=0)
                {
                    var site=Venets.Sites[id];
                    var card=ui.Panel(page,W/2-300,H-136,600,104,CardArt);
                    ui.Icon(card,site.Icon,45,52,32,Lavender);
                    ui.CaptionAt(card,site.Name,83,36,305,22,null,700);
                    ui.CaptionAt(card,site.Action,83,69,298,16,Secondary);
                    bool usable=(PortState.available&(1<<id))!=0 && id<6;
                    ui.Button(card,usable?"Войти":"Закрыто",399,21,179,62,usable?EnterFacility:null,usable,"ChevronRight");
                }
                else ui.Button(page,"Выбрать здание",W/2-124,H-92,248,56,()=>{buildingList=!buildingList;uiDirty=true;},false,"ListTree");
                ui.Button(page,"Подписи",W-214,H-88,182,56,()=>{PortState.tags=!PortState.tags;uiDirty=true;},false,"Tags",PortState.tags,"Метки зданий   H");
                if(buildingList)
                {
                    var list=ui.Panel(page,32,108,350,448);
                    for(int i=0;i<Venets.Sites.Length;i++)
                    {
                        int key=i;var item=Venets.Sites[i];
                        ui.Button(list,item.Name,14,16+i*60,322,54,()=>SelectFacility(key),false,item.Icon,id==i);
                    }
                }
            }
            var toast=ui.CaptionAt(page,"",W/2-160,105,320,20,Success,700,TextAnchor.MiddleCenter);
            onTelemetry+=()=>toast.text=Time.unscaledTime<saveUntil?saveMessage:"";
            var shade=ui.Image(page,null,0,0,W,H,Color.clear);
            onInstrument+=()=>{
                float a=transition<=0?0:Mathf.Clamp01(1-transition/.18f);
                shade.color=new Color(.025f,.03f,.05f,a);shade.raycastTarget=transition>0;
            };
        }

        void BuildPins()
        {
            if(!PortState.tags) return;
            var pins=new RectTransform[Venets.Sites.Length];
            var occupied=new Rect[pins.Length];
            var stems=new RectTransform[pins.Length];
            var dots=new RectTransform[pins.Length];
            for(int i=0;i<pins.Length;i++)
            {
                int key=i;var s=Venets.Sites[i];
                float w=Mathf.Max(127,s.Name.Length*9+62);
                var b=ui.Button(page,s.Name,0,0,w,44,()=>SelectFacility(key),false,s.Icon,i==PortState.selected);
                pins[i]=(RectTransform)b.transform;
                stems[i]=ui.Image(pins[i],null,w/2-1,44,2,22,Lavender).rectTransform;
                dots[i]=ui.Icon(pins[i],"LocateFixed",w/2,69,14,Lavender).rectTransform;
            }
            onInstrument+=()=>{
                int n=0;
                for(int j=0;j<pins.Length;j++)
                {
                    int i=(j+Mathf.Max(0,PortState.selected))%pins.Length;
                    var pt=lens.WorldToScreenPoint(Center.Label(i));
                    float w=pins[i].sizeDelta.x;
                    var rect=new Rect(pt.x*W/Screen.width-w/2,H-pt.y*H/Screen.height-74,w,78);
                    bool show=pt.z>0 && rect.x>10 && rect.xMax<W-10 && rect.y>110 && rect.yMax<H-170;
                    float top=rect.y;
                    for(int k=0;k<n && show;k++)
                    {
                        if(!rect.Overlaps(occupied[k])) continue;
                        rect.y=occupied[k].y-81;
                        show=rect.y>104 && top-rect.y<145;
                        k=-1;
                    }
                    if(show)
                    {
                        occupied[n++]=rect;pins[i].anchoredPosition=new Vector2(rect.x,-rect.y);
                        stems[i].sizeDelta=new Vector2(2,22+top-rect.y);
                        dots[i].anchoredPosition=new Vector2(w/2-7,-62-top+rect.y);
                    }
                    if(pins[i].gameObject.activeSelf!=show) pins[i].gameObject.SetActive(show);
                }
            };
        }

        void BuildRoom()
        {
            int id=Center.RoomId;
            ui.Button(page,"Венец   /   "+Venets.Sites[id].Name,32,28,385,68,PortBack,false,"ChevronLeft");
            ui.Button(page,"Карта",W-265,120,105,46,PortMap,false,"Map");
            ui.Button(page,"Запись",W-150,120,118,46,SaveCenter,false,"Save",false,"Сохранить сеанс");
            var help=ui.Panel(page,W/2-230,H-88,460,56,TileArt);
            ui.Icon(help,"Rotate3D",33,28,23,Lavender);
            ui.CaptionAt(help,"ПКМ   Обзор     ·     Колесо   Масштаб     ·     Esc",61,28,381);
            void InspectPad()=>SelectFacility(5);
            if(id==0)
            {
                ui.Button(page,"OA-R1     /     Чертежи   ·   скоро",W/2-266,32,532,56,null,false,"Layers");
                ui.Button(page,"На стартовую А",W-408,28,376,68,InspectPad,true,"Rocket");
                float height=H-273;
                var parts=ui.Panel(page,32,116,385,height);
                ui.CaptionAt(parts,"Каталог деталей",26,40,325,24,null,700);
                ui.Rule(parts,25,76,331);
                int i=0;
                foreach(string part in new[]{"Управление","Топливные баки","Двигатели","Аэродинамика","Конструкции","Возвращение"})
                    ui.Button(parts,part,22,101+i++*73,340,62,null,false,"Layers");
                ui.CaptionAt(parts,"Категории   /   только просмотр",26,height-42,330,17,Secondary);
                ui.Button(page,"Осмотреть в ангаре",32,H-135,385,103,()=>{SelectFacility(3);EnterFacility();},false,"Plane");
                var stages=ui.Panel(page,W-408,184,376,249,CardArt);
                ui.CaptionAt(stages,"Ступени",24,38,328,23);
                ui.Rule(stages,24,71,328);
                ui.Icon(stages,"Rocket",47,120,29,Lavender);
                ui.CaptionAt(stages,"01    OA-R1",85,119,252,22);
                ui.CaptionAt(stages,"Одна ступень   ·   OA-C1",24,199,324,18,Secondary);
                var specs=ui.Panel(page,W-408,454,376,290,CardArt);
                ui.CaptionAt(specs,"Характеристики",24,38,328,22);
                ui.Rule(specs,24,70,328);
                double fuel=MassProperties.Capacity;
                ui.CaptionAt(specs,$"Стартовая масса      {(fuel+MassProperties.Dry)*.001:F1} т",24,108,326,19);
                ui.CaptionAt(specs,$"Топливо                    {fuel*.001:F1} т",24,156,326,19);
                ui.CaptionAt(specs,$"Высота                       18 м",24,204,326,19);
                ui.CaptionAt(specs,$"УИ в вакууме             {RocketEngine.R1.VacuumIsp:F0} с",24,252,326,19);
                ui.Button(page,"Космодром",W-408,H-95,376,63,PortBack,false,"House");
                return;
            }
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
                row.text="Лаборатория образцов   /   Аравея";
                ui.Button(box,"Исследования   ·   скоро",22,148,344,52,null);
                ui.Button(box,"Карта Элирии",22,218,344,56,PortMap,false,"Map");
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

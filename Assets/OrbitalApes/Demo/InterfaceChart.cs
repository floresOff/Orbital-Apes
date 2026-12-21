using System;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const TextAnchor Middle=TextAnchor.MiddleCenter;
        bool orbitInfo,briefExpanded;
        bool BriefBody=>FocusInterface && !briefExpanded;
        bool PanelCovers(Vector2 p)
        {
            p*=UiScale/ui.Root.scaleFactor;
            if(overlay || p.y<106 && (p.x<390 || p.x>W-330 || Mathf.Abs(p.x-W/2)<170) ||
               p.y>H-106 && (p.x<423 || p.x>W-258 || (FocusInterface?Center!=null && Mathf.Abs(p.x-W/2)<118:Mathf.Abs(p.x-W/2)<280))) return true;
            if(LaunchLab && (p.x<392 && p.y<500 || p.x<452 && p.y>=H-340 && p.y<H-100)) return true;
            return p.x>W-385 && p.y<(popup switch {
                Popup.Objects=>111+TreeHeight(H),Popup.Options=>705,Popup.Menu or Popup.Info=>BriefBody?410:690,_=>0});
        }

        void SystemClockPanel()
        {
            var time=ui.Panel(page,32,28,345,69,Strip);
            ui.Image(time,Cell,13,12,45,45);
            var icon=ui.Icon(time,"Pause",35,34);
            ui.Hit(time,"Pause",8,8,54,54,ToggleClockControl,null,"Пауза  /  продолжить");
            var day=ui.CaptionAt(time,"",72,20,104,14,Secondary);
            var hh=ui.CaptionAt(time,"",72,45,104,20,null,700);
            if(LaunchLab)ui.Hit(time,"От начала эпохи",62,5,115,59,null,null,
                "Время Элирии. Для возврата к прошлому состоянию загрузи сохранение полёта.");
            else ui.Hit(time,"AE0",62,5,115,59,()=>OpenWindow(Window.Time),null,"Дата и сохранение времени");
            ui.Image(time,null,179,15,1,39,Line);
            ui.Tool(time,"Minus",203,34,()=>StepClockControl(-1),"Замедлить");
            ui.Tool(time,"Plus",318,34,()=>StepClockControl(1),"Ускорить");
            var rate=ui.CaptionAt(time,"",223,34,74,17,Lavender,700,Middle);
            if(LaunchLab)ui.Hit(time,"Сброс скорости",227,9,67,51,()=>SetFlightWarp(1),null,"Обычная скорость   ·   1×");
            else ui.Hit(time,"Reverse",227,9,67,51,()=>Clock.Reverse(),null,"Обратный ход   R");
            onTelemetry+=()=>{
                long sec=Snapshot.Instant.Seconds,t=(sec%43200+43200)%43200;
                day.text="День "+((long)Math.Floor(sec/43200m)+1);
                hh.text=$"{t/3600:00}:{t/60%60:00}:{t%60:00}";
                icon.sprite=ui.Kit.Art(Clock.Paused?"Icons/Common/Play-Bold":"Icons/Common/Pause");
                rate.text=LaunchLab?FlightRateText:$"×{Clock.Rate}";
            };
        }

        void BuildChart()
        {
            SystemClockPanel();
            var tab=ui.Panel(page,W/2-163,0,326,72,Strip);
            ui.Icon(tab,"Orbit",35,34,26);
            ui.CaptionAt(tab,Catalogue[MapParent].Name,60,34,112,20,null,700);
            ui.Image(tab,null,178,22,1,25,Line);
            ui.CaptionAt(tab,MapParent==0?Catalogue.Count+" тел":"Луны "+SatellitesOf(MapParent),198,34,80,17,Secondary);
            ui.Icon(tab,"ChevronDown",292,34,19,Secondary);
            ui.Hit(tab,"Navigation",5,0,316,68,()=>OpenWindow(Window.Launcher),null,"Навигация и лаборатории");
            var tools=ui.Panel(page,W-318,28,286,62,Strip);
            for(int j=0;j<3;j++) ui.Image(tools,null,73+j*69,19,1,24,Line);
            ui.Tool(tools,"House",39,31,()=>Approach(0,true),"Вся система   Home","Orbit");
            ui.Tool(tools,"Scan",108,31,()=>{if(LabOpen && probeSelected) ChooseProbe(choice,true);else Approach(Selected);},"Фокус   F",OaSymbols.Focus);
            ui.Tool(tools,"ListTree",177,31,()=>Toggle(Popup.Objects),"Небесные тела");
            ui.Tool(tools,"SlidersHorizontal",246,31,()=>Toggle(Popup.Options),"Слои и единицы");
            var zoom=ui.Panel(page,32,H-95,382,63,Strip);
            ui.Tool(zoom,"Minus",34,31,()=>ScrollMap(1.35),"Отдалить");
            var range=ui.CaptionAt(zoom,"",54,31,106,16,null,700,Middle);
            ui.Tool(zoom,"Plus",179,31,()=>ScrollMap(1/1.35),"Приблизить");
            ui.Image(zoom,null,207,18,1,27,Line);
            ui.Icon(zoom,"Orbit",234,31,19);
            ui.CaptionAt(zoom,"Схема орбит",254,31,116,16,Secondary);
            ui.Hit(zoom,"Layers",211,4,162,55,()=>Toggle(Popup.Options));
            if(!FocusInterface)
            {
                var help=ui.Panel(page,W/2-273,H-93,546,61,Strip);
                ui.Icon(help,"Mouse",31,30,20,Secondary);
                ui.CaptionAt(help,LaunchLab?"F   Следить     /     M   К аппарату     /     F1   Меню":
                    "ПКМ   Обзор     /     Колесо   Масштаб     /     F1   Меню",54,30,477,16,Secondary);
            }
            var exit=ui.Panel(page,W-250,H-94,218,62,Strip);
            ui.Icon(exit,"Menu",30,31,22);
            ui.Hit(exit,"Home",3,6,54,50,MainMenu,null,"Главное меню   F1");
            string back=LaunchLab?ContactFlight.Recovery.Detached?"К капсуле":"К ракете":"К миру";
            ui.CaptionAt(exit,back,65,31,145,17);
            ui.Hit(exit,LaunchLab?back+"    M":"M",59,5,152,52,()=>{if(LaunchLab)WatchProbe();else ToggleMap();},
                null,back+"   ·   M");
            onTelemetry+=()=>{
                range.text=Units.Distance(Chart.Range,Chart.Range<InnerLimit*.1);
            };
            if(popup==Popup.Objects) BuildTree();
            if(popup==Popup.Options) BuildLayers();
            if(popup==Popup.Info || popup==Popup.Menu) BuildBody();
        }

        void BuildTree()
        {
            EnsureOrder();
            float height=TreeHeight(H);
            var tree=ui.Panel(page,W-372,111,340,height,Sheet);
            ui.CaptionAt(tree,"Небесные тела",22,37,248,22,null,700);
            ui.Tool(tree,"X",307,37,ClosePopups,"Закрыть");
            ui.Rule(tree,21,71,298);
            int row=0;
            void Item(int index,int depth)
            {
                var body=Catalogue[index];
                int x=22+depth*23;
                float y=101+row++*(height-97)/15;
                if(index==Selected) ui.Image(tree,Active,13,y-21,314,42);
                ui.Photo(tree,body.Id,x,y-17,34);
                ui.CaptionAt(tree,body.Name,x+46,y,170,17,index==Selected?Lavender:OaTheme.Text);
                if(index==Selected) ui.Icon(tree,"Crosshair",300,y,18);
                ui.Hit(tree,body.Id,13,y-21,314,42,()=>{SelectBody(index);ShowInfo();orbitInfo=false;});
            }
            Item(0,0);
            foreach(int i in planetOrder) if(Catalogue[i].Parent==0)
            {
                Item(i,1);
                foreach(int j in planetOrder) if(Catalogue[j].Parent==i) Item(j,2);
            }
        }

        void BuildLayers()
        {
            var p=ui.Panel(page,W-372,114,340,559);
            ui.CaptionAt(p,"Слои карты",22,38,247,22,null,700);
            ui.Tool(p,"X",307,38,ClosePopups,"Закрыть");
            ui.Rule(p,21,73,298);
            void Layer(int i,string title,ChartLayers flag)=>
                ui.Switch(p,title,106+49*i,340,Chart.Shows(flag),()=>Chart.Layers^=flag);
            Layer(0,"Орбиты",ChartLayers.Orbits);
            Layer(1,"Подписи",ChartLayers.Labels);
            Layer(2,"Направления",ChartLayers.Motion);
            ui.Rule(p,21,238,298);
            ui.Button(p,"Игровые",20,260,145,43,()=>Units.Scientific(false),selected:!Units.Kilograms);
            ui.Button(p,"Научные",175,260,145,43,()=>Units.Scientific(true),selected:Units.Kilograms);
            ui.Button(p,"Внутренние орбиты",20,326,300,44,InnerMap);
            ui.Button(p,"Диагностика тела",20,380,300,44,()=>Focus(SelectedId));
            ui.Button(p,"Поверхность Элирии",20,434,300,44,ReturnToSurface);
            ui.Button(p,"Обзор системы    T",20,488,300,44,MapDemo);
        }

        void BuildBody()
        {
            var p=ui.Panel(page,W-372,118,340,BriefBody?282:559);
            int index=Selected;
            var b=Catalogue[index];
            var o=b.Orbit;
            ui.Photo(p,b.Id,17,16,70);
            ui.CaptionAt(p,b.Name,94,37,182,24,null,700);
            ui.CaptionAt(p,index==earth?"Землеподобная планета":BodyType,94,66,235,14,Secondary);
            ui.Tool(p,"X",307,30,ClosePopups,"Закрыть");
            ui.Rule(p,22,101,296);
            if(BriefBody)
            {
                void Expand(){briefExpanded=true;orbitInfo=false;uiDirty=true;}
                ui.Hit(p,"Details",15,10,250,81,Expand,null,"Радиус, гравитация и орбита");
                var range=ui.Value(p,index==0?"Центр":"До родителя",128);
                onTelemetry+=()=>range.text=index==0?"Барицентр":CurrentDistance;
                ui.CaptionAt(p,"Подробнее",23,159,148,16,Lavender);
                ui.Hit(p,"Подробнее",10,143,156,36,Expand);
                if(index>0)
                {
                    ui.CaptionAt(p,"К родителю",173,159,146,16,Secondary,600,TextAnchor.MiddleRight);
                    ui.Hit(p,"Parent",170,143,154,36,Up);
                }
                MapActions(p,index,179);
                return;
            }
            if(FocusInterface)ui.Tool(p,"Minus",307,76,()=>{briefExpanded=false;uiDirty=true;},"Краткая карточка");
            ui.Hit(p,"Details",15,10,250,81,()=>{orbitInfo=!orbitInfo;uiDirty=true;},null,"Сводка и элементы орбиты");
            if(orbitInfo)
            {
                ui.Value(p,"Масса",131).text=Units.Mass(b.Mass);
                ui.Value(p,"Вращение",163).text=Units.Period(b.SpinPeriod);
                ui.Value(p,"Атмосфера",195).text=index==0?"Фотосфера":b.PressurePa>0?"Есть":"Нет";
                ui.Value(p,"Наклон оси",227).text=$"{math.degrees(b.Tilt):F2}°";
                ui.Value(p,"Эксцентриситет",259).text=o==null?"—":$"{o.E:F5}";
                ui.Value(p,"Наклон орбиты",291).text=o==null?"—":$"{math.degrees(o.Inclination):F2}°";
                if(o==null)ui.Value(p,"Узел / аргумент",323).text="—";
                else if(math.abs(math.sin(o.Inclination))<1e-10)
                    ui.Value(p,"Аргумент",323).text=$"{math.degrees(o.Argument):F1}°";
                else
                {
                    // The opposite intersection with the reference plane is 180° from the ascending node.
                    double node=(math.degrees(o.Node)%360+360)%360;
                    ui.Icon(p,"AscendingNode",31,323,19,Secondary);
                    ui.CaptionAt(p,$"{node:F1}°",47,323,66,15);
                    ui.Icon(p,"DescendingNode",123,323,19,Secondary);
                    ui.CaptionAt(p,$"{(node+180)%360:F1}°",139,323,67,15);
                    ui.CaptionAt(p,$"Арг.  {math.degrees(o.Argument):F1}°",210,323,109,15,null,600,TextAnchor.MiddleRight);
                    ui.Hit(p,"Узлы орбиты",18,308,303,30,null,null,
                        "Долготы восходящего и нисходящего узлов  /  Аргумент перицентра");
                }
                ui.Value(p,"Аномалия AE0",355).text=o==null?"—":$"{math.degrees(o.MeanAtEpoch):F1}°";
                var speed=ui.Value(p,"Барицентр",387);
                onTelemetry+=()=>speed.text=$"{math.length(Snapshot[index].Velocity)/1000:N3} км/с";
            }
            else
            {
                ui.Value(p,"Радиус",132).text=Units.Radius(b.Radius);
                ui.Value(p,"Гравитация",169).text=Units.Gravity(b.Mu/(b.Radius*b.Radius));
                ui.Value(p,"Большая полуось",206).text=o==null?"—":Units.Distance(o.A,b.Parent>0);
                ui.Value(p,"Период обращения",243).text=o==null?"—":Units.Period(o.Period);
                var distance=ui.Value(p,b.Parent<0?"Центр":"До центра орбиты",280);
                distance.color=OaTheme.Focus;
                onTelemetry+=()=>distance.text=index==0?"Барицентр":CurrentDistance;
                ui.Rule(p,22,309,296);
                if(b.Parent>0)
                {
                    var phase=ui.Value(p,"Освещено",333);
                    onTelemetry+=()=>phase.text=Phase(index).Fraction.ToString("P1");
                    ui.Button(p,"В тень",22,357,142,46,()=>NextEclipse(false),false,OaSymbols.Eclipse,false,"Следующий вход спутника в тень планеты");
                    ui.Button(p,"На диск",175,357,142,46,b.Parent==earth?()=>NextEclipse(true):null);
                }
                else
                {
                    ui.Value(p,"Спутники",333).text=MoonCount.ToString();
                    EnsureOrder();
                    int count=0;
                    foreach(int j in planetOrder) if(index>0 && Catalogue[j].Parent==index)
                    {
                        int x=22+151*count++;
                        var moon=Catalogue[j];
                        ui.Image(p,Cell,x,357,144,54);
                        ui.Photo(p,moon.Id,x+7,366,36);
                        ui.CaptionAt(p,moon.Name,x+49,384,90,16);
                        ui.Hit(p,moon.Name,x,357,144,54,()=>SelectBody(j));
                    }
                }
            }
            ui.CaptionAt(p,orbitInfo?"К сводке":"Все параметры",22,431,196,14,Lavender);
            ui.Hit(p,"Orbit",17,413,183,35,()=>{orbitInfo=!orbitInfo;uiDirty=true;});
            ui.Hit(p,"Parent",201,413,121,35,Up);
            ui.CaptionAt(p,"К родителю",205,431,112,14,Secondary,600,TextAnchor.MiddleRight);
            MapActions(p,index,454);
        }

        void MapActions(RectTransform p,int index,float y)
        {
            ui.Button(p,"Приблизить                 F",20,y,300,51,()=>Approach(index),true,OaSymbols.Focus);
            bool follows=Chart.Following && Chart.Target==index;
            ui.Icon(p,"Crosshair",34,y+77,18);
            ui.CaptionAt(p,"В центр   C",51,y+77,104,15);
            ui.Hit(p,"Centre",12,y+56,147,42,()=>CentreOnSelected(false));
            ui.Icon(p,"LocateFixed",192,y+77,18);
            ui.CaptionAt(p,follows?"Отвязать   Y":"Следить   Y",211,y+77,119,15);
            ui.Hit(p,"Follow",170,y+56,151,42,()=>CentreOnSelected(!follows));
        }
    }
}

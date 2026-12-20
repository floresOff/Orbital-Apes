using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool Observation=>ui!=null && !IsMap && !AtCenter && !LabOpen;
        bool QuietObservation=>Observation && FocusInterface && (!Exploring || folded);

        void BuildObservation()
        {
            if(!QuietObservation)return;
            SystemClockPanel();
            var tab=ui.Panel(page,W*.5f-178,0,356,78,"Panels/Panel-326x72-Dock-r32-717180-1");
            ui.Photo(tab,SelectedId,24,11,50);
            ui.CaptionAt(tab,Catalogue[Selected].Name,94,26,202,20,null,700);
            string mode=Mode switch
            {
                ObservatoryMode.Surface=>"На поверхности",ObservatoryMode.Free=>"Свободная камера",
                ObservatoryMode.Exploration=>"Облёт",_=>"С орбиты"
            };
            ui.CaptionAt(tab,mode,94,51,202,15,Secondary);
            ui.Icon(tab,"ChevronDown",312,37,19,Secondary);
            ui.Hit(tab,"Навигация",0,0,356,75,()=>OpenWindow(Window.Launcher),null,"Выбрать другой вид");
            var tools=ui.Panel(page,W-313,28,281,62,TileArt);
            ui.Tool(tools,"Map",38,31,ToggleMap,"Орбитальная карта    M");
            ui.Tool(tools,"Layers",107,31,()=>{
                if(Exploring){folded=false;uiDirty=true;}
                else ToggleDetail();
            },Exploring?"Панель координат    Tab":"Все параметры    Ё");
            ui.Tool(tools,"House",174,31,Center!=null?ReturnToPort:OpenCenter,"Космодром «Венец»");
            ui.Tool(tools,"Menu",243,31,MainMenu,"Меню    F1");
            if(Mode==ObservatoryMode.Surface)
            {
                var place=ui.Panel(page,32,H-136,466,104,CardArt);
                var time=ui.CaptionAt(place,"",23,32,418,21,null,700);
                var sun=ui.CaptionAt(place,"",23,72,416,17,Secondary);
                onTelemetry+=()=>{
                    if(!Near || Site.Radius<=0){refreshAt=0;return;}
                    var t=SunClock(Sky);
                    time.text=$"{DayPhase()}    ·    {t:hh\\:mm\\:ss}";
                    sun.text=$"Высота Аурелиса   {math.degrees(Sky.Sun.Altitude):F1}°    /    Азимут   {math.degrees(Sky.Sun.Azimuth):F1}°";
                };
                ui.Hit(place,"Время над горизонтом",0,0,466,104,ToggleDetail,null,"Сезоны, восходы и спутники    Ё");
                ui.Button(page,"Облёт    F6",W-421,H-89,187,57,Explore,false,"Scan");
            }
            else if(Exploring)
            {
                var region=ui.Panel(page,32,H-132,512,100,CardArt);
                var locationText=ui.CaptionAt(region,"",23,31,469,19,null,700);
                var coordinate=ui.CaptionAt(region,"",23,68,470,16,Secondary);
                ui.Hit(region,"Маршрут",0,0,512,100,()=>{folded=false;uiDirty=true;},null,"Высота, ракурсы и сохранённые места    Tab");
                onTelemetry+=()=>{
                    var rig=Navigator;
                    var point=rig.Point("");
                    bool alert=rig.Limited || warning!="";
                    locationText.text=alert?(rig.Limited?"Предел высоты    1 м":warning):
                        $"{methods[(int)rig.Mode]}    /    {rig.Clearance:N1} м    ·    {rig.Speed:N1} м/с";
                    locationText.color=alert?Warning:OaTheme.Text;
                    coordinate.text=FieldNotes.Coordinates(point.lat,point.lon);
                };
                ui.Button(page,"Координаты    Tab",W-481,H-89,247,57,()=>{folded=false;uiDirty=true;},false,"LocateFixed");
            }
            else if(Mode==ObservatoryMode.Focus)
            {
                var place=ui.Panel(page,32,H-91,356,59,TileArt);
                ui.Icon(place,"Orbit",37,30,22,Secondary);
                var distance=ui.CaptionAt(place,"",72,30,263,18);
                onTelemetry+=()=>distance.text="Над телом    "+Units.Distance(Catalogue[Selected].Radius*(DistanceRadii-1),true);
                ui.Button(page,Mounted?"С телом    B":"Инерциально    B",W-282,H-89,250,57,
                    ()=>{Mounted=!Mounted;uiDirty=true;},false,"Rotate3D",Mounted,"Режим вращения камеры");
                if(Selected==earth)
                    ui.Button(page,"Поверхность",W-519,H-89,226,57,ReturnToSurface,false,"Globe");
                return;
            }
            else
            {
                var place=ui.Panel(page,32,H-91,336,59,TileArt);
                var velocity=ui.CaptionAt(place,"",23,30,291,18);
                onTelemetry+=()=>velocity.text=$"Скорость    {speed:N0} м/с";
                ui.Hit(place,"Движение",0,0,336,59,ToggleDetail,null,"WASD / Q E     ·     Колесо меняет скорость");
            }
            ui.Button(page,"Фокус    F",W-223,H-89,191,57,()=>{StopRoute();Focus(SelectedId);},false,"Scan");
        }
    }
}

using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void AccessButton(ProbeFlight ship)
        {
            var button=ui.Button(page,"Выйти из кабины",W-682,88,214,51,()=>LeaveCabin(),
                false,"LogOut",false,CrewName+"   ·   открытие люка и выход в скафандре");
            onTelemetry+=()=>{
                bool ready=LockReason(ship)==null;
                if(button.gameObject.activeSelf!=ready)button.gameObject.SetActive(ready);
            };
        }

        string SuitStatus()
        {
            var c=Excursion;
            if(c.task!=FieldTask.None)return c.task switch
            {
                FieldTask.Sample=>"Беру пробу",FieldTask.Observe=>"Измеряю",FieldTask.Link=>"Настраиваю связь",
                FieldTask.Strata=>"Беру пробу и измеряю g",FieldTask.Habitat=>"Измеряю воздух",
                FieldTask.Flag=>"Ставлю флаг",FieldTask.Stow=>"Снимаю флаг",FieldTask.Wave=>"Привет, Венец!",_=>"Салют!"
            };
            return c.mode switch
            {
                SuitMode.Open=>"Открываю люк",SuitMode.Egress=>"Выхожу",SuitMode.Descend=>"Спускаюсь",
                SuitMode.Ascend=>"Поднимаюсь",SuitMode.Board=>"Возвращаюсь",SuitMode.Close=>"Закрываю люк",
                SuitMode.Approach=>"Подхожу к трапу",SuitMode.StepOff=>"Схожу с трапа",
                SuitMode.Rail=>"На поручне",SuitMode.Launch=>"Отталкиваюсь",
                SuitMode.Free when c.Distance(SuitWorld)>31.9=>"Трос натянут",
                SuitMode.Free when c.propellant<=0=>"Ранец пуст",SuitMode.Free when suitStop=>"Торможение",
                SuitMode.Free=>c.thrust?"Манёвр":"Свободный полёт",SuitMode.Reel=>"Лебёдка",
                SuitMode.Swim=>c.sprint && math.lengthsq(c.velocity)>.3?"Гребу быстрее":"На воде",SuitMode.Jump=>"Прыжок",
                _=>c.sprint?"Бег":c.low?"Пригнувшись":SuitSite.Mode==SiteMode.Stand?"На площадке":"На поверхности"
            };
        }

        void OutsideHud()
        {
            if(namingFlag){FlagEditor();return;}
            var c=Excursion;
            var bag=fieldKit;
            ui.Breadcrumb(page,SuitWorld.World.Body.Name+"   /   "+CallSign,"UsersRound",
                FlightMenu,"Пауза, сохранение и настройки   ·   Esc",449,"Menu");
            var badge=ui.Panel(page,W-380,14,360,61,Strip);
            ui.Icon(badge,"UsersRound",31,30,24,Warning);
            ui.CaptionAt(badge,CallSign.ToUpperInvariant(),55,31,96,16,OaTheme.Text,700);
            var what=ui.CaptionAt(badge,"",149,31,186,16,OaTheme.Focus,700,TextAnchor.MiddleRight);
            var tools=ui.Panel(page,16,92,62,264,Strip);
            void Key(int i,string title,string icon,Action run,string tip)
                =>FlightKey(tools,title,icon,31,32+i*50,run,tip);
            Key(0,"Полевые записи","FlaskConical",()=>ShowBag(false),"Приборы, образцы и передача");
            Key(1,"Скафандр","UsersRound",()=>ShowBag(true),"Скафандр, фонарь и возвращение");
            Key(2,"Камера скафандра","Rotate3D",FramePilot,"Вернуть камеру   ·   C");
            Key(3,"Сохранить выход","Save",SaveFromFlight,"Записать позицию, запас ранца и данные");
            Key(4,"Свернуть окна","EyeOff",FoldPapers,"Свернуть или раскрыть незакреплённые окна   ·   H скрывает весь интерфейс");

            var notice=ui.Panel(page,W/2-302,16,604,48,Strip);
            var text=ui.CaptionAt(notice,"",14,24,576,16,Warning,700,Middle);
            var home=ui.Panel(page,W/2-198,79,396,45,Strip);
            ui.Icon(home,"Capsule",27,22,22,Warning);
            var homeLine=ui.CaptionAt(home,"",50,22,327,16,null,600,Middle);
            ui.Hit(home,"Показать люк",0,0,396,45,()=>FacePort(),null,"Повернуть камеру к кораблю");
            var gestures=ui.Panel(page,W-362,H-82,342,64,Strip);
            ui.Button(gestures,"Помахать",10,8,157,48,()=>WorkOutside(FieldTask.Wave),false,"Hand");
            ui.Button(gestures,"Отдать честь",174,8,158,48,()=>WorkOutside(FieldTask.Salute));
            var watch=ui.Panel(page,W/2-192,H-82,384,64,Strip);
            var pause=ui.Icon(watch,"Pause",34,32,28,Success);
            ui.Hit(watch,"Пауза выхода",4,4,60,55,ToggleClockControl,null,"Пауза   ·   P");
            var timer=ui.CaptionAt(watch,"",70,32,170,18,OaTheme.Text,700);
            var rate=ui.CaptionAt(watch,"",232,32,81,15,Success,700,Middle);
            FlightKey(watch,"Вид на экипаж","LocateFixed",348,32,FramePilot,"Вернуть вид на скафандр   ·   C");
            var tips=ui.CaptionAt(page,"",W/2-382,H-105,764,16,null,600,Middle);
            tips.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            BuildWalkStick(c);
            onTelemetry+=()=>{
                if(!Outside || fieldKit!=bag)return;
                what.text=SuitStatus();
                bool flash=Time.unscaledTimeAsDouble<toastUntil && !string.IsNullOrEmpty(flightToast);
                text.text=flash?flightToast:"";
                if(flash!=notice.gameObject.activeSelf)notice.gameObject.SetActive(flash);
                homeLine.text=(c.space?"До люка   ":"До трапа   ")+c.Distance(SuitWorld).ToString("0.0")+" м"+
                    (c.space?"     /     Трос  32 м":NearestFlag!=null && flagRange<60?"    ·    Флаг "+NearestFlag.Title:"    ·    Курс к кораблю");
                timer.text="T+ "+FlightDuration(ContactFlight.Elapsed);
                rate.text=Clock.Paused?"Пауза":"1×";
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Play-Bold":"Icons/Pause");
                tips.text=!ui.Tips?"":c.space?"WASD   манёвр      Q / E   вниз и вверх      Shift   тормоз      F   к люку":
                    c.mode==SuitMode.Swim?"WASD   плыть      Shift   быстрее      F   к трапу      Мышь   обзор":
                        "WASD   идти      Shift   бег      Пробел   прыжок      F   к люку      Мышь   обзор";
            };
        }

        void FacePort()
        {
            var delta=(Excursion.space?SuitWorld.AtPort:SuitWorld.LadderEnd(out _))-Excursion.boots;
            if(math.lengthsq(delta)<.0025){FramePilot();return;}
            fieldKit.yaw=math.degrees(math.atan2(math.dot(delta,SuitWorld.Side),math.dot(delta,SuitWorld.Out)));
            fieldKit.pitch=Excursion.space?math.clamp(-math.degrees(math.asin(
                math.clamp(math.dot(math.normalize(delta),SuitWorld.Up),-1,1))),-48,78):9;
        }

        void BuildWalkStick(CrewExcursion c)
        {
            var pad=OaControls.Node(page,"Движение",19,H-201,426,182);
            ui.Image(pad,"Flight/BallBase",0,0,182,182);
            ui.Image(pad,"Flight/CompassRing",0,0,182,182);
            var knob=ui.Icon(pad,"Move",91,91,36,OaTheme.Text);
            var hit=ui.Hit(pad,"Двигаться",0,0,182,182,()=>{},null,"Тяни, чтобы двигаться. Можно также нажать WASD");
            var stick=walkStick=hit.gameObject.AddComponent<OaFlightStick>();
            stick.Enabled=()=>c.HandsFree;
            stick.Choose=()=>{};
            var n=ui.Panel(pad,192,6,222,72,Strip);
            ui.Icon(n,"Gauge",28,36,23,OaTheme.Focus);
            ui.CaptionAt(n,"СКОРОСТЬ",52,20,150,14,Secondary,600);
            var speed=ui.CaptionAt(n,"",52,47,160,20,OaTheme.Text,700);
            if(c.space)
            {
                ui.Button(pad,"Ниже",192,84,108,43,()=>Lift(-1),false,"ArrowDown",suitLift<0);
                ui.Button(pad,"Выше",306,84,108,43,()=>Lift(1),false,"ArrowUp",suitLift>0);
                ui.Button(pad,"Тормоз",192,133,222,43,()=>{
                    suitStop=!suitStop;suitLift=0;uiDirty=true;
                },false,"CirclePause",suitStop,"Погасить скорость относительно люка   ·   Shift");
            }
            else if(c.mode==SuitMode.Swim)
            {
                ui.Button(pad,"Плыть быстрее",192,84,222,43,()=>{suitRun=!suitRun;uiDirty=true;},
                    false,"ArrowUp",suitRun,"Ускориться в воде   ·   Shift");
                ui.Button(pad,"Вид на трап",192,133,222,43,FacePort,false,"Compass",false,
                    "Повернуть камеру к трапу");
            }
            else
            {
                ui.Button(pad,"Бег",192,84,108,43,()=>{suitRun=!suitRun;suitLow=false;uiDirty=true;},false,null,suitRun);
                ui.Button(pad,"Присесть",306,84,108,43,()=>{suitLow=!suitLow;suitRun=false;uiDirty=true;},false,null,suitLow);
                ui.Button(pad,"Прыжок",192,133,222,43,()=>PackJump(),false,"ArrowUpFromDot",false,"Пробел").interactable=c.CanWalk && c.mode==SuitMode.Walk;
            }
            var home=knob.rectTransform.anchoredPosition;
            onInstrument+=()=>{
                if(stick)knob.rectTransform.anchoredPosition=home+stick.Thumb*44;
            };
            onTelemetry+=()=>speed.text=c.Speed(SuitWorld).ToString("0.00")+" м/с";
        }

        void Lift(int direction)
        {
            suitLift=suitLift==direction?0:direction;
            suitStop=false;uiDirty=true;
        }

        void FlagEditor()
        {
            ui.Image(page,null,0,0,W,H,new Color(.01f,.03f,.06f,.43f)).raycastTarget=true;
            var box=ui.Panel(page,W*.5f-254,H*.5f-135,508,270);
            ui.Icon(box,"Flag",42,39,26,Warning);
            ui.CaptionAt(box,"Как назовём это место?",71,40,409,23,null,700);
            flagCaption=ui.Field(box,proposedName??"",24,86,460,false);
            flagCaption.characterLimit=32;
            flagCaption.gameObject.name="Название места";
            flagCaption.onValueChanged.AddListener(value=>proposedName=value);
            flagCaption.Select();
            flagCaption.ActivateInputField();
            ui.CaptionAt(box,"Координаты останутся в журнале экспедиции.",26,157,453,16,Secondary);
            ui.Button(box,"Отмена",24,193,142,52,CancelFlag);
            ui.Button(box,"Поставить флаг",176,193,308,52,ConfirmFlag,true,"Flag");
        }
    }
}

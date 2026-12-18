using System;
using System.Linq;
using UnityEngine;
using OrbitalApes.Planets;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool surfaceSpeed=true;

        void OrbitReadouts()
        {
            var orbit=ui.Panel(page,32,IsMap?121:168,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            ui.Icon(orbit,"Orbit",32,30);
            var sim=ContactFlight;
            ui.CaptionAt(orbit,sim.Motor.Released?"Орбита":"Перед стартом",53,30,254,18,null,700);
            if(!sim.Motor.Released)
            {
                var power=ui.Value(orbit,"Полная тяга",67,332);
                var ratio=ui.Value(orbit,"Тяга / вес",99,332);
                var status=ui.Value(orbit,"Отрыв",131,332);
                ui.Value(orbit,"Апоцентр",161,332).text="После старта";
                onTelemetry+=()=>{
                    double force=sim.Engine.Thrust(sim.Loads.Air.Pressure,1);
                    double lift=sim.Weight>0?force/sim.Weight:0;
                    power.text=$"{force*.001:N1} кН";
                    ratio.text=lift.ToString("F2");
                    status.text=lift>1?"Тяги достаточно":force<=0?"Нет двигателя":"Мало тяги";
                    status.color=lift>1?OaTheme.Text:Warning;
                };
                return;
            }
            var apo=ui.Value(orbit,"Апоцентр",67,332);
            var peri=ui.Value(orbit,"Перицентр",99,332);
            var ta=ui.Value(orbit,"До апоцентра",131,332);
            var tp=ui.Value(orbit,"До перицентра",161,332);
            double radius=Snapshot[earth].Body.Radius;
            string Km(double r)=>double.IsFinite(r)?$"{(r-radius)*.001:F2} км":"—";
            onTelemetry+=()=>{
                var path=sim.CurrentOrbit;
                apo.text=Km(path.Apoapsis);
                bool impact=path.Periapsis<radius;
                peri.text=impact?"Под поверхностью":Km(path.Periapsis);
                peri.color=impact?Warning:OaTheme.Text;
                double time=path.Alpha>0?ProbeFlight.TimeToApo(path):double.NaN;
                ta.text=FlightDuration(time);
                tp.text=impact?"—":FlightDuration((time+.5*path.Period)%path.Period);
            };
        }

        void FlightClock()
        {
            var clock=ui.Panel(page,W/2-209,H-96,418,64,"Panels/Panel-418x64-r32-747481-1");
            var pause=ui.Icon(clock,"Pause",33,32);
            ui.Hit(clock,"Pause",9,10,49,44,()=>Clock.Toggle(),null,"Пауза или продолжение полёта");
            var elapsed=ui.CaptionAt(clock,"",66,32,142,18,null,700);
            ui.Tool(clock,"Minus",229,32,()=>{if(Clock.Rate>1)Clock.Step(-1);else Clock.SetRate(0);},"Замедлить");
            var warp=ui.CaptionAt(clock,"",252,32,71,16,Lavender,700,Middle);
            ui.Tool(clock,"Plus",345,32,()=>Clock.Step(1),"Ускорить");
            ui.Tool(clock,"Icons/Flight/Clock",392,32,()=>Clock.SetRate(1),"Скорость 1×");
            onTelemetry+=()=>{
                var s=ContactFlight;
                if(s==null)return;
                elapsed.text="T+ "+FlightDuration(s.Elapsed);
                warp.text=FlightRateText;
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Common/Play-Bold":"Icons/Common/Pause");
            };
        }

        string FlightVessel(ProbeFlight s)=>s.Recovery.Detached?"Капсула":flightName??
            (s.Vehicle?.SatelliteBus==true && !s.Vehicle.Crewed?"Борт C0":s.Launch.Id);

        static string FlightPhase(ProbeFlight s)
        {
            if(s.Recovery.Phase!=ReturnPhase.None)return Stages[(int)s.Recovery.Phase];
            if(s.Stack?.Passive==true)return s.Motor.Released?"Спутник":"Испытания";
            if(!s.Motor.Released)return "На старте";
            return s.Motor.Phase switch {
                LaunchPhase.Hand=>"Ручной полёт",LaunchPhase.Climb=>"Набор высоты",LaunchPhase.Coast=>"Без тяги",
                LaunchPhase.Insert=>"Разгон",LaunchPhase.Orbit=>"На орбите",_=>"Прервано"};
        }

        void BuildFlight()
        {
            if(!IsMap && WatchingSection){BuildSectionView();return;}
            var s=ContactFlight;
            bool capsule=s.Recovery.Detached;
            bool returning=s.Recovery.Phase!=ReturnPhase.None;
            bool passive=s.Stack?.Passive==true;
            string vessel=FlightVessel(s);
            bool brief=FocusInterface && !IsMap;
            if(IsMap)
            {
                OrbitReadouts();
                ui.Button(page,"Следить за "+vessel+"    F",32,322,332,51,()=>ChooseProbe(choice,true),true,"LocateFixed");
                ui.Button(page,capsule?"К капсуле    M":"К ракете    M",32,382,332,51,WatchProbe);
                ui.Button(page,"Меню полёта",32,442,332,51,FlightMenu,false,"Menu");
                if(!returning && s.CanRecover && s.CanDrift)
                    ui.CaptionAt(page,"Золотая дуга   /   до входа",36,526,318,17,null,700);
                return;
            }

            FlightServices();
            if(s.Vehicle!=null)FieldBearing();
            bool separated=s.Debris.Count!=0;
            var mission=ui.Panel(page,32,28,332,68,"Panels/Panel-256x68-r34-747481-1");
            if(separated)
                ui.Tool(mission,"Unplug",252,34,()=>NextSection(1),"Проследить за отделёнными частями");
            if(s.Vehicle?.Crewed==false)ui.Icon(mission,"Orbit",34,34,32,Lavender);
            else ui.Image(mission,"Characters/Pilot",10,9,50,50);
            ui.CaptionAt(mission,vessel,72,23,separated?152:206,19,null,700);
            var phase=ui.CaptionAt(mission,"",72,47,separated?152:206,15,Secondary);
            ui.Tool(mission,"ChevronDown",300,34,MainMenu,"Главное меню   ·   F1");
            ui.Button(page,"Приборы",32,108,162,48,()=>{
                flightPanel=FlightPanel.None;ToggleDetail();
            },false,"Layers",!brief,"Параметры орбиты, двигателя и воздуха   ·   Ё");
            ui.Button(page,"Камера",202,108,162,48,()=>ShowFlightPanel(FlightPanel.Camera),false,
                "Icons/Flight/Camera",flightPanel==FlightPanel.Camera,"Масштаб, ракурс и центрирование   ·   C");
            if(flightPanel==FlightPanel.Camera)FlightCameraPanel(168);
            else
            {
                if(!brief){OrbitReadouts();AirReadouts(s);}
                if(capsule && s.Vehicle!=null)Waterline(s,brief?168:534);
                if(!brief && !returning && !passive && s.Vehicle!=null)TankReadouts(s);
            }
            FlightAltitude(s);
            if(!returning && s.CanRecover && s.CanDrift && flightPanel!=FlightPanel.Power)
                PlanPanel();
            if(!brief && !returning && !s.Motor.Released && s.Vehicle==null)
                ui.Button(page,"Полная миссия",W-364,114,332,50,RunRecoveryMission,false,"Orbit");
            if(capsule)CapsuleDeck(s);
            else if(!passive)EngineDeck(s,brief);
            FlightClock();
            FlightDirector(s,returning,passive,capsule);
            FlightLocator(s);
            if(flightPanel==FlightPanel.Assist && !returning)AssistPanel();
            FlightBanner(s);
            onTelemetry+=()=>phase.text=FlightPhase(s);
        }

        void FlightAltitude(ProbeFlight s)
        {
            var dock=ui.Panel(page,W/2-327,0,654,92,"Panels/Panel-654x92-Dock-r34-747481-1");
            Label Readout(int left,string icon,string key)
            {
                ui.Image(dock,"Controls/Control-34x34-r11",left,29,34,34);
                ui.Icon(dock,"Icons/Flight/"+icon,left+17,46,22,Lavender);
                ui.CaptionAt(dock,key,left+44,29,146,15,Secondary);
                return ui.CaptionAt(dock,"",left+44,56,146,21,null,700);
            }
            var altitude=Readout(26,"SeaLevel","Над морем");
            var height=Readout(247,"Terrain","Над землёй");
            var rise=Readout(457,"Rise","По вертикали");
            onTelemetry+=()=>{
                double climb=math.dot(s.Local.Velocity,math.normalizesafe(s.Local.Position));
                altitude.text=$"{s.Loads.Air.Altitude:N0} м";
                double clearance=math.max(0,s.Clearance);
                height.text=clearance<1000?$"{clearance:N1} м":$"{clearance:N0} м";
                rise.text=$"{climb:+0.0;-0.0;0} м/с";
                rise.color=climb< -8 && clearance<120?Warning:OaTheme.Text;
            };
        }

        void AirReadouts(ProbeFlight s)
        {
            var p=ui.Panel(page,32,364,332,158,"Panels/Panel-302x158-r18-747481-1");
            var pressure=ui.Value(p,"Напор",29,332);
            var mach=ui.Value(p,"Число Маха",62,332);
            var temp=ui.Value(p,"Обшивка",95,332);
            var horizontal=ui.Value(p,"По горизонту",128,332);
            onTelemetry+=()=>{
                var f=s.Loads;
                pressure.text=$"{f.Dynamic*.001:F2} кПа";
                mach.text=f.Air.Vacuum?"—":f.Mach.ToString("F2");
                temp.text=$"{s.AirState.Heat.Surface:F0} К";
                var up=math.normalizesafe(s.Local.Position);
                var v=s.Local.Velocity;
                horizontal.text=$"{math.length(v-up*math.dot(v,up)):F1} м/с";
            };
        }

        void Waterline(ProbeFlight s,float y)
        {
            var water=ui.Panel(page,32,y,332,88,CardArt);
            var depth=ui.Value(water,"Глубина воды",28,332);
            var draft=ui.Value(water,"Осадка",60,332);
            water.gameObject.SetActive(false);
            onTelemetry+=()=>{
                var r=s.Recovery;
                if(water.gameObject.activeSelf!=r.Water)water.gameObject.SetActive(r.Water);
                if(!r.Water)return;
                double bed=Ground.BedHeight(math.normalize(s.Local.Position));
                depth.text=double.IsFinite(bed)?$"{math.max(0,-bed):F1} м":"—";
                depth.color=bed>-1.5?Warning:OaTheme.Text;
                draft.text=r.Depth>0?$"{r.Depth:F2} м":"—";
            };
        }

        void TankReadouts(ProbeFlight s)
        {
            var p=ui.Panel(page,32,534,332,164,CardArt);
            ui.CaptionAt(p,"Запас по ступеням",20,26,294,17,null,700);
            int row=0;
            for(int i=s.StageIndex;i<s.Vehicle.Stages.Count && row<2;i++)
            {
                int bank=i;
                var hardware=s.Vehicle.Stages[bank];
                if(hardware.Passive || hardware.Capacity<=0 || hardware.ShellOnly)continue;
                var engines=hardware.Parts.Where(a=>a.Spec.Motor && !s.Vehicle.Stages.Skip(bank+1)
                    .Any(q=>q.Parts.Contains(a))).ToList();
                if(engines.Count==0)continue;
                bool mixed=engines.Any(part=>part.kind!=engines[0].kind);
                string title=mixed?"Блок "+s.Vehicle.Sequence.Number(hardware.ExitRow).ToString("00"):
                    engines.Count==1?engines[0].Spec.Code:engines[0].Spec.Code+" ×"+engines.Count;
                var amount=ui.Value(p,title,62+row*34,332);
                var gauge=ui.Meter(p,108,59+row*34,92,6,Lavender);
                row++;
                onTelemetry+=()=>{
                    var m=s.Motor;
                    if(m.Feed==null)return;
                    double kg=m.Feed.Supply(bank,m.Fuel);
                    gauge(kg/hardware.Capacity);
                    amount.text=$"{kg:N0} кг";
                    amount.color=kg==0?Warning:OaTheme.Text;
                };
            }
            var bankAngle=ui.Value(p,"Крен",133,332);
            onTelemetry+=()=>{
                var z=math.mul(math.transpose(s.State.Attitude),math.normalize(s.Working.Position));
                bankAngle.text=math.abs(z.z)>.99999?"—":$"{math.degrees(math.atan2(z.x,z.y)):F0}°";
            };
        }

        void FlightDirector(ProbeFlight s,bool returning,bool passive,bool capsule)
        {
            var nav=ui.Panel(page,32,H-244,414,212,"Panels/Panel-414x212-r28-747481-1");
            var reference=ui.CaptionAt(nav,"",214,24,154,15,Secondary);
            ui.Icon(nav,"ChevronDown",379,24,16,Secondary);
            ui.Hit(nav,"Velocity",208,5,193,58,()=>{surfaceSpeed=!surfaceSpeed;refreshAt=0;},null,
                "Скорость относительно земли или центра планеты");
            var speedText=ui.CaptionAt(nav,"",214,50,184,22,null,700);
            var attitude=ui.CaptionAt(nav,"",214,84,188,15);
            var power=ui.CaptionAt(nav,"",214,113,186,15,Secondary);
            var track=ui.Meter(nav,216,137,172,6,Accent);
            UnityEngine.UI.Slider lever=null;
            if(!passive && !returning)
            {
                lever=ui.Range(nav,"Заданная тяга",216,140,172,0,1,(float)s.Orders.Throttle);
                lever.onValueChanged.AddListener(value=>{
                    if(!LaunchLab || ContactFlight!=s || s.Recovery.Phase!=ReturnPhase.None || s.Wrecked)return;
                    var cmd=s.Orders;
                    if(s.Motor.Phase!=LaunchPhase.Hand)cmd.Ignition=s.Motor.Spool>.001;
                    cmd.Throttle=value;
                    s.Command(Snapshot,cmd);
                    refreshAt=0;
                });
            }
            Label assist;
            if(returning)assist=ui.CaptionAt(nav,"",214,180,182,15,Lavender,700,Middle);
            else
            {
                var control=ui.Button(nav,"SAS",212,158,182,40,()=>ShowFlightPanel(FlightPanel.Assist),
                    false,null,flightPanel==FlightPanel.Assist,"Стабилизация и ориентация аппарата   ·   Tab");
                assist=control.GetComponentInChildren<Label>();
            }
            Instrument(nav);
            onTelemetry+=()=>{
                var up=math.normalize(s.Working.Position);
                var east=math.normalizesafe(math.cross(Snapshot[earth].Rotation.Axes.c1,up));
                var north=math.cross(up,east);
                var nose=s.State.Attitude.c2;
                double z=math.clamp(math.dot(nose,up),-1,1);
                double pitch=math.degrees(math.asin(z));
                double heading=(360+math.round(math.degrees(math.atan2(math.dot(nose,east),math.dot(nose,north)))))%360;
                string bearing=math.abs(z)>.99999 || math.lengthsq(east)<.5?"—":$"{heading:000}°";
                reference.text=surfaceSpeed?"Поверхность":"Орбита";
                speedText.text=$"{math.length(surfaceSpeed?s.Local.Velocity:s.Working.Velocity):N1} м/с";
                attitude.text=$"Курс {bearing}    Нос {pitch:+0;-0;0}°";
                if(capsule)
                {
                    var r=s.Recovery;
                    power.text=$"{r.G:F1} g   /   пик {r.PeakG:F1} g";
                    track(r.G/10);
                    assist.text=$"{s.State.Kilograms:F0} кг   ·   {(r.Manual?"Вручную":"Авто")}";
                    return;
                }
                bool pilot=s.Motor.Phase==LaunchPhase.Hand;
                double request=pilot?s.Orders.Throttle:s.Motor.Spool;
                if(lever)lever.SetValueWithoutNotify((float)request);
                power.text=passive?$"Масса {s.Motor.Mass.Mass:N1} кг":$"Регулятор тяги    {request:P0}";
                track(passive?0:request);
                assist.text=returning?"Автовозврат":pilot?"Режим  ·  "+AssistName(s.Orders.Assist):"Автопилот";
            };
        }

        void FlightBanner(ProbeFlight s)
        {
            var banner=ui.Panel(page,W/2-322,H-158,644,46,Strip);
            var hint=ui.CaptionAt(banner,"",10,23,624,16,OaTheme.Text,600,Middle);
            onTelemetry+=()=>{
                var r=s.Recovery;
                string message=s.SurfaceBlocked?"Пауза  ·  ожидается физическая поверхность":
                    r.Phase==ReturnPhase.Failed?"Капсула потеряна":
                    r.Detached && r.Request?"Условия небезопасны. Раскрытие отложено.":
                    r.Detached && r.G>5?$"Перегрузка   {r.G:F1} g   /   {r.Overload:F1} с":flightNote;
                bool warn=!string.IsNullOrEmpty(message);
                message??=LaunchCaption;
                if(Time.unscaledTimeAsDouble<toastUntil)message??=flightToast;
                if(message==null && ui.Tips && !cameraLearned && !s.Motor.Released &&
                    flightPanel==FlightPanel.None && Time.unscaledTimeAsDouble<cameraHintUntil)
                    message=s.Vehicle==null?"Потяни мышью для обзора   ·   Колесо меняет масштаб":
                        "Потяни для обзора    ·    Правый клик по детали для управления";
                bool show=!string.IsNullOrEmpty(message);
                if(banner.gameObject.activeSelf!=show)banner.gameObject.SetActive(show);
                if(show){hint.text=message;hint.color=warn?Warning:Secondary;}
            };
        }

        static readonly string[] Stages={"","Разворот","Торможение","Отсечка","К атмосфере","Вход","Снижение","Контакт","Посадка успешна","На плаву","Авария"};
        static readonly string[] Silk={"Уложен","Вытяжка","Наполнение","Раскрыт","Надрыв","Отрыв","Сброшен"};
        void PlanPanel()
        {
            float top=Payload==null?108:168;
            var plan=ui.Panel(page,W-364,top,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            var burn=ui.Value(plan,"ПЦ / Δv",27,332);
            var entry=ui.Value(plan,"Вход",59,332);
            var loc=ui.Value(plan,"Ш / Д",91,332);
            var site=ui.Value(plan,"Посадка ≈",123,332);
            var contact=ui.Value(plan,"Спуск",155,332);
            ui.Button(page,"−5 км",W-364,top+196,78,46,()=>returnPeri=math.max(-80000,returnPeri-5000));
            ui.Button(page,"+5 км",W-282,top+196,78,46,()=>returnPeri=math.min(50000,returnPeri+5000));
            ui.Button(page,"Вернуться",W-200,top+196,168,46,StartReturn,false);
            string Coordinates(double3 v)
            {
                var uv=PlanetAtlas.UV(v);
                return $"{90-180*uv.y:F1}°   {360*uv.x-180:F1}°";
            }
            double next=-1,last=0;
            onTelemetry+=()=>{
                var s=ContactFlight;
                if(s.Elapsed<next && last==returnPeri) return;
                next=s.Elapsed+2;last=returnPeri;
                var f=new ReturnForecast(s,Snapshot[earth].Body,returnPeri,ForecastLevel.Recovery);
                burn.text=$"{returnPeri/1000:F0} км / {f.Delta:F1} м/с";
                entry.text=$"{f.EntryTime:F0} с • {f.EntrySpeed:F0} м/с";
                loc.text=Coordinates(f.Entry);
                site.text=f.Valid?Coordinates(f.Site):"Нет оценки";
                contact.text=f.Valid?$"{f.TouchTime:F0} с • {f.TouchSpeed:F1} м/с":"—";
            };
        }

        void Instrument(RectTransform p)
        {
            ui.Image(p,"Navball/Base",14,14,184,184);
            var horizon=OaControls.Node(p,"Horizon",27,27,158,158).gameObject.AddComponent<OaHorizon>();
            var flight=ContactFlight;
            horizon.raycastTarget=flight.Recovery.Phase==ReturnPhase.None;
            var stick=flightStick=horizon.gameObject.AddComponent<OaFlightStick>();
            stick.Enabled=()=>flight.Motor.Phase==LaunchPhase.Hand && flight.Orders.Assist==Sas.Manual &&
                !flight.Wrecked && flight.Recovery.Phase==ReturnPhase.None;
            stick.Choose=()=>ShowFlightPanel(FlightPanel.Assist);
            foreach(string k in new[]{"Ticks","Glass","Trim","Pointer"}) ui.Image(p,"Navball/"+k,14,14,184,184);
            string[] keys={"Prograde","Retrograde","Normal","AntiNormal","RadialOut","RadialIn"};
            var marks=Array.ConvertAll(keys,k=>ui.Image(p,"Markers/"+k,0,0,23,23));
            ui.Image(p,"Navball/Reticle",14,14,184,184);
            var thumb=ui.Icon(p,"LocateFixed",106,106,22,OaTheme.Focus);
            onInstrument=()=>{
                var s=ContactFlight;
                thumb.enabled=stick.Thumb!=Vector2.zero && stick.Enabled();
                if(thumb.enabled)thumb.rectTransform.anchoredPosition=new Vector2(95,-95)+stick.Thumb*65;
                var inv=math.transpose(s.State.Attitude);
                var up=math.normalize(s.Working.Position);
                var v=surfaceSpeed?math.mul(Snapshot[earth].Rotation.Axes,s.Local.Velocity):s.Working.Velocity;
                var normal=math.cross(up,v);
                var axes=Snapshot[earth].Rotation.Axes;
                var east=math.normalizesafe(math.cross(axes.c1,up),axes.c0);
                horizon.Set(math.mul(inv,up),math.mul(inv,math.cross(up,east)));
                for(int i=0;i<marks.Length;i++)
                {
                    var vector=i<2?v:i<4?normal:up;
                    var d=math.mul(inv,math.normalizesafe(vector))*(i%2==0?1:-1);
                    marks[i].enabled=d.z>=0 && (i<4?math.lengthsq(vector)>.04:d.z<.995);
                    marks[i].rectTransform.anchoredPosition=new Vector2(94.5f+(float)d.x*70,-94.5f+(float)d.y*70);
                }
            };
        }
    }
}

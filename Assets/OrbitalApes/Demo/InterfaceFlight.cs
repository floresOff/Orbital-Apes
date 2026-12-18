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
        void FlightStack(ProbeFlight sim)
        {
            bool released=sim.Motor.Released;
            if(sim.IsSatellite || sim.Vehicle.TestStand)
            {
                if(sim.IsSatellite && FocusInterface && Payload!=null)return;
                var guide=ui.Panel(page,32,FocusInterface?181:541,332,96,CardArt);
                ui.CaptionAt(guide,sim.IsSatellite?"Свободный полёт":"Испытания на столе",18,30,296,19,null,700);
                ui.CaptionAt(guide,Payload!=null?"N   ·   Связь, питание и приборы":"Двигатель не установлен",18,64,296,16,Secondary);
                return;
            }
            var sequence=sim.Vehicle.Sequence;
            int next=sim.NextEvent;
            float height=FocusInterface?(released && sim.CanRecover?188:142):Mathf.Clamp(H-800,192,270);
            var stage=ui.Panel(page,32,FocusInterface?181:541,332,height,CardArt);
            string step=next<0?"Финиш":$"Ступень   {sequence.Number(next):00}";
            ui.Button(stage,step,9,7,170,39,sim.Mode==PhysicsMode.Active?()=>OpenStageDesk(true):null,
                false,"Pencil",false,"Изменить оставшиеся команды    T");
            ui.Button(stage,stagingLocked?"Снять защиту":"Защитить",186,7,136,39,ToggleStagingLock,false,null,stagingLocked,
                "Защитить от ручного сброса    Alt + L");
            string Code(int i)=>string.Join(" + ",sequence[i].Select(p=>p.Spec.Code).Distinct());
            string action=next<0?"—":Code(next);
            if(action.Length>20)action=action.Substring(0,19)+"…";
            var trigger=ui.Button(stage,action+"    J",13,54,306,42,!stagingLocked && next>=0?AdvanceSequence:null,
                FocusInterface && !stagingLocked && next>=0 && (!released || sim.Motor.Waiting),
                !released || sim.Motor.Waiting?"Flame":"Unplug",false,"Выполнить один шаг    Пробел / J");
            if(FocusInterface && next>=0)
            {
                string name=!released?"Старт":string.Join(" + ",sequence[next].Select(SequenceTitle).Distinct());
                trigger.GetComponentInChildren<Label>().text=name+"    Пробел";
            }
            var status=ui.CaptionAt(stage,"",17,116,304,16,Secondary,600);
            int after=next<0?-1:sequence.After(next);
            if(height>=242 && after>=0)
                ui.CaptionAt(stage,$"Затем    {sequence.Number(after):00}    /    {Code(after)}",18,height-74,298,16,Secondary);
            if(sim.CanRecover && (released || !FocusInterface))
                ui.Button(stage,"Отделить кабину    Shift + J",13,height-50,306,39,released?()=>TriggerStage(true):null,false,"Umbrella");
            int count=Mathf.Clamp((int)((height-210)/30),0,2);
            for(int i=0;i<count && i+sim.StageIndex<sim.Vehicle.Stages.Count;i++)
            {
                int bank=sim.StageIndex+i;
                var hardware=sim.Vehicle.Stages[bank];
                if(hardware.Passive || hardware.Capacity<=0 || hardware.ShellOnly)continue;
                var engines=hardware.Parts.Where(p=>p.Spec.Motor && !sim.Vehicle.Stages.Skip(bank+1)
                    .Any(q=>q.Parts.Contains(p))).ToList();
                if(engines.Count==0)continue;
                bool mixed=engines.Any(p=>p.kind!=engines[0].kind);
                string title=mixed?"Блок "+sequence.Number(hardware.ExitRow).ToString("00"):
                    engines.Count==1?engines[0].Spec.Code:engines[0].Spec.Code+" ×"+engines.Count;
                var line=ui.CaptionAt(stage,title,17,144+i*29,88,16,null,700);
                var gauge=ui.Meter(stage,106,141+i*29,108,6,Lavender);
                var percent=ui.CaptionAt(stage,"",219,144+i*29,96,16,Secondary,600,Middle);
                onTelemetry+=()=>{
                    var m=sim.Motor;
                    if(m.Feed==null)return;
                    double kg=m.Feed.Supply(bank,m.Fuel);
                    gauge(kg/hardware.Capacity);
                    percent.text=$"{kg:N0} кг";
                    line.color=kg==0?Warning:m.Spool>.001 && engines.Exists(e=>m.Feed.Engines.Contains(e))?Success:Secondary;
                };
            }
            onTelemetry+=()=>{
                var m=sim.Motor;
                bool cut=next==sim.Stack.ExitRow && sim.HasNextStage;
                bool shroud=cut && sim.Stack.ShellOnly;
                bool dry=cut && !shroud && m.Feed.Supply(sim.StageIndex,m.Fuel)<=0;
                string mode=cut && sim.Stack.Automatic?"Автосброс":m.Feed.FeedingAcross?"Переток":"Подача";
                status.text=stagingLocked?"Ручной шаг закрыт   ·   Alt + L":!m.Released?(FocusInterface?"Зажигание    ·    "+action:"Пробел    ·    Старт"):
                    shroud?$"N2   ·   Напор   {sim.Loads.Dynamic:N0} Па":
                    m.Waiting?"Баллистика   ·   Ждём зажигания":
                    dry?"Блок пуст   ·   Пробел для сброса":
                    m.Fuel<=0?"Нет подачи   ·   Проверь ступень":$"{mode}    ·    Сопла    {(m.Spool>.001?m.Feed.Engines.Count:0)}";
                status.color=stagingLocked || m.Waiting || dry?Warning:Secondary;
            };
        }

        void OrbitReadouts(string vessel)
        {
            var orbit=ui.Panel(page,32,IsMap?121:113,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            ui.Icon(orbit,"Orbit",32,30);
            ui.CaptionAt(orbit,vessel+"    /    Орбита",53,30,254,18,null,700);
            var apo=ui.Value(orbit,"Апоцентр",67,332);
            var peri=ui.Value(orbit,"Перицентр",99,332);
            var ta=ui.Value(orbit,"До АЦ",131,332);
            var tp=ui.Value(orbit,"До ПЦ",161,332);
            double radius=Snapshot[earth].Body.Radius;
            string Km(double r)=>double.IsFinite(r)?$"{(r-radius)*.001:F2} км":"—";
            onTelemetry+=()=>{
                var path=ContactFlight.CurrentOrbit;
                apo.text=Km(path.Apoapsis);
                peri.text=Km(path.Periapsis);
                ta.text=path.Alpha>0?$"{ProbeFlight.TimeToApo(path):F1} с":"—";
                tp.text=path.Alpha>0?$"{(ProbeFlight.TimeToApo(path)+.5*path.Period)%path.Period:F1} с":"—";
            };
        }

        void FlightClock()
        {
            var clock=ui.Panel(page,W/2-209,H-96,418,64,"Panels/Panel-418x64-r32-747481-1");
            var pause=ui.Icon(clock,"Pause",33,32);
            ui.Hit(clock,"Pause",9,10,49,44,()=>Clock.Toggle());
            var elapsed=ui.CaptionAt(clock,"",66,32,142,18,null,700);
            ui.Tool(clock,"Minus",229,32,()=>Clock.Step(-1),"Замедлить");
            var warp=ui.CaptionAt(clock,"",252,32,71,16,Lavender,700,Middle);
            ui.Tool(clock,"Plus",345,32,()=>Clock.Step(1),"Ускорить");
            ui.Tool(clock,"Icons/Flight/Clock",392,32,()=>Clock.SetRate(1),"Скорость 1×");
            onTelemetry+=()=>{
                var s=ContactFlight;
                if(s==null)return;
                elapsed.text=$"T+ {s.Elapsed:F1} с";
                warp.text=ReplayRate??$"×{Clock.Rate}";
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Common/Play-Bold":"Icons/Common/Pause");
            };
        }

        void BuildFlight()
        {
            if(!IsMap && WatchingSection){BuildSectionView();return;}
            float x=W-364;
            bool capsule=ContactFlight.Recovery.Detached;
            bool returning=ContactFlight.Recovery.Phase!=ReturnPhase.None;
            bool bus=ContactFlight.Vehicle?.SatelliteBus==true && !ContactFlight.Vehicle.Crewed;
            bool passive=ContactFlight.Stack?.Passive==true;
            string vessel=capsule?"OA-C1":bus?"Борт C0":ContactFlight.Launch.Id;
            double radius=Snapshot[earth].Body.Radius;
            bool brief=FocusInterface && !IsMap;
            if(!brief)OrbitReadouts(vessel);
            if(IsMap)
            {
                ui.Button(page,"Следить за "+vessel+"    F",32,322,332,51,()=>ChooseProbe(choice,true),true,"LocateFixed");
                ui.Button(page,capsule?"К капсуле    M":"К ракете    M",32,382,332,51,WatchProbe);
                ui.Button(page,"Выйти из опыта",32,442,332,51,EndTrial);
                if(!returning && ContactFlight.CanRecover && ContactFlight.CanDrift)
                    ui.CaptionAt(page,"Золотая дуга   /   до входа",36,526,318,17,null,700);
                return;
            }

            if(Payload!=null)ResearchButton(passive);
            if(ContactFlight.Vehicle!=null)FieldBearing();
            bool separated=ContactFlight.Debris.Count!=0;
            var mission=ui.Panel(page,32,28,separated?332:256,68,"Panels/Panel-256x68-r34-747481-1");
            if(separated)
                ui.Tool(mission,"Unplug",285,34,()=>NextSection(1),"Отделённые части    [  ]");
            if(ContactFlight.Vehicle?.Crewed==false)ui.Icon(mission,"Orbit",34,34,32,Lavender);
            else ui.Image(mission,"Characters/Pilot",10,9,50,50);
            ui.CaptionAt(mission,vessel,72,23,146,19,null,700);
            var phase=ui.CaptionAt(mission,"",72,47,146,14,Secondary);
            if(brief)
            {
                ui.Button(page,"Приборы",32,110,162,50,ToggleDetail,false,"Layers",false,"Орбита, двигатель и воздух    Ё");
                ui.Button(page,"Камера   C",202,110,162,50,CycleShot,false,"Scan",false,shot.ToString());
            }
            else
            {
                ui.Button(page,"Камера    /    "+shot+"     C",32,482,332,47,CycleShot);
                ui.Tool(page,"Minus",separated?381:327,62,ToggleDetail,"Только главное    Ё");
            }
            ui.Tool(mission,"ChevronDown",228,34,MainMenu,"Меню   F1");
            var right=ui.Panel(page,W-334,28,302,56,"Panels/Panel-302x56-r18-747481-1");
            ui.Tool(right,"Save",32,28,SaveFlight,"Записать полёт");
            ui.Tool(right,"FolderOpen",91,28,()=>OpenWindow(Window.Load),"Загрузить полёт");
            ui.Tool(right,"Map",150,28,CentreTrial,"Карта   M");
            ui.Tool(right,"Settings",209,28,SettingsMenu,"Настройки");
            ui.Tool(right,"LogOut",268,28,Center!=null?ReturnToPort:EndTrial,Center!=null?"В космодром   Esc":"Покинуть опыт   Esc");

            var dock=ui.Panel(page,W/2-327,0,654,92,"Panels/Panel-654x92-Dock-r34-747481-1");
            Label Readout(int left,string icon,string key)
            {
                ui.Image(dock,"Controls/Control-34x34-r11",left,29,34,34);
                ui.Icon(dock,"Icons/Flight/"+icon,left+17,46,22,Lavender);
                ui.CaptionAt(dock,key,left+44,29,143,14,Secondary);
                return ui.CaptionAt(dock,"",left+44,56,143,21,null,700);
            }
            var altitude=Readout(26,"SeaLevel","Уровень моря");
            var height=Readout(255,"Terrain","Над землёй");
            var rise=Readout(467,"Rise","По вертикали");
            Label pressure=null,mach=null,temp=null,horizontal=null;
            if(!brief)
            {
                var air=ui.Panel(page,32,310,332,158,"Panels/Panel-302x158-r18-747481-1");
                pressure=ui.Value(air,"Напор",29,332);
                mach=ui.Value(air,"Число Маха",62,332);
                temp=ui.Value(air,"Обшивка",95,332);
                horizontal=ui.Value(air,"Горизонт.",128,332);

            }
            if(capsule && ContactFlight.Vehicle!=null)
            {
                var water=ui.Panel(page,32,brief?181:541,332,88,CardArt);
                var depth=ui.Value(water,"Глубина воды",28,332);
                var draft=ui.Value(water,"Осадка",60,332);
                water.gameObject.SetActive(false);
                onTelemetry+=()=>{
                    var s=ContactFlight;
                    var r=s.Recovery;
                    if(water.gameObject.activeSelf!=r.Water)water.gameObject.SetActive(r.Water);
                    if(!r.Water)return;
                    double bed=Ground.BedHeight(math.normalize(s.Local.Position));
                    depth.text=double.IsFinite(bed)?$"{math.max(0,-bed):F1} м":"—";
                    depth.color=bed>-1.5?Warning:OaTheme.Text;
                    draft.text=r.Depth>0?$"{r.Depth:F2} м":"—";
                };
            }
            if(!returning && ContactFlight.CanRecover && ContactFlight.CanDrift)PlanPanel();
            if(!returning && ContactFlight.Vehicle!=null)FlightStack(ContactFlight);
            if(!brief && !returning && !ContactFlight.Motor.Released && ContactFlight.Vehicle==null)
                ui.Button(page,"Полная миссия   /   AE0",x,114,332,50,RunRecoveryMission,true,"Orbit");
            bool smallEngine=brief && !capsule;
            var motor=ui.Panel(page,x,H-(smallEngine?284:334),332,smallEngine?134:184,
                brief?CardArt:"Panels/Panel-332x184-r20-9191FF-1.5");
            if(passive)motor.gameObject.SetActive(false);
            ui.Icon(motor,"Icons/Flight/Engine",33,30);
            var thrust=ui.CaptionAt(motor,"",59,30,258,17,null,700);
            ui.Rule(motor,20,57,292);
            var fuel=ui.Value(motor,capsule?"Аблятор":ContactFlight.Vehicle==null?"Топливо":"До смены тяги",77,332);
            var supply=ui.Meter(motor,21,92,290,5,Success);
            Label flow=null,mass=null,dv=null,remaining;
            if(smallEngine) remaining=ui.Value(motor,"До выработки",113,332);
            else
            {
                flow=ui.Value(motor,capsule?"Поток":"Расход",109,332);
                mass=ui.Value(motor,capsule?"Опоры":"Масса / TWR",138,332);
                dv=ui.Value(motor,capsule?"Корпус":"Запас Δv",164,332);
                var burn=ui.Panel(page,x,H-398,332,54,Strip);
                if(passive)burn.gameObject.SetActive(false);
                remaining=ui.Value(burn,capsule?"До контакта":"До выработки",27,332);
            }
            if(passive || capsule && ContactFlight.Recovery.PackMissing)
            {
                ui.Button(page,"Новый старт",x+169,H-78,163,46,Relaunch);
            }
            else if(capsule)
            {
                if(ContactFlight.NextEvent>=0)
                    ui.Button(page,stagingLocked?"Закрыто    Alt + L":"Автоматика P1    Пробел",x,H-136,332,50,
                        stagingLocked?ToggleStagingLock:AdvanceSequence,true,"Umbrella");
                else ui.Button(page,"Запрос купола    P",x,H-136,332,50,()=>ContactFlight.ChuteCommand(true,true),true);
                ui.Button(page,"Автовозврат",x,H-78,163,46,stagingLocked && ContactFlight.NextEvent>=0?null:()=>ContactFlight.ChuteCommand(false,false));
                ui.Button(page,"Новый старт",x+169,H-78,163,46,Relaunch);
            }
            else if(!returning)
            {
            ui.Button(page,"Двигатель   Z / X",x,H-136,332,50,()=>{
                var s=ContactFlight;
                if(s.Motor.Waiting){AdvanceSequence();return;}
                var o=s.Orders;
                o.Ignition=s.Motor.Spool<.001 && !o.Ignition;
                s.Command(Snapshot,o);
                Clock.SetRate(1);
            },!brief || ContactFlight.Vehicle==null || ContactFlight.Motor.Released && !ContactFlight.Motor.Waiting,"Flame");
            if(!brief || !ContactFlight.Motor.Released)
                    ui.Button(page,"Автостарт",x,H-78,163,46,AutoLaunch);
            ui.Button(page,"Новый старт",x+169,H-78,163,46,Relaunch);
            }
            FlightClock();
            var banner=ui.Panel(page,W/2-322,H-158,644,46,Strip);
            var hint=ui.CaptionAt(banner,"",10,23,624,16,OaTheme.Text,600,Middle);
            var nav=ui.Panel(page,32,H-244,414,212,"Panels/Panel-414x212-r28-747481-1");
            var reference=ui.CaptionAt(nav,"",214,29,184,15,Secondary);
            ui.Hit(nav,"Velocity",208,5,193,65,()=>surfaceSpeed=!surfaceSpeed,null,"Поверхность или орбита");
            var speedText=ui.CaptionAt(nav,"",214,57,184,22,null,700);
            var attitude=ui.CaptionAt(nav,"",214,91,188,15);
            var power=ui.CaptionAt(nav,"",214,124,186,15,Secondary);
            var throttle=ui.Meter(nav,214,144,179,6,Accent);
            var sas=ui.CaptionAt(nav,"",219,179,177,15,Lavender,700,Middle);
            ui.Hit(nav,"SAS",214,159,182,40,()=>{
                var s=ContactFlight;
                if(returning) return;
                var o=s.Orders;
                o.Assist=(Sas)(((int)o.Assist+1)%7);
                o.Hold=s.State.Attitude;
                s.Command(Snapshot,o);
            },null,"Стабилизация   Tab");
            Instrument(nav);
            onTelemetry+=()=>{
                var s=ContactFlight;
                var m=s.Motor;
                var f=s.Loads;
                var up=math.normalize(s.Working.Position);
                var east=math.normalizesafe(math.cross(Snapshot[earth].Rotation.Axes.c1,up));
                var north=math.cross(up,east);
                var nose=s.State.Attitude.c2;
                double heading=(360+math.degrees(math.atan2(math.dot(nose,east),math.dot(nose,north))))%360;
                var zenith=math.mul(math.transpose(s.State.Attitude),up);
                double pitch=math.degrees(math.asin(math.clamp(zenith.z,-1,1)));
                var v=s.Working.Velocity;
                double climb=math.dot(v,up);
                phase.text=passive?m.Released?"Спутник":"На столе":returning?Stages[(int)s.Recovery.Phase]:Missions[(int)m.Phase];
                altitude.text=$"{f.Air.Altitude:N0} м";
                height.text=$"{math.max(0,s.Clearance):N1} м";
                rise.text=$"{climb:+0.0;-0.0;0} м/с";
                if(!brief)
                {
                    pressure.text=$"{f.Dynamic*.001:F2} кПа";
                    mach.text=f.Air.Vacuum?"—":f.Mach.ToString("F2");
                    temp.text=$"{s.AirState.Heat.Surface:F0} К";
                    var groundV=s.Local.Velocity;
                    horizontal.text=$"{math.length(groundV-math.normalize(s.Local.Position)*climb):F1} м/с";
                }
                thrust.text=$"{(m.Spool>.001?"Работает":"Выключен")}   /   {s.Thrust*.001:F1} кН";
                supply(s.FuelCapacity>0?m.Fuel/s.FuelCapacity:0);
                fuel.text=$"{m.Fuel:N1} кг";
                if(!smallEngine)
                {
                    flow.text=$"{m.Spool*s.Engine.Flow:F1} кг/с";
                    mass.text=$"{m.Mass.Mass*.001:F2} т / {s.Thrust/s.Weight:F2}";
                    dv.text=$"{s.AvailableDeltaV(f.Air.Pressure):F0} м/с";
                }
                remaining.text=m.Spool<.001?"—":$"{m.Fuel/(m.Spool*s.Engine.Flow):F1} с";
                reference.text=surfaceSpeed?"Поверхностная":"Орбитальная";
                speedText.text=$"{math.length(surfaceSpeed?s.Local.Velocity:v):N1} м/с";
                double bank=math.abs(zenith.z)>.99999999?0:math.degrees(math.atan2(zenith.x,zenith.y));
                attitude.text=$"К {heading:000}°   Т {pitch:F0}°   Кр {bank:F0}°";
                power.text=passive?$"Масса {m.Mass.Mass:N1} кг":$"РУД {s.Orders.Throttle:P0}    Тяга {m.Spool:P0}";
                throttle(m.Spool);
                sas.text="SAS  /  "+(m.Phase==LaunchPhase.Hand?s.Orders.Assist.ToString():"AUTO");
                var recovery=s.Recovery;
                bool danger=s.SurfaceBlocked || capsule && (recovery.Request || recovery.G>5 || recovery.Phase==ReturnPhase.Failed);
                bool warn=danger || !string.IsNullOrEmpty(flightNote);
                bool show=!brief || warn || !string.IsNullOrEmpty(LaunchCaption);
                if(banner.gameObject.activeSelf!=show)banner.gameObject.SetActive(show);
                if(show)
                {
                    hint.color=warn?Warning:OaTheme.Text;
                    hint.text=LaunchCaption??flightNote??(s.Vehicle==null?"WS / AD / QE    Оси      Tab    SAS      Стрелки    РУД      M    Карта":
                    "Пробел   Ступень      T   Очередь      Ctrl + Пробел   Пауза      M   Карта");
                    if(returning && flightNote==null)hint.text=LaunchCaption??$"{phase.text}    /    {s.Mode}    •    ПЦ {(s.CurrentOrbit.Periapsis-radius)/1000:F1} км";
                    if(s.SurfaceBlocked)hint.text="Пауза  /  ожидается физическая поверхность";
                }
                if(!capsule) return;
                var r=s.Recovery;
                thrust.text=r.PackMissing?"Без парашюта":$"{Silk[(int)r.Drogue.Stage]}   /   {Silk[(int)r.Main.Stage]}";
                supply(r.Shield/18);
                fuel.text=$"{r.Shield:F2} кг";
                flow.text=$"{f.Flux/1000:F1} кВт/м²";
                mass.text=r.Depth>0?(s.Vehicle!=null?"На воде":$"Вода  {r.Depth:F2} м"):$"{r.Feet} / 4";
                dv.text=$"{1-r.Hull.Damage:P1}";
                remaining.text=r.ImpactImpulse>0?"Контакт":climb<-.1?$"≈ {s.Clearance/-climb:F0} с":"—";
                power.text=$"{r.G:F1} g   /   пик {r.PeakG:F1} g";
                throttle(r.G/10);
                sas.text=$"{s.State.Kilograms:F1} кг   •   {(r.Manual?"РУЧ":"АВТО")}";
                if(s.SurfaceBlocked)return;
                if(r.Phase==ReturnPhase.Failed)hint.text="Капсула потеряна";
                else if(r.Request)hint.text="Условия небезопасны   /   запрос отложен";
                else if(r.G>5)hint.text=$"Перегрузка   {r.G:F1} g   /   {r.Overload:F1} с";
                else if(!brief && flightNote==null && LaunchCaption==null)
                    hint.text=$"{phase.text}   •   {s.Mode}   /   нагрузка >5 g   {r.Overload:F1} с";
            };
        }

        static readonly string[] Stages={"","Разворот","Торможение","Отсечка","К атмосфере","Вход","Снижение","Контакт","Посадка успешна","На плаву","Авария"};
        static readonly string[] Silk={"Уложен","Вытяжка","Наполнение","Раскрыт","Надрыв","Отрыв","Сброшен"};
        void PlanPanel()
        {
            var plan=ui.Panel(page,W-364,108,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            var burn=ui.Value(plan,"ПЦ / Δv",27,332);
            var entry=ui.Value(plan,"Вход",59,332);
            var loc=ui.Value(plan,"Ш / Д",91,332);
            var site=ui.Value(plan,"Посадка ≈",123,332);
            var contact=ui.Value(plan,"Спуск",155,332);
            ui.Button(page,"−5 км",W-364,305,78,46,()=>returnPeri=math.max(-80000,returnPeri-5000));
            ui.Button(page,"+5 км",W-282,305,78,46,()=>returnPeri=math.min(50000,returnPeri+5000));
            ui.Button(page,"Возврат   B",W-200,305,168,46,StartReturn,true);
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
            horizon.raycastTarget=false;
            foreach(string k in new[]{"Ticks","Glass","Trim","Pointer"}) ui.Image(p,"Navball/"+k,14,14,184,184);
            string[] keys={"Prograde","Retrograde","Normal","AntiNormal","RadialOut","RadialIn"};
            var marks=Array.ConvertAll(keys,k=>ui.Image(p,"Markers/"+k,0,0,23,23));
            ui.Image(p,"Navball/Reticle",14,14,184,184);
            onInstrument=()=>{
                var s=ContactFlight;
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

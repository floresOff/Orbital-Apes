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
        bool surfaceSpeed=true,manualSpeedReference;

        void FollowFlightReference(ProbeFlight s)
        {
            if(manualSpeedReference || surfaceSpeed!=s.Loads.Air.Vacuum)return;
            surfaceSpeed=!s.Loads.Air.Vacuum;
            refreshAt=0;
        }

        void OrbitReadouts(FlightTool tool=null)
        {
            var orbit=tool?.Body??ui.Panel(page,32,121,332,184,Sheet);
            var sim=ContactFlight;
            if(tool==null)
            {
                ui.Icon(orbit,"Orbit",32,30);
                ui.CaptionAt(orbit,sim.Motor.Released?"Орбита":"Перед стартом",53,30,254,18,null,700);
            }
            void Subscribe(Action update)
            {
                if(tool!=null)tool.Update+=update;
                else onTelemetry+=update;
            }
            if(!sim.Motor.Released)
            {
                var power=ui.Value(orbit,"Полная тяга",67,332);
                var ratio=ui.Value(orbit,"Тяга / вес",99,332);
                var status=ui.Value(orbit,"Отрыв",131,332);
                ui.Value(orbit,"Апоцентр",161,332).text="После старта";
                Subscribe(()=>{
                    double force=sim.Engine.Thrust(sim.Loads.Air.Pressure,1);
                    double lift=sim.Weight>0?force/sim.Weight:0;
                    power.text=$"{force*.001:N1} кН";
                    ratio.text=lift.ToString("F2");
                    status.text=lift>1?"Тяги достаточно":force<=0?"Нет двигателя":"Мало тяги";
                    status.color=lift>1?OaTheme.Text:Warning;
                    tool?.Window.Summary("Тяга / вес    "+ratio.text);
                });
                return;
            }
            var apo=ui.Value(orbit,"Апоцентр",67,332,"Apoapsis");
            var peri=ui.Value(orbit,"Перицентр",99,332,"Periapsis");
            var ta=ui.Value(orbit,"До апоцентра",131,332);
            var tp=ui.Value(orbit,"До перицентра",161,332);
            double radius=Snapshot[earth].Body.Radius;
            string Km(double r)=>double.IsFinite(r)?$"{(r-radius)*.001:F2} км":"—";
            Subscribe(()=>{
                var path=sim.CurrentOrbit;
                apo.text=Km(path.Apoapsis);
                bool impact=path.Periapsis<radius;
                peri.text=impact?"Под поверхностью":Km(path.Periapsis);
                peri.color=impact?Warning:OaTheme.Text;
                double time=path.Alpha>0?ProbeFlight.TimeToApo(path):double.NaN;
                ta.text=FlightDuration(time);
                tp.text=impact?"—":FlightDuration((time+.5*path.Period)%path.Period);
                tool?.Window.Summary("Ап    "+apo.text);
            });
        }

        // Use the physical flight limit before setting a rate, including the
        // existing coast-to-rails transition. Physics remains the final authority.
        int ReachableWarp()
        {
            var s=ContactFlight;
            return !s.SurfaceBlocked && s.CanDrift?ProbeFlight.RailsLaunchLimit:s.LaunchLimit;
        }

        void SetFlightWarp(int rate)
        {
            if(!LaunchLab || ContactFlight==null)return;
            int ceiling=ReachableWarp();
            if(rate<0 || rate>ceiling)
            {
                FlightMessage($"Сейчас доступно до {ceiling}×");
                return;
            }
            Clock.SetRate(rate);
            refreshAt=0;
        }

        void ToggleClockControl()
        {
            if(!LaunchLab){Clock.Toggle();return;}
            if(!Clock.Paused)SetFlightWarp(0);
            else SetFlightWarp(Clock.ResumeRate>0 && Clock.ResumeRate<=ReachableWarp()?Clock.ResumeRate:1);
        }

        void StepClockControl(int direction)
        {
            if(!LaunchLab){Clock.Step(direction);return;}
            int current=Clock.Rate;
            int next=direction>0?current:0;
            foreach(int rate in SimulationClock.ForwardRates)
            {
                if(rate>current){if(direction>0)next=rate;break;}
                if(direction<0 && rate<current)next=rate;
            }
            SetFlightWarp(next);
        }

        void FlightClock()
        {
            // Reserve the bottom row for time. No popover can cover SAS or the stage button.
            var rates=SimulationClock.ForwardRates.TakeWhile(x=>x<=ProbeFlight.RailsLaunchLimit).ToArray();
            const float stride=49;
            float width=360+stride*rates.Length;
            var clock=ui.Panel(page,Mathf.Max(556,(W-width)*.5f),H-96,width,68,Strip);
            clock.name="Шкала времени";
            var pause=ui.Icon(clock,"Pause",33,34,28,OaTheme.Focus);
            ui.Hit(clock,"Pause",5,6,56,56,ToggleClockControl,null,"Пауза или продолжение полёта");
            ui.Image(clock,null,63,12,1,44,Line);
            var elapsed=ui.CaptionAt(clock,"",78,22,171,18,null,700);
            var warp=ui.CaptionAt(clock,"",78,47,83,16,Lavender,700);
            var cap=ui.CaptionAt(clock,"",162,47,87,14,Secondary,600,TextAnchor.MiddleRight);
            ui.Image(clock,null,258,12,1,44,Line);
            ui.Tool(clock,"Minus",283,34,()=>StepClockControl(-1),"Замедлить на один шаг");
            ui.Tool(clock,"Plus",width-26,34,()=>StepClockControl(1),"Ускорить на один шаг");
            var options=new UnityEngine.UI.Button[rates.Length];
            var ticks=new UnityEngine.UI.Image[rates.Length];
            var names=new Label[rates.Length];
            for(int i=0;i<rates.Length;i++)
            {
                int rate=rates[i];
                float x=307+i*stride;
                options[i]=ui.Hit(clock,"Скорость "+rate,x,6,stride-1,56,()=>SetFlightWarp(rate),
                    liveHelp:()=>rate>ReachableWarp()?FlightLimitReason():
                        rate==1?"Вернуть обычную скорость времени":"Ускорить время в "+rate+" раз");
                ticks[i]=ui.Icon(clock,"ChevronRight-Bold",x+24,22,25);
                names[i]=ui.CaptionAt(clock,rate.ToString(),x,47,stride-1,14,Secondary,600,Middle);
            }
            onTelemetry+=()=>{
                var s=ContactFlight;
                if(s==null)return;
                elapsed.text="T+ "+FlightDuration(s.Elapsed);
                warp.text=FlightRateText;
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Common/Play-Bold":"Icons/Common/Pause");
                int limit=ReachableWarp();
                cap.text=limit==0?"Стоп":$"до {limit}×";
                for(int i=0;i<rates.Length;i++)
                {
                    bool allowed=rates[i]<=limit;
                    options[i].interactable=allowed;
                    ticks[i].color=rates[i]<=Clock.Rate?OaTheme.Focus:allowed?Secondary:Line;
                    names[i].color=rates[i]==Clock.Rate?OaTheme.Focus:allowed?OaTheme.Text:Disabled;
                }
            };
        }

        string FlightLimitReason()
        {
            var s=ContactFlight;
            int limit=ReachableWarp();
            if(limit==0)return "Пауза у поверхности";
            if(!s.Motor.Released)return "На старте только 1×";
            if(s.Recovery.Phase!=ReturnPhase.None)return $"Возвращение   ·   до {limit}×";
            if(!s.Loads.Air.Vacuum)return $"В атмосфере   ·   до {limit}×";
            return limit==ProbeFlight.RailsLaunchLimit?$"По орбите   ·   до {limit}×":$"Активный полёт   ·   до {limit}×";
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
                FlightDirector(s,returning,passive,capsule);
                ui.Button(page,"Следить за "+vessel,32,322,332,51,()=>ChooseProbe(choice,true),true,
                    "LocateFixed",false,"В центр карты   ·   F").name="Следить за "+vessel+"    F";
                ui.Button(page,"Меню полёта",32,382,332,51,FlightMenu,false,"Menu");
                if(!returning && s.CanRecover && s.CanDrift)
                    ui.CaptionAt(page,"Золотая дуга   /   до входа",36,466,318,17,null,700);
                return;
            }

            FlightServices();
            if(s.Vehicle!=null)FieldBearing();
            bool separated=s.Debris.Count!=0;
            var mission=ui.Panel(page,32,28,332,68,Strip);
            if(separated)
                ui.Tool(mission,"Unplug",252,34,()=>NextSection(1),"Проследить за отделёнными частями",OaSymbols.Separation);
            if(s.Vehicle?.Crewed==false)ui.Icon(mission,"Cpu",34,34,32,Lavender);
            else ui.Image(mission,"Pictures/chip",10,9,50,50);
            ui.CaptionAt(mission,vessel,72,23,separated?152:206,19,null,700);
            var phase=ui.CaptionAt(mission,"",72,47,separated?152:206,15,Secondary);
            ui.Tool(mission,"ChevronDown",300,34,MainMenu,"Главное меню   ·   F1");
            var readouts=ui.Button(page,"Приборы",32,108,162,48,()=>ToggleTool(instruments),false,
                "Gauge",false,"Орбита, запас по ступеням и воздух");
            ToolIndicator(readouts.transform,instruments);
            var camera=ui.Button(page,"Камера",202,108,162,48,()=>ToggleTool(cameraTool),false,
                "Icons/Flight/Camera",false,"Масштаб, ракурс и центрирование   ·   C");
            ToolIndicator(camera.transform,cameraTool);
            firstCommandTop=H-338;
            if(capsule && s.Vehicle!=null)Waterline(s,168);
            if(OfferReturn)ReturnShortcut();
            if(!brief && !returning && !s.Motor.Released && s.Vehicle==null)
                ui.Button(page,"Полная миссия",W-364,114,332,50,RunRecoveryMission,false,"Orbit");
            if(capsule)CapsuleDeck(s);
            else if(!passive)EngineDeck(s,brief);
            FlightClock();
            FlightDirector(s,returning,passive,capsule);
            FlightLocator(s);
            FlightBanner(s);
            onTelemetry+=()=>phase.text=FlightPhase(s);
        }

        void InstrumentReadouts(FlightTool tool,ProbeFlight s)
        {
            OrbitReadouts(tool);
            ui.Rule(tool.Body,16,180,300);
            AirReadouts(tool,s);
            bool details=s.Vehicle!=null && s.Recovery.Phase==ReturnPhase.None && s.Stack?.Passive!=true;
            if(details)TankReadouts(tool,s);
            tool.Window.SetHeight(details?445:315);
        }

        void AirReadouts(FlightTool tool,ProbeFlight s)
        {
            var p=OaControls.Node(tool.Body,"Воздух",0,180,332,135);
            var pressure=ui.Value(p,"Напор",19,332);
            var mach=ui.Value(p,"Число Маха",49,332);
            var temp=ui.Value(p,"Обшивка",79,332);
            var horizontal=ui.Value(p,"По горизонту",109,332);
            tool.Update+=()=>{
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

        void TankReadouts(FlightTool tool,ProbeFlight s)
        {
            var p=OaControls.Node(tool.Body,"Топливо",0,308,332,137);
            ui.Rule(p,16,0,300);
            ui.CaptionAt(p,"Запас по ступеням",20,20,294,17,null,700);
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
                var amount=ui.Value(p,title,49+row*30,332);
                var gauge=ui.Meter(p,108,46+row*30,92,6,Lavender);
                row++;
                tool.Update+=()=>{
                    var m=s.Motor;
                    if(m.Feed==null)return;
                    double kg=m.Feed.Supply(bank,m.Fuel);
                    gauge(kg/hardware.Capacity);
                    amount.text=$"{kg:N0} кг";
                    amount.color=kg==0?Warning:OaTheme.Text;
                };
            }
            var bankAngle=ui.Value(p,"Крен",110,332);
            tool.Update+=()=>{
                var z=math.mul(math.transpose(s.State.Attitude),math.normalize(s.Working.Position));
                bankAngle.text=math.abs(z.z)>.99999?"—":$"{math.degrees(math.atan2(z.x,z.y)):F0}°";
            };
        }

        bool terrainDatum=true;

        static string ReadDistance(double metres)
        {
            if(!double.IsFinite(metres))return "—";
            if(Math.Abs(metres)>=1000000)return $"{metres*.001:N0} км";
            if(Math.Abs(metres)>=10000)return $"{metres*.001:N2} км";
            return Math.Abs(metres)<100?$"{metres:N1} м":$"{metres:N0} м";
        }

        // All readings consume the same flight snapshot. The lower row changes job as
        // the vehicle leaves the clamps, enters free flight and descends under canopy.
        // Linear time-to-ground at orbital speed is misleading. During coast
        // use the actual crossing. Only extrapolate the last, supported descent.
        string DescentReadout(ProbeFlight s,double vertical)
        {
            var r=s.Recovery;
            if(r.Phase==ReturnPhase.Failed)return "Авария";
            if(r.Success || r.ImpactImpulse>0)return r.Water?"Приводнение":"Контакт";
            if(r.Phase==ReturnPhase.Coast)
            {
                var body=Snapshot[s.State.Primary].Body;
                double rim=body.Radius+AtmosphereProfile.For(body.Id).Top;
                double dt=s.CurrentOrbit.Crossing(rim,false);
                return double.IsFinite(dt) && dt>=0?"До входа   "+FlightDuration(dt):"Вне атмосферы";
            }
            if(r.Main.Stage==Fabric.Open && r.Main.Fill>.98 && vertical<-.1)
                return "До земли ≈ "+FlightDuration(math.max(0,s.Clearance)/-vertical);
            if(r.Main.Active || r.Drogue.Active)
                return "Купол   "+(r.Main.Active?r.Main.Fill:r.Drogue.Fill).ToString("P0");
            return s.Loads.Air.Vacuum?"Вне атмосферы":$"Число Маха   {s.Loads.Mach:N2}";
        }

        void TrajectoryStrip(RectTransform parent,ProbeFlight s,bool capsule,bool passive)
        {
            var strip=ui.Panel(parent,0,292,520,46,Strip);
            ui.Icon(strip,capsule?"Icons/Flight/Descend":s.Motor.Released?"Apoapsis":"Icons/Flight/Engine",23,23,21);
            var what=ui.CaptionAt(strip,"",45,23,88,15,Secondary);
            var value=ui.CaptionAt(strip,"",129,23,119,19,null,700,TextAnchor.MiddleRight);
            ui.Image(strip,null,263,9,1,28,Line);
            var other=ui.CaptionAt(strip,"",280,23,222,16,null,600,TextAnchor.MiddleRight);
            if(!s.Motor.Released && !capsule)
            {
                what.text=passive?"Масса":"Тяга / вес";
                onTelemetry+=()=>{
                    var ratio=s.Weight>0?s.Engine.Thrust(s.Loads.Air.Pressure,1)/s.Weight:0;
                    value.text=passive?$"{s.State.Kilograms:N0} кг":ratio.ToString("F2");
                    value.color=passive?OaTheme.Text:ratio>1?OaTheme.Focus:Warning;
                    other.text=passive?"Статические испытания":ratio>1?"Хватит для отрыва":"Мало тяги для отрыва";
                };
                return;
            }
            if(capsule)
            {
                what.text="Снос";
                onTelemetry+=()=>{
                    var up=math.normalizesafe(s.Local.Position);
                    var v=s.Local.Velocity;
                    double vz=math.dot(v,up);
                    value.text=$"{math.length(v-up*vz):N1} м/с";
                    other.text=DescentReadout(s,vz);
                };
                return;
            }
            what.text="Апоцентр";
            var periMark=ui.Icon(strip,"Periapsis",289,23,20,Secondary);
            ui.Hit(strip,"Орбитальные данные",0,0,520,46,()=>ToggleTool(instruments),null,
                "Открыть приборы. Оценка орбиты без дальнейшей тяги и сопротивления.");
            onTelemetry+=()=>{
                var arc=s.CurrentOrbit;
                double r=Snapshot[s.State.Primary].Body.Radius;
                double t=ProbeFlight.TimeToApo(arc);
                bool down=math.dot(s.Working.Position,s.Working.Velocity)<0;
                bool impact=arc.Periapsis<r;
                periMark.enabled=!impact;
                value.text=arc.Alpha<=0?"Уход":ReadDistance(arc.Apoapsis-r);
                value.color=OaTheme.Focus;
                other.text=!impact?"Перицентр   "+ReadDistance(arc.Periapsis-r):
                    arc.Alpha<=0?"Открытая траектория":down?"Снижение":"До него   "+FlightDuration(t);
            };
        }

        void FlightDirector(ProbeFlight s,bool returning,bool passive,bool capsule)
        {
            const float size=338;
            float factor=IsMap?.81f:1;
            var nav=OaControls.Node(page,"Блок ориентации",24,H-(IsMap?68:24)-size*factor,520,size);
            nav.localScale=new Vector3(factor,factor,1);
            var ring=OaControls.Node(nav,"Тяга и вертикальная скорость",121,3,278,278).gameObject.AddComponent<OaFlightDial>();
            ring.raycastTarget=false;
            var rotor=OaControls.Node(nav,"Картушка",132,14,212,212);
            rotor.localScale=new Vector3(128f/106,128f/106,1);
            Instrument(rotor);
            var compass=ui.Panel(nav,157,0,206,36,Strip);
            var attitude=ui.CaptionAt(compass,"",7,18,192,15,OaTheme.Text,700,Middle);
            Label assist=null;
            if(returning || IsMap)
            {
                var dock=ui.Panel(nav,159,242,202,42,Strip);
                assist=ui.CaptionAt(dock,"",7,21,188,15,Lavender,700,Middle);
            }
            else SteeringShortcuts(nav,s);

            var speed=ui.Panel(nav,0,105,159,74,Strip);
            ui.Image(speed,null,0,6,3,64,OaTheme.Focus);
            var reference=ui.CaptionAt(speed,"",12,20,119,15,OaTheme.Focus);
            ui.Icon(speed,"ChevronDown",139,20,16,Secondary);
            var speedText=ui.CaptionAt(speed,"",8,49,143,24,null,700,Middle);
            ui.Hit(speed,"Velocity",0,0,159,74,()=>
            {
                surfaceSpeed=!surfaceSpeed;
                manualSpeedReference=surfaceSpeed==s.Loads.Air.Vacuum;
                refreshAt=0;
            },liveHelp:()=>manualSpeedReference?
                "Вернуть автоматический выбор отсчёта по границе атмосферы. Команда SAS сохранится.":
                "Сменить скорость и направления между поверхностью и орбитой. Команда SAS сохранится.");

            var alt=ui.Panel(nav,361,105,159,74,Strip);
            ui.Image(alt,null,156,6,3,64,Lavender);
            var datum=ui.CaptionAt(alt,"",12,20,119,15,Lavender);
            ui.Icon(alt,"ChevronDown",139,20,16,Secondary);
            var height=ui.CaptionAt(alt,"",8,49,143,24,null,700,Middle);
            ui.Hit(alt,"Отсчёт высоты",0,0,159,74,()=>{terrainDatum=!terrainDatum;refreshAt=0;},null,
                "Высота над местным рельефом или над средним уровнем моря");
            var vsi=ui.Panel(nav,372,222,148,62,Strip);
            ui.CaptionAt(vsi,"Вертикаль",8,17,132,14,Secondary,500,Middle);
            var arrow=ui.Icon(vsi,"Icons/Flight/Rise",21,41,20,Lavender);
            var rise=ui.CaptionAt(vsi,"",32,41,111,18,null,700,Middle);
            ui.Hit(vsi,"Шкала подъёма",0,0,148,62,null,null,
                "Правая дуга показывает скорость подъёма или снижения. У нуля шкала подробнее.");
            var throttle=ui.Panel(nav,0,222,148,62,Strip);
            var power=ui.CaptionAt(throttle,"",7,17,134,15,Secondary,600,Middle);
            var track=ui.Meter(throttle,16,38,116,6,OaTheme.Focus);
            if(!passive)ui.Hit(throttle,"Левая шкала",0,0,148,22,null,null,
                capsule?"Слева текущая перегрузка по шкале до 10 g и пик за спуск.":
                IsMap || returning?"Левая дуга показывает газ.":"Слева газ. Перетащи ползунок для ручного управления.");
            UnityEngine.UI.Slider lever=null;
            if(!passive && !returning && !IsMap)
            {
                lever=ui.Range(throttle,"Заданная тяга",16,41,116,0,1,(float)s.Orders.Throttle,false);
                lever.onValueChanged.AddListener(value=>{
                    if(!LaunchLab || ContactFlight!=s || s.Recovery.Phase!=ReturnPhase.None || s.Wrecked)return;
                    var cmd=s.Orders;
                    if(s.Motor.Phase!=LaunchPhase.Hand)cmd.Ignition=s.Motor.Spool>.001;
                    cmd.Throttle=value;
                    s.Command(Snapshot,cmd);
                    refreshAt=0;
                });
            }
            if(!IsMap)TrajectoryStrip(nav,s,capsule,passive);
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
                double climb=math.dot(s.Local.Velocity,math.normalizesafe(s.Local.Position));
                double clearance=math.max(0,s.Clearance);
                datum.text=terrainDatum?"Над землёй":"Над морем";
                height.text=ReadDistance(terrainDatum?clearance:s.Loads.Air.Altitude);
                rise.text=$"{climb:+0.0;-0.0;0} м/с";
                bool steep=climb< -8 && clearance<120;
                arrow.sprite=ui.Kit.Art(climb<-.05?"Icons/Flight/Descend":"Icons/Flight/Rise");
                arrow.enabled=math.abs(climb)>=.05;
                arrow.color=rise.color=steep?Warning:Lavender;

                bool pilot=s.Motor.Phase==LaunchPhase.Hand;
                double request=pilot?s.Orders.Throttle:s.Motor.Spool;
                if(capsule)
                {
                    var r=s.Recovery;
                    power.text=$"{r.G:F1} g   /   пик {r.PeakG:F1} g";
                    ring.Read(r.G/10,climb,true);
                    track(r.G/10);
                    assist.text=$"{s.State.Kilograms:F0} кг   ·   {(r.Manual?"Вручную":"Авто")}";
                    return;
                }
                if(lever)lever.SetValueWithoutNotify((float)request);
                ring.Read(passive?0:request,climb,!pilot);
                power.text=passive?$"{s.Motor.Mass.Mass:N1} кг":pilot?$"Газ   {request:P0}":$"Авто   {request:P0}";
                track(passive?0:request);
                if(assist)assist.text=returning?"Автовозврат":pilot?"Режим  ·  "+AssistName(s.Orders.Assist):"Автопилот";
            };
        }

        const string ManualHint="Тяни шар для поворота. Правая кнопка задаёт крен.";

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
                if(Time.unscaledTimeAsDouble<toastUntil && (!hintMode.HasValue ||
                    r.Phase==ReturnPhase.None && hintMode==s.Orders.Assist))message??=flightToast;
                if(message==null && s.Motor.Phase==LaunchPhase.Hand && r.Phase==ReturnPhase.None &&
                    s.Orders.Assist is Sas.SurfacePrograde or Sas.SurfaceRetrograde && math.lengthsq(s.Local.Velocity)<=.04)
                    message="Ориентация по скорости включится после начала движения";
                if(message==null && ui.Tips && !cameraLearned && !s.Motor.Released &&
                    transientTool==null && Time.unscaledTimeAsDouble<cameraHintUntil)
                    message=s.Vehicle==null?"Потяни мышью для обзора   ·   Колесо меняет масштаб":
                        "Потяни для обзора    ·    Правый клик по детали для управления";
                bool show=!string.IsNullOrEmpty(message);
                if(banner.gameObject.activeSelf!=show)banner.gameObject.SetActive(show);
                if(show){hint.text=message;hint.color=warn?Warning:Secondary;}
            };
        }

        static readonly string[] Stages={"","Разворот","Торможение","Отсечка","К атмосфере","Вход","Снижение","Контакт","Посадка успешна","На плаву","Авария"};
        static readonly string[] Silk={"Уложен","Вытяжка","Наполнение","Раскрыт","Надрыв","Отрыв","Сброшен"};
        void ReturnShortcut()
        {
            float top=Payload==null?108:168;
            var details=ui.Button(page,"Спуск",W-364,top,153,49,()=>ToggleTool(returnTool),
                false,"Icons/Flight/Descend",false,"Торможение, снижение и прогноз места посадки");
            ToolIndicator(details.transform,returnTool);
            ui.Button(page,"Вернуться",W-203,top,171,49,StartReturn,false,OaSymbols.Chute,false,
                "Запустить автоматическое возвращение   ·   B");
        }

        void PlanPanel(FlightTool tool)
        {
            var plan=tool.Body;
            var burn=ui.Value(plan,"Перицентр",77,360);
            var delta=ui.Value(plan,"Торможение",108,360);
            var entry=ui.Value(plan,"Вход через",139,360);
            var velocity=ui.Value(plan,"При входе",170,360);
            var loc=ui.Value(plan,"Точка входа",201,360);
            var site=ui.Value(plan,"Посадка ≈",232,360);
            var contact=ui.Value(plan,"Касание ≈",263,360);
            ui.Rule(plan,20,287,320);
            ui.CaptionAt(plan,"Перицентр",21,323,117,15,Secondary);
            ui.Button(plan,"−5 км",152,301,89,44,()=>returnPeri=math.max(-80000,returnPeri-5000));
            ui.Button(plan,"+5 км",249,301,91,44,()=>returnPeri=math.min(50000,returnPeri+5000));
            tool.Window.SetHeight(362);
            string Coordinates(double3 v)
            {
                var uv=PlanetAtlas.UV(v);
                return $"{90-180*uv.y:F1}°   {360*uv.x-180:F1}°";
            }
            double next=-1,last=0;
            tool.Update=()=>{
                var s=ContactFlight;
                if(s.Elapsed<next && last==returnPeri) return;
                next=s.Elapsed+2;last=returnPeri;
                var f=new ReturnForecast(s,Snapshot[earth].Body,returnPeri,ForecastLevel.Recovery);
                burn.text=$"{returnPeri/1000:F0} км";
                delta.text=$"{f.Delta:N1} м/с";
                entry.text=FlightDuration(f.EntryTime);
                velocity.text=$"{f.EntrySpeed:N0} м/с";
                loc.text=Coordinates(f.Entry);
                site.text=f.Valid?Coordinates(f.Site):"Нет оценки";
                contact.text=f.Valid?$"{FlightDuration(f.TouchTime)}   {f.TouchSpeed:F1} м/с":"—";
                tool.Window.Summary("Возврат   "+delta.text);
            };
        }

        void Instrument(RectTransform p)
        {
            ui.Image(p,"Navball/Base",14,14,184,184);
            var horizon=OaControls.Node(p,"Horizon",27,27,158,158).gameObject.AddComponent<OaHorizon>();
            var flight=ContactFlight;
            horizon.raycastTarget=!IsMap && flight.Recovery.Phase==ReturnPhase.None;
            var stick=flightStick=horizon.gameObject.AddComponent<OaFlightStick>();
            stick.Enabled=()=>!IsMap && flight.Motor.Phase==LaunchPhase.Hand && flight.Orders.Assist==Sas.Manual &&
                !flight.Wrecked && flight.Recovery.Phase==ReturnPhase.None;
            stick.Choose=()=>FlightMessage(stick.Enabled()?ManualHint:
                "Выбери направление справа от шара. Для ручного поворота отключи SAS под шаром.",flight.Orders.Assist);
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
                var basis=new SteeringBasis(Snapshot[s.State.Primary].Rotation,s.Working);
                horizon.Set(math.mul(inv,basis.Up),math.mul(inv,basis.North));
                for(int i=0;i<marks.Length;i++)
                {
                    var vector=i<2?surfaceSpeed?basis.Surface:basis.Orbit:
                        i<4?surfaceSpeed?basis.North:basis.Normal:surfaceSpeed?basis.Up:basis.Radial;
                    var d=math.mul(inv,vector)*(i%2==0?1:-1);
                    // Near-vertical velocity makes the orbital plane undefined.
                    bool valid=i<2?!surfaceSpeed || basis.HasSurfaceCourse:surfaceSpeed || basis.HasPlane;
                    marks[i].enabled=valid && d.z>=0 && (i<4 || d.z<.995);
                    marks[i].rectTransform.anchoredPosition=new Vector2(94.5f+(float)d.x*70,-94.5f+(float)d.y*70);
                }
            };
        }
    }
}

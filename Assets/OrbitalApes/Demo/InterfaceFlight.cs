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
            if(Outside)return 1;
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
            var rates=SimulationClock.ForwardRates.TakeWhile(x=>x<=ProbeFlight.RailsLaunchLimit).ToArray();
            const float stride=43;
            float width=86+stride*rates.Length;
            var clock=ui.Panel(page,Mathf.Max(706,(W-width)*.5f),H-94,width,80,Strip);
            clock.name="Шкала времени";
            var pause=ui.Icon(clock,"Pause",37,40,29,Success);
            ui.Hit(clock,"Pause",4,5,64,70,ToggleClockControl,null,"Пауза или продолжение полёта");
            ui.Image(clock,null,70,11,1,58,Line);
            ui.Icon(clock,"Minus",95,22,18);
            ui.Hit(clock,"Minus",74,1,42,38,()=>StepClockControl(-1),null,"Замедлить на один шаг");
            ui.Icon(clock,"Plus",width-26,22,18);
            ui.Hit(clock,"Plus",width-47,1,42,38,()=>StepClockControl(1),null,"Ускорить на один шаг");
            var elapsed=ui.CaptionAt(clock,"",118,21,128,16,OaTheme.Text,700);
            var warp=ui.CaptionAt(clock,"",241,21,61,15,Success,700,Middle);
            var cap=ui.CaptionAt(clock,"",305,21,width-354,14,Secondary,600,TextAnchor.MiddleRight);
            var options=new UnityEngine.UI.Button[rates.Length];
            var ticks=new UnityEngine.UI.Image[rates.Length];
            var names=new Label[rates.Length];
            for(int i=0;i<rates.Length;i++)
            {
                int rate=rates[i];
                float x=76+i*stride;
                options[i]=ui.Hit(clock,"Скорость "+rate,x,40,stride-1,39,()=>SetFlightWarp(rate),
                    liveHelp:()=>rate>ReachableWarp()?FlightLimitReason():
                        rate==1?"Вернуть обычную скорость времени":"Ускорить время в "+rate+" раз");
                ticks[i]=ui.Image(clock,null,x+2,43,stride-5,6,Line);
                names[i]=ui.CaptionAt(clock,rate>=1000?(rate/1000)+"к":rate.ToString(),x,61,stride-1,16,Secondary,600,Middle);
            }
            onTelemetry+=()=>{
                var s=ContactFlight;
                if(s==null)return;
                elapsed.text="T+ "+FlightDuration(s.Elapsed);
                warp.text=FlightRateText;
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Play-Bold":"Icons/Pause");
                int limit=ReachableWarp();
                cap.text=limit==0?"Стоп":limit>=1000?$"до {limit/1000}к×":$"до {limit}×";
                for(int i=0;i<rates.Length;i++)
                {
                    bool allowed=rates[i]<=limit;
                    options[i].interactable=allowed;
                    ticks[i].color=rates[i]<=Clock.Rate?Success:allowed?Secondary:Line;
                    names[i].color=rates[i]==Clock.Rate?Success:allowed?OaTheme.Text:Disabled;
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
            if(s.Wrecked)return "Связь потеряна";
            if(s.Recovery.Phase!=ReturnPhase.None)return Stages[(int)s.Recovery.Phase];
            if(s.Stack?.Passive==true)return !s.Motor.Released?"Испытания":s.CanDrift?"Спутник":"Свободный полёт";
            if(!s.Motor.Released)return "На старте";
            return s.Motor.Phase switch {
                LaunchPhase.Hand=>"Ручной полёт",LaunchPhase.Climb=>"Набор высоты",LaunchPhase.Coast=>"Без тяги",
                LaunchPhase.Insert=>"Разгон",LaunchPhase.Orbit=>"На орбите",_=>"Прервано"};
        }

        void BuildFlight()
        {
            if(Outside){OutsideHud();return;}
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

            Cockpit(s,vessel);
            if(s.Vehicle?.Crewed!=false)AccessButton(s);
            if(s.Vehicle!=null)FieldBearing();
            engineTop=firstCommandTop=H-108;
            if(capsule && s.Vehicle!=null)Waterline(s,193);
            if(OfferReturn)ReturnShortcut();
            if(!brief && !returning && !s.Motor.Released && s.Vehicle==null)
                ui.Button(page,"Полная миссия",W-364,164,332,50,RunRecoveryMission,false,"Orbit");
            if(capsule)CapsuleDeck(s);
            else if(!passive)EngineDeck(s,brief);
            FlightClock();
            ActionStrip(s);
            FlightDirector(s,returning,passive,capsule);
            FlightLocator(s);
            FlightBanner(s);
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
            var water=ui.Panel(page,92,y,332,88,CardArt);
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
            var strip=ui.Panel(parent,26,395,418,63,Strip);
            strip.name="Траектория";
            if(!s.Motor.Released && !capsule)
            {
                ui.Icon(strip,passive?"Scale":OaSymbols.Engine,29,31,24,Lavender);
                ui.CaptionAt(strip,passive?"Масса":"Тяга / вес",52,18,151,15,Secondary);
                var value=ui.CaptionAt(strip,"",52,41,151,20,OaTheme.Text,700);
                var note=ui.CaptionAt(strip,"",174,31,220,16,Secondary,600,TextAnchor.MiddleRight);
                onTelemetry+=()=>{
                    var ratio=s.Weight>0?s.Engine.Thrust(s.Loads.Air.Pressure,1)/s.Weight:0;
                    value.text=passive?$"{s.State.Kilograms:N0} кг":ratio.ToString("F2");
                    note.text=passive?"Статические испытания":ratio>1?"Хватит для отрыва":"Мало тяги для отрыва";
                    note.color=passive?Secondary:ratio>1?Success:Warning;
                };
                return;
            }
            if(capsule)
            {
                ui.Icon(strip,"Descend",29,31,24,Lavender);
                ui.CaptionAt(strip,"Снос",52,18,116,15,Secondary);
                var drift=ui.CaptionAt(strip,"",52,41,138,18,OaTheme.Text,700);
                var descent=ui.CaptionAt(strip,"",182,31,218,16,OaTheme.Text,600,TextAnchor.MiddleRight);
                onTelemetry+=()=>{
                    var up=math.normalizesafe(s.Local.Position);
                    var v=s.Local.Velocity;
                    double vz=math.dot(v,up);
                    drift.text=$"{math.length(v-up*vz):N1} м/с";
                    descent.text=DescentReadout(s,vz);
                };
                return;
            }
            ui.Icon(strip,"Apoapsis",23,18,20,OaTheme.Focus);
            ui.Icon(strip,"Periapsis",23,44,20,Success);
            ui.CaptionAt(strip,"Апоцентр",43,18,98,15,OaTheme.Focus);
            var apo=ui.CaptionAt(strip,"",143,18,118,16,OaTheme.Text,700,TextAnchor.MiddleRight);
            var peri=ui.CaptionAt(strip,"",43,44,218,16,Success,600);
            var toApo=ui.CaptionAt(strip,"",269,18,134,15,Secondary,600,TextAnchor.MiddleRight);
            var toPeri=ui.CaptionAt(strip,"",269,44,134,15,Secondary,600,TextAnchor.MiddleRight);
            ui.Hit(strip,"Орбитальные данные",0,0,418,63,()=>ToggleTool(instruments),null,
                "До апоцентра и перицентра по текущей орбите без тяги и сопротивления.");
            onTelemetry+=()=>{
                var arc=s.CurrentOrbit;
                double r=Snapshot[s.State.Primary].Body.Radius;
                bool impact=arc.Periapsis<r;
                bool down=math.dot(s.Working.Position,s.Working.Velocity)<0;
                bool closed=arc.Alpha>0;
                double t=closed?ProbeFlight.TimeToApo(arc):double.NaN;
                apo.text=closed?ReadDistance(arc.Apoapsis-r):"Уход";
                peri.color=impact?Warning:Success;
                peri.text=impact?"Под поверхностью":"Перицентр   "+ReadDistance(arc.Periapsis-r);
                toApo.text=closed && !(down && impact)?"T− "+FlightDuration(t):"—";
                toPeri.text=impact?(down?"Снижение":"—"):closed?"T− "+FlightDuration((t+.5*arc.Period)%arc.Period):"—";
            };
        }

        void FlightDirector(ProbeFlight s,bool returning,bool passive,bool capsule)
        {
            float factor=IsMap?.81f:1;
            var nav=OaControls.Node(page,"Блок ориентации",12,H-(IsMap?72:14)-(IsMap?390:458)*factor,480,IsMap?390:458);
            nav.localScale=new Vector3(factor,factor,1);
            var ring=OaControls.Node(nav,"Тяга и вертикальная скорость",24,0,420,420).gameObject.AddComponent<OaFlightDial>();
            ring.Build(ui);
            Instrument(OaControls.Node(nav,"Картушка",68,44,332,332));
            var compass=ui.Panel(nav,127,7,214,44,Strip);
            var attitude=ui.CaptionAt(compass,"",7,22,200,16,Warning,700,Middle);
            Label assist=null;
            if(returning || IsMap)
            {
                var dock=ui.Panel(nav,123,329,222,45,Strip);
                assist=ui.CaptionAt(dock,"",9,22,204,16,Lavender,700,Middle);
            }
            else SteeringShortcuts(nav,s);

            var speed=ui.Panel(nav,1,170,134,81,Strip);
            var reference=ui.CaptionAt(speed,"",7,21,120,15,Warning,700,Middle);
            var speedText=ui.CaptionAt(speed,"",5,51,124,20,OaTheme.Text,700,Middle);
            ui.Hit(speed,"Velocity",0,0,134,81,()=>{
                surfaceSpeed=!surfaceSpeed;
                manualSpeedReference=surfaceSpeed==s.Loads.Air.Vacuum;
                refreshAt=0;
            },liveHelp:()=>manualSpeedReference?
                "Вернуть автоматический выбор отсчёта по границе атмосферы. Команда SAS сохранится.":
                "Сменить скорость и направления между поверхностью и орбитой. Команда SAS сохранится.");

            var alt=ui.Panel(nav,333,155,149,112,Strip);
            var terrain=ui.Icon(alt,OaSymbols.Land,19,17,17);
            var sea=ui.Icon(alt,"SeaLevel",19,68,17);
            var localTitle=ui.CaptionAt(alt,"Над землёй",35,17,107,14);
            var oceanTitle=ui.CaptionAt(alt,"Над морем",35,68,107,14);
            var height=ui.CaptionAt(alt,"",13,39,122,18,OaTheme.Text,700,TextAnchor.MiddleRight);
            var seaLevel=ui.CaptionAt(alt,"",13,90,122,18,OaTheme.Text,700,TextAnchor.MiddleRight);
            ui.Image(alt,null,13,54,123,1,Line);
            ui.Hit(alt,"Отсчёт высоты",0,0,149,112,()=>{terrainDatum=!terrainDatum;refreshAt=0;},null,
                "Выделить высоту над местным рельефом или над средним уровнем моря");
            var vsi=ui.Panel(nav,348,34,136,60,Strip);
            ui.CaptionAt(vsi,"Вертикаль",6,17,124,14,Lavender,600,Middle);
            var rise=ui.CaptionAt(vsi,"",6,41,124,17,null,700,Middle);
            ui.Hit(vsi,"Шкала подъёма",0,0,136,60,null,null,
                "Правая дуга показывает скорость подъёма или снижения. У нуля шкала подробнее.");
            var throttle=ui.Panel(nav,0,34,120,60,Strip);
            var power=ui.CaptionAt(throttle,"",3,18,114,15,Success,700,Middle);
            var track=ui.Meter(throttle,13,39,94,5,Success);
            if(!passive)ui.Hit(throttle,"Левая шкала",0,0,120,23,null,null,
                capsule?"Слева текущая перегрузка по шкале до 10 g.":
                IsMap || returning?"Левая дуга показывает газ.":"Слева газ. Перетащи ползунок для ручного управления.");
            UnityEngine.UI.Slider lever=null;
            if(!passive && !returning && !IsMap)
            {
                lever=ui.Range(throttle,"Заданная тяга",13,41,94,0,1,(float)s.Orders.Throttle,false);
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
                var rotation=Snapshot[s.State.Primary].Rotation;
                var basis=new SteeringBasis(rotation,s.Working);
                var nose=s.State.Attitude.c2;
                double pitch=math.degrees(math.asin(math.clamp(math.dot(nose,basis.Up),-1,1)));
                double heading=Bearing(basis,rotation.Axes.c1,nose);
                string bearing=double.IsFinite(heading)?$"{math.round(heading)%360:000}°":"—";
                reference.text=surfaceSpeed?"Поверхность":"Орбита";
                speedText.text=$"{math.length(surfaceSpeed?s.Local.Velocity:s.Working.Velocity):N1} м/с";
                attitude.text=$"Курс {bearing}    Нос {pitch:+0;-0;0}°";
                double climb=math.dot(s.Local.Velocity,math.normalizesafe(s.Local.Position));
                double clearance=math.max(0,s.Clearance);
                height.text=ReadDistance(clearance);
                seaLevel.text=ReadDistance(s.Loads.Air.Altitude);
                terrain.color=localTitle.color=terrainDatum?OaTheme.Focus:Secondary;
                sea.color=oceanTitle.color=terrainDatum?Secondary:OaTheme.Focus;
                height.color=terrainDatum?OaTheme.Text:Secondary;
                seaLevel.color=terrainDatum?Secondary:OaTheme.Text;
                rise.text=$"{climb:+0.0;-0.0;0} м/с";
                rise.color=climb< -8 && clearance<120?Warning:OaTheme.Text;

                bool pilot=s.Motor.Phase==LaunchPhase.Hand;
                double request=pilot?s.Orders.Throttle:s.Motor.Spool;
                if(capsule)
                {
                    var r=s.Recovery;
                    power.text=$"{r.G:F1} g";
                    ring.Read(r.G/10,climb);
                    track(r.G/10);
                    assist.text=$"{s.State.Kilograms:F0} кг   ·   {(r.Manual?"Вручную":"Авто")}";
                    return;
                }
                if(lever)lever.SetValueWithoutNotify((float)request);
                ring.Read(passive?0:request,climb);
                power.text=passive?$"{s.Motor.Mass.Mass:N1} кг":pilot?$"Газ   {request:P0}":$"Авто   {request:P0}";
                track(passive?0:request);
                if(assist)assist.text=returning?"Автовозврат":pilot?"Режим  ·  "+AssistName(s.Orders.Assist):"Автопилот";
            };
        }

        const string ManualHint="Тяни шар для поворота. Правая кнопка задаёт крен.";

        void FlightBanner(ProbeFlight s)
        {
            var banner=ui.Panel(page,W/2-322,16,644,46,Strip);
            var hint=ui.CaptionAt(banner,"",10,23,624,16,OaTheme.Text,600,Middle);
            onTelemetry+=()=>{
                var r=s.Recovery;
                string message=s.SurfaceBlocked?"Пауза  ·  ожидается физическая поверхность":
                    r.Phase==ReturnPhase.Failed?"Капсула потеряна":
                    r.Detached && r.Request?"Условия небезопасны. Раскрытие отложено.":
                    r.Detached && r.G>5?$"Перегрузка   {r.G:F1} g   /   {r.Overload:F1} с":flightNote;
                if(message==null && pendingSlot!=null && Confirming(pendingSlot,s))message=actionFeedback;
                else if(message==null && Time.unscaledTimeAsDouble<actionFlash)message=actionFeedback;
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
            float top=Payload==null?164:218;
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
            ui.Image(p,"Flight/BallBase",0,0,332,332);
            var compass=ui.Image(p,"Flight/CompassRing",0,0,332,332).rectTransform;
            compass.pivot=new Vector2(.5f,.5f);
            compass.anchoredPosition=new Vector2(166,-166);
            var horizon=OaControls.Node(p,"Horizon",54,54,224,224).gameObject.AddComponent<OaHorizon>();
            var flight=ContactFlight;
            horizon.raycastTarget=!IsMap && flight.Recovery.Phase==ReturnPhase.None;
            var stick=flightStick=horizon.gameObject.AddComponent<OaFlightStick>();
            stick.Enabled=()=>!IsMap && flight.Motor.Phase==LaunchPhase.Hand && flight.Orders.Assist==Sas.Manual &&
                !flight.Wrecked && flight.Recovery.Phase==ReturnPhase.None;
            stick.Choose=()=>FlightMessage(stick.Enabled()?ManualHint:
                "Выбери направление справа от шара. Для ручного поворота отключи SAS под шаром.",flight.Orders.Assist);
            string[] keys={"Prograde","Retrograde","Normal","AntiNormal","RadialOut","RadialIn"};
            var marks=Array.ConvertAll(keys,k=>ui.Image(p,"Markers/"+k,0,0,27,27));
            ui.Image(p,"Flight/Reticle",114,148,104,36);
            var thumb=ui.Icon(p,"LocateFixed",166,166,22,OaTheme.Focus);

            // Label the heading scale every thirty degrees. At vertical launch
            // there is no heading. The moving globe still shows local north.
            var graduations=new Label[12];
            for(int i=0;i<graduations.Length;i++)
                graduations[i]=ui.CaptionAt(p,(i*30).ToString("000")+"°",0,0,46,15,Secondary,600,Middle);
            // Keep the pitch marks on the same hemisphere as OaHorizon's
            // 30 and 60 degree latitude circles. At a vertical launch the
            // fixed compass would falsely imply a heading of 000 degrees.
            var pitches=new Label[4];
            for(int i=0;i<pitches.Length;i++)
                pitches[i]=ui.CaptionAt(p,(i<2?"+":"−")+(i%2==0?30:60),0,0,35,14,OaTheme.Text,700,Middle);
            var compassPoints=new Label[4];
            for(int i=0;i<compassPoints.Length;i++)
                compassPoints[i]=ui.CaptionAt(p,"СВЮЗ"[i].ToString(),0,0,26,17,i==0?Warning:Secondary,700,Middle);

            void ReadScale(double3x3 inv,SteeringBasis basis,bool vertical)
            {
                var up=math.mul(inv,basis.Up);
                bool poleOn=math.abs(up.z)>.99999;
                var front=poleOn?new double3(0,1,0):math.normalizesafe(new double3(0,0,1)-up*up.z);
                for(int i=0;i<4;i++)
                {
                    var letter=compassPoints[i];
                    var pole=math.mul(inv,i%2==0?basis.North:basis.East)*(i<2?1:-1);
                    float dx=(float)pole.x*130,dy=(float)pole.y*130;
                    // Do not write over the speed/height or steering controls.
                    bool show=vertical && Math.Abs(dx)<96 && dy> -118;
                    if(letter.enabled!=show)letter.enabled=show;
                    if(show)letter.rectTransform.anchoredPosition=new Vector2(153+dx,-166+dy+letter.rectTransform.rect.height*.5f);
                    var pitch=pitches[i];
                    // Eye-facing point on each projected parallel. At the pole
                    // there is no preferred meridian, so use the centreline.
                    double sn=i%2==0?.5:.8660254037844386;
                    double cs=i%2==0?.8660254037844386:.5;
                    var point=up*(i<2?sn:-sn)+front*cs;
                    float x=(float)point.x*110,y=(float)point.y*110;
                    bool read=point.z>.31 && Mathf.Abs(y)>25 && Mathf.Abs(x)<68;
                    if(poleOn){x=-23;y-=8;}
                    else if(y>=0)y-=9;else y+=9;
                    if(read)
                        for(int k=0;k<marks.Length;k++)
                        {
                            if(!marks[k].enabled)continue;
                            var pos=marks[k].rectTransform.anchoredPosition;
                            if(Mathf.Abs(pos.x-152.5f-x)<26 && Mathf.Abs(pos.y+152.5f-y)<23)read=false;
                        }
                    if(pitch.enabled!=read)pitch.enabled=read;
                    if(read)pitch.rectTransform.anchoredPosition=new Vector2(148.5f+x,-166+y+pitch.rectTransform.rect.height*.5f);
                }
            }
            onInstrument+=()=>{
                var s=ContactFlight;
                thumb.enabled=stick.Thumb!=Vector2.zero && stick.Enabled();
                if(thumb.enabled)thumb.rectTransform.anchoredPosition=new Vector2(155,-155)+stick.Thumb*90;
                var inv=math.transpose(s.State.Attitude);
                var rotation=Snapshot[s.State.Primary].Rotation;
                var basis=new SteeringBasis(rotation,s.Working);
                horizon.Set(math.mul(inv,basis.Up),math.mul(inv,basis.North));
                for(int i=0;i<marks.Length;i++)
                {
                    var vector=i<2?surfaceSpeed?basis.Surface:basis.Orbit:
                        i<4?surfaceSpeed?basis.North:basis.Normal:surfaceSpeed?basis.Up:basis.Radial;
                    var d=math.mul(inv,vector)*(i%2==0?1:-1);
                    bool valid=i<2?!surfaceSpeed || basis.HasSurfaceCourse:surfaceSpeed || basis.HasPlane;
                    marks[i].enabled=valid && d.z>=0 && (i<4 || d.z<.995);
                    if(marks[i].enabled)
                        marks[i].rectTransform.anchoredPosition=new Vector2(152.5f+(float)d.x*101,-152.5f+(float)d.y*101);
                }
                var head=Bearing(basis,rotation.Axes.c1,s.State.Attitude.c2);
                bool validHeading=double.IsFinite(head);
                ReadScale(inv,basis,!validHeading);
                float course=validHeading?(float)head:0;
                compass.localRotation=Quaternion.Euler(0,0,course);
                for(int i=0;i<graduations.Length;i++)
                {
                    var label=graduations[i];
                    float angle=Mathf.DeltaAngle(course,i*30);
                    bool visible=validHeading && Mathf.Abs(angle)<72;
                    if(label.enabled!=visible)label.enabled=visible;
                    if(!visible)continue;
                    float a=angle*Mathf.Deg2Rad;
                    label.rectTransform.anchoredPosition=new Vector2(143+Mathf.Sin(a)*130,
                        -166+Mathf.Cos(a)*130+label.rectTransform.rect.height*.5f);
                    label.color=Mathf.Abs(angle)<15?Warning:Secondary;
                }
            };
        }

        static double Bearing(SteeringBasis basis,double3 pole,double3 nose)
        {
            if(math.abs(math.dot(nose,basis.Up))>.99999 || math.lengthsq(math.cross(pole,basis.Up))<1e-16)
                return double.NaN;
            return (360+math.degrees(math.atan2(math.dot(nose,basis.East),math.dot(nose,basis.North))))%360;
        }
    }
}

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
        bool surfaceSpeed=true;
        void BuildFlight()
        {
            float x=W-364;
            var orbit=ui.Panel(page,32,IsMap?121:113,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            ui.Icon(orbit,"Orbit",32,30);
            ui.CaptionAt(orbit,"OA-R1    /    Орбита",53,30,254,18,null,700);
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
            if(IsMap)
            {
                ui.Button(page,"Следить за OA-R1    F",32,322,332,51,()=>ChooseProbe(choice,true),true,"LocateFixed");
                ui.Button(page,"К ракете    M",32,382,332,51,WatchProbe);
                ui.Button(page,"Выйти из опыта",32,442,332,51,EndTrial);
                return;
            }

            var mission=ui.Panel(page,32,28,256,68,"Panels/Panel-256x68-r34-747481-1");
            ui.Image(mission,"Characters/Pilot",10,9,50,50);
            ui.CaptionAt(mission,"OA-R1",72,23,146,19,null,700);
            var phase=ui.CaptionAt(mission,"",72,47,146,14,Secondary);
            ui.Tool(mission,"ChevronDown",228,34,MainMenu,"Меню   F1");
            var right=ui.Panel(page,W-334,28,302,56,"Panels/Panel-302x56-r18-747481-1");
            ui.Tool(right,"Save",32,28,SaveFlight,"Записать полёт");
            ui.Tool(right,"FolderOpen",91,28,()=>OpenWindow(Window.Load),"Загрузить полёт");
            ui.Tool(right,"Map",150,28,CentreTrial,"Карта   M");
            ui.Tool(right,"Settings",209,28,SettingsMenu,"Настройки");
            ui.Tool(right,"LogOut",268,28,EndTrial,"Покинуть опыт   Esc");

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
            var air=ui.Panel(page,32,310,332,158,"Panels/Panel-302x158-r18-747481-1");
            var pressure=ui.Value(air,"Напор",29,332);
            var mach=ui.Value(air,"Число Маха",62,332);
            var temp=ui.Value(air,"Обшивка",95,332);
            var horizontal=ui.Value(air,"Горизонт.",128,332);

            var motor=ui.Panel(page,x,H-334,332,184,"Panels/Panel-332x184-r20-9191FF-1.5");
            ui.Icon(motor,"Icons/Flight/Engine",33,30);
            var thrust=ui.CaptionAt(motor,"",59,30,258,17,null,700);
            ui.Rule(motor,20,57,292);
            var fuel=ui.Value(motor,"Топливо",77,332);
            var supply=ui.Meter(motor,21,92,290,5,Success);
            var flow=ui.Value(motor,"Расход",109,332);
            var mass=ui.Value(motor,"Масса / TWR",138,332);
            var dv=ui.Value(motor,"Запас Δv",164,332);
            var burn=ui.Panel(page,x,H-398,332,54,"Panels/Panel-332x54-r15-747481-1");
            var remaining=ui.Value(burn,"До выработки",27,332);
            ui.Button(page,"Двигатель   Z / X",x,H-136,332,50,()=>{
                var s=ContactFlight;
                var o=s.Orders;
                o.Ignition=s.Motor.Spool<.001 && !o.Ignition;
                s.Command(Snapshot,o);
                Clock.SetRate(1);
            },true,"Flame");
            ui.Button(page,"Автостарт",x,H-78,163,46,AutoLaunch);
            ui.Button(page,"Новый старт",x+169,H-78,163,46,RunLaunch);
            var clock=ui.Panel(page,W/2-209,H-96,418,64,"Panels/Panel-418x64-r32-747481-1");
            var pause=ui.Icon(clock,"Pause",33,32);
            ui.Hit(clock,"Pause",9,10,49,44,()=>Clock.Toggle());
            var elapsed=ui.CaptionAt(clock,"",66,32,142,18,null,700);
            ui.Tool(clock,"Minus",229,32,()=>Clock.Step(-1),"Замедлить");
            var warp=ui.CaptionAt(clock,"",252,32,71,16,Lavender,700,Middle);
            ui.Tool(clock,"Plus",345,32,()=>Clock.Step(1),"Ускорить");
            ui.Tool(clock,"Icons/Flight/Clock",392,32,()=>Clock.SetRate(1),"Скорость 1×");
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
                phase.text=Missions[(int)m.Phase];
                elapsed.text=$"T+ {s.Elapsed:F1} с";
                warp.text=ReplayRate??$"×{Clock.Rate}";
                pause.sprite=ui.Kit.Art(Clock.Paused?"Icons/Common/Play-Bold":"Icons/Common/Pause");
                altitude.text=$"{f.Air.Altitude:N0} м";
                height.text=$"{s.Clearance:N1} м";
                rise.text=$"{climb:+0.0;-0.0;0} м/с";
                pressure.text=$"{f.Dynamic*.001:F2} кПа";
                mach.text=f.Air.Vacuum?"—":f.Mach.ToString("F2");
                temp.text=$"{s.AirState.Heat.Surface:F0} К";
                horizontal.text=$"{math.length(v-up*climb):F1} м/с";
                thrust.text=$"{(m.Spool>.001?"Работает":"Выключен")}   /   {s.Thrust*.001:F1} кН";
                supply(m.Fuel/MassProperties.Capacity);
                fuel.text=$"{m.Fuel:N1} кг";
                flow.text=$"{m.Spool*s.Engine.Flow:F1} кг/с";
                mass.text=$"{m.Mass.Mass*.001:F2} т / {s.Thrust/s.Weight:F2}";
                dv.text=$"{s.Engine.DeltaV(m.Fuel,f.Air.Pressure):F0} м/с";
                remaining.text=m.Spool<.001?"—":$"{m.Fuel/(m.Spool*s.Engine.Flow):F1} с";
                reference.text=surfaceSpeed?"Поверхностная":"Орбитальная";
                speedText.text=$"{math.length(surfaceSpeed?s.Local.Velocity:v):N1} м/с";
                double bank=math.abs(zenith.z)>.99999999?0:math.degrees(math.atan2(zenith.x,zenith.y));
                attitude.text=$"К {heading:000}°   Т {pitch:F0}°   Кр {bank:F0}°";
                power.text=$"РУД {s.Orders.Throttle:P0}    Тяга {m.Spool:P0}";
                throttle(m.Spool);
                sas.text="SAS  /  "+(m.Phase==LaunchPhase.Hand?s.Orders.Assist.ToString():"AUTO");
                hint.text=LaunchCaption??flightNote??"WS / AD / QE    Оси      Tab    SAS      Стрелки    РУД      M    Карта";
            };
        }

        void Instrument(RectTransform p)
        {
            ui.Image(p,"Navball/Base",14,14,184,184);
            var horizon=OaControls.Node(p,"Horizon",24,24,164,164).gameObject.AddComponent<OaHorizon>();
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
                horizon.Set(math.mul(inv,up));
                for(int i=0;i<marks.Length;i++)
                {
                    var vector=i<2?v:i<4?normal:up;
                    var d=math.mul(inv,math.normalizesafe(vector))*(i%2==0?1:-1);
                    marks[i].enabled=d.z>=0 && math.lengthsq(vector)>1e-6;
                    marks[i].rectTransform.anchoredPosition=new Vector2(94.5f+(float)d.x*70,-94.5f+(float)d.y*70);
                }
            };
        }
    }
}

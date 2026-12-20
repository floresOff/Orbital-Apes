using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static string FlightDuration(double seconds)
        {
            if(!double.IsFinite(seconds) || seconds<0 || seconds>=1e12)return "—";
            long s=(long)seconds;
            return s>=86400?$"{s/86400} д {s/3600%24:00}:{s/60%60:00}":$"{s/3600:00}:{s/60%60:00}:{s%60:00}";
        }

        // The row nearest the trigger is the next one. Never rebuild a second
        // sequence from the drawing here: compiled queues may have holes or
        // omit parts that are no longer attached.
        void FlightQueue(ProbeFlight s,float bottom,float top)
        {
            int row=s.NextEvent;
            if(row<0 || s.Vehicle==null || s.Recovery.Phase!=ReturnPhase.None)return;
            var order=s.Vehicle.Sequence;
            int capacity=Mathf.Min(5,Mathf.FloorToInt((bottom-top)/48));
            int first=row;
            for(int i=0;i<capacity && row>=0;i++,row=order.After(row))
            {
                int index=row;
                var group=order[index];
                int id=group[0].id;
                bool hot=index==first;
                bool more=i==capacity-1 && order.After(index)>=0;
                float y=bottom-48*(i+1);
                firstCommandTop=y;
                var strip=ui.Panel(page,W-296,y,264,42,Strip);
                ui.Image(strip,null,0,4,3,33,hot?stagingLocked?Warning:OaTheme.Focus:Line);
                string number=order.Number(index).ToString("00");
                ui.CaptionAt(strip,number,10,21,32,18,hot?OaTheme.Focus:Secondary,700,Middle);
                ui.Image(strip,null,45,7,1,28,Line);
                ui.Icon(strip,OaSymbols.Step(group),66,21,20,hot?OaTheme.Text:Secondary);
                string action=StageSummary(group).Replace("   ·   авто","").Replace("Кабина и автоматика купола","Кабина и купол");
                if(group.Count>1 && group.All(p=>p.kind==group[0].kind))action+=" ×"+group.Count;
                ui.CaptionAt(strip,action,85,21,more?145:167,15,hot?OaTheme.Text:Secondary,hot?700:500);
                if(more)ui.Icon(strip,"Plus",242,21,16,Secondary);
                string help=string.Join(" + ",group.Select(p=>p.Spec.Code).Distinct())+"   ·   "+
                    (s.Mode==PhysicsMode.Active?"Открыть команду на паузе":"Замедли время для изменения очереди");
                ui.Hit(strip,"Команда "+number,0,0,264,42,s.Mode==PhysicsMode.Active?()=>{
                    OpenStageDesk(true);
                    if(flightEdit==null)return;
                    flightEdit.Selected=id;
                    RevealAction(id);
                }:null,null,help);
            }
        }

        // A single command position. The visible caption names the action,
        // the button id still identifies the saved command row in reviews.
        void PropulsionDetails(FlightTool tool,ProbeFlight s)
        {
            var p=tool.Body;
            var thrust=ui.Value(p,"Тяга",80,358);
            var weight=ui.Value(p,"Тяга / вес",111,358);
            var burn=ui.Value(p,"Расход",142,358);
            var mass=ui.Value(p,"Масса",173,358);
            var fuel=ui.Value(p,"Топливо",204,358);
            var gauge=ui.Meter(p,20,226,318,5,Success);
            var dv=ui.Value(p,"Запас Δv",259,358);
            var exhaust=ui.Value(p,"Уд. импульс",290,358);
            ui.Rule(p,18,313,322);
            ui.CaptionAt(p,"До смены подачи при текущем давлении",18,337,322,14,Secondary);
            bool canSeparate=FocusInterface && s.Vehicle!=null && s.Motor.Released && s.CanRecover &&
                s.Recovery.Phase==ReturnPhase.None;
            if(canSeparate)
                ui.Button(p,"Аварийное отделение",16,356,326,44,stagingLocked?null:()=>{
                    if(tool.Window?.Visible==true && s==ContactFlight && !stagingLocked)TriggerStage(true);
                },false,OaSymbols.Separation,false,stagingLocked?"Включена защита ступеней":"Аварийное отделение   ·   Shift + J");
            tool.Window.SetHeight(canSeparate?416:364);
            tool.Update=()=>{
                var m=s.Motor;
                double pressure=s.Loads.Air.Pressure;
                thrust.text=$"{s.Thrust*.001:N2} кН";
                weight.text=s.Weight>0?(s.Thrust/s.Weight).ToString("F2"):"—";
                burn.text=$"{m.Spool*s.Engine.Flow:N1} кг/с";
                mass.text=$"{m.Mass.Mass*.001:N2} т";
                fuel.text=$"{m.Fuel:N1} кг";
                gauge(s.FuelCapacity>0?m.Fuel/s.FuelCapacity:0);
                dv.text=$"{s.AvailableDeltaV(pressure):N0} м/с";
                exhaust.text=$"{s.Engine.Isp(pressure):N1} с";
                if(tool.Window.Folded)tool.Window.Summary("Δv   "+dv.text);
            };
        }

        void EngineDeck(ProbeFlight s,bool brief)
        {
            float x=W-364;
            bool returning=s.Recovery.Phase!=ReturnPhase.None;
            bool released=s.Motor.Released;
            bool modular=s.Vehicle!=null;
            bool waiting=released && s.Motor.Waiting;
            int next=s.NextEvent;
            var queue=s.Vehicle?.Sequence;
            bool cut=next>=0 && next==s.Stack.ExitRow;
            bool locked=modular && stagingLocked;
            bool showEscape=!brief && modular && released && s.CanRecover && !returning;
            float height=184+(brief?0:96)+(showEscape?54:0);
            float start=H-(returning?32:98)-height;
            firstCommandTop=start;
            float clear=OfferReturn?227:168;
            FlightQueue(s,start-4,clear);
            var p=ui.Panel(page,x,start,332,height,CardArt);
            string Id(int i)=>string.Join(" + ",queue[i].Select(part=>part.Spec.Code).Distinct());
            string parts=next<0?"":Id(next);
            if(parts.Length>20)parts=parts.Substring(0,19)+"…";
            if(modular && !returning)
            {
                string step=next<0?"Ступени":$"Ступень   {queue.Number(next):00}";
                var edit=ui.Button(p,next<0?"Выполнено":"Очередь",10,9,175,44,
                    s.Mode==PhysicsMode.Active && next>=0?()=>OpenStageDesk(true):null,
                    false,"ListTree",false,s.Mode==PhysicsMode.Active?"Изменить порядок команд   ·   T":"Для изменения ступеней замедли время");
                edit.name=step;
                ui.Button(p,locked?"Снять защиту":"Защитить",191,9,131,44,ToggleStagingLock,
                    false,locked?null:"Icons/Flight/Lock",locked,"Защита от случайного запуска и ручного сброса   ·   Alt + L");
            }
            else
            {
                ui.Icon(p,"Icons/Flight/Engine",33,30);
                ui.CaptionAt(p,returning?"Возвращение":"Двигатель",58,30,248,19,null,700);
            }

            Label thrust;
            Label impulse=null;
            if(brief)
            {
                ui.Icon(p,"Icons/Flight/Engine",25,80,20,Secondary);
                thrust=ui.CaptionAt(p,"",43,80,113,16,null,700);
                ui.Image(p,null,157,67,1,25,Line);
                impulse=ui.CaptionAt(p,"",166,80,128,16,OaTheme.Focus,700,TextAnchor.MiddleRight);
                ui.Icon(p,"ChevronRight",309,80,16,Secondary);
                var engine=ui.Hit(p,"Расчёт тяги",9,61,311,38,()=>ToggleTool(propulsionTool),null,
                    "Двигатель, масса и расчёт Δv до смены подачи при текущем давлении");
                ToolIndicator(engine.transform,propulsionTool);
            }
            else thrust=ui.Value(p,"Тяга",80,332);
            var fuel=ui.Value(p,"Топливо",112,332);
            var supply=ui.Meter(p,21,130,290,6,Success);
            var status=ui.CaptionAt(p,"",20,159,292,15,Secondary);
            Label flow=null,mass=null,dv=null;
            if(!brief)
            {
                flow=ui.Value(p,"Расход",191,332);
                mass=ui.Value(p,released?"Масса / TWR":"Масса",222,332);
                dv=ui.Value(p,"Запас Δv",253,332);
                if(showEscape)
                    ui.Button(p,"Отделить кабину",12,275,308,46,locked?null:()=>TriggerStage(true),
                        false,OaSymbols.Separation,false,"Аварийное отделение   ·   Shift + J");
            }
            onTelemetry+=()=>{
                var m=s.Motor;
                double kg=m.Fuel;
                double fraction=s.FuelCapacity>0?kg/s.FuelCapacity:0;
                double rate=m.Spool*s.Engine.Flow;
                thrust.text=$"{s.Thrust*.001:N1} кН";
                if(impulse)impulse.text=$"Δv   {s.AvailableDeltaV(s.Loads.Air.Pressure):N0} м/с";
                supply(fraction);
                fuel.text=$"{kg:N0} кг   ·   {fraction:P0}";
                fuel.color=fraction<.1?Warning:OaTheme.Text;
                bool dry=cut && !s.Stack.ShellOnly && m.Feed.Supply(s.StageIndex,m.Fuel)<=0;
                status.text=locked?"Ручной сброс защищён":
                    !m.Released?m.Phase!=LaunchPhase.Hand?"Автопилот запущен":s.Orders.Ignition?"Зажигание":
                        s.Orders.Throttle==0?"Регулятор тяги на нуле":modular?"К запуску    ·    "+parts:"Готов к запуску":
                    waiting?"Ожидание запуска двигателя":
                    dry?"Бак пуст. Можно отделять ступень":
                    cut && s.Stack.ShellOnly?$"Обтекатель    ·    {s.Loads.Dynamic:N0} Па":
                    rate>.0001?(cut && s.Stack.Automatic?"Автосброс через    ":"До выработки    ")+FlightDuration(kg/rate):
                    returning?"Автоматическое торможение":kg<=0?"Нет подачи топлива":"Двигатель выключен";
                status.color=locked || waiting || dry || !m.Released && s.Orders.Throttle==0?Warning:Secondary;
                if(brief)return;
                flow.text=$"{rate:N1} кг/с";
                mass.text=released?$"{m.Mass.Mass*.001:F2} т / {s.Thrust/s.Weight:F2}":$"{m.Mass.Mass*.001:F2} т";
                dv.text=$"{s.AvailableDeltaV(s.Loads.Air.Pressure):N0} м/с";
            };
            if(returning)return;

            bool hasStep=next>=0 || !released;
            if(hasStep)
            {
                string title="Старт";
                if(released)
                {
                    var group=queue[next];
                    bool ignite=group.Any(p=>p.Spec.Motor);
                    bool fairing=group.Any(FairingProfile.IsBase);
                    bool pod=group.Any(p=>p.kind==ModuleKind.Cabin);
                    bool side=group.Any(p=>p.kind==ModuleKind.Radial);
                    title=pod?"Отделить кабину":ignite && cut?"Сброс и пуск":
                        ignite?"Зажигание":fairing?"Сброс створок":side?"Сброс ускорителей":"Сброс ступени";
                }
                bool immediate=!locked && (!released || waiting);
                string icon=locked?"Lock":released?OaSymbols.Step(queue[next]):OaSymbols.Engine;
                var trigger=ui.Button(page,locked?"Защищено":title,x,H-86,waiting?332:192,54,
                    locked?null:modular?AdvanceSequence:LaunchSingle,immediate,icon,false,!released?
                    "Ручной старт. Управляй тягой и направлением"+(modular?"   ·   Пробел":"   ·   Z"):
                    $"{string.Join(" + ",queue[next].Select(SequenceTitle).Distinct())}   ·   {parts}   ·   Пробел");
                if(cut && released && !locked && !waiting && !s.Stack.ShellOnly)
                {
                    var caption=trigger.GetComponentInChildren<Label>();
                    onTelemetry+=()=>{
                        bool ready=s.Motor.Feed.Supply(s.StageIndex,s.Motor.Fuel)<=0;
                        caption.color=ready?Success:OaTheme.Text;
                    };
                }
                if(modular)trigger.name=parts+"    J";
            }
            if(!released)
            {
                ui.Button(page,"Автостарт",x+200,H-86,132,54,locked?null:AutoLaunch,false,null,false,
                    "Поручить подъём и разгон автопилоту   ·   Enter");
                return;
            }
            if(waiting && hasStep)return;
            var control=ui.Button(page,"Двигатель",x+(hasStep?200:0),H-86,hasStep?132:332,54,()=>{
                var orders=s.Orders;
                bool active=s.Motor.Spool>.001 || s.Motor.Phase==LaunchPhase.Hand && orders.Ignition;
                orders.Ignition=!active;
                if(!active && orders.Throttle==0)orders.Throttle=1;
                s.Command(Snapshot,orders);
                Clock.SetRate(1);
            },false,hasStep?null:OaSymbols.Engine,false,"Перейти на ручное управление. Пуск   Z, отсечка   X");
            var toggle=control.GetComponentInChildren<Label>();
            onTelemetry+=()=>toggle.text=s.Motor.Spool>.001 || s.Motor.Phase==LaunchPhase.Hand && s.Orders.Ignition?"Отсечка":"Зажигание";

            void LaunchSingle()
            {
                var orders=s.Orders;
                orders.Ignition=true;
                orders.Clamp=false;
                if(orders.Throttle==0)orders.Throttle=1;
                s.Command(Snapshot,orders);
                Clock.SetRate(1);
            }
        }

        void CapsuleDeck(ProbeFlight s)
        {
            float x=W-364;
            var p=ui.Panel(page,x,H-326,332,228,CardArt);
            var drogue=ui.Value(p,"Вытяжной",30,332);
            var shield=ui.Value(p,"Аблятор",64,332);
            var reserve=ui.Meter(p,21,82,290,5,Accent);
            var flux=ui.Value(p,"Нагрев",108,332);
            var feet=ui.Value(p,"Опоры",139,332);
            var hull=ui.Value(p,"Корпус",170,332);
            var canopy=ui.Value(p,"Основной",201,332);
            onTelemetry+=()=>{
                var r=s.Recovery;
                drogue.text=r.PackMissing?"Нет купола":Silk[(int)r.Drogue.Stage];
                canopy.text=r.PackMissing || r.NoMain?"Нет купола":Silk[(int)r.Main.Stage];
                double installed=r.Bare?0:s.Vehicle?.Ablator??18;
                shield.text=installed>0?$"{r.Shield:F2} кг":"Нет щита";
                reserve(installed>0?r.Shield/installed:0);
                flux.text=$"{s.Loads.Flux/1000:F1} кВт/м²";
                feet.text=r.Depth>0?(s.Vehicle!=null?"На воде":$"Вода  {r.Depth:F2} м"):$"{r.Feet} / 4";
                hull.text=$"{1-r.Hull.Damage:P1}";
                canopy.color=r.Main.Stage==Fabric.Open?Success:r.Main.Stage is Fabric.Lost or Fabric.Torn?Warning:OaTheme.Text;
            };
            if(s.Recovery.Success || s.Recovery.Phase==ReturnPhase.Failed)
            {
                ui.Button(page,Center!=null?"Вернуться в космодром":"Меню полёта",x,H-86,332,54,Center!=null?ReturnToPort:FlightMenu,false,Center!=null?"LaunchPad":"Menu");
                return;
            }
            if(s.Recovery.PackMissing)
            {
                ui.CaptionAt(page,"Парашют не установлен",x,H-60,332,18,Warning,600,Middle);
                return;
            }
            if(s.Mode==PhysicsMode.Rails)
            {
                ui.CaptionAt(page,"Управление после входа",x,H-60,332,17,Secondary,600,Middle);
                return;
            }
            if(s.NextEvent>=0)
            {
                ui.Button(page,stagingLocked?"Снять защиту":"Включить автоматику купола",x,H-86,332,54,
                    stagingLocked?ToggleStagingLock:AdvanceSequence,!stagingLocked,stagingLocked?"Lock":OaSymbols.Chute);
                return;
            }
            var open=ui.Button(page,"Раскрыть купол",x,H-86,192,54,()=>s.ChuteCommand(true,true),false,OaSymbols.Chute,
                false,"Запросить открытие, как только условия позволят   ·   P");
            var request=open.GetComponentInChildren<Label>();
            var auto=ui.Button(page,"Автоспуск",x+200,H-86,132,54,()=>s.ChuteCommand(false,false),
                false,null,false,"Вернуть автоматическую стабилизацию и управление куполами");
            var status=ui.CaptionAt(page,"",x,H-60,199,17,OaTheme.Focus,600,Middle);
            onTelemetry+=()=>{
                var r=s.Recovery;
                bool pending=r.Main.Stage==Fabric.Packed && (!r.NoMain || r.Drogue.Stage==Fabric.Packed)
                    && r.ImpactImpulse<=0;
                if(open.gameObject.activeSelf!=pending)open.gameObject.SetActive(pending);
                open.interactable=!r.Request;
                request.text=r.Request?"Ожидание":r.Drogue.Active?"Основной":"Раскрыть купол";
                auto.interactable=r.Manual;
                if(auto.gameObject.activeSelf!=(pending || r.Manual))auto.gameObject.SetActive(pending || r.Manual);
                status.enabled=!pending;
                status.text=r.Main.Stage==Fabric.Open?"Под куполом":Silk[(int)(r.NoMain?r.Drogue.Stage:r.Main.Stage)];
                status.color=r.Main.Stage is Fabric.Lost or Fabric.Torn?Warning:Secondary;
            };
        }
    }
}

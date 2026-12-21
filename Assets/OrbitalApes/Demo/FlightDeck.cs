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
            int capacity=Mathf.Min(5,Mathf.FloorToInt((bottom-top)/68));
            int first=row;
            for(int i=0;i<capacity && row>=0;i++,row=order.After(row))
            {
                int index=row;
                var group=order[index];
                int id=group[0].id;
                bool hot=index==first;
                bool more=i==capacity-1 && order.After(index)>=0;
                float y=bottom-68*(i+1);
                firstCommandTop=y;
                var strip=ui.Panel(page,W-158,y,138,60,hot?Active:Strip);
                string number=order.Number(index).ToString("00");
                var tone=hot?Warning:Secondary;
                ui.CaptionAt(strip,number,9,30,44,20,tone,700,Middle);
                ui.Image(strip,null,54,13,1,34,hot?Warning:Line);
                ui.Icon(strip,OaSymbols.Step(group),82,30,26,hot?Warning:OaTheme.Text);
                if(group.Count>1)
                    ui.CaptionAt(strip,"×"+group.Count,98,30,33,15,tone,700,Middle);
                if(more)ui.Icon(strip,"Plus",68,8,14,Secondary);
                string help=StageSummary(group)+"   ·   "+string.Join(" + ",group.Select(p=>p.Spec.Code).Distinct())+
                    (s.Mode==PhysicsMode.Active?"   ·   Открыть команду на паузе":"   ·   Замедли время для изменения очереди");
                ui.Hit(strip,"Команда "+number,0,0,138,60,s.Mode==PhysicsMode.Active?()=>{
                    OpenStageDesk(true);
                    if(flightEdit==null)return;
                    flightEdit.Selected=id;
                    RevealAction(id);
                }:null,null,help);
            }
        }

        // Detailed readings and the emergency control share the same flight
        // tools desk. The primary panel stays in the same place while they move.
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
            const float width=358;
            float x=W-width-20;
            bool returning=s.Recovery.Phase!=ReturnPhase.None;
            bool released=s.Motor.Released;
            bool modular=s.Vehicle!=null;
            bool waiting=released && s.Motor.Waiting;
            int next=s.NextEvent;
            var queue=s.Vehicle?.Sequence;
            bool cut=next>=0 && next==s.Stack.ExitRow;
            bool locked=modular && stagingLocked;
            bool showEscape=!brief && modular && released && s.CanRecover && !returning;
            bool hasStep=next>=0 || !released;
            float height=(hasStep && !returning?242:194)+(brief?0:68)+(showEscape?54:0);
            float start=H-(returning?16:116)-height;
            engineTop=firstCommandTop=start;
            float clear=OfferReturn?272:Payload!=null || !brief && !released?215:160;
            FlightQueue(s,start-4,clear);
            var p=ui.Panel(page,x,start,width,height,Sheet);
            p.name="Подача и ступень";
            string parts=next<0?"":string.Join(" + ",queue[next].Select(part=>part.Spec.Code).Distinct());
            if(parts.Length>20)parts=parts.Substring(0,19)+"…";
            if(modular && !returning && next>=0)
            {
                var edit=ui.Button(p,"Очередь",12,12,164,45,s.Mode==PhysicsMode.Active?()=>OpenStageDesk(true):null,
                    false,"ListTree",false,s.Mode==PhysicsMode.Active?"Изменить порядок команд   ·   T":"Для изменения ступеней замедли время");
                edit.name=$"Ступень   {queue.Number(next):00}";
            }
            else
            {
                ui.Icon(p,OaSymbols.Engine,32,34,22);
                ui.CaptionAt(p,returning?"Возвращение":"Двигатель",55,34,144,17,null,700);
            }

            ui.CaptionAt(p,"Запас Δv",21,85,110,18,Secondary,600);
            var impulse=ui.CaptionAt(p,"",124,85,196,26,Warning,700,TextAnchor.MiddleRight);
            ui.Icon(p,"ChevronRight",335,85,15,Secondary);
            var supply=ui.Segments(p,21,109,316,10);
            var engine=ui.Hit(p,"Расчёт тяги",9,61,340,61,()=>ToggleTool(propulsionTool),null,
                "Запас до смены подачи при текущем давлении. Тяга, масса и удельный импульс.");
            ToolIndicator(engine.transform,propulsionTool);
            ui.Icon(p,OaSymbols.Engine,31,145,20,Lavender);
            var thrust=ui.CaptionAt(p,"",50,145,116,17,null,700);
            ui.Icon(p,OaSymbols.Tank,185,145,20,Lavender);
            var fuel=ui.CaptionAt(p,"",202,145,135,17,null,700,TextAnchor.MiddleRight);
            var status=ui.CaptionAt(p,"",20,173,318,15,Secondary);
            Label flow=null,mass=null;
            if(!brief)
            {
                flow=ui.Value(p,"Расход",206,358);
                mass=ui.Value(p,released?"Масса / TWR":"Масса",237,358);
                if(showEscape)
                    ui.Button(p,"Отделить кабину",12,257,334,46,locked?null:()=>TriggerStage(true),
                        false,OaSymbols.Separation,false,"Аварийное отделение   ·   Shift + J");
            }
            onTelemetry+=()=>{
                var m=s.Motor;
                double kg=m.Fuel;
                double fraction=s.FuelCapacity>0?kg/s.FuelCapacity:0;
                double rate=m.Spool*s.Engine.Flow;
                var air=s.Loads;
                double force=s.Engine.Thrust(air.Air.Pressure,m.Spool);
                thrust.text=$"{force*.001:N1} кН";
                impulse.text=$"{s.AvailableDeltaV(air.Air.Pressure):N0} м/с";
                supply(fraction);
                fuel.text=$"{kg:N0} кг";
                fuel.color=fraction<.1?Warning:OaTheme.Text;
                bool dry=cut && !s.Stack.ShellOnly && m.Feed.Supply(s.StageIndex,m.Fuel)<=0;
                // A light payload can brake faster than its discarded tank.
                // Caution threshold from the T4 integration sweep, never a stage lock.
                bool deploy=cut && m.Released && s.HasNextStage && !s.Stack.ShellOnly &&
                    !s.Stack.Radial && s.Vehicle.Stages[s.StageIndex+1].Passive;
                bool buffet=deploy && air.Dynamic>=8000;
                bool orbit=deploy && s.CanDrift;
                status.text=locked?"Ручной сброс защищён":
                    !m.Released?m.Phase!=LaunchPhase.Hand?"Автопилот запущен":s.Orders.Ignition?"Зажигание":
                        s.Orders.Throttle==0?"Регулятор тяги на нуле":modular?"К запуску    ·    "+parts:"Готов к запуску":
                    waiting?"Ожидание запуска двигателя":
                    buffet?$"Риск удара   ·   напор {air.Dynamic*.001:N1} кПа":
                    orbit?"На орбите   ·   можно отделить зонд":
                    deploy && !dry?$"Напор {air.Dynamic*.001:N1} кПа   ·   бак с топливом":
                    dry?"Бак пуст   ·   проверь отделение":
                    cut && s.Stack.ShellOnly?$"Обтекатель    ·    {air.Dynamic:N0} Па":
                    rate>.0001?(cut && s.Stack.Automatic?"Автосброс через    ":"До выработки    ")+FlightDuration(kg/rate):
                    returning?"Автоматическое торможение":kg<=0?"Нет подачи топлива":"Двигатель выключен";
                status.color=locked || waiting || dry || buffet || !m.Released && s.Orders.Throttle==0?Warning:orbit?Success:Secondary;
                if(brief)return;
                flow.text=$"{rate:N1} кг/с";
                mass.text=released && s.Weight>0?$"{m.Mass.Mass*.001:F2} т / {force/s.Weight:F2}":$"{m.Mass.Mass*.001:F2} т";
            };
            if(returning)return;

            if(modular)
            {
                var guard=ui.Hit(page,locked?"Снять защиту":"Защитить",x,H-105,68,89,ToggleStagingLock,
                    locked?Active:Strip,locked?"Разрешить ручную команду   ·   Alt + L":
                        "Защита от случайного запуска и ручного сброса   ·   Alt + L");
                ui.Icon(guard.transform,locked?"Lock":"ShieldCheck",34,44,29,locked?Warning:Success);
            }

            if(hasStep)
            {
                string number=next<0?"":queue.Number(next).ToString("00");
                string title=!released?"Старт":StageSummary(queue[next]).Replace("   ·   авто","")
                    .Replace("Кабина и автоматика купола","Кабина и купол");
                string icon=!released?OaSymbols.Engine:OaSymbols.Step(queue[next]);
                ui.Rule(p,19,height-51,width-38);
                ui.Icon(p,icon,33,height-27,24,Warning);
                ui.CaptionAt(p,!released && modular?"Зажигание":title,58,height-27,267,18,OaTheme.Text,700);
                bool immediate=!locked && (!released || waiting);
                float left=modular?79:0;
                string command=locked?"Защищено":released?"Ступень   "+number:"Старт";
                var trigger=ui.Button(page,command,x+left,H-105,width-left,89,
                    locked?null:modular?AdvanceSequence:LaunchSingle,immediate,locked?"Lock":"ArrowUp",false,!released?
                    "Ручной старт. Управляй тягой и направлением"+(modular?"   ·   Пробел":"   ·   Z"):
                    $"{string.Join(" + ",queue[next].Select(SequenceTitle).Distinct())}   ·   {parts}   ·   Пробел");
                if(cut && released && !locked && !waiting && !s.Stack.ShellOnly)
                {
                    var caption=trigger.GetComponentInChildren<Label>();
                    onTelemetry+=()=>{
                        bool ready=!(s.HasNextStage && s.Vehicle.Stages[s.StageIndex+1].Passive && s.Loads.Dynamic>=8000) &&
                            s.Motor.Feed.Supply(s.StageIndex,s.Motor.Fuel)<=0;
                        caption.color=ready?Success:OaTheme.Text;
                    };
                }
                if(modular)trigger.name=parts+"    J";
            }
            if(!released)
            {
                ui.Button(p,"Автостарт",183,12,161,45,locked?null:AutoLaunch,false,"Rocket",false,
                    "Поручить подъём и разгон автопилоту   ·   Enter");
                return;
            }
            if(waiting && hasStep)return;
            var control=ui.Button(hasStep?p:page,"Двигатель",hasStep?183:x+(modular?79:0),
                hasStep?12:H-105,hasStep?161:width-(modular?79:0),hasStep?45:89,()=>{
                var orders=s.Orders;
                bool active=s.Motor.Spool>.001 || s.Motor.Phase==LaunchPhase.Hand && orders.Ignition;
                orders.Ignition=!active;
                if(!active && orders.Throttle==0)orders.Throttle=1;
                s.Command(Snapshot,orders);
                Clock.SetRate(1);
            },false,OaSymbols.Engine,false,"Перейти на ручное управление. Пуск   Z, отсечка   X");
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
            float x=W-378;
            engineTop=firstCommandTop=H-374;
            var p=ui.Panel(page,x,firstCommandTop,358,258,Sheet);
            p.name="Возвращение";
            ui.Icon(p,OaSymbols.HeatShield,32,31,24,Lavender);
            ui.CaptionAt(p,"СПУСК",57,31,120,15,Lavender,700);
            var state=ui.CaptionAt(p,"",174,31,162,17,OaTheme.Focus,700,TextAnchor.MiddleRight);
            var shield=ui.Value(p,"Аблятор",65,358);
            var reserve=ui.Segments(p,21,82,316,10,"Green");
            var flux=ui.Value(p,"Нагрев",111,358);
            var hull=ui.Value(p,"Корпус",140,358);
            var feet=ui.Value(p,"Опоры",169,358);
            ui.Rule(p,18,187,322);
            var drogue=ui.Value(p,"Вытяжной",207,358);
            var canopy=ui.Value(p,"Основной",236,358);
            ui.Icon(p,OaSymbols.Chute,185,235,20,Secondary);
            onTelemetry+=()=>{
                var r=s.Recovery;
                state.text=r.Success?"Завершён":r.Phase==ReturnPhase.Failed?"Авария":r.Manual?"Вручную":"Автоспуск";
                state.color=r.Success?Success:r.Phase==ReturnPhase.Failed?Danger:r.Manual?Warning:OaTheme.Focus;
                drogue.text=r.PackMissing?"Нет купола":Silk[(int)r.Drogue.Stage];
                canopy.text=r.PackMissing || r.NoMain?"Нет купола":Silk[(int)r.Main.Stage];
                double installed=r.Bare?0:s.Vehicle?.Ablator??18;
                shield.text=installed>0?$"{r.Shield:F2} кг":"Нет щита";
                reserve(installed>0?r.Shield/installed:0);
                flux.text=$"{s.Loads.Flux/1000:F1} кВт/м²";
                feet.text=r.Depth>0?(s.Vehicle!=null?"На воде":$"Вода  {r.Depth:F2} м"):r.Skid?"На днище":s.GearCount==0?"Без опор":$"{r.Feet} / {s.GearCount}";
                hull.text=$"{1-r.Hull.Damage:P1}";
                hull.color=r.Hull.Damage>.5?Danger:r.Hull.Damage>.1?Warning:OaTheme.Text;
                drogue.color=r.Drogue.Stage==Fabric.Open?Success:r.Drogue.Stage is Fabric.Lost or Fabric.Torn?Warning:OaTheme.Text;
                canopy.color=r.Main.Stage==Fabric.Open?Success:r.Main.Stage is Fabric.Lost or Fabric.Torn?Warning:OaTheme.Text;
            };
            if(s.Recovery.Success || s.Recovery.Phase==ReturnPhase.Failed)
            {
                ui.Button(page,Center!=null?"Вернуться в космодром":"Меню полёта",x,H-105,358,89,Center!=null?ReturnToPort:FlightMenu,true,Center!=null?"LaunchPad":"Menu");
                return;
            }
            if(s.Recovery.PackMissing)
            {
                ui.CaptionAt(page,"Парашют не установлен",x,H-60,358,18,Warning,600,Middle);
                return;
            }
            if(s.Mode==PhysicsMode.Rails)
            {
                ui.CaptionAt(page,"Управление после входа",x,H-60,358,17,Secondary,600,Middle);
                return;
            }
            if(s.NextEvent>=0)
            {
                ui.Button(page,stagingLocked?"Снять защиту":"Включить автоматику купола",x,H-105,358,89,
                    stagingLocked?ToggleStagingLock:AdvanceSequence,!stagingLocked,stagingLocked?"Lock":OaSymbols.Chute);
                return;
            }
            var open=ui.Button(page,"Раскрыть купол",x,H-105,202,89,()=>s.ChuteCommand(true,true),false,OaSymbols.Chute,
                false,"Запросить открытие, как только условия позволят   ·   P");
            var request=open.GetComponentInChildren<Label>();
            var auto=ui.Button(page,"Автоспуск",x+211,H-105,147,89,()=>s.ChuteCommand(false,false),
                false,null,false,"Вернуть автоматическую стабилизацию и управление куполами");
            var status=ui.CaptionAt(page,"",x,H-60,203,17,OaTheme.Focus,600,Middle);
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
                var box=status.rectTransform;
                float width=r.Manual?203:358;
                if(box.rect.width!=width)box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                status.text=r.Main.Stage==Fabric.Open?"Под куполом":Silk[(int)(r.NoMain?r.Drogue.Stage:r.Main.Stage)];
                status.color=r.Main.Stage is Fabric.Lost or Fabric.Torn?Warning:Secondary;
            };
        }
    }
}

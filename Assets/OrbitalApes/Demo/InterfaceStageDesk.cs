using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool stageDesk,expandCommands,seaLevel,multiCommands;
        int previousRate;
        float deskScroll;
        VehicleWorkshop flightEdit;
        VehicleWorkshop OrderBook=>flightEdit??Workbench;
        int FrozenRow=>flightEdit==null?-1:ContactFlight.LastEvent;

        void OpenStageDesk(bool flight)
        {
            if(flight)
            {
                var sim=ContactFlight;
                if(sim?.Vehicle==null || sim.NextEvent<0 || sim.Mode!=PhysicsMode.Active || sim.Recovery.Phase!=ReturnPhase.None)return;
                previousRate=Clock.Rate;
                Clock.SetRate(0);
                Clock.Seek(Snapshot.Instant);
                var part=sim.Vehicle.Sequence[sim.NextEvent].FirstOrDefault();
                flightEdit=new VehicleWorkshop(VehicleDrawing.Decode(sim.Vehicle.Blueprint),part?.id??0);
            }
            else
            {
                CancelDrag();buildTool=BuildTool.Select;
                HidePartCommands();
                detailStats=snapMenu=showFiles=showTree=false;
            }
            ClearActionMarks();
            stageDesk=true;multiCommands=expandCommands=false;deskScroll=0;hide=false;uiDirty=true;
        }

        void CloseStageDesk(bool apply)
        {
            EndRehearsal();
            if(draggingEvent)cancelEventDrag?.Invoke();
            if(flightEdit!=null)
            {
                if(apply && !ContactFlight.Reprogram(Snapshot,flightEdit.Drawing,out flightNote)){uiDirty=true;return;}
                flightEdit=null;
                Clock.SetRate(previousRate);
                flightNote=apply?"Очередь обновлена":null;
            }
            ClearActionMarks();
            stageDesk=false;uiDirty=true;
        }

        void DeskInput(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame && draggingEvent){cancelEventDrag?.Invoke();return;}
            if(k.escapeKey.wasPressedThisFrame && rehearsal>=0){EndRehearsal();uiDirty=true;return;}
            if(k.escapeKey.wasPressedThisFrame || k.tKey.wasPressedThisFrame){CloseStageDesk(false);return;}
            if(draggingEvent)return;
            if(k.ctrlKey.isPressed && (k.zKey.wasPressedThisFrame || k.yKey.wasPressedThisFrame))
                EventEdit(()=>OrderBook.History(k.yKey.wasPressedThisFrame || k.shiftKey.isPressed));
            if(flightEdit!=null)return;
            if(k.spaceKey.wasPressedThisFrame && BuildPlan!=null){Rehearse(BuildPlan.Sequence.After(rehearsal));return;}
            if(k.fKey.wasPressedThisFrame)FrameVehicle(k.shiftKey.isPressed);
            var m=Mouse.current;
            if(m==null)return;
            var screen=m.position.ReadValue();
            bool canvas=OverWorkbench(screen);
            BayCamera(m,screen,canvas);
            if(rehearsal>=0 || !canvas || !m.leftButton.wasPressedThisFrame)return;
            int id=PickAt(screen);
            if(id==0)return;
            ClearActionMarks();
            PickModule(id);
            RevealAction(id);
            uiDirty=true;
        }

        int revealId;
        void RevealAction(int id)=>revealId=id;

        void StageDesk()
        {
            bool flight=flightEdit!=null;
            var w=OrderBook;
            var plan=BuildPlan;
            string issue=BuildIssue;
            int error=problemRow;
            if(flight)ContactFlight.CheckProgram(w.Drawing,out plan,out issue,out error);
            var sequence=new StageSequence(w.Drawing);
            float x=26;
            var title=ui.Panel(page,x,24,434,74,BarArt);
            ui.Tool(title,"ArrowLeft",35,38,()=>CloseStageDesk(false),flight?"Отменить правки    Esc":"Назад к сборке    Esc");
            ui.CaptionAt(title,flight?"Очередь в полёте":"Программа полёта",71,26,254,21,null,700);
            ui.CaptionAt(title,flight?"Пауза    /    будущие команды":"Цех    /    ступени",71,51,258,16,Secondary);
            ui.Tool(title,"Undo2",348,37,w.CanUndo?()=>EventEdit(()=>w.History(false)):null,"Отменить");
            ui.Tool(title,"Redo2",400,37,w.CanRedo?()=>EventEdit(()=>w.History(true)):null,"Повторить");

            if(!flight)TraceControls();
            // Keep the viewport between editing panels clear.
            var card=ui.Panel(page,x,112,434,flight?198:261);
            if(flight)
            {
                ui.CaptionAt(card,"После применения",22,29,395,19,null,700);
                ui.CaptionAt(card,"Уже выполненные строки закрыты",22,60,394,17,Secondary);
                ui.CaptionAt(card,"Аппарат и запас топлива сохранятся",22,88,394,17,Secondary);
                ui.Button(card,"Отмена",16,132,165,48,()=>CloseStageDesk(false));
                ui.Button(card,"Применить",191,132,225,48,issue==null?()=>CloseStageDesk(true):null,true,"Check");
            }
            else
            {
                bool radial=LaunchDrawing.parts.Any(p=>p.kind==ModuleKind.Radial);
                var preset=w.LaunchPattern();
                ui.CaptionAt(card,preset==VehicleWorkshop.Pattern.Custom?"Своя программа":"Стартовая схема",19,28,246,19,null,700);
                ui.CaptionAt(card,"Схема заменит текущий порядок ступеней",19,55,397,16,Secondary);
                void Apply(bool parallel,bool transfer)=>EventEdit(()=>w.LaunchOrder(parallel,transfer));
                ui.Button(card,"Поочерёдно",15,78,196,45,()=>Apply(false,false),false,"ListTree",preset==VehicleWorkshop.Pattern.Sequential,"Сначала боковые двигатели, затем центр");
                ui.Button(card,"Вместе",222,78,196,45,radial?()=>Apply(true,false):null,false,"Combine",preset==VehicleWorkshop.Pattern.Parallel,"Общий пуск, раздельные запасы");
                ui.Button(card,"С перетоком",15,132,196,45,radial?()=>Apply(true,true):null,false,null,preset==VehicleWorkshop.Pattern.Transfer,"Вместе, сначала питаемся из ускорителей");
                ui.Button(card,"По схеме",222,132,196,45,()=>EventEdit(w.ResetEvents),false,"Undo2",preset==VehicleWorkshop.Pattern.Structure);
                ui.Rule(card,15,190,405);
                bool canDrop=LaunchDrawing.parts.Any(StageSequence.IsCut);
                bool manual=canDrop && LaunchDrawing.parts.All(p=>!StageSequence.IsCut(p) || !p.automatic);
                bool auto=canDrop && LaunchDrawing.parts.All(p=>!StageSequence.IsCut(p) || p.automatic);
                ui.Button(card,"Сброс вручную",15,202,196,44,canDrop?()=>EventEdit(()=>w.SetAutomation(false)):null,false,null,manual);
                ui.Button(card,"При выработке",222,202,196,44,canDrop?()=>EventEdit(()=>w.SetAutomation(true)):null,false,null,auto);
            }
            var p=w.Active;
            float top=flight?324:387;
            var details=ui.Panel(page,x,top,434,210);
            if(rehearsal>=0 && plan!=null)DescribeRehearsal(details,plan);
            else DescribeSelection();

            void DescribeSelection()
            {
                ui.CaptionAt(details,p==null?"Выбери действие":$"{p.Spec.Code}    {p.Spec.Name}   ·   № {p.id}",17,29,398,19,null,700);
                int row=p==null?-1:sequence.At(p.id);
                if(row>=0)
                {
                    string number=sequence.Number(row).ToString("00");
                    ui.CaptionAt(details,"Ступень "+number+"    /    "+SequenceTitle(p),18,59,400,16,Lavender);
                    var ids=markedActions.Count>0?markedActions.ToArray():expandCommands?new[]{p.id}:sequence.Group(p.id).ToArray();
                    void Shift(int to)=>EventEdit(()=>w.MoveActions(ids,to));
                    bool allowed=row>FrozenRow;
                    ui.Button(details,"Раньше",15,86,120,42,allowed && row>FrozenRow+1?()=>Shift(row-1):null);
                    ui.Button(details,"Позже",143,86,120,42,allowed && row+1<sequence.Count?()=>Shift(row+1):null);
                    ui.Button(details,"Отдельно",271,86,147,42,allowed?()=>EventEdit(()=>w.MoveActions(ids,row+1,true)):null);
                    if(flight || p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute)
                    {
                        string info=!allowed?"Уже выполнено":p.kind==ModuleKind.Chute?"Включает безопасное раскрытие":
                            p.kind!=ModuleKind.Cabin?"Меняется только порядок команд":plan==null?"Отделяет кабину":
                            plan.Ablator>0?"Кабина уходит с тепловым щитом":"Кабина без теплового щита";
                        ui.CaptionAt(details,info,18,166,400,16,Secondary);
                    }
                    else if(p.Spec.Motor)
                    {
                        void Limit(int delta)=>EventEdit(()=>w.SetThrust((int)Math.Round(100*p.ThrustFraction)+delta));
                        ui.Button(details,"−",15,145,54,46,()=>Limit(-5));
                        ui.CaptionAt(details,$"Предел тяги    {p.ThrustFraction:P0}",82,168,270,18,null,600,TextAnchor.MiddleCenter);
                        ui.Button(details,"+",363,145,54,46,()=>Limit(5));
                    }
                    else
                    {
                        ui.Button(details,p.automatic?"Автосброс":"Вручную",15,145,160,46,()=>EventEdit(w.ToggleAutomatic),false,null,p.automatic);
                        if(p.kind==ModuleKind.Radial)
                            ui.Button(details,p.isolated?"Баки раздельно":"Есть переток",185,145,232,46,()=>EventEdit(w.ToggleFeed),false,null,!p.isolated,"Переток топлива через D2");
                    }
                }
                else
                {
                    ui.CaptionAt(details,"Перетащи значок на нужную строку",19,89,401,17,Secondary);
                    ui.CaptionAt(details,"Тяни номер, чтобы сменить порядок",19,119,401,17,Secondary);
                    ui.CaptionAt(details,"Кнопка «Несколько» объединяет выбор",19,149,401,17,Secondary);
                }
            }

            top+=222;
            var report=ui.Panel(page,x,top,434,H-top-25);
            bool ok=issue==null;
            var budgets=flight && plan!=null?plan.Forecast(ContactFlight.StageIndex,ContactFlight.Motor):plan?.Budgets;
            string caution=plan!=null && budgets.Any(b=>b.Seconds==0 && !plan.Stages[b.Index].Passive)?"Есть блок без запаса после сброса":
                plan!=null && budgets.Any(b=>b.AssumesEarlyIgnition)?"* Доп. зажигание принято сразу":null;
            string state=ok?"Очередь согласована":error>=0?$"Проверь ступень {sequence.Number(error):00}":"Проверка сборки";
            ui.CaptionAt(report,state,18,29,388,19,ok && caution==null?Success:Warning,700);
            ui.CaptionAt(report,issue??caution??(flight?"Остатки на паузе   ·   полная тяга":"По запасам на старте   ·   полная тяга"),18,58,400,16,caution==null?Secondary:Warning);
            if(plan!=null)
            {
                ui.Button(report,seaLevel?"У моря":"Вакуум",14,85,124,39,()=>{seaLevel=!seaLevel;uiDirty=true;});
                ui.CaptionAt(report,$"Δv    {budgets.Sum(b=>seaLevel?b.Sea:b.Vacuum):N0} м/с",151,105,259,20,Lavender,700,TextAnchor.MiddleRight);
                ui.CaptionAt(report,"Блок     Тяга / вес       Время           Δv, м/с",22,149,391,16,Secondary);
                var rows=ui.Scroll(report,9,171,416,H-top-207,budgets.Count*44);
                int i=0;
                foreach(var b in budgets)
                {
                    int y=i++*44+22;
                    ui.CaptionAt(rows,$"{sequence.Number(b.Row):00}"+(b.AssumesEarlyIgnition?" *":""),10,y,63,18);
                    ui.CaptionAt(rows,$"{(seaLevel?b.Twr:b.VacuumTwr):F2}",90,y,79,18);
                    ui.CaptionAt(rows,$"{b.Seconds:F1} с",178,y,100,18);
                    ui.CaptionAt(rows,$"{(seaLevel?b.Sea:b.Vacuum):N0}",285,y,103,18,null,600,TextAnchor.MiddleRight);
                }
            }
            EventStack(W-418,H-136,error);
            if(rehearsal<0)
            {
                var foot=ui.Panel(page,W*.5f-341,H-87,682,62,TileArt);
                ui.Button(foot,"Несколько",11,8,183,46,()=>{
                    multiCommands=!multiCommands;ClearActionMarks();uiDirty=true;
                },false,"LayoutGrid",multiCommands,"Выбирать команды по очереди    Ctrl");
                if(markedActions.Count>0)
                {
                    ui.CaptionAt(foot,"Выбрано команд   "+markedActions.Count,219,31,255,17,Lavender);
                    ui.Button(foot,"Снять выбор",478,8,192,46,()=>{ClearActionMarks();uiDirty=true;},false,"X");
                }
                else if(multiCommands)ui.CaptionAt(foot,"Выбери значки, затем перетащи вместе",215,31,446,17,Secondary);
                else if(!flight && p!=null && w.Opposite(p.id)!=0)
                {
                    ui.Button(foot,"Отделить пару раньше",204,8,277,46,()=>EventEdit(()=>w.SplitPair(p.id)),false,OaSymbols.Separation);
                    ui.CaptionAt(foot,"Напротив   ·   № "+w.Opposite(p.id),496,31,169,17,Secondary);
                }
                else ui.CaptionAt(foot,"Запуск снизу вверх   ·   Номер двигает всю ступень",208,31,457,16,Secondary,600,TextAnchor.MiddleCenter);
            }
            if(!flight)ui.Button(page,"К сборке",W-407,27,178,51,()=>CloseStageDesk(false),false,"ArrowLeft");
            ui.Button(page,"По одной",W-218,27,181,51,()=>{ClearActionMarks();expandCommands=!expandCommands;uiDirty=true;},false,"ListTree",expandCommands,"Развернуть симметрию по деталям");
        }
    }
}

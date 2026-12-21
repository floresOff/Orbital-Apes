using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // Leave the entire centre of the hangar available at UI scales 80–110%.
        float BenchLeft=>471+Mathf.Max(0,W-471-256-1000)*.5f;
        bool ShortStack=>collapsedEvents??FocusInterface;

        void WorkshopHeader(List<VehiclePart> parts)
        {
            ui.Breadcrumb(page,"Цех вертикальной сборки","Warehouse",BayNavigation,"Переходы по центру    Tab");
            var file=ui.Panel(page,W-616,-5,622,51,Strip);
            bool saved=OwnsSlot && currentDraft.Written==Drawing.Encode() && currentDraft.WrittenName==draftName;
            ui.Icon(file,"Rocket",28,28,21,OaTheme.Text);
            ui.CaptionAt(file,draftName,48,28,172,18,null,700);
            ui.Icon(file,"Pencil",236,28,17,Secondary);
            ui.Hit(file,"Pencil",10,5,243,46,()=>Files(true),null,"Изменить название");
            ui.CaptionAt(file,saved?"Сохранено":parts.Count+"  ДЕТ.",251,28,93,15,saved?Success:Secondary,600,TextAnchor.MiddleRight);
            ui.Tool(file,"FolderOpen",375,28,()=>Files(true),"Чертежи и готовые примеры");
            ui.Tool(file,"Save",426,28,StoreDrawing,saved?"Чертёж сохранён":$"Сохранить в ячейку {slot+1:00}    Ctrl + S");
            if(saved)ui.Image(file,"Controls/Dot_Green",436,12,8,8);
            int seats=LaunchDrawing.parts.Sum(p=>p.Spec.Seats);
            string crew=LaunchDrawing.parts.Any(p=>p.kind==ModuleKind.FlightComputer)?"Управление компьютером":
                seats==1?"1 место":seats>=2 && seats<=4?seats+" места":seats+" мест";
            if(Career!=null)
            {
                bool onboard=LaunchDrawing.parts.Any(p=>p.kind==ModuleKind.Cabin);
                if(onboard)Portrait(file,Career.Assigned,461,10,36);
                else ui.Icon(file,"UsersRound",479,28,21,Secondary);
                ui.Hit(file,"Назначение экипажа",456,6,46,44,()=>{CancelDrag();CrewDesk();},null,
                    (onboard?Career.Assigned.Name:crew)+"   ·   Отряд и назначение");
            }
            else
            {
                ui.Icon(file,"UsersRound",479,28,21,Secondary);
                ui.Hit(file,"Экипаж",456,6,46,44,()=>ToggleAnalysis(),null,crew+"   ·   Параметры аппарата");
            }
            ui.Tool(file,"ListTree",530,28,()=>{CancelDrag();OpenNotebook(direct:true);},"Блокнот экспедиций",OaSymbols.Notebook);
            ui.Tool(file,"Layers",582,28,ToggleDetail,FocusInterface?"Все панели    Ё":"Только главное    Ё");
            float next=W-622;
            if(Career!=null)
            {
                next-=180;
                var invoice=new LaunchQuote(Drawing);
                long cost=invoice.Total;
                var quote=ui.Hit(page,"Смета",next,-4,173,50,OpenBudget,Strip,
                    "Смета и бюджет   ·   В наличии "+Coins(Career.Balance));
                ui.Icon(quote.transform,"Scale",24,28,21);
                ui.CaptionAt(quote.transform,Coins(cost),44,27,118,16,cost>Career.Balance?Danger:Career.Needs(invoice)!=0 || Career.Missing(invoice)!=0 || Career.Technology.Missing(invoice)!=null?Warning:OaTheme.Text);
            }
            if(LaunchDrawing.parts.Any(p=>p.Spec.Equipment) || research?.Notebook.Pinned!=null)
            {
                var payload=BuildPlan?.Stages[0].Parts??LaunchDrawing.parts;
                double capacity=payload.Sum(p=>ScienceSpec.For(p.Spec).BatteryJ)/3600;
                var cell=ui.Hit(page,"Расчёт",next-162,-4,154,50,()=>SciencePlan(true),Strip,
                    "Проверить питание, приборы и передачу");
                bool unpowered=capacity==0 && payload.Any(p=>p.Spec.Equipment);
                ui.Icon(cell.transform,"Battery",25,28,21,unpowered?Danger:Success);
                ui.CaptionAt(cell.transform,$"{capacity:N0} Вт·ч",46,28,99,16,unpowered?Warning:OaTheme.Text);
            }
            var w=Workbench;
            var history=ui.Panel(page,catalogFolded?87:474,63,108,58,Strip);
            ui.Tool(history,"Undo2",28,29,w.CanUndo?()=>EditBranch(()=>w.History(false)):null,"Отменить    Ctrl + Z");
            ui.Tool(history,"Redo2",80,29,w.CanRedo?()=>EditBranch(()=>w.History(true)):null,"Повторить    Ctrl + Y");
            if(parts.Count>0)ui.Button(page,"Группы  1–8",catalogFolded?205:592,63,160,58,()=>EditActions(false),
                false,"LayoutGrid",groupPanel is {Flight:false},"Назначить действия на кнопки в полёте");
        }

        void AssemblyTools()
        {
            float x=BenchLeft,y=H-78;
            ui.Button(page,"Венец",x,y,111,62,PortBack,false,"ArrowLeft",false,"Вернуться на космодром    Esc").name="ArrowLeft";
            var tools=ui.Panel(page,x+121,y,157,62,Strip);
            void Tool(int i,string icon,Action click,string help,bool active)
            {
                if(active)ui.Image(tools,"Panels/Slot_Selection",5+i*50,8,46,46);
                ui.Icon(tools,icon,28+i*50,31,24,active?Accent:OaTheme.Text);
                ui.Hit(tools,icon,4+i*50,6,48,50,click,null,help);
            }
            Tool(0,"MousePointer2",()=>SetBuildTool(BuildTool.Select),"Выбор и стыковка    1",buildTool==BuildTool.Select);
            Tool(1,"Move",()=>SetBuildTool(BuildTool.Translate),"Сместить группу    2",buildTool==BuildTool.Translate);
            Tool(2,"Rotate3D",()=>SetBuildTool(BuildTool.Rotate),"Вращать группу    3",buildTool==BuildTool.Rotate);
            var analysis=ui.Panel(page,x+796,y,204,62,Strip);
            ui.Tool(analysis,"SlidersHorizontal",27,31,ToggleAnalysis,"Характеристики и центры");
            ui.Tool(analysis,"Map",77,31,PortMap,"Орбитальная карта    M");
            ui.Tool(analysis,"Menu",127,31,Picked==null?null:()=>TogglePartCommands(false),"Действия с выбранной деталью    ПКМ","Ellipsis");
            ui.Icon(analysis,"SquareStack",177,31,22,OaTheme.Text);
            ui.Hit(analysis,"Состав",153,6,48,50,()=>{CancelDrag();showTree=!showTree;uiDirty=true;},null,"Структура аппарата");
            var selectionLine=ui.Image(analysis,null,108,54,38,3,Accent);
            onInstrument+=()=>selectionLine.enabled=selectionTool!=null;
        }

        void BayNavigation()
        {
            CancelDrag();
            snapMenu=showFiles=showTree=false;
            OpenWindow(Window.Workshop);
        }

        void WorkshopMenu()
        {
            var p=ui.Panel(page,(W-1032)*.5f,(H-670)*.5f,1032,670);
            ui.Wordmark(p,36,55,1.14f);
            ui.CaptionAt(p,"/     ВЕНЕЦ",282,55,426,17,Lavender,600);
            ui.Tool(p,"X",978,54,PlayWorld,"Закрыть    Esc");
            void Tile(int number,string title,string glyph,Action action,bool selected=false)
            {
                float x=36+324*((number-1)%3),y=112+156*((number-1)/3);
                var b=ui.Hit(p,title,x,y,311,139,()=>{PlayWorld();action();},
                    selected?"Panels/Slot_Success":"Panels/Slot_Workshop");
                ui.Icon(b.transform,glyph,46,43,35,selected?Success:Lavender);
                ui.CaptionAt(b.transform,number.ToString("00"),239,40,44,17,Secondary,600,TextAnchor.MiddleRight);
                ui.CaptionAt(b.transform,title,26,102,266,22,null,700);
            }
            Tile(1,"Чертежи","FolderOpen",()=>Files(true));
            Tile(2,"Цех сборки","Hangar",()=>{},true);
            Tile(3,"Ступени","Layers",()=>OpenStageDesk(false));
            Tile(4,"Карта орбит","Orbit",PortMap);
            Tile(5,"Измерения и питание","Battery",()=>SciencePlan(true));
            Tile(6,"Параметры аппарата","Scale",()=>{detailStats=true;uiDirty=true;});
            Tile(7,"Сборки","SquareStack",()=>{library=true;catalogFolded=false;uiDirty=true;});
            Tile(8,"Блокнот","NotebookPen",()=>OpenNotebook(direct:true));
            Tile(9,"Космодром","LaunchPad",PortBack);
            ui.Button(p,"Настройки",36,589,199,54,SettingsMenu,false,"Settings");
            ui.CaptionAt(p,"Tab    Меню       Esc    Назад",267,617,290,17,Secondary);
            ui.Button(p,"Вернуться в цех",583,589,409,54,PlayWorld,true,"ArrowRight",false,null,MissionKey);
        }

        OaToolWindow orderTool;
        VehicleDrawing inspectedOrder;
        int inspectedStep;

        void StageControls(int row)
        {
            if(!CanCompare || InHand || draggingEvent)return;
            var sequence=new StageSequence(Drawing);
            if(row<0 || row>=sequence.Count)return;
            if(orderTool==null)
            {
                orderTool=BenchPaper("Пуск","Команды ступени","Ступень",378,
                    new Vector2(W-592,Mathf.Max(126,H-730)));
                orderTool.Closed+=()=>{orderTool=null;inspectedOrder=null;};
            }
            if(orderTool.Folded)orderTool.ToggleFold();
            orderTool.Focus();
            inspectedStep=row;
            var paper=orderTool;
            var model=inspectedOrder=Drawing;
            var panel=paper.Rebuild($"Ступень   {sequence.Number(row):00}");
            var group=sequence[row];
            string result=StageSummary(group);
            paper.Summary(result);
            bool Current()=>orderTool==paper && paper.Visible && paper.Content==panel && panel &&
                panel.gameObject.activeInHierarchy && Drawing==model && !InHand && !draggingEvent && CanCompare;
            void Move(int to)
            {
                if(!Current())return;
                EventEdit(()=>Workbench.MoveEvent(row,to));
                if(group.Count>0)RevealAction(group[0].id);
            }
            ui.CaptionAt(panel,result,19,78,340,19,null,700);
            var unique=new HashSet<int>();
            var modules=new List<List<int>>();
            foreach(var p in group)
            {
                if(!unique.Add(p.id))continue;
                var ids=sequence.Group(p.id);
                modules.Add(ids);unique.UnionWith(ids);
            }
            int h=Mathf.Clamp(modules.Count,1,4)*48+14;
            var rows=ui.Scroll(panel,13,99,352,h,modules.Count*48);
            if(modules.Count==0)ui.CaptionAt(rows,"Пусто. Тяни действие на номер справа",9,23,321,15,Secondary);
            int i=0;
            foreach(var ids in modules)
            {
                var item=model.Find(ids[0]);
                string suffix=ids.Count>1?"   ×"+ids.Count:"";
                var hit=ui.Button(rows,item.Spec.Code+"   "+SequenceTitle(item)+suffix,3,48*i++,330,44,
                    ()=>{if(Current())PickModule(item.id);},false,SequenceIcon(item));
                var hover=hit.gameObject.AddComponent<OaHint>();
                hover.show=()=>{if(Current())Center.Workshop.Hover(ids);};
                hover.hide=()=>Center?.Workshop?.EndCommandHover();
            }
            int y=110+h;
            ui.Button(panel,"Выше",14,y,110,46,row+1<sequence.Count?()=>Move(row+1):null,
                false,"ArrowUp",false,"Выполнить позже");
            ui.Button(panel,"Ниже",130,y,110,46,row>0?()=>Move(row-1):null,
                false,"ArrowDown",false,"Выполнить раньше");
            ui.Button(panel,"Добавить",246,y,117,46,()=>{
                if(Current())EventEdit(()=>Workbench.InsertEvent(row+1));
            },false,"Plus",false,"Новая ступень выше этой");
            ui.Button(panel,"Все ступени",14,y+54,350,48,()=>{
                if(!Current())return;
                OpenStageDesk(false);
                if(group.Count>0)RevealAction(group[0].id);
            },false,"SquareStack");
            paper.SetHeight(y+117);
        }

        void WorkshopLaunch()
        {
            var plan=BuildPlan;
            bool ready=plan!=null;
            var quote=ready && Career!=null?new LaunchQuote(LaunchDrawing):default;
            var service=ready && Career!=null?Career.Needs(quote):GroundService.None;
            bool missing=ready && Career!=null && Career.Missing(quote)!=Kit.None;
            var project=ready?Career?.Technology.Missing(quote):null;
            bool blocked=project!=null || missing || service!=0;
            var frame=ui.Panel(page,W-252,H-157,235,141,ready?"Panels/Panel_Navy":"Panels/Panel_Error");
            string risk=BuildIssue??(ready?"Доставить на стартовый стол":"Проверь сборку");
            if(project!=null)risk="Дерево   ·   "+project.Title;
            else if(missing)risk="Доработка не испытана. Верни штатную деталь или открой стенд.";
            else if(service!=0)risk=NeedsMessage(service,quote);
            ui.Icon(frame,ready?"MapPin":"CircleAlert",26,23,17,ready?Lavender:Danger);
            ui.CaptionAt(frame,ready?"ПЛОЩАДКА  А":"ПРОВЕРКА",44,23,174,14,ready?Secondary:Danger,700);
            ui.Hit(frame,"Характеристики",6,4,222,34,ToggleAnalysis,null,risk);
            bool park=confirmPad && CanLeaveInOrbit;
            if(park)risk="Сохранить аппарат на орбите и запустить новый";
            string command=blocked?"Требования к запуску":park?"Оставить на орбите":confirmPad?"Заменить полёт":"На стартовую А";
            var key=ui.Hit(frame,command,7,40,221,94,ready?()=>RollOut():null,
                confirmPad || blocked?MissionKey:Primary,risk);
            Color fg=ready?Ink:Secondary;
            ui.CaptionAt(key.transform,ready?blocked?"УСЛОВИЯ":park?"ЕЩЁ ПУСК":confirmPad?"ЗАМЕНИТЬ":"ЗАПУСК":"НА СТАРТ",16,24,156,23,fg,700);
            ui.Icon(key.transform,blocked?"Wrench":"Rocket",190,24,23,fg);
            ui.Image(key.transform,null,15,46,191,1,new Color(fg.r,fg.g,fg.b,.5f));
            ui.CaptionAt(key.transform,"Δv",16,69,46,20,fg,700);
            ui.CaptionAt(key.transform,ready?$"{plan.DeltaV:N0} м/с":"—",56,69,146,20,fg,700,TextAnchor.MiddleRight);
            if(!ready || BuildIssue!=null || project!=null)
            {
                var issue=ui.Panel(page,W-611,H-146,348,54,ready?TileArt:"Panels/Strip_Error");
                ui.Icon(issue,"CircleAlert",22,27,19,ready?Warning:Danger);
                onInstrument+=()=>{
                    if(issue.gameObject.activeSelf==InHand)issue.gameObject.SetActive(!InHand);
                };
                ui.CaptionAt(issue,risk,43,27,286,16,null,600);
            }
        }
    }
}

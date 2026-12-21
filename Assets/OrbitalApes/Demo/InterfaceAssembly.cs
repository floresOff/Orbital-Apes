using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly string[] mountNames={"Сверху","Снизу","Сбоку","Свободно"};
        // Retain the old command names for recorded tours and input bindings.
        static readonly string[] categoryCommands={"LayoutGrid","ScanFace","Cylinder","Flame","Unplug","Parachute","Icons/Flight/Battery","FlaskConical"};
        static readonly string[] groupArt={"LayoutGrid","Capsule",OaSymbols.Tank,OaSymbols.Engine,"Parts",OaSymbols.Chute,"Battery","Science"};

        void InspectionPanel()
        {
            var p=inspection;
            var header=ui.Panel(page,34,32,356,68,BarArt);
            ui.Tool(header,"ArrowLeft",35,34,()=>Inspect(null),"Вернуться к чертежу    Esc");
            ui.CaptionAt(header,"Осмотр детали",67,23,245,21,null,700);
            ui.CaptionAt(header,Career==null?"Венец     /     Каталог сборки":"Базовая цена    "+Coins(LaunchQuote.BasePrice(p)),67,47,260,15,Secondary);
            var stats=ui.Panel(page,34,H-367,363,329);
            ui.CaptionAt(stats,p.Code+"    /    "+p.Size+"    /    "+p.Name,24,39,317,23,null,700);
            ui.Rule(stats,22,72,318);
            ui.Value(stats,"Масса без топлива",101,363).text=$"{p.Dry:N0} кг";
            ui.Value(stats,"Длина",133,363).text=$"{p.Height:F2} м";
            ui.Value(stats,"Диаметр узла",165,363).text=$"{p.Radius*2:F2} м";
            if(p.Motor)
            {
                ui.Value(stats,"Тяга в вакууме",197,363).text=$"{p.Engine.Thrust(0,1)/1000:F1} кН";
                ui.Value(stats,"Удельный импульс",229,363).text=$"{p.Engine.VacuumIsp:N0} с";
            }
            else if(p.Capacity>0)
            {
                ui.Value(stats,"Запас топлива",197,363).text=$"{p.Capacity:N0} кг";
                ui.Value(stats,"Полная масса",229,363).text=$"{p.Capacity+p.Dry:N0} кг";
            }
            else
            {
                string[] lines=p.Kind switch
                {
                    ModuleKind.Cabin=>new[]{"Один пилот   /   отстрел капсулы","Сверху P1, снизу H1"},
                    ModuleKind.Shield=>new[]{"18 кг расходуемого аблятора","Установка под кабиной C1"},
                    ModuleKind.Chute=>new[]{"Вытяжной и основной купола","Установка над кабиной C1"},
                    ModuleKind.Fairing=>new[]{"Установи под полезной нагрузкой","Открой форму и настрой створки"},
                    ModuleKind.Nose=>new[]{"Закрывает торец ускорителя","Снижает сопротивление в воздухе"},
                    ModuleKind.Adapter=>new[]{"Переход с 1,44 на 2,00 м","Между узкой и широкой секциями"},
                    ModuleKind.Radial=>new[]{"Парный сброс по команде или авто","Сбоку на бак, затем бак и двигатель"},
                    _ when p.Kind>=ModuleKind.Truss=>new[]{ScienceSpec.For(p).Brief,ScienceSpec.For(p).Mounting},
                    _=>new[]{"Разделение по команде или авто","Под двигателем или спутником"}
                };
                ui.CaptionAt(stats,lines[0],24,199,314,16,Lavender);
                ui.CaptionAt(stats,lines[1],24,230,314,16,Secondary);
            }
            ui.Button(stats,"Добавить в сборку",19,259,325,51,()=>{Inspect(null);PlaceModule(p.Kind);},true,"Plus");
            if(p.Instrument)
            {
                var exp=OrbitalApes.Celestial.Experiment.For(p.Kind);
                var sheet=ui.Panel(page,W-456,126,422,243,CardArt);
                ui.CaptionAt(sheet,exp.Channel+"   /   "+exp.Unit,24,36,380,19,null,700);
                Paragraph(sheet,FieldNotes.Hint(p.Kind),24,68,372,104,17);
                ui.Rule(sheet,24,174,372);
                ui.CaptionAt(sheet,$"Один замер     {exp.Joules} Дж     /     {exp.KiB} КиБ",24,206,378,17,Lavender);
            }
            var pager=ui.Panel(page,W*.5f-309,H-98,618,66,TileArt);
            bool more=inspectSet.Length>1;
            ui.Tool(pager,"ChevronLeft",38,33,more?()=>StepInspect(-1):null,"Предыдущая модель");
            ui.CaptionAt(pager,$"Деталь   {inspectIndex+1}   /   {inspectSet.Length}",68,33,149,18,null,600,TextAnchor.MiddleCenter);
            ui.Tool(pager,"ChevronRight",246,33,more?()=>StepInspect(1):null,"Следующая модель");
            ui.Image(pager,null,282,13,1,40,Line);
            ui.Button(pager,"Дальше",299,10,143,46,()=>ZoomBay(-1),false,"Minus");
            ui.Button(pager,"Ближе",451,10,155,46,()=>ZoomBay(1),false,"Plus");
            var tips=ui.Panel(page,W-372,32,337,68,BarArt);
            ui.CaptionAt(tips,"Потяни мышью, чтобы повернуть",22,23,294,16);
            ui.CaptionAt(tips,"Масштаб меняется колёсиком",22,46,298,15,Secondary);
        }

        // Scoped to the current page. Selection changes are applied in the
        // regular UI pass so they do not rebuild the bay or steal the mouse.
        Action<VehiclePart> onPartSelection;
        void BuildAssembly()
        {
            if(FairingDeskOpen){BuildFairingDesk();return;}
            if(inspection!=null){InspectionPanel();return;}
            if(!showFiles){BuildBench();return;}
            // The folder is modal. The bench remains visible but must not take
            // input, keyboard focus or controller navigation through the sheet.
            var frame=page;
            page=OaControls.Node(frame,"Фон чертежей",0,0,W,H);
            var background=page.gameObject.AddComponent<CanvasGroup>();
            background.interactable=background.blocksRaycasts=false;
            try {BuildBench();}
            finally {page=frame;}
            FilePanel();
        }

        void BuildBench()
        {
            var w=Workbench;
            var parts=Drawing.parts;
            WorkshopHeader(parts);
            onPartSelection=null;
            int lastPart=w.Selected;
            onInstrument+=()=>{
                if(w.Selected==lastPart)return;
                lastPart=w.Selected;
                onPartSelection?.Invoke(w.Active);
            };
            CatalogPanel();
            AssemblyTools();
            AssemblyStats();
            AssemblyMarkers();
            Handles();
            WorkshopStrip();
            MountBar();
            if(showTree)PartsTree();
        }

        bool catalogFolded;
        float listOffset;
        bool snapMenu;
        void MountBar()
        {
            float x=BenchLeft+288;
            var settings=ui.Panel(page,x,H-78,142,62,Strip);
            ui.Icon(settings,"ChevronLeft",17,31,16,Secondary);
            ui.Hit(settings,"ChevronLeft",1,5,32,52,()=>ChangeCopies(NextValue(symmetries,copies,-1)),null,"Предыдущая симметрия    Shift + X");
            var symmetry=ui.Image(settings,"Workshop/Symmetry_1",33,15,32,32,Accent);
            var sym=ui.CaptionAt(settings,"",64,31,45,20,Accent,700,TextAnchor.MiddleCenter);
            ui.Icon(settings,"ChevronRight",123,31,16,Secondary);
            ui.Hit(settings,"ChevronRight",33,5,108,52,()=>ChangeCopies(NextValue(symmetries,copies)),null,
                "Следующая симметрия    X    ·    Зеркало    R");
            var dock=ui.Panel(page,x+151,H-78,150,62,Strip);
            var snap=ui.Icon(dock,"Magnet",31,30,27,Accent);
            var mode=ui.CaptionAt(dock,"",51,22,72,18,Accent,700,TextAnchor.MiddleCenter);
            var faceLabel=ui.CaptionAt(dock,"",43,43,86,14,Secondary,600,TextAnchor.MiddleCenter);
            ui.Icon(dock,"ChevronUp",132,29,15,Secondary);
            ui.Hit(dock,"Крепление",2,4,146,54,()=>{snapMenu=!snapMenu;HidePartCommands();uiDirty=true;},null,
                "Режим крепления, привязка и шаг перемещения");
            int prev=0,last=-1;float lastAngle=-1;
            onInstrument+=()=>{
                if(prev!=copies)
                {
                    sym.text=copies<0?"Зерк.":"×"+copies;prev=copies;
                    symmetry.sprite=ui.Kit.Art("Workshop/Symmetry_"+(copies<0?"Mirror":copies.ToString()));
                }
                int state=(int)nextMount+(angleLock?4:0);
                if(last!=state || lastAngle!=bayAngle)
                {
                    int angle=angleLock?(int)bayAngle:0;
                    faceLabel.text=freeMode?"Свободно":nextMount==Mount.Side?"Сбоку":nextMount==Mount.Top?"Сверху":"Авто";
                    mode.text=angleLock?angle+"°":"Выкл";
                    mode.color=snap.color=angleLock?Accent:Secondary;
                    snap.sprite=ui.Kit.Art(angle==1?"Icons/Magnet":"Workshop/Snap_"+angle);
                    last=state;lastAngle=bayAngle;
                }
            };
            if(!snapMenu)return;
            var box=ui.Panel(page,x,H-394,314,294);
            ui.CaptionAt(box,"Крепление",18,31,228,20,null,700);
            ui.Tool(box,"X",281,31,()=>{snapMenu=false;uiDirty=true;},"Закрыть");
            for(int i=0;i<4;i++)
            {
                var face=(Mount)i;
                ui.Button(box,face==Mount.Bottom?"Авто":mountNames[i],16+i%2*144,62+i/2*50,137,44,
                    ()=>{nextMount=face;snapMenu=false;previewValid=false;uiDirty=true;},false,null,nextMount==face);
            }
            ui.CaptionAt(box,"Сетка",20,197,136,17,Secondary);
            ui.Button(box,bayStep==0?"Плавно":$"{bayStep:0.##} м",162,174,132,44,()=>{
                bayStep=NextValue(distances,bayStep);previewValid=false;uiDirty=true;});
            ui.Button(box,"Привязка",16,231,137,44,()=>{
                angleLock=!angleLock;previewValid=false;uiDirty=true;},false,null,angleLock);
            ui.Button(box,bayAngle+"°",162,231,132,44,()=>{
                bayAngle=NextValue(angles,bayAngle);angleLock=true;previewValid=false;uiDirty=true;});
        }
        void CabinFeet(VehiclePart p,RectTransform card)
        {
            int number=Drawing.parts.Count(q=>q.parent==p.id && q.kind==ModuleKind.LandingLeg);
            if(number>0)
            {
                ui.Button(card,$"Опоры   × {number}    ·    {number*12} кг",13,73,325,42,
                    ()=>PickModule(Drawing.parts.Find(q=>q.parent==p.id && q.kind==ModuleKind.LandingLeg).id),
                    false,"LandingGear",false,"Выбрать первую опору. Измени положение или сними группу.");
                return;
            }
            if(!KnownPart(ModuleKind.LandingLeg))
            {
                ui.Button(card,"Опоры G2",13,73,325,42,()=>FindTechnology(ModuleKind.LandingLeg),
                    false,"Lock",false,"Открыть условия разработки");
                return;
            }
            ui.Button(card,p.modularGear?"Установить 4 опоры":"Заменить опоры на G2",13,73,325,42,()=>{
                if(Workbench.Selected!=p.id)return;
                if(!Workbench.FindEquipmentSeat(PartSpec.Get(ModuleKind.LandingLeg),4,45,out var angle,out var band))
                {RefreshDrawing("Освободи нижний пояс C1");return;}
                Workbench.Add(ModuleKind.LandingLeg,Mount.Side,4,angle,height:band);
                Workbench.Selected=p.id;
                RefreshDrawing("G2  × 4   ·   +48 кг   ·   Можно снять через отмену");
            },false,"LandingGear",false,p.modularGear?"По нижнему поясу под углом 45°. Можно ставить по одной из раздела спасения.":
                "У старой кабины 4 штатные опоры. При замене вернутся отдельные детали массой 48 кг.");
        }

        void AssemblyStats()
        {
            if(Drawing.parts.Count==0){EmptyWorkshop();return;}
            EventStack(W-376,H-483);
            var parts=LaunchDrawing.parts;
            var plan=BuildPlan;
            WorkshopLaunch();
            float x=ShortStack?W-552:W-376;
            RectTransform card=null;
            void Inspector(VehiclePart p)
            {
                if(card)
                {
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
                if(detailStats)
                {
                    card=ui.Panel(page,x,H-362,352,183);
                    ui.Value(card,"Топливо",26,352).text=$"{parts.Sum(q=>q.Fuel):N0} кг";
                    ui.Value(card,"Тяга у моря",56,352).text=plan==null?"—":$"{(plan.InitialFeed.Engines.Count==0?0:plan.InitialFeed.Engine.Thrust(101325,1)/1000):N1} кН";
                    ui.Value(card,"Высота",86,352).text=$"{LaunchDrawing.Bounds().size.y:F2} м";
                    ui.CaptionAt(card,parts.Count+" дет.   ·   "+(plan?.Stages.Any(s=>s.Crossfeed)==true?
                        "Питание из ускорителей":"Δv в вакууме"),18,113,322,15,Secondary);
                    ui.Button(card,"Центр масс",12,134,160,40,()=>{showMass=!showMass;uiDirty=true;},false,"Crosshair",showMass);
                    ui.Button(card,"Центр тяги",180,134,160,40,()=>{showThrust=!showThrust;uiDirty=true;},false,"ArrowUpFromDot",showThrust);
                    return;
                }
                if(p==null)return;
                bool gizmo=buildTool!=BuildTool.Select;
                bool stage=StageSequence.IsCut(p);
                bool fill=p.Spec.Capacity>0;
                bool link=Workbench.Partners>1;
                bool shell=FairingProfile.IsBase(p);
                var kit=PartUpgrade.For(p.kind);
                float height=gizmo?175:stage || fill || link || shell || kit!=null || p.kind==ModuleKind.Cabin?130:78;
                card=ui.Panel(page,x,H-179-height,352,height);
                ui.CaptionAt(card,p.Spec.Code+"   "+p.Spec.Name,17,25,226,18,null,700);
                ui.Icon(card,"ChevronDown",268,25,18,Secondary);
                ui.Hit(card,"Действия детали",7,4,284,64,()=>TogglePartCommands(true),null,"Копировать, отсоединить или удалить");
                ui.Tool(card,"LocateFixed",318,28,()=>FrameVehicle(true),"Приблизить деталь    Shift+F");
                string joint=LaunchDrawing.Find(p.id)==null?"В цехе":link?"Группа × "+Workbench.Partners:p.parent==0?"Корень":"Связь   "+Drawing.Find(p.parent).Spec.Code;
                string detail=$"{p.Spec.Size}    ·    № {p.id}    ·    {joint}    ·    {p.Spec.Dry:N0} кг";
                if(shell)
                {
                    var skin=new FairingProfile(p,Drawing.parts);
                    detail=$"{PartSpec.SizeForDiameter(2*skin.Radius)}  Ø {skin.Radius*2:N2} м   ·   {skin.Count} ств.   ·   {skin.Mass+p.Spec.Dry:N0} кг";
                }
                ui.CaptionAt(card,detail,17,53,314,15,Secondary);
                if(gizmo)
                {
                    bool rotate=buildTool==BuildTool.Rotate;
                    void Increment(int sign)
                    {
                        if(rotate)EditBranch(()=>RotateBranch(Workbench,Quaternion.AngleAxis(sign*bayAngle,BuildAxis)));
                        else EditBranch(()=>TranslateBranch(Workbench,BuildAxis*((bayStep==0?.01f:bayStep)*sign)));
                    }
                    ui.Button(card,rotate?"Угол":"Сдвиг",14,72,80,40,()=>SetBuildTool(rotate?BuildTool.Translate:BuildTool.Rotate));
                    ui.Button(card,"XYZ"[axisFilter].ToString(),99,72,44,40,()=>{axisFilter=(axisFilter+1)%3;uiDirty=true;},false,null,true);
                    ui.Button(card,"−",148,72,45,40,()=>Increment(-1));
                    ui.Button(card,rotate?bayAngle+"°":bayStep==0?"Плавно":$"{bayStep:0.##} м",197,72,89,40,()=>{
                        if(rotate)bayAngle=NextValue(angles,bayAngle);
                        else bayStep=NextValue(distances,bayStep);
                        uiDirty=true;
                    },false,null,false,"Изменить шаг");
                    ui.Button(card,"+",292,72,45,40,()=>Increment(1));
                    ui.Button(card,localAxes?"Локально":"По цеху",14,121,148,41,()=>{localAxes=!localAxes;uiDirty=true;},false,null,localAxes,"Система координат");
                    ui.Button(card,"Готово",171,121,165,41,()=>SetBuildTool(BuildTool.Select),false,"Check");
                }
                else if(kit!=null)UpgradeButton(card,p,kit,link);
                else if(p.kind==ModuleKind.Cabin)CabinFeet(p,card);
                else if(shell)
                    ui.Button(card,"Форма и раскрытие",13,73,link?258:325,42,EditFairing,false,"SlidersHorizontal");
                else if(fill)
                {
                    void Fill(float change)=>EditBranch(()=>Workbench.SetFill(change));
                    ui.Button(card,"−",13,73,44,42,()=>Fill(-.1f));
                    ui.CaptionAt(card,$"Заправка   {p.fill:P0}",62,94,link?146:222,16,null,600,TextAnchor.MiddleCenter);
                    ui.Button(card,"+",link?220:293,73,44,42,()=>Fill(.1f));
                }
                else if(stage)
                    ui.Button(card,p.automatic?"Авто   /   пустой бак":"Вручную   /   по команде",13,73,link?258:325,42,
                        ()=>EditBranch(Workbench.ToggleAutomatic),false,OaSymbols.Part(p.kind),p.automatic);
                else if(link)
                    ui.CaptionAt(card,"Действия для всей группы",18,94,232,16,Secondary);
                if(!gizmo && link)
                    ui.Tool(card,"Unlink",307,94,()=>EditBranch(Workbench.Unlink),"Отвязать от симметрии");
            }
            Inspector(Picked);
            onPartSelection+=Inspector;
            onInstrument+=()=>{
                if(!card)return;
                var area=new Rect(x,-card.anchoredPosition.y,card.sizeDelta.x,card.sizeDelta.y);
                bool covered=groupPanel is {Flight:false} g && g.Paper.Visible && g.Paper.Bounds.Overlaps(area);
                if(card.gameObject.activeSelf==covered)card.gameObject.SetActive(!covered);
            };
        }

        void AssemblyMarkers()
        {
            var layerUi=OaControls.Node(page,"Узлы",0,0,W,H);
            void Pin(V where,string icon,string label,Color ink,VehiclePart host=null,Mount face=Mount.Free,bool occupied=false)
            {
                int module=host?.id??0;
                var node=OaControls.Node(layerUi,icon,0,0,34,34);
                ui.Icon(node,icon,17,17,24,ink);
                if(label!=null)
                {
                    ui.Image(node,Cell,35,0,104,34);
                    ui.CaptionAt(node,label,41,17,93,15,ink,700);
                }
                onInstrument+=()=>{
                    if(Center?.Workshop==null)return;
                    if(module!=0 && (buildTool!=BuildTool.Select || freeMode || draggedIds.Contains(module) ||
                        (InHand?!OffersGuide(host,face,occupied):occupied || module!=Workbench.Selected)))
                    {
                        if(node.gameObject.activeSelf)node.gameObject.SetActive(false);
                        return;
                    }
                    var point=lens.WorldToScreenPoint(Center.Workshop.Root.TransformPoint(where));
                    float x=point.x*W/Screen.width,y=H-point.y*H/Screen.height;
                    bool available=point.z>0 && x>(catalogFolded?98:468) && x<W-419 && y>100 && y<H-110 &&
                        (module==0 || module==Workbench.Selected || draggingPart.HasValue || dragged) &&
                        !showFiles && !showTree;
                    if(node.gameObject.activeSelf!=available)node.gameObject.SetActive(available);
                    if(available)node.localScale=module!=0 && module==joinHost && dragged?V.one*1.35f:V.one;
                    if(available)node.anchoredPosition=new Vector2(x-17,17-y);
                };
            }
            var snapPin=OaControls.Node(layerUi,"Точка контакта",0,0,34,34);
            var pip=ui.Icon(snapPin,"Crosshair",17,17,30,Success);
            onInstrument+=()=>{
                bool shown=InHand && joinHost!=0 && Ghost!=null && !showFiles;
                if(snapPin.gameObject.activeSelf!=shown)snapPin.gameObject.SetActive(shown);
                if(!shown)return;
                var screen=ScreenPoint(joinPoint);
                snapPin.anchoredPosition=new Vector2(screen.x*W/Screen.width-17,screen.y*H/Screen.height-H+17);
                pip.color=HintInvalid?Warning:Success;
            };
            foreach(var p in Drawing.parts)
            {
                if(p.kind==ModuleKind.Radial)
                {
                    if(!Drawing.parts.Any(q=>q.parent==p.id))Pin(Side(p,0),"Plus",null,Success,p,Mount.Side);
                }
                else
                {
                    if(SocketOpen(p,Mount.Top,false))Pin(p.Top,"CircleDashed",null,Success,p,Mount.Top);
                    if(SocketOpen(p,Mount.Bottom,false))Pin(p.Bottom,"CircleDashed",null,Success,p,Mount.Bottom);
                    else if(SocketOpen(p,Mount.Bottom,true))Pin(p.Bottom,"Plus",null,Lavender,p,Mount.Bottom,true);
                }
            }
            if(showMass && LaunchDrawing.parts.Count>0)
            {
                var mass=LaunchDrawing.parts.Sum(p=>p.Spec.Dry+p.Fuel);
                V com=V.zero;
                foreach(var p in LaunchDrawing.parts)
                {
                    com+=(p.position+p.Axis*p.Spec.CentreOffset)*(float)(p.Spec.Dry/mass);
                    com+=(p.Bottom+p.Axis*(p.Spec.Height*p.fill*.5f))*(float)(p.Fuel/mass);
                }
                if(BuildPlan!=null)
                {
                    var s=BuildPlan.Stages[0];
                    com=s.AxisOrigin+V.up*(float)s.MassAt(s.Capacity).Centre;
                }
                Pin(com,"Crosshair","ЦМ",Warning);
            }
            if(showThrust && BuildPlan!=null)
            {
                var s=BuildPlan.Stages[0];
                Pin(s.AxisOrigin+V.up*(float)s.Pivot,"ArrowUpFromDot","Тяга",OaTheme.Focus);
            }
        }
        void PartsTree()
        {
            var tree=ui.Panel(page,W-832,116,407,H-238);
            ui.CaptionAt(tree,"Структура аппарата",22,37,294,21,null,700);
            ui.Tool(tree,"X",370,37,()=>{showTree=false;uiDirty=true;},"Закрыть");
            var list=ui.Scroll(tree,12,74,383,H-330,Drawing.parts.Count*52+12);
            int i=0;
            foreach(var root in Drawing.parts.Where(p=>p.parent==0))
            foreach(var p in Drawing.Branch(root.id))
            {
                int level=0;
                for(int id=p.parent;id>0;id=Drawing.Find(id).parent)level++;
                int indent=Math.Min(level,5)*14;
                string prefix=p.parent==0?LaunchDrawing.Find(p.id)!=null?"Старт":"Цех":$"{p.parent} ›";
                ui.Button(list,$"{prefix}  {p.id}   {p.Spec.Name}",8+indent,6+i++*52,356-indent,46,()=>PickModule(p.id),false,
                    OaSymbols.Part(p.kind),Workbench.Selected==p.id);
            }
        }

        // Templates are immutable. Derive their requirements from the same
        // quote as rollout and keep only the numbers while browsing.
        readonly Dictionary<string,LaunchQuote> examplePrices=new();

        void FilePanel()
        {
            void Close()=>Files(false);
            var shade=Ink;
            shade.a=.7f;
            ui.Image(page,null,0,0,W,H,shade);
            // Do not put an invisible screen-sized button behind the panel.
            float left=(W-1104)*.5f,top=(H-702)*.5f;
            void Edge(string name,float x,float y,float width,float height)
            {
                var outside=ui.Hit(page,name,x,y,width,height,Close);
                outside.transition=Selectable.Transition.None;
                outside.targetGraphic.color=Color.clear;
            }
            Edge("Закрыть чертежи",0,0,left,H);
            Edge("Справа от чертежей",W-left,0,left,H);
            Edge("Над чертежами",left,0,1104,top);
            Edge("Под чертежами",left,H-top,1104,top);
            var panel=ui.Panel(page,left,top,1104,702);
            ui.Icon(panel,"FolderOpen",47,43,26,Lavender);
            ui.CaptionAt(panel,"Чертежи",77,43,304,24,null,700);
            ui.Tool(panel,"X",1062,43,Close,"Закрыть");
            ui.Rule(panel,28,80,1048);
            ui.Image(panel,null,574,107,1,564,Line);

            ui.CaptionAt(panel,"Имя аппарата",32,118,348,18,null,700);
            var name=ui.Field(panel,draftName,30,141,514,false);
            name.name="Имя чертежа";
            name.characterLimit=24;
            name.onValueChanged.AddListener(value=>draftName=value);
            ui.CaptionAt(panel,"Мои чертежи",32,220,239,18,null,700);
            ui.CaptionAt(panel,"Выбери ячейку для записи",254,220,288,15,Secondary,500,TextAnchor.MiddleRight);
            for(int i=0;i<DrawingSlots;i++)
            {
                int index=i;
                string key=Slot(index);
                bool present=PlayerPrefs.HasKey(key);
                string title=present?PlayerPrefs.GetString(key+".title","Без названия"):"Свободно";
                float y=245+i*61;
                var cell=ui.Hit(panel,$"{i+1:00}     {title}",30,y,355,51,()=>{
                    slot=index;replaceSlot=-1;uiDirty=true;
                },i==slot?Active:SecondaryButton,"Выбрать ячейку для записи");
                ui.CaptionAt(cell.transform,$"{i+1:00}",17,26,34,15,i==slot?OaTheme.Text:Secondary);
                ui.CaptionAt(cell.transform,title,58,26,278,17,present || i==slot?OaTheme.Text:Secondary);
                ui.Button(panel,"Открыть",394,y,150,51,present?()=>ReadDrawing(index):null,false,"FolderOpen");
            }
            bool confirm=replaceSlot==slot;
            string note=confirm?$"Заменить чертёж в ячейке {slot+1:00}? Старый будет утрачен.":
                !OwnsSlot && PlayerPrefs.HasKey(Slot(slot))?"Для замены потребуется подтверждение.":
                $"Чертёж сохранится в ячейке {slot+1:00}.";
            ui.CaptionAt(panel,note,32,579,514,16,confirm?Warning:Secondary);
            ui.Button(panel,"Новый чертёж",30,612,241,56,()=>{showFiles=false;ClearVehicle();},false,"Plus");
            ui.Button(panel,confirm?"Заменить":"Сохранить",284,612,260,56,StoreDrawing,true,"Save");

            bool simple=NewCatalogue;
            bool archive=simple && expeditionDesigns;
            if(simple)
            {
                ui.Button(panel,"Первые полёты",600,96,226,46,()=>{expeditionDesigns=false;uiDirty=true;},
                    false,"Rocket",!archive);
                ui.Button(panel,"Экспедиции",838,96,234,46,()=>{expeditionDesigns=true;uiDirty=true;},
                    false,"Telescope",archive);
                ui.CaptionAt(panel,"Чертёж",609,169,193,15,Secondary);
                ui.CaptionAt(panel,"Выкатка",871,169,88,15,Secondary,600,TextAnchor.MiddleRight);
                ui.CaptionAt(panel,"Детали",960,169,92,15,Secondary,600,TextAnchor.MiddleCenter);
            }
            else ui.CaptionAt(panel,"Готовые примеры",605,118,443,18,null,700);
            int row=0;
            int pitch=simple?80:75;
            void Example(string title,string icon,string description,Action open,Func<VehicleWorkshop> create)
            {
                float y=(simple?188:141)+row++*pitch;
                bool locked=false;
                string hint=description,count=null;
                long cost=0;
                if(simple)
                {
                    var invoice=DesignCost(title,create);
                    cost=invoice.Total;
                    var plan=Career.Technology.Missing(invoice);
                    var works=Career.Needs(invoice);
                    locked=plan!=null || works!=GroundService.None;
                    int unlocked=0,all=0;
                    foreach(var part in PartSpec.All)
                    {
                        if(!invoice.Contains(part.Kind))continue;
                        all++;
                        if(KnownPart(part.Kind))unlocked++;
                    }
                    count=unlocked+" / "+all;
                    if(plan!=null)hint="Можно открыть для примерки. Не хватает деталей для запуска. Начни с «"+plan.Title+"».";
                    else if(locked)hint=NeedsMessage(works,invoice);
                }
                var item=ui.Hit(panel,title,600,y,473,pitch-4,open,null,hint);
                if(simple)ui.CaptionAt(item.transform,Coins(cost),259,pitch*.5f,100,16,
                    cost>Career.Balance?Warning:Secondary,600,TextAnchor.MiddleRight);
                ui.Image(item.transform,Cell,6,pitch*.5f-22,44,44);
                ui.Icon(item.transform,icon,28,pitch*.5f,22,Lavender);
                ui.CaptionAt(item.transform,title,67,pitch*.5f-13,simple?190:354,18,null,700);
                ui.CaptionAt(item.transform,description,67,pitch*.5f+10,simple?193:354,15,Secondary,500);
                if(simple)ui.CaptionAt(item.transform,count,358,pitch*.5f,77,16,
                    locked?Secondary:Success,600,TextAnchor.MiddleCenter);
                ui.Icon(item.transform,locked?"Lock":"ChevronRight",451,pitch*.5f-2,20,Secondary);
                if(row<(simple?archive?6:5:7))ui.Rule(panel,670,y+pitch-2,393);
            }
            if(simple && !archive)
            {
                Example("Прыжок","Rocket","Кабина с куполом",()=>LoadStarter(false),()=>StarterVehicle());
                Example("Воздух","Pressure","M1 и M3 на баке",()=>LoadStarter(true),()=>StarterVehicle(true));
                Example("Стриж","Radio","Зонд с отделением",()=>LoadScout(false),()=>ScoutVehicle(false));
                Example("Вектор","Rocket","Две ступени и кабина",()=>LoadExample(false),ExampleVehicle);
                Example("Маяк","Satellite","Спутник с G1 и связью",()=>LoadScout(true),()=>ScoutVehicle(true));
                ui.Rule(panel,607,597,457);
                ui.Icon(panel,"Undo2",626,635,21,Lavender);
                ui.CaptionAt(panel,"Любой пример можно изменить или отменить.",652,622,410,16);
                ui.CaptionAt(panel,"Оплата только при выкатке.",652,647,410,16,Secondary);
                return;
            }
            if(!simple)Example("Вектор","Rocket","Две ступени и кабина",()=>LoadExample(false),ExampleVehicle);
            Example("Стрела",OaSymbols.Engine,simple?"Два ускорителя":"Два боковых ускорителя",()=>LoadExample(true),HeavyVehicle);
            Example("Спектр","Microscope",simple?"Лаборатория":"Несколько приборов на борту",LoadResearch,ResearchVehicle);
            Example("Компас","Magnet",simple?"Магнитная съёмка":"Магнитная съёмка с орбиты",()=>LoadLab(true),CompassVehicle);
            Example("Меридиан","Aperture","Четыре типа оптики",()=>LoadObservatory(false),()=>OpticalVehicle(false));
            Example("Обсерватория","Telescope",simple?"Спектрометр и O5":"Телескоп и спектрометр",()=>LoadObservatory(true),()=>OpticalVehicle(true));
            Example("Носитель","Fairing",simple?"O5 под обтекателем":"Телескоп под обтекателем",LoadCarrier,CarrierVehicle);
        }
    }
}

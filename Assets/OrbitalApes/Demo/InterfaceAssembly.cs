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
        static readonly string[] groups={"Все детали","Кабины","Баки","Двигатели","Конструкция","Возвращение"};
        static readonly string[] groupArt={"LayoutGrid","ScanFace","Cylinder","Flame","Unplug","Umbrella"};
        static int Category(PartSpec p)=>p.Motor?3:p.Capacity>0?2:p.Seats>0?1:(p.Kind==ModuleKind.Chute || p.Kind==ModuleKind.Shield)?5:4;

        void InspectionPanel()
        {
            var p=inspection;
            var header=ui.Panel(page,34,32,356,68,BarArt);
            ui.Tool(header,"ArrowLeft",35,34,()=>Inspect(null),"Вернуться к чертежу    Esc");
            ui.CaptionAt(header,"Осмотр детали",67,23,245,21,null,700);
            ui.CaptionAt(header,"Венец     /     Каталог сборки",67,47,260,15,Secondary);
            var stats=ui.Panel(page,34,H-367,363,329);
            ui.CaptionAt(stats,p.Code+"    /    "+p.Name,24,39,317,23,null,700);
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
                    ModuleKind.Nose=>new[]{"Закрывает торец ускорителя","Снижает сопротивление в воздухе"},
                    ModuleKind.Adapter=>new[]{"Переход с 1,44 на 2,00 м","Между узкой и широкой секциями"},
                    ModuleKind.Radial=>new[]{"Парный сброс по команде или авто","Сбоку на бак, затем бак и двигатель"},
                    _=>new[]{"Разделение по команде или авто","Ставится под верхним двигателем"}
                };
                ui.CaptionAt(stats,lines[0],24,199,314,16,Lavender);
                ui.CaptionAt(stats,lines[1],24,230,314,16,Secondary);
            }
            ui.Button(stats,"Добавить в сборку",19,259,325,51,()=>{Inspect(null);PlaceModule(p.Kind);},true,"Plus");
            var pager=ui.Panel(page,W*.5f-188,H-98,376,62,TileArt);
            ui.Tool(pager,"ChevronLeft",39,31,()=>StepInspect(-1),"Назад   ←");
            ui.CaptionAt(pager,$"Деталь   {(int)p.Kind+1:00}   /   {PartSpec.All.Count:00}",81,31,213,18,null,600,TextAnchor.MiddleCenter);
            ui.Tool(pager,"ChevronRight",337,31,()=>StepInspect(1),"Вперёд   →");
            var tips=ui.Panel(page,W-372,32,337,68,BarArt);
            ui.CaptionAt(tips,"Мышь   /   вращение и масштаб",22,23,294,16);
            ui.CaptionAt(tips,"H   Скрыть панели       Esc   К сборке",22,46,298,15,Secondary);
        }

        // Scoped to the current page. Selection changes are applied in the
        // regular UI pass so they do not rebuild the bay or steal the mouse.
        Action<VehiclePart> onPartSelection;
        void BuildAssembly()
        {
            if(inspection!=null){InspectionPanel();return;}
            var w=Workbench;
            var parts=Drawing.parts;
            int seats=parts.Sum(p=>p.Spec.Seats);
            var title=ui.Panel(page,32,28,385,68,BarArt);
            ui.Tool(title,"ArrowLeft",36,34,PortBack,"Космодром «Венец»    Esc");
            ui.CaptionAt(title,"Цех вертикальной сборки",71,23,278,20,null,700);
            ui.CaptionAt(title,"Космодром «Венец»",71,47,255,15,Secondary);
            ui.Tool(title,"Map",350,34,PortMap,"Орбитальная карта    M");

            var file=ui.Panel(page,W*.5f-266,18,532,58,TileArt);
            ui.Tool(file,"FolderOpen",35,29,()=>Files(!showFiles),"Чертежи");
            ui.CaptionAt(file,draftName,70,30,189,20,null,700);
            ui.Tool(file,"Pencil",266,29,()=>Files(true),"Имя и файлы");
            bool saved=OwnsSlot && lastWritten==Drawing.Encode() && PlayerPrefs.GetString(Slot(slot)+".title")==draftName;
            ui.Icon(file,saved?"Check":"CircleDashed",311,29,18,saved?Success:Secondary);
            ui.CaptionAt(file,saved?"Сохранено":"Черновик",329,30,122,16,Secondary);
            ui.Tool(file,"Save",489,29,StoreDrawing,"Сохранить     Ctrl + S");

            var go=ui.Panel(page,W-408,28,376,68,BarArt);
            ui.Icon(go,"UsersRound",35,34,24);
            ui.CaptionAt(go,seats+" мест.",59,35,65,17);
            bool ready=BuildPlan!=null && BuildPlan.LaunchTwr>1;
            ui.Button(go,confirmPad?"Заменить полёт":"На стартовую А",126,8,240,52,
                ready?()=>RollOut():null,ready,"Rocket",false,ready?"Доставить на стартовый стол":BuildIssue??"Не хватает тяги");

            onPartSelection=null;
            int lastPart=w.Selected;
            onInstrument+=()=>{
                if(w.Selected==lastPart)return;
                lastPart=w.Selected;
                onPartSelection?.Invoke(w.Active);
            };
            CatalogPanel();
            var tools=ui.Panel(page,437,116,64,555);
            void Tool(int i,string icon,Action click,string help,bool active=false)
            {
                if(active)ui.Image(tools,Active,6,i*54+10,52,48);
                ui.Tool(tools,icon,32,i*54+34,click,help);
            }
            void SwitchTool(BuildTool mode){buildTool=mode;uiDirty=true;}
            Tool(0,"MousePointer2",()=>SwitchTool(BuildTool.Select),"Выбор и стыковка",buildTool==BuildTool.Select);
            Tool(1,"Move",()=>SwitchTool(BuildTool.Translate),"Сместить группу",buildTool==BuildTool.Translate);
            Tool(2,"Rotate3D",()=>SwitchTool(BuildTool.Rotate),"Вращать группу",buildTool==BuildTool.Rotate);
            Tool(3,"Copy",()=>EditBranch(w.Duplicate,true),"Копировать ветвь    Ctrl + D");
            Tool(4,"Unplug",()=>EditBranch(()=>w.Edit(p=>p.parent=0)),"Отстыковать ветвь");
            Tool(5,"Target",()=>EditBranch(w.Root),"Сделать корневой");
            Tool(6,"X",()=>EditBranch(w.Delete,true),"Удалить ветвь    Del");
            Tool(7,"Undo2",w.CanUndo?()=>EditBranch(()=>w.History(false),true):null,"Отменить    Ctrl + Z");
            Tool(8,"Redo2",w.CanRedo?()=>EditBranch(()=>w.History(true),true):null,"Повторить    Ctrl + Y");

            Tool(9,"Minus",ExtractModule,"Извлечь деталь и сомкнуть стык");
            if(nextMount==Mount.Side)
            {
                var clock=ui.Panel(page,434,H-213,248,112,CardArt);
                ui.CaptionAt(clock,"Положение по окружности",17,25,215,15,Secondary);
                ui.Button(clock,"−",14,49,49,46,()=>SetSideAngle(-bayAngle));
                ui.CaptionAt(clock,$"{sideAngle:0}°",68,72,112,17,null,700,TextAnchor.MiddleCenter);
                ui.Button(clock,"+",185,49,49,46,()=>SetSideAngle(bayAngle));
            }
            AssemblyStats();
            AssemblyMarkers();
            var foot=ui.Panel(page,W/2-332,H-87,664,54,TileArt);
            if(notice!=null)ui.CaptionAt(foot,notice,19,27,519,16,OaTheme.Focus,600);
            else ui.CaptionAt(foot,"ПКМ   Обзор     ·     СКМ   Сдвиг     ·     Колесо   Масштаб",22,27,484,16,Secondary);
            ui.Button(foot,"В кадр   F",532,6,123,42,()=>FrameVehicle());
            if(showTree)PartsTree();
            if(showFiles)FilePanel();
        }

        int catalogPage;
        void CatalogPanel()
        {
            var panel=ui.Panel(page,32,116,385,H-266);
            ui.CaptionAt(panel,"Детали",26,37,206,25,null,700);
            var count=ui.CaptionAt(panel,"",181,38,128,16,Secondary,500,TextAnchor.MiddleCenter);
            Action<int> flip=null;
            ui.Tool(panel,"ChevronLeft",167,38,()=>flip(-1),"Назад");
            ui.Tool(panel,"ChevronRight",330,38,()=>flip(1),"Ещё детали");
            var field=ui.Field(panel,search,20,73,345,false);
            field.characterLimit=32;
            var placeholder=ui.CaptionAt(field.transform,"Найти деталь",14,21,262,16,Secondary);
            field.placeholder=placeholder;
            placeholder.enabled=search.Length==0;
            ui.Icon(field.transform,"Search",318,21,21,Secondary);
            for(int i=0;i<groups.Length;i++)
            {
                int group=i;
                ui.Image(panel,partGroup==i?Active:Cell,20+i*59,131,49,46);
                ui.Tool(panel,groupArt[i],44+i*59,154,()=>{partGroup=group;catalogPage=0;search="";uiDirty=true;},groups[i]);
            }
            ui.Rule(panel,20,192,345);
            var rows=new List<(RectTransform image,PartSpec part)>();
            int pageSize=Mathf.Clamp((int)((H-480)/70),5,PartSpec.All.Count);
            float h=Mathf.Min(96,(H-480)/pageSize);
            foreach(var spec in PartSpec.All)
            {
                var kind=spec.Kind;
                var row=OaControls.Node(panel,spec.Name,15,0,355,h);
                rows.Add((row,spec));
                var highlight=ui.Image(row,Active,0,2,355,h-4,new Color(1,1,1,.46f));
                highlight.enabled=Picked?.kind==kind;
                onPartSelection+=p=>highlight.enabled=p?.kind==kind;
                ui.Image(row,Cell,9,h/2-26,52,52);
                var thumb=OaControls.Node(row,"Модель",8,h/2-27,54,54).gameObject.AddComponent<RawImage>();
                thumb.texture=Center.Workshop.Kit.Icon(spec);thumb.raycastTarget=false;
                ui.CaptionAt(row,spec.Name,73,h/2-11,223,17,null,700);
                ui.CaptionAt(row,spec.Dry<100?$"{spec.Dry} кг":$"{spec.Dry*.001:0.###} т",234,h/2+13,68,14,Secondary,500,TextAnchor.MiddleRight);
                string key=kind==ModuleKind.Radial?"Пусковые ускорители":
                    kind==ModuleKind.Nose?"Носовой   ·   Ø 2 м":
                    kind==ModuleKind.Adapter?"Ø 1,44   /   2 м":spec.Motor?$"{spec.Engine.Thrust(101325,1)/1000:0} кН   ·   у моря":
                    spec.Capacity>0?$"{spec.Capacity:N0} кг   ·   Ø {spec.Radius*2:0.##} м":
                    spec.Kind==ModuleKind.Shield?"Аблятор   ·   под кабиной":spec.Seats>0?"1 место   ·   щит отдельно":spec.Kind==ModuleKind.Decoupler?
                    "Кольцо   ·   Ø 2 м":"Купол   ·   автоспуск";
                ui.CaptionAt(row,key,73,h/2+13,161,14,Secondary);
                ui.Rule(row,12,h-1,332);
                var b=ui.Hit(row,spec.Code,0,0,303,h,()=>PlaceModule(kind),null,"Нажми или перетащи к стыку");
                ui.Tool(row,"Search",327,h/2,()=>Inspect(spec),"Осмотреть деталь");
                var move=b.gameObject.AddComponent<CatalogDrag>();
                move.begin=p=>BeginPart(kind,p);move.drag=PreviewDrop;move.drop=EndDrop;
            }
            void Filter(string value)
            {
                if(search!=value)catalogPage=0;
                search=value;
                int n=0;
                bool Match(PartSpec p)=>(partGroup==0 || Category(p)==partGroup) &&
                    (p.Name+" "+p.Code).IndexOf(value.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
                int hits=rows.Count(pair=>Match(pair.part));
                int pages=Math.Max(1,(hits+pageSize-1)/pageSize);
                catalogPage=Math.Min(catalogPage,pages-1);
                flip=delta=>{catalogPage=(catalogPage+pages+delta)%pages;Filter(search);};
                foreach(var (image,part) in rows)
                {
                    bool show=Match(part);
                    int index=n;
                    if(show)n++;
                    show=show && index/pageSize==catalogPage;
                    image.gameObject.SetActive(show);
                    if(show)image.anchoredPosition=new Vector2(15,-201-index%pageSize*h);
                }
                count.text=pages>1?$"{catalogPage+1} / {pages}    ·    {hits} шт.":$"{hits} из {rows.Count}";
            }
            Filter(search);field.onValueChanged.AddListener(Filter);

            var settings=ui.Panel(page,32,H-134,385,104,CardArt);
            ui.CaptionAt(settings,"Симметрия",18,27,150,15,Secondary);
            ui.CaptionAt(settings,"Крепление",204,27,154,15,Secondary);
            ui.Image(settings,Cell,17,47,167,42);
            void Sym(int dir)
            {
                copies=NextValue(symmetries,copies,dir);
                if(copies!=1)nextMount=Mount.Side;
                uiDirty=true;
            }
            ui.Tool(settings,"ChevronLeft",39,68,()=>Sym(-1),"Назад");
            ui.Tool(settings,"ChevronRight",162,68,()=>Sym(1),"Радиальная / зеркальная");
            ui.CaptionAt(settings,copies<0?"Зеркало":"× "+copies,58,68,84,17,Lavender,700,TextAnchor.MiddleCenter);
            ui.Button(settings,mountNames[(int)nextMount],201,47,165,42,()=>{
                nextMount=(Mount)(((int)nextMount+1)%4);
                uiDirty=true;
            },false,"Magnet");
        }
        void AssemblyStats()
        {
            float x=W-408;
            var parts=Drawing.parts;
            var stack=BuildPlan?.Stages[0];
            float panelHeight=Mathf.Clamp(H-784,194,327);
            var stages=ui.Panel(page,x,116,376,panelHeight);
            ui.CaptionAt(stages,"Ступени",24,35,194,23,null,700);
            ui.Button(stages,"Состав",231,14,127,42,()=>{showTree=!showTree;uiDirty=true;},false,"ListTree",showTree);
            ui.Rule(stages,21,68,332);
            if(BuildPlan!=null)
            {
                var set=BuildPlan.Stages;
                float rowH=Mathf.Min(65,(panelHeight-124)/set.Count);
                var list=stages;
                int y=74;
                if(rowH<44)
                {
                    rowH=52;
                    list=ui.Scroll(stages,12,70,352,panelHeight-124,set.Count*rowH+8);
                    y=0;
                }
                for(int i=0;i<set.Count;i++)
                {
                    var stage=set[i];
                    int key=i;
                    var text=stage.Engines[0].Spec.Code+"   ×"+stage.Engines.Count;
                    var row=OaControls.Node(list,"Ступень "+(i+1),list==stages?16:0,y+i*rowH,342,rowH-3);
                    var highlight=ui.Image(row,Active,0,0,342,rowH-3,new Color(1,1,1,.48f));
                    void Mark(VehiclePart selected)
                    {
                        highlight.enabled=selected!=null && (stage.Separator==selected.id || stage.Engines.Any(e=>e.id==selected.id));
                    }
                    Mark(Picked);
                    onPartSelection+=Mark;
                    ui.Icon(row,"Flame",24,rowH*.5f,20,i==0?Warning:Lavender);
                    ui.CaptionAt(row,$"{key+1:00}   {text}",45,rowH*.5f,114,16,null,700);
                    ui.CaptionAt(row,stage.Separator==0?"Финиш":stage.Automatic?"Авто":"Ручная",151,rowH*.5f,74,14,Secondary);
                    ui.CaptionAt(row,$"{stage.DeltaV(stage.Capacity):N0} м/с",221,rowH*.5f,108,16,null,600,TextAnchor.MiddleRight);
                    ui.Hit(row,"Ступень "+(i+1),0,0,342,rowH-3,()=>PickModule(stage.Separator!=0?stage.Separator:stage.Engines[0].id),null,
                        stage.Separator!=0?"Настроить разделитель":"Выбрать двигатель");
                }
            }
            else
            {
                ui.Icon(stages,"Layers",38,105,22);
                ui.CaptionAt(stages,"D1   /   под верхним двигателем",61,104,289,16,Secondary);
            }
            ui.Rule(stages,22,panelHeight-52,331);
            ui.CaptionAt(stages,"Запас Δv   ·   вакуум",24,panelHeight-27,179,15,Secondary);
            ui.CaptionAt(stages,BuildPlan==null?"—":$"{BuildPlan.DeltaV:N0} м/с",195,panelHeight-27,156,20,null,700,TextAnchor.MiddleRight);

            var stats=ui.Panel(page,x,128+panelHeight,376,245);
            ui.CaptionAt(stats,"Характеристики",24,34,296,22,null,700);
            ui.CaptionAt(stats,"Элирия    /    уровень моря",24,65,283,15,Lavender);
            ui.Rule(stats,22,86,331);
            double fuel=parts.Sum(p=>p.Fuel),kg=parts.Sum(p=>p.Spec.Dry)+fuel;
            double thrust=stack?.Engine.Thrust(101325,1)??0;
            ui.Value(stats,"Полная масса",111,376).text=$"{kg/1000:0.00} т";
            ui.Value(stats,"Топливо",139,376).text=$"{fuel:N0} кг";
            ui.Value(stats,"Тяга  /  TWR",168,376).text=stack==null?"—":$"{thrust/1000:F1} кН   /   {BuildPlan.LaunchTwr:F2}";
            ui.Value(stats,"Высота",196,376).text=$"{Drawing.Bounds().size.y:F2} м";
            ui.Value(stats,"Деталей",224,376).text=parts.Count.ToString();

            float y0=385+panelHeight;
            RectTransform card=null;
            void Inspector(VehiclePart p)
            {
                if(card)
                {
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
                card=ui.Panel(page,x,y0,376,H-y0-188);
                if(p!=null)
                {
                    ui.CaptionAt(card,p.Spec.Code+"   /   "+p.Spec.Name,21,29,270,18,null,700);
                    ui.Tool(card,"LocateFixed",338,29,()=>FrameVehicle(true),"Приблизить деталь");
                    string joint=Workbench.Partners>1?"Группа × "+Workbench.Partners:p.parent==0?"Корень":"Связь   "+Drawing.Find(p.parent).Spec.Code;
                    ui.CaptionAt(card,$"№ {p.id}     ·     {joint}     ·     {p.Spec.Dry:N0} кг",21,56,334,15,Secondary);
                    void Increment(int sign)
                    {
                        bool rotate=buildTool==BuildTool.Rotate;
                        float step=bayStep==0?.01f:bayStep;
                        EditBranch(()=>Workbench.Move(rotate?V.zero:BuildAxis*(step*sign),
                            rotate?Quaternion.AngleAxis(sign*bayAngle,BuildAxis):Quaternion.identity));
                    }
                    bool rotating=buildTool==BuildTool.Rotate;
                    ui.Button(card,rotating?"Угол":"Сдвиг",18,77,92,42,()=>{
                        buildTool=rotating?BuildTool.Translate:BuildTool.Rotate;uiDirty=true;});
                    ui.Button(card,"XYZ"[axisFilter].ToString(),116,77,46,42,()=>{axisFilter=(axisFilter+1)%3;uiDirty=true;},false,null,true);
                    ui.Button(card,"−",169,77,44,42,()=>Increment(-1));
                    ui.Button(card,rotating?bayAngle+"°":bayStep==0?"Без шага":$"{bayStep:0.##} м",217,77,94,42,()=>{
                        if(rotating)bayAngle=NextValue(angles,bayAngle);
                        else bayStep=NextValue(distances,bayStep);
                        uiDirty=true;
                    },false,null,false,"Изменить шаг");
                    ui.Button(card,"+",315,77,44,42,()=>Increment(1));
                    if(p.Spec.Capacity>0)
                    {
                        void Fill(float change)=>EditBranch(()=>Workbench.SetFill(change));
                        ui.Button(card,"−",18,132,46,44,()=>Fill(-.1f));
                        ui.CaptionAt(card,$"Заправка   {p.fill:P0}",75,154,225,17,null,600,TextAnchor.MiddleCenter);
                        ui.Button(card,"+",313,132,46,44,()=>Fill(.1f));
                    }
                    else if(p.kind==ModuleKind.Decoupler || p.kind==ModuleKind.Radial)
                        ui.Button(card,p.automatic?"Авто   /   пустой бак":"Вручную   /   по команде",18,132,340,44,
                            ()=>EditBranch(Workbench.ToggleAutomatic),false,"Unplug",p.automatic);
                    else ui.CaptionAt(card,p.Spec.Motor?$"УИ   {p.Spec.Engine.VacuumIsp:N0} с    ·    {p.Spec.Engine.Flow:N0} кг/с":
                        p.kind==ModuleKind.Nose?"Уменьшает лобовое сопротивление":
                        p.kind==ModuleKind.Adapter?"Диаметр   /   1,44 → 2 м":
                        p.kind==ModuleKind.Shield?"18 кг аблятора   ·   снизу C1":p.Spec.Seats>0?"Система отделения капсулы":"Раскрытие при безопасном напоре",22,151,335,16,Lavender);
                }
                else ui.CaptionAt(card,"Выбери деталь или добавь новую",21,39,329,17,Secondary);
            }
            Inspector(Picked);
            onPartSelection+=Inspector;
            var verdict=ui.Panel(page,x,H-176,376,72,BarArt);
            string reason=BuildIssue??(BuildPlan.LaunchTwr<=1?"Тяга меньше веса":BuildPlan.Ablator==0?"Без щита H1 • риск перегрева":null);
            ui.Icon(verdict,reason==null?"CircleCheck":"CircleDashed",35,36,26,reason==null?Success:Warning);
            ui.CaptionAt(verdict,reason??"Проверки пройдены",61,36,290,17,null,600);
            ui.Button(page,"Центр масс",x,H-88,183,56,()=>{showMass=!showMass;uiDirty=true;},false,"Crosshair",showMass);
            ui.Button(page,"Центр тяги",x+190,H-88,186,56,()=>{showThrust=!showThrust;uiDirty=true;},false,"ArrowUpFromDot",showThrust);
        }
        void AssemblyMarkers()
        {
            var layerUi=OaControls.Node(page,"Узлы",0,0,W,H);
            var active=Picked;
            void Pin(V where,string icon,string label,Color ink,int module=0)
            {
                var node=OaControls.Node(layerUi,icon,0,0,34,34);
                ui.Icon(node,icon,17,17,24,ink);
                if(label!=null)
                {
                    ui.Image(node,Cell,35,0,104,34);
                    ui.CaptionAt(node,label,41,17,93,15,ink,700);
                }
                onInstrument+=()=>{
                    if(Center?.Workshop==null)return;
                    if(module!=0 && module!=Workbench.Selected && !draggingPart.HasValue && !dragged)
                    {
                        if(node.gameObject.activeSelf)node.gameObject.SetActive(false);
                        return;
                    }
                    var point=lens.WorldToScreenPoint(Center.Workshop.Root.TransformPoint(where));
                    float x=point.x*W/Screen.width,y=H-point.y*H/Screen.height;
                    bool available=point.z>0 && x>504 && x<W-430 && y>100 && y<H-110 &&
                        (module==0 || module==Workbench.Selected || draggingPart.HasValue || dragged) &&
                        !showFiles && !showTree;
                    if(node.gameObject.activeSelf!=available)node.gameObject.SetActive(available);
                    if(available)node.localScale=module!=0 && module==joinHost && dragged?V.one*1.35f:V.one;
                    if(available)node.anchoredPosition=new Vector2(x-17,17-y);
                };
            }
            foreach(var p in Drawing.parts)
            {
                if(p!=active && !draggingPart.HasValue && !dragged && Drawing.parts.Count>128)continue;
                if(nextMount!=Mount.Side && nextMount!=Mount.Free)
                {
                    if(!Drawing.parts.Exists(q=>p!=q && (q.Bottom-p.Top).sqrMagnitude<.000025f))
                        Pin(p.Top,"CircleDashed",null,Success,p.id);
                    Pin(p.Bottom,"CircleDashed",null,Lavender,p.id);
                }
                if(nextMount==Mount.Side || copies==1 && p.Spec.Capacity>0 && nextMount!=Mount.Free)
                {
                    Pin(Side(p,sideAngle),"Plus",null,Warning,p.id);
                    Pin(Side(p,sideAngle+180),"Plus",null,Warning,p.id);
                }
            }
            if(showMass && Drawing.parts.Count>0)
            {
                var mass=Drawing.parts.Sum(p=>p.Spec.Dry+p.Fuel);
                V com=V.zero;
                foreach(var p in Drawing.parts)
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
            if(active==null)return;
            var callout=ui.Image(layerUi,TileArt,0,0,154,39);
            var caption=ui.CaptionAt(callout.transform,active.Spec.Code+"   ·   № "+active.id,14,20,127,16,Lavender,700,TextAnchor.MiddleCenter);
            onPartSelection+=p=>{
                active=p;
                if(p!=null)caption.text=p.Spec.Code+"   ·   № "+p.id;
            };
            onInstrument+=()=>{
                if(Center?.Workshop==null)return;
                if(active==null){callout.gameObject.SetActive(false);return;}
                var c=ScreenPoint(active.position);
                float y=H-c.y*H/Screen.height;
                float x=c.x*W/Screen.width+98;
                bool show=y>110 && y<H-112 && x+154<W-423 && x>530 && !dragged && !showFiles && !showTree;
                if(callout.gameObject.activeSelf!=show)callout.gameObject.SetActive(show);
                if(show)callout.rectTransform.anchoredPosition=new Vector2(x,20-y);
            };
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
                string prefix=p.parent==0?"•":$"{p.parent} ›";
                ui.Button(list,$"{prefix}  {p.id}   {p.Spec.Name}",8+indent,6+i++*52,356-indent,46,()=>PickModule(p.id),false,
                    groupArt[Category(p.Spec)],Workbench.Selected==p.id);
            }
        }

        void FilePanel()
        {
            ui.Hit(page,"Закрыть чертежи",0,0,W,H,()=>{showFiles=false;uiDirty=true;});
            var panel=ui.Panel(page,W/2-288,H/2-296,576,592);
            ui.CaptionAt(panel,"Чертежи",27,39,373,23,null,700);
            ui.Tool(panel,"X",533,40,()=>{showFiles=false;uiDirty=true;},"Закрыть");
            var name=ui.Field(panel,draftName,26,81,335,false);
            name.characterLimit=24;
            name.onValueChanged.AddListener(value=>draftName=value);
            ui.Button(panel,replaceSlot==slot?"Заменить":"Сохранить",374,79,176,46,StoreDrawing,true,"Save");
            for(int i=0;i<DrawingSlots;i++)
            {
                int index=i;
                string key=Slot(index);
                bool present=PlayerPrefs.HasKey(key);
                string title=PlayerPrefs.GetString(key+".title","Свободно");
                ui.Button(panel,$"{i+1:00}     {title}",26,148+i*62,335,52,()=>{slot=index;replaceSlot=-1;uiDirty=true;},false,null,i==slot);
                ui.Button(panel,"Открыть",375,148+i*62,175,52,present?()=>ReadDrawing(index):null,false,"FolderOpen");
            }
            ui.CaptionAt(panel,replaceSlot==slot?$"Ячейка {slot+1:00} занята. Заменить существующий чертёж?":
                $"Сохранение в ячейку {slot+1:00}",26,474,521,16,replaceSlot==slot?OaTheme.Focus:Secondary);
            ui.Button(panel,"Новый чертёж",26,506,185,58,()=>{showFiles=false;ClearVehicle();},false,"Plus");
            ui.Button(panel,"Вектор",218,506,155,58,()=>LoadExample(false),false,"Rocket",false,"Две ступени");
            ui.Button(panel,"Стрела",380,506,170,58,()=>LoadExample(true),false,"Rocket",false,"Два боковых ускорителя");
        }
    }
}

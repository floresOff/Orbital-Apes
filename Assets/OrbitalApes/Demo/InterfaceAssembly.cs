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
        static readonly string[] groupArt={"LayoutGrid","ScanFace","Cylinder","Flame","Unplug","Umbrella","Icons/Flight/Battery","FlaskConical"};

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
                    ModuleKind.Fairing=>new[]{"Установи под полезной нагрузкой","Открой форму и настрой створки"},
                    ModuleKind.Nose=>new[]{"Закрывает торец ускорителя","Снижает сопротивление в воздухе"},
                    ModuleKind.Adapter=>new[]{"Переход с 1,44 на 2,00 м","Между узкой и широкой секциями"},
                    ModuleKind.Radial=>new[]{"Парный сброс по команде или авто","Сбоку на бак, затем бак и двигатель"},
                    _ when p.Kind>=ModuleKind.Truss=>new[]{ScienceSpec.For(p.Kind).Brief,ScienceSpec.For(p.Kind).Mounting},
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
            if(FairingDeskOpen){BuildFairingDesk();return;}
            if(inspection!=null){InspectionPanel();return;}
            var w=Workbench;
            var parts=Drawing.parts;
            int seats=parts.Sum(p=>p.Spec.Seats);
            var title=ui.Panel(page,32,28,385,68,BarArt);
            ui.Tool(title,"ArrowLeft",36,34,PortBack,"Космодром «Венец»    Esc");
            ui.CaptionAt(title,"Сборочный цех",71,23,193,20,null,700);
            if(Career!=null)
            {
                ui.CaptionAt(title,Coins(Career.Balance),71,47,211,15,Lavender);
                ui.Hit(title,"Бюджет",62,3,200,62,OpenBudget,null,"Бюджет и стоимость сборки");
            }
            else ui.CaptionAt(title,FocusInterface?"Венец   /   Монтаж":"Венец   /   Полный вид",71,47,211,15,Secondary);
            ui.Tool(title,"Layers",299,34,ToggleDetail,FocusInterface?"Все панели    Ё":"Только главное    Ё");
            ui.Tool(title,"Map",350,34,PortMap,"Орбитальная карта    M");

            bool equipped=parts.Any(p=>p.Spec.Equipment) || research?.Notebook.Pinned!=null;
            float fileX=Mathf.Min(W*.5f-340,W-(equipped?1268:1100));
            var file=ui.Panel(page,fileX,28,680,68,BarArt);
            ui.Button(file,"Чертежи",10,9,147,50,()=>Files(true),false,"FolderOpen",false,
                "Новый аппарат, свои чертежи и готовые примеры").name="FolderOpen";
            bool saved=OwnsSlot && currentDraft.Written==Drawing.Encode() && currentDraft.WrittenName==draftName;
            ui.CaptionAt(file,draftName,176,23,200,18,null,700);
            ui.Icon(file,saved?"Check":"CircleDashed",185,47,16,saved?Success:Secondary);
            ui.CaptionAt(file,saved?"Сохранено":"Черновик",201,47,163,15,Secondary);
            ui.Icon(file,"Pencil",397,34,19,Secondary);
            ui.Hit(file,"Pencil",163,6,257,56,()=>Files(true),null,"Изменить название");
            ui.Button(file,"Сохранить",430,9,168,50,StoreDrawing,false,"Save",false,
                $"Сохранить в ячейку {slot+1:00}    Ctrl + S").name="Save";
            ui.Image(file,null,612,18,1,32,Line);
            ui.Tool(file,"ListTree",645,34,()=>{CancelDrag();OpenNotebook(direct:true);},"Блокнот экспедиций");
            if(equipped)
                ui.Button(page,"Расчёт",W-573,35,153,53,()=>SciencePlan(true),false,"FlaskConical",false,
                    "Проверить питание, приборы и передачу");
            var go=ui.Panel(page,W-408,28,376,68,BarArt);
            if(Career==null)
            {
                ui.Icon(go,"UsersRound",35,34,24);
                ui.CaptionAt(go,parts.Any(p=>p.kind==ModuleKind.FlightComputer)?"Авто":seats+" мест.",59,35,65,17);
            }
            else
            {
                long cost=new LaunchQuote(Drawing).Total;
                ui.CaptionAt(go,"Смета",13,21,111,14,Secondary,600,TextAnchor.MiddleCenter);
                ui.CaptionAt(go,Coins(cost),8,45,117,16,cost>Career.Balance?Warning:OaTheme.Focus,700,TextAnchor.MiddleCenter);
                ui.Hit(go,"Смета",4,2,121,64,OpenBudget);
            }
            bool ready=BuildPlan!=null;
            ui.Button(go,confirmPad?"Заменить полёт":"На стартовую А",126,8,240,52,
                ready?()=>RollOut():null,ready,"Rocket",false,BuildIssue??"Доставить на стартовый стол");

            onPartSelection=null;
            int lastPart=w.Selected;
            onInstrument+=()=>{
                if(w.Selected==lastPart)return;
                lastPart=w.Selected;
                onPartSelection?.Invoke(w.Active);
            };
            CatalogPanel();
            var tools=ui.Panel(page,catalogFolded?24:374,catalogFolded?186:112,60,advancedTools?553:339);
            void Tool(int i,string icon,Action click,string help,bool active=false)
            {
                if(active)ui.Image(tools,Active,6,i*54+10,48,48);
                ui.Tool(tools,icon,30,i*54+34,click,help);
            }
            Tool(0,"MousePointer2",()=>SetBuildTool(BuildTool.Select),"Выбор и стыковка    1",buildTool==BuildTool.Select);
            Tool(1,"Move",()=>SetBuildTool(BuildTool.Translate),"Сместить группу    2",buildTool==BuildTool.Translate);
            Tool(2,"Rotate3D",()=>SetBuildTool(BuildTool.Rotate),"Вращать группу    3",buildTool==BuildTool.Rotate);
            Tool(3,"Undo2",w.CanUndo?()=>EditBranch(()=>w.History(false)):null,"Отменить    Ctrl + Z");
            Tool(4,"Redo2",w.CanRedo?()=>EditBranch(()=>w.History(true)):null,"Повторить    Ctrl + Y");
            Tool(5,"Menu",()=>{advancedTools=!advancedTools;uiDirty=true;},"Другие инструменты",advancedTools);
            if(advancedTools)
            {
                Tool(6,"Copy",Picked==null?null:()=>TakeBundle(w.CaptureBranch()),"Копировать в руку    Ctrl + D");
                Tool(7,"Unplug",()=>EditBranch(()=>w.Edit(p=>{p.parent=0;p.bank=0;})),"Отстыковать ветвь");
                Tool(8,"Target",()=>EditBranch(w.Root),"Сделать корневой    4");
                Tool(9,"Minus",ExtractModule,"Извлечь деталь и сомкнуть стык");
            }
            AssemblyStats();
            AssemblyMarkers();
            Handles();
            var foot=ui.Panel(page,W/2-350,H-82,700,58,TileArt);
            if(FocusInterface)
            {
                var fit=ui.Panel(page,W/2-84,H-82,168,58,TileArt);
                ui.Button(fit,"В кадр   F",8,7,152,44,()=>FrameVehicle(),false,"Scan",false,"ПКМ   Обзор    ·    СКМ   Сдвиг    ·    Колесо   Зум");
                onInstrument+=()=>{
                    bool prompt=InHand || notice!=null && (confirmPad || Time.unscaledTime<messageUntil);
                    if(foot.gameObject.activeSelf!=prompt)foot.gameObject.SetActive(prompt);
                    if(fit.gameObject.activeSelf==prompt)fit.gameObject.SetActive(!prompt);
                };
            }
            var info=ui.CaptionAt(foot,"",19,29,519,17,Secondary,600);
            ui.Button(foot,"В кадр   F",554,7,132,44,()=>FrameVehicle());
            onInstrument+=()=>{
                if(InHand && buildTool!=BuildTool.Select)
                {
                    info.color=Success;
                    string unit=buildTool==BuildTool.Translate?" м":"°";
                    info.text=$"Ось {"XYZ"[axisFilter]}    {valueShown:+0.00;-0.00;0}{unit}    ·    Shift    Точно    ·    Esc    Отменить";
                }
                else if(InHand)
                {
                    info.color=HintInvalid?Warning:Success;
                    info.text=hintReason??(joinHost!=0?joinFace==Mount.Side?
                        $"Борт {Drawing.Find(joinHost).Spec.Code}    ·    {joinHeight:+0.00;-0.00;0} м    ·    {Mathf.Repeat(joinAzimuth,360):0}°    ·    Esc отмена":
                        (joinFace==Mount.Top?"Сверху":"Снизу")+" на "+Drawing.Find(joinHost).Spec.Code+"    ·    Esc отмена":
                        "ЛКМ   Установить     ·     V   Свободно     ·     Esc   Отмена");
                }
                else
                {
                    info.color=notice==null?Secondary:OaTheme.Focus;
                    info.text=notice??"ПКМ   Обзор     ·     СКМ   Сдвиг / фокус     ·     Колесо   Зум";
                }
            };
            MountBar();
            if(showTree)PartsTree();
            if(showFiles)FilePanel();
        }

        bool catalogFolded;
        float listOffset;
        bool snapMenu,advancedTools;
        void CatalogPanel()
        {
            if(catalogFolded)
            {
                var tab=ui.Panel(page,24,112,64,64,TileArt);
                ui.Tool(tab,"LayoutGrid",32,32,()=>{catalogFolded=false;uiDirty=true;},"Открыть каталог");
                return;
            }
            float height=H-250;
            var panel=ui.Panel(page,24,112,338,height);
            void Tab(bool branches)
            {
                if(library==branches)return;
                CancelDrag();library=branches;overwriteBranch=-1;uiDirty=true;
            }
            ui.Button(panel,"Детали",11,10,128,42,()=>Tab(false),false,null,!library);
            ui.Button(panel,"Сборки",145,10,122,42,()=>Tab(true),false,null,library);
            ui.Tool(panel,"ChevronLeft",303,31,()=>{catalogFolded=true;uiDirty=true;},"Свернуть каталог");
            if(library){AssemblyShelf(panel,height);return;}
            var field=ui.Field(panel,search,16,62,306,false);
            field.name="Поиск деталей";
            field.characterLimit=32;
            var inputText=field.textComponent.rectTransform;
            inputText.sizeDelta=new Vector2(242,inputText.sizeDelta.y);
            var placeholder=ui.CaptionAt(field.transform,"Название, код или назначение",14,21,245,16,Secondary);
            field.placeholder=placeholder;
            placeholder.enabled=search.Length==0;
            var glass=ui.Icon(panel,"Search",299,83,20,Secondary);
            var clear=ui.Hit(panel,"Очистить поиск",277,62,45,42,()=>field.text="",null,"Вернуться в раздел");
            ui.Icon(clear.transform,"X",22,21,19);
            var chosen=new Image[WorkshopEntry.Groups.Length];
            var symbols=new Image[chosen.Length];
            var heading=ui.CaptionAt(panel,"",20,182,214,16,null,700);
            var count=ui.CaptionAt(panel,"",238,182,76,15,Secondary,600,TextAnchor.MiddleRight);
            const float rowHeight=70;
            float visible=height-212;
            var content=ui.Scroll(panel,6,197,326,visible+12,PartSpec.All.Count*rowHeight);
            var scroll=content.GetComponentInParent<ScrollRect>();
            scroll.inertia=false;
            scroll.scrollSensitivity=52;
            var rows=new List<PartRow>(WorkshopEntry.All.Length);
            var filtered=new List<PartRow>(WorkshopEntry.All.Length);
            foreach(var entry in WorkshopEntry.All)
            {
                var spec=entry.Part;
                var row=OaControls.Node(content,spec.Name,0,0,316,rowHeight);
                rows.Add(new PartRow {Root=row,Entry=entry});
                void Gesture(Button button)
                {
                    var drag=button.gameObject.AddComponent<CatalogDrag>();
                    drag.begin=p=>BeginPart(spec.Kind,p);
                    drag.drag=PreviewDrop;
                    drag.drop=EndDrop;
                    drag.inspect=()=>Inspect(spec);
                }
                Gesture(ui.Hit(row,"Осмотреть "+spec.Code,0,0,64,rowHeight,()=>Inspect(spec),null,
                    "Осмотреть модель и характеристики"));
                Gesture(ui.Hit(row,"Взять "+spec.Code,64,0,199,rowHeight,()=>TakePart(spec.Kind),null,
                    "Взять или перетащить на аппарат"));
                ui.Hit(row,spec.Code,263,3,52,64,()=>PlaceModule(spec.Kind),null,"Сразу добавить к выбранной детали");
            }
            var empty=ui.CaptionAt(panel,"Ничего не найдено",18,252,302,18,Secondary,600,TextAnchor.MiddleCenter);
            Button reset=null;
            reset=ui.Button(panel,"Показать все детали",43,286,252,48,()=>Choose(0),false,"LayoutGrid");

            // Keep the command targets alive while dragging. Only the visible rows
            // and one guard row either side need previews, labels and indicators.
            void ShowRows()
            {
                int first=Mathf.Max(0,Mathf.FloorToInt(listOffset/rowHeight)-1);
                int past=Mathf.Min(filtered.Count,Mathf.CeilToInt((listOffset+visible)/rowHeight)+1);
                for(int i=first;i<past;i++)PresentPart(filtered[i],rowHeight);
            }
            void Filter(string value)
            {
                if(search!=value)listOffset=0;
                search=value;
                var terms=WorkshopEntry.Terms(value);
                bool browsing=terms.Length==0;
                clear.gameObject.SetActive(value.Length>0);
                glass.enabled=value.Length==0;
                for(int i=0;i<chosen.Length;i++)
                {
                    bool active=i==(browsing?partGroup:0);
                    chosen[i].enabled=active;
                    symbols[i].color=active?Color.white:Secondary;
                }
                filtered.Clear();
                foreach(var row in rows)
                {
                    bool show=row.Entry.Matches(terms,partGroup);
                    row.Root.gameObject.SetActive(show);
                    if(!show)continue;
                    row.Root.anchoredPosition=new Vector2(0,-filtered.Count*rowHeight);
                    filtered.Add(row);
                }
                heading.text=browsing?WorkshopEntry.Groups[partGroup]:"По всем разделам";
                count.text=filtered.Count.ToString();
                empty.enabled=filtered.Count==0;
                reset.gameObject.SetActive(empty.enabled);
                scroll.StopMovement();
                float size=filtered.Count*rowHeight;
                content.sizeDelta=new Vector2(316,size);
                listOffset=Mathf.Clamp(listOffset,0,Mathf.Max(0,size-visible));
                content.anchoredPosition=new Vector2(0,listOffset);
                ShowRows();
            }
            void Choose(int group)
            {
                partGroup=group;listOffset=0;
                field.SetTextWithoutNotify("");
                Filter("");
            }
            for(int i=0;i<chosen.Length;i++)
            {
                int group=i;
                chosen[i]=ui.Image(panel,Active,10+i*40,117,38,44);
                symbols[i]=ui.Icon(panel,groupArt[i],29+i*40,139,22);
                ui.Hit(panel,groupArt[i],10+i*40,116,39,46,()=>Choose(group),null,WorkshopEntry.Groups[i]);
            }
            Filter(search);
            field.onValueChanged.AddListener(Filter);
            scroll.onValueChanged.AddListener(_=>{
                if(!content.gameObject.activeInHierarchy || Center?.Workshop==null)return;
                listOffset=Mathf.Max(0,content.anchoredPosition.y);
                ShowRows();
            });
        }

        sealed class PartRow
        {
            public RectTransform Root;
            public WorkshopEntry Entry;
            public RawImage Thumb;
        }

        void PresentPart(PartRow item,float height)
        {
            var row=item.Root;
            var spec=item.Entry.Part;
            if(!item.Thumb)
            {
                var highlight=ui.Image(row,Active,1,2,314,height-4,new Color(1,1,1,.46f));
                highlight.enabled=Picked?.kind==spec.Kind;
                onPartSelection+=p=>highlight.enabled=p?.kind==spec.Kind;
                ui.Image(row,Cell,6,9,54,52);
                item.Thumb=OaControls.Node(row,"Модель",5,8,56,54).gameObject.AddComponent<RawImage>();
                item.Thumb.raycastTarget=false;
                ui.Icon(row,"Search",53,54,14,Secondary);
                ui.CaptionAt(row,item.Entry.Title,69,24,194,17,null,FocusInterface?600:700);
                ui.CaptionAt(row,spec.Code+"   ·   "+item.Entry.Detail,69,47,194,15,Secondary);
                ui.Icon(row,"Plus",288,35,22,FocusInterface?Secondary:Lavender);
                ui.Rule(row,12,height-1,291);
            }
            if(item.Thumb.texture is not RenderTexture image || !image || !image.IsCreated())
                item.Thumb.texture=Center.Workshop.Kit.Icon(spec);
        }

        void MountBar()
        {
            float x=24;
            var settings=ui.Panel(page,x,H-124,338,100,CardArt);
            ui.CaptionAt(settings,"Симметрия   X",18,24,145,16,Secondary);
            ui.CaptionAt(settings,"Крепление",190,24,132,16,Secondary);
            ui.Image(settings,Cell,12,41,160,46);
            ui.Tool(settings,"ChevronLeft",36,64,()=>ChangeCopies(NextValue(symmetries,copies,-1)),"Назад    Shift + X");
            ui.Tool(settings,"ChevronRight",148,64,()=>ChangeCopies(NextValue(symmetries,copies)),"Следующий вариант    X");
            var sym=ui.CaptionAt(settings,"",58,64,70,17,Lavender,700,TextAnchor.MiddleCenter);
            ui.Icon(settings,"Magnet",207,64,20);
            var mode=ui.CaptionAt(settings,"",222,64,94,17,null,700,TextAnchor.MiddleCenter);
            ui.Hit(settings,"Крепление",184,41,141,46,()=>{snapMenu=!snapMenu;uiDirty=true;},null,"Настроить привязку и сетку");
            int prev=0,last=-1;
            onInstrument+=()=>{
                if(prev!=copies){sym.text=copies<0?"Зеркало":"× "+copies;prev=copies;}
                int state=(int)nextMount+(angleLock?4:0);
                if(last!=state)
                {
                    mode.text=freeMode?"Свободно":nextMount==Mount.Side?"Сбоку":nextMount==Mount.Top?"Сверху":"Авто";
                    mode.color=angleLock?Success:OaTheme.Text;last=state;
                }
            };
            if(!snapMenu)return;
            var box=ui.Panel(page,x+344,H-318,314,294);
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
            ui.Button(box,"Привязка  C",16,231,137,44,()=>{
                angleLock=!angleLock;previewValid=false;uiDirty=true;},false,null,angleLock);
            ui.Button(box,bayAngle+"°",162,231,132,44,()=>{
                bayAngle=NextValue(angles,bayAngle);angleLock=true;previewValid=false;uiDirty=true;});
        }
        void AssemblyStats()
        {
            float x=W-376;
            EventStack(x,H-483);
            var parts=Drawing.parts;
            var plan=BuildPlan;
            var panel=ui.Panel(page,x,H-169,352,145);
            bool good=plan!=null && BuildIssue==null;
            string reason=BuildIssue??"К запуску готово";
            var tint=good?(FocusInterface?Secondary:Success):Warning;
            ui.Icon(panel,good?"CircleCheck":"CircleDashed",27,29,22,tint);
            var status=ui.CaptionAt(panel,reason,48,29,248,17,tint,600);
            status.resizeTextForBestFit=true;status.resizeTextMinSize=13;status.resizeTextMaxSize=17;
            ui.Tool(panel,"SlidersHorizontal",321,29,()=>{detailStats=!detailStats;uiDirty=true;},"Характеристики и центры");
            ui.Hit(panel,"Характеристики",10,5,281,46,()=>{detailStats=!detailStats;uiDirty=true;},null,reason);
            ui.Rule(panel,18,57,316);
            void Stat(float left,string label,string value,float width)
            {
                ui.CaptionAt(panel,label,left,79,width,15,Secondary);
                ui.CaptionAt(panel,value,left,110,width,19,null,700);
            }
            Stat(19,"Масса, т",$"{Drawing.InitialMass*.001:N2}",115);
            Stat(133,"TWR",plan==null?"—":$"{plan.LaunchTwr:F2}",75);
            Stat(213,"Δv, м/с",plan==null?"—":$"{plan.DeltaV:N0}",121);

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
                    card=ui.Panel(page,x,H-364,352,183);
                    ui.Value(card,"Топливо",26,352).text=$"{parts.Sum(q=>q.Fuel):N0} кг";
                    ui.Value(card,"Тяга у моря",56,352).text=plan==null?"—":$"{plan.Stages[0].Engine.Thrust(101325,1)/1000:N1} кН";
                    ui.Value(card,"Высота",86,352).text=$"{Drawing.Bounds().size.y:F2} м";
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
                float height=gizmo?175:stage || fill || link || shell?130:78;
                card=ui.Panel(page,x,H-181-height,352,height);
                ui.CaptionAt(card,p.Spec.Code+"   "+p.Spec.Name,17,25,265,18,null,700);
                ui.Tool(card,"LocateFixed",318,28,()=>FrameVehicle(true),"Приблизить деталь    Shift+F");
                string joint=link?"Группа × "+Workbench.Partners:p.parent==0?"Корень":"Связь   "+Drawing.Find(p.parent).Spec.Code;
                string detail=$"№ {p.id}     ·     {joint}     ·     {p.Spec.Dry:N0} кг";
                if(shell)
                {
                    var skin=new FairingProfile(p,Drawing.parts);
                    detail=$"Ø {skin.Radius*2:N2} м   ·   {skin.Count} ств.   ·   {skin.Mass+p.Spec.Dry:N0} кг";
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
                        ()=>EditBranch(Workbench.ToggleAutomatic),false,"Unplug",p.automatic);
                else if(link)
                    ui.CaptionAt(card,"Действия для всей группы",18,94,232,16,Secondary);
                if(!gizmo && link)
                    ui.Tool(card,"Unplug",307,94,()=>EditBranch(Workbench.Unlink),"Отвязать от симметрии");
            }
            Inspector(Picked);
            onPartSelection+=Inspector;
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
                    bool available=point.z>0 && x>(catalogFolded?98:371) && x<W-419 && y>100 && y<H-110 &&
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
                    groupArt[WorkshopEntry.Category(p.Spec)],Workbench.Selected==p.id);
            }
        }

        void FilePanel()
        {
            void Close()=>Files(false);
            // A backdrop is a click target, not a screen-sized hover highlight.
            var outside=ui.Hit(page,"Закрыть чертежи",0,0,W,H,Close);
            outside.transition=Selectable.Transition.None;
            var shade=Ink;
            shade.a=.7f;
            outside.targetGraphic.CrossFadeColor(Color.white,0,true,true);
            outside.targetGraphic.color=shade;
            var panel=ui.Panel(page,W/2-552,H/2-351,1104,702);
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

            ui.CaptionAt(panel,"Готовые примеры",605,118,443,18,null,700);
            int row=0;
            void Example(string title,string icon,string description,Action open)
            {
                float y=141+row++*75;
                var item=ui.Hit(panel,title,600,y,473,71,open);
                ui.Image(item.transform,Cell,6,11,49,49);
                ui.Icon(item.transform,icon,31,36,23,Lavender);
                ui.CaptionAt(item.transform,title,73,23,354,18,null,700);
                ui.CaptionAt(item.transform,description,73,48,354,15,Secondary,500);
                ui.Icon(item.transform,"ChevronRight",451,36,20,Secondary);
                if(row<7)ui.Rule(panel,670,y+72,393);
            }
            Example("Вектор","Rocket","Две ступени и возвращаемая кабина",()=>LoadExample(false));
            Example("Стрела","Flame","Два боковых ускорителя",()=>LoadExample(true));
            Example("Спектр","FlaskConical","Научная ракета с набором датчиков",LoadResearch);
            Example("Компас","Globe","Магнитная съёмка с орбиты",()=>LoadLab(true));
            Example("Меридиан","Scan","Четыре типа оптики",()=>LoadObservatory(false));
            Example("Обсерватория","Target","Спутник с телескопом и спектрометром",()=>LoadObservatory(true));
            Example("Носитель","Orbit","Телескоп под раскрываемым обтекателем",LoadCarrier);
        }
    }
}

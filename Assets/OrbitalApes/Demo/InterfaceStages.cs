using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // One retained stack per drawing revision. Dragging only moves the chip
    // and updates the candidate outline. Drop is a single undoable command.
    public sealed partial class AurelisView
    {
        readonly HashSet<int> markedActions=new();
        int markRevision;
        float eventScroll;
        bool? collapsedEvents;
        bool detailStats,draggingEvent;
        Action cancelEventDrag;
        string SequenceTitle(VehiclePart p)=>p.Spec.Motor?"Зажигание":
            p.kind==ModuleKind.Chute?"Автоматика купола":
            p.kind==ModuleKind.Cabin?"Отделение кабины":
            FairingProfile.IsBase(p)?"Сброс створок":p.kind==ModuleKind.Radial?"Сброс ускорителей":"Сброс ступени";

        void ClearActionMarks()
        {
            markedActions.Clear();markRevision++;
            Center?.Workshop?.Hover(null);
        }
        void EventEdit(Action change)
        {
            EndRehearsal();
            ClearActionMarks();
            if(flightEdit==null)EditBranch(change);
            else {change();uiDirty=true;}
        }

        static string SequenceIcon(VehiclePart p)=>p.Spec.Motor?"Flame":
            p.kind==ModuleKind.Cabin?"ScanFace":p.kind==ModuleKind.Chute?"Umbrella":"Unplug";

        // Commands are listed in the same order as the drawing. A chute action
        // arms deployment once safe; it does not open both canopies immediately.
        static string StageSummary(IReadOnlyList<VehiclePart> items)
        {
            if(items.Count==0)return "Свободно";
            bool pod=items.Any(p=>p.kind==ModuleKind.Cabin);
            bool chute=items.Any(p=>p.kind==ModuleKind.Chute);
            if(pod)return chute?"Кабина и автоматика купола":"Отделение кабины";
            if(chute)return "Автоматика купола";
            bool cut=items.Any(StageSequence.IsCut);
            bool fire=items.Any(p=>p.Spec.Motor);
            bool opens=items.Any(FairingProfile.IsBase);
            bool auto=cut && items.Where(StageSequence.IsCut).All(p=>p.automatic);
            string result=opens?(cut?fire?"Створки, сброс и пуск":"Створки и сброс":fire?"Створки и пуск":"Сброс створок"):
                cut?fire?"Сброс и запуск":items.Any(p=>p.kind==ModuleKind.Radial)?"Сброс ускорителей":"Сброс ступени":
                "Зажигание";
            return auto?result+"   ·   авто":result;
        }

        void EventStack(float x,float limit,int error=-1)
        {
            var book=OrderBook;
            var model=book.Drawing;
            var sequence=new StageSequence(model);
            bool full=stageDesk,expanded=full && expandCommands;
            bool brief=!full && ShortStack;
            int frozen=FrozenRow;
            float width=full?394:brief?199:352,span=full?131:110;
            void Select(int id)
            {
                EndRehearsal();
                if(flightEdit==null)PickModule(id);
                else book.Selected=id;
                if(full)uiDirty=true;
            }
            var groups=new List<List<int>>[sequence.Count];
            int total=0;
            var heights=new int[sequence.Count];
            for(int i=0;i<sequence.Count;i++)
            {
                var ids=new HashSet<int>();
                var group=groups[i]=new List<List<int>>();
                foreach(var p in sequence[i])
                {
                    if(!ids.Add(p.id))continue;
                    var linked=expanded?new List<int>{p.id}:sequence.Group(p.id);
                    ids.UnionWith(linked);
                    group.Add(linked);
                }
                heights[i]=(full?103:brief?77:96)+(brief?45:49)*Math.Max(0,(group.Count-1)/2);
                total+=heights[i];
            }
            float padding=brief?66:156;
            float panelHeight=Mathf.Min(brief?H-290:limit,padding+total);
            var panel=brief?OaControls.Node(page,"Ступени аппарата",W-width-6,H-164-panelHeight,width,panelHeight):
                ui.Panel(page,x,108,width,panelHeight);
            if(full)
            {
                ui.CaptionAt(panel,"Ступени",19,32,175,22,null,700);
                ui.Button(panel,"Без пустых",207,12,168,41,frozen<0?()=>EventEdit(()=>book.CompactEvents()):null);
            }
            else
            {
                ui.Button(panel,"Ступени",10,10,brief?124:188,43,()=>OpenStageDesk(false),false,brief?null:"SquareStack",false,"Настроить программу    T");
                if(brief)
                {
                    var toggle=ui.Hit(panel,"Очередь",140,10,45,43,()=>{collapsedEvents=false;uiDirty=true;},Cell,
                        "Показать пояснения и полный список");
                    ui.Icon(toggle.transform,"ChevronLeft",22,21,18);
                    if(sequence.Count==0)return;
                }
                else ui.Button(panel,"Очередь",206,10,135,43,()=>{collapsedEvents=true;uiDirty=true;},
                    false,"ChevronRight",true,"Только команды");
            }
            string guide=full?"Тяни на строку   ·   На + для новой":"Старт внизу   ·   Тяни номер или деталь";
            var note=brief?ui.Image(page,Strip,W-377,62,356,46).rectTransform:panel;
            var help=ui.CaptionAt(note,guide,19,brief?23:76,brief?322:width-34,16,Secondary);
            bool overStack=false;
            if(!full)
            {
                int previousId=0;
                onInstrument+=()=>{
                    var id=PointedModule;
                    if(id==previousId)return;
                    previousId=id;
                    if(overStack || draggingEvent)return;
                    int at=sequence.At(id);
                    if(at<0){help.text=guide;return;}
                    var part=model.Find(id);
                    help.text=$"{sequence.Number(at):00}    /    {SequenceTitle(part)}    {part.Spec.Code}";
                };
            }
            float slotHeight=panelHeight-padding;
            var content=ui.Scroll(panel,7,brief?54:92,width-14,slotHeight+12,total);
            var scroll=content.GetComponentInParent<ScrollRect>();
            if(brief)scroll.GetComponent<Image>().color=Color.clear;
            scroll.inertia=false;
            scroll.scrollSensitivity=55;
            float max=Mathf.Max(0,total-slotHeight);
            // Store distance from launch, so inserting a new final step
            // above the viewport does not pull the first action away.
            float initial=Mathf.Clamp(max-(full?deskScroll:eventScroll),0,max);
            int focus=sequence.At(revealId);
            if(focus>=0)
            {
                float y0=total-heights.Take(focus+1).Sum();
                if(y0<initial || y0+heights[focus]>initial+slotHeight)
                    initial=Mathf.Clamp(y0-slotHeight*.42f,0,max);
                revealId=0;
            }
            content.anchoredPosition=new Vector2(0,initial);
            scroll.onValueChanged.AddListener(_=>{
                float saved=Mathf.Max(0,max-content.anchoredPosition.y);
                if(full)deskScroll=saved;else eventScroll=saved;
            });

            var cards=new RectTransform[sequence.Count];
            var selection=new Image[sequence.Count];
            var inserts=new RectTransform[sequence.Count];
            var stripes=new Image[sequence.Count];
            var ghost=OaControls.Node(page,"Перенос команды",0,0,173,47);
            ui.Image(ghost,Active,0,0,173,47);
            var message=ui.CaptionAt(ghost,"",8,23,157,17,null,700,TextAnchor.MiddleCenter);
            ghost.gameObject.SetActive(false);
            int from=-1,target=-1;
            bool whole=false,insert=false;
            int[] payload=null;
            void Target(int to,bool split=false)
            {
                if(to==target && split==insert)return;
                if(target>=0)
                {
                    selection[target].enabled=false;
                    stripes[target].enabled=false;
                }
                insert=split;
                target=to;
                if(to>=0)
                {
                    selection[to].enabled=!insert;
                    stripes[to].enabled=insert;
                }
                if(!draggingEvent)return;
                help.text=to<0?"Вне списка   ·   Отмена":insert?"В новую ступень под номером":
                    whole?"Изменить порядок строк":"Вместе с этой ступенью";
                if(to>=0)help.text+=$"   {sequence.Number(to):00}";
            }
            void Point(Vector2 pos)
            {
                if(!draggingEvent)return;
                ghost.anchoredPosition=new Vector2(Mathf.Min(W-176,pos.x*W/Screen.width+14),pos.y*H/Screen.height-H+54);
                int to=-1;
                if(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,pos))
                    for(int i=frozen+1;i<cards.Length;i++)
                        if(RectTransformUtility.RectangleContainsScreenPoint(cards[i],pos)){to=i;break;}
                Target(to,!whole && to>=0 && RectTransformUtility.RectangleContainsScreenPoint(inserts[to],pos));
            }
            cancelEventDrag=()=>{
                draggingEvent=false;
                Target(-1);
                ghost.gameObject.SetActive(false);
                Center?.Workshop?.Hover(null);
                help.text=guide;
            };
            onInstrument+=()=>{
                if(!draggingEvent || Mouse.current==null)return;
                var pos=Mouse.current.position.ReadValue();
                if(max>0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(scroll.viewport,pos,null,out var q) &&
                    q.x>=0 && q.x<=scroll.viewport.rect.width)
                {
                    float speed=q.y>-28?-1:q.y<28-slotHeight?1:0;
                    if(speed!=0)
                        content.anchoredPosition=new Vector2(0,Mathf.Clamp(content.anchoredPosition.y+
                            speed*Time.unscaledDeltaTime*282,0,max));
                }
                Point(pos);
            };

            void Bind(Button button,int source,List<int> ids,VehiclePart module)
            {
                var drag=button.gameObject.AddComponent<CatalogDrag>();
                var hover=button.gameObject.AddComponent<OaHint>();
                string effect=module==null?StageSummary(sequence[source]):SequenceTitle(module)+"    "+module.Spec.Code;
                hover.show=()=>{
                    if(InHand || draggingEvent)return;
                    overStack=true;
                    Center?.Workshop?.Hover(ids);
                    if(brief)help.text=$"{sequence.Number(source):00}    /    {effect}";
                };
                hover.hide=()=>{
                    overStack=false;
                    if(InHand || draggingEvent)return;
                    Center?.Workshop?.EndCommandHover();
                    if(brief)help.text=guide;
                };
                drag.inspect=()=>{
                    if(module!=null){Select(module.id);if(flightEdit==null)FocusSelection(module.id);}
                };
                drag.begin=pos=>{
                    if(source<=frozen)return;
                    if(flightEdit==null)CancelDrag();
                    ui.HideTip();
                    whole=module==null;from=source;draggingEvent=true;
                    payload=(!whole && markedActions.Contains(module.id)?markedActions.ToArray():ids.ToArray());
                    ghost.gameObject.SetActive(true);
                    ghost.SetAsLastSibling();
                    message.text=whole?$"Ступень {sequence.Number(source):00}":payload.Length==1?
                        SequenceTitle(module):$"Команд   × {payload.Length}";
                    help.text="Отпусти на строке   ·   Esc отмена";
                    Center?.Workshop?.Hover(payload);
                    Point(pos);
                };
                drag.drag=Point;
                drag.drop=pos=>{
                    if(!draggingEvent)return;
                    Point(pos);
                    int to=target;
                    bool split=insert;
                    cancelEventDrag();
                    if(to<0 || whole && from==to)return;
                    EventEdit(()=>{
                        if(whole)book.MoveEvent(from,to);
                        else if(book.MoveActions(payload,to,split))
                        {
                            book.Selected=module.id;
                            RevealAction(module.id);
                        }
                    });
                };
            }

            float y=0;
            for(int i=sequence.Count-1;i>=0;i--)
            {
                int row=i;
                int number=sequence.Number(i);
                int h=heights[i];
                var items=sequence[i];
                bool locked=row<=frozen;
                bool bad=row==(full?error:problemRow);
                var card=cards[i]=OaControls.Node(content,"Команда "+number,0,y,width-24,h);
                var line=selection[i]=ui.Image(card,Active,1,1,width-26,h-2,new Color(1,1,1,.6f));
                line.enabled=false;
                var stripe=stripes[row]=ui.Image(card,null,7,h-4,width-39,4,Success);
                stripe.enabled=false;
                bool next=row==(rehearsal>=0?rehearsal:sequence.After(frozen));
                float stackLeft=groups[i].Count>1?49:109;
                string state=bad?"Warning":next?"Selected":"Idle";
                if(brief)
                {
                    if(groups[i].Count<=1)ui.Image(card,"Stages/Stage_"+state,stackLeft,1,58,74);
                    else ui.Image(card,bad?"Panels/Slot_Error":next?"Panels/Slot_Selection":"Panels/Slot_Dark",
                        stackLeft,1,118,h-3);
                    int n=number;
                    var gear=ui.Hit(card,"Настроить ступень "+n,stackLeft-43,0,42,37,
                        ()=>StageControls(row),null,"Порядок ступеней и состав группы");
                    ui.Image(gear.transform,"Stages/Gear_"+state,3,1,35,35);
                    ui.Icon(gear.transform,"Settings",20,18,19,next?Accent:Lavender);
                    float mid=stackLeft+(groups[i].Count>1?59:29);
                    ui.CaptionAt(card,$"{n:00}",mid-23,16,46,16,bad?Danger:next?Accent:Lavender,700,TextAnchor.MiddleCenter);
                }
                else
                {
                    ui.Icon(card,locked?"Check":"GripVertical",13,h*.5f,15,locked?Success:Secondary);
                    ui.CaptionAt(card,$"{number:00}",22,h*.5f,37,18,bad?Warning:locked?Secondary:next?Success:Lavender,700);
                }
                var preferred=items.FirstOrDefault(StageSequence.IsCut)??items.FirstOrDefault();
                var numberHit=ui.Hit(card,"Ступень "+number,brief?stackLeft:0,0,
                    brief?167-stackLeft:60,brief?29:h,()=>{
                    ClearActionMarks();
                    if(full && flightEdit==null && BuildPlan!=null && items.Count>0)Rehearse(row);
                    else if(preferred!=null)Select(preferred.id);
                },null,"Перенести ступень целиком");
                Bind(numberHit,row,items.Select(p=>p.id).ToList(),null);
                int j=0;
                foreach(var group in groups[i])
                {
                    var p=model.Find(group[0]);
                    float left=brief?stackLeft+60*(j%2):61+span*(j%2);
                    float top=brief?30+45*(j/2):(full?39:34)+49*(j/2);
                    float chipWidth=brief?58:span-5,chipHeight=brief?43:47;
                    var chip=ui.Image(card,brief?null:Cell,left,top,chipWidth,chipHeight,brief?Color.clear:Color.white);
                    var active=ui.Image(card,"Panels/Slot_Selection",left,top,chipWidth,chipHeight);
                    if(brief)
                    {
                        ui.Icon(card,SequenceIcon(p),left+(group.Count==1?29:19),top+22,23,next?Accent:OaTheme.Text);
                        if(group.Count>1)
                        {
                            ui.Image(card,"Stages/Count_"+state,left+30,top+14,26,17);
                            ui.CaptionAt(card,"×"+group.Count,left+29,top+22,28,14,OaTheme.Text,700,TextAnchor.MiddleCenter);
                        }
                    }
                    else
                    {
                        ui.Icon(card,SequenceIcon(p),left+17,top+23,18,p.Spec.Motor?Warning:Lavender);
                        string suffix=group.Count==1?full?" №"+p.id:"":" ×"+group.Count;
                        ui.CaptionAt(card,p.Spec.Code+suffix,left+33,top+23,span-40,17,locked?Secondary:OaTheme.Text,700);
                    }
                    var link=full?null:ui.Image(card,null,left+6,top+chipHeight-4,chipWidth-12,3,OaTheme.Focus);
                    if(link)link.enabled=false;
                    int last=-1,part=-1,seen=0;
                    onInstrument+=()=>{
                        if(link && seen!=PointedModule)
                        {
                            seen=PointedModule;
                            link.enabled=seen!=0 && group.Contains(seen);
                        }
                        if(last==markRevision && part==book.Selected)return;
                        part=book.Selected;last=markRevision;
                        active.enabled=rehearsal>=0?row==rehearsal:markedActions.Count>0?group.Exists(markedActions.Contains):group.Contains(part);
                        chip.enabled=!active.enabled;
                    };
                    var button=ui.Hit(card,"Действие "+p.id,left,top,chipWidth,chipHeight,()=>{
                        bool multi=!locked && (full && multiCommands ||
                            Keyboard.current!=null && Keyboard.current.ctrlKey.isPressed);
                        if(!multi)ClearActionMarks();
                        if(multi)
                        {
                            if(markedActions.Contains(p.id))markedActions.ExceptWith(group);
                            else markedActions.UnionWith(group);
                            markRevision++;
                        }
                        Select(markedActions.Count>0 && !markedActions.Contains(p.id)?markedActions.Min():p.id);
                    },null,SequenceTitle(p)+"   ·   Ctrl выбор");
                    Bind(button,row,group,p);
                    j++;
                }
                string effect=StageSummary(items);
                string description=locked?"Выполнено":bad?"Проверь порядок":row==rehearsal?"Показ   ·   "+effect:effect;
                if(!brief)ui.CaptionAt(card,description,65,full?21:17,width-132,full?16:15,
                    bad?Warning:row==(rehearsal>=0?rehearsal:sequence.After(frozen))?Success:Secondary,600);
                if(items.Count==0 && !locked)
                {
                    if(brief)ui.Tool(card,"Minus",stackLeft+29,52,()=>EventEdit(()=>book.RemoveEmpty(row)),"Убрать пустую ступень");
                    else
                    {
                        ui.CaptionAt(card,"Перенеси сюда",73,full?64:57,151,16,Secondary);
                        ui.Tool(card,"Minus",width-103,full?64:57,()=>EventEdit(()=>book.RemoveEmpty(row)),"Убрать пустую ступень");
                    }
                }
                if(!locked)
                {
                    float plusX=brief?stackLeft-43:width-71;
                    float plusY=brief?37:0;
                    ui.Icon(card,"Plus",plusX+21,(h+plusY)*.5f,brief?17:21,Lavender);
                    inserts[row]=(RectTransform)ui.Hit(card,"Вставить перед "+number,plusX,plusY,brief?42:46,h-plusY,
                        ()=>EventEdit(()=>book.InsertEvent(row)),null,"Вставить ниже   ·   Перетащи сюда действие для новой ступени").transform;
                }
                if(!brief)ui.Rule(card,9,h-1,width-46);
                y+=h;
            }
            if(brief)return;
            ui.Button(panel,"Добавить",14,panelHeight-50,162,40,()=>EventEdit(()=>book.InsertEvent(sequence.Count)),false,"Plus",false,"Добавить в конец полёта");
            if(full)
                ui.Button(panel,"После выбранной",184,panelHeight-50,196,40,sequence.At(book.Selected)>=frozen?
                    ()=>EventEdit(()=>book.InsertEvent(sequence.At(book.Selected)+1)):null);
            else ui.Button(panel,"По схеме",184,panelHeight-50,154,40,
                model.sequenceSize>0?()=>EventEdit(book.ResetEvents):null,false,"Undo2",false,"Вернуть порядок по конструкции");
        }
    }
}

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
        bool collapsedEvents,detailStats,draggingEvent;
        Action cancelEventDrag;
        string SequenceTitle(VehiclePart p)=>p.Spec.Motor?"Зажигание":
            p.kind==ModuleKind.Chute?"Автоматика купола":
            p.kind==ModuleKind.Cabin?"Отделение кабины":
            p.kind==ModuleKind.Radial?"Сброс ускорителей":"Сброс ступени";

        void ClearActionMarks()
        {
            markedActions.Clear();markRevision++;
            Center?.Workshop?.Hover(null);
        }
        void EventEdit(Action change)
        {
            ClearActionMarks();
            EditBranch(change);
        }

        static string SequenceIcon(VehiclePart p)=>p.Spec.Motor?"Flame":
            p.kind==ModuleKind.Cabin?"ScanFace":p.kind==ModuleKind.Chute?"Umbrella":"Unplug";

        void EventStack(float x,float limit)
        {
            var sequence=new StageSequence(Drawing);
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
                    var linked=sequence.Group(p.id);
                    ids.UnionWith(linked);
                    group.Add(linked);
                }
                heights[i]=74+49*Math.Max(0,(group.Count-1)/2);
                total+=heights[i];
            }
            float panelHeight=collapsedEvents?62:Mathf.Min(limit,156+total);
            var panel=ui.Panel(page,x,108,352,panelHeight);
            ui.CaptionAt(panel,"Ступени",19,32,144,22,null,700);
            ui.Button(panel,"Состав",157,12,127,41,()=>{CancelDrag();showTree=!showTree;uiDirty=true;},false,"ListTree",showTree);
            ui.Tool(panel,collapsedEvents?"Plus":"Minus",319,32,()=>{collapsedEvents=!collapsedEvents;uiDirty=true;},"Свернуть или раскрыть");
            if(collapsedEvents)return;
            var help=ui.CaptionAt(panel,"Пуск снизу   ·   тяни значок или номер",19,76,314,16,Secondary);
            float slotHeight=panelHeight-156;
            var content=ui.Scroll(panel,7,92,338,slotHeight+12,total);
            var scroll=content.GetComponentInParent<ScrollRect>();
            scroll.inertia=false;
            scroll.scrollSensitivity=55;
            float max=Mathf.Max(0,total-slotHeight);
            // Store distance from launch, so inserting a new final step
            // above the viewport does not pull the first action away.
            content.anchoredPosition=new Vector2(0,Mathf.Clamp(max-eventScroll,0,max));
            scroll.onValueChanged.AddListener(_=>eventScroll=Mathf.Max(0,max-content.anchoredPosition.y));

            var cards=new RectTransform[sequence.Count];
            var selection=new Image[sequence.Count];
            var ghost=OaControls.Node(page,"Перенос команды",0,0,173,47);
            ui.Image(ghost,Active,0,0,173,47);
            var message=ui.CaptionAt(ghost,"",8,23,157,17,null,700,TextAnchor.MiddleCenter);
            ghost.gameObject.SetActive(false);
            int from=-1,target=-1;
            bool whole=false;
            int[] payload=null;
            void Target(int to)
            {
                if(to==target)return;
                if(target>=0)selection[target].enabled=false;
                target=to;
                if(to>=0)selection[to].enabled=true;
            }
            void Point(Vector2 pos)
            {
                if(!draggingEvent)return;
                ghost.anchoredPosition=new Vector2(Mathf.Min(W-176,pos.x*W/Screen.width+14),pos.y*H/Screen.height-H+54);
                int to=-1;
                if(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,pos))
                    for(int i=0;i<cards.Length;i++)
                        if(RectTransformUtility.RectangleContainsScreenPoint(cards[i],pos)){to=i;break;}
                Target(to);
            }
            cancelEventDrag=()=>{
                draggingEvent=false;
                Target(-1);
                ghost.gameObject.SetActive(false);
                Center?.Workshop?.Hover(null);
                help.text="Пуск снизу   ·   тяни значок или номер";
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
                hover.show=()=>{if(!InHand && !draggingEvent)Center?.Workshop?.Hover(ids);};
                hover.hide=()=>{if(!InHand && !draggingEvent)Center?.Workshop?.Hover(null);};
                drag.inspect=()=>{
                    if(module!=null){PickModule(module.id);FocusSelection(module.id);}
                };
                drag.begin=pos=>{
                    CancelDrag();ui.HideTip();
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
                    cancelEventDrag();
                    if(to<0 || whole && from==to)return;
                    EventEdit(()=>{
                        if(whole)Workbench.MoveEvent(from,to);
                        else Workbench.MoveActions(payload,to);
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
                var card=cards[i]=OaControls.Node(content,"Команда "+number,0,y,328,h);
                var line=selection[i]=ui.Image(card,Active,1,1,326,h-2,new Color(1,1,1,.6f));
                line.enabled=false;
                ui.Icon(card,"GripVertical",13,h*.5f,15,Secondary);
                ui.CaptionAt(card,$"{number:00}",22,h*.5f,37,18,row==sequence.First?Success:Lavender,700);
                var preferred=items.FirstOrDefault(StageSequence.IsCut)??items.FirstOrDefault();
                var numberHit=ui.Hit(card,"Ступень "+number,0,0,60,h,()=>{
                    ClearActionMarks();
                    if(preferred!=null)PickModule(preferred.id);
                },null,"Перенести ступень целиком");
                Bind(numberHit,row,items.Select(p=>p.id).ToList(),null);
                int j=0;
                foreach(var group in groups[i])
                {
                    var p=Drawing.Find(group[0]);
                    float left=61+110*(j%2),top=13+49*(j/2);
                    var chip=ui.Image(card,Cell,left,top,105,47);
                    var active=ui.Image(card,Active,left,top,105,47);
                    ui.Icon(card,SequenceIcon(p),left+17,top+23,18,p.Spec.Motor?Warning:Lavender);
                    string suffix=group.Count==1?"":" ×"+group.Count;
                    ui.CaptionAt(card,p.Spec.Code+suffix,left+33,top+23,70,17,null,700);
                    int last=-1,part=-1;
                    onInstrument+=()=>{
                        if(last==markRevision && part==Workbench.Selected)return;
                        part=Workbench.Selected;last=markRevision;
                        active.enabled=markedActions.Count>0?group.Exists(markedActions.Contains):group.Contains(part);
                        chip.enabled=!active.enabled;
                    };
                    var button=ui.Hit(card,"Действие "+p.id,left,top,105,47,()=>{
                        bool multi=Keyboard.current!=null && Keyboard.current.ctrlKey.isPressed;
                        if(!multi)ClearActionMarks();
                        if(multi)
                        {
                            if(markedActions.Contains(p.id))markedActions.ExceptWith(group);
                            else markedActions.UnionWith(group);
                            markRevision++;
                        }
                        PickModule(p.id);
                    },null,SequenceTitle(p)+"   ·   Ctrl выбор");
                    Bind(button,row,group,p);
                    j++;
                }
                if(items.Count==0)
                {
                    ui.CaptionAt(card,"Перенеси сюда",73,36,151,16,Secondary);
                    ui.Tool(card,"Minus",249,37,()=>EventEdit(()=>Workbench.RemoveEmpty(row)),"Убрать пустую ступень");
                }
                ui.Icon(card,"Plus",303,h*.5f,21,Lavender);
                ui.Hit(card,"Вставить перед "+number,281,0,46,h,()=>EventEdit(()=>Workbench.InsertEvent(row)),null,"Вставить пустую строку ниже");
                ui.Rule(card,9,h-1,306);
                y+=h;
            }
            ui.Button(panel,"Добавить",14,panelHeight-50,162,40,()=>EventEdit(()=>Workbench.InsertEvent(sequence.Count)),false,"Plus",false,"Добавить в конец полёта");
            ui.Button(panel,"По схеме",184,panelHeight-50,154,40,
                Drawing.sequenceSize>0?()=>EventEdit(Workbench.ResetEvents):null,false,"Undo2",false,"Вернуть порядок по конструкции");
        }
    }
}

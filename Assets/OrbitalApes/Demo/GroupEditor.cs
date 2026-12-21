using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using Op=OrbitalApes.Celestial.ActionCode;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // One editor in either desk. The workbench commits an undoable drawing
        // edit. In flight only a separate copy owned by the active vehicle changes.
        sealed partial class GroupEditor
        {
            float Width=>Paper.Panel.sizeDelta.x;
            float Inner=>Width-32;
            float MaxHeight=>Flight?host.H-384:host.H-270;
            internal readonly bool Flight;
            internal readonly OaToolWindow Paper;
            internal int Number {get;private set;}
            readonly AurelisView host;
            OaControls ui=>Paper.Desk.Ui;
            ActionDeck Deck=>Flight?host.flightActions:host.Drawing.actions;
            IReadOnlyList<VehiclePart> Parts=>Flight?OriginalModules(host.ContactFlight):host.Drawing.parts;
            ActionSlot Current=>Deck.At(Number)??new ActionSlot{number=Number};
            VehiclePart Live(int id)=>Flight?host.Attached(id):ActionSlot.Find(Parts,id);
            ActionDeck shown;
            VehicleStage stage;
            bool detached;
            int font,piece,edit;
            ActionOrder draft;
            RectTransform panel;
            UnityEngine.UI.Text status;
            float listOffset;

            internal GroupEditor(AurelisView owner,OaToolWindow panel,bool flight)
            {
                host=owner;
                Paper=panel;
                Flight=flight;
            }

            internal void Select(int slot,int id=0)
            {
                Number=host.lastSlot=slot;
                piece=id;
                listOffset=0;
                if(Paper.Folded)Paper.ToggleFold();
                ListOrders();
            }

            Action redraw;
            int hovered,bank;
            Image marker;
            UnityEngine.UI.Text serial;

            // Both the list and the real model edit the same pending set.
            // Suppress normal editing only while the target picker is open.
            internal bool Choosing=>redraw!=null && Valid;
            internal bool Pick(int id)
            {
                if(!Choosing)return false;
                var module=compatible.Find(p=>p.id==id);
                if(module==null)
                {
                    if(id!=0)Inform("Эта деталь не выполняет выбранную команду");
                    return true;
                }
                SelectPart(module,!selected.Contains(id));
                if(module.bank>0)bank=module.bank;
                redraw();
                status.text="№"+id+"   ·   "+module.Spec.Name+(selected.Contains(id)?"   ·   выбрано":"   ·   снято");
                status.color=selected.Contains(id)?Success:Secondary;
                return true;
            }

            internal int Pointed=>Choosing?hovered:0;

            void MarkLocation()
            {
                if(!marker)return;
                bool canShow=hovered!=0 && Choosing && (!Flight || host.CanInspect);
                if(canShow && Live(hovered) is { } p)
                {
                    var screen=host.lens.WorldToScreenPoint(Flight?
                        host.PartRoot.TransformPoint(p.position-host.PartOrigin):
                        host.Center.Workshop.Root.TransformPoint(p.position));
                    canShow=screen.z>0 && host.lens.pixelRect.Contains(screen) && !Paper.Contains(screen);
                    if(canShow)
                    {
                        marker.transform.position=screen;
                        marker.color=selected.Contains(p.id)?Success:Accent;
                    }
                }
                else canShow=false;
                if(canShow!=marker.gameObject.activeSelf)marker.gameObject.SetActive(canShow);
            }

            internal void Refresh()
            {
                if(Paper.Folded)return;
                if(Deck!=shown || font!=ui.TextBoost ||
                    Flight && (stage!=host.ContactFlight.Stack || detached!=host.ContactFlight.Recovery.Detached))
                {
                    if(shown!=Deck)piece=0;
                    ListOrders();
                }
                MarkLocation();
            }

            bool Valid=>Paper.Visible && !Paper.Folded && panel && panel.gameObject.activeInHierarchy &&
                (Flight?host.CanUseActions && stage==host.ContactFlight.Stack &&
                    detached==host.ContactFlight.Recovery.Detached:host.CanCompare && !host.InHand) && Deck==shown;

            void Header()
            {
                shown=Deck;
                font=ui.TextBoost;
                if(Flight)
                {
                    stage=host.ContactFlight.Stack;
                    detached=host.ContactFlight.Recovery.Detached;
                }
                redraw=null;
                naming=false;
                marker=null;
                hovered=0;
                panel=Paper.Rebuild("Группы действий");
                Paper.Summary(Number+"   /   "+ActionName(Current));
                float step=(Inner+6)/ActionDeck.Count;
                for(int i=1;i<=ActionDeck.Count;i++)
                {
                    int n=i;
                    var row=Deck.At(n);
                    float x=16+(n-1)*step;
                    ui.Button(panel,i.ToString(),x,61,step-6,43,()=>Select(n,piece),false,null,n==Number,
                        row!=null?ActionName(row):"Свободная группа "+n).name="Ячейка "+n;
                    if(row?.orders.Count>0)ui.Image(panel,null,x+10,98,step-26,2,n==Number?Accent:OaTheme.Focus);
                }
            }

            RectTransform Scroll(float y,float height,float content,bool remember=false)
            {
                var body=ui.Scroll(panel,16,y,Inner,height,content);
                var scroller=body.GetComponentInParent<ScrollRect>();
                if(content>height-12)
                {
                    ui.ScrollGrip(scroller,Inner-20,8,height-16);
                    if(remember)
                    {
                        body.anchoredPosition=new Vector2(0,Mathf.Clamp(listOffset,0,content-height+12));
                        scroller.onValueChanged.AddListener(_=>{if(body && body.gameObject.activeInHierarchy)listOffset=body.anchoredPosition.y;});
                    }
                }
                return body;
            }

            void Inform(string value)
            {
                status.text=value;
                status.color=Warning;
            }

            void Save(ActionSlot slot)
            {
                if(!Valid)return;
                if(slot.Problem(Parts) is { } problem){Inform(problem);return;}
                if(Flight)
                {
                    if(!host.BindInFlight(slot))return;
                }
                else host.EditBranch(()=>host.Workbench.SetAction(slot));
                ListOrders();
            }

            void Undo()
            {
                if(!Valid)return;
                if(Flight)
                {
                    if(host.previousActions==null)return;
                    (host.flightActions,host.previousActions)=(host.previousActions,host.flightActions);
                    host.ResetActionFeedback();
                }
                else host.EditBranch(()=>host.Workbench.History(false));
                ListOrders();
            }

            bool naming;
            internal bool Writing=>naming && Valid;
            void NameGroup()
            {
                Header();
                ui.CaptionAt(panel,"Название группы "+Number,19,136,Inner-6,17,OaTheme.Text,700);
                var input=ui.Field(panel,Current.title,16,160,Inner,false);
                naming=true;
                input.characterLimit=ActionSlot.TitleLimit;
                status=ui.CaptionAt(panel,"Пустое поле оставит название первой команды",18,226,Inner-4,15,Secondary);
                ui.Button(panel,"Отмена",16,250,151,46,ListOrders,false,"X");
                ui.Button(panel,"Сохранить имя",176,250,Width-192,46,()=>{
                    var slot=Current.Copy();
                    slot.title=input.text.Trim();
                    Save(slot);
                },true,"Check");
                Paper.SetHeight(312);
                input.Select();
                input.ActivateInputField();
            }

            string Audience(ActionOrder o)
            {
                if(o.targets.Length==0)return "Весь аппарат";
                int n=o.targets.Count(id=>Live(id)!=null);
                if(n!=o.targets.Length)return n==0?"Уже отделены":$"На борту   {n} / {o.targets.Length}";
                if(n==1)return ActionSlot.Find(Parts,o.targets[0]).Spec.Code+"    №"+o.targets[0];
                int limit=Width<455?2:4;
                return n>limit?$"Деталей   {n}":"№"+string.Join(", ",o.targets);
            }

            void ListOrders()
            {
                Header();
                draft=null;
                var slot=Current;
                int count=slot.orders.Count;
                ui.CaptionAt(panel,ActionName(slot),20,134,Width-156,20,OaTheme.Text,700);
                ui.Tool(panel,"Имя группы",Width-96,134,NameGroup,"Переименовать группу","Pencil");
                bool canUndo=Flight?host.previousActions!=null:host.Workbench.CanUndo;
                ui.Tool(panel,"Отменить правку",Width-39,134,canUndo?Undo:null,Flight?
                    "Переключить последнюю правку в полёте":"Отменить последнее изменение чертежа","Undo2");
                ui.Rule(panel,16,160,Inner);
                float y=171;
                if(count==0)y=Empty(y);
                else
                {
                    float h=12+Mathf.Min(count,Flight && (piece!=0 || MaxHeight<594)?4:5)*62;
                    var body=Scroll(y,h,count*62,true);
                    for(int i=0;i<count;i++)Row(body,slot,i);
                    y+=h+6;
                }
                if(piece!=0 && Live(piece) is { } p)
                {
                    ui.CaptionAt(panel,$"Выбрано   ·   {p.Spec.Name}   №{p.id}",18,y+21,Width-98,15,OaTheme.Focus,600);
                    ui.Tool(panel,"Сбросить выбор",Width-41,y+21,()=>{piece=0;ListOrders();},"Все доступные детали","X");
                    y+=46;
                }
                bool canRun=Flight && count>0;
                ui.Button(panel,"Добавить команду",16,y,canRun?Inner*.52f:Inner,48,PickOrder,!canRun,"Plus");
                if(canRun)ui.Button(panel,"Выполнить   "+Number,24+Inner*.52f,y,Inner*.48f-8,48,()=>{if(Valid)host.UseAction(Number);},true,"Play-Bold");
                y+=69;
                status=ui.CaptionAt(panel,slot.Confirm?"Опасные команды   ·   нажми группу дважды":
                    Flight?"Правки сохранятся только в этом полёте":"Сохраняется с чертежом   ·   в полёте нажми "+Number,
                    17,y,Inner-2,15,slot.Confirm?Warning:Secondary);
                Paper.SetHeight(y+26);
            }

            void Row(RectTransform body,ActionSlot slot,int index)
            {
                var order=slot.orders[index];
                int y=index*62;
                bool gone=order.targets.Length>0 && order.targets.All(id=>Live(id)==null);
                var fg=gone?Disabled:order.Confirm?Warning:Lavender;
                ui.Icon(body,OrderIcon(order.code),22,y+29,22,fg);
                ui.CaptionAt(body,OrderName(order.code)+"   ·   "+OrderValue(order.code,order.value),46,y+18,Inner-209,16,
                    gone?Disabled:OaTheme.Text,700);
                ui.CaptionAt(body,Audience(order),46,y+42,Inner-209,14,gone?Warning:Secondary);
                ui.Hit(body,"Правка "+(index+1),1,y,Inner-163,58,()=>{if(Valid)Configure(order.Copy(),index);},null,
                    "Настроить команду   ·   "+OrderHint(order.code));
                void MoveRow(int step)
                {
                    var copy=slot.Copy();
                    copy.orders.RemoveAt(index);
                    if(step!=0)copy.orders.Insert(index+step,order.Copy());
                    Save(copy);
                }
                if(index>0)ui.Tool(body,"Выше "+(index+1),Inner-138,y+30,()=>MoveRow(-1),"Выполнить раньше","ArrowUp");
                if(index<slot.orders.Count-1)ui.Tool(body,"Ниже "+(index+1),Inner-89,y+30,()=>MoveRow(1),"Выполнить позже","ArrowDown");
                ui.Tool(body,"Удалить команду "+(index+1),Inner-40,y+30,()=>MoveRow(0),"Убрать команду из группы","X");
                if(index+1<slot.orders.Count)ui.Rule(body,9,y+60,Inner-42);
            }
        }
    }
}

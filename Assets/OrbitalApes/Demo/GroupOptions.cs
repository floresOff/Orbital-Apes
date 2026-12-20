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
        sealed partial class GroupEditor
        {
            readonly HashSet<int> selected=new();
            List<VehiclePart> compatible;

            List<VehiclePart> Available(Op op,bool onlyPiece=false)
            {
                var ready=new List<VehiclePart>();
                foreach(var p in Parts)
                {
                    if(onlyPiece && p.id!=piece || !ActionOrder.Accepts(op,p) || Live(p.id)==null)continue;
                    ready.Add(p);
                }
                return ready;
            }

            // Templates resolve once to the modules on this drawing or live stage.
            // Further edits and losses never enrol a new module by implication.
            float Empty(float y)
            {
                ui.CaptionAt(panel,"Одна кнопка для нескольких действий",19,y+18,Inner-6,17,OaTheme.Text,700);
                y+=42;
                bool any=false;
                void Offer(string name,string icon,string help,params (Op op,int value)[] commands)
                {
                    var slot=Current.Copy();
                    if(slot.title.Length==0)slot.title=name;
                    foreach(var (op,v) in commands)
                    {
                        if(ActionOrder.WholeShip(op) && !VesselOption(op))continue;
                        var targets=Available(op);
                        if(targets.Count==0 && (!ActionOrder.WholeShip(op) || slot.orders.Count==0))continue;
                        if(SingleChannel(op))targets=targets.GroupBy(p=>p.kind).Select(g=>g.First()).ToList();
                        slot.orders.Add(new ActionOrder{code=op,value=v,targets=targets.Select(p=>p.id).ToArray()});
                    }
                    if(slot.orders.Count==0)return;
                    any=true;
                    ui.Button(panel,name,16,y,174,44,()=>Save(slot),false,icon,false,help);
                    ui.CaptionAt(panel,string.Join("  ·  ",slot.orders.Select(o=>OrderName(o.code))),200,y+22,Width-216,15,Secondary);
                    y+=50;
                }
                if(piece==0)
                {
                    Offer("Посадка","LandingGear","Все опоры и тёплый свет на борту",
                        (Op.Gear,1),(Op.Colour,(int)LampTint.Warm),(Op.Lamp,1));
                    Offer("На орбите",OaSymbols.Solar,"Разложить панели и включить антенны",
                        (Op.Panel,1),(Op.Radio,1));
                    Offer("Снять данные","Microscope","Снять показания и поставить записи в очередь передачи",
                        (Op.Reading,0),(Op.Send,0));
                }
                if(!any)
                {
                    ui.CaptionAt(panel,piece==0?"Попробуй выбрать стабилизацию или тягу":"Выбери действие для этой детали",
                        19,y+13,Inner-6,16,Secondary);
                    y+=40;
                }
                return y+10;
            }

            bool VesselOption(Op op)
            {
                bool stock=Flight && host.ContactFlight.Vehicle==null;
                bool Has(Func<VehiclePart,bool> condition)=>Parts.Any(p=>Live(p.id)!=null && condition(p));
                return op switch
                {
                    Op.Ignition or Op.Throttle=>stock || Has(p=>p.Spec.Motor),
                    Op.Chute=>stock || Has(p=>p.kind==K.Chute),
                    Op.Storage=>Has(p=>p.kind==K.Recorder),
                    Op.Relay or Op.Send=>Has(p=>ScienceSpec.For(p.kind).Antenna),
                    Op.Stage=>!stock && (!Flight || host.ContactFlight.NextEvent>=0),
                    _=>true
                };
            }

            void PickOrder()
            {
                if(!Valid)return;
                Header();
                var part=Live(piece);
                var choices=CommandList.Where(op=>ActionOrder.WholeShip(op)?part==null && VesselOption(op):
                    Available(op,part!=null).Count>0).ToArray();
                if(choices.Length==0 && part!=null){piece=0;PickOrder();return;}
                string title=part==null?"Действия на борту":part.Spec.Code+"   №"+part.id+"   /   "+part.Spec.Name;
                ui.CaptionAt(panel,title,18,136,Inner-6,18,OaTheme.Text,700);
                int content=52*((choices.Length+1)/2);
                float h=Mathf.Min(content,Mathf.Floor((MaxHeight-251)/52)*52)+12;
                var body=Scroll(165,h,content);
                for(int i=0;i<choices.Length;i++)
                {
                    var op=choices[i];
                    ui.Button(body,OrderName(op),4+(Inner-28)*.5f*(i%2),2+52*(i/2),(Inner-40)*.5f,46,
                        ()=>{if(Valid)Configure(new ActionOrder{code=op,value=DefaultValue(op)},-1);},
                        false,OrderIcon(op),false,OrderHint(op));
                }
                float y=h+178;
                ui.Button(panel,"Назад",16,y,128,45,ListOrders,false,"ArrowLeft");
                if(part!=null)ui.Button(panel,"Все команды",153,y,Width-169,45,()=>{piece=0;PickOrder();},false,"LayoutGrid");
                else ui.CaptionAt(panel,"Список зависит от состава аппарата",159,y+22,Width-175,15,Secondary);
                Paper.SetHeight(y+61);
            }

            static int DefaultValue(Op op)=>op switch
            {
                Op.Lamp or Op.Gear or Op.Radio or Op.Panel or Op.Hatch or Op.Relay=>0,
                Op.Colour=>(int)LampTint.Warm,Op.Telescope=>(int)BayStop.Working,
                Op.Stabilize=>(int)Sas.Hold,Op.Pitch=>45,Op.Throttle=>100,Op.Program=>10,
                Op.Stage or Op.Fairing or Op.Send or Op.Reading or Op.Viewfinder=>0,
                _=>1
            };

            void SelectPart(VehiclePart p,bool state)
            {
                if(!state){selected.Remove(p.id);return;}
                if(draft.code==Op.Viewfinder)selected.Clear();
                else if(SingleChannel(draft.code))selected.RemoveWhere(id=>Live(id)?.kind==p.kind);
                selected.Add(p.id);
            }

            void Configure(ActionOrder order,int index)
            {
                draft=order;
                edit=index;
                compatible=Available(order.code);
                selected.Clear();
                if(index>=0)
                {
                    foreach(var id in order.targets)if(Live(id)!=null)selected.Add(id);
                }
                else if(!ActionOrder.WholeShip(order.code))
                {
                    var first=compatible.FirstOrDefault(p=>p.id==piece);
                    if(first!=null)SelectPart(first,true);
                    else foreach(var p in compatible)
                    {
                        if(Current.orders.Any(row=>row.code==order.code && Array.IndexOf(row.targets,p.id)>=0))continue;
                        if(SingleChannel(order.code) && compatible.Any(q=>q.kind==p.kind && selected.Contains(q.id)))continue;
                        SelectPart(p,true);
                        if(order.code==Op.Viewfinder)break;
                    }
                }
                DrawOrder();
            }

            void DrawOrder()
            {
                Header();
                var op=draft.code;
                ui.Icon(panel,OrderIcon(op),32,134,25,OaTheme.Focus);
                ui.CaptionAt(panel,OrderName(op),57,134,ActionOrder.WholeShip(op)?Width-76:Width-222,19,OaTheme.Text,700);
                if(!ActionOrder.WholeShip(op))
                    ui.CaptionAt(panel,"ПКМ по модели",Width-165,134,148,14,Secondary,600,TextAnchor.MiddleRight);
                float y=Parameter(159);
                if(!ActionOrder.WholeShip(op))y=ChooseTargets(y+6);
                status=ui.CaptionAt(panel,OrderHint(op),17,y+21,Inner-2,15,Secondary);
                y+=44;
                ui.Button(panel,"Назад",16,y,142,46,edit>=0?ListOrders:PickOrder,false,"ArrowLeft");
                ui.Button(panel,edit>=0?"Применить":"В группу "+Number,167,y,Width-183,46,()=>{
                    var slot=Current.Copy();
                    draft.targets=selected.OrderBy(id=>id).ToArray();
                    if(edit>=0)slot.orders[edit]=draft;else slot.orders.Add(draft);
                    Save(slot);
                },true,"Check");
                Paper.SetHeight(y+62);
            }

            float Parameter(float y)
            {
                Op op=draft.code;
                if(op is Op.Pitch or Op.Program or Op.Throttle)
                {
                    int cap=op==Op.Program?3600:op==Op.Pitch?90:100;
                    var value=ui.CaptionAt(panel,OrderValue(op,draft.value),Width-133,y+21,116,18,OaTheme.Focus,700,TextAnchor.MiddleCenter);
                    var slider=ui.Range(panel,"Значение",66,y+21,Width-248,0,cap,draft.value);
                    slider.wholeNumbers=true;
                    slider.onValueChanged.AddListener(v=>{draft.value=(int)v;value.text=OrderValue(op,draft.value);});
                    ui.Tool(panel,"Шаг вниз",40,y+21,()=>slider.value--,"Уменьшить на 1","Minus");
                    ui.Tool(panel,"Шаг вверх",Width-158,y+21,()=>slider.value++,"Увеличить на 1","Plus");
                    int[] picks=op==Op.Program?new[]{0,5,10,30,60,300}:op==Op.Pitch?new[]{0,15,30,45,60,90}:new[]{0,10,25,50,75,100};
                    for(int i=0;i<picks.Length;i++)
                    {
                        int v=picks[i];
                        ui.Button(panel,OrderValue(op,v),16+i*(Inner+5)/6,y+47,(Inner-25)/6,37,()=>slider.value=v);
                    }
                    return y+91;
                }
                if(op is Op.Send or Op.Fairing or Op.Stage or Op.Viewfinder or Op.Reading)return y;
                var values=op switch
                {
                    Op.Colour=>Enumerable.Range(0,9).ToArray(),
                    Op.Stabilize=>new[]{Sas.Manual,Sas.Hold,Sas.Vertical,Sas.North,Sas.South,Sas.Nadir,
                        Sas.SurfacePrograde,Sas.SurfaceRetrograde,Sas.Prograde,Sas.Retrograde,Sas.Normal,Sas.AntiNormal,
                        Sas.Radial,Sas.RadialIn}.Select(v=>(int)v).ToArray(),
                    Op.Gear or Op.Lamp=>new[]{1,2,0,3},
                    Op.Brightness or Op.Survey or Op.Storage or Op.Chute=>new[]{1,2},
                    Op.Telescope=>new[]{0,1,2},
                    _=>new[]{1,2,0}
                };
                int cols=op==Op.Stabilize?2:Math.Min(values.Length,3);
                if(values.Length==4)cols=2;
                float dx=(Inner+6)/cols;
                int height=op==Op.Colour?41:45;
                for(int i=0;i<values.Length;i++)
                {
                    int val=values[i];
                    string label=OrderValue(op,val);
                    var b=ui.Button(panel,label,16+i%cols*dx,y+i/cols*height,dx-6,height-5,
                        ()=>{draft.value=val;DrawOrder();},false,op==Op.Stabilize?DirectionIcon((Sas)val):null,draft.value==val);
                    if(op==Op.Colour)
                    {
                        var c=LampSpec.For(K.Floodlight).Colour((LampTint)val);
                        c/=Mathf.Max(.001f,Mathf.Max(c.x,Mathf.Max(c.y,c.z)));
                        ui.Image(b.transform,null,5,7,6,22,new Color(c.x,c.y,c.z));
                    }
                }
                return y+(values.Length+cols-1)/cols*height;
            }

            float ChooseTargets(float y)
            {
                ui.Rule(panel,17,y,Inner-2);
                if(compatible.Count==0)
                {
                    ui.CaptionAt(panel,"На борту больше нет подходящих деталей",18,y+28,Inner-6,16,Warning);
                    return y+50;
                }
                marker=ui.Icon(panel,"Crosshair",0,0,36,OaTheme.Focus);
                serial=ui.CaptionAt(marker.transform,"",42,18,68,17,OaTheme.Text,700);
                marker.gameObject.SetActive(false);
                var marks=new List<Action>();
                ui.Icon(panel,"Check",19,y+28,19,Success);
                var label=ui.CaptionAt(panel,"",45,y+28,Width-329,16,OaTheme.Text,700);
                void UpdateSelection()
                {
                    label.text=$"{selected.Count} из {compatible.Count}";
                    foreach(var apply in marks)apply();
                }
                if(draft.code!=Op.Viewfinder)
                {
                    var origin=compatible.FirstOrDefault(p=>p.id==piece && p.bank>0)??
                        compatible.FirstOrDefault(p=>p.bank>0 && selected.Contains(p.id))??compatible.FirstOrDefault(p=>p.bank>0);
                    bank=origin?.bank??0;
                    if(bank>0)ui.Button(panel,"Симметрия",Width-276,y+9,125,37,()=>{
                        selected.Clear();foreach(var p in compatible)if(p.bank==bank)SelectPart(p,true);
                        UpdateSelection();
                    },false,null,false,"Только симметричные копии последней выбранной детали");
                    ui.Button(panel,"Все",Width-145,y+9,62,37,()=>{
                        foreach(var p in compatible)SelectPart(p,true);
                        UpdateSelection();
                    });
                    ui.Button(panel,"Снять",Width-78,y+9,62,37,()=>{selected.Clear();UpdateSelection();});
                }
                y+=53;
                float h=12+Mathf.Min(4,compatible.Count,Mathf.Max(2,Mathf.Floor((MaxHeight-y-118)/47)))*47;
                var body=Scroll(y,h,compatible.Count*47);
                int index=0;
                foreach(var p in compatible)
                {
                    int row=47*index++;
                    var b=ui.Hit(body,"Деталь №"+p.id,3,row+1,Inner-35,44,()=>{
                        if(p.bank>0)bank=p.bank;
                        SelectPart(p,!selected.Contains(p.id));
                        UpdateSelection();
                    },SecondaryButton);
                    var hover=b.gameObject.AddComponent<OaHint>();
                    hover.show=()=>{hovered=p.id;serial.text="№"+p.id;};
                    hover.hide=()=>{if(hovered==p.id)hovered=0;};
                    var mark=ui.Icon(b.transform,"Check",Inner-59,22,22,Success);
                    var glyph=ui.Icon(b.transform,OaSymbols.Part(p.kind),25,22,22);
                    ui.CaptionAt(b.transform,p.Spec.Code+"    "+p.Spec.Name,48,22,Inner-210,16,OaTheme.Text);
                    ui.CaptionAt(b.transform,"№"+p.id,Inner-153,22,68,15,Secondary,600,TextAnchor.MiddleRight);
                    marks.Add(()=>{
                        bool on=selected.Contains(p.id);
                        mark.enabled=on;
                        glyph.color=on?Success:Secondary;
                    });
                }
                redraw=UpdateSelection;
                UpdateSelection();
                return y+h;
            }
        }
    }
}

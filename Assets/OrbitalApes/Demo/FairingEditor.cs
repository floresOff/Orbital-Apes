using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class ShellKnot : MonoBehaviour,IPointerDownHandler,IDragHandler,IPointerUpHandler
    {
        internal Action Select,Release;
        internal Action<Vector2> Move;
        public void OnPointerDown(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)Select();
        }
        public void OnDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)Move(e.position-e.pressPosition);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)Release();
        }
    }

    public sealed partial class AurelisView
    {
        public static VehicleWorkshop CarrierVehicle()
        {
            var w=OpticalVehicle(true);
            w.Selected=w.Drawing.parts.Where(p=>p.kind==K.Decoupler).OrderByDescending(p=>p.position.y).First().id;
            w.Add(K.Fairing);
            return w;
        }

        void LoadCarrier()
        {
            var w=CarrierVehicle();
            Workbench.Replace(w.Drawing,w.Selected);
            StartDraft();
            draftName=FlightNumber("Носитель-01");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=0;partGroup=4;search="";sizeFilter=null;
            RefreshDrawing("N2  ·  Сбрось створки перед отделением O5",true);
        }

        // Draft changes are previewed on a separate drawing. One apply = one
        // change to the workshop undo stack. Escape discards the entire draft.
        sealed class ShellEdit
        {
            public VehicleWorkshop Work;
            public FairingProfile Shape;
            public int Knot,View;
            public float Spread;
            public V Target,Camera;
        }
        ShellEdit fairingEdit;
        public bool FairingDeskOpen=>fairingEdit!=null;
        public FairingProfile PreviewFairing=>fairingEdit?.Shape;
        public int VisibleFairingPanels=>Center?.Workshop?.VisiblePanels??0;

        public void EditFairing()
        {
            if(!InRoom || Center.RoomId!=0 || !FairingProfile.IsBase(Picked) || FairingDeskOpen)return;
            CancelDrag();
            EndRehearsal();
            snapMenu=detailStats=showTree=showFiles=false;
            var draft=new VehicleWorkshop(Drawing.Copy(),Picked.id);
            var shape=new FairingProfile(draft.Active,draft.Drawing.parts);
            fairingEdit=new ShellEdit{Work=draft,Shape=shape,Knot=Mathf.Max(1,shape.Points.Count-4),
                Target=bayTarget,Camera=new V(insideYaw,insidePitch,insideRange)};
            Center.Workshop.Show(draft.Drawing,Picked.id);
            Center.Workshop.OpenSkin(Picked.id);
            insideYaw=shape.Deck.seam-29;
            insidePitch=8;
            FrameFairing();
            uiDirty=true;
        }

        void FrameFairing()
        {
            var s=fairingEdit.Shape;
            bayTarget=Center.Workshop.Root.localPosition+s.Deck.Top+s.Deck.Axis*(s.Height*.48f);
            insideRange=Mathf.Clamp(Mathf.Max(s.Height+.55f,s.Radius*3.25f)*1.76f,3,108);
        }

        public void CommitFairing(bool apply)
        {
            var edit=fairingEdit;
            if(edit==null)return;
            if(apply && edit.Work.Drawing.Encode()!=Drawing.Encode())
                Workbench.Replace(edit.Work.Drawing,edit.Work.Selected);
            fairingEdit=null;
            Center.Workshop.OpenSkin(0);
            bayTarget=edit.Target;
            insideYaw=edit.Camera.x;insidePitch=edit.Camera.y;insideRange=edit.Camera.z;
            orbitHeld=panHeld=false;
            RefreshDrawing(apply?"Обтекатель установлен":null);
        }

        void FairingInput(Keyboard keyboard)
        {
            if(keyboard?.escapeKey.wasPressedThisFrame==true){CommitFairing(false);return;}
            if(keyboard?.enterKey.wasPressedThisFrame==true){CommitFairing(true);return;}
            if(keyboard?.fKey.wasPressedThisFrame==true)FrameFairing();
            var mouse=Mouse.current;
            if(mouse!=null)
            {
                var point=mouse.position.ReadValue();
                BayCamera(mouse,point,OverWorkbench(point));
            }
        }

        void AdjustShell(IReadOnlyList<Vector2> points,int? panels=null,int? seam=null,bool redraw=true)
        {
            var edit=fairingEdit;
            if(edit==null)return;
            var old=edit.Shape;
            // Each drag samples a fresh copy. Discard local history rather
            // than accumulating a complete spacecraft for every mouse movement.
            var draft=new VehicleWorkshop(Drawing.Copy(),edit.Work.Selected);
            if(!draft.ShapeFairing(panels??old.Count,seam??old.Deck.seam,points))return;
            edit.Work=draft;
            edit.Shape=new FairingProfile(draft.Active,draft.Drawing.parts);
            edit.Knot=Mathf.Clamp(edit.Knot,0,edit.Shape.Points.Count-1);
            Center.Workshop.Show(draft.Drawing,draft.Selected);
            if(redraw)uiDirty=true;
        }

        void MoveKnot(Vector2 target,bool redraw=true)
        {
            var edit=fairingEdit;
            if(edit==null)return;
            var pts=edit.Shape.Points.ToArray();
            int i=edit.Knot;
            float radius=i==pts.Length-1?0:Mathf.Clamp(target.x,i==0?1:.22f,FairingProfile.MaxRadius);
            float max=i==pts.Length-1?FairingProfile.MaxHeight:pts[i+1].y-FairingProfile.MinimumGap;
            float height=i==0?0:Mathf.Clamp(target.y,pts[i-1].y+FairingProfile.MinimumGap,max);
            var next=new Vector2(radius,height);
            if((next-pts[i]).sqrMagnitude<.000025f)return;
            pts[i]=next;
            AdjustShell(pts,redraw:redraw);
        }

        void ExtraNode(bool add)
        {
            var edit=fairingEdit;
            int i=edit.Knot;
            var points=edit.Shape.Points.ToList();
            if(add)
            {
                i=Mathf.Min(i,points.Count-2);
                var midpoint=(points[i]+points[i+1])*.5f;
                midpoint.x=Mathf.Max(.22f,midpoint.x);
                points.Insert(i+1,midpoint);
                edit.Knot=i+1;
            }
            else
            {
                points.RemoveAt(i);
                edit.Knot=i-1;
            }
            AdjustShell(points);
        }

        void BuildFairingDesk()
        {
            var edit=fairingEdit;
            var skin=edit.Shape;
            var points=skin.Points;
            var header=ui.Panel(page,32,28,370,68,BarArt);
            ui.Tool(header,"ArrowLeft",35,34,()=>CommitFairing(false),"Вернуться без изменений   Esc");
            ui.CaptionAt(header,"Обтекатель",70,23,260,21,null,700);
            ui.CaptionAt(header,"N2    /    Профиль и створки",70,48,266,15,Secondary);
            var left=ui.Panel(page,32,110,370,716);
            ui.CaptionAt(left,"Контур",21,31,135,21,null,700);
            ui.Button(left,"По грузу",180,13,170,42,()=>{AdjustShell(null);FrameFairing();},
                false,"Expand",skin.Automatic,"Подогнать под всё оборудование над основанием");
            ui.CaptionAt(left,"Потяни точку или задай размер",21,77,327,16,Secondary);
            var surface=ui.Panel(left,18,102,334,370,Cell);
            ProfilePlot(surface,edit);
            void StepIndex(int d)
            {
                edit.Knot=(edit.Knot+d+points.Count)%points.Count;
                uiDirty=true;
            }
            ui.Button(left,"‹",19,482,39,41,()=>StepIndex(-1));
            ui.CaptionAt(left,$"{edit.Knot+1} / {points.Count}",60,503,64,16,null,700,TextAnchor.MiddleCenter);
            ui.Button(left,"›",126,482,39,41,()=>StepIndex(1));
            int i=edit.Knot;
            int lower=Mathf.Min(i,points.Count-2);
            bool more=points.Count<FairingProfile.Limit && points[lower+1].y-points[lower].y>=.2799f;
            bool less=i>0 && i<points.Count-1 && points.Count>3;
            ui.Button(left,"Добавить",179,482,108,41,more?()=>ExtraNode(true):null);
            ui.Button(left,"−",294,482,55,41,less?()=>ExtraNode(false):null,false,null,false,"Убрать выбранную точку");
            void Step(string name,float y,bool locked,Vector2 shift)
            {
                ui.CaptionAt(left,name,21,y,128,16,Secondary);
                ui.Button(left,"−",153,y-20,44,40,locked?null:()=>MoveKnot(points[i]-shift));
                ui.Button(left,"+",304,y-20,44,40,locked?null:()=>MoveKnot(points[i]+shift));
            }
            Step("Высота",555,i==0,Vector2.up*.10f);
            Step("Диаметр",606,i==points.Count-1,Vector2.right*.05f);
            var height=ui.CaptionAt(left,"",194,555,112,17,null,700,TextAnchor.MiddleCenter);
            var diameter=ui.CaptionAt(left,"",194,606,112,17,null,700,TextAnchor.MiddleCenter);
            ui.Rule(left,19,641,332);
            var status=ui.CaptionAt(left,"",22,671,329,16,Secondary);
            ui.CaptionAt(left,"Зазор по габаритам сложенного груза",22,694,322,14,Secondary,500);

            var right=ui.Panel(page,W-352,28,320,367);
            ui.CaptionAt(right,"Створки",20,33,276,20,null,700);
            for(int j=0;j<3;j++)
            {
                int count=j+2;
                ui.Button(right,count.ToString(),18+j*96,62,90,44,
                    ()=>AdjustShell(skin.Automatic?null:points,count),false,null,count==skin.Count);
            }
            ui.CaptionAt(right,"Разворот",20,140,110,16,Secondary);
            void Spin(int step)=>AdjustShell(skin.Automatic?null:points,seam:(skin.Deck.seam+step+360)%360);
            ui.Button(right,"−",124,120,42,40,()=>Spin(-15));
            ui.CaptionAt(right,skin.Deck.seam+"°",168,140,89,17,null,700,TextAnchor.MiddleCenter);
            ui.Button(right,"+",260,120,42,40,()=>Spin(15));
            ui.Rule(right,19,180,282);
            var size=ui.Value(right,"Высота",211,320);
            var width=ui.Value(right,"Диаметр",245,320);
            var mass=ui.Value(right,"Створки",279,320);
            ui.Rule(right,19,306,282);
            var order=new StageSequence(edit.Work.Drawing);
            ui.CaptionAt(right,"Сброс",20,334,123,16,Secondary);
            ui.CaptionAt(right,"Ступень "+order.Number(order.At(skin.Deck.id)).ToString("00"),143,334,155,17,null,700,TextAnchor.MiddleRight);
            var options=ui.Panel(page,W*.5f-254,H-94,508,66,TileArt);
            for(int j=0;j<3;j++)
            {
                int selected=j;
                string label=j==0?"Собрано":j==1?"Раздвинуть":"Груз";
                ui.Button(options,label,10+j*146,10,140,46,()=>{edit.View=selected;uiDirty=true;},false,null,j==edit.View);
            }
            ui.Tool(options,"Scan",474,33,FrameFairing,"В кадр    F",OaSymbols.Focus);
            var accept=ui.Panel(page,W-352,H-98,320,72,BarArt);
            ui.Button(accept,"Отмена",10,10,108,52,()=>CommitFairing(false),false,null,false,"Esc");
            ui.Button(accept,"Применить",126,10,184,52,()=>CommitFairing(true),true,"Check",false,"Enter");
            FairingProfile previous=null;
            int index=-1;
            onInstrument+=()=>{
                if(fairingEdit!=edit)return;
                float goal=edit.View==1?1:0;
                edit.Spread=ui.Motion?Mathf.MoveTowards(edit.Spread,goal,Time.unscaledDeltaTime*2.6f):goal;
                Center.Workshop.OpenSkin(edit.Work.Selected,Mathf.SmoothStep(0,1,edit.Spread),edit.View==2);
                var s=edit.Shape;
                if(previous==s && index==edit.Knot)return;
                previous=s;index=edit.Knot;
                var point=s.Points[index];
                height.text=$"{point.y:N2} м";
                diameter.text=$"{point.x*2:N2} м";
                size.text=$"{s.Height:N2} м";
                width.text=$"{PartSpec.SizeForDiameter(2*s.Radius)}    {s.Radius*2:N2} м";
                mass.text=$"{s.Mass:N1} кг";
                status.text=s.Cargo.Count==0?"Нет груза над основанием":
                    s.Tight?"Проверь пересечение с грузом":$"Минимум   ·   {s.MinClearance*100:N1} см";
                status.color=s.Tight?Warning:s.Cargo.Count==0?Secondary:OaTheme.Focus;
            };
        }
    }
}

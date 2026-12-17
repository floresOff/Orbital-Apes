using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class CatalogDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<Vector2> begin,drag,drop;
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;begin(e.position);}
        public void OnDrag(PointerEventData e)=>drag(e.position);
        public void OnEndDrag(PointerEventData e)=>drop(e.position);
    }

    public sealed partial class AurelisView
    {
        enum BuildTool { Select, Translate, Rotate }
        public VehicleWorkshop Workbench {get;private set;}
        public VehiclePlan BuildPlan {get;private set;}
        public string BuildIssue {get;private set;}
        VehicleDrawing Drawing=>Workbench.Drawing;
        VehiclePart Picked=>Workbench.Active;
        BuildTool buildTool;
        V bayTarget;
        float bayStep=.1f,bayAngle=15,sideAngle;
        const int DrawingSlots=5;
        int copies=1,axisFilter=1,partGroup,slot,ownedSlot=-1,replaceSlot=-1;
        string search="",draftName="Вектор-01",lastWritten,notice;
        bool showMass,showThrust,showFiles,showTree,confirmPad;
        Mount nextMount=Mount.Bottom;
        const string BlueprintKey="OA.Workshop.Drawing.1.";
        static readonly int[] symmetries={1,2,3,4,6,8,-1};
        static readonly float[] distances={.01f,.05f,.1f,.25f,.5f,1,0};
        static readonly float[] angles={1,5,15,30,45,90};
        int dragId,sourceId,joinHost;
        Mount joinFace;
        float joinAzimuth;
        Vector2 startPointer;
        V localStart;
        VehicleWorkshop trial;
        ModuleKind? draggingPart;
        bool dragged;
        string Slot(int index)
        {
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(RecordKey!=null)return RecordKey+index;
#endif
            return BlueprintKey+index;
        }
        static T NextValue<T>(T[] values,T current,int step=1)=>values[(Array.IndexOf(values,current)+values.Length+step)%values.Length];

        public static VehicleWorkshop ExampleVehicle()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(ModuleKind.Cabin);
            w.Add(ModuleKind.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(ModuleKind.Shield);
            w.Add(ModuleKind.TankS);
            w.Add(ModuleKind.MotorS);
            w.Add(ModuleKind.Decoupler);
            w.Edit(p=>p.automatic=true);
            w.Add(ModuleKind.TankL);
            w.Add(ModuleKind.MotorL);
            return new VehicleWorkshop(w.Drawing,cab);
        }
        public static VehicleWorkshop HeavyVehicle()
        {
            var w=ExampleVehicle();
            w.Selected=w.Drawing.parts.Find(p=>p.kind==ModuleKind.TankL).id;
            int mount=w.Add(ModuleKind.Radial,Mount.Side,2);
            int booster=w.Add(ModuleKind.TankL,Mount.Side);
            w.Add(ModuleKind.Nose,Mount.Top);
            w.Selected=booster;
            w.Add(ModuleKind.MotorL);
            return new VehicleWorkshop(w.Drawing,mount);
        }

        void LoadExample(bool heavy)
        {
            var source=heavy?HeavyVehicle():ExampleVehicle();
            Workbench.Replace(source.Drawing,source.Selected);
            StartDraft();
            draftName=heavy?"Стрела-02":"Вектор-01";
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            catalogPage=partGroup=0;search="";
            RefreshDrawing(null,true);
        }

        PartSpec inspection;
        V savedTarget,savedAngles;
        void Inspect(PartSpec spec)
        {
            if(spec==null)
            {
                if(inspection==null)return;
                Center.Workshop.Inspect(null);
                bayTarget=savedTarget;
                insideYaw=savedAngles.x;insidePitch=savedAngles.y;insideRange=savedAngles.z;
            }
            else
            {
                if(inspection==null)
                {
                    CancelDrag();
                    savedTarget=bayTarget;
                    savedAngles=new V(insideYaw,insidePitch,insideRange);
                }
                Center.Workshop.Inspect(spec);
                bayTarget=VehicleDisplay.Showcase;
                insidePitch=spec.Kind==ModuleKind.Shield?-34:spec.Motor?-12:16;
                insideYaw=28;
                insideRange=Mathf.Max(spec.Height,spec.Radius*2)*1.84f;
            }
            inspection=spec;uiDirty=true;
        }

        void InspectInput(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame){Inspect(null);return;}
            if(k.hKey.wasPressedThisFrame){hide=!hide;uiDirty=true;}
            if(k.leftArrowKey.wasPressedThisFrame)StepInspect(-1);
            if(k.rightArrowKey.wasPressedThisFrame)StepInspect(1);
            var mouse=Mouse.current;
            if(mouse==null || EventSystem.current && EventSystem.current.IsPointerOverGameObject())return;
            if(mouse.rightButton.isPressed || mouse.leftButton.isPressed)
            {
                var delta=mouse.delta.ReadValue();
                insideYaw+=delta.x*.29f;
                insidePitch=Mathf.Clamp(insidePitch-delta.y*.27f,-89,89);
            }
            float wheel=mouse.scroll.ReadValue().y;
            if(Mathf.Abs(wheel)<10)wheel*=120;
            insideRange=Mathf.Clamp(insideRange*Mathf.Exp(-wheel*.00115f),1.2f,40);
        }
        void StepInspect(int sign)
        {
            int n=PartSpec.All.Count;
            Inspect(PartSpec.All[((int)inspection.Kind+n+sign)%n]);
        }
        void EnterWorkshop(bool resume)
        {
            inspection=null;
            if(Workbench==null){Workbench=ExampleVehicle();StartDraft();}
            buildTool=BuildTool.Select;showFiles=showTree=confirmPad=false;
            CancelDrag();
            RefreshDrawing(null,!resume);
            if(resume)bayTarget=BayCentre();
        }
        V BayCentre()
        {
            var b=Drawing.Bounds();
            return new V(b.center.x,b.size.y*.5f+.56f,b.center.z);
        }
        public void FrameVehicle(bool part=false)
        {
            var b=Drawing.Bounds();
            bayTarget=BayCentre();
            float size=Mathf.Max(b.size.y+Mathf.Max(b.size.x,b.size.z)*.18f,b.size.x,b.size.z);
            if(part && Picked!=null)
            {
                bayTarget=Picked.position+Center.Workshop.Root.localPosition;
                size=Mathf.Max(Picked.Spec.Height,Picked.Spec.Radius*2);
            }
            insideRange=Mathf.Clamp(size<.01f?14:size*(part?1.95f:1.55f),2,108);
        }
        internal void RefreshDrawing(string message=null,bool fit=false)
        {
            VehiclePlan.TryCompile(Drawing,out var plan,out var problem);
            BuildPlan=plan;BuildIssue=problem;notice=message;
            Center.Workshop.Show(Drawing,Workbench.Selected);
            if(fit)FrameVehicle();
            confirmPad=false;
            uiDirty=true;
        }
        void PickModule(int id)
        {
            // The drawing and plan have not changed. Keep scroll, focus,
            // catalog and socket objects alive on a plain selection.
            bool reuse=!showTree && !showFiles && !confirmPad && notice==null &&
                       Picked!=null && Drawing.parts.Count<=128 && Drawing.Find(id)!=null;
            Workbench.Selected=id;
            showTree=false;
            if(reuse)Center.Workshop.Show(Drawing,id);
            else RefreshDrawing();
        }
        public void PlaceModule(ModuleKind kind)
        {
            var mode=nextMount;
            if(Picked!=null && nextMount!=Mount.Free)
            {
                if(kind==ModuleKind.Chute && Picked.kind==ModuleKind.Cabin)mode=Mount.Top;
                if(kind==ModuleKind.Radial || Picked.kind==ModuleKind.Radial && PartSpec.Get(kind).Capacity>0)
                    mode=Mount.Side;
                if(kind==ModuleKind.Nose && Picked.Spec.Capacity>0)mode=Mount.Top;
            }
            int parent=Workbench.Selected;
            Workbench.Add(kind,mode,copies,sideAngle,Drawing.parts.Count==0?V.zero:Drawing.Bounds().max+V.right*1.2f);
            if(parent!=0 && mode==Mount.Top && (kind==ModuleKind.Chute || kind==ModuleKind.Nose))Workbench.Selected=parent;
            AfterMount(mode);
        }
        void AfterMount(Mount mode)
        {
            if(mode==Mount.Side && Workbench.Partners>1)nextMount=Mount.Bottom;
            string help=Workbench.Partners>1?"Связано   × "+Workbench.Partners+"   ·   Продолжи сборку снизу":null;
            if(Picked?.kind==ModuleKind.Radial)help="Теперь выбери боковой бак";
            RefreshDrawing(help,true);
        }
        void ExtractModule()
        {
            RefreshDrawing(Workbench.Extract()?"Деталь снята, соседние узлы состыкованы":"Можно снять только деталь между двумя узлами",true);
        }
        V Side(VehiclePart p,float angle)=>p.position+p.rotation*Quaternion.AngleAxis(angle,V.up)*V.right*p.Spec.Radius;
        void SetSideAngle(float step)
        {
            sideAngle=Mathf.Repeat(sideAngle+step,360);
            nextMount=Mount.Side;
            uiDirty=true;
        }
        void EditBranch(Action action,bool fit=false)
        {
            action();RefreshDrawing(null,fit);
        }
        void ClearVehicle()
        {
            Workbench.Replace(new VehicleDrawing());
            nextMount=Mount.Bottom;
            buildTool=BuildTool.Select;copies=1;sideAngle=0;
            StartDraft();
            draftName="Проект-"+(slot+1).ToString("00");
            RefreshDrawing("Выбери первую деталь в каталоге",true);
        }

        void StartDraft()
        {
            ownedSlot=replaceSlot=-1;lastWritten=null;
            slot=0;
            for(int i=0;i<DrawingSlots;i++)
                if(!PlayerPrefs.HasKey(Slot(i))){slot=i;break;}
        }

        bool OwnsSlot=>ownedSlot==slot && lastWritten==PlayerPrefs.GetString(Slot(slot));
        void Files(bool open)
        {
            showFiles=open;replaceSlot=-1;uiDirty=true;
        }
        public void StoreDrawing()
        {
            string key=Slot(slot);
            if(PlayerPrefs.HasKey(key) && !OwnsSlot && (!showFiles || replaceSlot!=slot))
            {
                Files(true);replaceSlot=slot;
                return;
            }
            draftName=string.IsNullOrWhiteSpace(draftName)?"Проект-"+(slot+1).ToString("00"):draftName.Trim();
            ownedSlot=slot;replaceSlot=-1;
            lastWritten=Drawing.Encode();
            PlayerPrefs.SetString(key,lastWritten);
            PlayerPrefs.SetString(key+".title",draftName);
            PlayerPrefs.Save();
            showFiles=false;RefreshDrawing("Сохранено   /   "+draftName);
        }
        public bool ReadDrawing(int index)
        {
            string key=Slot(index);
            if(!PlayerPrefs.HasKey(key))return false;
            try
            {
                var encoded=PlayerPrefs.GetString(key);
                var drawing=VehicleDrawing.Decode(encoded);
                var root=drawing.parts.Find(p=>p.parent==0);
                Workbench.Replace(drawing,root?.id??0);
                ownedSlot=slot=index;replaceSlot=-1;lastWritten=encoded;
                draftName=PlayerPrefs.GetString(key+".title","Вектор");
                showFiles=false;RefreshDrawing("Чертёж открыт",true);
                return true;
            }
            catch(Exception e) when(e is FormatException || e is ArgumentException)
            {
                notice="Файл повреждён или несовместим";uiDirty=true;return false;
            }
        }

        public bool RollOut()
        {
            if(!InRoom || Center.RoomId!=0 || BuildPlan==null || BuildPlan.LaunchTwr<=1)return false;
            if(LaunchLab && !confirmPad)
            {
                confirmPad=true;notice="Замена активного полёта. Нажми ещё раз для подтверждения";
                uiDirty=true;return false;
            }
            var terrain=new TerrainColliders(elyria.Atlas);
            ProbeFlight sim;
            try {sim=ProbeFlight.OnPad(Snapshot,earth,terrain,Center.Pad,vehicle:BuildPlan);}
            catch(ArgumentException)
            {
                terrain.Dispose();RefreshDrawing("Не готово основание площадки");return false;
            }
            if(LaunchLab)ReleaseProbes();
            Ground=terrain;
            PortState.selected=5;
            Center.Exit();
            PortState.mode=Place.Flight;uiDirty=true;transition=0;
            Clock.SetRate(0);Clock.Seek(Snapshot.Instant);
            StartRocket(sim);
            return true;
        }

        bool BayTyping()
        {
            var selected=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            return selected && selected.TryGetComponent<InputField>(out var input) && input.isFocused;
        }
        void CancelDrag()
        {
            dragId=joinHost=sourceId=0;draggingPart=null;trial=null;dragged=false;
            if(Workbench!=null)Center?.Workshop?.Show(Drawing,Workbench.Selected);
        }

        Vector2 ScreenPoint(V local)=>lens.WorldToScreenPoint(Center.Workshop.Root.TransformPoint(local));
        V LocalPoint(Vector2 screen,V anchor)
        {
            var root=Center.Workshop.Root;
            var ray=lens.ScreenPointToRay(screen);
            var plane=new Plane(lens.transform.forward,root.TransformPoint(anchor));
            return plane.Raycast(ray,out var distance)?root.InverseTransformPoint(ray.GetPoint(distance)):anchor;
        }
        int PickAt(Vector2 screen)
        {
            var root=Center.Workshop.Root;
            var ray=lens.ScreenPointToRay(screen);
            float best=float.PositiveInfinity;
            int hit=0;
            foreach(var p in Drawing.parts)
            {
                var inverse=Quaternion.Inverse(p.rotation);
                var src=inverse*(root.InverseTransformPoint(ray.origin)-p.position);
                var dir=inverse*root.InverseTransformDirection(ray.direction);
                float r=p.Spec.Radius;
                var box=new Bounds(V.zero,new V(2*r,p.Spec.Height,2*r));
                if(box.IntersectRay(new Ray(src,dir),out float t) && t<best){best=t;hit=p.id;}
            }
            return hit;
        }

        void FindMount(Vector2 screen,VehiclePart moving)
        {
            joinHost=0;
            float best=Mathf.Max(19,Screen.height*.041f);
            var branch=moving==null?null:Drawing.Branch(moving.id);
            foreach(var p in Drawing.parts)
            {
                if(branch!=null && branch.Contains(p))continue;
                void Offer(V point,Mount face,float angle=0)
                {
                    float d=Vector2.Distance(ScreenPoint(point),screen);
                    if(d>=best)return;
                    best=d;joinFace=face;joinHost=p.id;joinAzimuth=angle;
                }
                if(nextMount!=Mount.Side && draggingPart!=ModuleKind.Radial && p.kind!=ModuleKind.Radial)
                {
                    bool blocked=Drawing.parts.Exists(q=>p!=q && (branch==null || !branch.Contains(q)) &&
                        (q.Bottom-p.Top).sqrMagnitude<.000025f);
                    if(!blocked)Offer(p.Top,Mount.Top);
                    if(moving==null || !Drawing.parts.Exists(q=>q!=p && !branch.Contains(q) &&
                        (q.Top-p.Bottom).sqrMagnitude<.000025f))Offer(p.Bottom,Mount.Bottom);
                }
                if(p.kind==ModuleKind.Radial)Offer(Side(p,0),Mount.Side);
                else if(nextMount==Mount.Side || (copies==1 || draggingPart==ModuleKind.Radial) && p.Spec.Capacity>0)
                {
                    Offer(Side(p,sideAngle),Mount.Side,sideAngle);
                    Offer(Side(p,sideAngle+180),Mount.Side,sideAngle+180);
                }
            }
        }
        void BeginPart(ModuleKind kind,Vector2 screen)
        {
            CancelDrag();draggingPart=kind;dragged=true;startPointer=screen;
        }
        bool OverWorkbench(Vector2 screen)
        {
            float x=screen.x*W/Screen.width,y=screen.y*H/Screen.height;
            return x>426 && x<W-416 && y>98 && y<H-91;
        }
        V BuildAxis=>axisFilter==0?V.right:axisFilter==1?V.up:V.forward;
        void PreviewDrop(Vector2 screen)
        {
            if(!dragged || !InRoom || Center.Workshop==null)return;
            var stage=Center.Workshop;
            V original=V.up*(.56f-Drawing.Bounds().min.y);
            stage.Root.localPosition=original;
            if(!OverWorkbench(screen))
            {
                trial=null;stage.Show(Drawing,Workbench.Selected);return;
            }
            var moving=draggingPart.HasValue?null:Drawing.Find(sourceId);
            if(moving==null && !draggingPart.HasValue)return;
            trial=new VehicleWorkshop(Drawing,sourceId);
            joinHost=0;
            if((draggingPart.HasValue || buildTool==BuildTool.Select) && nextMount!=Mount.Free)
                FindMount(screen,moving);
            var point=LocalPoint(screen,moving?.position??Drawing.Bounds().center);
            if(draggingPart.HasValue)
            {
                trial.Selected=joinHost;
                trial.Add(draggingPart.Value,joinHost==0?Mount.Free:joinFace,copies,joinAzimuth,
                    VehicleWorkshop.Grid(point,bayStep));
            }
            else if(buildTool==BuildTool.Rotate)
            {
                float turn=Mathf.Round((screen.x-startPointer.x)*.5f/bayAngle)*bayAngle;
                trial.Move(V.zero,Quaternion.AngleAxis(turn,BuildAxis));
            }
            else if(joinHost!=0) trial.Join(joinHost,joinFace,joinAzimuth);
            else
            {
                if(buildTool==BuildTool.Select)trial.Edit(p=>p.parent=0);
                trial.Move(VehicleWorkshop.Grid(point-localStart,bayStep),Quaternion.identity);
            }
            stage.Show(trial.Drawing,trial.Selected);
            stage.Root.localPosition=original;
        }

        void EndDrop(Vector2 screen)
        {
            if(!dragged || !InRoom || Center.Workshop==null){CancelDrag();return;}
            PreviewDrop(screen);
            if(trial!=null)
            {
                Workbench.Replace(trial.Drawing,trial.Selected);
                bool attached=joinHost!=0;
                Center.Workshop.Root.localPosition=V.up*(.56f-Drawing.Bounds().min.y);
                CancelDrag();
                if(attached)AfterMount(joinFace);
                else RefreshDrawing(null,Drawing.parts.Count==1);
            }
            else CancelDrag();
        }

        void BayInput(Keyboard k)
        {
            if(inspection!=null){InspectInput(k);return;}
            if(BayTyping())return;
            if(k.escapeKey.wasPressedThisFrame)
            {
                if(dragged)CancelDrag();
                else if(showFiles || showTree){showTree=showFiles=false;uiDirty=true;}
                else PortBack();
                return;
            }
            if(k.mKey.wasPressedThisFrame){PortMap();return;}
            if(k.hKey.wasPressedThisFrame){hide=!hide;uiDirty=true;}
            if(k.fKey.wasPressedThisFrame)FrameVehicle(k.shiftKey.isPressed);
            if(k.ctrlKey.isPressed)
            {
                if(k.sKey.wasPressedThisFrame)StoreDrawing();
                if(k.zKey.wasPressedThisFrame)EditBranch(()=>Workbench.History(k.shiftKey.isPressed),true);
                if(k.yKey.wasPressedThisFrame)EditBranch(()=>Workbench.History(true),true);
                if(k.dKey.wasPressedThisFrame)EditBranch(Workbench.Duplicate,true);
            }
            if(k.deleteKey.wasPressedThisFrame)EditBranch(Workbench.Delete,true);
            var mouse=Mouse.current;
            if(mouse==null || draggingPart.HasValue)return;
            var screen=mouse.position.ReadValue();
            if(dragId!=0)
            {
                if(mouse.leftButton.isPressed)
                {
                    if(Vector2.Distance(startPointer,screen)>5)dragged=true;
                    if(dragged)PreviewDrop(screen);
                }
                else if(dragged)EndDrop(screen);
                else CancelDrag();
                return;
            }
            if((!hide && !OverWorkbench(screen)) || showFiles || showTree ||
                EventSystem.current && EventSystem.current.IsPointerOverGameObject())return;
            var delta=mouse.delta.ReadValue();
            var scroll=mouse.scroll.ReadValue().y;
            if(Mathf.Abs(scroll)<10)scroll*=120;
            insideRange=Mathf.Clamp(insideRange*Mathf.Exp(-scroll*.00115f),1.2f,108);
            if(mouse.rightButton.isPressed)
            {
                insideYaw+=delta.x*.27f;
                insidePitch=Mathf.Clamp(insidePitch-delta.y*.19f,-78,78);
            }
            if(mouse.middleButton.isPressed)
            {
                var shift=Quaternion.Euler(insidePitch,insideYaw,0)*new V(-delta.x,-delta.y,0);
                bayTarget+=shift*(insideRange*.84f/Screen.height);
                bayTarget.x=Mathf.Clamp(bayTarget.x,-9,9);
                bayTarget.z=Mathf.Clamp(bayTarget.z,-9,9);
                bayTarget.y=Mathf.Clamp(bayTarget.y,.5f,120);
            }
            if(mouse.leftButton.wasPressedThisFrame)
            {
                int id=PickAt(screen);
                if(id==0)return;
                PickModule(id);
                startPointer=screen;
                sourceId=dragId=id;
                localStart=LocalPoint(screen,Picked.position);
                if(mouse.clickCount.ReadValue()>1)FrameVehicle(true);
            }
        }
    }
}

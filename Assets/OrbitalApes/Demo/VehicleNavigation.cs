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
    internal sealed class CatalogDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public Action<Vector2> begin,drag,drop;
        public Action inspect;
        public void OnPointerClick(PointerEventData e){if(e.button==PointerEventData.InputButton.Right)inspect?.Invoke();}
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;if(e.button==PointerEventData.InputButton.Left)begin(e.pressPosition);}
        public void OnDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)drag(e.position);}
        public void OnEndDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)drop(e.position);}
    }

    public sealed partial class AurelisView
    {
        enum BuildTool { Select, Translate, Rotate }
        public VehicleWorkshop Workbench {get;private set;}
        public VehiclePlan BuildPlan {get;private set;}
        int problemRow=-1;
        public string BuildIssue {get;private set;}
        VehicleDrawing Drawing=>Workbench.Drawing;
        VehicleDrawing cachedDrawing,launchDrawing;
        VehicleDrawing LaunchDrawing
        {
            get
            {
                if(cachedDrawing!=Drawing)
                {
                    launchDrawing=Drawing.LaunchStack();
                    cachedDrawing=Drawing;
                }
                return launchDrawing;
            }
        }
        VehiclePart Picked=>Workbench.Active;
        BuildTool buildTool;
        V bayTarget;
        float bayStep=0,bayAngle=15,sideAngle;
        const int DrawingSlots=SpaceProgram.DesignSlots;
        // The workshop already keeps immutable drawing versions for undo.
        // Share one title and save target across edits within a document, never
        // across "new", example or load. Evict along with the workshop history.
        sealed class DraftHeader
        {
            public string Name="Проект-01",Written,WrittenName;
            public int Slot,Owner=-1;
        }
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<VehicleDrawing,DraftHeader> draftHistory=new();
        DraftHeader currentDraft=new();
        string draftName { get=>currentDraft.Name; set=>currentDraft.Name=value; }
        int slot { get=>currentDraft.Slot; set=>currentDraft.Slot=value; }

        bool SyncDraft()
        {
            if(!draftHistory.TryGetValue(Drawing,out var saved))
            {
                draftHistory.Add(Drawing,currentDraft);
                return false;
            }
            if(saved==currentDraft)return false;
            currentDraft=saved;
            replaceSlot=-1;
            return true;
        }

        int copies=1,axisFilter=1,partGroup,replaceSlot=-1;
        string search="",assemblyNotice;
        float messageUntil;
        string notice
        {
            get=>assemblyNotice;
            set{assemblyNotice=value;messageUntil=Time.unscaledTime+5;}
        }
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
            return Scoped(BlueprintKey)+index;
        }
        static T NextValue<T>(T[] values,T current,int step=1)=>values[(Array.IndexOf(values,current)+values.Length+step)%values.Length];

        // Same connectors as a hand assembly. No hidden launch-only components.
        public static VehicleWorkshop StarterVehicle(bool instruments=false)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(ModuleKind.Cabin);
            w.Add(ModuleKind.Chute,Mount.Top);
            w.Selected=cab;
            int tank=w.Add(ModuleKind.TankS);
            w.Add(ModuleKind.MotorS);
            if(instruments)
            {
                void Fit(ModuleKind k,float angle){w.Selected=tank;w.Add(k,Mount.Side,1,angle);}
                Fit(ModuleKind.Barometer,0);
                Fit(ModuleKind.Densimeter,90);
                Fit(ModuleKind.Battery,180);
                Fit(ModuleKind.Whip,270);
                InstrumentGroup(w,1,"Воздух и передача",ModuleKind.Densimeter,ModuleKind.Barometer);
            }
            return new VehicleWorkshop(w.Drawing,cab);
        }

        void LoadStarter(bool sensors)
        {
            var source=StarterVehicle(sensors);
            Workbench.Replace(source.Drawing,source.Selected);
            StartDraft();draftName=FlightNumber(sensors?"Воздух-02":"Прыжок-01");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=partGroup=0;search="";sizeFilter=null;
            RefreshDrawing(sensors?"Группа 1   ·   Отправь данные до отделения кабины":
                "Короткий полёт   ·   на высоте от 100 м отдели кабину",true);
        }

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

        // Same assembly path and validation as a user blueprint. Put the
        // recorder and instruments above the first cut. K1 rides home with C1.
        public static VehicleWorkshop ResearchVehicle()
        {
            var w=ExampleVehicle();
            var cab=w.Selected;
            int kit=w.Add(ModuleKind.Sampler,Mount.Top);
            w.Selected=w.Drawing.parts.Find(p=>p.kind==ModuleKind.Shield).id;
            w.Add(ModuleKind.PowerBank);
            int rack=w.Add(ModuleKind.Truss);
            void Install(int id,ModuleKind kind,float angle,float height,int count=1)
            {
                w.Selected=id;
                w.Add(kind,Mount.Side,count,angle,height:height);
            }
            Install(rack,ModuleKind.SolarTile,0,0,2);
            Install(kit,ModuleKind.Pyrometer,45,0);
            Install(kit,ModuleKind.Densimeter,90,0);
            Install(kit,ModuleKind.Whip,0,0);
            Install(kit,ModuleKind.Battery,180,0);
            Install(rack,ModuleKind.Telescope,90,.56f);
            Install(rack,ModuleKind.Barometer,90,0);
            Install(rack,ModuleKind.Thermometer,90,-.55f);
            Install(kit,ModuleKind.Gravimeter,270,0);
            Install(rack,ModuleKind.Radiometer,270,-.10f);
            Install(rack,ModuleKind.VacuumGauge,270,-.66f);
            Install(rack,ModuleKind.ImpactProbe,45,.15f);
            Install(rack,ModuleKind.Anemometer,225,.15f);
            int tank=w.Drawing.parts.Find(p=>p.kind==ModuleKind.TankS).id;
            Install(tank,ModuleKind.SolarWing,90,0,2);
            Install(tank,ModuleKind.Dish,0,.70f);
            Install(tank,ModuleKind.Recorder,180,.70f);
            Install(tank,ModuleKind.Radar,180,-.64f);
            return new VehicleWorkshop(w.Drawing,cab);
        }

        // Small survey payload with a quiet forward mount. No sample container.
        public static VehicleWorkshop CompassVehicle()
        {
            var w=ExampleVehicle();
            int cab=w.Selected;
            w.Selected=w.Drawing.parts.Find(p=>p.kind==ModuleKind.Shield).id;
            int truss=w.Add(ModuleKind.Truss);
            int tank=w.Drawing.parts.Find(p=>p.kind==ModuleKind.TankS).id;
            void Fit(int id,ModuleKind kind,float bearing,float y)
            {
                w.Selected=id;
                w.Add(kind,Mount.Side,1,bearing,height:y);
            }
            Fit(truss,ModuleKind.Magnetometer,0,.47f);
            Fit(truss,ModuleKind.Gravimeter,180,.47f);
            Fit(truss,ModuleKind.SolarTile,90,0);
            Fit(truss,ModuleKind.SolarTile,270,0);
            Fit(tank,ModuleKind.Battery,0,0);
            Fit(tank,ModuleKind.Recorder,180,0);
            Fit(tank,ModuleKind.Whip,90,0);
            return new VehicleWorkshop(w.Drawing,cab);
        }

        void LoadResearch()=>LoadLab(false);
        void LoadLab(bool compass)
        {
            var source=compass?CompassVehicle():ResearchVehicle();
            Workbench.Replace(source.Drawing,source.Selected);
            StartDraft();
            draftName=FlightNumber(compass?"Компас-01":"Спектр-03");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=0;partGroup=7;search="";sizeFilter=null;
            RefreshDrawing(compass?"Сканер готов к съёмке с орбиты":"Приборы можно проверить до запуска",true);
        }

        void LoadExample(bool heavy)
        {
            var source=heavy?HeavyVehicle():ExampleVehicle();
            Workbench.Replace(source.Drawing,source.Selected);
            StartDraft();
            draftName=FlightNumber(heavy?"Стрела-02":"Вектор-01");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=partGroup=0;search="";sizeFilter=null;
            RefreshDrawing(null,true);
        }

        PartSpec inspection;
        V savedTarget,savedAngles;
        void Inspect(PartSpec spec)
        {
            inspectLeft=inspectRight=false;
            if(spec==null)
            {
                if(inspection==null)return;
                inspectSet=null;
                Center.Workshop.Inspect(null);
                bayTarget=savedTarget;
                insideYaw=savedAngles.x;insidePitch=savedAngles.y;insideRange=savedAngles.z;
            }
            else
            {
                if(inspection==null)
                {
                    CancelDrag();
                    var terms=WorkshopEntry.Terms(search);
                    inspectSet=WorkshopEntry.All.Where(entry=>MatchesShelf(entry,terms) &&
                        (terms.Length>0 || partGroup!=0 || !foldedGroups.Contains(entry.Group)))
                        .OrderBy(entry=>entry.Group).Select(entry=>entry.Part).ToArray();
                    savedTarget=bayTarget;
                    savedAngles=new V(insideYaw,insidePitch,insideRange);
                }
                inspectIndex=Array.IndexOf(inspectSet,spec);
                if(inspectIndex<0){inspectSet=new[]{spec};inspectIndex=0;}
                Center.Workshop.Inspect(spec);
                bayTarget=VehicleDisplay.Showcase;
                insidePitch=spec.Kind==ModuleKind.Shield?-34:spec.Motor?-12:16;
                // Start on the dark door, clear of the service masts.
                insideYaw=9;
                insideRange=Mathf.Max(spec.Height,spec.Radius*2)*1.84f;
            }
            inspection=spec;uiDirty=true;
        }

        bool inspectLeft,inspectRight;
        PartSpec[] inspectSet;
        int inspectIndex;

        void InspectInput(Keyboard k)
        {
            if(k!=null)
            {
                if(k.escapeKey.wasPressedThisFrame){Inspect(null);return;}
                if(k.hKey.wasPressedThisFrame){hide=!hide;uiDirty=true;}
                if(k.leftArrowKey.wasPressedThisFrame)StepInspect(-1);
                if(k.rightArrowKey.wasPressedThisFrame)StepInspect(1);
            }
            var m=Mouse.current;
            if(m==null)return;
            bool left=m.leftButton.wasPressedThisFrame,right=m.rightButton.wasPressedThisFrame;
            double steps=WheelSteps(m);
            bool clear=(left || right || steps!=0) && OverWorkbench(m.position.ReadValue());
            if(left)inspectLeft=clear;
            if(right)inspectRight=clear;
            inspectLeft&=m.leftButton.isPressed;
            inspectRight&=m.rightButton.isPressed;
            if(inspectLeft && !left || inspectRight && !right)OrbitBay(m.delta.ReadValue());
            if(clear && steps!=0)ZoomBay(steps);
        }
        void StepInspect(int sign)
        {
            int n=inspectSet.Length;
            if(n>1)Inspect(inspectSet[(inspectIndex+n+sign)%n]);
        }
        void EnterWorkshop(bool resume)
        {
            inspection=null;inspectSet=null;orbitHeld=panHeld=false;
            HidePartCommands();snapMenu=false;
            if(Workbench==null)
            {
                Workbench=new VehicleWorkshop();StartDraft();
                draftName="Проект-"+(slot+1).ToString("00");
                library=catalogFolded=false;nextMount=Mount.Bottom;copies=1;
                listOffset=partGroup=0;search="";sizeFilter=null;
            }
            fairingEdit=null;Center.Workshop.OpenSkin(0);
            buildTool=BuildTool.Select;showFiles=showTree=confirmPad=false;
            CancelDrag();
            RefreshDrawing(null,!resume);
            if(resume && Drawing.parts.Count!=0)bayTarget=BayCentre();
        }
        V BayCentre()
        {
            var b=Drawing.Bounds();
            return b.center+Center.Workshop.Root.localPosition;
        }
        public void FrameVehicle(bool part=false)
        {
            refreshMount=true;
            if(Drawing.parts.Count==0)
            {
                insideRange=34;bayTarget=V.up*16;
                AimBay(-8,6);
                return;
            }
            var b=Drawing.Bounds();
            bayTarget=BayCentre();
            float size=Mathf.Max(b.size.y+Mathf.Max(b.size.x,b.size.z)*.18f,b.size.x,b.size.z);
            if(part && Picked!=null)
            {
                bayTarget=Picked.position+Center.Workshop.Root.localPosition;
                size=Mathf.Max(Picked.Spec.Height,Picked.Spec.Radius*2);
            }
            insideRange=Mathf.Clamp(size<.01f?14:size*(part?1.95f:1.55f),part?1.2f:2,108);
            LimitBay();
        }
        internal void RefreshDrawing(string message=null,bool fit=false)
        {
            if(SyncDraft())
            {
                fit=true;
                message="Возврат к чертежу «"+draftName+"»";
            }
            HidePartCommands();ClearActionMarks();
            problemRow=-1;
            try
            {
                BuildPlan=VehiclePlan.Prepare(LaunchDrawing);
                BuildIssue=BuildPlan.Advisory;
            }
            catch(FormatException error)
            {
                BuildPlan=null;BuildIssue=error.Message;
            }
            notice=message;
            Center.Workshop.Show(Drawing,Workbench.Selected);
            // The camera is anchored to the drawing, never to its changing
            // bounding box. Keep clearance for new engines below the stack.
            var root=Center.Workshop.Root;
            var bounds=Drawing.Bounds();
            if(fit || root.localPosition.y==0)
            {
                root.localPosition=V.up*(Drawing.parts.Count==0?24:Mathf.Min(8,Mathf.Max(.56f,130-bounds.size.y))-bounds.min.y);
                if(fit && Drawing.parts.Count==0)
                {
                    insideRange=34;bayTarget=V.up*16;
                }
                else if(fit)FrameVehicle();
            }
            else if(bounds.min.y+root.localPosition.y<.56f)
            {
                var lift=V.up*(8-bounds.min.y-root.localPosition.y);
                root.localPosition+=lift;
                bayTarget+=lift;
            }
            confirmPad=false;
            uiDirty=true;
        }
        void PickModule(int id)
        {
            // The drawing and plan have not changed. Keep scroll, focus,
            // catalog and socket objects alive on a plain selection.
            HidePartCommands();
            bool reuse=!detailStats && !showTree && !showFiles && !confirmPad &&
                       Picked!=null && Drawing.parts.Count<=128 && Drawing.Find(id)!=null;
            Workbench.Selected=id;notice=null;
            detailStats=false;showTree=false;
            if(reuse)Center.Workshop.Show(Drawing,id);
            else RefreshDrawing();
        }
        public void PlaceModule(ModuleKind kind)
        {
            CancelDrag();
            if(!KnownPart(kind)){FindTechnology(kind);return;}
            if(kind==ModuleKind.LandingLeg && nextMount!=Mount.Free && Picked?.kind!=ModuleKind.Cabin &&
                Drawing.parts.Count(q=>q.kind==ModuleKind.Cabin)==1)
                Workbench.Selected=Drawing.parts.Find(q=>q.kind==ModuleKind.Cabin).id;
            var mode=Picked==null?Mount.Free:nextMount;
            if(Picked!=null && nextMount!=Mount.Free)
            {
                if(kind==ModuleKind.Spectrograph)
                {
                    if(SpectralTrace.Supports(Picked.kind))
                    {
                        var below=Drawing.Find(Picked.parent);
                        if(below!=null && (below.Top-Picked.Bottom).sqrMagnitude<.000025f)
                        {
                            Workbench.Selected=below.id;
                            mode=Mount.Top;
                        }
                        else mode=Mount.Bottom;
                    }
                    else if(Picked.Spec.Control || Picked.kind is ModuleKind.Rack or ModuleKind.Truss or ModuleKind.PowerBank ||
                        Drawing.parts.Exists(p=>p.parent==Picked.id && SpectralTrace.Supports(p.kind)))mode=Mount.Top;
                }
                if(kind is (ModuleKind.Reflector or ModuleKind.Observatory) &&
                    (Picked.Spec.Control || Picked.kind is ModuleKind.Rack or ModuleKind.Truss or ModuleKind.Adapter or ModuleKind.PowerBank or ModuleKind.Spectrograph))
                    mode=Mount.Top;
                if(kind==ModuleKind.Fairing && Picked.kind is ModuleKind.Decoupler or ModuleKind.FlightComputer or ModuleKind.Rack or ModuleKind.PowerBank)
                    mode=Mount.Bottom;
                if(kind==ModuleKind.Chute && (Picked.kind==ModuleKind.Cabin || Picked.kind==ModuleKind.Sampler))mode=Mount.Top;
                if(kind==ModuleKind.Sampler && Picked.kind==ModuleKind.Cabin)mode=Mount.Top;
                if(PartSpec.Get(kind).SkinMount)mode=Mount.Side;
                if(kind==ModuleKind.Radial || Picked.kind==ModuleKind.Radial && PartSpec.Get(kind).Capacity>0)
                    mode=Mount.Side;
                if(kind==ModuleKind.Nose && Picked.Spec.Capacity>0)mode=Mount.Top;
            }
            int parent=Workbench.Selected;
            float bearing=sideAngle,lift=0;
            if(mode==Mount.Free && Drawing.parts.Count>0)
            {
                var bounds=Drawing.Bounds();
                var beside=bounds.center+V.right*(bounds.extents.x+PartSpec.Get(kind).Radius+.7f);
                Workbench.Add(kind,Mount.Free,free:beside);
                RefreshDrawing();
                return;
            }
            if(mode!=Mount.Free && PartSpec.Get(kind).SkinMount)
            {
                if(Picked==null || !Picked.Spec.Accepts(PartSpec.Get(kind)))
                {
                    RefreshDrawing(kind==ModuleKind.LandingLeg?"Сначала выбери кабину C1":Picked?.kind==ModuleKind.Sampler?"На K1 помещаются только малые приборы":"Выбери C0, бак, раму или секцию");return;
                }
                if(!Workbench.FindEquipmentSeat(PartSpec.Get(kind),copies,sideAngle,out bearing,out lift))
                {
                    RefreshDrawing(kind==ModuleKind.LandingLeg?"На поясе C1 нет места. Уменьши симметрию":"Перетащи на свободное место");return;
                }
            }
            if(mode!=Mount.Free && kind==ModuleKind.Sampler && (Picked?.kind!=ModuleKind.Cabin ||
               Drawing.parts.Exists(p=>p.kind==ModuleKind.Sampler)))
            {
                RefreshDrawing("K1   ·   Один комплект над кабиной");return;
            }
            Workbench.Add(kind,mode,copies,bearing,Drawing.parts.Count==0?V.zero:Drawing.Bounds().max+V.right*1.2f,lift);
            if(parent!=0 && (mode==Mount.Top && (kind is ModuleKind.Chute or ModuleKind.Nose or ModuleKind.Observatory ||
                kind==ModuleKind.Sampler && Drawing.parts.Exists(p=>p.kind==ModuleKind.Chute)) ||
                mode==Mount.Side && PartSpec.Get(kind).SkinMount))Workbench.Selected=parent;
            AfterMount(mode);
        }
        void AfterMount(Mount mode)
        {
            if(mode==Mount.Side && Workbench.Partners>1)nextMount=Mount.Bottom;
            string help=Workbench.Partners>1?"Связано   × "+Workbench.Partners+"   ·   Продолжи сборку снизу":null;
            if(FairingProfile.IsBase(Picked))help="N2 подстроится под груз   ·   Выбери «Форма и раскрытие»";
            if(Picked?.kind==ModuleKind.Radial)
                help=Drawing.parts.Exists(p=>p.parent==Picked.id)?
                    "Блок установлен   ·   Порядок запуска в «Ступенях»":"Теперь выбери боковой бак";
            RefreshDrawing(help);
        }
        void ExtractModule()
        {
            RefreshDrawing(Workbench.Extract()?"Деталь снята, соседние узлы состыкованы":"Можно снять только деталь между двумя узлами");
        }
        V Side(VehiclePart p,float angle)=>p.position+p.rotation*Quaternion.AngleAxis(angle,V.up)*V.right*p.Spec.Radius;
        void SetSideAngle(float step)
        {
            sideAngle=Mathf.Repeat(sideAngle+step,360);
            nextMount=Mount.Side;
            uiDirty=true;
        }
        void EditBranch(Action action)
        {
            CancelDrag();action();RefreshDrawing();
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
            currentDraft=new DraftHeader();
            replaceSlot=-1;
            for(int i=0;i<DrawingSlots;i++)
                if(!SavedDesign(i).Present){slot=i;break;}
        }

        ProgramDesign ReadLocalDesign(int index,bool branch)
        {
            string key=branch?AssemblyKey(index):Slot(index);
            if(!PlayerPrefs.HasKey(key))return default;
            string title=branch?"Сборка":PlayerPrefs.GetString(key+".title","Вектор");
            return new ProgramDesign(PlayerPrefs.GetString(key),title);
        }

        ProgramDesign SavedDesign(int index,bool branch=false)=>
            Career!=null?Career.Design(index,branch):ReadLocalDesign(index,branch);

        bool WriteDesign(int index,string title,string encoded,bool branch=false)
        {
            if(Career!=null)return Career.SaveDesign(index,title,encoded,branch);
            string key=branch?AssemblyKey(index):Slot(index);
            PlayerPrefs.SetString(key,encoded);
            if(!branch)PlayerPrefs.SetString(key+".title",title);
            PlayerPrefs.Save();
            return true;
        }

        bool OwnsSlot
        {
            get
            {
                if(currentDraft.Owner!=slot)return false;
                var file=SavedDesign(slot);
                return file.Present && currentDraft.Written==file.Data && currentDraft.WrittenName==file.Title;
            }
        }
        void Files(bool open)
        {
            CancelDrag();
            HidePartCommands();snapMenu=false;
            if(open && !showFiles)expeditionDesigns=false;
            showFiles=open;replaceSlot=-1;uiDirty=true;
        }
        public void StoreDrawing()
        {
            if(SavedDesign(slot).Present && !OwnsSlot && (!showFiles || replaceSlot!=slot))
            {
                Files(true);replaceSlot=slot;
                return;
            }
            draftName=string.IsNullOrWhiteSpace(draftName)?"Проект-"+(slot+1).ToString("00"):draftName.Trim();
            string encoded=Drawing.Encode();
            if(!WriteDesign(slot,draftName,encoded))
            {
                replaceSlot=-1;
                showFiles=false;
                RefreshDrawing(Career?.Error??"Не удалось сохранить чертёж");
                return;
            }
            currentDraft.Owner=slot;
            replaceSlot=-1;
            currentDraft.Written=encoded;
            currentDraft.WrittenName=draftName;
            showFiles=false;RefreshDrawing("Сохранено   /   "+draftName);
        }
        public bool ReadDrawing(int index)
        {
            if((uint)index>=DrawingSlots || Workbench==null)return false;
            var saved=SavedDesign(index);
            if(!saved.Present)return false;
            try
            {
                var encoded=saved.Data;
                var drawing=VehicleDrawing.Decode(encoded);
                // The public load path may be used without opening the drawer.
                // Only cancel a held branch once the replacement was decoded.
                CancelDrag();
                var root=drawing.parts.Find(p=>p.parent==0);
                Workbench.Replace(drawing,root?.id??0);
                string title=saved.Title;
                currentDraft=new DraftHeader { Slot=index,Owner=index,Written=encoded,WrittenName=title,Name=title };
                replaceSlot=-1;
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
            CancelDrag();
            if(!InRoom || Center.RoomId!=0 || BuildPlan==null)return false;
            if(!CanPayForRollout())return false;
            if(LaunchLab && !confirmPad)
            {
                confirmPad=true;
                notice=CanLeaveInOrbit?"Спутник останется на орбите   ·   Журнал полётов":
                    "Текущий полёт завершится. Подтверди замену";
                uiDirty=true;return false;
            }
            var terrain=new TerrainColliders(elyria.Atlas);
            ProbeFlight sim;
            try {sim=ProbeFlight.OnPad(Snapshot,earth,terrain,Center.Pad,vehicle:BuildPlan);}
            catch(ArgumentException)
            {
                terrain.Dispose();RefreshDrawing("Не готово основание площадки");return false;
            }

            string older=null;
            string before=Career==null?null:CaptureCentre(out older);
            var keep=CanLeaveInOrbit?Career.Park(programTicket,ContactFlight,older):null;
            if(LaunchLab)ReleaseProbes();
            Ground=terrain;
            PortState.selected=5;
            Center.Exit();
            PortState.mode=Place.Flight;uiDirty=true;transition=0;
            Clock.SetRate(0);Clock.Seek(Snapshot.Instant);
            StartRocket(sim,name:FlightNumber(draftName));
            if(Career!=null)
            {
                programTicket=Guid.NewGuid().ToString("N");
                string after=CaptureCentre(out string flight);
                if(Career.Purchase(new LaunchQuote(Drawing),after,flight,flightName,programTicket,Snapshot.Instant.Seconds,Payload?.FlightId,keep))return true;
                ReleaseProbes();
                if(!RestoreCentre(before))
                {
                    PortState.mode=Place.Exterior;
                    OpenCenter();
                }
                notice=saveMessage=Career.Error??"Выкатка отменена. Деньги остались на счёте.";
                saveUntil=Time.unscaledTime+4;uiDirty=true;
                return false;
            }
            return true;
        }

        bool BayTyping()
        {
            var selected=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            return selected && selected.TryGetComponent<InputField>(out var input) && input.isFocused;
        }
        // Selection is not an edit. Both a held part and a drag use exactly
        // the same tentative drawing and commit it once on confirmation.
        bool carrying;
        VehicleDrawing inBundle;
        int pickupFrame;
        Quaternion handRotation=Quaternion.identity;
        Vector2 lastPreview;
        Vector2? handTarget;
        bool previewValid,refreshMount;
        bool returnToSelect;

        void SyncPlacement()
        {
            if(!refreshMount)return;
            refreshMount=false;
            if(!InHand || buildTool!=BuildTool.Select || !InRoom || Mouse.current==null)return;
            previewValid=false;
            PreviewDrop(Mouse.current.position.ReadValue());
        }
        bool HintInvalid;
        string hintReason;
        VehiclePart Ghost=>trial?.Active;
        bool CanPlace=>trial!=null && !HintInvalid;
        bool freeMode=>nextMount==Mount.Free;
        bool InHand=>draggingPart.HasValue || dragId!=0 && dragged;
        bool orbitHeld,panHeld;
        Vector2 panStart,orbitStart;
        bool wasOrbit,wasPan;
        readonly List<RaycastResult> uiObjects=new();
        PointerEventData pointer;
        int previousCopies=2;
        void CancelDrag()
        {
            if(returnToSelect){uiDirty=true;returnToSelect=false;}
            onHandle=false;dragId=joinHost=sourceId=0;draggingPart=null;trial=null;dragged=false;
            hoveringBin=false;dragTree.Clear();
            previewValid=carrying=HintInvalid=false;inBundle=null;
            handRotation=Quaternion.identity;hintReason=null;handTarget=null;
            if(turnTool!=null && !turnTool.Pinned)turnTool.Close();
            draggedIds.Clear();
            if(Workbench!=null && InRoom && Center?.Workshop!=null)
                Center.Workshop.Show(Drawing,Workbench.Selected);
        }

        Vector2 ScreenPoint(V local)=>lens.WorldToScreenPoint(Center.Workshop.Root.TransformPoint(local));
        V LocalPoint(Vector2 screen,V anchor)
        {
            var root=Center.Workshop.Root;
            var ray=lens.ScreenPointToRay(screen);
            var plane=new Plane(lens.transform.forward,root.TransformPoint(anchor));
            return plane.Raycast(ray,out var distance)?root.InverseTransformPoint(ray.GetPoint(distance)):anchor;
        }
        void BeginPart(ModuleKind kind,Vector2 screen)
        {
            CancelDrag();
            returnToSelect=buildTool!=BuildTool.Select;
            draggingPart=kind;dragged=true;startPointer=screen;
            buildTool=BuildTool.Select;
            ui.HideTip();
        }
        void TakePart(ModuleKind kind)
        {
            if(!KnownPart(kind)){FindTechnology(kind);return;}
            if(carrying && draggingPart==kind){CancelDrag();return;}
            BeginPart(kind,Mouse.current?.position.ReadValue()??default);
            pickupFrame=Time.frameCount;
            carrying=true;
        }
        bool OverWorkbench(Vector2 screen)
        {
            uiObjects.Clear();
            if(screen.x<0 || screen.y<0 || screen.x>=Screen.width || screen.y>=Screen.height)return false;
            if(hide)return true;
            if(showFiles || showTree)return false;
            var events=EventSystem.current;
            if(!events)return true;
            pointer??=new PointerEventData(events);
            pointer.Reset();pointer.position=screen;
            events.RaycastAll(pointer,uiObjects);
            return uiObjects.Count==0;
        }

        V BuildAxis=>Axis(axisFilter);
        void CheckDrop(VehiclePart moving)
        {
            hintReason=null;
            bool docking=draggingPart.HasValue || buildTool==BuildTool.Select;
            // Keep the manual free tool for deliberate overlaps. In the normal
            // tool a miss is a valid separate assembly, unless it intersects.
            bool parking=docking && joinHost==0 && !freeMode;
            if(joinHost!=0 || parking && Drawing.parts.Count>0)
            {
                var parts=trial.Drawing.parts;
                var carried=parking && FromBench?dragTree:draggedIds;
                foreach(var added in parts)
                {
                    if(!carried.Contains(added.id) && Drawing.Find(added.id)!=null)continue;
                    if(added.Axis.y<.99999f)continue;
                    foreach(var q in parts)
                    {
                        if(parking && (carried.Contains(q.id) || Drawing.Find(q.id)==null))continue;
                        if(q==added || q.Axis.y<.99999f ||
                            Mathf.Min(added.Top.y,q.Top.y)-Mathf.Max(added.Bottom.y,q.Bottom.y)<.005f)continue;
                        var r=added.Spec.Radius+q.Spec.Radius-.005f;
                        var diff=added.position-q.position;
                        if(diff.x*diff.x+diff.z*diff.z<r*r)
                        {
                            hintReason=parking?MountAdvice(draggingPart??moving.kind):"Пересечение "+added.Spec.Code+" и "+q.Spec.Code;
                            return;
                        }
                    }
                }
            }
        }

        void PreviewDrop(Vector2 screen)
        {
            if(!dragged || !InRoom || Center.Workshop==null)return;
            if(previewValid && lastPreview==screen)return;
            var stage=Center.Workshop;
            if(!onHandle && !OverWorkbench(screen))
            {
                hoveringBin=CanDiscard && CatalogueHit;
                // Keep the last preview while adjusting a held part in the panel.
                // Only an actual click in the room can commit that placement.
                if(carrying && handTarget.HasValue)
                {
                    screen=handTarget.Value;
                    if(previewValid && lastPreview==screen)return;
                }
                else
                {
                    previewValid=true;lastPreview=screen;
                    trial=null;joinHost=0;hintReason=null;HintInvalid=false;
                    stage.Show(Drawing,Workbench.Selected,hoveringBin?dragTree:null);return;
                }
            }
            else if(carrying)handTarget=screen;
            hoveringBin=false;
            previewValid=true;lastPreview=screen;
            var moving=draggingPart.HasValue?null:Drawing.Find(sourceId);
            if(moving==null && !draggingPart.HasValue)return;
            trial=new VehicleWorkshop(Drawing,sourceId);
            if((draggingPart.HasValue || buildTool==BuildTool.Select) && !freeMode)
                FindMount(screen,moving);
            else joinHost=0;
            var point=LocalPoint(screen,moving?.position??Drawing.Bounds().center);
            bool fine=Keyboard.current!=null && Keyboard.current.shiftKey.isPressed;
            float grid=fine?0:bayStep;
            bool connected=true;
            if(draggingPart.HasValue)
            {
                trial.Selected=joinHost;
                if(inBundle!=null)trial.PlaceBranch(inBundle,joinHost==0?Mount.Free:joinFace,copies,joinAzimuth,
                    VehicleWorkshop.Grid(point,grid),joinHeight);
                else trial.Add(draggingPart.Value,joinHost==0?Mount.Free:joinFace,copies,joinAzimuth,
                    VehicleWorkshop.Grid(point,grid),joinHeight);
            }
            else
            {
                if(buildTool==BuildTool.Rotate)
                {
                    float step=fine?1:bayAngle;
                    float turn=Rotation(screen,step);
                    RotateBranch(trial,Quaternion.AngleAxis(turn,BuildAxis));
                }
                else if(joinHost!=0)
                {
                    connected=trial.Reconnect(joinHost,joinFace,joinAzimuth,joinHeight);
                }
                else if(buildTool==BuildTool.Translate)
                {
                    float amount=Translation(screen,grid);
                    TranslateBranch(trial,BuildAxis*amount);
                }
                else
                {
                    trial.Park(VehicleWorkshop.Grid(point-localStart,grid));
                }
            }
            if(handRotation!=Quaternion.identity)trial.TurnBank(handRotation);
            if(!connected)hintReason="Для группы нужны парные узлы. Отвяжи деталь";
            else CheckDrop(moving);
            HintInvalid=hintReason!=null;
            stage.Show(trial.Drawing,trial.Selected);
            stage.Preview(joinHost==0 && FromBench?dragTree:draggedIds,Drawing,joinHost,HintInvalid);
        }

        static void RotateBranch(VehicleWorkshop w,Quaternion delta)
        {
            if(w.TurnAroundTank(delta))return;
            var r=w.Active.rotation;
            w.TurnBank(Quaternion.Inverse(r)*delta*r);
        }

        void TranslateBranch(VehicleWorkshop w,V delta)
        {
            if(w.Partners>1)w.OffsetBank(Quaternion.Inverse(w.Active.rotation)*delta);
            else w.Move(delta,Quaternion.identity);
        }

        void EndDrop(Vector2 screen)
        {
            if(!dragged || !InRoom || Center.Workshop==null){CancelDrag();return;}
            if(OverCatalogue(screen)){DiscardBranch();return;}
            previewValid=false;
            PreviewDrop(screen);
            if(!CanPlace)
            {
                if(carrying)return;
                if(draggingPart.HasValue && trial!=null)
                {
                    carrying=true;
                    return;
                }
                CancelDrag();
                return;
            }
            Workbench.Replace(trial.Drawing,trial.Selected);
            bool attached=joinHost!=0;
            var part=Workbench.Active;
            if(attached && joinFace==Mount.Top && (part.kind==ModuleKind.Chute || part.kind==ModuleKind.Nose ||
                part.kind==ModuleKind.Sampler && Drawing.parts.Exists(p=>p.kind==ModuleKind.Chute)))
                Workbench.Selected=joinHost;
            CancelDrag();
            if(attached)AfterMount(joinFace);
            else RefreshDrawing();
        }

        void ChangeCopies(int value)
        {
            copies=value;
            if(value>1)previousCopies=value;
            previewValid=false;
        }

        void FocusSelection(int id)
        {
            var p=Drawing.Find(id);
            if(p!=null)bayTarget=p.position+Center.Workshop.Root.localPosition;
            else bayTarget=BayCentre();
            LimitBay();
        }

        void BayCamera(Mouse m,Vector2 screen,bool canvas)
        {
            var delta=m.delta.ReadValue();
            bool right=m.rightButton.wasPressedThisFrame;
            bool middle=m.middleButton.wasPressedThisFrame;
            if(right){orbitHeld=canvas;wasOrbit=false;orbitStart=screen;}
            if(middle){panHeld=canvas;wasPan=false;panStart=screen;}
            if(canvas)ZoomBay(WheelSteps(m),screen);
            if(orbitHeld)
            {
                wasOrbit|=(screen-orbitStart).sqrMagnitude>16;
                if(m.rightButton.isPressed && !right && wasOrbit)OrbitBay(delta);
                if(!m.rightButton.isPressed)
                {
                    if(!wasOrbit && InHand)CancelDrag();
                    else if(!wasOrbit && canvas && !FairingDeskOpen)
                    {
                        var id=PickAt(screen);
                        if(id!=0 && !(groupPanel is {Flight:false} && groupPanel.Pick(id))){PickModule(id);TogglePartCommands(true,true);}
                    }
                    orbitHeld=false;
                }
            }
            if(panHeld)
            {
                wasPan|=(screen-panStart).sqrMagnitude>16;
                if(m.middleButton.isPressed && !middle && wasPan)
                    PanBay(-delta.x/Screen.height,-delta.y/Screen.height);
                if(!m.middleButton.isPressed)
                {
                    if(!wasPan && canvas && !FairingDeskOpen)FocusSelection(PickAt(screen));
                    panHeld=false;
                }
            }
        }

        void SetBuildTool(BuildTool mode)
        {
            CancelDrag();HidePartCommands();buildTool=mode;uiDirty=true;
        }

        void BayInput(Keyboard k)
        {
            if(FairingDeskOpen){FairingInput(k);return;}
            if(inspection!=null){InspectInput(k);return;}
            if(BayTyping())
            {
                var mouse=Mouse.current;
                if(mouse!=null)
                {
                    var point=mouse.position.ReadValue();
                    BayCamera(mouse,point,OverWorkbench(point));
                }
                return;
            }
            if(draggingEvent)
            {
                if(k?.escapeKey.wasPressedThisFrame==true)cancelEventDrag?.Invoke();
                return;
            }
            if(k==null)
            {
                if(!onHandle && !showFiles && !showTree)BayPointer(null);
                return;
            }
            if(k.escapeKey.wasPressedThisFrame)
            {
                if(dragged || dragId!=0)CancelDrag();
                else if(snapMenu){snapMenu=false;uiDirty=true;}
                else if(showFiles || showTree){showTree=showFiles=false;uiDirty=true;}
                else if(buildTool!=BuildTool.Select)SetBuildTool(BuildTool.Select);
                else PortBack();
                return;
            }
            if(onHandle || showFiles || showTree)return;
            if(k.tabKey.wasPressedThisFrame && !dragged){BayNavigation();return;}
            if(k.tKey.wasPressedThisFrame && !dragged){OpenStageDesk(false);return;}
            if(k.mKey.wasPressedThisFrame){CancelDrag();PortMap();return;}
            if(k.hKey.wasPressedThisFrame && !dragged){hide=!hide;uiDirty=true;}
            if(k.fKey.wasPressedThisFrame){FrameVehicle(k.shiftKey.isPressed);refreshMount=true;}
            if(k.ctrlKey.isPressed)
            {
                if(k.sKey.wasPressedThisFrame){CancelDrag();StoreDrawing();}
                if(k.zKey.wasPressedThisFrame)EditBranch(()=>Workbench.History(k.shiftKey.isPressed));
                if(k.yKey.wasPressedThisFrame)EditBranch(()=>Workbench.History(true));
                if(k.dKey.wasPressedThisFrame && Picked!=null)TakeBundle(Workbench.CaptureBranch());
                if(k.cKey.wasPressedThisFrame && Picked!=null){clipboard=Workbench.CaptureBranch();notice="Скопировано   ·   Ctrl + V    Вставить";}
                if(k.vKey.wasPressedThisFrame && clipboard!=null)TakeBundle(clipboard);
            }
            else
            {
                if(k.xKey.wasPressedThisFrame)ChangeCopies(NextValue(symmetries,copies,k.shiftKey.isPressed?-1:1));
                if(k.rKey.wasPressedThisFrame)ChangeCopies(copies<0?previousCopies:-1);
                if(k.cKey.wasPressedThisFrame){angleLock=!angleLock;previewValid=false;}
                if(k.vKey.wasPressedThisFrame){nextMount=freeMode?Mount.Bottom:Mount.Free;previewValid=false;}
                if(k.digit1Key.wasPressedThisFrame)SetBuildTool(BuildTool.Select);
                if(k.digit2Key.wasPressedThisFrame)SetBuildTool(BuildTool.Translate);
                if(k.digit3Key.wasPressedThisFrame)SetBuildTool(BuildTool.Rotate);
                if(k.digit4Key.wasPressedThisFrame)EditBranch(Workbench.Root);
            }
            if(k.deleteKey.wasPressedThisFrame)
            {
                if(InHand)CancelDrag();
                else EditBranch(()=>Workbench.Delete(!k.shiftKey.isPressed));
            }
            BayPointer(k);
        }

        void BayPointer(Keyboard k)
        {
            var m=Mouse.current;
            if(m==null)return;
            var screen=m.position.ReadValue();
            bool canvas=OverWorkbench(screen);
            BayCamera(m,screen,canvas);
            if(k!=null && dragged && buildTool==BuildTool.Select && !k.ctrlKey.isPressed)
            {
                float angle=k.shiftKey.isPressed?5:90;
                if(k.spaceKey.wasPressedThisFrame){handRotation=Quaternion.identity;previewValid=false;}
                void Turn(bool forward,bool back,V axis)
                {
                    if(!forward && !back)return;
                    TurnInHand(axis,forward?angle:-angle);
                }
                Turn(k.eKey.wasPressedThisFrame,k.qKey.wasPressedThisFrame,V.up);
                Turn(k.wKey.wasPressedThisFrame,k.sKey.wasPressedThisFrame,V.right);
                Turn(k.dKey.wasPressedThisFrame,k.aKey.wasPressedThisFrame,V.forward);
                if(k.shiftKey.wasPressedThisFrame || k.shiftKey.wasReleasedThisFrame)previewValid=false;
            }
            if(carrying)
            {
                if(canvas && !orbitHeld && !panHeld && m.leftButton.wasPressedThisFrame && Time.frameCount!=pickupFrame)
                    EndDrop(screen);
                else PreviewDrop(screen);
                return;
            }
            if(draggingPart.HasValue)
            {
                if(!previewValid)PreviewDrop(screen);
                return;
            }
            if(dragId!=0)
            {
                if(m.leftButton.isPressed)
                {
                    if(!dragged && Vector2.Distance(startPointer,screen)>Mathf.Max(6,Screen.height*.007f))
                    {
                        dragged=true;
                        foreach(var p in Drawing.Branch(dragId))dragTree.Add(p.id);
                    }
                    if(dragged)PreviewDrop(screen);
                }
                else if(dragged && m.leftButton.wasReleasedThisFrame)EndDrop(screen);
                else CancelDrag();
                return;
            }
            if(!canvas || orbitHeld || panHeld)return;
            if(!m.leftButton.wasPressedThisFrame)
            {
                if(!hide && !m.leftButton.isPressed && !m.rightButton.isPressed && !m.middleButton.isPressed &&
                   !draggingEvent && rehearsal<0 && !stageDesk)PointIntoBay(screen);
                return;
            }
            int id=PickAt(screen);
            if(id==0)return;
            if(groupPanel is {Flight:false} && groupPanel.Pick(id))return;
            bool same=id==Workbench.Selected;
            PickModule(id);
            if(same && m.clickCount.ReadValue()>1 && k?.altKey.isPressed!=true){FrameVehicle(true);return;}
            startPointer=screen;
            sourceId=dragId=id;
            localStart=LocalPoint(screen,Picked.position);
            if(buildTool!=BuildTool.Select)StartAdjustment(screen);
            if(k?.altKey.isPressed==true)
            {
                TakeBundle(Workbench.CaptureBranch());
            }
            else ExcludeFamily(Picked);
        }
    }
}

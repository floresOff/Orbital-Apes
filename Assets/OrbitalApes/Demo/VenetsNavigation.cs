using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public enum Place { Exterior, Assembly, Control, Research, Hangar, Preparation, Flight, Chart }
        const float OverviewBearing=2.1f,OverviewPitch=16.9f,OverviewDistance=439;
        static readonly V OverviewAim=new(14,3,7);

        [Serializable] public sealed class CenterState
        {
            public int version=1,selected=-1,available=63;
            public Place mode,back;
            public V inside;
            public float heading=OverviewBearing,elevation=OverviewPitch,distance=OverviewDistance;
            public V target=OverviewAim;
            public bool tags=true,capsule;
            public string time,mission,drawing,craftName;
        }
        const string CenterKey="OA.Venets.Session.1";
        public CenterState PortState {get;private set;}=new();
        public Venets Center {get;private set;}
        public bool AtCenter=>Center!=null && PortState.mode!=Place.Chart && PortState.mode!=Place.Flight;
        public double CenterBuildMs {get;private set;}
        public double InteriorBuildMs {get;private set;}
        public bool InRoom=>AtCenter && Center.RoomId>=0;
        V eyeAim;
        float bearing,pitchCenter,rangeCenter,insideYaw,insidePitch,insideRange;
        float transition;
        string saveMessage;
        float saveUntil;
        bool opening,buildingList;
        public bool Transitioning=>transition>0;
        public bool HasCenterSave=>Career==null?PlayerPrefs.HasKey(CenterKey):!string.IsNullOrEmpty(Career.Centre);
        static SolarSite PortSite=>new(Venets.Up,PlanetAtlas.ReferenceRadius+VenetsRelief.Datum);

        void CreatePort()
        {
            if(Center!=null) return;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            elyria.EnableVenets();
            Center=new Venets(layer,elyria.Atlas,lens);
            if(Career!=null)Center.Install(Career.Facilities);
            CenterBuildMs=timer.Elapsed.TotalMilliseconds;
        }
        void ReleasePort()
        {
            ReleaseBayPapers();
            Center?.Dispose();Center=null;
            Workbench=null;BuildPlan=null;currentDraft=new DraftHeader();
            transition=0;opening=false;ClosePortTools();
            PortState=new CenterState();
        }
        public void OpenCenter()
        {
            if(LabOpen && !LaunchLab) return;
            bool first=Center==null;
            if(overlay) PlayWorld();
            CreatePort();
            // Establish the initial local morning once. Round trips never seek a new date.
            if(first && !LabOpen)
            {
                Clock.Seek(SimulationInstant.FromSeconds(calendar.Day(PortSite,Snapshot.Instant).Noon.Total-4560));
                Clock.SetRate(1);
            }
            if(LabOpen){Clock.SetRate(0);Clock.Seek(Snapshot.Instant);}
            StopRoute();ClosePopups();Focus("elyria");
            PortState.mode=Place.Exterior;
            hide=false;Center.Exit();
            Center.Root.gameObject.SetActive(true);
            SnapPort();
            uiDirty=true;
        }
        public void SaveCenter()
        {
            if(Center==null || LabOpen && !LaunchLab) return;
            if(Career!=null){CheckpointProgram();return;}
            PlayerPrefs.SetString(CenterKey,CaptureCentre(out _));PlayerPrefs.Save();
            saveMessage="Сеанс сохранён";saveUntil=Time.unscaledTime+2;
        }
        public bool LoadCenter()=>HasCenterSave && RestoreCentre(CentreRecord);

        bool RestoreCentre(string saved)
        {
            if(LabOpen) return false;
            CenterState data;
            VehicleDrawing restored=null;
            try
            {
                data=JsonUtility.FromJson<CenterState>(saved);
                if(data==null || data.version!=1 || (uint)data.mode>7 || (uint)data.back>5 ||
                    data.selected< -1 || data.selected>=Venets.Sites.Length ||
                    data.mode==Place.Flight && string.IsNullOrEmpty(data.mission) ||
                    !(data.distance>=65 && data.distance<=950) || !float.IsFinite(data.target.sqrMagnitude+data.heading+data.elevation))
                    return false;
                if(string.IsNullOrEmpty(data.time) || !float.IsFinite(data.inside.sqrMagnitude) ||
                    data.available!=63 || data.elevation<9 || data.elevation>90 ||
                    math.abs(data.target.x)>410 || data.target.y< -25 || data.target.y>66 || math.abs(data.target.z)>470) return false;
                if(!string.IsNullOrEmpty(data.drawing))restored=VehicleDrawing.Decode(data.drawing);
                if(!string.IsNullOrEmpty(data.mission)) elyria.EnableVenets();
                if(!string.IsNullOrEmpty(data.mission) && !RestoreFlight(data.mission)) return false;
                if(!LaunchLab) Clock.Restore(data.time,Catalogue.Revision);
            }
            catch(Exception e) when(e is ArgumentException || e is FormatException || e is OverflowException){return false;}
            if(overlay){savedRate=0;PlayWorld();}
            CreatePort();PortState=data;PortState.mission=null;
            Workbench=restored==null?null:new VehicleWorkshop(restored,restored.parts.Find(p=>p.parent==0)?.id??0);
            StartDraft();
            draftName=data.craftName??"Вектор-01";
            Clock.SetRate(0);
            StopRoute();ClosePopups();SnapPort();
            if(PortState.mode==Place.Flight) WatchProbe();
            else if(PortState.mode==Place.Chart) Approach(earth,true,false);
            else {Focus("elyria");LoadRoom(PortState.mode,true);}
            uiDirty=true;
            return true;
        }

        void SnapPort()
        {
            eyeAim=PortState.target;bearing=PortState.heading;rangeCenter=PortState.distance;
            pitchCenter=PortState.elevation;transition=0;opening=false;ClosePortTools();
        }
        public void SelectFacility(int id)
        {
            if(!AtCenter || (uint)id>=Venets.Sites.Length) return;
            if(InRoom) Center.Exit();
            transition=0;ClosePortTools();
            PortState.mode=Place.Exterior;
            PortState.selected=id;
            var site=Venets.Sites[id];
            PortState.target=site.At+V.up*(site.Span.y*(id==3?.34f:.42f));
            PortState.heading=id switch{4=>-43,2=>-3,1=>4,3=>-3,_=>-9};
            PortState.elevation=id switch{4=>29,3=>10,_=>21};
            PortState.distance=id switch{4=>83,3=>80,_=>Mathf.Max(94,site.Span.magnitude*1.14f)};
            uiDirty=true;
        }
        public void Overview()
        {
            Center.Exit();
            PortState.selected=-1;PortState.mode=Place.Exterior;PortState.target=OverviewAim;
            PortState.distance=OverviewDistance;PortState.heading=OverviewBearing;PortState.elevation=OverviewPitch;
            transition=0;ClosePortTools();Center.Hover=-1;uiDirty=true;
        }
        public void EnterFacility()
        {
            if(!AtCenter || InRoom || !CanEnterPort(PortState.selected) || transition>0) return;
            ClosePortTools();opening=true;transition=.52f;
            if(!ui.Motion) CompleteTransition();
        }
        public void CompleteTransition()
        {
            if(transition<=0) return;
            transition=0;
            var next=opening?(Place)Math.Min(5,PortState.selected+1):Place.Exterior;
            LoadRoom(next);
        }
        void RememberRoom()
        {
            if(InRoom) PortState.inside=new V(insideYaw,insidePitch,insideRange);
        }
        void LoadRoom(Place next,bool resume=false)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            PortState.mode=next;
            Center.Enter((int)next-1,next==Place.Hangar && PortState.capsule);
            insideYaw=0;insidePitch=next==Place.Assembly?1:next==Place.Hangar?4:next==Place.Research?17:9;
            insideRange=next==Place.Assembly || next==Place.Hangar?20.5f:10.4f;
            if(resume && PortState.inside.z>0)
            {
                insideYaw=PortState.inside.x;
                insidePitch=next==Place.Assembly?Mathf.Clamp(PortState.inside.y,-88,88):Mathf.Clamp(PortState.inside.y,-2,32);
                insideRange=next==Place.Assembly?Mathf.Clamp(PortState.inside.z,1.2f,108):Mathf.Clamp(PortState.inside.z,4,21);
            }
            if(next==Place.Assembly)
            {
                if(!resume){insidePitch=6;insideYaw=-8;}
                EnterWorkshop(resume && PortState.inside.z>0);
            }
            Center.Hover=-1;uiDirty=true;
            InteriorBuildMs=timer.Elapsed.TotalMilliseconds;
        }
        public void PortBack()
        {
            if(transition>0){CompleteTransition();return;}
            if(buildingList || portCameraOpen){ClosePortTools();uiDirty=true;return;}
            if(InRoom){opening=false;transition=.23f;if(!ui.Motion) CompleteTransition();}
            else if(PortState.selected>=0) Overview();
            else MainMenu();
        }
        public void PortMap()
        {
            if(transition>0) CompleteTransition();
            RememberRoom();
            PortState.back=PortState.mode;PortState.mode=Place.Chart;
            Center.Exit();Center.Root.gameObject.SetActive(false);
            if(LaunchLab) CentreTrial(); else Approach(earth,true,false);
            uiDirty=true;
        }
        public void ReturnToPort()
        {
            if(Center==null) return;
            var back=PortState.mode==Place.Chart?PortState.back:Place.Exterior;
            OpenCenter();
            LoadRoom(back,true);
        }
        public void PortLaunch()
        {
            if(Center==null || !LaunchLab && PortState.selected!=5 && PortState.selected!=4) return;
            // The unbilled reference rocket is a sandbox exhibit only.
            if(Career!=null && !LaunchLab){VisitBuilding(0);return;}
            Center.Exit();
            PortState.mode=Place.Flight;uiDirty=true;transition=0;
            if(LaunchLab){WatchProbe();return;}
            Clock.SetRate(0);Clock.Seek(Snapshot.Instant);
            Ground=new TerrainColliders(elyria.Atlas);
            StartRocket(ProbeFlight.OnPad(Snapshot,earth,Ground,Center.Pad));
        }
        public void PortOrbit(float turn,float elevation,float range,V target)
        {
            PortState.heading=turn;PortState.elevation=Mathf.Clamp(elevation,9,89.9f);
            PortState.distance=Mathf.Clamp(range,65,950);
            PortState.target=new V(Mathf.Clamp(target.x,-410,410),Mathf.Clamp(target.y,-25,66),Mathf.Clamp(target.z,-320,470));
        }
        enum DistrictGesture { None, Pick, Turn, Pan }
        DistrictGesture districtGesture;
        Vector2 districtStart;
        int portPress=-1;
        bool portCameraOpen;

        void ClosePortTools()
        {
            buildingList=portCameraOpen=false;
            EndPortGesture();
        }

        void EndPortGesture()
        {
            districtGesture=DistrictGesture.None;
            portPress=-1;
        }

        bool CanEnterPort(int id)=>(uint)id<6 && (PortState.available&(1<<id))!=0;

        void VisitBuilding(int id)
        {
            if(transition>0 || !AtCenter || InRoom)return;
            SelectFacility(id);
            if(CanEnterPort(id))EnterFacility();
        }

        // A second click on a selected building opens its doors. No timing
        // window, the same gesture works with either camera motion setting.
        void PickBuilding(int id)
        {
            if(!InRoom && CanEnterPort(id) && PortState.selected==id)VisitBuilding(id);
            else SelectFacility(id);
        }

        void PortInput(Keyboard k)
        {
            if(InRoom && Center.RoomId==0 && transition<=0){BayInput(k);return;}
            if(k!=null)
            {
                if(k.escapeKey.wasPressedThisFrame){PortBack();return;}
                if(k.spaceKey.wasPressedThisFrame && transition>0){CompleteTransition();return;}
                if(!InRoom && transition<=0 && k.tabKey.wasPressedThisFrame){ToggleBuildings();return;}
                if(k.mKey.wasPressedThisFrame){PortMap();return;}
                if(k.hKey.wasPressedThisFrame){PortState.tags=!PortState.tags;uiDirty=true;}
                if(k.fKey.wasPressedThisFrame && !InRoom){Overview();return;}
            }

            var mouse=Mouse.current;
            if(mouse==null || transition>0)
            {
                EndPortGesture();Center.Hover=-1;return;
            }
            var point=mouse.position.ReadValue();
            bool left=mouse.leftButton.wasPressedThisFrame;
            bool right=mouse.rightButton.wasPressedThisFrame;
            bool middle=mouse.middleButton.wasPressedThisFrame;
            bool release=mouse.leftButton.wasReleasedThisFrame;
            double steps=WheelSteps(mouse);
            bool start=left || right || middle;
            bool blocked=!hide && (start || release || steps!=0 ? HitsControls(point):
                EventSystem.current && EventSystem.current.IsPointerOverGameObject());
            Center.Hover=InRoom || blocked ? -1 : Center.Pick(lens.ScreenPointToRay(point));
            if(start)
            {
                EndPortGesture();
                if(!blocked)
                {
                    if(buildingList || portCameraOpen){ClosePortTools();uiDirty=true;}
                    districtStart=point;
                    if(middle && !InRoom)districtGesture=DistrictGesture.Pan;
                    else if(right)districtGesture=DistrictGesture.Turn;
                    else if(left)
                    {
                        districtGesture=DistrictGesture.Pick;
                        portPress=Center.Hover;
                    }
                }
            }

            var drag=mouse.delta.ReadValue();
            bool moved=(point-districtStart).sqrMagnitude>=36;
            if(districtGesture==DistrictGesture.Pick && (moved || steps!=0))
                portPress=-1;
            if(release && districtGesture==DistrictGesture.Pick)
            {
                int id=portPress;
                EndPortGesture();
                if(id>=0 && !blocked){PickBuilding(id);return;}
            }
            bool pan=districtGesture==DistrictGesture.Pan && mouse.middleButton.isPressed;
            bool turn=districtGesture==DistrictGesture.Turn && mouse.rightButton.isPressed ||
                districtGesture==DistrictGesture.Pick && mouse.leftButton.isPressed && (moved || portPress<0);
            if(!turn && !pan && !(districtGesture==DistrictGesture.Pick && mouse.leftButton.isPressed))
                EndPortGesture();
            if(pan || turn)Center.Hover=-1;
            if(start)drag=Vector2.zero;
            if(blocked)steps=0;
            if((!pan && !turn || drag==Vector2.zero) && steps==0)return;
            float zoom=Mathf.Exp((float)(-steps*.18));
            float scale=1f/Mathf.Max(360,Screen.height);
            float yaw=turn?drag.x*scale*268:0,tilt=turn?-drag.y*scale*188:0;
            if(InRoom)
            {
                bool large=Center.RoomId is 0 or 3;
                insideYaw=Mathf.Repeat(insideYaw+yaw+180,360)-180;
                insidePitch=Mathf.Clamp(insidePitch+tilt,-2,32);
                insideRange=Mathf.Clamp(insideRange*zoom,large?4:6,large?21:10.6f);
                return;
            }
            V shift=pan?Quaternion.Euler(0,PortState.heading,0)*new V(-drag.x,0,-drag.y)*
                (scale*PortState.distance*.91f):default;
            PortOrbit(Mathf.Repeat(PortState.heading+yaw+180,360)-180,
                PortState.elevation+tilt,PortState.distance*zoom,PortState.target+shift);
        }
        #if DEVELOPMENT_BUILD && !UNITY_EDITOR
        internal V surveyEye,surveyAim;
        internal float surveyAngle;
#endif
        void PortPose()
        {
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(surveyAngle>0 && !InRoom)
            {
                SurveyPose(Center.Planet(surveyEye),math.mul(Venets.Basis,(double3)(float3)(surveyAim-surveyEye)),
                    Venets.Up,surveyAngle,2);
                return;
            }
#endif
            if(transition>0){transition-=Venets.Delta;if(transition<=0){transition=.001f;CompleteTransition();}}
            float blend=ui.Motion?1-Mathf.Exp(-7*Venets.Delta):1;
            eyeAim=V.Lerp(eyeAim,PortState.target,blend);
            bearing=Mathf.LerpAngle(bearing,PortState.heading,blend);
            pitchCenter=Mathf.Lerp(pitchCenter,PortState.elevation,blend);
            rangeCenter=Mathf.Lerp(rangeCenter,PortState.distance,blend);
            V aim,eye;
            if(InRoom){
                bool big=Center.RoomId is 0 or 3;
                bool c1=Center.RoomId==3 && PortState.capsule;
                var room=Venets.InteriorOrigin(Center.RoomId);
                aim=room+V.up*(big?(c1?1.8f:9.55f):3.1f);
                if(Center.RoomId==0)aim=room+bayTarget;
                float zoom=c1?insideRange*.25f:insideRange;
                eye=aim-Quaternion.Euler(insidePitch,insideYaw,0)*V.forward*zoom;
                eye.y=Mathf.Clamp(eye.y,room.y+(Center.RoomId==0?.64f:1.3f),room.y+141);
                if(Center.RoomId==0)Center.Workshop.ClearSight(eye.y-room.y,InHand || onHandle);
            }
            else{
                aim=eyeAim;
                eye=aim-Quaternion.Euler(pitchCenter,bearing,0)*V.forward*rangeCenter;
                eye.y=Mathf.Max(eye.y,Venets.ClearCamera(eye));
            }
            // Keep the eye inside the 120 m wall. Widen smoothly only on
            // the last part of the track so a 110 m stack clears both HUD bars.
            float bayFov=WorkshopFov(insideRange);
            float outsideFov=Mathf.Lerp(46,34,Mathf.InverseLerp(155,350,rangeCenter));
            outsideFov=Mathf.Lerp(outsideFov,48,Mathf.SmoothStep(0,1,Mathf.InverseLerp(58,84,pitchCenter)));
            SurveyPose(Center.Planet(eye),math.mul(Venets.Basis,(double3)(float3)(aim-eye)),
                Venets.Up,InRoom?(Center.RoomId==0?bayFov:62):outsideFov,InRoom?8:Mathf.Min(eye.y,70));
        }
        void DrawPort(bool activity)
        {
            DrawDistrict(activity);
            LivingTick();
        }
        void DrawDistrict(bool activity)
        {
            Shader.SetGlobalFloat("_PortActive",0);
            if(Center==null) return;
            var world=Snapshot[earth];
            var p=math.mul(world.Rotation.Axes,Center.Origin);
            var position=world.Position-Eye.Global+p;
            bool show=AtCenter || activity;
            var root=Center.Root;
            if(show!=root.gameObject.activeSelf) root.gameObject.SetActive(show);
            if(!show) return;
            var inv=Quaternion.Inverse(transform.rotation);
            root.localPosition=inv*Float(position);
            root.localRotation=inv*Orient(math.mul(world.Rotation.Axes,Venets.Basis));
            bool onPad=activity && !AtCenter && !WatchingSection && !ContactFlight.Wrecked &&
                !ContactFlight.Recovery.Detached && math.distancesq(ContactFlight.Local.Position,Center.Pad)<300*300;
            V foot=default,tip=default;
            if(onPad)
            {
                var flight=ContactFlight;
                var axis=math.mul(math.transpose(world.Rotation.Axes),flight.State.Attitude.c2);
                var nozzle=flight.Local.Position-axis*flight.Motor.Mass.Centre;
                var toPort=math.transpose(Venets.Basis);
                foot=Float(math.mul(toPort,nozzle-Center.Origin));
                tip=foot+Float(math.mul(toPort,axis)*(flight.Stack?.Height??16.8));
            }
            Center.ClearPadView(onPad,root.InverseTransformPoint(lens.transform.position),foot,tip);
            var sun=new StellarLight(Snapshot,world.Position+p);
            float wind=(float)math.saturate(math.length(PhysicalAir.Wind(Venets.Up,0,Snapshot.Instant))/12);
            Center.SyncForest(elyria.Scheduler);
            Center.Illuminate(Float(sun.Direction),Star.Irradiance(sun),(float)sun.AngularRadius,spaceQuality,AtCenter);
            Center.Present(Float(sun.Direction),(float)Snapshot.Instant.PhaseSeconds(86400),wind,
                AtCenter?PortState.selected:-1,opening && transition>0 && PortState.selected==0,activity);
        }
    }
}

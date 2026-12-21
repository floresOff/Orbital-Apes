using System.Collections.Generic;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One ray on click. Only unpack triangles for meshes whose local bounds
    // are hit. No colliders or per-frame CPU copies on every craft part.
    sealed class PartRay
    {
        readonly List<V> positions=new();
        readonly List<int> indices=new();
        readonly Ray ray;
        float nearest=float.PositiveInfinity;
        internal int Id {get;private set;}
        internal float Range=>nearest;
        internal PartRay(Ray ray)=>this.ray=ray;

        internal void Try(int id,Mesh mesh,Matrix4x4 local)
        {
            if(!mesh)return;
            V o=local.MultiplyPoint3x4(ray.origin),d=local.MultiplyVector(ray.direction);
            if(!mesh.bounds.IntersectRay(new Ray(o,d)))return;
            mesh.GetVertices(positions);
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                mesh.GetTriangles(indices,sub);
                for(int i=0;i<indices.Count;i+=3)
                {
                    var a=positions[indices[i]];
                    var ab=positions[indices[i+1]]-a;
                    var ac=positions[indices[i+2]]-a;
                    var h=V.Cross(d,ac);
                    float det=V.Dot(ab,h);
                    if(Mathf.Abs(det)<1e-10f)continue;
                    var delta=o-a;
                    float u=V.Dot(delta,h)/det;
                    if(u<0 || u>1)continue;
                    var q=V.Cross(delta,ab);
                    float v=V.Dot(d,q)/det;
                    if(v<0 || u+v>1)continue;
                    float t=V.Dot(ac,q)/det;
                    if(t<0 || t>=nearest)continue;
                    nearest=t;
                    Id=id;
                }
            }
        }
    }

    public sealed partial class AurelisView
    {
        bool modulePress,partOrbit;
        Vector2 moduleStart;
        VehiclePart inspectedPart=>selectedModule?.Part;
        Transform PartRoot=>ContactFlight.Recovery.Detached?rig[0]:satellite;
        public int InspectedId=>inspectedPart?.id??0;
        public bool InspectClose=>inspectClose;
        public bool InspectorPinned=>selectedModule?.Window.Pinned==true;
        bool CanInspect=>!Outside && LaunchLab && CloseProbe && !WatchingSection && !ContactFlight.Wrecked && !baseline && !IsMap && !overlay && !hide && !scienceOpen &&
            !stageDesk && !legacyFlight && !ProbeFilm && !planningScience && flightKit!=null &&
            ContactFlight?.Stack!=null && PartRoot && PartRoot.gameObject.activeInHierarchy;
        V PartOrigin=>ContactFlight.Stack.AxisOrigin+(ContactFlight.Recovery.Detached?
            V.up*(float)ContactFlight.Stack.PodCentre:V.zero);

        VehiclePart Attached(int id)
        {
            if(id<=0 || !LaunchLab || ContactFlight?.Stack==null)return null;
            var stage=ContactFlight.Stack;
            for(int i=0;i<stage.Parts.Count;i++)
            {
                var p=stage.Parts[i];
                if(p.id==id && (!ContactFlight.Recovery.Detached || stage.IsReturned(p)))return p;
            }
            return null;
        }

        public int PartUnderPointer(Vector2 screen)
        {
            if(!CanInspect || !lens.pixelRect.Contains(screen))return 0;
            var hit=new PartRay(lens.ScreenPointToRay(screen));
            var stage=ContactFlight.Stack;
            var root=PartRoot.worldToLocalMatrix;
            var origin=PartOrigin;
            foreach(var p in stage.Installed)
            {
                if(ContactFlight.Recovery.Detached && !stage.IsReturned(p))continue;
                var m=Matrix4x4.TRS(p.position-origin,p.rotation,V.one);
                var mesh=activeCabin==p?ZaryaHardware.Source("C1"):
                    p.kind==K.LandingLeg && stage.Landing.Index(p.id)>=0?ZaryaHardware.Source("G2"):
                    p.Spec.Lamp && Payload?.Lamp(p.id) is { } lamp?
                    flightKit.AimLamp(p.kind,lamp.Pitch):flightKit.InFlight(p,stage.Installed);
                hit.Try(p.Leaf==null?p.id:p.parent,mesh,m.inverse*root);
            }
            PickCabin(hit);
            foreach(var sail in sails)sail.Pick(hit);
            foreach(var bay in bayModels)
                if(bay.Root.gameObject.activeInHierarchy)
                    foreach(var piece in bay.Pieces)
                        hit.Try(bay.Part,piece.GetComponent<MeshFilter>().sharedMesh,piece.worldToLocalMatrix);
            if(hit.Id==0)
            {
                // A telescope truss is mostly clear air. In an empty gap only,
                // accept the interior between the struts as its handle.
                var ray=lens.ScreenPointToRay(screen);
                foreach(var bay in bayModels)
                {
                    if(!bay.Root.gameObject.activeInHierarchy)continue;
                    var m=bay.Tube.worldToLocalMatrix;
                    var o=m.MultiplyPoint3x4(ray.origin);
                    var d=m.MultiplyVector(ray.direction).normalized;
                    for(int i=-1;i<3;i++)
                    {
                        var v=V.up*(i*.18f)-o;
                        if((v-d*Mathf.Max(0,V.Dot(v,d))).sqrMagnitude<.28f*.28f)return bay.Part;
                    }
                }
            }
            return hit.Id;
        }

        public bool InspectModule(Vector2 screen)
        {
            if(!CanInspect)return false;
            return SelectModule(Attached(PartUnderPointer(screen)),screen);
        }

        readonly List<RaycastResult> pointerHits=new();
        PointerEventData pointerQuery;
        EventSystem pointerEvents;
        bool HitsControls(Vector2 pos)
        {
            var events=EventSystem.current;
            if(!events)return false;
            if(events!=pointerEvents)
            {
                pointerQuery=new PointerEventData(events);
                pointerEvents=events;
            }
            pointerQuery.Reset();
            pointerQuery.position=pos;
            events.RaycastAll(pointerQuery,pointerHits);
            return pointerHits.Count!=0;
        }

        bool OnCard(Vector2 pos)
        {
            foreach(var c in partCards)if(c.Window.Contains(pos))return true;
            return false;
        }
        // Keep the existing RMB drag. Track the maximum excursion so
        // returning to the origin at the end of an orbit cannot issue a click.
        bool PartInput(Keyboard keys,Mouse mouse)
        {
            if(!CanInspect)
            {
                partOrbit=modulePress=false;
                return false;
            }
            if(mouse==null)return false;
            var screen=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame && partCards.Count!=0 &&
                !OnCard(screen) && !HitsControls(screen))CloseTemporaryPart();
            if(mouse.rightButton.wasPressedThisFrame)
            {
                modulePress=!OnCard(screen) && !HitsControls(screen);
                moduleStart=screen;
                partOrbit=false;
            }
            if(modulePress)
            {
                if((screen-moduleStart).sqrMagnitude>36)partOrbit=true;
                if(mouse.rightButton.wasReleasedThisFrame || !mouse.rightButton.isPressed)
                {
                    if(!partOrbit && mouse.rightButton.wasReleasedThisFrame && !HitsControls(screen))
                    {
                        if(groupPanel is {Flight:true,Choosing:true})groupPanel.Pick(PartUnderPointer(screen));
                        else InspectModule(screen);
                    }
                    modulePress=partOrbit=false;
                }
            }
            return false;
        }

        float nearAzimuth,nearAltitude,nearDolly;
        void InspectDistance(PartCard target=null)
        {
            if(closeModule!=null)closeModule.Dirty=true;
            closeModule=closeModule==target?null:target;
            if(closeModule==null)return;
            closeModule.Dirty=true;
            var p=target.Part;
            var skin=ContactFlight.Vehicle?.Stages[0].Shroud(p.id);
            // Look along a split seam so both panels clear the payload.
            nearAzimuth=skin==null?.63f:(float)math.radians(skin.Deck.seam+180.0/skin.Count-10);
            nearAltitude=skin==null?.21f:.14f;
            if(p.kind==K.SolarWing){nearAzimuth=-1.24f;nearAltitude=.23f;}
            if(p.kind==K.Cabin){nearAzimuth=-.39f;nearAltitude=.115f;}
            if(p.kind==K.LandingLeg){nearAzimuth=.88f;nearAltitude=.11f;}
            nearDolly=1;
        }

        // One deliberate reframe. Keep the vehicle vertical and release the
        // camera immediately, even when tracking crosses +/-pi during warp.
        void ShowCells()
        {
            if(!inspectClose || Payload?.Bus.Wing(closeModule.Part.id) is not { } drive)return;
            double normal=.36;
            double r=math.sqrt(1-normal*normal);
            nearAzimuth=(float)math.atan2(-math.cos(drive.Roll)*r,normal);
            nearAltitude=(float)math.asin(-math.sin(drive.Roll)*r);
            nearDolly=1;
        }

        // Wheel events from the Input System are normally in notches, even
        // on Windows. Some player configurations explicitly request Win32 deltas.
        static double WheelSteps(Mouse mouse)
        {
            double value=mouse.scroll.y.ReadValue();
            if(value==0)return 0;
            bool native=InputSystem.settings.scrollDeltaBehavior==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
            return OrbitalMap.Notches(value,native,false,false);
        }

        bool dragShipLeft,dragShipRight,dragFraming;
        Vector2 shipPan;
        void FrameFlight()
        {
            if(inspectClose)InspectDistance();
            shot=FlightShot.Follow;
            shotRange=1;aim=raise=0;
            shipPan=default;
            dragShipLeft=dragShipRight=dragFraming=false;
            Dolly=1;ArcTilt=.89f;CameraPitch=.13f;
        }

        void ZoomFlight(double steps)
        {
            float factor=(float)math.exp(-steps*.17);
            if(inspectClose && CanInspect)nearDolly=math.clamp(nearDolly*factor,.48f,32);
            else if(WatchingSection)sectionZoom=math.clamp(sectionZoom*factor,.35,5000);
            else Dolly=math.clamp(Dolly*factor,LaunchLab?.18f:.82f,GroundTrial?180000f:100f);
        }

        void TurnFlight(float yaw,float pitch)
        {
            if(inspectClose && CanInspect)
            {
                nearAzimuth+=yaw;
                nearAltitude=math.clamp(nearAltitude+pitch,-1.47f,1.47f);
            }
            else if(WatchingSection)
            {
                sectionAzimuth+=yaw;
                sectionElevation=math.clamp(sectionElevation+pitch,-1.42,1.42);
            }
            else if(GroundTrial)
            {
                // All surface-based views store the slope in a vertical plane.
                // Integrating the angle keeps travel uniform near the poles.
                ArcTilt=Mathf.Repeat(ArcTilt+yaw+Mathf.PI,2*Mathf.PI)-Mathf.PI;
                CameraPitch=Mathf.Tan(Mathf.Clamp(Mathf.Atan(CameraPitch)+pitch,-1.48f,1.48f));
            }
            else
            {
                orbitAzimuth=Mathf.Repeat(orbitAzimuth+yaw+Mathf.PI,2*Mathf.PI)-Mathf.PI;
                orbitElevation=Mathf.Clamp(orbitElevation+pitch,-1.48f,1.48f);
            }
        }

        void ProbeCameraInput(Mouse mouse)
        {
            var pos=mouse.position.ReadValue();
            bool left=mouse.leftButton.wasPressedThisFrame;
            bool right=mouse.rightButton.wasPressedThisFrame;
            bool middle=mouse.middleButton.wasPressedThisFrame;
            double steps=WheelSteps(mouse);
            bool start=left || right || middle || steps!=0;
            bool clear=start && !OnCard(pos) && (hide || !HitsControls(pos));
            if(left)dragShipLeft=clear && LaunchLab;
            if(right)dragShipRight=clear;
            if(middle)dragFraming=clear && LaunchLab;
            dragShipLeft&=mouse.leftButton.isPressed;
            dragShipRight&=mouse.rightButton.isPressed;
            dragFraming&=mouse.middleButton.isPressed;
            if(clear && steps!=0){ZoomFlight(steps);cameraLearned=true;}
            // Capture a gesture where it starts. Crossing the HUD doesn't
            // steal it, dragging a throttle slider doesn't rotate the camera.
            var delta=mouse.delta.ReadValue();
            if(delta==Vector2.zero)return;
            float scale=1f/Mathf.Max(360,Screen.height);
            if(dragFraming || dragShipLeft || dragShipRight && partOrbit)cameraLearned=true;
            if(dragFraming && !middle && !WatchingSection && !inspectClose)
                shipPan=Vector2.ClampMagnitude(shipPan-delta*scale,.48f);
            else if(dragShipLeft && !left || dragShipRight && !right && (!CanInspect || modulePress && partOrbit))
                TurnFlight(delta.x*scale*4.8f,-delta.y*scale*4.2f);
        }

        void FrameAboveGround(double3 up,double3 side,ref double3 point,ref double3 offset)
        {
            double distance=math.length(offset);
            if(shipPan!=Vector2.zero)
            {
                var look=math.normalizesafe(-offset,-side);
                var right=math.normalizesafe(math.cross(up,look));
                var vertical=math.cross(look,right);
                point+=(right*shipPan.x+vertical*shipPan.y)*(2*distance*math.tan(math.radians(22)));
            }
            // Tilting below the pad used to push the eye straight towards the
            // hull. Move it along the viewing sphere up to the local horizon.
            double y=math.dot(offset,up);
            if(y>=0)return;
            double floor=1-Ground.SurfaceDistance(point);
            if(y>=floor || distance<1e-5)return;
            floor=math.clamp(floor,-.997*distance,.997*distance);
            double horizontal=math.sqrt(distance*distance-floor*floor);
            offset=math.normalizesafe(offset-up*y,side)*horizontal+up*floor;
            if(shot==FlightShot.Follow && shipPan==Vector2.zero)
                CameraPitch=math.max(CameraPitch,(float)(floor/horizontal));
        }

        // Target in the same rotating ground frame as RocketPose. Draw in
        // ship axes so spinning does not sweep a different copy under focus.
        bool PartPose(ProbeFlight s,ref double3 point,ref double3 offset,ref double range,out double3 top)
        {
            top=default;
            if(!inspectClose || !CanInspect || !closeModule.Valid(closeModule.Part))return false;
            var p=closeModule.Part;
            var origin=PartOrigin+(s.Recovery.Detached?V.zero:V.up*(float)s.Motor.Mass.Centre);
            var axes=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),s.State.Attitude);
            double3 Body(V v)=>math.mul(axes,new double3(v.x,-v.z,v.y));
            top=Body(p.Axis);
            var normal=Body(p.rotation*V.right);
            var side=Body(p.rotation*V.forward);
            var drive=p.kind==K.SolarWing?Payload?.Bus.Wing(p.id):null;
            var dir=normal*math.cos(nearAzimuth)-side*math.sin(nearAzimuth);
            point=s.Local.Position+Body(p.position-origin);
            if(p.kind==K.Reflector && Payload?.Bus.Bay(p.id) is { } b)point+=normal*(.42*b.Rail);
            range=nearDolly*math.max(2.4,math.max(p.Spec.Height,2*p.Spec.Radius)*2.1);
            if(p.kind==K.Cabin && ContactFlight.GearCount>0){point-=top*.61;range=nearDolly*8.15;}
            if(p.kind==K.LandingLeg){point+=normal*.32-top*.51;range=nearDolly*3.1;}
            if(drive!=null)
            {
                // Centre the actual projected span, including the first 32 mm pack.
                double growth=drive.Extension;
                point+=normal*(1.85*growth);
                range*=1+1.6*growth;
            }
            // Keep the entire open bay in shot when the two halves leave the base.
            if(FairingProfile.IsBase(p) && s.Vehicle.Stages[0].Shroud(p.id) is { } skin)
            {
                point+=top*((p.Spec.Height+skin.Height)*.5);
                range=nearDolly*math.max(5,math.max(skin.Height,2*skin.Radius)*2.1);
            }
            offset=(dir*math.cos(nearAltitude)+top*math.sin(nearAltitude))*range;
            return true;
        }
    }
}

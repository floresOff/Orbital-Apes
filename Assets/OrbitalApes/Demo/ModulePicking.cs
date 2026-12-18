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
        bool modulePress,partOrbit,partPinned,inspectClose;
        Vector2 moduleStart;
        VehiclePart inspectedPart;
        Transform PartRoot=>ContactFlight.Recovery.Detached?rig[0]:satellite;
        public int InspectedId=>inspectedPart?.id??0;
        public bool InspectClose=>inspectClose;
        public bool InspectorPinned=>partPinned;
        bool CanInspect=>LaunchLab && CloseProbe && !WatchingSection && !ContactFlight.Wrecked && !baseline && !IsMap && !overlay && !hide && !scienceOpen &&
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
                hit.Try(p.Leaf==null?p.id:p.parent,flightKit.InFlight(p,stage.Installed),m.inverse*root);
            }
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
            var item=Attached(PartUnderPointer(screen));
            if(item==null || item==inspectedPart)
            {
                if(!partPinned || item!=null)ClosePartCard();
                return false;
            }
            inspectedPart=item;
            partAnchor=screen;
            cardPlace=default;
            inspectClose=partPinned=false;
            cardDirty=true;
            cardNotice=null;
            return true;
        }

        readonly List<RaycastResult> pointerHits=new();
        bool HitsControls(Vector2 pos)
        {
            var events=EventSystem.current;
            if(!events)return false;
            events.RaycastAll(new PointerEventData(events){position=pos},pointerHits);
            return pointerHits.Count!=0;
        }

        bool OnCard(Vector2 pos)=>partCard && RectTransformUtility.RectangleContainsScreenPoint(partCard,pos);
        // Keep the existing RMB drag. Track the maximum excursion so
        // returning to the origin at the end of an orbit cannot issue a click.
        bool PartInput(Keyboard keys,Mouse mouse)
        {
            if(!CanInspect)
            {
                partOrbit=modulePress=false;
                return false;
            }
            if(inspectedPart!=null && keys.escapeKey.wasPressedThisFrame)
            {
                ClosePartCard();
                return true;
            }
            if(mouse==null)return false;
            var screen=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame && inspectedPart!=null && !partPinned &&
                !OnCard(screen) && !HitsControls(screen))ClosePartCard();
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
                    if(!partOrbit && mouse.rightButton.wasReleasedThisFrame && !HitsControls(screen))InspectModule(screen);
                    modulePress=partOrbit=false;
                }
            }
            return false;
        }

        float nearAzimuth,nearAltitude,nearDolly;
        void InspectDistance()
        {
            inspectClose=!inspectClose;
            if(!partPinned)cardPlace=inspectClose?new Vector2(W*.698f,H*.20f):default;
            var skin=inspectedPart==null?null:ContactFlight.Vehicle?.Stages[0].Shroud(inspectedPart.id);
            // Look along a split seam, so both departing panels clear the payload in the viewfinder.
            nearAzimuth=skin==null ? .63f : (float)math.radians(skin.Deck.seam+180.0/skin.Count-10);
            nearAltitude=skin==null ? .21f : .14f;
            if(inspectedPart?.kind==K.SolarWing){nearAzimuth=-1.24f;nearAltitude=.23f;}
            nearDolly=1;
            cardDirty=true;
        }

        // One deliberate reframe. Keep the vehicle vertical and release the
        // camera immediately, even when tracking crosses +/-pi during warp.
        void ShowCells()
        {
            if(!inspectClose || inspectedPart==null || Payload?.Bus.Wing(inspectedPart.id) is not { } drive)return;
            double normal=.36;
            double r=math.sqrt(1-normal*normal);
            nearAzimuth=(float)math.atan2(-math.cos(drive.Roll)*r,normal);
            nearAltitude=(float)math.asin(-math.sin(drive.Roll)*r);
            nearDolly=1;
        }

        void ProbeCameraInput(Mouse mouse)
        {
            if(OnCard(mouse.position.ReadValue()))return;
            float zoom=(float)math.exp(-mouse.scroll.y.ReadValue()*.0016);
            bool orbit=mouse.rightButton.isPressed && (!CanInspect || modulePress && partOrbit);
            var delta=mouse.delta.ReadValue();
            if(inspectClose && CanInspect)
            {
                nearDolly=math.clamp(nearDolly*zoom,.58f,18);
                if(orbit)
                {
                    nearAzimuth+=delta.x*.006f;
                    nearAltitude=math.clamp(nearAltitude-delta.y*.006f,-1.37f,1.37f);
                }
                return;
            }
            if(WatchingSection)
            {
                sectionZoom=math.clamp(sectionZoom*zoom,.35,5000);
                if(orbit)
                {
                    sectionAzimuth+=delta.x*.006;
                    sectionElevation=math.clamp(sectionElevation-.006*delta.y,-1.42,1.42);
                }
                return;
            }
            Dolly=math.clamp(Dolly*zoom,.82f,GroundTrial?180000f:100f);
            if(orbit)ArcTilt=math.clamp(ArcTilt+.003f*delta.x,-1.6f,1.6f);
        }

        // Target in the same rotating ground frame as RocketPose. Draw in
        // ship axes so spinning does not sweep a different copy under focus.
        bool PartPose(ProbeFlight s,ref double3 point,ref double3 offset,ref double range,out double3 top)
        {
            top=default;
            if(!inspectClose || !CanInspect || Attached(InspectedId)!=inspectedPart || inspectedPart==null)return false;
            var p=inspectedPart;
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

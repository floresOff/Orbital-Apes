using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        float joinHeight;
        V joinPoint;
        bool angleLock;
        readonly HashSet<int> draggedIds=new();
        // Keep a mount until the pointer clearly leaves it. A smaller
        // acquisition radius makes neighbouring 16 cm rings selectable.
        float Capture=>Mathf.Clamp(Screen.height*.026f,12,32);
        Ray BayRay(Vector2 cursor)
        {
            var root=Center.Workshop.Root;
            var ray=lens.ScreenPointToRay(cursor);
            return new Ray(root.InverseTransformPoint(ray.origin),root.InverseTransformDirection(ray.direction));
        }

        // Use the very same fitted shapes for a hover as for a pick. The
        // local ray also changes when the camera moves under a still mouse.
        int pointedFrame=-1,pointedId;
        Ray pointedRay;
        VehicleDrawing pointedModel;
        int PointedModule=>pointedFrame==Time.frameCount && !InHand ? pointedId : 0;

        void PointIntoBay(Vector2 screen)
        {
            var ray=BayRay(screen);
            if(pointedModel!=Drawing || pointedFrame!=Time.frameCount-1 ||
               !pointedRay.origin.Equals(ray.origin) || !pointedRay.direction.Equals(ray.direction))
            {
                pointedRay=ray;pointedModel=Drawing;
                pointedId=PickAlong(ray);
            }
            pointedFrame=Time.frameCount;
        }

        int PickAt(Vector2 screen)=>PickAlong(BayRay(screen));

        int PickAlong(Ray ray)
        {
            float best=float.PositiveInfinity;
            int id=0;
            foreach(var p in Drawing.parts)
                if(SurfaceMount.Intersect(ray,p,out var hit) && hit.Range<best)
                {
                    best=hit.Range;
                    id=p.id;
                }
            return Center.Workshop.PickSkin(ray,best,id);
        }

        void ExcludeFamily(VehiclePart picked)
        {
            draggedIds.Clear();
            if(picked==null)return;
            foreach(var p in Drawing.parts)
                if(p.id==picked.id || (picked.bank>0 && picked.bank==p.bank))
                    foreach(var q in Drawing.Branch(p.id))draggedIds.Add(q.id);
        }

        bool SocketOpen(VehiclePart host,Mount face,bool insert)
        {
            var point=face==Mount.Top?host.Top:host.Bottom;
            foreach(var q in Drawing.parts)
            {
                if(q==host || draggedIds.Contains(q.id))continue;
                if(((face==Mount.Top?q.Bottom:q.Top)-point).sqrMagnitude<.000025f)
                    return insert && q.parent==host.id && face==Mount.Bottom;
            }
            return true;
        }

        static bool CanMate(ModuleKind kind,VehiclePart p,Mount face)
        {
            if(p.kind==ModuleKind.Radial || kind==ModuleKind.Radial)return false;
            if(p.Spec.SkinMount || PartSpec.Get(kind).SkinMount)return false;
            if(p.kind==ModuleKind.Observatory)return face==Mount.Bottom && kind is not (ModuleKind.Chute or ModuleKind.Shield or ModuleKind.Nose or ModuleKind.Sampler or ModuleKind.Cabin);
            if(kind==ModuleKind.Observatory)return face==Mount.Top && p.kind is ModuleKind.FlightComputer or ModuleKind.Rack or ModuleKind.Truss or ModuleKind.PowerBank or ModuleKind.Adapter or ModuleKind.Fairing or ModuleKind.Spectrograph;
            if(kind==ModuleKind.Chute)return (p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Sampler) && face==Mount.Top;
            if(kind==ModuleKind.Sampler)return p.kind==ModuleKind.Cabin && face==Mount.Top;
            if(p.kind==ModuleKind.Sampler)return false;
            if(kind==ModuleKind.Shield)return p.kind==ModuleKind.Cabin && face==Mount.Bottom;
            if(kind==ModuleKind.Nose)return p.Spec.Capacity>0 && face==Mount.Top;
            if(p.kind==ModuleKind.Chute || p.kind==ModuleKind.Nose)return face==Mount.Bottom;
            if(p.Spec.Motor && face==Mount.Bottom)return kind==ModuleKind.Decoupler;
            if(PartSpec.Get(kind).Motor && face==Mount.Top)return p.kind==ModuleKind.Decoupler;
            return true;
        }

        static string MountAdvice(ModuleKind kind)=>kind switch
        {
            ModuleKind.Spectrograph=>"Наведи кольцо L6 под O4 или O5",
            ModuleKind.Fairing=>"Основание под грузом или под D1",
            ModuleKind.Reflector=>"Вставь между секциями, оставь место по бокам",
            ModuleKind.Observatory=>"Сверху на C0, ферму или приборную секцию",
            ModuleKind.FlightComputer=>"Сверху приборы, снизу ракета",
            ModuleKind.Sampler=>"Наведи K1 на стык кабины и парашюта",
            ModuleKind.LandingLeg=>"Наведи на C1, опора встанет на нижний пояс",
            _ when PartSpec.Get(kind).SkinMount=>"Наведи на стенку бака, фермы или приборной секции",
            ModuleKind.Nose=>"Наведи N1 на верхний торец бокового бака",
            ModuleKind.Shield=>"Наведи H1 на нижний торец кабины",
            ModuleKind.Chute=>"Наведи P1 на верхний торец кабины",
            ModuleKind.Decoupler=>"Наведи D1 на сопло или основание спутника",
            ModuleKind.TankS or ModuleKind.TankL=>"Наведи на торец, на D2 или на стенку бака",
            ModuleKind.MotorS or ModuleKind.MotorL=>"Наведи двигатель на нижний торец бака",
            ModuleKind.Radial=>"Наведи на стенку бака",
            _=>"Наведи на свободный узел"
        };

        bool OffersGuide(VehiclePart p,Mount face,bool occupied)
        {
            var type=draggingPart??Picked?.kind;
            if(!type.HasValue || type==ModuleKind.Radial)return false;
            if(occupied && type==ModuleKind.Sampler && p.kind==ModuleKind.Cabin && face==Mount.Top)return true;
            if(occupied && (!draggingPart.HasValue || inBundle!=null))return false;
            bool tank=PartSpec.Get(type.Value).Capacity>0;
            if(face==Mount.Side)return tank;
            if(tank && nextMount==Mount.Side || nextMount==Mount.Top && face!=Mount.Top)return false;
            return CanMate(type.Value,p,face);
        }

        void FindMount(Vector2 screen,VehiclePart moving)
        {
            int old=joinHost;
            var last=joinFace;
            joinHost=0;joinHeight=joinAzimuth=0;
            var kind=draggingPart??moving.kind;
            var ray=BayRay(screen);
            var keys=Keyboard.current;
            bool fine=keys!=null && keys.shiftKey.isPressed;
            bool device=PartSpec.Get(kind).SkinMount;
            bool rail=kind==ModuleKind.Radial || device;
            bool tank=PartSpec.Get(kind).Capacity>0;
            bool skin=rail || tank && nextMount!=Mount.Top;
            float best=Capture;
            float surface=float.PositiveInfinity;
            VehiclePart host=null;
            SurfaceMount touch=default;
            foreach(var p in Drawing.parts)
            {
                if(draggedIds.Contains(p.id))continue;
                // The outside face of a rail is a dedicated tank socket.
                // Give this narrow target priority over the skin behind it.
                if(tank && p.kind==ModuleKind.Radial && !Drawing.parts.Exists(q=>q.parent==p.id && !draggedIds.Contains(q.id)))
                {
                    var socket=Side(p,0);
                    var centre=ScreenPoint(socket);
                    float d=Vector2.Distance(screen,centre);
                    if(SurfaceMount.Intersect(ray,p,out _))d=0;
                    if(old==p.id)d*=.72f;
                    if(d<best)
                    {
                        best=d;joinPoint=socket;joinFace=Mount.Side;joinHost=p.id;
                    }
                    continue;
                }
                if(skin && (device?p.Spec.Accepts(PartSpec.Get(kind)):p.Spec.Capacity>0) && SurfaceMount.Intersect(ray,p,out var sample,
                        p.id==old?Mathf.Min(.28f,insideRange*5/Screen.height):0) && sample.Range<surface)
                {
                    host=p;surface=sample.Range;touch=sample;
                }
                if(rail || tank && nextMount==Mount.Side)continue;
                void Offer(V point,Mount face)
                {
                    if(nextMount==Mount.Top && face!=Mount.Top || !CanMate(kind,p,face))return;
                    bool insertKit=kind==ModuleKind.Sampler && moving==null && inBundle==null &&
                        !Drawing.parts.Exists(q=>q.kind==ModuleKind.Sampler);
                    float dist=Vector2.Distance(ScreenPoint(point),screen);
                    if(old==p.id && last==face)dist*=.75f;
                    if(dist>=best || !insertKit && !SocketOpen(p,face,moving==null && inBundle==null))return;
                    best=dist;joinFace=face;joinPoint=point;joinHost=p.id;
                }
                Offer(p.Top,Mount.Top);
                Offer(p.Bottom,Mount.Bottom);
            }
            if(host==null || joinHost!=0 && (joinFace==Mount.Side || best<Capture*.72f))return;
            joinHost=host.id;joinFace=Mount.Side;
            joinHeight=kind==ModuleKind.LandingLeg?LandingKit.Band:touch.Offset(host,fine?0:bayStep);
            joinAzimuth=touch.Bearing(fine || !angleLock?0:bayAngle);
            joinPoint=Side(host,joinAzimuth)+host.Axis*joinHeight;
        }
    }
}

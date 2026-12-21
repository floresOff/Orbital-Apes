using System;
using System.Linq;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        FieldBag fieldKit;
        public CrewExcursion Excursion=>fieldKit?.walk;
        public bool Outside=>Excursion is {Outside:true};
        public FieldBag SuitRecorder=>fieldKit;
        public SuitEnvironment SuitWorld {get;private set;}
        public Downlink SuitLink {get;private set;}
        public ScienceSite SuitSite {get;private set;}
        double retryDelivery;
        bool atHatch;
        double suitStep;
        SuitInput suitInput;

        // Both views of C1 and the simulated hatch share exactly this model pivot.
        static Vector3 CabinPivot(ProbeFlight ship,VehiclePart cabin,out Vector3 at,out Quaternion q)
        {
            var stage=ship.Stack;
            bool detached=ship.Recovery.Detached;
            var origin=stage==null?default:stage.AxisOrigin+(detached?Vector3.up*(float)stage.PodCentre:Vector3.zero);
            at=cabin!=null?cabin.position-origin:Vector3.up*(detached?ZaryaHardware.ReleasedHeight:ZaryaHardware.StackHeight);
            q=cabin?.rotation??Quaternion.identity;
            return origin;
        }

        static SuitEnvironment LocateSuit(ProbeFlight s,BodyState world,TerrainColliders ground,bool space,bool service)
        {
            var cabin=s.Stack?.Parts.FirstOrDefault(p=>p.kind==K.Cabin);
            CabinPivot(s,cabin,out var point,out var axis);
            var attitude=s.State.Attitude;
            double3 ModelVector(Vector3 v)=>math.mul(attitude,new double3(v.x,-v.z,v.y));
            var inv=math.transpose(world.Rotation.Axes);
            double3 Local(double3 v)=>space?v:math.mul(inv,v);
            var displacement=ModelVector(point)-attitude.c2*(s.Recovery.Detached?0:s.Motor.Mass.Centre);
            var position=s.Working.Position+displacement;
            var spin=s.State.AngularVelocity;
            var velocity=s.Working.Velocity+math.cross(spin,displacement);
            var localCabin=Local(position);
            var bridge=default(CrewWalkway);
            if(service && !space && !s.Motor.Released && Venets.IsPad(s.Stand))
            {
                var socket=math.mul(math.transpose(s.Rack),localCabin-s.Stand);
                if(socket.z>1.3 && math.lengthsq(socket.xy)<.04)
                    bridge=new CrewWalkway(s.Stand,s.Rack);
            }
            return new SuitEnvironment(world,ground,localCabin,Local(ModelVector(axis*Vector3.right)),
                Local(ModelVector(axis*Vector3.up)),space?velocity:default,space?spin:default,point.y+1,
                !s.Motor.Released,space,bridge);
        }

        static string LockReason(ProbeFlight s)
        {
            if(s==null || s.Vehicle?.Crewed==false)return "На борту автоматика";
            if(s.Wrecked)return "Кабина повреждена";
            if(s.Recovery.Success)return null;
            if(s.Orders.Ignition || s.Motor.Spool>0 || !s.Motor.Released && s.Motor.Phase!=LaunchPhase.Hand)
                return "Сначала выключи двигатель";
            if(!s.Motor.Released)return null;
            if(!s.CanDrift || s.Recovery.Detached || s.Recovery.Phase!=ReturnPhase.None)
                return "Нужна устойчивая орбита или мягкая посадка";
            if(math.length(s.State.AngularVelocity)>.25)return "Сначала погаси вращение";
            return null;
        }

        public bool LeaveCabin()
        {
            if(!CanSeeFlightTools || Outside)return false;
            var ship=ContactFlight;
            string reason=LockReason(ship);
            if(reason!=null){FlightMessage(reason);return false;}
            bool space=ship.Motor.Released && !ship.Recovery.Success;
            var env=LocateSuit(ship,Snapshot[earth],Ground,space,true);
            if(space && ship.Mode==PhysicsMode.Rails && !ship.Switch(PhysicsMode.Active,Snapshot))
                {FlightMessage("Подожди пересчёта орбиты");return false;}
            if(!SetHatch(true))return false;
            recoveryMission=false;
            steeringByMouse=false;
            groupPanel?.Paper.Close();
            ClosePartCard();
            crewTool.Close();
            cameraHintUntil=0;
            flightToast=null;
            fieldKit??=new FieldBag();
            fieldKit.bridge=env.Walkway.Enabled;
            var star=math.normalize(Snapshot[0].Position-Snapshot[earth].Position);
            bool dark=math.dot(star,math.normalize(ship.Working.Position))<.035;
            fieldKit.walk=CrewExcursion.Begin(env,ship.Elapsed,dark);
            fieldKit.tool=space?K.VacuumGauge:K.Barometer;
            fieldKit.sending=false;
            SuitWorld=env;
            suitStep=0;
            FramePilot();
            ReadSuit();
            ScanFlags();
            suitInput=default;
            Clock.Seek(Snapshot.Instant);
            Clock.SetRate(1);
            uiDirty=true;
            return true;
        }

        static FieldBag RestoreSuit(string saved,ProbeFlight sim,CelestialSnapshot date,TerrainColliders ground,bool open)
        {
            if(string.IsNullOrEmpty(saved))return null;
            var world=date[sim.State.Primary];
            var bag=FieldBag.Decode(saved,sim.Launch.Instant,date.Instant,world.Body.Id);
            if(sim.Vehicle?.Crewed==false || bag.walk==null)throw new ArgumentException("Нет пилота");
            if(bag.walk.Outside)
            {
                bool space=sim.Motor.Released && !sim.Recovery.Success;
                var env=LocateSuit(sim,world,ground,space,bag.bridge);
                if(env.Walkway.Enabled!=bag.bridge || LockReason(sim)!=null || !bag.walk.Valid(env,sim.Elapsed,open) || bag.range<1)
                    throw new ArgumentException("Не удалось восстановить выход");
            }
            else if(bag.stowed!=bag.data.Count)throw new ArgumentException("Не убран образец");
            return bag;
        }

        void ReadSuit()
        {
            var c=Excursion;
            var env=SuitWorld;
            var mode=c.space?SiteMode.Flight:c.mode==SuitMode.Swim?SiteMode.Water:SiteMode.Ground;
            var up=c.space?env.Up:math.normalize(c.boots);
            if(env.Pad && !c.space)
            {
                double bed=Ground.SurfaceHeight(up);
                if(env.Walkway.Gap(c.boots)<.03 || Ground.SupportHeight(up,bed)>bed+.02 || math.distance(c.boots,ContactFlight.Stand)<5)
                    mode=SiteMode.Stand;
            }
            var local=env.Relative(c.boots+up*.72,c.velocity);
            SuitSite=new ScienceSite(Snapshot,earth,local,ContactFlight.State.Attitude,mode);
            SuitLink=FieldBag.Link(SuitSite,Venets.Up);
        }

        void StepSuit()
        {
            if(fieldKit==null || !LaunchLab)return;
            var ship=ContactFlight;
            if(ship.Wrecked){ReleaseSuit();uiDirty=true;return;}
            var c=Excursion;
            if(c.Outside)
            {
                SuitWorld=LocateSuit(ship,Snapshot[earth],Ground,c.space,fieldKit.bridge);
                UpdateHatch(ship);
                suitStep=math.max(0,ship.Elapsed-c.last);
                var previous=c.mode;
                var task=c.Advance(SuitWorld,ship.Elapsed,hatchFraction,PilotCourse(),suitInput);
                if(c.mode==SuitMode.Close && previous!=c.mode)SetHatch(false);
                if(!c.Outside)
                {
                    fieldKit.sending=false;
                    fieldKit.stowed=fieldKit.data.Count;
                    fieldKit.bridge=false;
                    StopWalkView();
                    FlightMessage(fieldKit.stowed==0?CallSign+"   ·   в кабине":"На борту   ·   записей "+fieldKit.stowed);
                }
                else
                {
                    if(suitStep>0 || SuitSite.Frame!=Snapshot){ReadSuit();ScanFlags();}
                    if(task!=FieldTask.None)FinishWork(task);
                    if(fieldKit.sending && suitStep>0)
                    {
                        var archive=Research;
                        int old=archive.Points;
                        if(fieldKit.Transmit(archive,SuitLink,suitStep))
                        {
                            FieldNews("Принято в ЦУП",archive.Points-old);
                            uiDirty=true;
                        }
                    }
                    bool near=c.CanBoard(SuitWorld);
                    if(near!=atHatch){atHatch=near;uiDirty=true;}
                }
                if(previous!=c.mode || task!=FieldTask.None)uiDirty=true;
            }
            if(fieldKit.stowed>0 && (!ship.Motor.Released || ship.Recovery.Success) &&
               ship.Elapsed>=retryDelivery)
            {
                var archive=Research;
                int before=archive.Points,n=fieldKit.stowed;
                if(fieldKit.Deliver(archive))
                {
                    FieldNews(CallSign+"   ·   доставлено   "+n,archive.Points-before);
                    uiDirty=true;
                }
                else
                {
                    retryDelivery=ship.Elapsed+10;
                    FlightMessage("Архив занят. Записи остались в кабине");
                }
            }
        }

        void FieldNews(string text,int points)=>FlightMessage(points>0?text+"     +"+points+" науки":text);

        void ReleaseSuit()
        {
            StopWalkView();
            fieldKit=null;
            SuitWorld=default;
            SuitSite=default;
            SuitLink=default;
            retryDelivery=0;
            atHatch=false;
            ReleaseMarkers();
        }
    }
}

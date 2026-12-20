using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        ChipRig walker;
        HatchAccess access;
        readonly CrewPennant[] planted=new CrewPennant[6];
        CrewPennant inHandFlag;
        int visibleFlags;
        static readonly int FootShade=Shader.PropertyToID("_OABoots");
        static readonly int SuitUp=Shader.PropertyToID("_PilotUp");
        public string SuitAnimation {get;private set;}

        void ReleaseMarkers()
        {
            for(int i=0;i<planted.Length;i++){planted[i]?.Dispose();planted[i]=null;}
            visibleFlags=0;
            NearestFlag=null;
        }

        void ReleaseWalker()
        {
            access?.Dispose();access=null;
            walker?.Dispose();walker=null;
            inHandFlag?.Dispose();inHandFlag=null;
            SuitAnimation=null;
        }

        CrewMotion Activity(CrewExcursion c,out double time)
        {
            time=c.age;
            if(c.task!=FieldTask.None)
            {
                time=c.timer;
                return c.task switch
                {
                    FieldTask.Flag=>CrewMotion.Flag,FieldTask.Sample=>CrewMotion.Sample,
                    FieldTask.Wave=>CrewMotion.Wave,FieldTask.Salute=>CrewMotion.Salute,
                    FieldTask.Observe=>CrewMotion.Survey,_=>CrewMotion.Service
                };
            }
            switch(c.mode)
            {
                case SuitMode.Open:case SuitMode.Close:return CrewMotion.InSeat;
                case SuitMode.Egress:return CrewMotion.Egress;
                case SuitMode.Board:return CrewMotion.Board;
                case SuitMode.Descend:case SuitMode.Ascend:
                    time=c.stride*(c.mode==SuitMode.Descend?-1:1);
                    return CrewMotion.Climb;
                case SuitMode.Rail:return CrewMotion.Grab;
                case SuitMode.Launch:return CrewMotion.PushOff;
                case SuitMode.Free:return c.thrust?CrewMotion.Thrust:c.braking?CrewMotion.Brake:CrewMotion.Drift;
                case SuitMode.Reel:return CrewMotion.Grab;
                case SuitMode.Approach:case SuitMode.StepOff:
                    time=c.stride*walker.Duration(CrewMotion.Walk);return CrewMotion.Walk;
                case SuitMode.Swim:return CrewMotion.Swim;
                case SuitMode.Jump:return c.age<.375?CrewMotion.Jump:CrewMotion.Airborne;
            }
            if(c.last-c.touchdown<.39 && c.touchdown>=0){time=c.last-c.touchdown;return CrewMotion.Land;}
            if(math.lengthsq(c.velocity)<.0004 && !c.low)return CrewMotion.Idle;
            var move=c.low?CrewMotion.CrouchWalk:c.sprint?CrewMotion.Run:CrewMotion.Walk;
            time=c.stride*walker.Duration(move);
            return move;
        }

        V CrewPoint(double3 position)=>transform.position+
            Float(Snapshot[earth].Position-Eye.Global+SuitWorld.Inertial(position));

        void PresentSuit()
        {
            if(!LaunchLab || !CloseProbe || IsMap || ContactFlight.Wrecked)
            {
                if(walker!=null)ReleaseWalker();
                if(visibleFlags>0)ReleaseMarkers();
                return;
            }
            var actor=Excursion;
            bool walking=Outside;
            bool onGround=walking?!actor.space:ContactFlight.Recovery.Success || !ContactFlight.Motor.Released;
            if(!walking && !onGround && visibleFlags==0)return;
            var world=Snapshot[earth];
            var env=SuitWorld;
            var sun=new StellarLight(Snapshot,Eye.Global);
            float light=(float)sun.Visibility;
            if(onGround)light*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,.05f,
                (float)math.dot(sun.Direction,math.normalize(Eye.Global-world.Position))));
            PlaceFlags(world,onGround,light);
            if(!walking)return;
            bool start=walker==null;
            if(start)
            {
                walker=new ChipRig(satellite.gameObject.layer,false);
                var length=actor.space?0:(float)math.distance(env.LadderTop,env.LadderEnd(out _));
                access=new HatchAccess(satellite.gameObject.layer,walker.Hardware,length,actor.space);
                suitFacing=actor.forward;
            }
            var p=actor.boots;
            var sky=actor.space?env.Up:math.normalize(p);
            float dt=(float)suitStep;
            var up=Float(env.Inertial(sky));
            var pos=CrewPoint(p);
            var view=walker.Model.transform;
            // Do the turn in the active frame. A paused or floating-origin camera
            // cannot change the forward vector relative to the surface.
            var zero=SuitEnvironment.Tangent(suitFacing,sky);
            var right=math.cross(sky,zero);
            var yaw=math.atan2(math.dot(actor.forward,right),math.dot(actor.forward,zero));
            double angle=math.clamp(yaw,-dt*9.4,dt*9.4);
            suitFacing=zero*math.cos(angle)+right*math.sin(angle);
            var rotation=Quaternion.LookRotation(Float(env.Inertial(suitFacing)),up);
            view.SetPositionAndRotation(pos,rotation);
            walker.Equip(true,true,actor.task==FieldTask.Sample);
            var action=Activity(actor,out var phase);
            if(start || dt>0)
            {
                walker.Pose(action,phase,dt,start || dt>.45f);
                if(walkClip!=action || start){SuitAnimation=action.ToString();walkClip=action;}
            }
            float t=(float)(actor.last%1800);
            float blink=Mathf.Clamp01(1-Mathf.Abs(Mathf.Repeat(t+.85f,4.4f)-2.2f)*13);
            bool excited=actor.task is FieldTask.Wave or FieldTask.Flag;
            walker.Expression(blink,actor.thrust?.28f:0,excited?.9f:.18f,actor.sprint?.28f:0,
                new Vector2(.31f*Mathf.Sin(t*.72f),.1f));
            var tone=Four(up,actor.lamp?1:0);
            walker.Cloth.SetVector(SuitUp,tone);
            walker.Hardware.SetVector(SuitUp,tone);
            walker.Lighting(Float(sun.Direction),light);
            var outward=Float(env.Inertial(env.Out));
            if(actor.space)
                access.Tether(CrewPoint(env.Door+env.Side*.4),walker.Chest.position-view.forward*.22f,
                    Float(env.Side),-up);
            else
                access.Place(CrewPoint(env.LadderTop-env.Out*.21),Quaternion.LookRotation(outward,up),hatchFraction);
            bool hold=actor.task==FieldTask.Flag && actor.timer>.34;
            if(hold)
            {
                inHandFlag??=NewFlag();
                var staff=inHandFlag.Staff;
                staff.gameObject.SetActive(true);
                staff.SetPositionAndRotation(walker.RightHand.position+view.right*.03f,view.rotation);
                staff.localScale=V.one*1.1f;
                inHandFlag.Move(t,.5f,false,.56f+light*.44f);
            }
            else if(inHandFlag!=null)inHandFlag.Staff.gameObject.SetActive(false);
        }

        CrewMotion walkClip;
        CrewPennant NewFlag()=>new(satellite.gameObject.layer,OaKit.Shared.Art("Brand/OrbitalApes"));

        void PlaceFlags(BodyState world,bool ground,float light)
        {
            int drawn=0;
            if(ground && research!=null)
            {
                var journal=Journal;
                var origin=world.Position-Eye.Global;
                for(int i=0;i<journal.Count && drawn<planted.Length;i++)
                {
                    var mark=journal.At(i).Flag;
                    if(!mark.Placed || mark.World!=world.Body.Id)continue;
                    var ray=origin+math.mul(world.Rotation.Axes,mark.Root);
                    double d2=math.lengthsq(ray);
                    if(d2>=150*150)continue;
                    var prop=planted[drawn++]??=NewFlag();
                    var up=Float(math.mul(world.Rotation.Axes,math.normalize(mark.Root)));
                    var front=Float(math.mul(world.Rotation.Axes,mark.Heading));
                    prop.Staff.gameObject.SetActive(true);
                    prop.Staff.localScale=V.one*1.42f;
                    prop.Staff.SetPositionAndRotation(transform.position+Float(ray)-up*(CrewPennant.Bottom*1.42f+.04f),
                        Quaternion.LookRotation(front,up));
                    prop.Move((float)(ContactFlight.Elapsed%1800),.24f,false,.42f+.58f*light);
                }
            }
            for(int i=drawn;i<visibleFlags;i++)planted[i].Staff.gameObject.SetActive(false);
            visibleFlags=drawn;
        }

        void PilotLight(Camera camera)
        {
            if(!Outside || walker==null || !walker.Model.activeInHierarchy)return;
            var c=Excursion;
            var root=walker.Model.transform;
            var relative=root.position-camera.transform.position;
            if(!c.space)
            {
                Shader.SetGlobalVector(VistaSegment,Four(relative+root.up*.56f,.59f));
                if(c.mode==SuitMode.Walk || c.mode==SuitMode.Jump)
                    Shader.SetGlobalVector(FootShade,Four(relative,1));
            }
            if(!c.lamp)return;
            var source=walker.Head.position-camera.transform.position+root.up*.16f+root.forward*.19f;
            EmitBeam(source,root.forward-root.up*.23f,new V(3.28f,3.54f,3.62f),28,32);
        }
    }
}

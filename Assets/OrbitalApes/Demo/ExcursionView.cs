using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        ChipRig walker;
        HatchAccess access,handles;
        Transform serviceApron;
        readonly CrewPennant[] planted=new CrewPennant[6];
        CrewPennant inHandFlag;
        int visibleFlags;
        static readonly int FootShade=Shader.PropertyToID("_OABoots");
        static readonly int SwimState=Shader.PropertyToID("_OASwim");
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
            handles?.Dispose();handles=null;
            walker?.Dispose();walker=null;
            serviceApron=null;
            inHandFlag?.Dispose();inHandFlag=null;
            SuitAnimation=null;
        }

        CrewMotion Activity(CrewExcursion c,out double time)
        {
            time=c.age;
            if(c.task!=FieldTask.None)
            {
                time=c.timer;
                // A soil core needs a full kneel. On water, lower the tip of
                // the collector from a floating, upright working posture.
                if(c.mode==SuitMode.Swim && (c.task is FieldTask.Sample or FieldTask.Strata))
                {
                    time*=walker.Duration(CrewMotion.Service)/CrewExcursion.Duration(FieldTask.Sample);
                    return CrewMotion.Service;
                }
                return c.task switch
                {
                    FieldTask.Flag=>CrewMotion.Flag,FieldTask.Sample or FieldTask.Strata=>CrewMotion.Sample,
                    FieldTask.Wave=>CrewMotion.Wave,FieldTask.Salute=>CrewMotion.Salute,
                    FieldTask.Observe or FieldTask.Habitat=>CrewMotion.Survey,_=>CrewMotion.Service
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
                case SuitMode.Swim:
                    time=c.age*.7+c.stride*.48;return CrewMotion.Swim;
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
                walker=new ChipRig(satellite.gameObject.layer,false,OnBoard.Portrait);
                var length=actor.space?0:(float)math.distance(env.LadderTop,env.LadderEnd(out _));
                var layer=satellite.gameObject.layer;
                if(env.Walkway.Enabled)
                {
                    var apron=CrewAppearance.Mount(walker,"Apron",walker.Model.transform,layer);
                    var settings=new MaterialPropertyBlock();
                    settings.SetFloat("_Apron",1);
                    apron.SetPropertyBlock(settings);
                    serviceApron=apron.transform;
                }
                access=new HatchAccess(layer,walker.Hardware,
                    actor.space?HatchAccess.Kind.Cable:HatchAccess.Kind.Ladder,length);
                if(actor.space)handles=new HatchAccess(layer,walker.Hardware,HatchAccess.Kind.Rail);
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
            if(serviceApron)
            {
                var deck=env.Walkway;
                var point=deck.Origin-deck.Rack.c2*(1.97*(1-Mathf.SmoothStep(0,1,hatchFraction)));
                serviceApron.SetPositionAndRotation(CrewPoint(point),Orient(math.mul(world.Rotation.Axes,deck.Rack)));
            }
            walker.Equip(true,true,actor.task is FieldTask.Sample or FieldTask.Strata,
                actor.task is FieldTask.Observe or FieldTask.Habitat);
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
            {
                float extension=actor.mode switch
                {
                    SuitMode.Rail=>1,
                    SuitMode.Egress=>Mathf.InverseLerp(.98f,1.35f,(float)actor.age),
                    SuitMode.Launch or SuitMode.Board=>Mathf.InverseLerp(.26f,0,(float)actor.age),
                    _=>0
                };
                handles.MountRail(CrewPoint(env.AtPort),Quaternion.LookRotation(outward,up),
                    Mathf.SmoothStep(0,1,extension));
                if(actor.mode is SuitMode.Rail or SuitMode.Free or SuitMode.Launch or SuitMode.Reel)
                    access.Tether(CrewPoint(env.Door+env.Out*.03+env.Side*.4),walker.Chest.position-view.forward*.22f,
                        CrewPoint(env.Cabin),Float(env.Side),up,(float)env.HullLength);
                else access.Stow();
            }
            else
                access.Place(CrewPoint(env.LadderTop-env.Out*.21),Quaternion.LookRotation(outward,up),hatchFraction);
            if(actor.task==FieldTask.Flag && actor.timer>.25 && FlagBase(out var anchor))
            {
                inHandFlag??=NewFlag();
                var staff=inHandFlag.Staff;
                staff.gameObject.SetActive(true);
                // Unfold the pole before releasing the grip. The final pose
                // belongs to the same body-fixed marker that the notebook saves.
                FlagPose(anchor,world,out var basePoint,out var heading);
                float elapsed=(float)actor.timer;
                float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1.43f,elapsed));
                float spread=Mathf.SmoothStep(.025f,1,Mathf.InverseLerp(.68f,1.65f,elapsed));
                float extend=Mathf.SmoothStep(.23f,1,Mathf.InverseLerp(.25f,.91f,elapsed));
                var grip=walker.RightHand.position+view.right*.03f+up*.115f;
                staff.SetPositionAndRotation(V.Lerp(grip,basePoint,reach),Quaternion.Slerp(view.rotation,heading,reach));
                staff.localScale=new V(spread,extend,1)*PoleScale;
                inHandFlag.Move(t,Mathf.Lerp(.48f,.24f,reach),false,.42f+.58f*light);
            }
            else if(inHandFlag!=null)inHandFlag.Staff.gameObject.SetActive(false);
        }

        const float PoleScale=1.42f;
        void FlagPose(ExpeditionNotebook.Marker mark,BodyState world,out V pole,out Quaternion direction)
        {
            var up=Float(math.mul(world.Rotation.Axes,math.normalize(mark.Root)));
            var front=Float(math.mul(world.Rotation.Axes,mark.Heading));
            var ray=world.Position-Eye.Global+math.mul(world.Rotation.Axes,mark.Root);
            pole=transform.position+Float(ray)-up*(CrewPennant.Bottom*PoleScale+.04f);
            direction=Quaternion.LookRotation(front,up);
        }

        CrewMotion walkClip;
        CrewPennant NewFlag()=>new(satellite.gameObject.layer,OaKit.Shared.Art("Brand/OrbitalApes"));

        // Prefer flags within reach even if the notebook already contains
        // dozens of entries in the same landing area. No sorting allocations.
        readonly double[] markDistance=new double[6];
        readonly int[] markIndex=new int[6];

        int PickFlags(BodyState world,double3 origin)
        {
            var journal=Journal;
            int kept=0;
            for(int i=0;i<journal.Count;i++)
            {
                var mark=journal.At(i).Flag;
                if(!mark.Placed || mark.World!=world.Body.Id)continue;
                double key=math.lengthsq(origin+math.mul(world.Rotation.Axes,mark.Root));
                if(key>=150*150)continue;
                if(Outside)key=math.distancesq(mark.Root,Excursion.boots);
                int j=kept;
                while(j>0 && key<markDistance[j-1])
                {
                    if(j<planted.Length)
                    {
                        markIndex[j]=markIndex[j-1];
                        markDistance[j]=markDistance[j-1];
                    }
                    j--;
                }
                if(j==planted.Length)continue;
                markIndex[j]=i;
                markDistance[j]=key;
                if(kept<planted.Length)kept++;
            }
            return kept;
        }

        void PlaceFlags(BodyState world,bool ground,float light)
        {
            int drawn=0;
            if(ground && research!=null)
            {
                var journal=Journal;
                var origin=world.Position-Eye.Global;
                int count=PickFlags(world,origin);
                for(int i=0;i<count;i++)
                {
                    var mark=journal.At(markIndex[i]).Flag;
                    var prop=planted[drawn++]??=NewFlag();
                    FlagPose(mark,world,out var basePoint,out var heading);
                    prop.Staff.gameObject.SetActive(true);
                    prop.Staff.localScale=V.one*PoleScale;
                    prop.Staff.SetPositionAndRotation(basePoint,heading);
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
                else if(c.mode==SuitMode.Swim)
                {
                    Shader.SetGlobalVector(FootShade,Four(relative,-1));
                    var speed=Float(SuitWorld.Inertial(c.velocity));
                    Shader.SetGlobalVector(SwimState,Four(speed,(float)((c.last%1.19)*(2*math.PI/1.19))));
                }
            }
            if(!c.lamp)return;
            var source=walker.Head.position-camera.transform.position+root.up*.16f+root.forward*.19f;
            EmitBeam(source,root.forward-root.up*.23f,new V(3.28f,3.54f,3.62f),28,32);
        }
    }
}

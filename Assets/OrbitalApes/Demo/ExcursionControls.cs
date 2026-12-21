using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool suitTurning,suitRun,suitLow;
        OaFlightStick walkStick;
        InputField flagCaption;
        bool namingFlag,fieldFold,suitFold;
        string proposedName;
        double3 suitFacing;
        int suitLift;
        bool suitStop;

        void StopWalkView()
        {
            suitInput=default;
            suitTurning=suitRun=suitLow=suitStop=namingFlag=false;
            suitLift=0;
            proposedName=null;
            flagCaption=null;
            walkStick=null;
            suitFacing=default;
            CloseFieldWindows();
            ReleaseWalker();
        }

        public void SetPilotView(double yaw,double pitch,double metres)
        {
            if(!Outside || !math.all(math.isfinite(new double3(yaw,pitch,metres))))return;
            fieldKit.yaw=yaw%360;
            fieldKit.pitch=math.clamp(pitch,-48,78);
            fieldKit.range=math.clamp(metres,1.24,18);
        }

        void FramePilot()
        {
            if(SuitWorld.Walkway.Enabled)SetPilotView(135,9,2.50);
            // Old saves may still be down in the channel between the crossbeams.
            else if(SuitWorld.Pad && !Excursion.space)SetPilotView(94,4,2.4);
            else SetPilotView(145,9,Excursion.space?3.6:2.85);
        }
        void ZoomPilot(double ticks)=>SetPilotView(fieldKit.yaw,fieldKit.pitch,fieldKit.range*math.exp(-ticks*.13));

        double3 PilotCourse()
        {
            var up=Excursion.space?SuitWorld.Up:math.normalize(Excursion.boots);
            var zero=SuitEnvironment.Tangent(SuitWorld.Out,up);
            double yaw=math.radians(fieldKit.yaw);
            return zero*math.cos(yaw)+math.cross(up,zero)*math.sin(yaw);
        }

        void WalkCamera()
        {
            var env=SuitWorld;
            var c=Excursion;
            var up=c.space?env.Up:math.normalize(c.boots);
            double height=c.mode==SuitMode.Swim?.66:c.mode==SuitMode.Jump?.47:.53;
            var target=c.boots+up*height;
            double pitch=math.radians(fieldKit.pitch);
            var offset=up*math.sin(pitch)-PilotCourse()*math.cos(pitch);
            double range=fieldKit.range;
            if(c.mode is SuitMode.Walk or SuitMode.Jump or SuitMode.Swim or SuitMode.Free)
            {
                // Shorten the boom before it crosses the capsule, even on an
                // orbiting C1 where there is no ground query.
                double3 axis=env.Axis;
                var w=target-env.Cabin;
                var t=w-axis*math.dot(w,axis);
                var v=offset-axis*math.dot(offset,axis);
                double a=math.lengthsq(v), b=math.dot(t,v), h=math.lengthsq(t)-1.21;
                double d=b*b-a*h;
                if(d>0 && a>1e-10 && b<0)
                {
                    double cut=(-b-math.sqrt(d))/a;
                    double y=math.dot(w+offset*cut,axis);
                    if(y<1.38 && y> -env.HullLength)
                        range=math.clamp(cut-.08,.49,range);
                }
            }
            var eye=target+offset*range;
            if(!c.space)
            {
                for(int i=1;i<=5;i++)
                {
                    double f=i*.2;
                    var point=math.lerp(target,eye,f);
                    double gap=env.Gap(point,out bool water);
                    if(water)gap=math.length(point)-env.Radius;
                    if(gap<.15)eye+=up*((.15-gap)/f);
                }
                // A line to the chest alone lets a raised lip hide most of the suit.
                // Sample the cheap apron support, not another terrain query per step.
                if(env.Pad && env.Ground is ISectionFloor floor &&
                    math.distancesq(c.boots,ContactFlight.Stand)<24*24)
                {
                    int steps=(int)math.ceil(range/.14);
                    var foot=c.boots+up*.04;
                    for(int i=1;i<=steps;i++)
                    {
                        double f=(double)i/steps;
                        var p=math.lerp(foot,eye,f);
                        double shell=math.length(p);
                        double deck=floor.SupportHeight(p/shell,double.NegativeInfinity);
                        double clearance=shell-env.Radius-deck;
                        if(clearance<.025)eye+=up*((.025-clearance)/f);
                    }
                }
            }
            SurveyPose(env.InBody(eye),env.InBody(target-eye),env.InBody(up),42,1);
        }

        internal void PilotPrimary()
        {
            if(!Outside)return;
            var c=Excursion;
            if(c.CanBoard(SuitWorld))c.Board(SuitWorld);
            else if(c.Floating)c.Recall();
            else if(c.CanWalk)
            {
                // Show the route home. The user still controls the walk.
                var toward=SuitWorld.LadderEnd(out _)-c.boots;
                fieldKit.yaw=math.degrees(math.atan2(math.dot(toward,SuitWorld.Side),math.dot(toward,SuitWorld.Out)));
                FlightMessage($"Люк впереди   ·   {c.Distance(SuitWorld):0.#} м");
                return;
            }
            else return;
            uiDirty=true;
        }

        public bool PackJump()
        {
            if(!Outside || !Excursion.Jump(SuitWorld))return false;
            uiDirty=true;
            return true;
        }

        void HelmetLight()
        {
            var c=Excursion;
            if(c.energy<=0){FlightMessage("Аккумулятор разряжен");return;}
            c.lamp=!c.lamp;
            uiDirty=true;
        }

        void PilotInput(Keyboard k,Mouse m)
        {
            suitInput=default;
            if(overlay){if(k!=null)WindowInput(k);return;}
            if(namingFlag)
            {
                if(k?.escapeKey.wasPressedThisFrame==true)CancelFlag();
                else if(k?.enterKey.wasPressedThisFrame==true || k?.numpadEnterKey.wasPressedThisFrame==true)ConfirmFlag();
                return;
            }
            if(m!=null)
            {
                if(m.leftButton.wasPressedThisFrame)fieldDesk?.RaiseAt(m.position.ReadValue());
                bool left=m.leftButton.wasPressedThisFrame,right=m.rightButton.wasPressedThisFrame;
                double ticks=WheelSteps(m);
                if(left || right || ticks!=0)
                {
                    bool clear=hide || !HitsControls(m.position.ReadValue());
                    if(left || right)suitTurning=clear;
                    if(clear && ticks!=0)ZoomPilot(ticks);
                }
                suitTurning&=m.rightButton.isPressed || m.leftButton.isPressed;
                if(suitTurning && !left && !right)
                {
                    var d=m.delta.ReadValue()*(230f/Mathf.Max(360,Screen.height));
                    SetPilotView(fieldKit.yaw+d.x,fieldKit.pitch-d.y,fieldKit.range);
                }
            }
            if(k!=null)
            {
                if(k.escapeKey.wasPressedThisFrame){hide=false;FlightMenu();return;}
                if(k.hKey.wasPressedThisFrame)hide=!hide;
                if(k.pKey.wasPressedThisFrame)ToggleClockControl();
                if(k.cKey.wasPressedThisFrame)FramePilot();
                if(k.lKey.wasPressedThisFrame)HelmetLight();
                if(k.fKey.wasPressedThisFrame)PilotPrimary();
                else if(k.spaceKey.wasPressedThisFrame)PackJump();
            }
            double Axis(Key plus,Key minus)=>k==null?0:(k[plus].isPressed?1:0)-(k[minus].isPressed?1:0);
            var stick=walkStick && walkStick.isActiveAndEnabled?walkStick.Thumb:Vector2.zero;
            double x=Axis(Key.D,Key.A)+stick.x,z=Axis(Key.W,Key.S)+stick.y,y=Axis(Key.E,Key.Q);
            bool braking=k?.shiftKey.isPressed==true && Excursion.space;
            if(suitStop && (x!=0 || z!=0 || y!=0)){suitStop=false;uiDirty=true;}
            suitInput=new SuitInput(x,z,suitLift+y,suitRun || k?.shiftKey.isPressed==true,
                suitLow || k?.ctrlKey.isPressed==true,suitStop || braking);
        }
    }
}

using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class CrewExcursion
    {
        static double3 Limit(double3 v,double max)
        {
            double length=math.length(v);
            return length>max?v*(max/length):v;
        }

        void Climb(in SuitEnvironment env,double dt)
        {
            bool up=mode==SuitMode.Ascend;
            var floor=env.LadderEnd(out bool wet);
            var toward=(up?env.LadderTop:floor)-boots;
            var move=Limit(toward,StairSpeed*dt);
            boots+=move;
            velocity=move/dt;
            stride+=math.length(move)/.84;
            forward=-env.Out;
            if(math.lengthsq(toward-move)>1e-12)return;
            Set(up?SuitMode.Board:wet?SuitMode.Swim:SuitMode.StepOff);
            if(!up && wet)forward=env.Out;
            velocity=default;
        }

        void AlignAtFoot(in SuitEnvironment env,double dt)
        {
            bool returning=mode==SuitMode.Approach;
            var floor=env.LadderEnd(out bool wet);
            var toward=returning?floor:floor+env.Out*.64;
            // Keep the first sample, wave or flag clear of the lowest rungs.
            // Never walk off a ledge or climb a deck wall on the automatic step.
            var target=env.Footing(toward,out _);
            bool unsafeStep=math.abs(math.dot(target-floor,env.Up))>.24;
            if(unsafeStep)target=floor;
            var move=Limit(target-boots,WalkSpeed*dt);
            var next=env.Footing(boots+move,out _);
            forward=returning?-env.Out:env.Out;
            stride+=math.distance(boots,next)/.49;
            velocity=(next-boots)/dt;
            boots=next;
            if(math.distance(next,target)>.018 && age<2.8)return;
            Set(returning?SuitMode.Ascend:wet?SuitMode.Swim:SuitMode.Walk);
            velocity=default;
        }

        void Walk(in SuitEnvironment env,double3 view,SuitInput input,double dt)
        {
            var up=math.normalize(boots);
            var north=SuitEnvironment.Tangent(view,up);
            var direction=Limit(north*input.Z+math.cross(up,north)*input.X,1);
            if(math.lengthsq(direction)>1e-8)forward=math.normalize(direction);
            else forward=SuitEnvironment.Tangent(forward,up);
            bool water=mode==SuitMode.Swim;
            low=mode==SuitMode.Walk && input.Low;
            sprint=OnDeck && !low && input.Sprint;
            double target=water?(sprint?.83:.53):sprint?RunSpeed:low?CreepSpeed:WalkSpeed;
            double accel=water?1.9:mode==SuitMode.Jump?1.1:8.5;
            if(task!=FieldTask.None && mode!=SuitMode.Jump)velocity=default;
            for(double left=dt;left>1e-9;left-=Step)
            {
                double h=math.min(left,Step);
                var along=velocity-up*math.dot(velocity,up);
                velocity+=Limit(direction*target-along,accel*h);
                if(mode==SuitMode.Jump)velocity-=up*(env.World.Body.Mu/math.lengthsq(boots)*h);
                else velocity-=up*math.dot(velocity,up);

                var next=boots+velocity*h;
                // The capsule/backpack has a soft keep-out around the axis.
                var offset=env.FromHull(next);
                offset-=up*math.dot(offset,up);
                if(math.lengthsq(offset)<1.32*1.32)
                    next+=(math.lengthsq(offset)<1e-10?env.Out:math.normalize(offset))*(1.32-math.length(offset));
                double gap=env.Gap(next,out bool wet);
                if(gap<-.28)
                {
                    velocity=up*math.min(0,math.dot(velocity,up));
                    break;
                }
                if(mode!=SuitMode.Jump && gap>.32)Set(SuitMode.Jump);
                if(mode!=SuitMode.Jump || gap<=0)
                {
                    next-=math.normalize(next)*gap;
                    if(mode==SuitMode.Jump)
                    {
                        touchdown=last;
                        velocity-=up*math.dot(velocity,up);
                    }
                    var on=wet?SuitMode.Swim:SuitMode.Walk;
                    if(on!=mode)Set(on);
                    stride+=math.distance(next,boots)/(wet?.618:low?.39:sprint?.77:.49);
                }
                boots=next;
                up=math.normalize(boots);
            }
        }
        public const double PushAcceleration=1.25,HandrailSpeed=1.95;

        // An unpowered astronaut follows their own osculating trajectory.
        // Tether reactions and thrust are applied relative to the moving hatch.
        // The small astronaut mass and line are not fed back into the stack.
        void Orbit(in SuitEnvironment env,double3 view,SuitInput input,double dt)
        {
            var outboard=SuitEnvironment.Tangent(view,env.Up);
            var command=Limit(outboard*input.Z+math.cross(env.Up,outboard)*input.X+env.Up*input.Y,1);
            if(math.abs(input.X)+math.abs(input.Z)>1e-5)
                forward=SuitEnvironment.Tangent(command,env.Up);
            else forward=SuitEnvironment.Tangent(forward,env.Up);
            thrust=braking=false;
            var acceleration=GravityField.Relative(env.World.Body,env.Cabin);
            for(double left=dt;left>1e-9;left-=Step)
            {
                double h=math.min(left,Step);
                // Current ship state is at t+dt, so project the port back by the
                // unsimulated fraction of the interval when testing the cable.
                double ahead=left-h;
                var earlier=env.DoorVelocity(boots)-acceleration*left;
                var back=env.Velocity*ahead-acceleration*(.5*ahead*ahead);
                var anchor=env.AtPort-back-math.cross(env.Spin,env.AtPort-env.Cabin)*ahead;
                if(mode==SuitMode.Reel)
                {
                    // A winch can bring the user back even with an empty pack.
                    var local=boots+earlier*h+acceleration*(.5*h*h);
                    // Guide around the pressure vessel instead of pulling
                    // through it or getting stuck on its opposite side.
                    var radial=local-(env.Cabin-back);
                    radial-=env.Axis*math.dot(radial,env.Axis);
                    var goal=anchor;
                    if(math.lengthsq(radial)<1e-10)radial=-env.Out;
                    var n=math.normalize(radial);
                    if(math.dot(n,env.Out)<.91)
                    {
                        double arc=math.dot(n,env.Side)<0?.52:-.52;
                        var turn=n*math.cos(arc)+math.cross(env.Up,n)*math.sin(arc);
                        goal=anchor-env.Out*math.dot(env.AtPort-env.Cabin,env.Out)+turn*1.72;
                    }
                    var displacement=Limit(goal-local,h*HandrailSpeed);
                    boots=local+displacement;
                    velocity=earlier+acceleration*h+displacement/h;
                    forward=-env.Out;
                }
                else
                {
                    if(propellant>0)
                    {
                        var dv=input.Brake?Limit(earlier-velocity,PushAcceleration*h):command*(PushAcceleration*h);
                        dv=Limit(dv,propellant);
                        propellant=math.max(0,propellant-math.length(dv));
                        velocity+=dv;
                        if(math.lengthsq(dv)>1e-18)
                        {
                            thrust=!input.Brake;
                            braking=input.Brake;
                        }
                    }
                    var step=OrbitStep.Verlet(new Cartesian(boots,velocity),h,env.World.Body);
                    boots=step.Position;
                    velocity=step.Velocity;
                }
                var surfaceSpeed=env.DoorVelocity(boots+back)-acceleration*ahead;
                var push=env.FromHull(boots+back);
                if(math.lengthsq(push)<1.17*1.17)
                {
                    var perpendicular=math.lengthsq(push)<1e-12?env.Out:math.normalize(push);
                    boots+=perpendicular*(1.17-math.length(push));
                    velocity-=perpendicular*math.min(0,math.dot(velocity-surfaceSpeed,perpendicular));
                }
                var line=boots-anchor;
                if(math.lengthsq(line)>Cable*Cable)
                {
                    var n=math.normalize(line);
                    boots=anchor+n*Cable;
                    velocity-=n*math.max(0,math.dot(velocity-surfaceSpeed,n));
                }
                if(mode!=SuitMode.Reel || math.lengthsq(line)>.17*.17)continue;
                boots=env.AtPort;
                forward=env.Out;
                velocity=env.DoorVelocity(boots);
                Set(SuitMode.Rail);
                return;
            }
        }
    }
}

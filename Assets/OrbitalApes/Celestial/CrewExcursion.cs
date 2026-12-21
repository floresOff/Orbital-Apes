using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum SuitMode
    {
        Cabin, Open, Egress, Descend, Walk, Jump, Swim, Ascend, Board, Close,
        Rail, Launch, Free, Reel, StepOff, Approach
    }

    public enum FieldTask { None, Observe, Sample, Flag, Wave, Salute, Link, Stow, Strata, Habitat }

    // One excursion, tied to the accepted flight time. The skin, camera and input
    // are consumers of this state. No Transform, FixedUpdate or PhysX dependency.
    [Serializable]
    public sealed partial class CrewExcursion
    {
        public const double Cable=32,Pack=24,Charge=36,Step=.02;
        public const double EgressDuration=34d/24,JumpSpeed=2.65;
        public const double WalkSpeed=.49/.75,RunSpeed=.77*24/13,CreepSpeed=.39;
        public const double StairSpeed=1.65;
        public double3 boots,velocity,forward;
        public SuitMode mode;
        public FieldTask task;
        public double last,age,stride,energy,propellant,timer,touchdown;
        public bool space,lamp,sprint,low,thrust,braking;
        public string inscription;

        public bool Outside=>mode!=SuitMode.Cabin;
        public bool OnDeck=>mode is SuitMode.Walk or SuitMode.Swim;
        public bool AtHatch=>mode==SuitMode.Rail;
        public bool Floating=>mode==SuitMode.Free;
        public bool HandsFree=>(OnDeck || Floating || AtHatch) && task==FieldTask.None;
        public bool CanWalk=>OnDeck && task==FieldTask.None;
        public double Speed(in SuitEnvironment env)=>math.length(space?velocity-env.DoorVelocity(boots):velocity);
        public double Distance(in SuitEnvironment env)=>math.distance(boots,space?env.AtPort:env.LadderEnd(out _));
        public bool CanBoard(in SuitEnvironment env)=>HandsFree && (AtHatch ||
            OnDeck && Distance(env)<=1.5 || Floating && Distance(env)<=1.1 && Speed(env)<1.2);

        public static CrewExcursion Begin(in SuitEnvironment env,double elapsed,bool lit)
        {
            return new CrewExcursion{space=env.Space,boots=env.Seat,forward=env.Out,last=elapsed,
                velocity=env.DoorVelocity(env.Seat),mode=SuitMode.Open,energy=Charge,propellant=Pack,
                lamp=lit,touchdown=-1};
        }

        void Set(SuitMode next)
        {
            age=stride=0;
            sprint=low=braking=thrust=false;
            mode=next;
        }

        public bool Valid(in SuitEnvironment env,double elapsed,bool open)
        {
            if(!Outside || space!=env.Space || (uint)mode>(uint)SuitMode.Approach ||
               (uint)task>(uint)FieldTask.Habitat || open!=(mode!=SuitMode.Close) ||
               !math.all(math.isfinite(boots)) || !math.all(math.isfinite(velocity)) ||
               !(math.abs(1-math.lengthsq(forward))<.003 && energy>=0 && energy<=Charge &&
                 propellant>=0 && propellant<=Pack && age>=0 && age<1e10 && stride>=0 && stride<1e12 &&
                 math.abs(last-elapsed)<.00001 && touchdown>=-1 && touchdown<=last &&
                 timer>=0 && timer<=Duration(task)))return false;
            if(task==FieldTask.Flag && (string.IsNullOrWhiteSpace(inscription) || inscription.Length>32) ||
               task!=FieldTask.None && !(OnDeck || Floating || AtHatch) ||
               GroundWork(task) && !OnDeck || (task==FieldTask.Flag || task==FieldTask.Stow) && mode!=SuitMode.Walk)
                return false;
            if(space)
                return !(mode is SuitMode.Walk or SuitMode.Jump or SuitMode.Swim or SuitMode.Ascend or SuitMode.Descend or SuitMode.StepOff or SuitMode.Approach) &&
                    Distance(env)<Cable+.005 && Speed(env)<220;
            if(mode is SuitMode.Rail or SuitMode.Launch or SuitMode.Free or SuitMode.Reel || Speed(env)>96)return false;
            if(OnDeck || mode is SuitMode.Jump or SuitMode.StepOff or SuitMode.Approach)
            {
                if(math.abs(math.length(boots)-env.Radius)>2.0e4)return false;
                var gap=env.Gap(boots,out _);
                return gap>=-.01 && gap<=(mode==SuitMode.Jump?250:.01);
            }
            return math.distance(boots,env.Cabin)<math.distance(env.LadderEnd(out _),env.Cabin)+2;
        }

        public bool Board(in SuitEnvironment env)
        {
            if(!CanBoard(env))return false;
            if(space)
            {
                boots=env.AtPort;
                velocity=env.DoorVelocity(boots);
            }
            Set(space?SuitMode.Board:SuitMode.Approach);
            return true;
        }

        public bool Jump(in SuitEnvironment env)
        {
            if(!HandsFree)return false;
            if(AtHatch){Set(SuitMode.Launch);return true;}
            if(mode!=SuitMode.Walk)return false;
            velocity+=math.normalize(boots)*JumpSpeed;
            Set(SuitMode.Jump);
            return true;
        }

        public bool Recall()
        {
            if(!Floating || task!=FieldTask.None)return false;
            Set(SuitMode.Reel);
            return true;
        }

        static bool GroundWork(FieldTask action)=>action is FieldTask.Sample or FieldTask.Strata or FieldTask.Habitat;
        public static Specialty Required(FieldTask action)=>action switch{
            FieldTask.Strata=>Specialty.Geologist,FieldTask.Habitat=>Specialty.Biologist,_=>0};

        public static double Duration(FieldTask action)=>action switch
        {
            FieldTask.Sample or FieldTask.Strata=>65d/24,FieldTask.Observe or FieldTask.Habitat=>62d/24,FieldTask.Flag=>54d/24,
            FieldTask.Wave=>45d/24,FieldTask.Salute=>39d/24,FieldTask.Link or FieldTask.Stow=>46d/24,
            _=>0
        };

        public static double Cost(FieldTask action)=>action switch
        {
            FieldTask.Strata=>Cost(FieldTask.Sample)+Cost(FieldTask.Observe),
            FieldTask.Habitat=>2*Cost(FieldTask.Observe),
            FieldTask.Observe=>.16,FieldTask.Sample=>Experiment.For(ModuleKind.Sampler).Joules/3600d,FieldTask.Link=>.003,_=>0
        };

        public bool BeginTask(FieldTask next,string label=null)
        {
            if(!HandsFree || Duration(next)==0 || Cost(next)>energy ||
               GroundWork(next) && !OnDeck || (next is FieldTask.Flag or FieldTask.Stow) && mode!=SuitMode.Walk)
                return false;
            if(next==FieldTask.Flag && (string.IsNullOrWhiteSpace(label) || label.Length>32))return false;
            energy-=Cost(next);
            task=next;
            inscription=next==FieldTask.Flag?label.Trim():null;
            timer=0;
            return true;
        }

        public FieldTask Advance(in SuitEnvironment env,double elapsed,float hatch,double3 view,SuitInput input)
        {
            double dt=elapsed-last;
            if(!Outside || dt<=0)return FieldTask.None;
            if(env.Space!=space || !math.isfinite(dt) || dt>4.0001)throw new ArgumentOutOfRangeException(nameof(elapsed));
            last=elapsed;
            age+=dt;
            energy=math.max(0,energy-dt*(lamp?6.0:1.0)/3600);
            if(energy<=0)lamp=false;
            var completed=FieldTask.None;
            if(task!=FieldTask.None)
            {
                timer+=dt;
                input=default;
                if(timer>=Duration(task))
                {
                    completed=task;
                    task=FieldTask.None;
                    timer=0;
                }
            }

            // The moving door is evaluated exactly at the ship's accepted instant.
            switch(mode)
            {
                case SuitMode.Open:
                case SuitMode.Close:
                    boots=env.Seat;forward=env.Out;
                    if(mode==SuitMode.Open && hatch>=.999f)Set(SuitMode.Egress);
                    if(mode==SuitMode.Close && hatch<=.001f)Set(SuitMode.Cabin);
                    break;
                case SuitMode.Egress:
                case SuitMode.Board:
                    bool leaving=mode==SuitMode.Egress;
                    double f=math.smoothstep(0d,1d,age/EgressDuration);
                    boots=math.lerp(env.Seat,space?env.AtPort:env.LadderTop,leaving?f:1-f);
                    forward=env.Out;
                    if(age>=EgressDuration)Set(!leaving?SuitMode.Close:space?SuitMode.Rail:SuitMode.Descend);
                    break;
                case SuitMode.StepOff:
                case SuitMode.Approach:
                    AlignAtFoot(env,dt);
                    return completed;
                case SuitMode.Descend:
                case SuitMode.Ascend:
                    Climb(env,dt);
                    return completed;
                case SuitMode.Rail:
                    boots=env.AtPort;
                    forward=env.Out;
                    break;
                case SuitMode.Launch:
                    boots=env.AtPort+env.Out*.42*math.saturate(age*1.6);
                    forward=env.Out;
                    if(age>=.625)
                    {
                        velocity=env.DoorVelocity(boots)+env.Out*.7;
                        Set(SuitMode.Free);
                        return completed;
                    }
                    break;
                case SuitMode.Reel:
                case SuitMode.Free:
                    Orbit(env,view,input,dt);
                    return completed;
                case SuitMode.Walk:
                case SuitMode.Swim:
                case SuitMode.Jump:
                    Walk(env,view,input,dt);
                    return completed;
            }
            velocity=env.DoorVelocity(boots);
            return completed;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // A stage describes the entire retained vehicle until the next cut. Only
    // The active fuel circuits are resolved separately for each command.
    public sealed class VehicleStage
    {
        // Parts retains the authored graph for command rows, fuel and science.
        // Installed adds the physical panels still bolted to each base.
        public readonly IReadOnlyList<VehiclePart> Parts,Installed;
        public readonly IReadOnlyList<FairingProfile> Covers;
        public readonly bool ShellOnly;
        readonly HashSet<int> firing;
        public bool Opens(int deck)=>firing!=null && firing.Contains(deck);
        public bool Enclosed(int id)
        {
            for(int i=0;i<Covers.Count;i++)if(Covers[i].Covers(id))return true;
            return false;
        }
        public FairingProfile Shroud(int id)
        {
            for(int i=0;i<Covers.Count;i++)if(Covers[i].Deck.id==id)return Covers[i];
            return null;
        }
        public readonly IReadOnlyList<VehiclePart> Engines;
        public readonly int ReturnRack;
        public readonly LandingKit Landing;
        internal IReadOnlyList<VehiclePart> FinalBus;
        // A probe never "returns" a Q1 automatically. Data on the surviving
        // satellite is secure across staging but still needs a downlink.
        public bool StaysAboard(VehiclePart p)=>FinalBus==null?IsReturned(p):FinalBus.Contains(p);
        public bool IsReturned(VehiclePart p)=>p.Spec.Returns || ReturnRack!=0 && p.parent==ReturnRack;
        public readonly RocketEngine Engine;
        public readonly int Separator,EnterRow,BurnRow,ExitRow;
        public bool WaitForIgnition=>BurnRow>EnterRow;
        public readonly bool Crossfeed,CanTransfer;
        internal readonly VehiclePart[] Tanks;
        internal readonly double DryMass,DryFirst,DrySide,DryRoll;
        public readonly bool Automatic,Radial;
        public readonly double Capacity,Base,Height,PodCentre,Area,Pivot;
        public readonly Vector3 AxisOrigin;
        public readonly Airframe Shape;
        readonly HashSet<int> feed;
        readonly double fixedMass,first,transverse,axial;
        public double DeltaV(double fuel,double pressure=0)=>
            Engine.Isp(pressure)*RocketEngine.Standard*math.log(1+fuel/fixedMass);

        internal readonly bool Flexible;
        public bool Passive=>Engines.Count==0;

        internal VehicleStage(List<VehiclePart> retained,List<VehiclePart> active,VehiclePart cabin,VehiclePart cut,
            List<VehiclePart> engines,int enterRow,int burnRow,int exitRow,bool flexible=false,
            FairingProfile[] covers=null,HashSet<int> opening=null)
        {
            Flexible=flexible;
            Radial=cut?.kind==ModuleKind.Radial;
            Separator=cut?.id??0;
            Automatic=cut!=null && StageSequence.IsCut(cut) && active.Where(StageSequence.IsCut).All(p=>p.automatic);
            Parts=retained.AsReadOnly();
            firing=opening;
            ShellOnly=opening?.Count>0 && active.Count==0;
            Covers=covers??Array.Empty<FairingProfile>();
            Installed=Covers.Count==0?Parts:retained.Concat(Covers.SelectMany(p=>p.Leaves)).ToList().AsReadOnly();
            EnterRow=enterRow;BurnRow=burnRow;ExitRow=exitRow;
            CanTransfer=Radial && !cut.isolated;
            Crossfeed=CanTransfer && engines.Exists(p=>!active.Contains(p));
            Tanks=retained.FindAll(p=>p.Spec.Capacity>0).ToArray();
            Engines=engines.AsReadOnly();
            if(!Flexible && Passive) throw new FormatException("Добавь двигатель на ступень");
            Base=retained.Min(p=>p.Bottom.y);
            Height=retained.Max(p=>p.Top.y)-Base;
            foreach(var skin in Covers)
                Height=math.max(Height,skin.Deck.Top.y+skin.Height*skin.Deck.Axis.y-Base);
            AxisOrigin=new Vector3(cabin.position.x,(float)Base,cabin.position.z);
            // The one-seat C1 carries its stores low in the service floor.
            // Return geometry and contact points share this mass datum.
            ReturnRack=retained.Find(p=>p.kind==ModuleKind.Sampler)?.id??0;
            var pod=retained.FindAll(IsReturned);
            PodCentre=pod.Count==0?cabin.position.y-Base:pod.Sum(p=>p.Spec.Dry*(p.position.y-Base+p.Spec.CentreOffset))/pod.Sum(p=>p.Spec.Dry);
            Landing=new LandingKit(cabin,retained,AxisOrigin+Vector3.up*(float)PodCentre);
            double flow=0,vacuum=0,sea=0;
            Vector3 thrust=default;
            foreach(var p in engines)
            {
                var e=p.Spec.Engine;
                double rate=e.Flow*p.ThrustFraction;
                flow+=rate;vacuum+=e.VacuumIsp*rate;sea+=e.SeaIsp*rate;
                thrust+=(p.position-AxisOrigin)*(float)(rate*e.SeaIsp);
                // A booster may sit higher than the core. Only hardware in
                // the exhaust column obstructs the nozzle.
                if(!Flexible && retained.Exists(q=>q!=p && q.Top.y<=p.Bottom.y+.005f &&
                    Vector2.Distance(new Vector2(q.position.x,q.position.z),new Vector2(p.position.x,p.position.z))
                        <p.Spec.Radius+q.Spec.Radius-.005f))
                    throw new FormatException("Освободи пространство под соплом "+p.Spec.Code);
            }
            if(!Passive)
            {
                thrust/=(float)sea;
                if(!Flexible && math.length(new float2(thrust.x,thrust.z))>.004f) throw new FormatException("Смести тягу на ось");
                Pivot=thrust.y*.65;
                var master=engines[0].Spec.Engine;
                Engine=new RocketEngine(vacuum/flow,sea/flow,flow,master.Minimum,master.Rise,master.Fall,master.Gimbal,true);
            }
            feed=new HashSet<int>(active.Where(p=>p.Spec.Capacity>0).Select(p=>p.id));
            // The projected area is the union of coaxial stacks. Overlap between
            // different stacks is forbidden by the flight envelope below.
            var columns=new List<(Vector2 point,float radius)>();
            Vector2 dryBalance=default,fuelBalance=default;
            foreach(var p in retained)
            {
                var offset=p.position-AxisOrigin;
                var radial=new Vector2(offset.x,offset.z);
                double r=p.Spec.Radius,h=p.Spec.Height;
                double lateral=radial.sqrMagnitude;
                if(!Enclosed(p.id))
                {
                    float reach=Shroud(p.id)?.Radius??(float)r;
                    int col=columns.FindIndex(c=>(c.point-radial).sqrMagnitude<.000025f);
                    if(col<0)columns.Add((radial,reach));
                    else if(reach>columns[col].radius)columns[col]=(radial,reach);
                }
                offset.y+=p.Spec.CentreOffset;
                double kg=p.Spec.Dry;
                if(feed.Contains(p.id))
                {
                    Capacity+=p.Fuel;
                    fuelBalance+=radial*(float)p.Fuel;
                }
                else if(p.Fuel>0)
                {
                    // A partly filled upper tank is already bottom-loaded before
                    // ignition. Use the same column at both sides of the cut.
                    double wet=p.Fuel;
                    var m=FuelMoments(p,wet);
                    fixedMass+=wet;
                    dryBalance+=radial*(float)wet;
                    first+=m.first;transverse+=m.side;axial+=m.roll;
                }
                DryMass+=kg;
                DryFirst+=kg*offset.y;
                DrySide+=kg*((3*r*r+h*h)/12+offset.y*offset.y+.5*lateral);
                DryRoll+=kg*(.5*r*r+lateral);
                fixedMass+=kg;
                dryBalance+=radial*(float)kg;
                first+=kg*offset.y;
                transverse+=kg*((3*r*r+h*h)/12+offset.y*offset.y+.5*lateral);
                axial+=kg*(.5*r*r+lateral);
            }
            foreach(var cover in Covers)
            {
                var displacement=cover.Deck.Top+cover.Deck.Axis*cover.Centre-AxisOrigin;
                double kg=cover.Mass;
                var radial=new Vector2(displacement.x,displacement.z);
                double y=displacement.y;
                // Thin wall approximation for moments of inertia.
                double r2=cover.Radius*cover.Radius+radial.sqrMagnitude;
                double side=kg*(.5*r2+cover.Height*cover.Height/12+y*y);
                DryMass+=kg;DryFirst+=kg*y;DrySide+=side;DryRoll+=kg*r2;
                fixedMass+=kg;first+=kg*y;transverse+=side;axial+=kg*r2;
                dryBalance+=radial*(float)kg;
            }
            if(!Flexible && Capacity<=0)throw new FormatException("Добавь заправленный бак на ступень");
            if(!Flexible && (dryBalance.magnitude/fixedMass>.005 || fuelBalance.magnitude/Capacity>.005))
                throw new FormatException("Уравновесь детали   ·   X для пары");
            foreach(var c in columns) Area+=Math.PI*c.radius*c.radius;
            // Projected-area weighted drag penalty on open radial tank ends.
            double open=0;
            foreach(var tank in retained)
                if(tank.Spec.Capacity>0 && !Enclosed(tank.id) && !retained.Exists(p=>p!=tank && (p.Bottom-tank.Top).sqrMagnitude<.000025f))
                    open+=Math.PI*tank.Spec.Radius*tank.Spec.Radius;
            double drag=.42+.28*open/Area;
            foreach(var shell in Covers)
            {
                if(shell.Tight || shell.Cargo.Count==0)continue;
                double slenderness=shell.Height/(2*shell.Radius);
                var share=math.saturate(math.PI*shell.Radius*shell.Radius/Area);
                drag-=share*math.lerp(.035,.135,math.saturate(slenderness/2.5));
            }
            Shape=new Airframe(AirShape.Cylinder,Area,.55,MassAt(Capacity).Side,Skin.Ceramic,
                dragScale:math.max(.28,drag),pressureCentre:new double3(0,0,Height*.22));
        }

        internal (double first,double side,double roll) FuelMoments(VehiclePart p,double kg)
        {
            double h=p.Spec.Height*kg/p.Spec.Capacity;
            double y=p.Bottom.y-Base+h*.5;
            double r=.9*p.Spec.Radius;
            var arm=p.position-AxisOrigin;
            double d2=arm.x*arm.x+arm.z*arm.z;
            return (y*kg,kg*((3*r*r+h*h)/12+y*y+.5*d2),kg*(.5*r*r+d2));
        }
        public MassProperties MassAt(double fuel)
        {
            if(!(fuel>=0 && fuel<=Capacity+.000001))throw new ArgumentOutOfRangeException(nameof(fuel));
            double total=fixedMass+fuel,moment=first,side=transverse,roll=axial;
            // Each active tank empties proportionally. Reuse the dry stack moments.
            for(int i=0;i<Parts.Count;i++)
            {
                var p=Parts[i];
                if(!feed.Contains(p.id) || Capacity<=0)continue;
                double kg=p.Fuel*fuel/Capacity;
                var m=FuelMoments(p,kg);
                moment+=m.first;side+=m.side;roll+=m.roll;
            }
            double centre=moment/total;
            return new MassProperties(total,centre,side-total*centre*centre,roll);
        }
    }

    public sealed partial class VehiclePlan
    {
        public readonly string Blueprint;
        public readonly StageSequence Sequence;
        public readonly int PodRow,CanopyRow;
        internal readonly Dictionary<int,int> TankBank=new();
        internal readonly List<FuelCircuit> Circuits=new();
        public readonly PropellantInterval InitialFeed;
        public bool Crewed=>Stages[0].Parts.Any(p=>p.kind==ModuleKind.Cabin);
        public bool SeparateCanopy=>PodRow>=0 && CanopyRow>PodRow;
        public readonly double Ablator,ReturnKit;
        public readonly IReadOnlyList<VehicleStage> Stages;
        public readonly IReadOnlyList<StageBudget> Budgets;
        public readonly double DeltaV;
        public double LaunchTwr=>InitialFeed.Engines.Count==0?0:
            InitialFeed.Engine.Thrust(101325,1)/(InitialFeed.MassAt(InitialFeed.Capacity).Mass*9.4);

        readonly ActionDeck defaultActions;
        public ActionDeck NewActions()=>defaultActions.Copy();

        VehiclePlan(string blueprint,List<VehicleStage> stages,StageSequence sequence,int podRow,int canopyRow,ActionDeck actions)
        {
            Blueprint=blueprint;Stages=stages.AsReadOnly();
            defaultActions=actions;
            Sequence=sequence;PodRow=podRow;CanopyRow=canopyRow;
            if(podRow<0)foreach(var stage in stages)stage.FinalBus=stages[^1].Parts;
            for(int i=0;i<stages.Count;i++)FuelCircuit.Build(this,i);
            InitialFeed=PropellantInterval.Begin(this,0,stages[0].EnterRow);
            Budgets=Forecast(0,default);
            DeltaV=Budgets.Sum(b=>b.Vacuum);
            ReturnKit=stages[0].Parts.Where(p=>stages[0].IsReturned(p) && (p.Spec.Equipment || p.kind==ModuleKind.LandingLeg)).Sum(p=>p.Spec.Dry);
            Ablator=stages[0].Parts.FirstOrDefault(p=>p.kind==ModuleKind.Shield)?.Spec.Dry??0;
        }

        // Project a candidate order from current inventories by tank ID.
        // Neither the running flight nor the as-built budget is modified.
        public IReadOnlyList<StageBudget> Forecast(int first,MotorState ledger)
        {
            if((uint)first>=Stages.Count || first>0 && ledger.Feed==null)throw new ArgumentOutOfRangeException(nameof(first));
            var budgets=new List<StageBudget>();
            for(int i=first;i<Stages.Count;i++)budgets.Add(new StageBudget(this,i,ref ledger));
            return budgets.AsReadOnly();
        }

        public static bool TryCompile(VehicleDrawing drawing,out VehiclePlan plan,out string error)
        {
            return TryCompile(drawing,out plan,out error,out _);
        }

        public static bool TryCompile(VehicleDrawing drawing,out VehiclePlan plan,out string error,out int row)
        {
            plan=null;row=-1;
            try
            {
                plan=Compile(drawing);
                error=null;return true;
            }
            catch(FormatException e){error=e.Message;if(e is StageConfigurationError bad)row=bad.Row;return false;}
        }

        static float Distance(VehiclePart p,VehiclePart q)
        {
            var v=p.position-q.position;
            return Mathf.Sqrt(v.x*v.x+v.z*v.z);
        }

        public static VehiclePlan Compile(VehicleDrawing source)
        {
            if(source?.parts!=null && source.parts.Exists(FairingProfile.IsBase))return Prepare(source);
            string json=source.Encode();
            var d=VehicleDrawing.Decode(json);
            var all=d.parts;
            if(all.Count==0)throw new FormatException("Начни с кабины");
            if(all.Count(p=>p.parent==0)!=1)throw new FormatException("Соедини отдельные сборки");
            if(all.Count(p=>p.kind==ModuleKind.Cabin)!=1) throw new FormatException("Нужна одна кабина");
            var cabin=all.Find(p=>p.kind==ModuleKind.Cabin);
            d.Reroot(cabin.id);
            var kit=all.Find(p=>p.kind==ModuleKind.Sampler);
            if(kit!=null && (all.Count(p=>p.kind==ModuleKind.Sampler)!=1 || kit.parent!=cabin.id ||
                (kit.Bottom-cabin.Top).magnitude>.005f || all.Exists(p=>p.parent==kit.id && p.kind!=ModuleKind.Chute && !kit.Spec.Accepts(p.Spec))))
                throw new FormatException("K1 ставится между кабиной и парашютом");
            var cap=kit??cabin;
            var chute=all.Find(p=>p.kind==ModuleKind.Chute);
            if(chute==null || all.Count(p=>p.kind==ModuleKind.Chute)!=1 || chute.parent!=cap.id ||
                (chute.Bottom-cap.Top).magnitude>.005f || all.Exists(p=>p.parent==chute.id))
                throw new FormatException("Парашют ставится сверху кабины");
            var shield=all.Find(p=>p.kind==ModuleKind.Shield);
            if(shield!=null && (all.Count(p=>p.kind==ModuleKind.Shield)!=1 ||
                shield.parent!=cabin.id || (shield.Top-cabin.Bottom).magnitude>.005f ||
                all.Exists(p=>p.parent==shield.id && (p.Top-shield.Bottom).magnitude>.005f)))
                throw new FormatException("H1 ставится под кабиной");
            if(all.Count(p=>p.kind==ModuleKind.LandingLeg)>LandingKit.Limit)throw new FormatException("На C1 до 12 опор G2");
            if(d.Bounds().size.y>110)throw new FormatException("Высота больше 110 м");
            for(int i=0;i<all.Count;i++)
            {
                var p=all[i];
                if(p.Axis.y<.999999f)throw new FormatException("Для старта выровняй оси вертикально");
                if(Distance(p,cabin)+p.Spec.Radius>5.5)throw new FormatException("Выход за край стола");
                if(p!=chute && p!=cabin && p!=kit && p.kind!=ModuleKind.LandingLeg && p.parent!=kit?.id && p.Top.y>cabin.Bottom.y+.005f)
                    throw new FormatException("Освободи зону отделения кабины");
                if(p.parent!=0)
                {
                    var q=d.Find(p.parent);
                    bool axial=(p.Top-q.Bottom).magnitude<=.005f;
                    bool lateral=math.abs(Distance(p,q)-p.Spec.Radius-q.Spec.Radius)<.005 &&
                        math.min(p.Top.y,q.Top.y)-math.max(p.Bottom.y,q.Bottom.y)>.05;
                    if(p.Spec.SkinMount)
                    {
                        if(p.kind==ModuleKind.LandingLeg && (q!=cabin || Math.Abs(p.position.y-cabin.position.y-LandingKit.Band)>.005))
                            throw new FormatException("Поставь G2 на нижний пояс C1");
                        if(q==kit && (p.Top.y>kit.Top.y+.005 || p.Bottom.y<kit.Bottom.y-.005))
                            throw new FormatException("Сдвинь прибор к середине K1");
                        if(!lateral || !q.Spec.Accepts(p.Spec) || all.Exists(v=>v.parent==p.id) ||
                            Math.Abs(p.position.y-q.position.y)>q.Spec.Height*.5+.005 ||
                            Vector3.Dot(p.rotation*Vector3.right,Vector3.ProjectOnPlane(
                                p.position-q.position,q.Axis).normalized)<.9999f)
                            throw new FormatException(p.Spec.Code+" ставится снаружи бака или фермы");
                    }
                    if(p.kind==ModuleKind.Radial)
                    {
                        if(!lateral || q.Spec.Capacity==0 || all.Count(v=>v.parent==p.id)!=1)
                            throw new FormatException("На D2 сбоку нужен бак");
                    }
                    if(q.kind==ModuleKind.Radial)
                    {
                        var direction=q.rotation*Vector3.right;
                        if(!lateral || p.Spec.Capacity==0 ||
                           Vector3.ProjectOnPlane(p.position-q.position,q.Axis).sqrMagnitude<.000025f ||
                           Vector3.Dot(direction,Vector3.ProjectOnPlane(p.position-q.position,q.Axis).normalized)<.99999f ||
                           Vector3.Dot(direction,Vector3.ProjectOnPlane(q.position-d.Find(q.parent).position,q.Axis).normalized)<.99999f)
                            throw new FormatException("Бак ставится снаружи D2");
                    }
                    if(p.kind==ModuleKind.Nose)
                    {
                        if(q.Spec.Capacity==0 || (p.Bottom-q.Top).magnitude>.005f || all.Exists(v=>v.parent==p.id))
                            throw new FormatException("Обтекатель ставится на бак");
                    }
                    else if(p!=chute && p!=kit && !axial && (!lateral || p.Spec.Equipment && !p.Spec.SkinMount || p.kind is ModuleKind.Truss or ModuleKind.Rack))throw new FormatException("Разрыв крепления "+p.Spec.Code);
                    if(p.kind==ModuleKind.Decoupler || q.kind==ModuleKind.Decoupler)
                    {
                        if(!axial || Distance(p,cabin)>.005f || p.kind==q.kind)
                            throw new FormatException("Разделитель ставится на оси между ступенями");
                    }
                    if(q.Spec.Motor && p.kind!=ModuleKind.Decoupler)
                        throw new FormatException("Под соплом нужен разделитель");
                }
                for(int j=0;j<i;j++)
                {
                    var other=all[j];
                    if(Distance(p,other)<p.Spec.Radius+other.Spec.Radius-.005f &&
                        math.min(p.Top.y,other.Top.y)-math.max(p.Bottom.y,other.Bottom.y)>.005f)
                        throw new FormatException("Пересечение "+p.Spec.Code+" и "+other.Spec.Code);
                }
            }

            var sequence=new StageSequence(d);
            int podRow=sequence.At(cabin.id),canopyRow=sequence.At(chute.id);
            if(canopyRow<podRow)throw new StageConfigurationError(canopyRow,"P1 включается с кабиной или позже");
            var stages=new List<VehicleStage>();
            var current=all;
            int gate=sequence.First;
            void Segment(List<VehiclePart> active,VehiclePart cut)
            {
                var engines=active.FindAll(p=>p.Spec.Motor);
                if(engines.Count==0)throw new FormatException("Добавь двигатель на ступень");
                int exit=cut==null?podRow:sequence.At(cut.id);
                if(exit<=gate)
                    throw new StageConfigurationError(exit,"Проверь порядок разделителей");
                foreach(var engine in engines)
                {
                    int fire=sequence.At(engine.id);
                    if(fire>=exit)
                        throw new StageConfigurationError(fire,"Зажги "+engine.Spec.Code+" до отделения");
                }
                var firing=current.FindAll(p=>p.Spec.Motor && sequence.At(p.id)<exit);
                int row=Math.Max(gate,firing.Min(p=>sequence.At(p.id)));
                if(stages.Count==0 && row!=gate)
                    throw new StageConfigurationError(gate,"Сначала включи двигатели");
                foreach(var p in firing)
                    if(current.Exists(q=>q!=p && q.Top.y<=p.Bottom.y+.005f &&
                        Distance(p,q)<p.Spec.Radius+q.Spec.Radius-.005f))
                        throw new StageConfigurationError(sequence.At(p.id),"Сопло "+p.Spec.Code+" перекрыто");
                stages.Add(new VehicleStage(current,active,cabin,cut,
                    firing.FindAll(p=>sequence.At(p.id)<=row),gate,row,exit));
                gate=exit;
            }

            void PeelBoosters(List<VehiclePart> segment,VehiclePart axis=null)
            {
                var groups=segment.Where(p=>p.kind==ModuleKind.Radial)
                    .GroupBy(p=>sequence.At(p.id)).OrderBy(g=>g.Key);
                foreach(var bank in groups)PeelBank(bank.ToList(),axis);
            }

            void PeelBank(List<VehiclePart> mounts,VehiclePart axis)
            {
                var first=mounts[0];
                if(mounts.Count<2 || mounts.Exists(p=>p.automatic!=first.automatic || p.isolated!=first.isolated ||
                    Distance(d.Find(p.parent),cabin)>.005f))
                    throw new StageConfigurationError(sequence.At(first.id),"Нужны парные D2 в одном режиме");
                var ids=new HashSet<int>();
                foreach(var ring in mounts)
                {
                    var pack=d.Branch(ring.id);
                    if(pack.Count(p=>p.Spec.Motor)!=1 || pack.Count(p=>p.Spec.Capacity>0)==0 ||
                       pack.Exists(p=>p.kind==ModuleKind.Decoupler || p.kind==ModuleKind.Radial && p!=ring))
                        throw new FormatException("На каждом D2 нужны бак и двигатель");
                    foreach(var node in pack)ids.Add(node.id);
                }
                if(axis!=null)
                {
                    int release=sequence.At(axis.id);
                    if(sequence.At(first.id)>release)
                        throw new StageConfigurationError(release,"Сбрось D2 с D1 или раньше");
                    if(sequence.At(first.id)==release)return;
                }
                var drop=current.FindAll(p=>ids.Contains(p.id));
                var keep=current.FindAll(p=>!ids.Contains(p.id));
                Segment(drop,first);
                current=keep;
            }
            foreach(var cut in all.Where(p=>p.kind==ModuleKind.Decoupler).OrderBy(p=>p.position.y))
            {
                var segment=d.Branch(cut.id).FindAll(current.Contains);
                PeelBoosters(segment,cut);
                var drop=segment.FindAll(current.Contains);
                if(drop.Count<2 || !d.Find(cut.parent).Spec.Motor)
                    throw new FormatException("Поставь D1 под двигатель верхней ступени");
                var keep=current.FindAll(p=>!drop.Contains(p));
                if(keep.Min(p=>p.Bottom.y)<drop.Where(p=>Distance(p,cabin)<.005f).Max(p=>p.Top.y)-.005f)
                    throw new FormatException("Боковая деталь пересекает стык");
                Segment(drop,cut);
                current=keep;
            }
            PeelBoosters(current);
            Segment(current,null);
            return new VehiclePlan(json,stages,sequence,podRow,canopyRow,d.actions);
        }
    }
}

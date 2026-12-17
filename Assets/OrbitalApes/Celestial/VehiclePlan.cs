using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // A stage describes the entire retained vehicle until the next cut. Only
    // tanks below that cut feed the active manifold. Upper fuel is payload.
    public sealed class VehicleStage
    {
        public readonly IReadOnlyList<VehiclePart> Parts;
        public readonly IReadOnlyList<VehiclePart> Engines;
        public readonly RocketEngine Engine;
        public readonly int Separator;
        public readonly bool Automatic;
        public readonly double Capacity,Base,Height,PodCentre,Area,Pivot;
        public readonly Vector3 AxisOrigin;
        public readonly Airframe Shape;
        readonly HashSet<int> feed;
        readonly double fixedMass,first,transverse,axial;
        public double DeltaV(double fuel,double pressure=0)=>
            Engine.Isp(pressure)*RocketEngine.Standard*math.log(1+fuel/fixedMass);

        internal VehicleStage(List<VehiclePart> retained,List<VehiclePart> active,VehiclePart cabin,VehiclePart cut)
        {
            Separator=cut?.id??0;Automatic=cut?.automatic??false;
            Parts=retained.AsReadOnly();
            var engines=active.FindAll(p=>p.Spec.Motor);
            Engines=engines.AsReadOnly();
            if(engines.Count==0) throw new FormatException("Добавь двигатель на ступень");
            Base=retained.Min(p=>p.Bottom.y);
            Height=retained.Max(p=>p.Top.y)-Base;
            AxisOrigin=new Vector3(cabin.position.x,(float)Base,cabin.position.z);
            PodCentre=cabin.position.y-Base;
            double flow=0,vacuum=0,sea=0;
            Vector3 thrust=default;
            foreach(var p in engines)
            {
                var e=p.Spec.Engine;
                flow+=e.Flow;vacuum+=e.VacuumIsp*e.Flow;sea+=e.SeaIsp*e.Flow;
                thrust+=(p.position-AxisOrigin)*(float)(e.Flow*e.SeaIsp);
                if(math.abs(p.Bottom.y-Base)>.005) throw new FormatException("Выровняй сопла внизу ступени");
            }
            thrust/=(float)sea;
            if(math.length(new float2(thrust.x,thrust.z))>.004f) throw new FormatException("Смести тягу на ось");
            Pivot=thrust.y*.65;
            var master=engines[0].Spec.Engine;
            Engine=new RocketEngine(vacuum/flow,sea/flow,flow,master.Minimum,master.Rise,master.Fall,master.Gimbal,true);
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
                int col=columns.FindIndex(c=>(c.point-radial).sqrMagnitude<.000025f);
                if(col<0) columns.Add((radial,(float)r));
                else if(r>columns[col].radius)columns[col]=(radial,(float)r);
                double kg=p.Spec.Dry;
                if(feed.Contains(p.id))
                {
                    Capacity+=p.Fuel;
                    fuelBalance+=radial*(float)p.Fuel;
                }
                else kg+=p.Fuel;
                fixedMass+=kg;
                dryBalance+=radial*(float)kg;
                first+=kg*offset.y;
                transverse+=kg*((3*r*r+h*h)/12+offset.y*offset.y+.5*lateral);
                axial+=kg*(.5*r*r+lateral);
            }
            if(Capacity<=0)throw new FormatException("Добавь заправленный бак на ступень");
            if(dryBalance.magnitude/fixedMass>.005 || fuelBalance.magnitude/Capacity>.005)
                throw new FormatException("Уравновесь боковые детали");
            foreach(var c in columns) Area+=Math.PI*c.radius*c.radius;
            Shape=new Airframe(AirShape.Cylinder,Area,.55,MassAt(Capacity).Side,Skin.Ceramic,
                dragScale:.42,pressureCentre:new double3(0,0,Height*.22));
        }

        public MassProperties MassAt(double fuel)
        {
            if(!(fuel>=0 && fuel<=Capacity+.000001))throw new ArgumentOutOfRangeException(nameof(fuel));
            double total=fixedMass+fuel,moment=first,side=transverse,roll=axial;
            // Each active tank empties proportionally. Reuse the dry stack moments.
            for(int i=0;i<Parts.Count;i++)
            {
                var p=Parts[i];
                if(!feed.Contains(p.id))continue;
                double kg=p.Fuel*fuel/Capacity;
                double h=p.Spec.Height*kg/p.Spec.Capacity;
                double y=p.Bottom.y-Base+h*.5;
                double r=.9*p.Spec.Radius;
                var arm=p.position-AxisOrigin;
                double d2=arm.x*arm.x+arm.z*arm.z;
                moment+=y*kg;
                side+=kg*((3*r*r+h*h)/12+y*y+.5*d2);
                roll+=kg*(.5*r*r+d2);
            }
            double centre=moment/total;
            return new MassProperties(total,centre,side-total*centre*centre,roll);
        }
    }

    public sealed class VehiclePlan
    {
        public readonly string Blueprint;
        public readonly double Ablator;
        public readonly IReadOnlyList<VehicleStage> Stages;
        public double DeltaV=>Stages.Sum(s=>s.DeltaV(s.Capacity));
        public double LaunchTwr=>Stages[0].Engine.Thrust(101325,1)/(Stages[0].MassAt(Stages[0].Capacity).Mass*9.4);

        VehiclePlan(string blueprint,List<VehicleStage> stages)
        {
            Blueprint=blueprint;Stages=stages.AsReadOnly();
            Ablator=stages[0].Parts.FirstOrDefault(p=>p.kind==ModuleKind.Shield)?.Spec.Dry??0;
        }

        public static bool TryCompile(VehicleDrawing drawing,out VehiclePlan plan,out string error)
        {
            plan=null;
            try
            {
                plan=Compile(drawing);
                error=null;return true;
            }
            catch(FormatException e){error=e.Message;return false;}
        }

        static float Distance(VehiclePart p,VehiclePart q)
        {
            var v=p.position-q.position;
            return Mathf.Sqrt(v.x*v.x+v.z*v.z);
        }

        public static VehiclePlan Compile(VehicleDrawing source)
        {
            string json=source.Encode();
            var d=VehicleDrawing.Decode(json);
            var all=d.parts;
            if(all.Count==0)throw new FormatException("Начни с кабины");
            if(all.Count(p=>p.parent==0)!=1)throw new FormatException("Соедини отдельные сборки");
            if(all.Count(p=>p.kind==ModuleKind.Cabin)!=1) throw new FormatException("Нужна одна кабина");
            var cabin=all.Find(p=>p.kind==ModuleKind.Cabin);
            d.Reroot(cabin.id);
            var chute=all.Find(p=>p.kind==ModuleKind.Chute);
            if(chute==null || all.Count(p=>p.kind==ModuleKind.Chute)!=1 || chute.parent!=cabin.id ||
                (chute.Bottom-cabin.Top).magnitude>.005f || all.Exists(p=>p.parent==chute.id))
                throw new FormatException("Парашют ставится сверху кабины");
            var shield=all.Find(p=>p.kind==ModuleKind.Shield);
            if(shield!=null && (all.Count(p=>p.kind==ModuleKind.Shield)!=1 ||
                shield.parent!=cabin.id || (shield.Top-cabin.Bottom).magnitude>.005f ||
                all.Exists(p=>p.parent==shield.id && (p.Top-shield.Bottom).magnitude>.005f)))
                throw new FormatException("H1 ставится под кабиной");
            if(d.Bounds().size.y>110)throw new FormatException("Высота больше 110 м");
            for(int i=0;i<all.Count;i++)
            {
                var p=all[i];
                if(p.Axis.y<.999999f)throw new FormatException("Для старта выровняй оси вертикально");
                if(Distance(p,cabin)+p.Spec.Radius>5.5)throw new FormatException("Выход за край стола");
                if(p!=chute && p!=cabin && p.Top.y>cabin.Bottom.y+.005f)
                    throw new FormatException("Освободи зону отделения кабины");
                if(p.parent!=0)
                {
                    var q=d.Find(p.parent);
                    bool axial=(p.Top-q.Bottom).magnitude<=.005f;
                    bool lateral=math.abs(Distance(p,q)-p.Spec.Radius-q.Spec.Radius)<.005 &&
                        math.min(p.Top.y,q.Top.y)-math.max(p.Bottom.y,q.Bottom.y)>.05;
                    if(p!=chute && !axial && !lateral)throw new FormatException("Разрыв крепления "+p.Spec.Code);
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

            var stages=new List<VehicleStage>();
            var current=all;
            foreach(var cut in all.Where(p=>p.kind==ModuleKind.Decoupler).OrderBy(p=>p.position.y))
            {
                var drop=d.Branch(cut.id).FindAll(current.Contains);
                if(drop.Count<2 || !d.Find(cut.parent).Spec.Motor)
                    throw new FormatException("Поставь D1 под двигатель верхней ступени");
                var keep=current.FindAll(p=>!drop.Contains(p));
                if(keep.Min(p=>p.Bottom.y)<drop.Max(p=>p.Top.y)-.005f)
                    throw new FormatException("Боковая деталь пересекает стык");
                stages.Add(new VehicleStage(current,drop,cabin,cut));
                current=keep;
            }
            stages.Add(new VehicleStage(current,current,cabin,null));
            return new VehiclePlan(json,stages);
        }
    }
}

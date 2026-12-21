using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // Stable identifiers are part of the file format. +Y is the assembly axis,
    // part origins are at geometric centres, all positions in metres.
    public enum ModuleKind { Cabin, Chute, TankS, TankL, MotorS, MotorL, Decoupler, Shield, Radial, Nose, Adapter,
        Truss, Rack, Battery, PowerBank, SolarTile, SolarStrip, SolarWing,
        Whip, Dish, DeepDish, Recorder, Gravimeter, Barometer, Thermometer,
        Densimeter, Anemometer, VacuumGauge, Radiometer, Radar, ImpactProbe, Sampler, Telescope, Pyrometer, Magnetometer,
        PanCamera, SurveyCamera, Reflector, Observatory, FlightComputer, Fairing, Spectrograph,
        WorkLamp, Floodlight, Beacon, Searchlight, LandingLeg }
    public enum Mount { Top, Bottom, Side, Free }
    public enum PartSize { XS, S, M, L, XL }

    public sealed class PartSpec
    {
        public readonly ModuleKind Kind;
        public readonly string Name,Code;
        public readonly float Height,Radius;
        // Workshop labels describe the nominal cross-section in metres. They never
        // change joint acceptance, a saved module ID, or a deployable's simulation.
        public PartSize Size=>SizeForDiameter(2*Radius);
        public static PartSize SizeForDiameter(float metres)
        {
            if(!float.IsFinite(metres) || metres<=0)throw new ArgumentOutOfRangeException(nameof(metres));
            if(metres<=.625f)return PartSize.XS;
            if(metres<=1.5f)return PartSize.S;
            if(metres<=2.5f)return PartSize.M;
            return metres<=3.75f?PartSize.L:PartSize.XL;
        }
        public readonly double Dry,Capacity;
        public readonly int Seats;
        public readonly RocketEngine Engine;
        public bool Lamp=>Kind is ModuleKind.WorkLamp or ModuleKind.Floodlight or ModuleKind.Beacon or ModuleKind.Searchlight;
        public bool Equipment=>Kind>=ModuleKind.Battery && Kind<=ModuleKind.FlightComputer || Kind==ModuleKind.Spectrograph || Lamp;
        public bool Control=>Kind is ModuleKind.Cabin or ModuleKind.FlightComputer;
        public bool SkinMount=>Kind==ModuleKind.LandingLeg || Equipment && Kind is not (ModuleKind.PowerBank or ModuleKind.Sampler or
            ModuleKind.Reflector or ModuleKind.Observatory or ModuleKind.FlightComputer or ModuleKind.Spectrograph);
        public bool Instrument=>Equipment && Kind>=ModuleKind.Gravimeter && !Control && !Lamp && Kind!=ModuleKind.Spectrograph;
        public bool RailHost=>Capacity>0 || Kind is ModuleKind.Truss or ModuleKind.Rack or ModuleKind.Sampler or ModuleKind.FlightComputer;
        public bool Accepts(PartSpec device)=>device.Kind==ModuleKind.LandingLeg?Kind==ModuleKind.Cabin:RailHost && device.SkinMount &&
            (Kind!=ModuleKind.Sampler || device.Height<=Height && device.Radius<=.22f);
        public bool Returns=>Kind is ModuleKind.Cabin or ModuleKind.Chute or ModuleKind.Shield or ModuleKind.Sampler or ModuleKind.LandingLeg;
        public bool Motor=>Engine.Flow>0;
        public float CentreOffset=>Kind==ModuleKind.Cabin?-.82f:0;
        internal PartSpec(ModuleKind kind,string code,string name,float height,float radius,double dry,
            double capacity=0,int seats=0,RocketEngine engine=default)
        {
            Kind=kind;Code=code;Name=name;Height=height;Radius=radius;
            Dry=dry;Capacity=capacity;Seats=seats;Engine=engine;
        }

        // C1 structure + P1 = 1232 kg. H1 adds only the consumable entry layer.
        public static readonly IReadOnlyList<PartSpec> All=Array.AsReadOnly(new[]{
            new PartSpec(ModuleKind.Cabin,"C1","Кабина «Заря»",2.5f,1,1142,seats:1),
            new PartSpec(ModuleKind.Chute,"P1","Парашют «Шёлк»",.48f,.55f,90),
            new PartSpec(ModuleKind.TankS,"T4","Малый бак",3.2f,.72f,235,3850),
            new PartSpec(ModuleKind.TankL,"T16","Большой бак",8,1,665,15750),
            new PartSpec(ModuleKind.MotorS,"E9","Двигатель «Искра»",1.65f,.7f,250,
                engine:new RocketEngine(359,315,34,.12,.65,.19,.12,true)),
            new PartSpec(ModuleKind.MotorL,"E46","Двигатель «Зенит»",2.8f,1,900,engine:RocketEngine.R1),
            new PartSpec(ModuleKind.Decoupler,"D1","Разделитель",.42f,1,85),
            new PartSpec(ModuleKind.Shield,"H1","Тепловой щит",.16f,1,18),
            new PartSpec(ModuleKind.Radial,"D2","Боковой разделитель",1.82f,.16f,46),
            new PartSpec(ModuleKind.Nose,"N1","Обтекатель",2.32f,1,62),
            new PartSpec(ModuleKind.Adapter,"A1","Переходник",.86f,1,54),
            new PartSpec(ModuleKind.Truss,"F2","Несущая ферма",1.85f,0.72f,41),
            new PartSpec(ModuleKind.Rack,"F1","Приборная секция",1.25f,1f,29),
            new PartSpec(ModuleKind.Battery,"B1","Батарея",0.54f,0.18f,4),
            new PartSpec(ModuleKind.PowerBank,"B8","Блок батарей",0.39f,0.72f,37),
            new PartSpec(ModuleKind.SolarTile,"S1","Солнечная плитка",0.92f,0.22f,2.4),
            new PartSpec(ModuleKind.SolarStrip,"S3","Солнечная лента",2.32f,0.32f,6.6),
            new PartSpec(ModuleKind.SolarWing,"S8","Крыло «Луч»",1.38f,0.29f,13),
            new PartSpec(ModuleKind.Whip,"A2","Антенна «Стриж»",.68f,0.12f,1.8),
            new PartSpec(ModuleKind.Dish,"A9","Антенна «Волна»",0.8f,0.4f,9.5),
            new PartSpec(ModuleKind.DeepDish,"A30","Зеркало «Даль»",1.3f,0.65f,27),
            new PartSpec(ModuleKind.Recorder,"Q1","Регистратор",0.48f,0.2f,3.8),
            new PartSpec(ModuleKind.Gravimeter,"G1","Гравиметр",0.48f,0.19f,4.2),
            new PartSpec(ModuleKind.Barometer,"M1","Барометр",0.32f,0.14f,1.1),
            new PartSpec(ModuleKind.Thermometer,"M2","Термометр",0.56f,0.105f,0.7),
            new PartSpec(ModuleKind.Densimeter,"M3","Плотномер",0.42f,0.15f,1.5),
            new PartSpec(ModuleKind.Anemometer,"M4","Анемометр",0.62f,0.175f,1.6),
            new PartSpec(ModuleKind.VacuumGauge,"V1","Вакуумметр",0.56f,0.155f,2.2),
            new PartSpec(ModuleKind.Radiometer,"L1","Радиометр",0.43f,0.17f,1.6),
            new PartSpec(ModuleKind.Radar,"H2","Радиовысотомер",0.58f,0.22f,4),
            new PartSpec(ModuleKind.ImpactProbe,"D3","Зонд напора",0.71f,0.12f,1.3),
            new PartSpec(ModuleKind.Sampler,"K1","Пробоотборник",.72f,.55f,24),
            new PartSpec(ModuleKind.Telescope,"O1","Астрокамера",.74f,.235f,7.3),
            new PartSpec(ModuleKind.Pyrometer,"T1","Пирометр",.35f,.13f,.8),
            new PartSpec(ModuleKind.Magnetometer,"B0","Магнитометр · тест",.47f,.18f,2.4),
            new PartSpec(ModuleKind.PanCamera,"O2","Обзорная камера",.34f,.155f,1.8),
            new PartSpec(ModuleKind.SurveyCamera,"O3","Камера съёмки",.89f,.26f,8.2),
            new PartSpec(ModuleKind.Reflector,"O4","Отсек «Дозор»",2.46f,.72f,154),
            new PartSpec(ModuleKind.Observatory,"O5","Телескоп «Взор»",3.64f,.72f,318),
            new PartSpec(ModuleKind.FlightComputer,"C0","Бортовой компьютер",.92f,.72f,104),
            new PartSpec(ModuleKind.Fairing,"N2","Сбросной обтекатель",.4f,1,69),
            new PartSpec(ModuleKind.Spectrograph,"L6","Спектрометр «Призма»",.354f,.72f,28),
            new PartSpec(ModuleKind.WorkLamp,"L2","Лампа «Искра»",.268f,.135f,1.1),
            new PartSpec(ModuleKind.Floodlight,"L3","Прожектор «Веер»",.44f,.22f,4.2),
            new PartSpec(ModuleKind.Beacon,"L4","Маяк «Миг»",.31f,.111f,.86),
            new PartSpec(ModuleKind.Searchlight,"L5","Дальний свет «Луч»",.48f,.212f,6.8),
            new PartSpec(ModuleKind.LandingLeg,"G2","Опора «Шаг»",.60f,.218f,12)
        });
        public static PartSpec Get(ModuleKind k)=>All[(int)k];
    }

    [Serializable]
    public sealed class VehiclePart
    {
        public int id,parent,bank;
        public int command; // 0 derives placement, positive values are one-based
        public ModuleKind kind;
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
        public float fill=1;
        public bool automatic,isolated;
        // Absent on the old integral four-leg C1. Once fitted with G2 it stays modular.
        public bool modularGear;
        // Zero is the legacy setting (full thrust). Store integer percent
        // to keep older blueprints and exact JSON round trips.
        public int limiter;
        public double ThrustFraction=>limiter==0?1:limiter*.01;
        // N2 only. Null or empty contour follows the attached payload.
        public string contour;
        public int panels,seam;
        [NonSerialized] public FairingLeaf Leaf;
        public bool upgraded;
        public PartSpec Spec=>Leaf?.Spec??(upgraded?PartUpgrade.For(kind).Fitted:PartSpec.Get(kind));
        public Vector3 Axis=>rotation*Vector3.up;
        public Vector3 Top=>position+Axis*(Spec.Height*.5f);
        public Vector3 Bottom=>position-Axis*(Spec.Height*.5f);
        // The D1 may carry an open truss around the upper engine. Keep its
        // fit test identical in the renderer and surface contact envelope.
        public VehiclePart ShroudedMotor(IEnumerable<VehiclePart> assembly)
        {
            if(kind!=ModuleKind.Decoupler || assembly==null)return null;
            foreach(var q in assembly)
                if(q.Spec.Motor && (q.parent==id || parent==q.id) &&
                    (q.Bottom-Top).sqrMagnitude<=.000025f && Vector3.Dot(q.Axis,Axis)>=.99999f)return q;
            return null;
        }
        public double Fuel=>Spec.Capacity*fill;
        public VehiclePart Copy()=>(VehiclePart)MemberwiseClone();
    }

    [Serializable]
    public sealed class VehicleDrawing
    {
        public int version,sequenceSize;
        public int launchAnchor;
        public List<VehiclePart> parts;
        public ActionDeck actions=new();
        public VehicleDrawing(){version=1;parts=new List<VehiclePart>();}
        public VehiclePart Find(int id)=>parts.Find(p=>p.id==id);
        public VehicleDrawing Copy()=>new(){version=version,launchAnchor=launchAnchor,sequenceSize=sequenceSize,actions=actions.Copy(),parts=parts.ConvertAll(p=>p.Copy())};
        public string Encode()=>JsonUtility.ToJson(this);
        public static VehicleDrawing Decode(string source)
        {
            if(string.IsNullOrWhiteSpace(source)) throw new FormatException("Нет чертежа");
            // The constructor deliberately creates a valid empty workspace.
            // Make an absent version or missing parts fail closed on import.
            var d=new VehicleDrawing{version=0};
            JsonUtility.FromJsonOverwrite(source,d);
            if(d==null || d.parts==null || !(d.version==1 && d.sequenceSize==0 ||
                d.version==2 && d.sequenceSize>0 && d.sequenceSize<=StageSequence.Limit)) throw new FormatException("Версия чертежа");
            // Unity normalizes missing and null lists to an empty list.
            // Only pay for a DOM when loading a blank project.
            if(d.parts.Count==0)
            {
                try
                {
                    if(Newtonsoft.Json.Linq.JObject.Parse(source)["parts"] is not Newtonsoft.Json.Linq.JArray {Count:0})
                        throw new FormatException("Не найден список деталей");
                }
                catch(Newtonsoft.Json.JsonException error){throw new FormatException("Ошибка чтения схемы",error);}
            }
            var nodes=new Dictionary<int,int>();
            var banks=new Dictionary<int,ModuleKind>();
            static bool InvalidUpgrade(VehiclePart p)=>p.upgraded && PartUpgrade.For(p.kind)==null;
            foreach(var p in d.parts)
            {
                if(p==null || p.limiter<0 || p.limiter>100 || p.command<0 || p.command>d.sequenceSize || p.id<=0 || p.id>int.MaxValue-100000 || p.bank<0 || p.bank>p.id || !nodes.TryAdd(p.id,p.parent) ||
                    (uint)p.kind>=PartSpec.All.Count || InvalidUpgrade(p) || !FairingProfile.Valid(p) || !(p.fill>=0 && p.fill<=1) ||
                    !(p.position.sqrMagnitude<1e8f) || !(Mathf.Abs(Quaternion.Dot(p.rotation,p.rotation)-1)<.0001f))
                    throw new FormatException("Некорректная деталь");
                if(p.command>0 && !StageSequence.Commandable(p))throw new FormatException("Неизвестная команда");
                if(p.bank!=0)
                {
                    if(banks.TryGetValue(p.bank,out var type) && p.kind!=type)
                        throw new FormatException("Разные детали в группе симметрии");
                    banks[p.bank]=p.kind;
                }
            }
            var seen=new HashSet<int>();
            foreach(var p in d.parts)
            {
                int id=p.id;
                seen.Clear();
                while(id!=0)
                    if(!seen.Add(id) || !nodes.TryGetValue(id,out id)) throw new FormatException("Ошибка связей");
            }
            if(d.launchAnchor!=0 && !nodes.ContainsKey(d.launchAnchor))throw new FormatException("Аппарат отсутствует");
            d.actions??=new ActionDeck();
            d.actions.Validate(d.parts);
            return d;
        }

        // A workbench can contain several disconnected trees. Flight, staging,
        // cost and the lab all use this same tree. A saved pin follows the
        // selected module through re-rooting and later docking.
        public int LaunchRoot
        {
            get
            {
                if(parts.Count==0)return 0;
                var node=Find(launchAnchor)??parts.Find(p=>p.Spec.Control)??parts.Find(p=>p.parent==0);
                for(int guard=0;guard<parts.Count && node!=null;guard++)
                {
                    if(node.parent==0)return node.id;
                    node=Find(node.parent);
                }
                throw new FormatException("Ошибка связей чертежа");
            }
        }

        // Returns the original drawing when there is no split. Callers must
        // treat the result as read-only, just like undo history.
        public VehicleDrawing LaunchStack()
        {
            bool found=false;
            foreach(var p in parts)
            {
                if(p.parent!=0)continue;
                if(!found){found=true;continue;}
                var include=new HashSet<int>(Branch(LaunchRoot).Select(q=>q.id));
                var stack=Copy();
                stack.parts.RemoveAll(q=>!include.Contains(q.id));
                stack.actions.Retain(stack.parts);
                stack.launchAnchor=0;
                return stack;
            }
            return this;
        }

        public List<VehiclePart> Branch(int id)
        {
            var result=new List<VehiclePart>();
            var part=Find(id);
            if(part==null) return result;
            result.Add(part);
            for(int i=0;i<result.Count;i++)
                foreach(var child in parts) if(child.parent==result[i].id) result.Add(child);
            return result;
        }
        public void Reroot(int id)
        {
            int prev=0;
            while(id!=0)
            {
                var node=Find(id);
                int next=node.parent;
                node.parent=prev;node.bank=0;prev=node.id;id=next;
            }
        }
        public double InitialMass
        {
            get
            {
                double kg=0;
                foreach(var p in parts)
                    kg+=p.Spec.Dry+p.Fuel+(FairingProfile.IsBase(p)?new FairingProfile(p,parts).Mass:0);
                return kg;
            }
        }

        public Bounds Bounds()
        {
            var b=new Bounds(parts.Count==0?Vector3.zero:parts[0].position,Vector3.zero);
            foreach(var p in parts)
            {
                var a=p.Axis;
                float Extent(float x)=>Mathf.Abs(x)*p.Spec.Height*.5f+p.Spec.Radius*Mathf.Sqrt(Mathf.Max(0,1-x*x));
                var size=new Vector3(Extent(a.x),Extent(a.y),Extent(a.z));
                b.Encapsulate(p.position-size);b.Encapsulate(p.position+size);
                if(!FairingProfile.IsBase(p))continue;
                var skin=new FairingProfile(p,parts);
                var projected=new Vector3(Mathf.Sqrt(Mathf.Max(0,1-a.x*a.x)),
                    Mathf.Sqrt(Mathf.Max(0,1-a.y*a.y)),Mathf.Sqrt(Mathf.Max(0,1-a.z*a.z)));
                foreach(var q in skin.Points)
                {
                    var middle=p.Top+a*q.y;
                    b.Encapsulate(middle-projected*q.x);
                    b.Encapsulate(middle+projected*q.x);
                }
            }
            return b;
        }
    }

    // One edit, including every symmetry partner and all descendants, is one undo step.
    public sealed partial class VehicleWorkshop
    {
        readonly List<VehicleDrawing> undo=new(),redo=new();
        public VehicleDrawing Drawing {get;private set;}=new();
        public VehicleWorkshop(){}
        public VehicleWorkshop(VehicleDrawing drawing,int selected)
        {
            Drawing=drawing??throw new ArgumentNullException(nameof(drawing));
            Selected=selected;
        }
        public int Selected;
        public VehiclePart Active=>Drawing.Find(Selected);
        public bool CanUndo=>undo.Count!=0;
        public bool CanRedo=>redo.Count!=0;

        public void Replace(VehicleDrawing next,int id=0)
        {
            foreach(var p in next.parts)
                if(p.kind==ModuleKind.LandingLeg && next.Find(p.parent) is {kind:ModuleKind.Cabin} cabin)
                    cabin.modularGear=true;
            if(next.launchAnchor!=0 && next.Find(next.launchAnchor)==null)next.launchAnchor=0;
            next.actions.Retain(next.parts);
            undo.Add(Drawing);if(undo.Count>80)undo.RemoveAt(0);
            redo.Clear();Drawing=next;Selected=id;
        }
        public void History(bool forward)
        {
            var src=forward?redo:undo;
            if(src.Count==0)return;
            (forward?undo:redo).Add(Drawing);
            Drawing=src[^1];src.RemoveAt(src.Count-1);
            if(Active==null) Selected=Drawing.parts.Count==0?0:Drawing.parts[^1].id;
        }
        public void SetAction(ActionSlot slot)
        {
            if(slot.Problem(Drawing.parts) is { } problem)throw new FormatException(problem);
            var next=Drawing.Copy();
            next.actions.Put(slot);
            Replace(next,Selected);
        }

        public static Vector3 Snap(VehiclePart p,PartSpec child,Mount mount,float angle,float height=0)
        {
            if(child.Kind==ModuleKind.LandingLeg && p.kind==ModuleKind.Cabin)height=LandingKit.Band;
            var offset=Vector3.up*((p.Spec.Height+child.Height)*.5f);
            if(mount==Mount.Side)offset=Quaternion.AngleAxis(angle,Vector3.up)*Vector3.right*(p.Spec.Radius+child.Radius)+Vector3.up*height;
            return p.position+p.rotation*(mount==Mount.Bottom?-offset:offset);
        }
        // Quick add tries a complete symmetry bank before modifying the drawing.
        // Look along the circumference first, then above and below. A drag still
        // places the bank at the pilot's exact hit position.
        public bool FindEquipmentSeat(PartSpec kit,int symmetry,float bearing,out float angle,out float height)
        {
            angle=bearing;height=0;
            var host=Active;
            if(host==null || !kit.SkinMount || !host.Spec.Accepts(kit))return false;
            int n=symmetry==-1?2:Mathf.Clamp(symmetry,1,12);
            bool gear=kit.Kind==ModuleKind.LandingLeg;
            if(gear && Drawing.parts.Count(p=>p.kind==ModuleKind.LandingLeg && p.parent==host.id)+n>LandingKit.Limit)return false;
            float max=Mathf.Max(0,(host.Spec.Height-kit.Height)*.5f);
            float step=Mathf.Max(.12f,kit.Height*.5f+.01f);
            int rows=gear?0:2*Mathf.CeilToInt(max/step);
            Span<Vector3> offsets=stackalloc Vector3[n];
            var cabin=Drawing.parts.Find(p=>p.kind==ModuleKind.Cabin);
            for(int j=0;j<=rows;j++)
            {
                float y=gear?LandingKit.Band:Mathf.Min(max,((j+1)/2)*step)*(j%2==0?-1:1);
                for(int trial=0;trial<24;trial++)
                {
                    float test=bearing+15*trial;
                    bool clear=true;
                    for(int i=0;i<n && clear;i++)
                    {
                        float a=symmetry==-1 && i==1?180-test:test+i*360f/n;
                        var point=Snap(host,kit,Mount.Side,a,y);
                        if(!gear && cabin!=null && host.kind!=ModuleKind.Sampler && point.y+kit.Height*.5f>cabin.Bottom.y+.005f)
                        { clear=false;break; }
                        for(int k=0;k<i;k++)
                        {
                            float r=2*kit.Radius-.005f;
                            if((point-offsets[k]).sqrMagnitude<r*r){clear=false;break;}
                        }
                        if(!clear)break;
                        offsets[i]=point;
                        foreach(var p in Drawing.parts)
                        {
                            if(Mathf.Abs(point.y-p.position.y)>=(kit.Height+p.Spec.Height)*.5f-.005f)continue;
                            float r=kit.Radius+p.Spec.Radius-.005f;
                            var delta=point-p.position;
                            if(delta.x*delta.x+delta.z*delta.z<r*r){clear=false;break;}
                        }
                    }
                    if(clear){angle=test;height=y;return true;}
                }
            }
            return false;
        }
        public static Vector3 Grid(Vector3 point,float step)
        {
            if(step<=0)return point;
            float Round(float v)=>Mathf.Round(v/step)*step;
            return new Vector3(Round(point.x),Round(point.y),Round(point.z));
        }
        // Insert into a populated axial socket by translating the existing
        // branch. No rotation or re-parenting is inferred for free placements.
        static void InsertBelow(VehicleDrawing d,VehiclePart host,VehiclePart inserted)
        {
            var next=d.parts.Find(p=>p.parent==host.id && p.id!=inserted.id &&
                (p.Top-host.Bottom).sqrMagnitude<.000025f);
            if(next==null)return;
            var delta=inserted.Bottom-next.Top;
            foreach(var p in d.Branch(next.id))p.position+=delta;
            next.parent=inserted.id;
        }

        public bool Extract()
        {
            var p=Active;
            if(p==null || p.parent==0)return false;
            var parent=Drawing.Find(p.parent);
            bool above=(p.Bottom-parent.Top).sqrMagnitude<=.000025f;
            if(!above && (parent.Bottom-p.Top).sqrMagnitude>.000025f)return false;
            var children=Drawing.parts.FindAll(q=>q.parent==p.id);
            if(children.Count!=1 || (above?children[0].Bottom-p.Top:children[0].Top-p.Bottom).sqrMagnitude>.000025f)return false;
            var d=Drawing.Copy();
            var child=d.Find(children[0].id);
            var offset=above?parent.Top-children[0].Bottom:parent.Bottom-children[0].Top;
            foreach(var member in d.Branch(child.id))member.position+=offset;
            child.parent=parent.id;
            d.parts.Remove(d.Find(p.id));Replace(d,parent.id);
            return true;
        }

        // A bank tags related mounts without forcing the graph to stay symmetric.
        // Moving, rerooting or detaching an individual member breaks the link.
        public int Partners=>Active?.bank>0?Drawing.parts.Count(p=>p.bank==Active.bank):1;

        void ChangeCircuit(Action<VehiclePart> change,bool together=false)
        {
            var host=Active;
            if(host==null)return;
            var d=Drawing.Copy();
            var sequence=new StageSequence(d);
            foreach(var p in d.parts)
                if(p.id==Selected || (together?StageSequence.IsCut(p):p.kind==host.kind) &&
                    sequence.At(p.id)==sequence.At(host.id))change(p);
            Replace(d,Selected);
        }

        public bool FitOption(bool fitted)
        {
            if(Active is not { } host || PartUpgrade.For(host.kind)==null || host.upgraded==fitted)return false;
            var d=Drawing.Copy();
            foreach(var p in d.parts)
                if(p.id==Selected || host.bank>0 && p.bank==host.bank && p.kind==host.kind)
                    p.upgraded=fitted;
            Replace(d,Selected);
            return true;
        }

        public void ToggleAutomatic()
        {
            var host=Active;
            if(host!=null && StageSequence.IsCut(host))ChangeCircuit(p=>p.automatic=!host.automatic,true);
        }

        public void ToggleFeed()
        {
            var host=Active;
            if(host?.kind==ModuleKind.Radial)ChangeCircuit(p=>p.isolated=!host.isolated);
        }

        public void SetThrust(int percent)
        {
            var host=Active;
            if(host==null || !host.Spec.Motor)return;
            int value=Mathf.Clamp(percent,5,100);
            var d=Drawing.Copy();
            foreach(var p in d.parts)
                if(p.id==Selected || host.bank>0 && host.bank==p.bank)p.limiter=value>=100?0:value;
            Replace(d,Selected);
        }

        public void SetFill(float change)
        {
            if(Active==null || Active.Spec.Capacity==0)return;
            var d=Drawing.Copy();
            var host=Active;
            float fill=Mathf.Clamp01(host.fill+change);
            foreach(var p in d.parts)
                if(p.id==Selected || host.bank>0 && host.bank==p.bank)p.fill=fill;
            Replace(d,Selected);
        }

        public int Add(ModuleKind kind,Mount mount=Mount.Bottom,int symmetry=1,float angle=0,Vector3 free=default,float height=0)
        {
            var d=Drawing.Copy();
            var host=Active;
            int first=d.parts.Count==0?1:checked(d.parts.Max(p=>p.id)+1);
            var spec=PartSpec.Get(kind);
            bool attached=host!=null && mount!=Mount.Free;
            bool side=mount==Mount.Side;
            bool onRail=side && host?.kind==ModuleKind.Radial;
            bool linked=attached && (!side || onRail) && host.bank!=0;
            var parents=linked?Drawing.parts.FindAll(p=>p.bank==host.bank):null;
            int count=linked?parents.Count:side && attached?(symmetry==-1?2:Mathf.Clamp(symmetry,1,12)):1;
            int select=first;
            for(int i=0;i<count;i++)
            {
                float a=onRail?0:symmetry==-1 && i==1?180-angle:angle+i*360f/count;
                var parent=linked?parents[i]:host;
                var node=new VehiclePart{id=checked(first+i),kind=kind,modularGear=kind==ModuleKind.Cabin,parent=attached?parent.id:0,
                    bank=count>1?first:0,
                    position=attached?Snap(parent,spec,mount,a,height):free,
                    rotation=attached?parent.rotation*(side?Quaternion.AngleAxis(a,Vector3.up):Quaternion.identity):Quaternion.identity};
                if(linked && parent.id==Selected)select=node.id;
                if(attached && mount==Mount.Bottom)InsertBelow(d,parent,node);
                if(attached && mount==Mount.Top && kind==ModuleKind.Spectrograph)
                {
                    var optic=d.parts.Find(p=>p.parent==parent.id && SpectralTrace.Supports(p.kind) &&
                        (p.Bottom-parent.Top).sqrMagnitude<.000025f);
                    if(optic!=null)
                    {
                        var delta=node.Top-optic.Bottom;
                        foreach(var p in d.Branch(optic.id))p.position+=delta;
                        optic.parent=node.id;
                    }
                }
                if(attached && mount==Mount.Top && kind==ModuleKind.Sampler && parent.kind==ModuleKind.Cabin)
                {
                    var pack=d.parts.Find(p=>p.parent==parent.id && p.kind==ModuleKind.Chute);
                    if(pack!=null)
                    {
                        pack.parent=node.id;
                        pack.position+=node.Axis*node.Spec.Height;
                    }
                }
                d.parts.Add(node);
            }
            StageSequence.Extend(Drawing,d);
            Replace(d,select);
            return select;
        }
        static void TransformBranch(VehicleDrawing drawing,VehiclePart pivot,Vector3 delta,Quaternion turn)
        {
            var origin=pivot.position;
            foreach(var p in drawing.Branch(pivot.id))
            {
                p.position=origin+delta+turn*(p.position-origin);
                p.rotation=(turn*p.rotation).normalized;
            }
        }

        // Re-seat a complete radial group without detaching its tanks or
        // destroying sibling links. The original signed offsets are preserved.
        public bool SlideBank(int hostId,float angle,float height)
        {
            var pivot=Active;
            var target=Drawing.Find(hostId);
            if(pivot==null || target==null || (pivot.Spec.SkinMount?!target.Spec.Accepts(pivot.Spec):
                pivot.kind!=ModuleKind.Radial || target.Spec.Capacity==0))return false;
            var from=Drawing.Find(pivot.parent);
            if(from==null || pivot.bank==0)return Join(hostId,Mount.Side,angle,height);
            var d=Drawing.Copy();
            var inv=Quaternion.Inverse(pivot.rotation);
            foreach(var p in Drawing.parts)
            {
                if(p.bank!=pivot.bank)continue;
                if(p.parent!=from.id || Drawing.Branch(p.id).Contains(target))return false;
                float a=angle+SurfaceMount.Angle(inv*(p.rotation*Vector3.right));
                var turn=target.rotation*Quaternion.AngleAxis(a,Vector3.up)*Quaternion.Inverse(p.rotation);
                var delta=Snap(target,p.Spec,Mount.Side,a,height)-p.position;
                TransformBranch(d,p,delta,turn);
                d.Find(p.id).parent=hostId;
            }
            Replace(d,pivot.id);
            return true;
        }

        // A yaw gesture on an attached rail edits its azimuth about the
        // host. Turning about the narrow rail itself would bury the tank.
        public bool TurnAroundTank(Quaternion turn)
        {
            var rail=Active;
            if(rail==null || rail.kind!=ModuleKind.Radial && !rail.Spec.SkinMount)return false;
            var host=Drawing.Find(rail.parent);
            if(host==null || !host.Spec.RailHost && !host.Spec.Accepts(rail.Spec) || Vector3.Dot(turn*host.Axis,host.Axis)<.999999f)return false;
            var offset=rail.position-host.position;
            float theta=SurfaceMount.Angle(Quaternion.Inverse(host.rotation)*(turn*offset));
            return SlideBank(host.id,theta,Vector3.Dot(offset,host.Axis));
        }

        public void OffsetBank(Vector3 localDelta)
        {
            if(Active==null)return;
            var d=Drawing.Copy();
            var pivot=Active;
            foreach(var p in Drawing.parts)
                if(p==pivot || pivot.bank!=0 && p.bank==pivot.bank)
                    TransformBranch(d,p,p.rotation*localDelta,Quaternion.identity);
            Replace(d,pivot.id);
        }
        public void Unlink()
        {
            if(Active==null || Active.bank==0)return;
            var d=Drawing.Copy();
            foreach(var p in d.Branch(Selected))p.bank=0;
            Replace(d,Selected);
        }

        public void Move(Vector3 delta,Quaternion turn)
        {
            if(Active==null)return;
            var d=Drawing.Copy();
            d.Find(Selected).bank=0;
            TransformBranch(d,Active,delta,turn);
            Replace(d,Selected);
        }
        public bool Join(int hostId,Mount mount,float angle=0,float height=0)
        {
            if(Active==null || Drawing.Find(hostId)==null || Drawing.Branch(Selected).Exists(p=>p.id==hostId))return false;
            var host=Drawing.Find(hostId);
            var rot=host.rotation*(mount==Mount.Side?Quaternion.AngleAxis(angle,Vector3.up):Quaternion.identity);
            Move(Snap(host,Active.Spec,mount,angle,height)-Active.position,rot*Quaternion.Inverse(Active.rotation));
            Active.parent=hostId;
            if(Active.kind==ModuleKind.LandingLeg && host.kind==ModuleKind.Cabin)Drawing.Find(hostId).modularGear=true;
            return true;
        }
        public void Edit(Action<VehiclePart> change)
        {
            if(Active==null)return;
            var d=Drawing.Copy();change(d.Find(Selected));Replace(d,Selected);
        }
        public void SetLaunchStack(int id)
        {
            if(Drawing.Find(id)==null || Drawing.launchAnchor==id)return;
            var next=Drawing.Copy();
            next.launchAnchor=id;
            Replace(next,id);
        }

        // Only this branch is being parked. A mirror operation on the rocket
        // must never move its detached mate on the other side of the room.
        public void Park(Vector3 delta)
        {
            if(Active==null)return;
            var next=Drawing.Copy();
            var root=next.Find(Selected);
            var ids=new HashSet<int>(Drawing.Branch(Selected).Select(p=>p.id));
            var splitBanks=new HashSet<int>();
            foreach(var p in next.parts)
                if(!ids.Contains(p.id) && p.bank!=0)splitBanks.Add(p.bank);
            foreach(var p in next.parts)
                if(ids.Contains(p.id) && splitBanks.Contains(p.bank))p.bank=0;
            foreach(int bank in splitBanks)
            {
                var member=next.parts.Find(p=>p.bank==bank);
                if(member!=null && !next.parts.Exists(p=>p!=member && p.bank==bank))member.bank=0;
            }
            root.parent=0;
            TransformBranch(next,Active,delta,Quaternion.identity);
            Replace(next,Selected);
        }

        public void Root()
        {
            if(Active==null)return;
            var d=Drawing.Copy();d.Reroot(Selected);Replace(d,Selected);
        }
        public void Delete()=>Delete(false);
        public void Delete(bool linked)
        {
            if(Active==null)return;
            var d=Drawing.Copy();
            foreach(var root in Drawing.parts)
                if(root.id==Selected || linked && Active.bank!=0 && root.bank==Active.bank)
                    foreach(var p in d.Branch(root.id))d.parts.Remove(p);
            if(Active.bank>0 && d.parts.Count(p=>p.bank==Active.bank)==1)
                d.parts.Find(p=>p.bank==Active.bank).bank=0;
            Replace(d,Active.parent);
        }
        public void Duplicate()
        {
            if(Active==null)return;
            var d=Drawing.Copy();
            int first=d.parts.Max(p=>p.id)+1;
            var ids=new Dictionary<int,int>();
            foreach(var p in Drawing.Branch(Selected))
            {
                var q=p.Copy();
                q.bank=0;
                q.id=first+ids.Count;ids.Add(p.id,q.id);
                q.parent=p==Active?0:ids[p.parent];
                q.position+=Vector3.right*(2*Active.Spec.Radius+1);
                d.parts.Add(q);
            }
            Replace(d,first);
        }
    }
}

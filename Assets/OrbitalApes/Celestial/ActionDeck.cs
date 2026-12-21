using System;
using System.Collections.Generic;
using System.Linq;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Stable values in drawings and saved flights. A row is either a whole-vessel
    // order or an explicit set of hardware IDs. A future module never joins by type.
    public enum ActionCode
    {
        Lamp=1, Colour=2, Pitch=3, Brightness=4, Gear=5, Panel=6, Radio=7, Telescope=8,
        Hatch=9, Reading=10, Send=11, Storage=12, Stabilize=13, Throttle=14, Ignition=15,
        Chute=16, Fairing=17, Stage=18, Viewfinder=19, Program=20, Survey=21, Relay=22
    }

    public enum SwitchOrder { Toggle=0, On=1, Off=2, Automatic=3 }

    [Serializable]
    public sealed class ActionOrder
    {
        public ActionCode code;
        public int value;
        public int[] targets=Array.Empty<int>();
        public ActionOrder Copy()=>new(){code=code,value=value,targets=(int[])targets.Clone()};

        public static bool WholeShip(ActionCode op)=>op is ActionCode.Send or ActionCode.Storage or ActionCode.Relay or
            ActionCode.Stabilize or ActionCode.Throttle or ActionCode.Ignition or ActionCode.Chute or ActionCode.Stage;

        public static bool Accepts(ActionCode op,VehiclePart p)=>p!=null && (op switch
        {
            ActionCode.Lamp or ActionCode.Colour or ActionCode.Brightness=>p.Spec.Lamp,
            ActionCode.Pitch=>p.Spec.Lamp && !LampSpec.For(p.kind).Pulse,
            ActionCode.Gear=>p.kind==K.LandingLeg,
            ActionCode.Panel=>p.kind==K.SolarWing,
            ActionCode.Radio=>ScienceSpec.For(p.kind).Antenna,
            ActionCode.Telescope=>p.kind==K.Reflector,
            ActionCode.Hatch=>p.kind==K.Cabin,
            ActionCode.Program=>p.kind>=K.Gravimeter && p.kind<=K.Magnetometer && p.kind!=K.Sampler,
            ActionCode.Survey=>SurveyGrid.Supports(p.kind),
            ActionCode.Reading=>p.Spec.Instrument && !OpticalTrain.Dedicated(p.kind),
            ActionCode.Viewfinder=>OpticalTrain.Fits(p.kind),
            ActionCode.Fairing=>FairingProfile.IsBase(p),
            _=>false
        });

        // Stage activation, jettison and starting an engine require a separate
        // acknowledgement at the controls. Bindings cannot clear the stage lock.
        public bool Confirm=>code is ActionCode.Stage or ActionCode.Fairing ||
            code==ActionCode.Ignition && value!=(int)SwitchOrder.Off;
        public bool ValidValue=>code switch
        {
            ActionCode.Gear or ActionCode.Lamp=>value is >=0 and <=3,
            ActionCode.Panel or ActionCode.Radio or ActionCode.Hatch or ActionCode.Ignition or ActionCode.Relay=>value is >=0 and <=2,
            ActionCode.Brightness or ActionCode.Storage or ActionCode.Chute or ActionCode.Survey=>value is 1 or 2,
            ActionCode.Program=>value is >=0 and <=3600,
            ActionCode.Telescope=>value is >=0 and <=(int)BayStop.Working,
            ActionCode.Colour=>value is >=0 and <=(int)LampTint.Violet,
            ActionCode.Pitch=>value is >=0 and <=90,
            ActionCode.Throttle=>value is >=0 and <=100,
            ActionCode.Stabilize=>value is >=0 and <=(int)Sas.SurfaceRetrograde && value!=(int)Sas.Track,
            ActionCode.Reading or ActionCode.Send or ActionCode.Fairing or ActionCode.Stage or ActionCode.Viewfinder=>value==0,
            _=>false
        };

        public bool Set(bool current)=>value==(int)SwitchOrder.Toggle?!current:value==(int)SwitchOrder.On;
    }

    [Serializable]
    public sealed class ActionSlot
    {
        public const int TitleLimit=24;
        public int number;
        public string title="";
        public List<ActionOrder> orders=new();
        public bool Confirm=>orders.Exists(o=>o.Confirm);
        public ActionSlot Copy()=>new(){number=number,title=title,orders=orders.ConvertAll(o=>o.Copy())};

        public string Problem(IReadOnlyList<VehiclePart> parts)
        {
            if(number<1 || number>ActionDeck.Count || title==null || title.Length>TitleLimit ||
                title.Any(c=>char.IsControl(c) || c=='<' || c=='>') || orders==null)
                return "Проверь номер и название группы";
            var used=new HashSet<(ActionCode,int)>();
            bool stage=false,drop=false,aim=false;
            var sensors=new HashSet<(ActionCode,K)>();
            foreach(var order in orders)
            {
                if(order==null || !order.ValidValue || order.targets==null)return "Неизвестная команда";
                if(ActionOrder.WholeShip(order.code))
                {
                    if(order.targets.Length!=0)return "Команда действует на весь аппарат";
                    if(!used.Add((order.code,0)))return "Эта команда уже есть в группе";
                    if(order.code==ActionCode.Stage)stage=true;
                    continue;
                }
                if(order.code==ActionCode.Viewfinder)
                {
                    if(aim || order.targets.Length!=1)return "Выбери один видоискатель";
                    aim=true;
                }
                if(order.code==ActionCode.Fairing)drop=true;
                if(order.targets.Length==0 || order.targets.Length>parts.Count)return "Выбери детали";
                foreach(var id in order.targets)
                {
                    if(!used.Add((order.code,id)))return "Для этой детали команда уже назначена";
                    var part=Find(parts,id);
                    if(!ActionOrder.Accepts(order.code,part))return "Деталь недоступна для команды";
                    // Acquisition is scheduled per channel, not per copy of an instrument.
                    if(order.code is ActionCode.Reading or ActionCode.Program or ActionCode.Survey &&
                        !sensors.Add((order.code==ActionCode.Survey?ActionCode.Program:order.code,part.kind)))
                        return "Этот канал прибора уже выбран";
                }
            }
            if(stage && drop)return "Отделяй створки отдельно от команды ступени";
            if(stage && used.Contains((ActionCode.Ignition,0)))return "Запуск двигателя уже задаёт ступень";
            return null;
        }

        public static VehiclePart Find(IReadOnlyList<VehiclePart> parts,int id)
        {
            if(id>0)for(int i=0;i<parts.Count;i++)if(parts[i].id==id)return parts[i];
            return null;
        }
    }

    [Serializable]
    public sealed class ActionDeck
    {
        public const int Count=8;
        public int version=1;
        public List<ActionSlot> slots=new();
        public ActionDeck Copy()=>new(){version=version,slots=slots.ConvertAll(s=>s.Copy())};
        public ActionSlot At(int number)
        {
            foreach(var slot in slots)if(slot.number==number)return slot;
            return null;
        }
        public void Put(ActionSlot slot)
        {
            slots.RemoveAll(item=>item.number==slot.number);
            if(slot.orders.Count!=0 || !string.IsNullOrEmpty(slot.title))slots.Add(slot.Copy());
        }
        public void Validate(IReadOnlyList<VehiclePart> parts)
        {
            if(version!=1 || slots==null || slots.Count>Count)throw new FormatException("Версия групп действий");
            int mask=0;
            foreach(var slot in slots)
            {
                if(slot==null || (mask&(1<<slot.number))!=0)throw new FormatException("Повтор группы действий");
                if(slot.Problem(parts) is { } problem)throw new FormatException(problem);
                mask|=1<<slot.number;
            }
        }

        // Prune on the edit that removed a part, before the next addition can
        // reuse its numeric ID. Never silently repair a malformed external save.
        public void Retain(IReadOnlyList<VehiclePart> parts)
        {
            foreach(var slot in slots)
            {
                foreach(var row in slot.orders)
                {
                    if(ActionOrder.WholeShip(row.code))continue;
                    row.targets=Array.FindAll(row.targets,id=>ActionOrder.Accepts(row.code,ActionSlot.Find(parts,id)));
                }
                slot.orders.RemoveAll(row=>!ActionOrder.WholeShip(row.code) && row.targets.Length==0);
            }
            slots.RemoveAll(row=>row.orders.Count==0 && string.IsNullOrEmpty(row.title));
        }
    }
}

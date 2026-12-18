using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // One instance per attached bay. Travel is measured in motor progress,
    // not wall time. A reversal resumes from the actual position.
    public enum BayStop { Stowed, Open, Working }

    [Serializable]
    public sealed class OpticalBay
    {
        public const double DoorSeconds=1.6,TravelSeconds=2.5,TurnSeconds=.9;
        public const double Watts=78,PressureLimit=240,Stroke=1.30,ShutterDegrees=63;
        public const double ParkTilt=29;
        [SerializeField] int part;
        [SerializeField] BayStop target;
        [SerializeField] double seconds;
        internal OpticalBay(int id)=>part=id;
        public int Part=>part;
        public BayStop Target=>target;
        public double Progress=>seconds/Duration;
        const double Duration=DoorSeconds+TravelSeconds+TurnSeconds;
        public bool Stowed=>seconds==0;
        public bool Working=>seconds==Duration;
        public double Shutter=>math.smoothstep(0d,DoorSeconds,seconds);
        public double Rail=>math.smoothstep(DoorSeconds,DoorSeconds+TravelSeconds,seconds);
        public double Tilt=>math.smoothstep(DoorSeconds+TravelSeconds,Duration,seconds);
        double Destination=>target==BayStop.Stowed?0:target==BayStop.Open?DoorSeconds:Duration;
        public bool Moving=>seconds!=Destination;
        internal double Remaining=>math.abs(Destination-seconds);
        internal void Order(BayStop stop)=>target=stop;
        internal bool Valid=>target>=BayStop.Stowed && target<=BayStop.Working &&
            seconds>=0 && seconds<=Duration;
        internal double Advance(double budget)
        {
            double left=Destination-seconds;
            double used=math.min(math.abs(left),budget);
            seconds=math.abs(left)-used<1e-11?Destination:seconds+math.sign(left)*used;
            return used;
        }
    }

    // Only physical IDs live here. Kinds, symmetry groups and UI order do
    // not identify a particular switch or motor. The accepted spacecraft
    // state, not the renderer, owns the switches.
    [Serializable]
    sealed class ModuleSwitches
    {
        public List<int> wings=new();
        public List<int> offline=new();
        public List<OpticalBay> bays=new();

        internal void Attach(ScienceBus bus,bool existing)
        {
            if(existing)
            {
                if(wings==null || offline==null || bays==null || wings.Count>bus.Parts.Count ||
                    offline.Count>bus.Parts.Count || bays.Count>bus.Parts.Count)
                    throw new InvalidDataException("Device count");
                var ids=new HashSet<int>();
                foreach(int id in wings)
                    if(!ids.Add(id) || bus.Find(id)?.kind!=K.SolarWing || bus.Enclosed(id))throw new InvalidDataException("Wing ID");
                foreach(int id in offline)
                    if(!ids.Add(id) || bus.Find(id) is not { } p || !ScienceSpec.For(p.kind).Antenna)
                        throw new InvalidDataException("Antenna ID");
                foreach(var bay in bays)
                    if(bay==null || !bay.Valid || !ids.Add(bay.Part) || bus.Find(bay.Part)?.kind!=K.Reflector ||
                        bus.Enclosed(bay.Part) && (bay.Moving || bay.Target!=BayStop.Stowed))
                        throw new InvalidDataException("Optical bay");
            }
            else
            {
                wings.RemoveAll(id=>bus.Find(id)==null);
                offline.RemoveAll(id=>bus.Find(id)==null);
                bays.RemoveAll(b=>bus.Find(b.Part)==null);
            }
            for(int i=0;i<bus.Parts.Count;i++)
            {
                var p=bus.Parts[i];
                if(p.kind!=K.Reflector || Bay(p.id)!=null)continue;
                if(existing)throw new InvalidDataException("Missing optical bay");
                bays.Add(new OpticalBay(p.id));
            }
        }

        internal OpticalBay Bay(int id)
        {
            foreach(var b in bays)if(b.Part==id)return b;
            return null;
        }
    }

    public sealed partial class SciencePayload
    {
        public double DriveLoad {get;private set;}
        public bool Extend(int part,bool value)
        {
            if(Bus.Find(part)?.kind!=K.SolarWing)return false;
            if(value && Bus.Enclosed(part))return Notify(UnderCover);
            if(value && site.DynamicPressure>ScienceBus.WingLimit)return Notify("Слишком большой напор");
            Bus.SetWing(part,value);
            Bus.Sample(site,station,Archive.Graph.Capabilities);
            return Notify(value?"Крыло следит за светом":"Крыло сложено",true);
        }

        public bool ConnectRadio(int part,bool value)
        {
            if(Bus.Find(part) is not { } p || !ScienceSpec.For(p.kind).Antenna)return false;
            log.devices.offline.Remove(part);
            if(!value)log.devices.offline.Add(part);
            Bus.Sample(site,station,Archive.Graph.Capabilities);
            return Notify(value?"Антенна включена":"Антенна отключена",true);
        }

        public bool MoveBay(int part,BayStop stop)
        {
            var b=Bus.Bay(part);
            if(b==null || stop<BayStop.Stowed || stop>BayStop.Working)return false;
            if(stop!=BayStop.Stowed && Bus.Enclosed(part))return Notify(UnderCover);
            if(stop!=BayStop.Stowed && site.DynamicPressure>OpticalBay.PressureLimit)
                return Notify("Напор выше 240 Па");
            if(Bus.Capacity<=0)return Notify("Для привода нужна батарея");
            b.Order(stop);
            return Notify(Bus.Charge==0 && Bus.Generation<=0?"Привод ждёт питания":stop switch
            {
                BayStop.Working=>"Выдвижение телескопа", BayStop.Open=>"Открытый отсек   ·   Привод включён",
                _=>"Укладка и закрытие"
            },true);
        }

        double Drive(double dt)
        {
            DriveLoad=0;
            // Allocate equal time to every moving bay, then redistribute
            // unused power. A short stroke can't starve a second mechanism.
            foreach(var b in log.devices.bays)
                if(site.DynamicPressure>OpticalBay.PressureLimit && b.Target!=BayStop.Stowed)
                {
                    b.Order(BayStop.Stowed);
                    Notify("Защита от напора   ·   O4 закрывается");
                }
            double remaining=dt,solar=Bus.Generation,usedSun=0;
            // Spend only the part of the interval when a motor is turning.
            // At empty charge the motor runs at solar-limited speed.
            while(remaining>1e-10 && Bus.Capacity>0)
            {
                int moving=0;
                double next=double.PositiveInfinity;
                foreach(var b in log.devices.bays)if(b.Moving)
                {
                    moving++;next=math.min(next,b.Remaining);
                }
                if(moving==0)break;
                double full=moving*OpticalBay.Watts;
                double speed=Bus.Charge>1e-9?1:math.min(1,solar/full);
                if(speed==0)break;
                double slice=math.min(remaining,next/speed);
                if(full>solar && Bus.Charge>1e-9)slice=math.min(slice,Bus.Charge/(full-solar));
                if(!(slice>0))break;
                double cost=0;
                foreach(var b in log.devices.bays)
                {
                    if(!b.Moving)continue;
                    cost+=b.Advance(speed*slice)*OpticalBay.Watts;
                    if(!b.Moving)Notify(b.Working?"O4   ·   Готов к съёмке":
                        b.Stowed?"O4   ·   Створки закрыты":"O4   ·   Створки открыты",true);
                }
                usedSun+=math.min(cost,solar*slice);
                Bus.Flow(-math.max(0,cost-solar*slice));
                DriveLoad+=cost/dt;
                remaining-=slice;
                if(cost<=1e-10)break;
            }
            return math.max(0,solar-usedSun/dt);
        }
    }
}

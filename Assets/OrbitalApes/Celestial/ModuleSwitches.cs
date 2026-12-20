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
    sealed partial class ModuleSwitches
    {
        public List<int> wings=new();
        public List<WingDrive> hinges=new();
        public List<int> offline=new();
        public List<OpticalBay> bays=new();
        // These drives no longer draw power or accept commands. Fragments
        // keep the last accepted mechanical pose, including after reload.
        public List<WingDrive> unpoweredWings=new();
        public List<OpticalBay> unpoweredBays=new();

        internal WingDrive Wing(int id)
        {
            for(int i=0;i<hinges.Count;i++)if(hinges[i].Part==id)return hinges[i];
            return null;
        }

        internal void Attach(ScienceBus bus,bool existing,bool migrate=false)
        {
            AttachLights(bus,existing);
            if(migrate)
            {
                hinges=new List<WingDrive>();
                unpoweredWings=new List<WingDrive>();
                unpoweredBays=new List<OpticalBay>();
            }
            if(existing)
            {
                if(wings==null || offline==null || bays==null || wings.Count>bus.Parts.Count ||
                    offline.Count>bus.Parts.Count || bays.Count>bus.Parts.Count)
                    throw new InvalidDataException("Device count");
                if(hinges==null || hinges.Count>bus.Parts.Count)throw new InvalidDataException("Wing count");
                var ids=new HashSet<int>();
                foreach(var drive in hinges)
                    if(drive==null || !drive.Valid || !ids.Add(drive.Part) || bus.Find(drive.Part)?.kind!=K.SolarWing ||
                       drive.Opening!=wings.Contains(drive.Part) || bus.Enclosed(drive.Part) && !drive.Stowed)
                        throw new InvalidDataException("Wing position");
                if(unpoweredWings==null || unpoweredBays==null)throw new InvalidDataException("Disconnected devices");
                foreach(var d in unpoweredWings)
                    if(d==null || d.Stowed || !d.Valid || !ids.Add(d.Part) || bus.Find(d.Part)!=null)
                        throw new InvalidDataException("Disconnected wing");
                foreach(var b in unpoweredBays)
                    if(b==null || b.Part<=0 || b.Stowed || !b.Valid || !ids.Add(b.Part) || bus.Find(b.Part)!=null)
                        throw new InvalidDataException("Disconnected bay");
                ids.Clear();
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
                foreach(var d in hinges)
                    if(!d.Stowed && bus.Find(d.Part)==null)unpoweredWings.Add(d);
                foreach(var b in bays)
                    if(!b.Stowed && bus.Find(b.Part)==null)unpoweredBays.Add(b);
                hinges.RemoveAll(d=>bus.Find(d.Part)==null);
                offline.RemoveAll(id=>bus.Find(id)==null);
                bays.RemoveAll(b=>bus.Find(b.Part)==null);
            }
            for(int i=0;i<bus.Parts.Count;i++)
            {
                var p=bus.Parts[i];
                if(p.kind==K.SolarWing && Wing(p.id)==null)
                {
                    if(existing && !migrate)throw new InvalidDataException("Missing wing position");
                    hinges.Add(new WingDrive(p.id,wings.Contains(p.id)));
                }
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

        public WingDrive DetachedWing(int id)=>log.devices.unpoweredWings.Find(d=>d.Part==id);
        public OpticalBay DetachedBay(int id)=>log.devices.unpoweredBays.Find(d=>d.Part==id);

        public bool KnownHardware(VehicleStage original)
        {
            bool Fits(int id,K kind)
            {
                foreach(var part in original.Parts)if(part.id==id)return part.kind==kind;
                return false;
            }
            foreach(var d in log.devices.unpoweredWings)if(!Fits(d.Part,K.SolarWing))return false;
            foreach(var b in log.devices.unpoweredBays)if(!Fits(b.Part,K.Reflector))return false;
            return true;
        }
        public bool Extend(int part,bool value)
        {
            if(Bus.Find(part)?.kind!=K.SolarWing)return false;
            if(value && Bus.Enclosed(part))return Notify(UnderCover);
            if(value && site.DynamicPressure>ScienceBus.WingLimit)return Notify("Слишком большой напор");
            if(value && Bus.Capacity==0)return Notify("Для привода нужна батарея");
            Bus.SetWing(part,value);
            Bus.Sample(site,station,Archive.Graph.Capabilities);
            return Notify(value?"S8   ·   Раскрытие":"S8   ·   Складывание",true);
        }

        public bool ConnectRadio(int part,bool value)
        {
            if(Bus.Find(part) is not { } p || !ScienceSpec.For(p.kind).Antenna)return false;
            if(Bus.Connected(part)!=value)RadioRevision++;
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

        // Split a physics sample only at real events such as a motor stop,
        // an empty bus or connection of a newly deployed array. A long coast
        // never grants generation retroactively for time spent folded.
        void SupplyDevices(double dt,double boundary,in Downlink prior)
        {
            DriveLoad=0;
            LightingLoad=0;
            double lights=LightingDemand;
            foreach(var b in log.devices.bays)
                if(site.DynamicPressure>OpticalBay.PressureLimit && b.Target!=BayStop.Stowed)
                {
                    b.Order(BayStop.Stowed);
                    Notify("Защита от напора   ·   O4 закрывается");
                }

            double remaining=dt,radioJ=0;
            while(remaining>1e-10)
            {
                double earlier=boundary-(dt-remaining);
                bool usePrior=earlier>1e-9;
                double demand=lights,next=double.PositiveInfinity,slice=usePrior?math.min(earlier,remaining):remaining;
                foreach(var b in log.devices.bays)if(b.Moving)
                {
                    demand+=OpticalBay.Watts;
                    next=math.min(next,b.Remaining);
                }
                foreach(var w in log.devices.hinges)if(w.Moving)
                {
                    if(w.Spring){slice=math.min(slice,w.Remaining);continue;}
                    demand+=WingDrive.Watts;
                    next=math.min(next,w.Remaining);
                }

                double solar=Bus.Generation;
                double speed=demand<=solar || Bus.Charge>1e-9?1:solar/demand;
                if(demand>0 && speed>0)
                {
                    slice=math.min(slice,next/speed);
                    if(speed==1 && demand>solar)slice=math.min(slice,Bus.Charge/(demand-solar));
                }
                if(!(slice>0))break;
                double cost=0;
                foreach(var b in log.devices.bays)
                {
                    if(!b.Moving || speed<=0)continue;
                    cost+=b.Advance(speed*slice)*OpticalBay.Watts;
                    if(!b.Moving)Notify(b.Working?"O4   ·   Готов к съёмке":
                        b.Stowed?"O4   ·   Створки закрыты":"O4   ·   Створки открыты",true);
                }
                bool connect=false;
                foreach(var w in log.devices.hinges)
                {
                    if(!w.Moving)continue;
                    if(w.Spring)w.Advance(slice);
                    else if(speed>0)cost+=w.Advance(speed*slice)*WingDrive.Watts;
                    if(w.Moving)continue;
                    connect|=w.Ready;
                    Notify(w.Ready?"S8   ·   Крыло работает":"S8   ·   Крыло сложено",true);
                }
                DriveLoad+=cost/dt;
                double watts=lights*speed;
                LightingLoad+=watts*slice/dt;
                cost+=watts*slice;
                double input=solar*slice;
                Bus.Flow(-math.max(0,cost-input));
                Radio(slice,math.max(0,input-cost)/slice,usePrior?prior:Bus.Link);
                radioJ+=RadioLoad*slice;
                if(connect)Bus.Sample(site,station,Archive.Graph.Capabilities);
                remaining-=slice;
            }
            RadioLoad=radioJ/dt;
        }
    }
}

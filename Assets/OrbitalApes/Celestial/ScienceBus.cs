using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    public enum LinkState { NoAntenna, Range, Occulted, Ready }

    // One receiving station at Venets. Its direction is supplied by the existing planet renderer.
    public readonly struct Downlink
    {
        public readonly double Distance,Rate,Watts;
        readonly double sinElevation;
        public double Elevation=>math.degrees(math.asin(math.clamp(sinElevation,-1,1)));
        public readonly K Antenna;
        public readonly int Transmitter;
        public readonly LinkState State;
        public readonly string Obstacle;
        public Downlink(in ScienceSite site,double3 stationUp,IReadOnlyList<VehiclePart> parts,
            EngineeringCapability capabilities=0,List<int> offline=null,VehicleStage cover=null)
            :this(site.Frame,site.Primary,site.Local.Position,stationUp,parts,capabilities,offline,cover){}
        internal Downlink(CelestialSnapshot frame,int primary,double3 local,double3 stationUp,IReadOnlyList<VehiclePart> parts,
            EngineeringCapability capabilities,List<int> offline,VehicleStage cover)
        {
            this=default;
            int home=frame.System.Index("elyria");
            var planet=frame[home];
            var station=math.mul(planet.Rotation.Axes,stationUp)*(planet.Body.Radius+54);
            var fromHome=primary==home?local:frame[primary].Position-planet.Position+local;
            var ray=fromHome-station;
            Distance=math.length(ray);
            sinElevation=math.dot(station,ray)/((planet.Body.Radius+54)*math.max(1e-9,Distance));
            for(int i=0;i<parts.Count;i++)
            {
                var radio=ScienceSpec.For(parts[i].kind);
                if(!radio.Antenna || offline!=null && offline.Contains(parts[i].id) || cover?.Enclosed(parts[i].id)==true)continue;
                if(Distance>radio.Range)
                {
                    if(State==LinkState.NoAntenna)State=LinkState.Range;
                    continue;
                }
                // Automatically choose the fastest visible service, independent of assembly order.
                double speed=RadioEngineering.Rate(radio.Throughput(Distance),capabilities);
                if(speed<=Rate)continue;
                State=LinkState.Ready;Rate=speed;Watts=RadioEngineering.Watts(radio.Watts,capabilities);Antenna=parts[i].kind;
                Transmitter=parts[i].id;
            }
            if(State!=LinkState.Ready)return;
            for(int i=0;i<frame.System.Count;i++)
            {
                var centre=i==home?-station:frame[i].Position-planet.Position-station;
                double t=math.saturate(math.dot(centre,ray)/math.max(1e-10,math.lengthsq(ray)));
                double radius=frame[i].Body.Radius;
                if(math.lengthsq(centre-t*ray)>=radius*radius)continue;
                State=LinkState.Occulted;Obstacle=frame[i].Body.Name;Rate=Watts=0;
                break;
            }
        }
    }

    [Serializable] public sealed class ScienceCell
    {
        public int part;
        public double joules;
    }

    public sealed class ScienceBus
    {
        readonly List<VehiclePart> attached=new();
        public IReadOnlyList<VehiclePart> Parts=>attached;
        public double Charge {get;private set;}
        public double Capacity {get;private set;}
        public double Generation {get;private set;}
        public Downlink Link {get;private set;}
        public bool HasWing {get;private set;}
        readonly ModuleSwitches devices;
        VehicleStage cover;
        public bool Enclosed(int id)=>cover?.Enclosed(id)==true;
        public bool Exposed(K kind)
        {
            for(int i=0;i<attached.Count;i++)
                if(attached[i].kind==kind && !Enclosed(attached[i].id))return true;
            return false;
        }
        public bool Deployed=>devices.wings.Count>0;
        // Extended is the switch state. Only a locked, oriented wing generates.
        public bool Extended(int id)=>devices.wings.Contains(id);
        public WingDrive Wing(int id)=>devices.Wing(id);
        public double ArraySpan
        {
            get
            {
                double span=0;
                foreach(var drive in devices.hinges)span=math.max(span,drive.Extension);
                return span;
            }
        }
        public bool Connected(int id)=>Find(id) is { } p && ScienceSpec.For(p.kind).Antenna && !devices.offline.Contains(id);
        public OpticalBay Bay(int id)=>devices.Bay(id);
        public double Stored(int id)
        {
            foreach(var cell in cells)if(cell.part==id)return cell.joules;
            return 0;
        }
        internal void SetWing(int id,bool on)
        {
            devices.wings.Remove(id);
            if(on)devices.wings.Add(id);
            devices.Wing(id)?.Order(on);
        }
        internal void SetAll(bool on,bool safety=false)
        {
            devices.wings.Clear();
            foreach(var d in devices.hinges)
            {
                bool active=on && !Enclosed(d.Part);
                if(active)devices.wings.Add(d.Part);
                d.Order(active,safety);
            }
        }
        public const double WingLimit=240;
        readonly List<ScienceCell> cells;
        internal ScienceBus(List<ScienceCell> storage,ModuleSwitches devices)
        {cells=storage;this.devices=devices;}

        public VehiclePart Find(int id)
        {
            for(int i=0;i<attached.Count;i++)if(attached[i].id==id)return attached[i];
            return null;
        }
        public VehiclePart First(K kind)
        {
            for(int i=0;i<attached.Count;i++)if(attached[i].kind==kind)return attached[i];
            return null;
        }

        // Do not refill a surviving battery when another one separates.
        internal void Connect(VehicleStage stage,bool capsule,bool failed,bool initialize)
        {
            var parts=stage.Parts;
            int returnRack=stage.ReturnRack;
            cover=capsule || stage.Covers.Count==0?null:stage;
            attached.Clear();
            HasWing=false;
            Capacity=Charge=Generation=0;
            Link=default;
            if(!failed)for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];
                if((capsule && !p.Spec.Returns && (returnRack==0 || p.parent!=returnRack)) || !p.Spec.Equipment && p.kind!=K.Cabin)continue;
                attached.Add(p);
                HasWing|=p.kind==K.SolarWing;
                double capacity=ScienceSpec.For(p.kind).BatteryJ;
                if(capacity<=0)continue;
                Capacity+=capacity;
                if(initialize)cells.Add(new ScienceCell{part=p.id,joules=capacity});
            }
            for(int i=cells.Count-1;i>=0;i--)
                if(Find(cells[i].part)==null)cells.RemoveAt(i);
                else Charge+=cells[i].joules;

        }

        public static double3 Normal(in ScienceSite site,VehiclePart p,out double radians)
        {
            double3 Axis(Vector3 a,double3x3 basis)=>math.mul(basis,new double3(a.x,-a.z,a.y));
            var x=Axis(p.rotation*Vector3.right,site.Attitude);
            radians=0;
            if(p.kind!=K.SolarWing)return x;
            var y=Axis(p.rotation*Vector3.up,site.Attitude);
            var z=Axis(p.rotation*Vector3.forward,site.Attitude);
            var projected=site.Light.Direction-x*math.dot(x,site.Light.Direction);
            var n=math.normalizesafe(projected,z);
            radians=math.atan2(-math.dot(n,y),math.dot(n,z));
            return n;
        }

        public double Output(in ScienceSite site,VehiclePart p)
        {
            var spec=ScienceSpec.For(p.kind);
            if(spec.Area<=0 || Enclosed(p.id) || p.kind==K.SolarWing && Wing(p.id)?.Ready!=true)return 0;
            double cosine=math.saturate(math.dot(Normal(site,p,out _),site.Light.Direction));
            return spec.Area*spec.Efficiency*site.Light.DirectFlux*cosine;
        }

        internal Downlink Channel(CelestialSnapshot frame,int primary,double3 local,double3 station,EngineeringCapability capabilities)=>
            new(frame,primary,local,station,attached,capabilities,devices.offline,cover);

        internal void Sample(in ScienceSite site,double3 station,EngineeringCapability capabilities=0)
        {
            if(site.DynamicPressure>WingLimit)SetAll(false,true);
            foreach(var p in attached)
            {
                if(p.kind!=K.SolarWing || Wing(p.id) is not { } drive)continue;
                if(drive.Opening)
                {
                    Normal(site,p,out double radians);
                    drive.Track(radians);
                }
            }
            Link=new Downlink(site,station,attached,capabilities,devices.offline,cover);
            Generation=0;
            if(site.Light.DirectFlux==0)return;
            for(int i=0;i<attached.Count;i++)Generation+=Output(site,attached[i]);
        }

        // Equal state-of-charge change across parallel packs, including the independent K1 pack.
        internal void Flow(double joules)
        {
            double change=math.clamp(joules,-Charge,Capacity-Charge);
            if(change==0)return;
            double fraction=change>0?change/(Capacity-Charge):-change/Charge;
            Charge=0;
            for(int i=0;i<cells.Count;i++)
            {
                var c=cells[i];
                double cap=ScienceSpec.For(Find(c.part).kind).BatteryJ;
                c.joules=math.clamp(math.lerp(c.joules,change>0?cap:0,fraction),0,cap);
                Charge+=c.joules;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    [Serializable] public sealed class Specimen
    {
        public ScienceReading data;
        public int carrier;
        public bool pending,sent;
        public bool first;
        [NonSerialized] internal bool unreadable;
        public double uploaded;
        public int Size=>data.Image is { } photo?
            (photo.bytes+System.Text.Encoding.UTF8.GetByteCount(data.plate)+1023)/1024:Experiment.For(data.kind).KiB;
    }

    // Only the payload travels with a save. The receiving archive belongs to the player.
    public sealed partial class SciencePayload
    {
        [Serializable] sealed class Schedule
        {
            public K sensor;
            public int period;
            public double next;
            public bool mapping;
        }
        [Serializable] sealed class Log
        {
            public string flight=Guid.NewGuid().ToString("N");
            public int target=-1;
            public int version=4,lost,transmissions,recovered;
            public ModuleSwitches devices=new();
            public List<ScienceCell> cells=new();
            public List<Specimen> records=new();
            public bool deployed,recorder,relay,broken;
            public List<Schedule> programs=new();
        }
        readonly Log log;
        readonly SurveyWorlds worlds;
        readonly double3 station;
        VehicleStage stage;
        bool detached;
        ScienceSite site;
        public readonly ResearchArchive Archive;
        public readonly ScienceBus Bus;
        public ScienceSite Site=>site;
        public int Target=>log.target;
        public void Aim(int step,bool visibleOnly)
        {
            log.target=ScienceSky.Next(site,Target,step,visibleOnly);
            Revision++;
        }
        double clearance;
        double settled;
        public double MagneticClearance=>clearance;
        // Quality is diagnostic. Never distort the sampled vector or advance the clock.
        public double MagneticQuality=>100*math.min(1,clearance)*(settled<3?0:1)*
            (site.EngineFiring?.2:1)*(RadioLoad>0?.35:1);
        public string MagneticAdvice=>site.EngineFiring?"Тяга мешает B0. Дождись выключения двигателя":
            RadioLoad>0?"Радиопомехи. Раздели съёмку и передачу":
            clearance<.75?"Перенеси B0 дальше от двигателя и антенны":
            settled<3?"Удерживай ориентацию 3 с для чистого замера":
            "Условия для B0 стабильны. Проверь орбиту";
        public bool Broken=>log.broken;
        public int Lost=>log.lost;
        public int Sent=>log.transmissions;
        public int Recovered=>log.recovered;
        public bool Automatic=>log.programs.Count>0;
        SurveyGrid.Received received;
        internal const int MapCadence=2;

        public bool Mapping(K k)
        {
            foreach(var p in log.programs)if(p.sensor==k)return p.mapping;
            return false;
        }

        public bool MapNewAreas(K k,bool enable)
        {
            if(!SurveyGrid.Supports(k) || Broken || Bus.First(k)==null)return false;
            if(Mapping(k)==enable)return true;
            if(!enable)return Series(k,0);
            if(Interval(k)>0)return Notify("Для этого прибора уже идёт серия по времени");
            log.programs.Add(new Schedule{sensor=k,period=MapCadence,next=MapCadence,mapping=true});
            return Notify(PartSpec.Get(k).Code+"   ·   съёмка новых районов",true);
        }

        public bool Visited(K k)
        {
            int sector=SurveyGrid.Index(site.Latitude,site.Longitude);
            received??=new SurveyGrid.Received();
            if(received.Has(Archive,site.Body.Id,k,sector))return true;
            // Keep the ship side live. Losing the recorder or discarding an unsent
            // packet must release its sector, even after reloading the flight.
            foreach(var item in log.records)
            {
                var r=item.data;
                if(r.kind==k && r.body==site.Body.Id && sector==SurveyGrid.Index(r.latitude,r.longitude))return true;
            }
            return false;
        }

        public int Interval(K k)
        {
            foreach(var p in log.programs)if(p.sensor==k)return p.period;
            return 0;
        }
        public IReadOnlyList<Specimen> Records=>log.records;
        public bool PreferRecorder {get=>log.recorder;set=>log.recorder=value;}
        public bool Relay {get=>log.relay;set=>log.relay=value;}
        public string Message {get;private set;}
        public double RadioLoad {get;private set;}
        public int Revision {get;private set;}
        public string FlightId=>log.flight;
        public Specimen Active
        {
            get
            {
                Specimen oldest=null;
                foreach(var item in log.records)if(item.pending)
                {
                    if(item.first)return item;
                    oldest??=item;
                }
                return oldest;
            }
        }

        public SciencePayload(ResearchArchive archive,double3 stationUp,Func<double3,Survey> geography,
            in ScienceSite initial,VehicleStage initialStage,bool capsule=false,bool destroyed=false,string saved=null,SurveyWorlds worlds=null)
        {
            Archive=archive;
            station=stationUp;
            if(worlds!=null && geography!=null)throw new ArgumentException("Supply only one terrain adapter");
            this.worlds=worlds??new SurveyWorlds();
            // The original delegate describes the home atlas only.
            if(geography!=null)this.worlds.WithSurface(PlanetScienceProfile.Home,geography);
            log=saved==null?new Log():Decode(saved);
            bool legacy=log.version==2;
            if(legacy)log.devices=new ModuleSwitches();
            Bus=new ScienceBus(log.cells,log.devices);
            site=initial;
            stage=initialStage;
            detached=capsule;
            log.broken|=destroyed;
            Bus.Connect(stage,capsule,Broken,saved==null);
            clearance=PlanetScienceProfile.Separation(Bus.Parts);
            if(saved!=null)Validate();
            else if(Bus.First(K.Telescope)!=null)Aim(1,true);
            if(legacy && log.deployed)
                foreach(var p in Bus.Parts)if(p.kind==K.SolarWing && !Bus.Enclosed(p.id))log.devices.wings.Add(p.id);
            log.devices.Attach(Bus,saved!=null && !legacy,log.version<4);
            log.version=4;
            Bus.Sample(site,station,Archive.LinkEquipment);
        }

        public static bool Installed(VehicleStage stage)
        {
            if(stage!=null)foreach(var p in stage.Parts)if(p.Spec.Equipment)return true;
            return false;
        }

        public Survey Terrain()=>worlds.Terrain(site);
        const string UnderCover="Сначала сбрось створки N2";
        public string Blocked(K k)
        {
            if(Broken)return "Груз утрачен";
            if(Bus.First(k)==null)return "Прибор отсутствует";
            // Gravity and magnetic field measurements can be taken from inside the shroud.
            if(k!=K.Gravimeter && k!=K.Magnetometer && !Bus.Exposed(k))return UnderCover;
            string why=site.Blocked(k,worlds.Mapped(site.Body.Id));
            if(why!=null)return why;
            if(k==K.Telescope && new ScienceSky(site,Target).Obstacle is { } obstacle)return "Цель закрыта   /   "+obstacle;
            if(Bus.Charge<Experiment.For(k).Joules)return Bus.Capacity==0?"Нет батареи":"Недостаточно энергии";
            if(Carrier(k)==null)return k==K.Sampler?"Контейнер уже заполнен":"Память заполнена";
            return null;
        }

        public int Used(int id)
        {
            int n=0;
            foreach(var p in log.records)if(p.carrier==id)n++;
            return n;
        }

        VehiclePart Free(K k)
        {
            foreach(var p in Bus.Parts)
                if(p.kind==k && Used(p.id)<ScienceSpec.For(p.Spec).Slots)return p;
            return null;
        }

        Specimen Reusable()
        {
            foreach(var p in log.records)
                if(p.sent && !p.data.Physical && Archive.Lookup(p.data.id)!=null)return p;
            return null;
        }

        public K Memory=>Bus.First(K.FlightComputer)!=null?K.FlightComputer:K.Cabin;

        public VehiclePart Carrier(K k)
        {
            if(k==K.Sampler)return Free(k);
            var slot=PreferRecorder?Free(K.Recorder)??Free(Memory):Free(Memory)??Free(K.Recorder);
            return slot??(Reusable() is { } copy?Bus.Find(copy.carrier):null);
        }

        bool Notify(string message,bool ok=false){Message=message;Revision++;return ok;}

        public bool Capture(K k)
        {
            if(OpticalTrain.Dedicated(k))return Notify("Открой видоискатель");
            string reason=Blocked(k);
            if(reason!=null)return Notify(reason);
            var terrain=Terrain();
            if(k==K.Radar && !terrain.Valid)return Notify("Нет отражения в этой точке");
            var data=ScienceReading.Measure(k,site,terrain,Target);
            if(k==K.Magnetometer)data.third=MagneticQuality;
            return StoreReading(data,Experiment.For(k).Joules);
        }

        bool StoreReading(ScienceReading data,int joules)
        {
            var k=data.kind;
            data.flight=log.flight;
            data.id=Guid.NewGuid().ToString("N");
            var item=new Specimen{data=data,carrier=Carrier(k).id,pending=Relay};
            var spec=ScienceSpec.For(Bus.Find(item.carrier).Spec);
            if(Used(item.carrier)==spec.Slots)log.records.Remove(Reusable());
            Bus.Flow(-joules);
            log.records.Add(item);
            if(profileBody==data.body)ObserveProfile(data);
            Notify(PartSpec.Get(k).Code+"   ·   "+Bus.Find(item.carrier).Spec.Code+"   ·   записано",true);
            Recover();
            return true;
        }

        public bool Series(K k,int seconds)
        {
            if(seconds<0 || seconds>3600 || k==K.Sampler || k<K.Gravimeter || k>K.Magnetometer || Bus.First(k)==null)return false;
            log.programs.RemoveAll(p=>p.sensor==k);
            if(seconds==0)return Notify("Серия остановлена",true);
            log.programs.Add(new Schedule{sensor=k,period=seconds,next=seconds});
            return Notify(PartSpec.Get(k).Code+"   ·   шаг "+seconds+" с",true);
        }

        // Start on the same accepted tick, leaving unrelated schedules unchanged.
        // Energy, stage retention and availability still apply to each instrument.
        public bool LoadSeries(int seconds)
        {
            if(seconds<=0 || seconds>3600 || Broken || Bus.First(K.Pyrometer)==null ||
               Bus.First(K.ImpactProbe)==null)return Notify("Для синхронизации нужны D3 и T1");
            Series(K.Pyrometer,seconds);
            Series(K.ImpactProbe,seconds);
            return Notify("D3 и T1    /    общий шаг "+seconds+" с",true);
        }

        public void StopAll()
        {
            log.programs.Clear();
            Notify("Серии остановлены",true);
        }

        public bool Queue(Specimen p,bool send)
        {
            if(p==null || !log.records.Contains(p) || p.sent)return false;
            p.pending=send;
            if(!send)p.first=false;
            return Notify(send?"В очереди на передачу":"Передача приостановлена",true);
        }

        public int QueueAll()
        {
            int count=0;
            foreach(var p in log.records)if(!p.sent && !p.pending){p.pending=true;count++;}
            Notify("Добавлено в очередь   "+count,true);
            return count;
        }

        public bool AtRisk(Specimen item)=>!item.sent && Bus.Find(item.carrier) is { } p && !stage.StaysAboard(p);

        public int Exposed
        {
            get
            {
                int n=0;
                foreach(var p in log.records)if(AtRisk(p))n++;
                return n;
            }
        }

        // Rescue unsent data in acquisition order. A transfer changes only the
        // physical carrier. The packet id and partial radio progress survive.
        public int Secure(bool automatic=false)
        {
            int moved=0;
            foreach(var p in log.records)
            {
                if(!AtRisk(p) || p.data.Physical)continue;
                VehiclePart target=null;
                foreach(var slot in Bus.Parts)
                {
                    if(slot.kind is not (K.Cabin or K.FlightComputer or K.Recorder) || !stage.StaysAboard(slot))continue;
                    if(Used(slot.id)>=ScienceSpec.For(slot.Spec).Slots)continue;
                    target=slot;
                    if(slot.kind==Memory)break;
                }
                if(target==null)break;
                p.carrier=target.id;
                moved++;
            }
            if(moved>0 || !automatic)Notify("Перенесено   "+moved+"    /    Под риском   "+Exposed,true);
            return moved;
        }

        public bool Move(Specimen item)
        {
            if(item==null || item.data.Physical || !log.records.Contains(item))return false;
            var target=Free(Bus.Find(item.carrier).kind==K.Recorder?Memory:K.Recorder);
            if(target==null)return Notify("Нет свободного места на другом носителе");
            item.carrier=target.id;
            return Notify("Перенесено в "+target.Spec.Code,true);
        }

        public bool Discard(Specimen p)
        {
            if(p==null || !log.records.Remove(p))return false;
            return Notify("Запись удалена с борта",true);
        }

        public bool Extend(bool value)
        {
            if(!Bus.HasWing)return false;
            if(value && !Bus.Exposed(K.SolarWing))return Notify(UnderCover);
            if(value && Bus.Capacity==0)return Notify("Для привода нужна батарея");
            if(value && site.DynamicPressure>ScienceBus.WingLimit)return Notify("Слишком большой напор");
            Bus.SetAll(value);
            Bus.Sample(site,station,Archive.LinkEquipment);
            return Notify(value?"S8   ·   Раскрытие крыльев":"S8   ·   Складывание",true);
        }

        void Rewire(VehicleStage current,bool capsule,bool destroyed)
        {
            log.broken|=destroyed;
            RadioRevision++;
            stage=current;
            detached=capsule;
            Bus.Connect(stage,detached,Broken,false);
            log.devices.Attach(Bus,false);
            for(int i=log.records.Count-1;i>=0;i--)
            {
                var p=log.records[i];
                if(Bus.Find(p.carrier)!=null)continue;
                if(!p.sent || p.data.Physical && Archive.Lookup(p.data.id)?.Returned!=true)log.lost++;
                log.records.RemoveAt(i);
            }
            if(Bus.First(K.Recorder)==null)PreferRecorder=false;
            RadioLoad=0;
            LightingLoad=0;
            log.programs.RemoveAll(p=>Bus.First(p.sensor)==null);
            Notify(Broken?"Разрушение   ·   груз утрачен":"Состав борта изменился");
        }

        void Recover()
        {
            if(site.Body.Id!=PlanetScienceProfile.Home || site.Mode is not (SiteMode.Ground or SiteMode.Water) || Broken ||
               Archive.Error!=null)return;
            int before=Archive.Points,count=0;
            foreach(var p in log.records)
            {
                if(Archive.Lookup(p.data.id)?.Returned==true || p.unreadable)continue;
                if(!Archive.Receive(p.data,true))
                {
                    if(p.data.HasImage && Archive.Error==null)
                    {
                        p.unreadable=true;p.pending=p.first=false;
                        Notify(Archive.Photos.Error);
                        continue;
                    }
                    Notify(Archive.Error);return;
                }
                p.sent=true;p.pending=p.first=false;
                count++;log.recovered++;
            }
            if(count>0)Notify("Возвращено   "+count+"    +"+(Archive.Points-before)+" науки",true);
        }

        void Radio(double seconds,double generation,in Downlink link)
        {
            double remaining=seconds;
            double on=0;
            if(link.State==LinkState.Ready && Archive.Error==null && Bus.Capacity>0)
            {
                while(remaining>0 && Active is { } p)
                {
                    double draw=link.Watts-generation;
                    double duration=math.min(remaining,(p.Size-p.uploaded)/link.Rate);
                    if(draw>0)duration=math.min(duration,Bus.Charge/draw);
                    Bus.Flow(-draw*duration);
                    on+=duration;
                    remaining-=duration;
                    p.uploaded+=link.Rate*duration;
                    if(p.Size-p.uploaded>1e-8)break;
                    int before=Archive.Points;
                    if(!Archive.Receive(p.data,false))
                    {
                        if(p.data.HasImage && Archive.Error==null)
                        {
                            p.pending=p.first=false;p.unreadable=true;
                            Notify(Archive.Photos.Error);
                            continue;
                        }
                        Notify(Archive.Error);break;
                    }
                    p.uploaded=p.Size;
                    p.pending=p.first=false;p.sent=true;log.transmissions++;
                    Notify("Венец принял "+PartSpec.Get(p.data.kind).Code+"    +"+(Archive.Points-before)+" науки",true);
                }
            }
            if(remaining>0)Bus.Flow(generation*remaining);
            RadioLoad=seconds>0?link.Watts*on/seconds:0;
        }

        void Tick(in ScienceSite next,bool rails)
        {
            double dt=(double)(next.Frame.Instant.Total-site.Frame.Instant.Total);
            if(dt>0 && Bus.First(K.Magnetometer)!=null)
            {
                double alignment=math.min(math.dot(next.Attitude.c1,site.Attitude.c1),math.dot(next.Attitude.c0,site.Attitude.c0));
                settled=alignment>=math.cos(math.radians(1)*math.min(3,dt))?settled+dt:0;
            }
            var previous=site;
            var prior=Bus.Link;
            site=next;
            bool open=Bus.Deployed;
            Bus.Sample(site,station,Archive.LinkEquipment);
            if(open && !Bus.Deployed)Notify("Защита от напора   ·   S8 складываются");
            if(dt<=0)return;
            SupplyDevices(dt,rails?RadioBoundary(previous,prior,dt):0,prior);
            if(Archive.Profile && site.Mode==SiteMode.Flight && !site.Air.Vacuum)SampleProfile();
            if(!Automatic)return;
            foreach(var program in log.programs)
            {
                program.next-=dt;
                if(program.next>1e-8)continue;
                // Move to the next grid point. A long jump must not duplicate a single measurement.
                program.next+=program.period*Math.Max(1,1+Math.Floor(-program.next/program.period));
                if(program.mapping && Visited(program.sensor))continue;
                if(Blocked(program.sensor)==null)Capture(program.sensor);
            }
        }

        public void Advance(in ScienceSite now,VehicleStage retained,bool capsule,bool destroyed,bool rails)
        {
            if(Broken)return;
            if(retained!=stage || capsule!=detached || destroyed)
            {
                Rewire(retained,capsule,destroyed);
                clearance=PlanetScienceProfile.Separation(Bus.Parts);
                settled=0;
            }
            if(Broken)return;
            using var pass=Archive.Delivery();
            decimal start=site.Frame.Instant.Total,span=now.Frame.Instant.Total-start;
            if(span<0)throw new InvalidOperationException("Restore science and physics together");
            if(rails && span>2 && Bus.Capacity>0 && (Bus.Charge<Bus.Capacity || Automatic || Active!=null || log.devices.lamps.Count>0))
            {
                // Coast at high warp. Reconstruct actual positions on the accepted two-body arc.
                // Bound the integration cost after an unusually long frame.
                int count=(int)Math.Min(64,Math.Ceiling(span/2));
                var arc=new UniversalArc(now.Local,now.Body.Mu,now.Frame.Instant);
                for(int i=1;i<count;i++)
                {
                    var date=SimulationInstant.FromSeconds(start+span*i/count);
                    if(!arc.TryAt(date,out var state))break;
                    var frame=CelestialEphemeris.EvaluateAll(now.Frame.System,date);
                    Tick(new ScienceSite(frame,now.Primary,state,now.Attitude),true);
                }
            }
            Tick(now,rails);
            Recover();
        }

        public string Save()
        {
            log.deployed=Bus.Deployed;
            string json=JsonUtility.ToJson(log);
            return CelestialSystem.Hash(json)+" "+json;
        }

        static Log Decode(string encoded)
        {
            if(encoded.Length<66 || encoded[64]!=' ' ||
               encoded.Substring(0,64)!=CelestialSystem.Hash(encoded.Substring(65)))
                throw new InvalidDataException("Science checksum");
            var state=JsonUtility.FromJson<Log>(encoded.Substring(65));
            if(state==null || (state.version!=2 && ((state.version!=3 && state.version!=4) || state.devices==null)) || state.programs==null || state.cells==null || state.records==null ||
               state.cells.Exists(c=>c==null))throw new InvalidDataException("Science schema");
            return state;
        }

        void Validate()
        {
            if(Bus.First(K.Telescope)!=null && (Target<0 || Target>=site.Frame.System.Count || Target==site.Primary))
                throw new InvalidDataException("Invalid target");
            if(!Guid.TryParseExact(log.flight,"N",out _) || log.lost<0 || log.recovered<0 || log.transmissions<0 ||
               log.deployed && !Bus.HasWing)throw new InvalidDataException("Science state");
            var programmed=new HashSet<K>();
            foreach(var q in log.programs)
                if(q==null || !programmed.Add(q.sensor) || q.period<1 || q.period>3600 ||
                    q.sensor<K.Gravimeter || q.sensor==K.Sampler || q.sensor>K.Magnetometer ||
                    q.mapping && (q.period!=MapCadence || !SurveyGrid.Supports(q.sensor)) ||
                    Bus.First(q.sensor)==null || !(q.next>0 && q.next<=q.period+1e-7))
                    throw new InvalidDataException("Invalid acquisition schedule");
            var ids=new HashSet<string>();
            foreach(var p in Bus.Parts)
            {
                double cap=ScienceSpec.For(p.Spec).BatteryJ;
                if(cap==0)continue;
                if(log.cells.FindAll(c=>c.part==p.id).Count!=1)throw new InvalidDataException("Missing battery");
                double q=log.cells.Find(c=>c.part==p.id).joules;
                if(!(q>=0 && q<=cap+.00001))throw new InvalidDataException("Battery state");
            }
            foreach(var c in log.cells)if(ScienceSpec.For(Bus.Find(c.part).Spec).BatteryJ==0)
                throw new InvalidDataException("Not a battery");
            bool priority=false;
            var used=new Dictionary<int,int>();
            foreach(var p in log.records)
            {
                if(p==null || !Experiment.Valid(p.data) || log.flight!=p.data.flight || !ids.Add(p.data.id) ||
                   p.data.Instant.Total>site.Frame.Instant.Total || !(p.uploaded>=0 && p.uploaded<=p.Size) ||
                   p.sent && p.pending || Bus.Find(p.carrier)==null)throw new InvalidDataException("Invalid packet");
                if(p.first)
                {
                    if(priority || !p.pending)throw new InvalidDataException("Invalid radio priority");
                    priority=true;
                }
                var carrier=Bus.Find(p.carrier);
                used.TryGetValue(p.carrier,out int n);
                used[p.carrier]=++n;
                if(n>ScienceSpec.For(carrier.Spec).Slots || p.data.Physical!=(carrier.kind==K.Sampler))
                    throw new InvalidDataException("Invalid carrier");
            }
        }
    }
}

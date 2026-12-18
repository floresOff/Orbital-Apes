using System;
using UnityEngine;
using Unity.Mathematics;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Geometry belongs to the accepted flight state. No transforms, camera target or wall time.
    public enum SiteMode { Flight, Stand, Ground, Water }
    public readonly struct ScienceSite
    {
        public const double RadarRange=250000;
        public readonly CelestialSnapshot Frame;
        public readonly int Primary;
        public readonly Cartesian Local;
        public readonly double3x3 Attitude;
        public readonly double3 FixedUp;
        public readonly AtmosphericSample Air;
        public readonly ThermalState? Heat;
        public readonly double HeatFlux;
        public readonly bool EngineFiring;
        public readonly StellarLight Light;
        public readonly SiteMode Mode;
        public readonly double Gravity, Speed, Latitude, Longitude, SolarElevation;
        public BodyDefinition Body=>Frame[Primary].Body;
        public bool KnownGas=>Air.Supported || Body.PressurePa==0;
        public double DynamicPressure=>Air.Density*Speed*Speed*.5;
        public double3 Observer=>Frame[Primary].Position+Local.Position;

        public ScienceSite(CelestialSnapshot frame,int primary,Cartesian relative,double3x3 attitude,SiteMode mode=SiteMode.Flight,
            ThermalState? heat=null,double heatFlux=0,bool engineFiring=false)
        {
            Frame=frame;
            Primary=primary;
            Local=relative;
            Heat=heat;
            HeatFlux=heatFlux;
            EngineFiring=engineFiring;
            Attitude=attitude;
            Mode=mode;
            var centre=frame[primary];
            var up=math.normalize(relative.Position);
            FixedUp=math.mul(math.transpose(centre.Rotation.Axes),up);
            Coordinates(FixedUp,out Latitude,out Longitude);
            Air=PhysicalAir.Relative(centre.Body,relative.Position,frame.Instant);
            Speed=Air.Vacuum?0:math.length(relative.Velocity-Air.Velocity);
            Gravity=math.length(GravityField.Relative(centre.Body,relative.Position));
            Light=new StellarLight(frame,centre.Position+relative.Position);
            SolarElevation=math.degrees(math.asin(math.clamp(math.dot(up,Light.Direction),-1,1)));
        }

        public static void Coordinates(double3 up,out double latitude,out double longitude)
        {
            double horizontal=math.length(up.xz);
            latitude=math.degrees(math.atan2(up.y,horizontal));
            longitude=horizontal<1e-14?0:math.degrees(math.atan2(up.x,-up.z));
        }

        public static ScienceSite Accepted(CelestialSnapshot date,ProbeFlight sim)
        {
            if(!date.Instant.Equals(sim.State.Instant)) throw new ArgumentException("Science clock mismatch");
            var mode=sim.Recovery.Success?(sim.Recovery.Water?SiteMode.Water:SiteMode.Ground)
                :sim.Powered && !sim.Motor.Released?SiteMode.Stand:SiteMode.Flight;
            bool thermal=sim.Mode==PhysicsMode.Active && sim.Aircraft!=null;
            return new ScienceSite(date,sim.State.Primary,sim.Field.Multiple?
                sim.State.RelativeTo(date,sim.State.Primary):sim.Working,sim.State.Attitude,mode,
                thermal?sim.AirState.Heat:null,thermal?sim.Loads.Flux:0,sim.Powered && sim.Motor.Spool>0);
        }

        // Do not pretend that a missing atmosphere model is an observation of vacuum.
        public string Blocked(K k,bool surveyed)=>k switch
        {
            K.Magnetometer when !new PlanetScienceProfile(Body).TestDipole=>"Нет тестовой модели поля",
            K.Pyrometer when Heat==null=>"Нужна активная тепловая модель",
            K.Barometer or K.Thermometer or K.Densimeter or K.Anemometer or K.ImpactProbe or K.VacuumGauge
                when !KnownGas=>"Нет модели газа для этого мира",
            K.Barometer or K.Thermometer or K.Densimeter or K.Anemometer or K.ImpactProbe
                when Air.Vacuum=>"Нет газа. Нужен вакуумметр",
            K.Anemometer when !new PlanetScienceProfile(Body).WindModel=>"Нет модели ветра",
            K.VacuumGauge when Air.Pressure>1000=>"Давление выше 1 000 Па",
            K.Radar when !surveyed=>"Нет отражающей поверхности",
            K.Radar when Air.Altitude>RadarRange=>"Вне дальности 250 км",
            K.Sampler when Mode==SiteMode.Flight=>"Нужна мягкая посадка",
            K.Sampler when Mode==SiteMode.Stand=>"Стартовый стол закрывает грунт",
            _=>null
        };
    }

    // Adapter boundary for the terrain atlas. A default value means no ground fix.
    public readonly struct Survey
    {
        public readonly int Region,Biome,Water,Climate,Relief;
        public readonly double Height,Slope,WaterDepth;
        public readonly bool Valid;
        public Survey(int region,int biome,int water,int climate,int relief,double height,double slope,double waterDepth=-1)
        {
            Valid=true;
            Region=region;Biome=biome;Water=water;Climate=climate;Relief=relief;
            Height=height;Slope=slope;WaterDepth=waterDepth;
        }
    }

    // One digital packet. Sensor-specific channels use SI except angles in degrees and visibility in %.
    // The sample itself is never part of a radio packet.
    [Serializable]
    public sealed class ScienceReading
    {
        public string id,flight,revision,body,name,target,targetName;
        public string plate;
        [NonSerialized] PhotoPlate cachedPlate;
        [NonSerialized] string cachedSource;
        public bool HasImage=>!string.IsNullOrEmpty(plate);
        public PhotoPlate Image
        {
            get
            {
                if(!HasImage || plate.Length>65536)return null;
                if(cachedSource!=plate)
                {
                    cachedSource=plate;
                    try{cachedPlate=JsonUtility.FromJson<PhotoPlate>(plate);}
                    catch(ArgumentException){cachedPlate=null;}
                }
                return cachedPlate;
            }
        }
        // Test instrument only. No relation to forces or the navigation solution.
        public double eastField,northField;
        public bool surveyOrbit;
        public double ErrorBand=>.1+4*math.square(1-third*.01);
        public bool UsableField=>kind==K.Magnetometer && mode==SiteMode.Flight && surveyOrbit && third>=75;
        public double range,rangeRate;
        public long seconds;
        public int model,nanos,region,biome,water,climate,relief;
        public double latitude,longitude,altitude,solarElevation,value,aux,third,waterDepth;
        public bool surveyed;
        public K kind;
        public SiteMode mode;
        // JsonUtility deserializes missing target strings as empty strings.
        // A plate is a separate observation even on the optical micrometer.
        public bool SameChannel(ScienceReading other)=>other!=null && body==other.body &&
            kind==other.kind && HasImage==other.HasImage && (!HasImage && kind!=K.Telescope || target==other.target);
        public SimulationInstant Instant=>new(seconds,nanos);
        public bool Physical=>kind==K.Sampler;

        internal static ScienceReading Header(K k,in ScienceSite site,in Survey survey)
        {
            var gas=site.Air;
            return new ScienceReading{
                model=PlanetScienceProfile.Model,revision=site.Frame.Revision,body=site.Body.Id,name=site.Body.Name,
                seconds=site.Frame.Instant.Seconds,nanos=site.Frame.Instant.Nanos,
                latitude=site.Latitude,longitude=site.Longitude,altitude=gas.Altitude,
                solarElevation=site.SolarElevation,mode=site.Mode,kind=k,
                surveyed=survey.Valid,waterDepth=survey.Valid?survey.WaterDepth:-1,region=survey.Region,biome=survey.Biome,water=survey.Water,
                climate=survey.Climate,relief=survey.Relief
            };
        }

        public static ScienceReading Measure(K k,in ScienceSite site,in Survey survey,int target=-1)
        {
            string reason=site.Blocked(k,survey.Valid);
            if(reason!=null)throw new InvalidOperationException(reason);
            var gas=site.Air;
            var light=site.Light;
            var r=Header(k,site,survey);
            switch(k)
            {
                case K.Magnetometer:
                    var profile=new PlanetScienceProfile(site.Body);
                    var field=profile.Field(site.FixedUp,gas.Altitude);
                    r.value=math.length(field);
                    r.aux=math.dot(field,site.FixedUp);
                    var tangent=new SolarSite(site.FixedUp,gas.Altitude+profile.Radius).East;
                    r.eastField=math.dot(field,tangent);
                    r.northField=math.dot(field,math.cross(site.FixedUp,tangent));
                    var orbit=new UniversalArc(site.Local,site.Body.Mu,site.Frame.Instant);
                    r.surveyOrbit=orbit.Periapsis>=profile.Radius+profile.GasTop &&
                        orbit.Apoapsis<=profile.Radius+450000;
                    break;
                case K.Gravimeter:
                    r.value=site.Gravity;
                    r.aux=math.length(site.Local.Position);
                    r.third=math.sqrt(2*site.Body.Mu/r.aux);
                    break;
                case K.Barometer:
                    r.value=gas.Pressure;r.aux=site.Body.PressurePa??0;
                    r.third=r.aux>0?100*r.value/r.aux:0;
                    break;
                case K.Densimeter:
                    r.value=gas.Density;r.aux=gas.Pressure;r.third=gas.Temperature;
                    break;
                case K.Thermometer:
                    r.value=gas.Temperature;r.aux=gas.Sound;r.third=gas.Temperature-273.15;
                    break;
                case K.Anemometer:
                    var wind=math.mul(math.transpose(site.Frame[site.Primary].Rotation.Axes),gas.Wind);
                    var east=new SolarSite(site.FixedUp,r.altitude+site.Body.Radius).East;
                    r.value=math.length(wind);r.aux=math.dot(wind,east);
                    r.third=math.dot(wind,math.cross(site.FixedUp,east));
                    break;
                case K.VacuumGauge:
                    r.value=gas.Pressure;r.aux=gas.Density;r.third=gas.Top;
                    break;
                case K.Radiometer:
                    r.value=light.DirectFlux;r.aux=light.Flux;r.third=light.Visibility*100;
                    break;
                case K.ImpactProbe:
                    r.value=site.DynamicPressure;r.aux=site.Speed;r.third=site.Speed/gas.Sound;
                    break;
                case K.Radar:
                    r.value=math.max(0,gas.Altitude-survey.Height);r.aux=survey.Height;r.third=survey.Slope;
                    break;
                case K.Pyrometer:
                    r.value=site.Heat.Value.Surface;
                    r.aux=site.Heat.Value.Core;
                    r.third=site.HeatFlux;
                    break;
                case K.Telescope:
                    var observation=new ScienceSky(site,target);
                    if(observation.Obstacle!=null)throw new InvalidOperationException(observation.Obstacle);
                    var body=site.Frame[target].Body;
                    r.target=body.Id;r.targetName=body.Name;
                    r.value=math.degrees(observation.Direction.Diameter);
                    r.aux=math.degrees(observation.Direction.Altitude);
                    r.third=math.degrees(observation.Direction.Azimuth);
                    r.range=observation.Range;r.rangeRate=observation.RangeRate;
                    break;
                case K.Sampler:
                    r.value=site.Gravity;r.aux=gas.Altitude;r.third=survey.Slope;
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(k));
            }
            return r;
        }

        public ScienceReading Copy()=>(ScienceReading)MemberwiseClone();
    }
}

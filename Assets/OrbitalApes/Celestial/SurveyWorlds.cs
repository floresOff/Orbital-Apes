using System;
using System.Collections.Generic;
using Unity.Mathematics;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Inputs belong to the catalogue ID. No fallback to the home terrain or
    // a fictitious zero-height ground measurement on another world.
    public sealed class SurveyWorlds
    {
        readonly Dictionary<string,Func<double3,Survey>> surfaces=new(StringComparer.Ordinal);

        public SurveyWorlds WithSurface(string body,Func<double3,Survey> sample)
        {
            if(string.IsNullOrWhiteSpace(body) || sample==null)throw new ArgumentException("Surface provider");
            surfaces.Add(body,sample);
            return this;
        }

        public bool Mapped(string id)=>surfaces.ContainsKey(id);
        public Survey Terrain(in ScienceSite site)=>surfaces.TryGetValue(site.Body.Id,out var provider)?
            provider(site.FixedUp):default;

        public static string Limitation(BodyDefinition body,K sensor,bool mapped)
        {
            var profile=new PlanetScienceProfile(body);
            return sensor switch
            {
                K.Radar when !mapped=>"У этого мира пока нет модели поверхности",
                K.Magnetometer when !profile.TestDipole=>"Нет тестовой модели поля",
                K.Anemometer when !profile.WindModel=>"Нет модели ветра",
                K.Densimeter or K.Barometer or K.Thermometer or K.ImpactProbe when profile.GasTop<=0=>
                    body.PressurePa==0?"У мира нет атмосферы":"Нет модели газа для этого мира",
                K.VacuumGauge when profile.GasTop<=0 && body.PressurePa!=0=>"Нет модели газа для этого мира",
                _=>null
            };
        }
    }

    // Isolated instrument rehearsal, not a second simulation clock. The initial
    // conditions derive from the chosen body's radius, mu and equatorial plane.
    // Every sample goes through the same ephemeris and real science bus as flight.
    public sealed class SurveyPass
    {
        public readonly int Primary;
        public readonly UniversalArc Arc;
        public readonly SciencePayload Rig;
        public readonly K Sensor;
        public readonly double Low,High;
        public readonly string Reason;
        const int Steps=144;
        int cursor;
        public bool Done=>cursor==Steps || Reason!=null;
        public SurveyPass(CelestialSnapshot origin,int primary,VehicleStage stage,K sensor,
            SurveyWorlds worlds,double3 receiverUp)
        {
            var centre=origin[primary];
            var body=centre.Body;
            if(body.Orbit==null || !SurveyGrid.Supports(sensor))throw new ArgumentException("Survey target");
            Primary=primary;Sensor=sensor;this.stage=stage;
            var profile=new PlanetScienceProfile(body);
            // The test orbit can change; the hardware range and body cannot.
            double clearance=profile.GasTop+20000;
            Low=Math.Max(clearance,body.Radius*.075);
            High=Low+.09*body.Radius;
            if(sensor==K.Radar && clearance<ScienceSite.RadarRange)
            {
                Low=Math.Max(clearance,Math.Min(Low,.6*ScienceSite.RadarRange));
                High=Low+Math.Min(.09*body.Radius,.98*(ScienceSite.RadarRange-Low));
            }
            double peri=body.Radius+Low,apo=body.Radius+High;
            double speed=Math.Sqrt(body.Mu*(2/peri-2/(peri+apo)));
            var first=new Cartesian(centre.Rotation.Axes.c0*peri,centre.Rotation.Axes.c1*speed);
            Arc=new UniversalArc(first,body.Mu,origin.Instant);
            var site=new ScienceSite(origin,primary,first,double3x3.identity);
            Rig=new SciencePayload(new ResearchArchive(),receiverUp,null,site,stage,worlds:worlds);
            Reason=SurveyWorlds.Limitation(body,sensor,worlds.Mapped(body.Id))??Rig.Blocked(sensor);
            if(Reason==null && !Rig.MapNewAreas(sensor,true))Reason="Прибор не поддерживает съёмку";
        }

        public void Advance(int budget)
        {
            if(budget<1)throw new ArgumentOutOfRangeException(nameof(budget));
            while(!Done && budget-- > 0)
            {
                var t=SimulationInstant.FromSeconds(Arc.Epoch.Total+(decimal)Arc.Period*(++cursor)/Steps);
                if(!Arc.TryAt(t,out var relative))throw new InvalidOperationException("Survey orbit");
                var frame=CelestialEphemeris.EvaluateAll(Rig.Site.Frame.System,t);
                Rig.Advance(new ScienceSite(frame,Primary,relative,double3x3.identity),stage,false,false,false);
            }
        }
        readonly VehicleStage stage;
    }
}

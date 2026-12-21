using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Celestial
{
    // One of several ways of proving a design. Already acquired flight evidence
    // remains useful when the prerequisite is learned later. Never spend points.
    public readonly struct ResearchRoute
    {
        public readonly string Task;
        public readonly bool Met;
        public readonly Discovery Source;
        internal ResearchRoute(string task,bool met,Discovery source=null)
        {Task=task;Met=met;Source=source;}
    }

    public sealed class Development
    {
        public readonly string Title,Icon,Codes;
        public readonly Development Parent,Alternative;
        public readonly int Index;
        public readonly bool Known,Inherited;
        public readonly IReadOnlyList<K> Parts;
        public readonly IReadOnlyList<ResearchRoute> Routes;
        public bool Accessible=>Parent==null || Parent.Known || Alternative?.Known==true;
        public int Branch=>Index==0?-1:(Index-1)/TechnologyTree.Length;
        public int Depth=>Index==0?0:1+(Index-1)%TechnologyTree.Length;

        internal Development(int index,Development parent,string title,string icon,K[] parts,
            ResearchRoute[] routes,bool legacy,Development alternative)
        {
            Parent=parent;Alternative=alternative;Index=index;Title=title;Icon=icon;
            Parts=Array.AsReadOnly(parts);Routes=Array.AsReadOnly(routes);
            foreach(var k in parts)Codes+=(Codes==null?"":"   ")+PartSpec.Get(k).Code;
            Inherited=legacy && parent!=null;
            Known=parent==null || Inherited || Accessible && Array.Exists(routes,r=>r.Met);
        }
    }

    // Built from the same programme events and observations as the agency,
    // contracts and workbench. A derived index, not another progression save.
    public sealed class TechnologyTree
    {
        public const int Length=5;
        public static readonly IReadOnlyList<string> Branches=Array.AsReadOnly(new[]
        {
            "Ракетная техника","Атмосфера","Автоматика","Посадка","Энергия и связь","Наблюдения"
        });
        readonly Development[] owner=new Development[PartSpec.All.Count];
        readonly List<Development> nodes=new();
        public readonly IReadOnlyList<Development> Nodes;
        public readonly int Available;
        public readonly ulong Parts;
        internal readonly long Sequence;
        internal readonly int Revision;
        public Development Project(K kind)=>owner[(int)kind];
        public bool Known(K kind)=>(uint)kind<owner.Length && (Parts&(1UL<<(int)kind))!=0;

        public Development Missing(in LaunchQuote invoice)
        {
            ulong mask=invoice.Modules&~Parts;
            if(mask==0)return null;
            foreach(var item in nodes)
                foreach(var k in item.Parts)if((mask&(1UL<<(int)k))!=0)return item;
            throw new InvalidOperationException("Unknown module in launch quote");
        }

        public Development Step(Development target)
        {
            while(!target.Accessible)target=target.Parent;
            return target;
        }

        internal TechnologyTree(SpaceProgram agency,bool previousRules=false)
        {
            var archive=agency.Fund.Archive;
            var graph=archive.Graph;
            var studies=archive.Results;
            Sequence=agency.Sequence;Revision=graph.Revision;
            var flights=F.None;
            for(int i=0;i<agency.Flights;i++)flights|=agency.Flight(i).feats;
            bool Flew(F f)=>(flights&f)==f;
            bool Read(K kind)=>studies.Studied(kind);
            var findings=new Dictionary<Q,Discovery>();
            foreach(var d in graph.Programs)
            {
                if(!findings.TryGetValue(d.Kind,out var current) ||
                   !current.Resolved && (d.Resolved || d.Ready && !current.Ready))
                    findings[d.Kind]=d;
            }
            ResearchRoute Test(Q q,string task)
            {
                findings.TryGetValue(q,out var d);
                return new ResearchRoute(task,d?.Resolved==true,d);
            }

            var first=new ResearchRoute("Подними ракету на 100 м над стартом",Flew(F.Ascent));
            var high=new ResearchRoute("Достигни 5 км над стартом",Flew(F.High));
            var space=new ResearchRoute("Покинь атмосферу Элирии",Flew(F.Space));
            var orbit=new ResearchRoute("Подними перицентр выше атмосферы",Flew(F.Orbit));
            var home=new ResearchRoute("Мягко верни капсулу после подъёма на 100 м",Flew(F.CrewReturn));
            var study=new ResearchRoute("Изучи в архиве показание прибора или пробу",studies.Has(Proof.Analysis));
            var packet=new ResearchRoute("Доставь в архив любое измерение",archive.Items.Count>0);
            var signal=new ResearchRoute("Доставь замер из полёта с высоты от 5 км",studies.Has(Proof.Signal));
            var atmosphere=new ResearchRoute("Изучи давление M1 или плотность M3",Read(K.Barometer)||Read(K.Densimeter));
            var sky=new ResearchRoute("Изучи снимок или измерение другого мира",studies.CelestialTarget);
            var shed=new ResearchRoute("Отдели отработавшую ступень в полёте",Flew(F.Separation));
            var field=new ResearchRoute("Привези и изучи пробу грунта или воды",studies.ReturnedSample);
            var profile=Test(Q.Uniform,"Проверь, постоянна ли плотность с высотой");
            var solar=Test(Q.Sunlight,"Проверь, хватит ли энергии на время тени");
            var report=Test(Q.MaxLoads,"Сравни пики напора и нагрева по D3 и T1");
            var transit=new ResearchRoute("Заверши виток без тяги",Flew(F.LongOrbit));
            var payload=new ResearchRoute("Отдели спутник на устойчивой орбите",Flew(F.Probe));
            var manned=new ResearchRoute("Выйди из кабины в открытый космос",Flew(F.Spacewalk));
            var image=new ResearchRoute("Изучи фотографию в галерее",studies.Photograph);
            var compression=Test(Q.Telemetry,"Испытай уплотнение пакетов связи");
            var scale=Test(Q.Scale,"Проверь масштаб высоты атмосферы");
            var laboratory=new ResearchRoute("Изучи газ в трёх слоях атмосферы",studies.Has(Proof.LocalLab));
            var heat=Test(Q.ThermalLag,"Изучи тепловую инерцию обшивки");

            // Only used while reading a v7/v8 programme for the first time.
            // Re-evaluate the exact old routes *and* their old dependencies.
            ResearchRoute Rule(ResearchRoute now,ResearchRoute previous)=>previousRules?previous:now;
            bool Kept(K kind)=>(agency.RetainedParts&(1UL<<(int)kind))!=0;

            ulong available=0;int count=0;
            Development node=null;
            Development link=null;
            void From(K kind,string title,string icon,K[] parts,params ResearchRoute[] ways)
            {
                link=owner[(int)kind]??throw new InvalidOperationException("Missing earlier development "+kind);
                Add(title,icon,parts,ways);
            }
            void Add(string name,string icon,K[] parts,params ResearchRoute[] routes)
            {
                node=new Development(nodes.Count,node,name,icon,parts,routes,agency.InheritedCatalogue || Kept(parts[0]),link);
                link=null;
                nodes.Add(node);
                foreach(var k in parts)
                {
                    if(owner[(int)k]!=null)throw new InvalidOperationException("Duplicate development "+k);
                    owner[(int)k]=node;
                    if(node.Known){available|=1UL<<(int)k;count++;}
                }
            }

            Add("Первый пуск","Rocket",new[]{K.Cabin,K.Chute,K.TankS,K.MotorS});
            var origin=node;

            Add("Разделение","Layers",new[]{K.Decoupler},first);
            Add("Большие баки","Gauge",new[]{K.TankL,K.Adapter},high,shed);
            Add("Высокая тяга","Rocket",new[]{K.MotorL},shed,profile,space);
            Add("Ускорители","Combine",new[]{K.Radial,K.Nose},Rule(orbit,space),report,laboratory);
            Add("Обтекатели","Fairing",new[]{K.Fairing},Rule(payload,orbit),heat,sky);

            node=origin;
            Add("Телеметрия","Radio",new[]{K.Battery,K.Whip,K.Barometer,K.Densimeter},first,study);
            Add("Метеостанция","Cloud",new[]{K.Thermometer,K.Anemometer},atmosphere,
                Rule(Test(Q.Habitat,"Проверь условия у поверхности"),home),
                Rule(Test(Q.Density,"Проверь спад плотности на 2 км"),space));
            From(K.MotorL,"Аэродинамика","Activity",new[]{K.ImpactProbe,K.Pyrometer},profile,
                new ResearchRoute("Изучи температуру воздуха M2",Read(K.Thermometer)),
                Rule(Test(Q.Density,"Проверь спад плотности на 2 км"),signal));
            From(K.Nose,"Разрежение","Pressure",new[]{K.VacuumGauge},
                Rule(new ResearchRoute("Выйди за атмосферу и изучи M1 или M3",space.Met && atmosphere.Met),space),
                Rule(laboratory,new ResearchRoute("",studies.Layers>=2)),report);
            Add("Высотомер","Scan",new[]{K.Radar},
                Rule(new ResearchRoute("Изучи разрежение вакуумметром",Read(K.VacuumGauge)),signal),
                Rule(field,orbit),scale);

            node=origin;
            Add("Автоматика","Cpu",new[]{K.FlightComputer},first,study);
            Add("Приборный отсек","Box",new[]{K.Truss,K.Rack},high,study);
            From(K.Thermometer,"Регистратор","Save",new[]{K.Recorder},packet,orbit);
            From(K.ImpactProbe,"Аккумуляторы","Battery",new[]{K.PowerBank},
                Rule(Test(Q.Economy,"Сравни питание передатчика на двух сериях"),signal),
                Rule(solar,profile),Rule(transit,orbit));
            Add("Дальний приём","SatelliteDish",new[]{K.DeepDish},sky,
                Rule(new ResearchRoute("Испытай сжатие пакетов и заверши виток",compression.Met && transit.Met,compression.Source),compression),
                Rule(Test(Q.Field,"Проверь поле на трёх участках витка"),payload));

            node=origin;
            Add("Теплозащита","HeatShield",new[]{K.Shield},high,home,profile);
            Add("Навигация","Eye",new[]{K.WorkLamp,K.Beacon},home,space,field);
            Add("Опоры","Target",new[]{K.LandingLeg},home,field,
                new ResearchRoute("Изучи радиовысоту H2",Read(K.Radar)));
            From(K.Thermometer,"Пробоотбор","Microscope",new[]{K.Sampler},field,Test(Q.Gas,"Оцени газовую постоянную атмосферы"),Test(Q.Habitat,"Проверь условия у поверхности"));
            From(K.PowerBank,"Поисковый свет","Aperture",new[]{K.Floodlight,K.Searchlight},field,
                image,Test(Q.Sample,"Проверь состав пробы грунта"));

            node=origin;
            Add("Световые ячейки","Sun",new[]{K.SolarTile},high,packet);
            Add("Радиометрия","Gauge",new[]{K.Radiometer},space,study);
            From(K.Recorder,"Гибкие ленты","Sun",new[]{K.SolarStrip},Rule(solar,orbit),
                new ResearchRoute("Изучи прямой поток L1",Read(K.Radiometer)));
            From(K.PowerBank,"Узкая связь","SatelliteDish",new[]{K.Dish},solar,
                Rule(compression,signal),
                Rule(new ResearchRoute("Отдели спутник и изучи тяготение G1",payload.Met && Read(K.Gravimeter)),orbit));
            Add("Солнечное крыло","Satellite",new[]{K.SolarWing},solar,transit,
                Rule(new ResearchRoute("Выведи станцию и изучи поток L1",Flew(F.Platform) && Read(K.Radiometer)),
                    new ResearchRoute("",Flew(F.Platform))));

            node=origin;
            Add("Гравиметрия","Globe",new[]{K.Gravimeter},space,study);
            From(K.Densimeter,"Первые камеры","Aperture",new[]{K.Telescope,K.PanCamera},
                Rule(manned,space),Rule(Test(Q.Habitat,"Проверь условия у поверхности"),atmosphere),
                new ResearchRoute("Изучи тяготение G1 или другой мир",Read(K.Gravimeter)||sky.Met));
            From(K.Radar,"Съёмка и поле","Magnet",new[]{K.Magnetometer,K.SurveyCamera},Rule(field,orbit),image,
                Test(Q.Gravity,"Сравни тяготение на разной высоте"));
            Add("Рефлектор","Telescope",new[]{K.Reflector},sky,Test(Q.Disk,"Сравни видимый размер диска"));
            Add("Обсерватория","Telescope",new[]{K.Observatory,K.Spectrograph},
                new ResearchRoute("Изучи Селену и Фобрис",studies.Has(Proof.DoubleMoon)),
                Test(Q.Diameter,"Оцени диаметр по наблюдениям"),
                new ResearchRoute("Изучи газовый или ледяной гигант",studies.Has(Proof.Giant)||studies.Has(Proof.Ice)));

            if(nodes.Count!=1+Branches.Count*Length || owner.Length>64 || Array.Exists(owner,n=>n==null))
                throw new InvalidOperationException("Incomplete vehicle catalogue");
            Parts=available;Available=count;Nodes=nodes.AsReadOnly();
        }
    }

    public sealed partial class SpaceProgram
    {
        TechnologyTree technologies;
        public bool InheritedCatalogue=>record.inheritedCatalogue;
        internal ulong RetainedParts=>record.retained;
        void RetainEarnedParts()
        {
            if(InheritedCatalogue)return;
            var old=new TechnologyTree(this,true);
            var now=new TechnologyTree(this);
            record.retained=old.Parts&~now.Parts;
        }
        public TechnologyTree Technology
        {
            get
            {
                if(technologies==null || technologies.Sequence!=Sequence ||
                    technologies.Revision!=Fund.Archive.Graph.Revision)
                    technologies=new TechnologyTree(this);
                return technologies;
            }
        }
    }
}

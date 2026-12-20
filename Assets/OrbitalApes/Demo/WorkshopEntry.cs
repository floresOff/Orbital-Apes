using System;
using System.Linq;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    // One small text index. No meshes, UI nodes or saved data in search results.
    internal sealed class WorkshopEntry
    {
        public static readonly string[] Groups={"Все детали","Управление","Баки","Двигатели","Конструкция","Возвращение","Энергия и связь","Наука"};
        public static readonly WorkshopEntry[] All=PartSpec.All.Select(s=>new WorkshopEntry(s)).ToArray();
        public readonly PartSpec Part;
        public readonly string Title,Detail;
        public readonly int Group;
        readonly string[] words;

        // On a small tile show what the part contributes, never a fallback
        // mass that could be mistaken for tank capacity or stored energy.
        public string Readout
        {
            get
            {
                if(Part.Capacity>0)return $"Топливо {Part.Capacity/1000:0.##} т";
                if(OpticalTrain.Fits(Part.Kind))
                {
                    var optic=OpticalTrain.For(Part.Kind);
                    return $"{optic.First}–{optic.Last} мм";
                }
                var equipment=ScienceSpec.For(Part.Kind);
                if(equipment.Antenna)
                {
                    double km=equipment.Range/1000;
                    return km>=1e9?$"{km/1e9:0.##} млрд км":km>=1e6?$"{km/1e6:0.##} млн км":$"{km:N0} км";
                }
                if(equipment.Area>0)return $"{equipment.Area:0.##} м² · {equipment.Efficiency*100:0}%";
                return Part.Kind switch
                {
                    K.Spectrograph=>$"{SpectralTrace.Bins} каналов",
                    K.FlightComputer=>"Без экипажа",
                    K.Sampler=>"Одна проба",
                    K.Fairing=>"Под груз",
                    K.ImpactProbe=>"Напор",
                    _=>Detail
                };
            }
        }

        public static int Category(PartSpec p)=>p.Control?1:p.Instrument || p.Kind==K.Spectrograph?7:p.Equipment?6:
            p.Motor?3:p.Capacity>0?2:p.Kind is K.Chute or K.Shield or K.LandingLeg?5:4;

        WorkshopEntry(PartSpec p)
        {
            Part=p;
            Group=Category(p);
            Title=p.Kind switch
            {
                K.Fairing=>"Обтекатель груза",
                K.Decoupler=>"Разделитель оси",
                _=>p.Name
            };
            Detail=p.Kind switch
            {
                K.Fairing=>"по размеру груза",
                K.Radial=>"на стенку бака",
                K.Nose=>"на боковой бак",
                K.Adapter=>"Ø 1,44 / 2 м",
                K.Shield=>"под кабиной",
                K.Cabin=>"1 место",
                K.Decoupler=>"между блоками",
                K.Chute=>"над кабиной",
                K.LandingLeg=>"на пояс C1",
                _ when p.Motor=>$"{p.Engine.Thrust(101325,1)/1000:0} кН",
                _ when p.Capacity>0=>$"{p.Capacity:N0} кг топлива",
                _=>ScienceSpec.For(p.Kind).Brief
            };
            // Search useful quantities and purposes, not mounting tips (e.g. a search
            // for a tank shouldn't suggest every component installed on one).
            string quantity=p.Instrument || p.Lamp?Detail:"";
            words=Terms($"{p.Code} {p.Name} {Title} {Groups[Group]} {quantity} {Purpose(p.Kind)}");
        }

        static string Fold(string s)=>s.ToLowerInvariant().Replace('ё','е');
        public static string[] Terms(string input)
        {
            string query=Fold(input.Trim());
            if(query.Length==0)return Array.Empty<string>();
            // Copying a code from a Russian label should work without changing layouts.
            if(query.Length>=2)
            {
                string number=query.Substring(1).TrimStart(' ','-');
                if(number.Length is 1 or 2 && number.All(char.IsDigit))
                {
                    char letter=query[0] switch
                    {
                        'а'=>'a','в'=>'b','с'=>'c','д'=>'d','е'=>'e','ф'=>'f','г'=>'g','н'=>'h','к'=>'k',
                        'л'=>'l','м'=>'m','о'=>'o','р'=>'p','т'=>'t',_=>query[0]
                    };
                    query=letter+number;
                }
            }
            return query.Split(new[]{' ','\t','-','«','»'},StringSplitOptions.RemoveEmptyEntries);
        }

        public bool Matches(string[] terms,int filter)
        {
            if(terms.Length==0)return filter==0 || filter==Group;
            // Match word starts. The Russian "щит" must not match "защита"
            // on the payload fairing, for example.
            foreach(string term in terms)
            {
                bool found=false;
                foreach(string word in words)
                    if(word.StartsWith(term,StringComparison.Ordinal)){found=true;break;}
                if(!found)return false;
            }
            return true;
        }

        static string Purpose(K kind)=>kind switch
        {
            K.Cabin=>"пилот капсула экипаж",
            K.FlightComputer=>"беспилотный спутник зонд автомат",
            K.Chute=>"посадка спасение",
                K.LandingLeg=>"опоры ножки посадочная шасси лапы стойка амортизатор заря C1",
            K.TankS or K.TankL=>"топливо горючее",
            K.MotorS or K.MotorL=>"мотор тяга",
            K.Decoupler=>"осевой отделение ступени сброс",
            K.Radial=>"радиальный боковое крепление сброс ускорителей",
            K.Shield=>"теплозащита аблятор экран защита нагрев",
            K.Fairing=>"раскрываемый полезная нагрузка защита",
            K.Nose=>"носовой конус",
            K.Truss=>"рама каркас",
            K.Rack=>"пояс крепление приборов",
            K.Battery or K.PowerBank=>"заряд аккумулятор батарея питание электричество",
            K.WorkLamp or K.Floodlight or K.Beacon or K.Searchlight=>
                "освещение свет фара фонарь прожектор подсветка лампа маяк light led",
            K.SolarStrip or K.SolarTile or K.SolarWing=>"солнечные панели панель генератор питание электричество",
            K.Whip or K.Dish or K.DeepDish=>"радио передача данных антенна",
            K.Recorder=>"данные записи память хранилище",
            K.Gravimeter=>"гравитация ускорение датчик",
            K.Barometer or K.Densimeter or K.Anemometer=>"атмосфера воздух датчик",
            K.Thermometer or K.Pyrometer=>"датчик температура",
            K.VacuumGauge=>"датчик вакуума остаточное давление",
            K.Radiometer=>"освещение излучение датчик",
            K.Radar=>"радар высота датчик",
            K.ImpactProbe=>"динамическое давление воздуха",
            K.Sampler=>"образец грунта почва",
            K.Magnetometer=>"магнитное поле",
            K.PanCamera or K.SurveyCamera=>"фотокамера оптика снимок съёмка",
            K.Telescope or K.Reflector or K.Observatory=>"телескоп оптика камера съёмка фото",
            K.Spectrograph=>"спектрограф излучение",
            _=>""
        };
    }
}

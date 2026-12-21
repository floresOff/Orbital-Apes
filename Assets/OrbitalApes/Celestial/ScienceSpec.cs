using System;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Equipment ratings are balance data. Positions, radiation and gas samples
    // are read from the same world as the spacecraft, never from this table.
    public readonly struct ScienceSpec
    {
        public readonly double BatteryJ,Area,Efficiency,Watts,Range,Rate;
        public readonly int Slots;
        public readonly string Brief, Mounting;
        public bool Antenna=>Range>0;
        public double Throughput(double distance)=>!Antenna || distance>Range?0:
            Rate/(1+3*(distance/Range)*(distance/Range));

        internal ScienceSpec(string brief,string mounting,double wh=0,double area=0,double efficiency=0,
            double watts=0,double range=0,double rate=0,int slots=0)
        {
            Brief=brief;Mounting=mounting;BatteryJ=3600*wh;Area=area;Efficiency=efficiency;
            Watts=watts;Range=range;Rate=rate;Slots=slots;
        }

        public static ScienceSpec For(PartSpec spec)
        {
            if(spec==PartSpec.Get(spec.Kind))return For(spec.Kind);
            return spec.Kind switch
            {
                K.FlightComputer=>new("Без экипажа   ·   96 записей","Носитель снизу   ·   72 Вт·ч",wh:72,slots:96),
                K.SolarStrip=>new("0,98 м²  /  26 %   ·   48 Вт·ч","Сбоку, лицом к свету",wh:48,area:.98,efficiency:.26),
                _=>For(spec.Kind)
            };
        }

        public static ScienceSpec For(K kind)=>kind switch
        {
            K.WorkLamp or K.Floodlight or K.Beacon or K.Searchlight=>LampSpec.For(kind).Electrical(),
            K.Spectrograph=>new("65 каналов   ·   0,28–28 мкм","Вплотную под O4 или O5   ·   +620 Дж"),
            K.Observatory=>new("Осевой   ·   Ø 1,16 м","Над C0 или фермой   ·   3–36 м"),
            K.FlightComputer=>new("Без экипажа   ·   24 записи","Носитель снизу   ·   72 Вт·ч",wh:72,slots:24),
            K.Cabin=>new("Защищённая память","Возвращается с кабиной",slots:12),
            K.LandingLeg=>new("Одна выдвижная опора","На нижний пояс C1   ·   выпуск за 1,35 с"),
            K.Truss=>new("Открытая рама","В осевую колонну под H1"),
            K.Rack=>new("Приборный пояс","В осевую колонну под H1"),
            K.Battery=>new("60 Вт·ч","Сбоку на бак или ферму",wh:60),
            K.PowerBank=>new("480 Вт·ч","В осевую колонну",wh:480),
            K.SolarTile=>new("0,32 м²  /  24 %","Сбоку, лицом к свету",area:.32,efficiency:.24),
            K.SolarStrip=>new("1,2 м²  /  26 %","Сбоку, лицом к свету",area:1.2,efficiency:.26),
            K.SolarWing=>new("4,8 м²  /  28 %","Раскрой при малом напоре",area:4.8,efficiency:.28),
            K.Whip=>new("8 тыс. км  /  24 Вт","Ближняя связь   ·   сбоку",watts:24,range:8e6,rate:24),
            K.Dish=>new("1,8 млн км  /  95 Вт","Связь со спутниками   ·   сбоку",watts:95,range:1.8e9,rate:112),
            K.DeepDish=>new("1,8 млрд км  /  440 Вт","Дальняя связь   ·   сбоку",watts:440,range:1.8e12,rate:320),
            K.Recorder=>new("128 записей","Скопируй важное в C1 до сброса",slots:128),
            K.Gravimeter=>new("Поле тяготения","Измеряет g центрального тела"),
            K.Barometer=>new("Давление газа","Статическое давление в Па"),
            K.Thermometer=>new("Температура","Нужен окружающий газ"),
            K.Densimeter=>new("Плотность газа","Профиль атмосферы по высоте"),
            K.Anemometer=>new("Ветер","Скорость относительно грунта"),
            K.VacuumGauge=>new("Остаточный газ","Контроль разрежения в полёте"),
            K.Radiometer=>new("Поток света","Прямой свет с учётом затмений"),
            K.Radar=>new("Просвет","Высота над рельефом Элирии"),
            K.ImpactProbe=>new("Скоростной напор","Относительно воздуха"),
            K.Magnetometer=>new("Диполь · тест","Отнеси от двигателей и антенн на 1 м"),
            K.Pyrometer=>new("Нагрев обшивки","Тепловой поток и две температуры"),
            K.Telescope=>new("Снимки и диаметр диска","Фокус 250–2 000 мм   ·   Ø 212 мм"),
            K.PanCamera=>new("Горизонт и окружение","Фокус 10–40 мм   ·   Ø 9 мм"),
            K.SurveyCamera=>new("Береговая линия и рельеф","Фокус 65–520 мм   ·   Ø 98 мм"),
            K.Reflector=>new("Осевой отсек   ·   Ø 464 мм","Боковые створки   ·   Фокус 1,2–14,4 м"),
            K.Sampler=>new("1 проба  /  8 Вт·ч","Над C1   ·   крепления малых приборов",wh:8,slots:1),
            _=>default
        };
    }
}

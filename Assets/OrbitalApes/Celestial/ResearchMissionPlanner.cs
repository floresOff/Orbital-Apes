using System;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;

namespace OrbitalApes.Celestial
{
    // An estimate for one stage, one pass, no sunlight and a visible ground station.
    // These are recommendations only, never part of VehiclePlan validation.
    public readonly struct ResearchMissionPlanner
    {
        public readonly K Sensor;
        public readonly int Samples;
        public readonly bool Installed,Powered,Storage,Retrieval,Quiet;
        public readonly double BudgetWh;
        public readonly string Conditions,Interference;
        public bool Prepared=>Installed && Powered && Storage && Retrieval && Quiet;
        public ResearchMissionPlanner(Discovery task,ScienceManifest kit)
        {
            var r=task.Source.First;
            Sensor=r.kind;
            Samples=task.Kind switch
            {
                Q.MaxLoads or Q.ThermalLag=>4,Q.Polarity=>6,Q.Layers=>5,Q.Field or Q.RepeatProfile or Q.Scale or Q.Gas or Q.Diameter=>3,
                Q.Sample or Q.Transect=>1,_=>2
            };
            Installed=Array.IndexOf(kit.Sensors,Sensor)>=0;
            if(task.Partner is { } other)Installed&=Array.IndexOf(kit.Sensors,other)>=0;
            Storage=r.Physical?kit.Canisters>0:kit.Slots>=Samples;
            Retrieval=r.Physical?kit.Returns.Contains(Sensor):kit.Connected || kit.ReturningSlots>=Samples;
            BudgetWh=Samples*(r.Physical?Experiment.For(Sensor).Joules:kit.Cost(Sensor))/3600;
            if(task.Partner is { } second)
            {
                BudgetWh+=Samples*kit.Cost(second)/3600;
                Samples*=2;
                Storage=kit.Slots>=Samples;
                Retrieval=kit.Connected || kit.ReturningSlots>=Samples;
            }
            Powered=kit.BatteryWh>=BudgetWh;
            Quiet=Sensor!=K.Magnetometer || kit.Clearance>=.75;
            Conditions=task.Forecast is { } model?
                $"Новый рейс с M3. Изучи три слоя внутри диапазона {model.Bottom.altitude/1000:F2}–{model.Top.altitude/1000:F2} км. Шаг слоёв 1 км.":task.Conditions;
            Interference=Sensor switch
            {
                K.ImpactProbe or K.Pyrometer=>"Дай обоим приборам одинаковый шаг до старта. Начни на паузе. Пробы разных рейсов не образуют пару.",
                K.Magnetometer=>$"Разнос {kit.Clearance:F2} м. Желателен метр от двигателя и антенны. Передавай после съёмки.",
                K.Telescope=>"Цель — "+r.targetName+". Планируй серию на открытом участке орбиты. Диск может закрыть горизонт.",
                K.Sampler=>"Одна проба за рейс. Защити K1 при спуске. Радио доставит только паспорт.",
                K.Gravimeter=>"Набор высоты или вытянутая орбита. На круговой орбите разброс высот мал.",
                _=>"Снимай на подъёме до выхода из атмосферы. Потеря связи за горизонтом требует запаса памяти."
            };
        }
    }
}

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
                Q.Polarity=>6,Q.Layers=>5,Q.Field or Q.Scale or Q.Gas or Q.Diameter=>3,
                Q.Sample or Q.Transect=>1,_=>2
            };
            Installed=Array.IndexOf(kit.Sensors,Sensor)>=0;
            Storage=r.Physical?kit.Canisters>0:kit.Slots>=Samples;
            Retrieval=r.Physical?kit.Returns.Contains(Sensor):kit.Connected || kit.ReturningSlots>=Samples;
            BudgetWh=Samples*(r.Physical?Experiment.For(Sensor).Joules:kit.Cost(Sensor))/3600;
            Powered=kit.BatteryWh>=BudgetWh;
            Quiet=Sensor!=K.Magnetometer || kit.Clearance>=.75;
            Conditions=task.Conditions;
            Interference=Sensor switch
            {
                K.Magnetometer=>$"Разнос {kit.Clearance:F2} м. Желателен метр от двигателя и антенны. Передавай после съёмки.",
                K.Telescope=>"Цель — "+r.targetName+". Планируй серию на открытом участке орбиты. Диск может закрыть горизонт.",
                K.Sampler=>"Одна проба за рейс. Защити K1 при спуске. Радио доставит только паспорт.",
                K.Gravimeter=>"Набор высоты или вытянутая орбита. На круговой орбите разброс высот мал.",
                _=>"Снимай на подъёме до выхода из атмосферы. Потеря связи за горизонтом требует запаса памяти."
            };
        }
    }
}

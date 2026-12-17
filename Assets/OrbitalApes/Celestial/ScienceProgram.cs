using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // One cadence per installed sensor. Presets are shortcuts for the same
    // controls available by hand, never a separate sampling path.
    public sealed class ScienceProgram
    {
        public readonly string Name,Goal;
        public readonly IReadOnlyList<(K sensor,int period)> Steps;
        ScienceProgram(string name,string goal,params (K,int)[] steps)
        {
            Name=name;
            Goal=goal;
            Steps=System.Array.AsReadOnly(steps);
        }
        public static readonly ScienceProgram Air=new("Профиль атмосферы",
            "От давления на старте до разрежения на границе газа. Сравни плотность, температуру и ветер на подъёме.",
            (K.Densimeter,5),(K.Barometer,5),(K.Thermometer,5),(K.Anemometer,10),(K.VacuumGauge,5));
        public static readonly ScienceProgram Orbit=new("Орбитальная съёмка",
            "Сними переход через тень, сравни тяготение и высоту под аппаратом. Для зарядки раскрой крылья на орбите.",
            (K.Radiometer,30),(K.Gravimeter,60),(K.Radar,60),(K.VacuumGauge,300));
        public static readonly ScienceProgram Descent=new("Вход в атмосферу",
            "Сопоставь максимум напора с температурой обшивки. Сохрани приборы и питание на капсуле до посадки.",
            (K.ImpactProbe,2),(K.Pyrometer,2),(K.Densimeter,5),(K.Radar,10));
        public int Apply(SciencePayload payload,bool relay)
        {
            int n=0;
            foreach(var step in Steps)if(payload.Bus.First(step.sensor)!=null)n++;
            if(n==0 || payload.Bus.Capacity<=0)return 0;
            payload.StopAll();
            payload.Relay=relay;
            foreach(var s in Steps)payload.Series(s.sensor,s.period);
            return n;
        }
    }
}

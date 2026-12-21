using System;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Pure engineering replay. Does not advance the world, create readings,
    // transmit, consume flight resources or grant science.
    public sealed class BenchTrial
    {
        public readonly PartUpgrade Part;
        public readonly Discovery Source;
        public readonly int Load;
        public readonly double Stock,Fitted,Limit;
        public readonly string Units,Condition,Notes;
        public readonly bool Passed;
        internal readonly string Citation;

        public static BenchTrial Run(ScienceKnowledgeGraph graph,Kit kit,int load=1)
        {
            var part=PartUpgrade.For(kit);
            if((uint)load>2 || part==null || graph==null || part.Basis(graph) is not { } d)return null;
            return new BenchTrial(part,d,load);
        }

        // Ideal incidence. W/m² × m² × efficiency = W. No imaginary
        // continuously-tracking strip in flight: ScienceBus applies incidence.
        internal static double Output(ScienceSpec solar,double flux)=>solar.Area*solar.Efficiency*flux;
        internal static double Surplus(double sun,double shade)
        {
            var strip=ScienceSpec.For(K.SolarStrip);
            double load=ScienceSpec.For(K.Dish).Watts;
            return (Output(strip,sun)-load)/6-Math.Max(0,load-Output(strip,shade))/3;
        }

        BenchTrial(PartUpgrade part,Discovery d,int load)
        {
            Part=part;Source=d;Load=load;Citation=part.Key(d);
            var a=d.WitnessA;var b=d.WitnessB;
            var stock=ScienceSpec.For(part.Stock);
            var improved=ScienceSpec.For(part.Fitted);
            switch(part.Id)
            {
                case Kit.Recorder:
                    // Match SciencePayload.Free: one record = one slot.
                    var e=Experiment.For(a.kind);
                    int minutes=load==0?3:load==1?12:24;
                    int count=minutes*6;
                    Stock=Math.Min(count,stock.Slots);
                    Fitted=Math.Min(count,improved.Slots);
                    Limit=count;
                    Units="зап.";
                    Condition=$"{PartSpec.Get(a.kind).Code}   ·   {minutes} мин без связи   ·   шаг 10 с";
                    Notes=$"Нужно {count} записей, {count*e.KiB:N0} КиБ. На замеры уйдёт {count*e.Joules/3600.0:F1} Вт·ч. Память должна вместить весь ряд.";
                    Passed=Fitted==count && count*e.Joules<=improved.BatteryJ;
                    break;
                case Kit.Buffer:
                    // Before shadow we have ten minutes of measured daylight
                    // with an initially empty buffer. The overload test can
                    // also be run with a precharged pack in a dark chamber.
                    double watts=ScienceSpec.For(K.Dish).Watts;
                    int duration=load==0?10:load==1?20:45;
                    double Available(ScienceSpec spec)
                    {
                        double day=Output(spec,b.value);
                        double start=load==0?spec.BatteryJ:Math.Min(spec.BatteryJ,Math.Max(0,day-watts)*600);
                        double deficit=watts-(load==0?0:Output(spec,a.value));
                        return deficit<=0?duration:Math.Min(duration,start/deficit/60);
                    }
                    Stock=Available(stock);Fitted=Available(improved);Limit=duration;
                    Units="мин";
                    Condition=$"A9   ·   {watts:N0} Вт   ·   {duration} мин в тени";
                    Notes=load==0?"Тёмная камера. Вначале буфер заряжен полностью. Других батарей нет.":
                        $"Перед тенью 10 мин света, лента перпендикулярна лучам. Поток {b.value:N1} → {a.value:N1} Вт/м². Других батарей нет.";
                    Passed=Fitted>=duration;
                    break;
                case Kit.Composite:
                    // Expose a coupon at the T1 peak, with a stated test
                    // envelope for weak ascents and extreme external flights.
                    double flux=Math.Clamp(a.third,860000,1250000);
                    int seconds=load==0?12:load==1?24:60;
                    double Remaining(double ablator,out bool intact)
                    {
                        var hull=new RecoveryState{Shield=ablator};
                        var heat=new ThermalState(290,290,0);
                        for(int i=0;i<seconds*20;i++)heat=hull.Heat(heat,flux,290,1,.05);
                        intact=!hull.Hull.Failed;
                        return hull.Shield;
                    }
                    Stock=Remaining(part.Stock.Dry,out _);
                    Fitted=Remaining(part.Fitted.Dry,out bool safe);
                    Limit=part.Fitted.Dry;
                    Units="кг";
                    Condition=$"Остаток   ·   {seconds} с при {flux/1000:N0} кВт/м²";
                    Notes=$"Пик T1 {a.third/1000:N1} кВт/м². Стенд ограничен 860–1 250 кВт/м². Нужен целый корпус и запас от 3 кг.";
                    Passed=safe && Fitted>=3;
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(part));
            }
        }
    }
}

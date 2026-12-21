using K=OrbitalApes.Celestial.ModuleKind;
using E=OrbitalApes.Celestial.EngineeringCapability;

namespace OrbitalApes.Celestial
{
    // Rated flight electronics, not a change to the sensor or the stored bits.
    // Fewer framing intervals raise useful throughput. Efficient regulation cuts draw.
    public static class RadioEngineering
    {
        // Four co-located receivers give +6 dB in this point-link budget.
        // Solve for effective range only. Line of sight and watts are unchanged.
        public static double LinkDistance(double distance,E equipped)=>
            (equipped&E.ReceiverArray)!=0?distance*.5:distance;

        public static double Rate(double baseRate,E equipped)=>(equipped&E.PacketCoding)!=0?baseRate*1.20:baseRate;
        public static double Watts(double baseWatts,E equipped)=>(equipped&E.LowPower)!=0?baseWatts*.85:baseWatts;

        internal static (bool,string) Trial(Discovery d)
        {
            bool link=d.Grants==E.PacketCoding;
            var hardware=ScienceSpec.For(link?K.Whip:K.Dish);
            double volume=0;
            void Run(Evidence series)
            {
                foreach(var r in series.Samples)volume+=Experiment.For(r.kind).KiB;
            }
            Run(d.Source);
            if(d.Other!=null)Run(d.Other.Source);
            double baseline=volume/hardware.Rate;
            double candidate=volume/Rate(hardware.Rate,d.Grants);
            if(!link){baseline*=hardware.Watts;candidate*=Watts(hardware.Watts,d.Grants);}
            string unit=link?"с":"Дж";
            return (candidate<=.9*baseline,$"Стенд, {volume:F0} КиБ. Было {baseline:F2} {unit}, стало {candidate:F2} {unit}. "+
                (link?"Скорость A2 / A9 / A30 +20 %.":"Потребление A2 / A9 / A30 −15 %."));
        }
    }
}

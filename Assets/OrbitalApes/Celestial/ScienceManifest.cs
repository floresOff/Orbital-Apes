using System;
using System.Collections.Generic;
using System.Linq;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Planner only. The telemetry bus owns the actual state of charge, deployed
    // area, occultations and line of sight. These are engineering limits.
    public sealed class ScienceManifest
    {
        public readonly double BatteryWh,PeakWatts,Mass,Clearance,RadioWatts;
        public readonly int Slots,ReturningSlots,Canisters;
        public readonly K[] Sensors;
        public readonly HashSet<K> Returns=new();
        public readonly K Radio;
        public bool Connected=>Radio!=default;
        public readonly double Rate;

        public ScienceManifest(VehicleDrawing drawing,VehiclePlan plan,int step,double flux,double range,
            EngineeringCapability capabilities=0)
        {
            if(step<0 || step>(plan?.Stages.Count??0))throw new ArgumentOutOfRangeException(nameof(step));
            var modules=new HashSet<K>();
            var stage=plan?.Stages[0];
            var rack=drawing.parts.Find(p=>p.kind==K.Sampler);
            bool ComesBack(VehiclePart p)=>stage?.IsReturned(p)??(p.Spec.Returns || p.parent==rack?.id);
            IEnumerable<VehiclePart> parts=plan==null?drawing.parts:
                step==plan.Stages.Count?stage.Parts.Where(ComesBack):plan.Stages[step].Parts;
            Clearance=PlanetScienceProfile.Separation(parts as IReadOnlyList<VehiclePart>??parts.ToArray());
            foreach(var p in parts)
            {
                if(!p.Spec.Equipment && p.kind!=K.Cabin)continue;
                var spec=ScienceSpec.For(p.kind);
                if(p.Spec.Equipment)Mass+=p.Spec.Dry;
                if(p.Spec.Instrument)modules.Add(p.kind);
                bool returns=ComesBack(p);
                if(returns)Returns.Add(p.kind);
                BatteryWh+=spec.BatteryJ/3600;
                PeakWatts+=spec.Area*spec.Efficiency*flux;
                if(p.kind==K.Sampler)Canisters++;
                else
                {
                    Slots+=spec.Slots;
                    if(returns)ReturningSlots+=spec.Slots;
                }
                double speed=RadioEngineering.Rate(spec.Throughput(RadioEngineering.LinkDistance(range,capabilities)),capabilities);
                if(speed>Rate){Rate=speed;Radio=p.kind;}
            }
            RadioWatts=RadioEngineering.Watts(ScienceSpec.For(Radio).Watts,capabilities);
            Sensors=modules.OrderBy(k=>k).ToArray();
        }

        public double Cost(K sensor)
        {
            var rule=Experiment.For(sensor);
            return rule.Joules+(Connected?rule.KiB/Rate*RadioWatts:0);
        }
    }
}

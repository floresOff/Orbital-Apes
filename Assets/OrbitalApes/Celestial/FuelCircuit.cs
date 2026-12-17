using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One release can discard several sets with different burn durations.
    // Pool only equivalent opposing boosters. A D1 and its boosters may be
    // commanded in the same row without becoming a single magical tank.
    internal sealed class FuelCircuit
    {
        internal readonly int Stage;
        internal readonly bool Transfer;
        internal readonly VehiclePart[] Engines;

        FuelCircuit(int index,bool transfer,List<VehiclePart> parts,int row,Vector3 centre)
        {
            Stage=index;Transfer=transfer;
            Engines=parts.Where(p=>p.Spec.Motor).ToArray();
            if(Engines.Length==0)throw new StageConfigurationError(row,"Нет двигателя в блоке");
            double mass=0,thrust=0;
            Vector2 fuelOffset=default,forceOffset=default;
            foreach(var p in parts)
            {
                var a=new Vector2(p.position.x-centre.x,p.position.z-centre.z);
                mass+=p.Fuel;
                fuelOffset+=a*(float)p.Fuel;
                if(!p.Spec.Motor)continue;
                double force=p.Spec.Engine.Thrust(101325,p.ThrustFraction);
                forceOffset+=a*(float)force;
                thrust+=force;
            }
            if(mass<=0)throw new StageConfigurationError(row,"Заправь баки блока");
            if(fuelOffset.magnitude/mass>.005 || forceOffset.magnitude/thrust>.004)
                throw new StageConfigurationError(row,"Выбери противоположную пару");
        }

        internal static void Build(VehiclePlan plan,int index)
        {
            var stage=plan.Stages[index];
            var remaining=stage.Parts.Where(p=>index+1==plan.Stages.Count ||
                !plan.Stages[index+1].Parts.Contains(p)).ToList();
            var parts=new VehicleDrawing{parts=remaining};
            var radial=remaining.Where(p=>p.kind==ModuleKind.Radial).Select(p=>parts.Branch(p.id)).ToList();

            void Add(List<VehiclePart> hardware,bool transfer)
            {
                int id=plan.Circuits.Count;
                var circuit=new FuelCircuit(index,transfer,hardware,stage.ExitRow,stage.AxisOrigin);
                plan.Circuits.Add(circuit);
                foreach(var p in hardware)
                    if(p.Spec.Capacity>0)plan.TankBank.Add(p.id,id);
            }

            // Different engine settings, ignition times or inventories
            // imply different depletion times and must not be averaged.
            foreach(var group in radial.GroupBy(branch=>{
                var motor=branch.First(p=>p.Spec.Motor);
                return (motor.kind,motor.limiter,plan.Sequence.At(motor.id),branch.Sum(p=>p.Fuel));
            }))
            {
                var bank=group.SelectMany(branch=>branch).ToList();
                Add(bank,!bank[0].isolated);
                foreach(var p in bank)remaining.Remove(p);
            }
            if(remaining.Count>0)Add(remaining,false);
        }
    }
}

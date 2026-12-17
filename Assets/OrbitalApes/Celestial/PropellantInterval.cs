using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One immutable interval of constant engine membership and fuel routing.
    // The integrator advances a scalar mass until the FIRST supply runs out.
    // A speculative RK sample thus never mutates the committed tank ledger.
    public sealed class PropellantInterval
    {
        public readonly int Row,Index;
        public readonly VehicleStage Hardware;
        public readonly RocketEngine Engine;
        public readonly double Capacity,Pivot;
        public readonly bool FeedingAcross,Waiting;
        public readonly IReadOnlyList<VehiclePart> Engines;
        public readonly VehiclePlan Plan;
        readonly double[] initial,share;
        readonly int[] circuits;
        readonly VehiclePart[] tanks;

        PropellantInterval(VehiclePlan plan,int index,int row,double[] inventory)
        {
            Plan=plan;Index=index;Row=row;
            var stage=Hardware=plan.Stages[index];
            if(row<stage.EnterRow || row>=stage.ExitRow ||
               row!=stage.EnterRow && !plan.Sequence[row].Any(p=>p.Spec.Motor))
                throw new ArgumentException("Неверная команда двигателя");
            Waiting=row<stage.BurnRow;
            tanks=stage.Tanks;
            circuits=new int[tanks.Length];
            initial=inventory;
            if(initial.Length!=tanks.Length)throw new ArgumentException("Состав баков изменился");
            var reserves=new double[plan.Circuits.Count];
            for(int t=0;t<tanks.Length;t++)
            {
                if(!(inventory[t]>=0 && inventory[t]<=tanks[t].Fuel+1e-6))throw new ArgumentException("Запас бака");
                int c=circuits[t]=plan.TankBank[tanks[t].id];
                reserves[c]+=inventory[t];
            }
            // Open radial crossfeed drains the outermost live ring first.
            // Closed D2 groups and all axial boundaries isolate their fuel.
            var rates=new double[plan.Circuits.Count];
            var live=new List<VehiclePart>();
            double flow=0,vac=0,sea=0,arm=0;
            for(int c=0;c<plan.Circuits.Count;c++)
            {
                var bank=plan.Circuits[c];
                if(bank.Stage<index)continue;
                int supply=c;
                for(int n=c-1;n>=0;n--)
                {
                    var prior=plan.Circuits[n];
                    if(prior.Stage<index || !prior.Transfer)break;
                    // Independent rings do not feed a neighbouring pair
                    // released at the same time. They may feed their core.
                    if(prior.Stage==bank.Stage && bank.Transfer)continue;
                    if(reserves[n]>0)supply=n;
                }
                foreach(var p in bank.Engines)
                {
                    if(plan.Sequence.At(p.id)>row || reserves[supply]<=0)continue;
                    FeedingAcross|=supply!=c;
                    live.Add(p);
                    var e=p.Spec.Engine;
                    double rate=e.Flow*p.ThrustFraction;
                    rates[supply]+=rate;
                    flow+=rate;vac+=e.VacuumIsp*rate;sea+=e.SeaIsp*rate;
                    arm+=e.SeaIsp*rate*(p.position.y-stage.Base);
                }
            }
            Engines=live.AsReadOnly();
            share=new double[tanks.Length];
            if(live.Count==0)
            {
                // In a coast the fuel is carried with the stage even though
                // no valve is open. Waiting suppresses all burn demand.
                Engine=stage.Engine;Pivot=stage.Pivot;
                Capacity=Waiting?Supply(index,0):0;
                return;
            }
            var master=live[0].Spec.Engine;
            Engine=new RocketEngine(vac/flow,sea/flow,flow,master.Minimum,master.Rise,master.Fall,master.Gimbal,true);
            Pivot=.65*arm/sea;
            double seconds=double.PositiveInfinity;
            for(int c=0;c<rates.Length;c++)
                if(rates[c]>0)seconds=math.min(seconds,reserves[c]/rates[c]);
            Capacity=flow*seconds;
            for(int t=0;t<tanks.Length;t++)
            {
                int c=circuits[t];
                if(rates[c]>0)share[t]=rates[c]/flow*initial[t]/reserves[c];
            }
        }

        public long[] Save()=>Array.ConvertAll(initial,v=>math.aslong(v));

        public static PropellantInterval Restore(VehiclePlan plan,int index,int row,long[] words)
        {
            if(words==null || (uint)index>=plan.Stages.Count)throw new ArgumentException();
            return new PropellantInterval(plan,index,row,Array.ConvertAll(words,v=>math.asdouble(v)));
        }

        public static PropellantInterval Begin(VehiclePlan plan,int index,int row,MotorState prior=default)
        {
            var tanks=plan.Stages[index].Tanks;
            var inventory=new double[tanks.Length];
            for(int t=0;t<tanks.Length;t++)
                inventory[t]=prior.Feed==null?tanks[t].Fuel:prior.Feed.Remaining(tanks[t].id,prior.Fuel);
            return new PropellantInterval(plan,index,row,inventory);
        }

        double Kg(int i,double fuel)
        {
            double remaining=initial[i]-(Capacity-fuel)*share[i];
            return remaining<1e-8?0:remaining;
        }

        public double Remaining(int tankId,double fuel)
        {
            for(int i=0;i<tanks.Length;i++)if(tanks[i].id==tankId)return Kg(i,fuel);
            throw new ArgumentException("Бак отсутствует на аппарате");
        }

        public double Supply(int stage,double fuel)
        {
            double kg=0;
            for(int i=0;i<tanks.Length;i++)if(Plan.Circuits[circuits[i]].Stage==stage)kg+=Kg(i,fuel);
            return kg;
        }

        public MassProperties MassAt(double fuel)
        {
            double total=Hardware.DryMass,first=Hardware.DryFirst,side=Hardware.DrySide,roll=Hardware.DryRoll;
            for(int i=0;i<tanks.Length;i++)
            {
                double kg=Kg(i,fuel);
                if(kg<=0)continue;
                var m=Hardware.FuelMoments(tanks[i],kg);
                total+=kg;first+=m.first;side+=m.side;roll+=m.roll;
            }
            double centre=first/total;
            return new MassProperties(total,centre,side-total*centre*centre,roll);
        }

        public double DeltaV(double fuel,double pressure=0)
        {
            double m=MassAt(fuel).Mass;
            return Waiting?0:Engine.Isp(pressure)*RocketEngine.Standard*math.log(m/(m-fuel));
        }
    }
}

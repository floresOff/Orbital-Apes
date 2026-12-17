namespace OrbitalApes.Celestial
{
    // Ideal full-throttle budgets, not a promise of orbital performance.
    // With no timing specified a manual mid-burn ignition is taken at the
    // earliest opportunity. Real flight always accounts actual consumption.
    public sealed class StageBudget
    {
        public readonly double Seconds,Vacuum,Sea,StartMass,EndMass,Twr,VacuumTwr;
        public readonly System.Collections.Generic.IReadOnlyList<VehiclePart> Running;
        public readonly int Index,Row;
        public readonly bool AssumesEarlyIgnition;

        internal StageBudget(VehiclePlan plan,int index,ref MotorState ledger)
        {
            var stage=plan.Stages[index];
            Index=index;Row=stage.BurnRow;
            int last=Row;
            for(int i=plan.Sequence.After(Row);i>=0 && i<stage.ExitRow;i=plan.Sequence.After(i))
                last=i;
            AssumesEarlyIgnition=last!=Row;
            var feed=PropellantInterval.Begin(plan,index,last,ledger);
            ledger.Connect(feed);
            StartMass=ledger.Mass.Mass;
            Twr=feed.Engines.Count==0?0:feed.Engine.Thrust(101325,1)/(StartMass*9.4);
            VacuumTwr=feed.Engines.Count==0?0:feed.Engine.Thrust(0,1)/(StartMass*9.4);
            Running=feed.Engines;
            for(int n=0;n<plan.Circuits.Count;n++)
            {
                if(feed.Engines.Count==0 || feed.Supply(index,ledger.Fuel)<=0)break;
                Seconds+=ledger.Fuel/feed.Engine.Flow;
                Vacuum+=feed.DeltaV(ledger.Fuel);
                Sea+=feed.DeltaV(ledger.Fuel,101325);
                ledger.Fuel=0;
                if(feed.Supply(index,0)<=0)break;
                feed=PropellantInterval.Begin(plan,index,last,ledger);
                ledger.Connect(feed);
            }
            EndMass=ledger.Mass.Mass;
        }
    }
}

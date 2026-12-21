namespace OrbitalApes.Celestial
{
    // Do not assign arbitrary account transactions to whichever ship
    // happened to be active. A receipt must refer to the paid launch or
    // a known instrument / EVA journal. Nothing here issues rewards.
    public readonly struct FlightStatement
    {
        public readonly long Cost,Reuse,Discoveries,Firsts,Orders;
        public readonly int Observations,Unstudied;
        public readonly bool Tracked;
        public long Income=>Reuse+Discoveries+Firsts+Orders;
        public long Net=>Income-Cost;

        public FlightStatement(SpaceProgram agency,int index)
        {
            this=default;
            var flight=agency.Flight(index);
            var report=agency.Profile(index);
            Tracked=report!=null;
            for(int i=0;i<agency.Payments;i++)
            {
                var item=agency.Payment(i);
                if(item.launch!=flight.launch)continue;
                if(item.kind==AccountKind.Rollout)Cost=-item.amount;
                if(item.kind==AccountKind.Reuse)Reuse+=item.amount;
            }
            for(int i=0;i<agency.AchievementCount;i++)
            {
                var a=agency.Milestone(i);
                if(a.launch==flight.launch && a.Goal.Proof==Proof.Flight)Firsts+=a.amount;
            }
            for(int i=0;i<agency.ContractCount;i++)
            {
                var a=agency.Contract(i);
                if(!a.Succeeded || a.terms.Research || a.launch!=flight.launch)continue;
                Orders+=a.terms.reward;
                if(a.state==ContractState.WithBonus)Orders+=a.terms.bonus;
            }
            if(!Tracked)return;
            foreach(var item in agency.Fund.Archive.Items)
            {
                if(!report.Source(item.Data.flight))continue;
                Observations++;
                if(!item.Studied)Unstudied++;
                Discoveries+=agency.Fund.Contribution(item);
            }
        }
    }
}

using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    public sealed partial class SciencePayload
    {
        // Derived from real readings on board and already returned. Manual
        // samples and a previous save count. Never synthesize a skipped layer.
        string profileBody;
        int capturedPressure,capturedDensity;
        void ObserveProfile(ScienceReading r)
        {
            if(r.body!=profileBody || r.flight!=log.flight || r.mode!=SiteMode.Flight)return;
            int bit=1<<Experiment.Layer(r);
            if(r.kind==K.Barometer)capturedPressure|=bit;
            if(r.kind==K.Densimeter)capturedDensity|=bit;
        }

        void SampleProfile()
        {
            if(profileBody!=site.Body.Id)
            {
                profileBody=site.Body.Id;
                capturedPressure=capturedDensity=0;
                foreach(var packet in log.records)ObserveProfile(packet.data);
                var history=Archive.Items;
                for(int i=0;i<history.Count;i++)ObserveProfile(history[i].Data);
            }
            int bit=1<<Experiment.Layer(site.Mode,site.Air.Altitude);
            // An explicit player schedule takes priority. A blocked or unpowered
            // instrument can try again while the craft is still in the band.
            if((capturedPressure&bit)==0)Sample(K.Barometer);
            if((capturedDensity&bit)==0)Sample(K.Densimeter);

            void Sample(K sensor)
            {
                if(Interval(sensor)==0 && Blocked(sensor)==null)Capture(sensor);
            }
        }
    }
}

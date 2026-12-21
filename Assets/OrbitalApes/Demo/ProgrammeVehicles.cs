using System.Linq;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool expeditionDesigns;
        bool NewCatalogue=>Career!=null && !Career.InheritedCatalogue;

        // Number airframes within this programme. A saved design keeps
        // its filename, even when it flies repeatedly under new numbers.
        string FlightNumber(string requested)
        {
            if(Career==null || Career.Flights==0 || string.IsNullOrWhiteSpace(requested))return requested;
            requested=requested.Trim();
            var used=new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<Career.Flights;i++)used.Add(FlightTitle(Career.Flight(i)));
            if(!used.Contains(requested))return requested;
            var stem=requested;
            int number=1,hyphen=stem.LastIndexOf('-');
            if(hyphen>0 && int.TryParse(stem.Substring(hyphen+1),out int n) && n>0 && n<1000000)
            {
                stem=stem.Substring(0,hyphen);
                number=n;
            }
            string candidate;
            do
            {
                string suffix="-"+(++number).ToString("00");
                int length=System.Math.Min(stem.Length,SpaceProgram.NameLimit-suffix.Length);
                candidate=stem.Substring(0,length).TrimEnd()+suffix;
            }
            while(used.Contains(candidate));
            return candidate;
        }

        // Put the experiments in the same editable groups as player-made craft.
        // Leave power, storage, visibility and the time needed to send them to SciencePayload.
        static void InstrumentGroup(VehicleWorkshop w,int number,string name,params K[] instruments)
        {
            var slot=new ActionSlot{number=number,title=name};
            int Find(K kind)=>w.Drawing.parts.Find(p=>p.kind==kind).id;
            slot.orders.Add(new ActionOrder{code=Op.Reading,targets=instruments.Select(Find).ToArray()});
            slot.orders.Add(new ActionOrder{code=Op.Send});
            w.SetAction(slot);
        }

        public static VehicleWorkshop ScoutVehicle(bool station)
        {
            var w=new VehicleWorkshop();
            int core=w.Add(K.FlightComputer);
            void MountSide(int anchor,K kind,float angle)
            {
                w.Selected=anchor;
                w.Add(kind,Mount.Side,1,angle);
            }

            MountSide(core,station?K.Recorder:K.Densimeter,0);
            MountSide(core,station?K.Gravimeter:K.Barometer,180);
            MountSide(core,K.Whip,90);
            MountSide(core,K.Battery,270);
            w.Selected=core;
            if(station)
            {
                int rack=w.Add(K.Truss);
                MountSide(rack,K.SolarTile,0);
                MountSide(rack,K.SolarTile,180);
                MountSide(rack,K.Barometer,90);
                MountSide(rack,K.Densimeter,270);
                w.Selected=rack;
            }

            // The payload separator always stays manual. The booster empties first.
            w.Add(K.Decoupler);
            w.Add(K.TankS);
            w.Add(K.MotorS);
            if(station)
            {
                w.Add(K.Decoupler);
                w.Edit(p=>p.automatic=true);
                w.Add(K.TankL);
                w.Add(K.MotorL);
            }
            InstrumentGroup(w,1,"Воздух и передача",K.Densimeter,K.Barometer);
            if(station)InstrumentGroup(w,2,"Тяготение и передача",K.Gravimeter);
            return new VehicleWorkshop(w.Drawing,core);
        }

        void LoadScout(bool station)
        {
            var design=ScoutVehicle(station);
            Workbench.Replace(design.Drawing,design.Selected);
            StartDraft();
            draftName=FlightNumber(station?"Маяк-01":"Стриж-01");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=partGroup=0;search="";sizeFilter=null;
            RefreshDrawing(station?"Группа 2   ·   Тяготение и передача":
                "Группа 1   ·   Плотность, давление и передача",true);
        }

        // A suggestion, never a preloaded vehicle or a compulsory order.
        LaunchQuote DesignCost(string name,System.Func<VehicleWorkshop> create)
        {
            if(!examplePrices.TryGetValue(name,out var quote))
                examplePrices[name]=quote=new LaunchQuote(create().Drawing);
            return quote;
        }

        (string title,long price, System.Action open) WorkshopSuggestion()
        {
            var tree=Career.Technology;
            bool Have(LaunchQuote q)=>tree.Missing(q)==null && Career.Needs(q)==0 && q.Total<=Career.Balance;
            var hop=DesignCost("Прыжок",()=>StarterVehicle());
            if(tree.Known(K.FlightComputer))
            {
                var station=DesignCost("Маяк",()=>ScoutVehicle(true));
                if(Have(station))return ("Маяк",station.Total,()=>LoadScout(true));
                var orbit=DesignCost("Вектор",ExampleVehicle);
                if(Have(orbit))return ("Вектор",orbit.Total,()=>LoadExample(false));
                var sonde=DesignCost("Стриж",()=>ScoutVehicle(false));
                if(Have(sonde))return ("Стриж",sonde.Total,()=>LoadScout(false));
                var air=DesignCost("Воздух",()=>StarterVehicle(true));
                if(Have(air))return ("Воздух",air.Total,()=>LoadStarter(true));
            }
            return ("Прыжок",hop.Total,()=>LoadStarter(false));
        }

    }
}

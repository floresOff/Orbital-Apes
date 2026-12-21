using K=OrbitalApes.Celestial.ModuleKind;
using OrbitalApes.Celestial;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // Built with the regular workshop API. D1 under the satellite is
        // manual so a player can wait for orbit before releasing the payload.
        public static VehicleWorkshop OpticalVehicle(bool satellite)
        {
            var w=new VehicleWorkshop();
            int computer=w.Add(K.FlightComputer);
            void Install(int id,K kind,float bearing,float lift=0,int n=1)
            {
                w.Selected=id;
                w.Add(kind,Mount.Side,n,bearing,height:lift);
            }
            int focus;
            if(satellite)
            {
                focus=w.Add(K.Observatory,Mount.Top);
                w.Selected=computer;
                int rack=w.Add(K.Truss);
                Install(rack,K.SolarWing,0,n:2);
                Install(rack,K.Dish,90,n:2);
                Install(computer,K.Recorder,45,n:2);
                w.Selected=rack;
                w.Add(K.PowerBank);
                w.Add(K.Decoupler);
            }
            else
            {
                focus=w.Add(K.Reflector,Mount.Top);
                int rack=w.Add(K.Truss,Mount.Top);
                // Leave the +X rail corridor clear on the telescope deck.
                Install(rack,K.SolarWing,0,.16f,n:2);
                Install(rack,K.Telescope,90,.33f);
                Install(rack,K.SurveyCamera,270,.33f);
                Install(rack,K.PanCamera,90,-.46f);
                Install(rack,K.Whip,270,-.46f);
                Install(computer,K.SolarTile,0,n:2);
                Install(computer,K.Recorder,90,n:2);
                w.Selected=computer;
                w.Add(K.PowerBank);
            }
            w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Add(K.Decoupler);
            w.Edit(p=>p.automatic=true);
            w.Add(K.TankL);
            w.Add(K.MotorL);
            return new VehicleWorkshop(w.Drawing,focus);
        }

        void LoadObservatory(bool satellite)
        {
            var source=OpticalVehicle(satellite);
            // New example only. Saved designs and the basic carrier stay unchanged.
            if(satellite)
            {
                int lens=source.Selected;
                source.Selected=source.Active.parent;
                source.Add(K.Spectrograph,Mount.Top);
                source.Selected=lens;
            }
            Workbench.Replace(source.Drawing,source.Selected);
            StartDraft();
            draftName=FlightNumber(satellite?"Обсерватория":"Меридиан-04");
            showFiles=false;nextMount=Mount.Bottom;copies=1;
            listOffset=0;partGroup=7;search="";sizeFilter=null;
            RefreshDrawing(satellite?"D1   ·   Отдели спутник на орбите":"N   ·   Приборы и съёмка",true);
        }
    }
}

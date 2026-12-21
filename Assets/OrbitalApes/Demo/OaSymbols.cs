using K=OrbitalApes.Celestial.ModuleKind;
using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;

namespace OrbitalApes.Demo
{
    // One vocabulary for the part tree, flight, build estimates and the lab.
    // These are glyphs in the owner's UI kit. A part and an action on it can differ.
    public static class OaSymbols
    {
        public const string Engine="Engine", Chute="Parachute", Separation="Decouple",
            FairingRelease="FairingJettison", HeatShield="HeatShield", Tank="FuelTank",
            Steering="SAS", Radio="SatelliteDish", Upload="Transmit", Solar="SolarDeployed",
            Memory="Database", Notebook="NotebookPen", Spectrum="Spectrometer",
            Focus="Focus", Archive="BookOpen", Gallery="PhotoGallery", Land="Terrain", Eclipse="Eclipse";

        public static string Part(K kind)=>kind switch
        {
            K.Cabin=>"Capsule",
            K.FlightComputer=>"Cpu",
            K.Chute=>Chute,
            K.LandingLeg=>"LandingGear",
            K.Shield=>HeatShield,
            K.TankS or K.TankL=>Tank,
            K.MotorS or K.MotorL=>Engine,
            K.Decoupler=>Separation,
            K.Radial=>"RadialDecoupler",
            K.Fairing=>"Fairing",
            K.Nose=>"ArrowUpFromDot",
            K.Adapter=>"Combine",
            K.Truss=>"Parts",
            K.Rack=>"Box",
            K.Battery or K.PowerBank=>"Battery",
            K.WorkLamp or K.Floodlight or K.Beacon or K.Searchlight=>"Light",
            K.SolarTile or K.SolarStrip=>Solar,
            K.SolarWing=>"SolarFolded",
            K.Whip=>"Radio",
            K.Dish or K.DeepDish=>Radio,
            K.Recorder=>Memory,
            K.Gravimeter=>"Gravimeter",
            K.Barometer=>"Pressure",
            K.Thermometer=>"Thermometer",
            K.Densimeter=>"Haze",
            K.Anemometer=>"Wind",
            K.VacuumGauge=>"CircleDashed",
            K.Radiometer=>"Sun",
            K.Radar=>"ScanLine",
            K.ImpactProbe=>"Activity",
            K.Sampler=>"SampleCanister",
            K.Telescope or K.Reflector or K.Observatory=>"Telescope",
            K.Pyrometer=>"Thermometer",
            K.Magnetometer=>"Magnet",
            K.PanCamera=>"Camera",
            K.SurveyCamera=>"Aperture",
            K.Spectrograph=>Spectrum,
            _=>throw new ArgumentOutOfRangeException(nameof(kind),kind,"Missing module pictogram")
        };

        public static string Action(K kind)=>kind switch
        {
            K.Fairing=>FairingRelease,
            _=>Part(kind)
        };

        // Choose by command, not the incidental order of the parts in a save.
        public static string Step(IReadOnlyList<VehiclePart> parts)
        {
            bool cabin=false,side=false,separates=false,opens=false,ignites=false;
            for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];
                if(p.kind==K.Chute)return Chute;
                if(p.kind==K.Cabin)cabin=true;
                else if(p.kind==K.Radial)side=true;
                else if(FairingProfile.IsBase(p))opens=true;
                else if(StageSequence.IsCut(p))separates=true;
                else if(p.Spec.Motor)ignites=true;
            }
            return cabin?Part(K.Cabin):opens?FairingRelease:side?Part(K.Radial):
                separates?Separation:ignites?Engine:"Layers";
        }
    }
}

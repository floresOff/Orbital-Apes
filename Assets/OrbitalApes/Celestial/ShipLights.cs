using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    public enum LampMode { Automatic, On, Off }

    public enum LampTint { Factory, Warm, Neutral, Cool, Amber, Red, Green, Blue, Violet }

    // Optical power is a rendering hint. Nominal electrical input (W), the
    // reserve (Wh) and the setting are shared with the existing ship bus.
    public readonly struct LampSpec
    {
        public readonly double Watts,ReserveWh;
        public readonly int Reach,Spread,Pitch;
        public readonly bool Pulse;
        public readonly Vector3 Spectrum;

        LampSpec(int watts,int wh,int reach,int spread,int pitch,Vector3 spectrum,bool pulse=false)
        {
            Watts=watts;
            ReserveWh=wh;
            Reach=reach;
            Spread=spread;
            Pitch=pitch;
            Spectrum=spectrum;
            Pulse=pulse;
        }

        public static LampSpec For(K kind)=>kind switch
        {
            K.WorkLamp=>new(12,3,22,57,38,new Vector3(1.75f,1.29f,.77f)),
            K.Floodlight=>new(48,12,100,39,56,new Vector3(2.6f,2.77f,2.93f)),
            K.Beacon=>new(3,1,7,85,0,new Vector3(2.45f,.68f,.13f),true),
            K.Searchlight=>new(136,34,425,12,78,new Vector3(4.05f,4.24f,4.65f)),
            _=>default
        };

        public Vector3 Colour(LampTint tint)
        {
            float peak=math.max(Spectrum.x,math.max(Spectrum.y,Spectrum.z));
            return tint switch
            {
                LampTint.Warm=>new Vector3(1,.70f,.39f)*peak,
                LampTint.Neutral=>Vector3.one*peak,
                LampTint.Cool=>new Vector3(.56f,.81f,1)*peak,
                LampTint.Amber=>new Vector3(1,.36f,.04f)*peak,
                LampTint.Red=>new Vector3(1,.058f,.025f)*peak,
                LampTint.Green=>new Vector3(.06f,1,.28f)*peak,
                LampTint.Blue=>new Vector3(.04f,.31f,1)*peak,
                LampTint.Violet=>new Vector3(.58f,.13f,1)*peak,
                _=>Spectrum
            };
        }

        // Average power already includes the beacon's duty cycle. Its light
        // follows the simulation clock so time warp cannot skip the bill.
        public float PulseAt(double seconds)
        {
            if(!Pulse)return 1;
            double f=seconds-math.floor(seconds);
            return (float)(.08+.92*(1-math.smoothstep(.04,.18,math.min(f,1-f))));
        }

        internal ScienceSpec Electrical()=>new(
            $"{Watts:0} Вт    ·    {Reach} м","Сбоку   ·   "+ReserveWh+" Вт·ч   ·   "+(Pulse?"Маяк":"Наклон"),wh:ReserveWh);
    }

    [Serializable]
    public sealed class LampSwitch
    {
        [SerializeField] int part;
        [SerializeField] LampMode mode;
        [SerializeField] int pitch;
        [SerializeField] bool low;
        [SerializeField] LampTint tint;
        public LampTint Tint=>tint;
        public int Part=>part;
        public LampMode Mode=>mode;
        public int Pitch=>pitch;
        public bool Low=>low;
        public double Level=>low?.32:1;
        public bool Enabled(double elevation)=>mode==LampMode.On || mode==LampMode.Automatic && elevation<1;

        internal LampSwitch(int id,int angle){part=id;pitch=angle;}
        internal void Order(LampMode next,int degrees,bool eco,LampTint colour){mode=next;pitch=degrees;low=eco;tint=colour;}
        internal static bool Valid(LampMode next,int angle,LampSpec spec,LampTint colour)=>
            colour>=LampTint.Factory && colour<=LampTint.Violet &&
            spec.Watts>0 && next>=LampMode.Automatic && next<=LampMode.Off &&
            angle>=0 && angle<=90 && (!spec.Pulse || angle==0);
    }

    sealed partial class ModuleSwitches
    {
        public List<LampSwitch> lamps=new();

        internal LampSwitch Lamp(int id)
        {
            foreach(var lamp in lamps)if(lamp.Part==id)return lamp;
            return null;
        }

        internal void AttachLights(ScienceBus bus,bool existing)
        {
            lamps??=new List<LampSwitch>(); // old v4 saves have no lights
            if(existing)
            {
                if(lamps.Count>bus.Parts.Count)throw new InvalidDataException("Lamp count");
                var ids=new HashSet<int>();
                foreach(var lamp in lamps)
                    if(lamp==null || !ids.Add(lamp.Part) || bus.Find(lamp.Part) is not { } p ||
                       !LampSwitch.Valid(lamp.Mode,lamp.Pitch,LampSpec.For(p.kind),lamp.Tint))
                        throw new InvalidDataException("Lamp settings");
            }
            else lamps.RemoveAll(lamp=>bus.Find(lamp.Part)==null);

            foreach(var p in bus.Parts)
            {
                if(!p.Spec.Lamp || Lamp(p.id)!=null)continue;
                if(existing)throw new InvalidDataException("Missing lamp");
                lamps.Add(new LampSwitch(p.id,LampSpec.For(p.kind).Pitch));
            }
        }
    }

    public sealed partial class SciencePayload
    {
        public double LightingLoad {get;private set;}
        public IReadOnlyList<LampSwitch> Lamps=>log.devices.lamps;
        public LampSwitch Lamp(int id)=>log.devices.Lamp(id);

        public int LightGeometryRevision {get;private set;}
        public bool SetLamp(int id,LampMode mode,int pitch,bool low,LampTint? tint=null)
        {
            var lamp=Lamp(id);
            if(lamp==null || Bus.Find(id) is not { } part ||
               !LampSwitch.Valid(mode,pitch,LampSpec.For(part.kind),tint??lamp.Tint))return false;
            if(pitch!=lamp.Pitch)LightGeometryRevision++;
            lamp.Order(mode,pitch,low,tint??lamp.Tint);
            return Notify(part.Spec.Code+"   ·   "+LightStatus(id),true);
        }

        public bool SetLights(LampMode mode)
        {
            if(Lamps.Count==0 || mode<LampMode.Automatic || mode>LampMode.Off)return false;
            foreach(var lamp in log.devices.lamps)lamp.Order(mode,lamp.Pitch,lamp.Low,lamp.Tint);
            return Notify(mode switch
            {
                LampMode.Automatic=>"Свет по сумеркам",
                LampMode.On=>"Свет включён",
                _=>"Свет выключен"
            },true);
        }

        double Request(LampSwitch lamp)
        {
            if(!lamp.Enabled(site.SolarElevation) || Bus.Enclosed(lamp.Part))return 0;
            return LampSpec.For(Bus.Find(lamp.Part).kind).Watts*lamp.Level;
        }

        public double LightingDemand
        {
            get
            {
                double watts=0;
                foreach(var lamp in log.devices.lamps)watts+=Request(lamp);
                return watts;
            }
        }

        double Fraction
        {
            get
            {
                if(Bus.Charge>1e-9)return 1;
                if(Bus.Generation<=0)return 0;
                double watts=LightingDemand;
                foreach(var b in log.devices.bays)if(b.Moving)watts+=OpticalBay.Watts;
                foreach(var w in log.devices.hinges)if(w.Moving && !w.Spring)watts+=WingDrive.Watts;
                return watts<=0?0:math.saturate(Bus.Generation/watts);
            }
        }

        public double LightingWatts=>LightingDemand*Fraction;
        public double LampOutput(int id)=>Lamp(id) is { } lamp && Request(lamp)>0?lamp.Level*Fraction:0;

        public string LightStatus(int id)
        {
            var lamp=Lamp(id);
            if(lamp==null)return "Отделён";
            if(lamp.Mode==LampMode.Off)return "Выключен";
            if(Bus.Enclosed(id))return "Под обтекателем";
            if(!lamp.Enabled(site.SolarElevation))return "Ждёт сумерек";
            return Fraction<=0?"Нет заряда":Fraction<1?"Мало энергии":"Светит";
        }
    }
}

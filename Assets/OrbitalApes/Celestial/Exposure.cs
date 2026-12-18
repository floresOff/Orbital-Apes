using System;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    public sealed partial class SciencePayload
    {
        // Require an optical path, not just an L6 somewhere in the craft.
        public VehiclePart Spectrometer(int id)
        {
            var lens=Bus.Find(id);
            if(lens==null || !SpectralTrace.Supports(lens.kind))return null;
            foreach(var p in Bus.Parts)
                if(p.kind==K.Spectrograph && (p.parent==id || p.id==lens.parent) &&
                    (p.Top-lens.Bottom).sqrMagnitude<.000025f && Vector3.Dot(lens.Axis,p.Axis)>.99999f)return p;
            return null;
        }

        public string SpectrumBlock(int id)
        {
            if(ExposureBlock(id) is { } why)return why;
            var adapter=Spectrometer(id);
            if(adapter==null)return "Установи L6 под O4 или O5";
            if(Bus.Enclosed(adapter.id))return UnderCover;
            if(!site.Air.Vacuum)return "В атмосфере доступен обычный снимок";
            return Bus.Charge<OpticalTrain.For(Bus.Find(id).kind).Joules+SpectralTrace.Joules?
                "Не хватает заряда для спектра":null;
        }

        public string ExposureBlock(int id)
        {
            if(Broken || Bus.Find(id) is not { } p || !OpticalTrain.Fits(p.kind))return "Камера недоступна";
            if(Bus.Enclosed(id))return UnderCover;
            if(p.kind==K.Reflector && Bus.Bay(id) is not {Working:true,Moving:false})return "Сначала выдвини телескоп";
            if(Bus.Charge<OpticalTrain.For(p.kind).Joules)return "Недостаточно энергии";
            if(Carrier(p.kind)==null)return "Память заполнена";
            return null;
        }

        public bool Expose(int id,int stop,in LensPose pose,ExposureMeter meter,byte[] jpg,bool spectral=false)
        {
            if((spectral?SpectrumBlock(id):ExposureBlock(id)) is { } why)return Notify(why);
            if(meter==null || !ReferenceEquals(pose.Frame,site.Frame) || pose.Primary!=site.Primary)
                return Notify("Момент съёмки изменился");
            var k=Bus.Find(id).kind;
            var lens=OpticalTrain.For(k);
            if((uint)stop>OpticalTrain.Stops)return Notify("Объектив вне диапазона");
            var plate=meter.Read(pose,id,stop);
            if(plate.width!=lens.Width || plate.height!=lens.Height)return Notify("Размер кадра не совпадает с матрицей");
            if(spectral && !meter.SampleSpectrum(pose,plate,Spectrometer(id).id))
                return Notify("Мало лучей на диске. Наведи точнее или увеличь зум");
            if(!Archive.Photos.Store(plate,jpg))return Notify(Archive.Photos.Error);
            var r=ScienceReading.Header(k,site,Terrain());
            r.value=lens.PixelScale(stop);
            r.aux=math.degrees(lens.WidthRad(stop));
            if(plate.Main is { } b)
            {
                r.target=b.id;r.targetName=b.name;
                r.range=b.distance;
                r.third=100*b.Coverage(plate.width,plate.height);
            }
            if(!plate.Valid(r))return Notify("Кадр отклонён   ·   Повтори съёмку");
            r.plate=JsonUtility.ToJson(plate);
            return StoreReading(r,lens.Joules+(spectral?SpectralTrace.Joules:0));
        }
    }
}

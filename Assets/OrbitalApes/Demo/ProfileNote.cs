using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    // Derived quantities use only the measurements the player actually studied.
    // Keep references to both original readings, never bridge missing telemetry.
    internal readonly struct ProfileNote
    {
        public readonly ScienceReading A,B;
        public readonly int Count;
        public readonly string Result;

        public ProfileNote(ResearchArchive archive,ScienceReading anchor)
        {
            this=default;
            if(anchor.Physical)return;
            var rows=new List<ScienceReading>();
            foreach(var item in archive.Items)
                if(item.Studied && ResearchArchive.Related(item.Data,anchor))rows.Add(item.Data);
            if(rows.Count<2)return;
            rows.Sort((x,y)=>x.Instant.Total.CompareTo(y.Instant.Total));
            Count=rows.Count;
            ScienceReading a=rows[0],b=rows[^1];
            (ScienceReading,ScienceReading) Bounds(Func<ScienceReading,double> channel)
            {
                var ordered=rows.OrderBy(channel).ToList();
                return (ordered[0],ordered[^1]);
            }
            string message=null;
            switch(anchor.kind)
            {
                case K.Gravimeter:
                    (a,b)=Bounds(r=>r.aux);
                    double u=a.value*a.aux*a.aux,v=b.value*b.aux*b.aux;
                    if(u>0 && v>0)message=$"Умножь g на квадрат расстояния до центра. На двух высотах получаются {u:E4} и {v:E4} м³/с². Это две оценки гравитационного параметра тела.";
                    break;
                case K.Barometer:
                case K.Densimeter:
                    (a,b)=Bounds(r=>r.altitude);
                    double dz=b.altitude-a.altitude;
                    if(dz>=10 && a.value>b.value && b.value>0)
                        message=$"За {FieldNotes.Height(dz)} {(a.kind==K.Barometer?"давление":"значение плотности")} снизилось на {100*(1-b.value/a.value):F2} %. Масштаб высоты на этом участке около {FieldNotes.Height(dz/Math.Log(a.value/b.value))}. При таком темпе спад в 2,72 раза займёт этот перепад.";
                    break;
                case K.Thermometer:
                    (a,b)=Bounds(r=>r.altitude);
                    if(b.altitude-a.altitude>=100)
                        message=$"От {FieldNotes.Height(a.altitude)} до {FieldNotes.Height(b.altitude)} средний градиент равен {1000*(b.value-a.value)/(b.altitude-a.altitude):+0.00;-0.00;0} К/км. Между этими отметками могут лежать слои с разным ходом температуры.";
                    break;
                case K.Anemometer:
                    (a,b)=Bounds(r=>r.value);
                    message=$"Ветер менялся от {a.value:F2} до {b.value:F2} м/с. При сохранении самой высокой измеренной скорости воздух за минуту прошёл бы {60*b.value:F0} м относительно поверхности.";
                    break;
                case K.ImpactProbe:
                case K.Pyrometer:
                    a=Bounds(r=>r.kind==K.Pyrometer?r.third:r.aux).Item2;
                    b=Bounds(r=>r.value).Item2;
                    double delay=(double)(b.Instant.Total-a.Instant.Total);
                    string lag=delay==0?"в тот же момент":$"на {Math.Abs(delay):F1} с "+(delay>0?"позже":"раньше");
                    message=anchor.kind==K.Pyrometer?
                        $"Пик потока {a.third/1000:F2} кВт/м² на {FieldNotes.Height(a.altitude)}. Самая горячая обшивка ({b.value:F1} К) зафиксирована {lag}. У материала есть тепловая инерция.":
                        $"Наибольшая скорость относительно газа {a.aux:F1} м/с. Пик напора {b.value/1000:F2} кПа измерен {lag}. Важны и скорость, и плотность среды.";
                    break;
                case K.Radiometer:
                    (a,b)=Bounds(r=>r.value);
                    int dark=rows.Count(r=>r.third<.01);
                    message=$"Скрытый диск в {dark} из {rows.Count} замеров. На максимуме света одно раскрытое крыло S8 получило бы до {b.value*ScienceSpec.For(K.SolarWing).Area*ScienceSpec.For(K.SolarWing).Efficiency:F0} Вт. Доля отсчётов в тени зависит от частоты съёмки.";
                    break;
                case K.Radar:
                    (a,b)=Bounds(r=>r.aux);
                    message=$"Перепад отметок под аппаратом {FieldNotes.Height(b.aux-a.aux)}. Низшая точка в районе «{FieldNotes.Area(a)}», высшая в районе «{FieldNotes.Area(b)}». Высотомер видит поверхность воды.";
                    break;
                case K.VacuumGauge:
                    (a,b)=Bounds(r=>r.altitude);
                    int below=rows.Count(r=>r.value<1e-6);
                    message=$"Ниже порога прибора оказались {below} из {rows.Count} отсчётов на участке от {FieldNotes.Height(a.altitude)} до {FieldNotes.Height(b.altitude)}. Это предел чувствительности.";
                    break;
                case K.Telescope:
                    (a,b)=Bounds(r=>r.range);
                    double Radius(ScienceReading r)=>r.range*Math.Sin(r.value*Math.PI/360);
                    message=$"Оценка радиуса по расстоянию и угловому диаметру для цели «{a.targetName}». Ближняя точка даёт {Radius(a)/1000:F2} км, дальняя {Radius(b)/1000:F2} км.";
                    break;
            }
            if(a==b){a=rows[0];b=rows[^1];}
            A=a;B=b;
            Result=message??"Серия слишком короткая по высоте. Собери показания в разных слоях и повтори анализ.";
        }
    }
}
